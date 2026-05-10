# Projeto 2 — Otimização de Carteira (Dow Jones 30) em F#

Otimização da melhor carteira do índice Dow Jones 30 maximizando o **Sharpe Ratio anualizado**, implementado em **F#** (linguagem funcional) com paralelismo via `Array.Parallel.mapi`.

## O problema

Um *portfolio manager* quer descobrir qual é a melhor combinação de ações do Dow Jones 30 (e seus respectivos pesos) que maximiza o Sharpe Ratio anualizado, sujeito a:

- **long-only**: todos os pesos `w_i ≥ 0`
- **soma = 1**: a soma dos pesos é 100%
- **concentração máxima**: nenhum peso pode passar de 20% (`w_i ≤ 0.2`)
- **mínimo de 25 ativos por carteira** (ajuste deste projeto — ver abaixo)

## Por que 25 ativos ou mais?

O enunciado original pedia carteiras com exatamente 20 das 30 ações, o que gera `C(30,20) ≈ 30 milhões` de combinações. Multiplicando por 1 milhão de simulações de pesos por combinação, dá **30 trilhões** de simulações — inviável.

Com a restrição de **25 ativos ou mais**, o número de combinações cai para:

| k  | C(30, k)   |
|----|------------|
| 25 | 142.506    |
| 26 | 27.405     |
| 27 | 4.060      |
| 28 | 435        |
| 29 | 30         |
| 30 | 1          |
| **Total** | **174.437** |

Redução de **172×**.

## Estrutura do projeto

```
projeto-portfolio-prog-func/
├── Projeto2.fsproj         # arquivo de projeto (build)
├── DataLoader.fs           # leitura do CSV (única função que faz I/O)
├── Portfolio.fs            # funções puras: retorno, vol, Sharpe, pesos, combinações
├── Api.fs                  # download de dados (Stooq) - opcional
├── Program.fs              # ponto de entrada com configurações hardcoded
├── dow30_returns.csv       # retornos diários H2/2025
└── README.md
```

### Separação de responsabilidades

- **`DataLoader.fs`** — lê o CSV e devolve `(tickers, matriz de retornos)`.
- **`Portfolio.fs`** — só **funções puras**, sem I/O, sem variáveis globais. É o que permite paralelizar.
- **`Api.fs`** — download de dados sob demanda (Stooq, CSV gratuito sem chave de API).
- **`Program.fs`** — orquestra a execução. Todas as configurações estão hardcoded no topo.

### O pipeline funcional

```fsharp
combos
|> Array.Parallel.mapi evaluate   // paraleliza pelas combinações
|> Array.maxBy (fun (_,_,s) -> s) // pega a de maior Sharpe
```

A função `evaluateCombination` é **pura**. Cria seu próprio `Random` com seed determinística baseada no índice da combinação, então threads diferentes não interferem. Sem locks, sem race condition.

## Instalação

Você precisa do **.NET SDK 8.0**.

```powershell
# Windows
winget install Microsoft.DotNet.SDK.8
```
```bash
# macOS
brew install --cask dotnet-sdk
```
Linux: ver https://dotnet.microsoft.com/download

Confirme com `dotnet --version` (deve mostrar `8.x.x`).

## Como executar

Não tem argumento de linha de comando. **Tudo é configurado editando o topo do `Program.fs`**.

```powershell
cd C:\Users\hique\Documents\Progfunc\projeto-portfolio-prog-func
dotnet run -c Release
```

> O `-c Release` é **importante** — sem ele o código fica ~5-10× mais lento.

## Configurações (topo do `Program.fs`)

```fsharp
// --- Arquivos de dados ---
let csvPath   = "dow30_returns.csv"
let csvPathQ1 = "dow30_returns_q1.csv"

// --- Parâmetros do problema ---
let minK        = 25
let numSims     = 1000
let useParallel = true

// --- Ações opcionais (rubrica) ---
// Ligue as TRÊS abaixo para alcançar nota A:
let fetchFromApi  = false
let runBenchmark  = false
let runBacktestQ1 = false
```

## Como atingir a nota A

A rubrica do enunciado é:

| Nível | Critério |
|-------|----------|
| B+    | Linguagem funcional (F#) ✓ já atingido |
| +½    | Dados via API |
| +½    | Backtest no Q1/2025 |
| +½    | Comparação paralelo vs sequencial (≥5 execuções cada) |

Com **B+** e os **três bônus de ½ conceito**, a nota final é **A** (B+ → A- → A).

Para gerar tudo automaticamente, edite o topo do `Program.fs`:

```fsharp
let fetchFromApi  = true   // bônus 1: dados via API
let runBenchmark  = true   // bônus 2: 5x sequencial + 5x paralelo
let runBacktestQ1 = true   // bônus 3: aplica pesos no Q1/2025
```

E rode:

```powershell
dotnet run -c Release
```

Isso vai:
1. Baixar H2/2025 e Q1/2025 da Stooq (gera `dow30_returns.csv` e `dow30_returns_q1.csv`)
2. Rodar o benchmark: 5 execuções sequenciais + 5 execuções paralelas, imprimindo tempos + speedup
3. Rodar a otimização principal e imprimir a melhor carteira
4. Aplicar essa carteira nos retornos do Q1/2025 (backtest out-of-sample)

> Dica: o benchmark usa `benchmarkSims = 200` (menor que `numSims = 1000`) para caber em tempo razoável. São 10 execuções no total (5 + 5), e cada uma roda as 174k combinações.

## Saída esperada (modo nota A)

```
==================================================
  Baixando 30 tickers da Stooq (2025-07-01 a 2025-12-31)...
  AAPL... 126 dias
  AMGN... 126 dias
  ...
==================================================
  BENCHMARK - Paralelo vs Sequencial
==================================================
Combinações          : 174437
Simulações/combinação: 200
Execuções por modo   : 5
Núcleos lógicos      : 8
---------------------------------------------------
Modo SEQUENCIAL:
  Run 1/5 ... 42.13 s
  Run 2/5 ... 41.88 s
  Run 3/5 ... 42.01 s
  Run 4/5 ... 42.23 s
  Run 5/5 ... 41.95 s

Modo PARALELO:
  Run 1/5 ... 7.21 s
  Run 2/5 ... 6.98 s
  Run 3/5 ... 7.08 s
  Run 4/5 ... 7.14 s
  Run 5/5 ... 7.02 s

---------------------------------------------------
                    Min       Média     Máx
Sequencial         41.88 s    42.04 s    42.23 s
Paralelo           6.98 s     7.09 s     7.21 s
---------------------------------------------------
Speedup (médio)    : 5.93x
Speedup (best run) : 6.00x
==================================================
... (otimização e backtest abaixo) ...
```

(Valores acima são ilustrativos — os números reais dependem do hardware.)

## Cenários alternativos

| O que quero | Como configurar |
|-------------|-----------------|
| Otimização rápida só pra ver funcionando | Tudo `false` (padrão) |
| Mais preciso, ~10× mais lento | `numSims = 10000` |
| Comparar paralelo vs seq, mas só na otimização | `useParallel = false`, rodar, anotar tempo; depois `useParallel = true` e rodar de novo |
| Versão original do enunciado (20 ativos) | `minK = 20` (vai demorar MUITO) |

## Formato do CSV

Primeira linha: tickers separados por vírgula.
Demais linhas: retornos diários (já calculados, em decimal).

```
AAPL,AMGN,AMZN,...,WMT
0.0222,0.0217,-0.0024,...,-0.0064
0.0052,0.0046,0.0158,...,0.0076
...
```

## Conceitos funcionais aplicados

- **Funções puras**: `portfolioReturn`, `portfolioVol`, `sharpe`, `randomWeights`, `evaluateCombination` — determinísticas e sem efeitos colaterais.
- **Imutabilidade**: arrays tratados como dados; nenhuma função muda os argumentos.
- **Pipeline com `|>`**: geração → avaliação → seleção.
- **`map` paralelo**: `Array.Parallel.mapi` aplica a função pura em todas as combinações simultaneamente.
- **Sequências preguiçosas**: `combinations` gera sob demanda com `seq { ... }`.
