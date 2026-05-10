module DataLoader

open System.IO

let loadReturns (path: string) : string[] * float[,] =
    let lines = File.ReadAllLines(path)
    let tickers = lines.[0].Split(',')
    let nAssets = tickers.Length
    let nDays = lines.Length - 1
    let returns = Array2D.zeroCreate nDays nAssets
    for i in 0 .. nDays - 1 do
        let parts = lines.[i + 1].Split(',')
        for j in 0 .. nAssets - 1 do
            returns.[i, j] <- float parts.[j]
    tickers, returns
