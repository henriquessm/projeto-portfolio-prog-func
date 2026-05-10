module Program

open System
open System.Diagnostics

let csvPath   = "dow30_returns.csv"
let csvPathQ1 = "dow30_returns_q1.csv"

let minK        = 25
let numSims     = 1000
let useParallel = true

let fetchFromApi  = true
let runBenchmark  = true
let runBacktestQ1 = true

let benchmarkRuns = 5
let benchmarkSims = 200

let h2Start = DateTime(2025, 7, 1)
let h2End   = DateTime(2025, 12, 31)
let q1Start = DateTime(2025, 1, 1)
let q1End   = DateTime(2025, 3, 31)

let runOptimization () =
    let tickers, returns = DataLoader.loadReturns csvPath
    let means = Portfolio.columnMeans returns
    let cov   = Portfolio.covariance returns
    let combos = Portfolio.allCombinationsFrom tickers.Length minK |> Seq.toArray

    let sw = Stopwatch.StartNew()
    let evaluate i subset =
        Portfolio.evaluateCombination means cov numSims (i + 1) subset
    let results =
        if useParallel then combos |> Array.Parallel.mapi evaluate
        else                combos |> Array.mapi evaluate
    sw.Stop()

    let bestSubset, bestWeights, bestSharpe =
        results |> Array.maxBy (fun (_, _, s) -> s)

    let subMeans = bestSubset |> Array.map (fun i -> means.[i])
    let subCov =
        Array2D.init bestSubset.Length bestSubset.Length
            (fun i j -> cov.[bestSubset.[i], bestSubset.[j]])
    let bestReturn = Portfolio.portfolioReturn subMeans bestWeights
    let bestVol    = Portfolio.portfolioVol subCov bestWeights

    printfn "Tempo: %.2f s" sw.Elapsed.TotalSeconds
    printfn "Sharpe: %.4f" bestSharpe
    printfn "Retorno: %.2f%%" (bestReturn * 100.0)
    printfn "Volatilidade: %.2f%%" (bestVol * 100.0)
    Array.zip bestSubset bestWeights
    |> Array.iter (fun (i, w) -> printfn "%-6s %.4f" tickers.[i] w)

    tickers, bestSubset, bestWeights

let runBacktest (h2Tickers: string[]) (bestSubset: int[]) (bestWeights: float[]) =
    let otherTickers, otherReturns = DataLoader.loadReturns csvPathQ1
    let otherIndices =
        bestSubset
        |> Array.map (fun i -> Array.findIndex ((=) h2Tickers.[i]) otherTickers)
    let sub = Portfolio.subReturns otherReturns otherIndices
    let m = Portfolio.columnMeans sub
    let c = Portfolio.covariance sub
    let ret = Portfolio.portfolioReturn m bestWeights
    let vol = Portfolio.portfolioVol c bestWeights
    let sr  = if vol > 0.0 then ret / vol else 0.0
    printfn ""
    printfn "Backtest Q1/2025:"
    printfn "Retorno: %.2f%%" (ret * 100.0)
    printfn "Volatilidade: %.2f%%" (vol * 100.0)
    printfn "Sharpe: %.4f" sr

let runBenchmarkComparison () =
    let tickers, returns = DataLoader.loadReturns csvPath
    let means = Portfolio.columnMeans returns
    let cov   = Portfolio.covariance returns
    let combos = Portfolio.allCombinationsFrom tickers.Length minK |> Seq.toArray

    let runOnce par =
        let sw = Stopwatch.StartNew()
        let evaluate i subset =
            Portfolio.evaluateCombination means cov benchmarkSims (i + 1) subset
        let _ =
            if par then combos |> Array.Parallel.mapi evaluate
            else        combos |> Array.mapi evaluate
        sw.Stop()
        sw.Elapsed.TotalSeconds

    let measure label par =
        printfn "%s:" label
        Array.init benchmarkRuns (fun i ->
            let t = runOnce par
            printfn "  Run %d: %.2f s" (i + 1) t
            t)

    let seqTimes = measure "Sequencial" false
    let parTimes = measure "Paralelo" true
    let avg (a: float[]) = Array.sum a / float a.Length

    printfn ""
    printfn "Seq média: %.2f s" (avg seqTimes)
    printfn "Par média: %.2f s" (avg parTimes)
    printfn "Speedup: %.2fx" (avg seqTimes / avg parTimes)
    printfn ""

let fetchData () =
    let tH2, rH2 = Api.fetchReturns Api.dow30Tickers h2Start h2End
    Api.saveReturnsCsv csvPath tH2 rH2
    let tQ1, rQ1 = Api.fetchReturns Api.dow30Tickers q1Start q1End
    Api.saveReturnsCsv csvPathQ1 tQ1 rQ1

[<EntryPoint>]
let main _ =
    if fetchFromApi then fetchData ()
    if runBenchmark then runBenchmarkComparison ()
    let tickers, subset, weights = runOptimization ()
    if runBacktestQ1 then runBacktest tickers subset weights
    0
