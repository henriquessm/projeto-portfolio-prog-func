module Program

open System
open System.IO
open System.Diagnostics

// =====================================================================
// CONFIGURAÇÕES (hardcoded)
// Para mudar o comportamento, edite estes valores e rode "dotnet run -c Release".
// =====================================================================

// --- Arquivos de dados ---
let csvPath   = "dow30_returns.csv"     // retornos H2/2025
let csvPathQ1 = "dow30_returns_q1.csv"  // retornos Q1/2025 (para o backtest)

// --- Parâmetros do problema ---
let minK        = 25       // mínimo de ativos por carteira
let numSims     = 1000     // simulações de pesos por combinação
let useParallel = true     // true = Array.Parallel.mapi, false = Array.mapi

// --- Ações opcionais (rubrica) ---
// Ligue as TRÊS abaixo para alcançar nota A:
let fetchFromApi  = false  // baixa H2/2025 e Q1/2025 da Stooq antes de tudo
let runBenchmark  = false  // mede paralelo vs sequencial (5 execuções cada)
let runBacktestQ1 = false  // aplica os pesos ótimos nos retornos do Q1/2025

// --- Parâmetros do benchmark ---
let benchmarkRuns = 5     // execuções por modo (rubrica pede no mínimo 5)
let benchmarkSims = 200   // simulações/combo durante benchmark (menor p/ caber no tempo)

// --- Períodos para download via API ---
let h2Start = DateTime(2025, 7, 1)
let h2End   = DateTime(2025, 12, 31)
let q1Start = DateTime(2025, 1, 1)
let q1End   = DateTime(2025, 3, 31)

// =====================================================================
// Funções principais
// =====================================================================

let runOptimization () =
    printfn "==================================================="
    printfn "  Otimização de Carteira - Dow Jones 30"
    printfn "==================================================="
    printfn "Arquivo CSV          : %s" csvPath
    printfn "Mínimo de ativos     : %d" minK
    printfn "Simulações/combinação: %d" numSims
    printfn "Modo                 : %s" (if useParallel then "PARALELO" else "SEQUENCIAL")
    printfn "---------------------------------------------------"

    let tickers, returns = DataLoader.loadReturns csvPath
    printfn "Dias de retorno      : %d" (Array2D.length1 returns)
    printfn "Ativos               : %d" (Array2D.length2 returns)

    let means = Portfolio.columnMeans returns
    let cov   = Portfolio.covariance returns

    let combos = Portfolio.allCombinationsFrom tickers.Length minK |> Seq.toArray
    printfn "Combinações geradas  : %d" combos.Length
    printfn "Total de simulações  : %d" (int64 combos.Length * int64 numSims)
    printfn "---------------------------------------------------"
    printfn "Avaliando carteiras..."

    let sw = Stopwatch.StartNew()
    let evaluate i subset =
        Portfolio.evaluateCombination means cov numSims (i + 1) subset
    let results =
        if useParallel then combos |> Array.Parallel.mapi evaluate
        else                combos |> Array.mapi evaluate
    sw.Stop()

    let bestSubset, bestWeights, bestSharpe =
        results |> Array.maxBy (fun (_, _, s) -> s)

    let subMeans = Array.map (fun i -> means.[i]) bestSubset
    let subCov =
        Array2D.init bestSubset.Length bestSubset.Length
            (fun i j -> cov.[bestSubset.[i], bestSubset.[j]])
    let bestReturn = Portfolio.portfolioReturn subMeans bestWeights
    let bestVol    = Portfolio.portfolioVol subCov bestWeights

    printfn "---------------------------------------------------"
    printfn "Tempo total          : %.2f s" sw.Elapsed.TotalSeconds
    printfn "==================================================="
    printfn "  MELHOR CARTEIRA ENCONTRADA"
    printfn "==================================================="
    printfn "Sharpe Ratio anual   : %.4f" bestSharpe
    printfn "Retorno anualizado   : %.2f%%" (bestReturn * 100.0)
    printfn "Volatilidade anual   : %.2f%%" (bestVol * 100.0)
    printfn "Número de ativos     : %d" bestSubset.Length
    printfn "---------------------------------------------------"
    printfn "%-8s %s" "Ticker" "Peso"
    printfn "---------------------------------------------------"
    for i in 0 .. bestSubset.Length - 1 do
        printfn "%-8s %.4f (%.2f%%)"
            tickers.[bestSubset.[i]]
            bestWeights.[i]
            (bestWeights.[i] * 100.0)
    printfn "---------------------------------------------------"
    printfn "Soma dos pesos       : %.6f" (Array.sum bestWeights)
    printfn "==================================================="
    tickers, bestSubset, bestWeights

let runBacktest (h2Tickers: string[]) (bestSubset: int[]) (bestWeights: float[]) =
    printfn ""
    printfn "==================================================="
    printfn "  BACKTEST - Aplicando pesos no Q1/2025"
    printfn "==================================================="
    printfn "Arquivo              : %s" csvPathQ1
    let otherTickers, otherReturns = DataLoader.loadReturns csvPathQ1
    let otherIndices =
        bestSubset
        |> Array.map (fun i ->
            let t = h2Tickers.[i]
            match Array.tryFindIndex ((=) t) otherTickers with
            | Some idx -> idx
            | None -> failwithf "Ticker %s não está em %s" t csvPathQ1)
    let sub = Portfolio.subReturns otherReturns otherIndices
    let m = Portfolio.columnMeans sub
    let c = Portfolio.covariance sub
    let ret = Portfolio.portfolioReturn m bestWeights
    let vol = Portfolio.portfolioVol c bestWeights
    let sr  = if vol > 0.0 then ret / vol else 0.0
    printfn "Dias                 : %d" (Array2D.length1 otherReturns)
    printfn "Retorno anualizado   : %.2f%%" (ret * 100.0)
    printfn "Volatilidade anual   : %.2f%%" (vol * 100.0)
    printfn "Sharpe Ratio anual   : %.4f" sr
    printfn "==================================================="

// ---------------------------------------------------------------------
// Benchmark: roda N vezes em modo SEQUENCIAL e N vezes em PARALELO,
// imprime min/média/máximo e o speedup.
// ---------------------------------------------------------------------
let runBenchmarkComparison () =
    printfn ""
    printfn "==================================================="
    printfn "  BENCHMARK - Paralelo vs Sequencial"
    printfn "==================================================="
    let tickers, returns = DataLoader.loadReturns csvPath
    let means = Portfolio.columnMeans returns
    let cov   = Portfolio.covariance returns
    let combos = Portfolio.allCombinationsFrom tickers.Length minK |> Seq.toArray
    printfn "Combinações          : %d" combos.Length
    printfn "Simulações/combinação: %d" benchmarkSims
    printfn "Execuções por modo   : %d" benchmarkRuns
    printfn "Núcleos lógicos      : %d" Environment.ProcessorCount
    printfn "---------------------------------------------------"

    let runOnce (par: bool) =
        let sw = Stopwatch.StartNew()
        let evaluate i subset =
            Portfolio.evaluateCombination means cov benchmarkSims (i + 1) subset
        let _ =
            if par then combos |> Array.Parallel.mapi evaluate
            else        combos |> Array.mapi evaluate
        sw.Stop()
        sw.Elapsed.TotalSeconds

    let measure label par =
        printfn "Modo %s:" label
        let times =
            Array.init benchmarkRuns (fun i ->
                printf "  Run %d/%d ... " (i + 1) benchmarkRuns
                let t = runOnce par
                printfn "%.2f s" t
                t)
        printfn ""
        times

    let seqTimes = measure "SEQUENCIAL" false
    let parTimes = measure "PARALELO" true

    let avg (a: float[]) = Array.sum a / float a.Length

    printfn "---------------------------------------------------"
    printfn "                    Min       Média     Máx"
    printfn "Sequencial         %.2f s    %.2f s    %.2f s"
        (Array.min seqTimes) (avg seqTimes) (Array.max seqTimes)
    printfn "Paralelo           %.2f s    %.2f s    %.2f s"
        (Array.min parTimes) (avg parTimes) (Array.max parTimes)
    printfn "---------------------------------------------------"
    printfn "Speedup (médio)    : %.2fx" (avg seqTimes / avg parTimes)
    printfn "Speedup (best run) : %.2fx" (Array.min seqTimes / Array.min parTimes)
    printfn "==================================================="

let fetchData () =
    let tH2, rH2 = Api.fetchReturns Api.dow30Tickers h2Start h2End
    Api.saveReturnsCsv csvPath tH2 rH2
    let tQ1, rQ1 = Api.fetchReturns Api.dow30Tickers q1Start q1End
    Api.saveReturnsCsv csvPathQ1 tQ1 rQ1

[<EntryPoint>]
let main _ =
    if fetchFromApi then
        fetchData ()

    if runBenchmark then
        runBenchmarkComparison ()

    let tickers, subset, weights = runOptimization ()

    if runBacktestQ1 then
        runBacktest tickers subset weights

    0
