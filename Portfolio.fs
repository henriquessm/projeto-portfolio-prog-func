module Portfolio

// =====================================================================
// Funções puras: dado a mesma entrada, devolvem sempre a mesma saída.
// Não usam variáveis globais, não escrevem em arquivos, não imprimem.
// Isto permite paralelizar com segurança.
// =====================================================================

// Média de cada coluna de uma matriz (média do retorno diário de cada ação)
let columnMeans (m: float[,]) : float[] =
    let nDays = Array2D.length1 m
    let nAssets = Array2D.length2 m
    Array.init nAssets (fun j ->
        let mutable s = 0.0
        for i in 0 .. nDays - 1 do
            s <- s + m.[i, j]
        s / float nDays)

// Matriz de covariância dos retornos (entre cada par de ações)
let covariance (m: float[,]) : float[,] =
    let nDays = Array2D.length1 m
    let nAssets = Array2D.length2 m
    let means = columnMeans m
    let c = Array2D.zeroCreate nAssets nAssets
    for i in 0 .. nAssets - 1 do
        for j in 0 .. nAssets - 1 do
            let mutable s = 0.0
            for t in 0 .. nDays - 1 do
                s <- s + (m.[t, i] - means.[i]) * (m.[t, j] - means.[j])
            c.[i, j] <- s / float (nDays - 1)
    c

// Retorno anualizado da carteira: (média * w) * 252
let portfolioReturn (means: float[]) (w: float[]) : float =
    let mutable s = 0.0
    for i in 0 .. w.Length - 1 do
        s <- s + means.[i] * w.[i]
    s * 252.0

// Volatilidade anualizada: sqrt(wᵀ * C * w) * sqrt(252)
let portfolioVol (cov: float[,]) (w: float[]) : float =
    let n = w.Length
    let mutable s = 0.0
    for i in 0 .. n - 1 do
        for j in 0 .. n - 1 do
            s <- s + w.[i] * cov.[i, j] * w.[j]
    sqrt s * sqrt 252.0

// Sharpe Ratio (sem taxa livre de risco, conforme enunciado)
let sharpe (means: float[]) (cov: float[,]) (w: float[]) : float =
    let v = portfolioVol cov w
    if v > 0.0 then (portfolioReturn means w) / v else 0.0

// Gera um vetor de pesos aleatórios respeitando:
//   - long-only (todos >= 0)
//   - soma = 1
//   - cada peso <= 0.2 (limite de concentração)
// Estratégia: sorteia números uniformes, normaliza para somar 1.
// Se algum peso > 0.2, sorteia de novo (até 200 tentativas).
// Em último caso, faz cap em 0.2 e renormaliza.
let randomWeights (rng: System.Random) (n: int) : float[] =
    let rec tryGen attempt =
        let raw = Array.init n (fun _ -> rng.NextDouble())
        let s = Array.sum raw
        let w = Array.map (fun x -> x / s) raw
        if Array.forall (fun x -> x <= 0.2) w then w
        elif attempt >= 200 then
            let capped = Array.map (fun x -> min x 0.2) w
            let s2 = Array.sum capped
            Array.map (fun x -> x / s2) capped
        else
            tryGen (attempt + 1)
    tryGen 0

// Submatriz de retornos: pega apenas as colunas dos ativos escolhidos
let subReturns (returns: float[,]) (cols: int[]) : float[,] =
    let nDays = Array2D.length1 returns
    let k = cols.Length
    let result = Array2D.zeroCreate nDays k
    for i in 0 .. nDays - 1 do
        for j in 0 .. k - 1 do
            result.[i, j] <- returns.[i, cols.[j]]
    result

// =====================================================================
// Geração de combinações C(n, k): todas as formas de escolher k de n
// =====================================================================
let combinations (n: int) (k: int) : seq<int[]> =
    let rec gen start picked remaining =
        seq {
            if remaining = 0 then
                yield List.rev picked |> List.toArray
            else
                for i in start .. n - remaining do
                    yield! gen (i + 1) (i :: picked) (remaining - 1)
        }
    gen 0 [] k

// Gera todas as combinações de tamanho >= minK até n
let allCombinationsFrom (n: int) (minK: int) : seq<int[]> =
    seq {
        for k in minK .. n do
            yield! combinations n k
    }

// =====================================================================
// Avalia uma combinação: gera `numSims` vetores de pesos aleatórios
// e devolve o melhor Sharpe encontrado.
// Função PURA: mesma combinação + mesma seed -> mesmo resultado.
// =====================================================================
let evaluateCombination
    (means: float[])
    (cov: float[,])
    (numSims: int)
    (seed: int)
    (subset: int[])
    : int[] * float[] * float =
    let k = subset.Length
    // Extrai as médias e a matriz de covariância apenas dos ativos escolhidos
    let subMeans = Array.map (fun i -> means.[i]) subset
    let subCov = Array2D.init k k (fun i j -> cov.[subset.[i], subset.[j]])
    let rng = System.Random(seed)
    let mutable bestSharpe = System.Double.NegativeInfinity
    let mutable bestWeights : float[] = Array.zeroCreate k
    for _ in 1 .. numSims do
        let w = randomWeights rng k
        let s = sharpe subMeans subCov w
        if s > bestSharpe then
            bestSharpe <- s
            bestWeights <- w
    subset, bestWeights, bestSharpe
