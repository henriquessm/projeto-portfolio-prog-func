module Api

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Globalization

let dow30Tickers = [|
    "AAPL"; "AMGN"; "AMZN"; "AXP"; "BA";  "CAT"; "CRM"; "CSCO"; "CVX"; "DIS"
    "GS";   "HD";   "HON";  "IBM"; "JNJ"; "JPM"; "KO";  "MCD";  "MMM"; "MRK"
    "MSFT"; "NKE";  "NVDA"; "PG";  "SHW"; "TRV"; "UNH"; "V";    "VZ";  "WMT"
|]

let private culture = CultureInfo.InvariantCulture

let private client =
    let c = new HttpClient()
    c.DefaultRequestHeaders.Add(
        "User-Agent",
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36")
    c

let fetchPrices (ticker: string) (startDate: DateTime) (endDate: DateTime) =
    let p1 = DateTimeOffset(startDate, TimeSpan.Zero).ToUnixTimeSeconds()
    let p2 = DateTimeOffset(endDate.AddDays(1.0), TimeSpan.Zero).ToUnixTimeSeconds()
    let url =
        sprintf "https://query1.finance.yahoo.com/v8/finance/chart/%s?period1=%d&period2=%d&interval=1d"
            ticker p1 p2
    let json = client.GetStringAsync(url).Result
    use doc = JsonDocument.Parse(json)
    let resultArr = doc.RootElement.GetProperty("chart").GetProperty("result")
    if resultArr.ValueKind = JsonValueKind.Null || resultArr.GetArrayLength() = 0 then
        failwithf "Sem dados para %s. Resposta: %s" ticker json
    let result = resultArr.[0]
    let timestamps = result.GetProperty("timestamp")
    let adjclose =
        result.GetProperty("indicators").GetProperty("adjclose").[0].GetProperty("adjclose")
    let nDays = timestamps.GetArrayLength()
    Array.init nDays (fun i ->
        let ts = timestamps.[i].GetInt64()
        let date = DateTimeOffset.FromUnixTimeSeconds(ts).UtcDateTime.Date
        let close =
            if adjclose.[i].ValueKind = JsonValueKind.Null then nan
            else adjclose.[i].GetDouble()
        date, close)
    |> Array.filter (fun (_, c) -> not (Double.IsNaN c))
    |> Array.sortBy fst

let fetchReturns (tickers: string[]) (startDate: DateTime) (endDate: DateTime) =
    printfn "Baixando %d tickers do Yahoo Finance..." tickers.Length
    let all =
        tickers
        |> Array.mapi (fun i t ->
            if i > 0 then System.Threading.Thread.Sleep(200)
            let prices = fetchPrices t startDate endDate
            printfn "  %s: %d dias" t prices.Length
            t, prices)
    let commonDates =
        all
        |> Array.map (fun (_, prices) -> prices |> Array.map fst |> Set.ofArray)
        |> Array.reduce Set.intersect
        |> Set.toArray
        |> Array.sort
    if commonDates.Length = 0 then
        failwith "Nenhuma data em comum entre os tickers."
    let priceMaps = all |> Array.map (fun (_, tp) -> Map.ofArray tp)
    let nDays = commonDates.Length
    let nAssets = tickers.Length
    let prices =
        Array2D.init nDays nAssets (fun i j -> priceMaps.[j].[commonDates.[i]])
    let returns =
        Array2D.init (nDays - 1) nAssets (fun i j ->
            (prices.[i + 1, j] - prices.[i, j]) / prices.[i, j])
    tickers, returns

let saveReturnsCsv (path: string) (tickers: string[]) (returns: float[,]) =
    let nDays = Array2D.length1 returns
    let nAssets = Array2D.length2 returns
    let header = String.concat "," tickers
    let rows =
        Array.init nDays (fun i ->
            Array.init nAssets (fun j -> (returns.[i, j]).ToString("G17", culture))
            |> String.concat ",")
    File.WriteAllLines(path, Array.append [| header |] rows)
