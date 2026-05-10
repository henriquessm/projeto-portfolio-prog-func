module Portfolio

let columnMeans (m: float[,]) =
    let nDays = Array2D.length1 m
    let nAssets = Array2D.length2 m
    Array.init nAssets (fun j ->
        Array.init nDays (fun i -> m.[i, j]) |> Array.average)

let covariance (m: float[,]) =
    let nDays = Array2D.length1 m
    let nAssets = Array2D.length2 m
    let means = columnMeans m
    Array2D.init nAssets nAssets (fun i j ->
        let products =
            Array.init nDays (fun t ->
                (m.[t, i] - means.[i]) * (m.[t, j] - means.[j]))
        Array.sum products / float (nDays - 1))

let portfolioReturn (means: float[]) (w: float[]) =
    let mutable s = 0.0
    for i in 0 .. w.Length - 1 do
        s <- s + means.[i] * w.[i]
    s * 252.0

let portfolioVol (cov: float[,]) (w: float[]) =
    let n = w.Length
    let mutable s = 0.0
    for i in 0 .. n - 1 do
        for j in 0 .. n - 1 do
            s <- s + w.[i] * cov.[i, j] * w.[j]
    sqrt s * sqrt 252.0

let sharpe (means: float[]) (cov: float[,]) (w: float[]) =
    let v = portfolioVol cov w
    if v > 0.0 then (portfolioReturn means w) / v else 0.0

let randomWeights (rng: System.Random) (n: int) =
    let rec tryGen attempt =
        let raw = Array.init n (fun _ -> rng.NextDouble())
        let s = Array.sum raw
        let w = raw |> Array.map (fun x -> x / s)
        if Array.forall (fun x -> x <= 0.2) w then w
        elif attempt >= 200 then
            let capped = w |> Array.map (fun x -> min x 0.2)
            let s2 = Array.sum capped
            capped |> Array.map (fun x -> x / s2)
        else
            tryGen (attempt + 1)
    tryGen 0

let subReturns (returns: float[,]) (cols: int[]) =
    let nDays = Array2D.length1 returns
    Array2D.init nDays cols.Length (fun i j -> returns.[i, cols.[j]])

let combinations (n: int) (k: int) =
    let rec gen start picked remaining =
        seq {
            if remaining = 0 then
                yield List.rev picked |> List.toArray
            else
                for i in start .. n - remaining do
                    yield! gen (i + 1) (i :: picked) (remaining - 1)
        }
    gen 0 [] k

let allCombinationsFrom (n: int) (minK: int) =
    seq {
        for k in minK .. n do
            yield! combinations n k
    }

let evaluateCombination (means: float[]) (cov: float[,]) (numSims: int) (seed: int) (subset: int[]) =
    let k = subset.Length
    let subMeans = subset |> Array.map (fun i -> means.[i])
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
