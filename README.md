# Projeto 2 — Otimização de Carteira (Dow Jones 30)

Encontra a carteira do Dow Jones 30 que maximiza o **Sharpe Ratio anualizado**, em **F#**, com paralelismo. Restrição deste projeto: carteiras de **25 ativos ou mais** (em vez de exatamente 20 do enunciado original — reduz de 30 milhões para ~174 mil combinações).

## Como rodar


```powershell
cd C:\Users\hique\Documents\Progfunc\projeto-portfolio-prog-func
dotnet run -c Release
```

> Não esquece do `-c Release` — sem ele fica ~5-10× mais lento.

Com as configurações padrão, lê o `dow30_returns.csv`, gera as ~174k combinações, faz 1000 simulações por combinação em paralelo e imprime a melhor carteira.

## Configurações (topo do `Program.fs`)

Tudo é hardcoded. Pra mudar comportamento, edita as variáveis e roda de novo.

```fsharp
let minK        = 25       // mínimo de ativos por carteira
let numSims     = 1000     // simulações de pesos por combinação
let useParallel = true     // false = roda em modo sequencial

let fetchFromApi  = false  // baixa CSVs da Stooq antes
let runBenchmark  = false  // 5x sequencial + 5x paralelo, imprime speedup
let runBacktestQ1 = false  // aplica os pesos no Q1/2025
```

## Como funciona

O pipeline central é só isso:

```fsharp
combos
|> Array.Parallel.mapi evaluate     // paraleliza nas combinações
|> Array.maxBy (fun (_,_,s) -> s)   // pega a de maior Sharpe
```

`evaluateCombination` é uma **função pura**: pra cada subconjunto de ativos, faz N simulações de pesos aleatórios (respeitando long-only, soma=1, máximo 20%), calcula o Sharpe de cada um e devolve o melhor. Como é pura e cada combinação roda independente, o `Array.Parallel.mapi` paraleliza sem precisar de locks.

### Estrutura

| Arquivo          | Responsabilidade |
|------------------|------------------|
| `DataLoader.fs`  | Lê o CSV de retornos |
| `Portfolio.fs`   | Funções puras: retorno, volatilidade, Sharpe, pesos aleatórios, combinações |
| `Api.fs`         | Download de dados (Stooq, gratuito sem chave) |
| `Program.fs`     | Orquestra: fetch → benchmark → otimização → backtest |

## Requisitos cumpridos

- ✅ F# (linguagem funcional) → **B+**
- ✅ Paralelismo com funções puras (`Array.Parallel.mapi`)
- ✅ Carteira respeita long-only, soma=1, concentração máxima de 20%
- ✅ Combinatória sobre os 30 tickers do Dow Jones
- ✅ Dados do segundo semestre de 2025
- ✅ **Bônus** — Dados via API (Stooq): `fetchFromApi = true`
- ✅ **Bônus** — Backtest no Q1/2025: `runBacktestQ1 = true`
- ✅ **Bônus** — Comparação paralelo vs sequencial (5 runs cada): `runBenchmark = true`
