module DataLoader

open System.IO

let loadReturns (path: string) =
    let lines = File.ReadAllLines(path)
    let tickers = lines.[0].Split(',')
    let dataLines = lines |> Array.skip 1 |> Array.map (fun l -> l.Split(','))
    let nDays = dataLines.Length
    let nAssets = tickers.Length
    let returns = Array2D.init nDays nAssets (fun i j -> float dataLines.[i].[j])
    tickers, returns
