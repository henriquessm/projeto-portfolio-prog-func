module Api

open System
open System.IO
open System.Net.Http
open System.Globalization

// Os 30 tickers do índice Dow Jones (mesma ordem do CSV original).
let dow30Tickers = [|
    "AAPL"; "AMGN"; "AMZN"; "AXP"; "BA";  "CAT"; "CRM"; "CSCO"; "CVX"; "DIS"
    "GS";   "HD";   "HON";  "IBM"; "JNJ"; "JPM"; "KO";  "MCD";  "MMM"; "MRK"
    "MSFT"; "NKE";  "NVDA"; "PG";  "SHW"; "TRV"; "UNH"; "V";    "VZ";  "WMT"
|]

let private culture = CultureInfo.InvariantCulture

// HttpClient único, reaproveitado (recomendação da Microsoft).
let private client =
    let c = new HttpClient()
    c.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Projeto2-FSharp)")
    c

// Baixa o CSV de preços diários de uma ação da Stooq.
// Formato esperado: Date,Open,High,Low,Close,Volume
// Devolve um array de (data, preço de fechamento) já ordenado por data.
let fetchPrices (ticker: string) (startDate: DateTime) (endDate: DateTime) : (DateTime * float)[] =
    let d1 = startDate.ToString("yyyyMMdd")
    let d2 = endDate.ToString("yyyyMMdd")
    let url =
        sprintf "https://stooq.com/q/d/l/?s=%s.us&d1=%s&d2=%s&i=d"
            (ticker.ToLower()) d1 d2
    let csv = client.GetStringAsync(url).Result
    let lines = csv.Split([| '\n'; '\r' |], StringSplitOptions.RemoveEmptyEntries)
    if lines.Length < 2 then
        failwithf "Sem dados para %s (resposta vazia da Stooq)" ticker
    lines
    |> Array.skip 1
    |> Array.choose (fun line ->
        let parts = line.Trim().Split(',')
        if parts.Length >= 5 then
            try
                let date = DateTime.ParseExact(parts.[0], "yyyy-MM-dd", culture)
                let close = Double.Parse(parts.[4], culture)
                Some (date, close)
            with _ -> None
        else None)
    |> Array.sortBy fst

// Baixa preços de todos os tickers, alinha pelas datas comuns a todos,
// e calcula retornos diários simples: r[t] = (p[t] - p[t-1]) / p[t-1].
// Devolve (tickers, matriz[dias, ações]).
let fetchReturns (tickers: string[]) (startDate: DateTime) (endDate: DateTime) : string[] * float[,] =
    printfn "Baixando %d tickers da Stooq (%s a %s)..."
        tickers.Length
        (startDate.ToString("yyyy-MM-dd"))
        (endDate.ToString("yyyy-MM-dd"))
    let all =
        tickers
        |> Array.map (fun t ->
            printf "  %s..." t
            let p = fetchPrices t startDate endDate
            printfn " %d dias" p.Length
            t, p)
    // Datas em comum a TODOS os tickers (interseção)
    let commonDates =
        all
        |> Array.map (fun (_, prices) -> prices |> Array.map fst |> Set.ofArray)
        |> Array.reduce Set.intersect
        |> Set.toArray
        |> Array.sort
    let nDays = commonDates.Length
    let nAssets = tickers.Length
    printfn "Dias em comum: %d" nDays
    // Matriz de preços alinhada por data
    let prices = Array2D.zeroCreate nDays nAssets
    for j in 0 .. nAssets - 1 do
        let _, tp = all.[j]
        let m = Map.ofArray tp
        for i in 0 .. nDays - 1 do
            prices.[i, j] <- m.[commonDates.[i]]
    // Retornos diários
    let nReturns = nDays - 1
    let returns = Array2D.zeroCreate nReturns nAssets
    for i in 0 .. nReturns - 1 do
        for j in 0 .. nAssets - 1 do
            returns.[i, j] <- (prices.[i + 1, j] - prices.[i, j]) / prices.[i, j]
    tickers, returns

// Salva uma matriz de retornos no formato CSV usado pelo projeto:
// primeira linha = tickers, demais linhas = retornos diários.
let saveReturnsCsv (path: string) (tickers: string[]) (returns: float[,]) =
    let nDays = Array2D.length1 returns
    let nAssets = Array2D.length2 returns
    use w = new StreamWriter(path)
    w.WriteLine(String.concat "," tickers)
    for i in 0 .. nDays - 1 do
        let row =
            [| for j in 0 .. nAssets - 1 ->
                 (returns.[i, j]).ToString("G17", culture) |]
            |> String.concat ","
        w.WriteLine(row)
    printfn "CSV salvo em: %s" path
