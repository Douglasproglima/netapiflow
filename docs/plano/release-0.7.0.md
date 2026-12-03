# O release da `0.7.0`: a checklist, passo a passo (D-337)

**Estado em 03/12/2026: publicada, e o release está completo, do passo 1 ao 20 (D-365).** A tag `v0.7.0` está no `0e071d6`,
o squash da #612 na `main`. Os 9 pacotes estão no nuget.org, e a página de Release está no ar. O back-merge (#616, merge
commit `a886843`) entrou no `develop`, o site saiu com a `0.7.0` (`netapiflow-site#4`, squash `3127a7e`), e o passo 20 entrou
pela #617 (squash `6d3e4e0`). A Planejadora escreveu a checklist a partir da régua do D-318 e do `versao-0.7.0.md`, e a
auditoria a aprovou em 30/11/2026, com três acertos (D-337).

Quem segue: a `AUDITORIA`, com a `EXECUTORA-RELEASE` nos passos de código (D-272). Esta página junta a skill `/release`
(`.claude/skills/release/SKILL.md`) com o que é específico da `0.7.0`, e o molde é o `release-0.6.0.md`. Em conflito, vale a
skill para o passo e esta página para o que a `0.7.0` muda. Nenhum passo público (push, PR, merge, tag, Release) sem a
confirmação de quem pediu.

## Antes de abrir a branch: os portões

| # | Portão | Quem confere |
|---|---|---|
| 1 | A fila de fases fechada: 72 (fechada, D-326), 73, 74, 75 e 76 (esta no repositório do site). Cada uma com a revisão da Planejadora no regime mínimo (`/revisar-fase`, D-272), o fechamento da auditoria com o pacote real, a linha em `decisoes.md` e a linha no `README.md` do plano | A auditoria fecha, e a Planejadora registra |
| 2 | **D-318, item 1.** As matrizes de autorização, de integrações e de `PathBase` e proxy, e o mapa de cobertura do CI, atualizadas pelo que entrou na `0.7.0`. Já medido pela auditoria, para não refazer: **integrações**, dois hosts no mesmo processo (pacote `0.7.0-audit.5`, 30/11/2026), em que o passo de autorização deixou de duplicar e o host com a opção desligada ficou limpo; **autorização**, o `/flow/mcp` em `Production` só com o MCP (`0.7.0-audit.6`, 30/11/2026), com `GET` 405, `POST` 404, `PUT` 405 e `DELETE` 405, igual à `0.6.0` e ao README (D-335); **`PathBase` com reexecução** (`0.7.0-audit.4`, 30/11/2026), sem regressão | A auditoria |
| 3 | **D-318, item 2, o núcleo fixo,** refeito inteiro com o pacote real do `develop` do corte, mudando ou não. Entram: o quick start no `net10.0` e no `net8.0`, colado na ordem; todas as telas do painel e da demo num navegador, nos dois temas e em 390 px, com os estados novos "Cancelado" (73.6) e, na demo, "Não executado" e "Cancelado" (75.3); `Host` e `Origin`, os cabeçalhos e o 404 em `Production`; o banco real com o filtro e o reinício, que desde a Fase 72 é o job `real-package` (D-326); a comparação com a `0.6.0`; e o board da Miro nos dois idiomas, aberto sem login, batendo com o `docs/architecture.md` (D-328). O roteiro passo a passo está na seção "O roteiro do núcleo fixo", logo abaixo (D-343) | A auditoria |
| 4 | **D-318, item 3, só se a API pública mudou.** Os nove `PublicAPI.Unshipped.txt` só com `#nullable enable` no corte. Em 30/11/2026, no `develop` `4d02f47`, estão assim. Se uma linha entrar, a auditoria decide se é mudança de API e se o inventário completo vira portão | A auditoria |
| 5 | A política de Trusted Publishing do nuget.org continua apontando para este repositório e para o `release.yml` (tarefa 7.7) | O dono, pelo relato da auditoria |
| 6 | O `develop` com os 8 checks verdes no head, e `git status` limpo | A `EXECUTORA-RELEASE` |
| 7 | O `[Unreleased]` do `CHANGELOG.md` lido contra o que entrou. `### Fixed` para os itens 52, 45, 47, 53 e 48 (já estão lá), para o 78 (73.7, D-341) e para os da 75 (60, 40 e 72). `### Changed` para o 51 e o 46, com a mudança do SSE e da contagem de erro por componente (D-332). `### Added` para o teclado (39) e para a referência do "Não executado" (81, D-355). O item 44 não tem linha (D-333). Cada linha do `expected-differences.json` tem a frase dela no `CHANGELOG` (D-310 e D-315) | A auditoria |
| 8 | **O custo.** A medida em três pontos da D-331 registrada, com o par `0.6.0` contra `0826758`: feita pela auditoria em 30/11/2026, e vale para o middleware e o roteamento, não para o fechamento de passo (D-340). O arquivo novo de `docs/benchmarks/` da 74.0, medido com o harness consertado, que grava os passos, e a frase do custo do README e a do site sustentadas por ele (D-334 e D-340) | A auditoria |
| 9 | Advisories: nenhum previsto. Se um achado de segurança aparecer no ciclo, a severidade é do dono, e esta lista ganha o passo, como na `0.6.0` | A auditoria e o dono |

**O registro dos portões (02/12/2026),** pelo relato da auditoria:

- **Passaram o 1, o 2, o 3, o 4, o 5, o 7, o 8 e o 9** (D-359, D-360 e D-361). O 1: as Fases 72 (D-326), 73 (D-348), 74 (D-354), 75
  (D-358) e 76 (D-338, no site) estão fechadas. O 2: o anexo cobre as 23 PRs de código desde o back-merge da `0.6.0`
  (`a35ebb7`), conferidas por first-parent. O 3: o núcleo fixo, com o `0.7.0-audit.21` do `develop` em `bb4034d`. O 8: o
  custo fechou com a Fase 74, e a frase do site muda no passo 18. O 9: nenhum achado de segurança, então nenhum advisory.
- **O 6 é da `EXECUTORA-RELEASE`, no corte.** A `EXECUTORA-RELEASE` é a `EXECUTORA-0.7.0` (D-272, D-361). Hoje o `bb4034d` está com todos os checks verdes (run `46990227418`), e o
  `d093fbd` também.
- **O 5, o Trusted Publishing:** o dono confirmou que a política do nuget.org continua apontando para este repositório e
  para o `release.yml` (D-361).

**A tag sai em 03/12/2026, com o dono presente,** e o `CHANGELOG.md` com `## [0.7.0] - 2026-12-03` (D-361). A
`EXECUTORA-RELEASE` pode empurrar a `release/0.7.0` e abrir a PR para a `main` antes, e o merge e a tag ficam para o dia,
com o dono (D-362). Do corte do
`release/0.7.0` ao back-merge, nenhuma PR que mexa no `CHANGELOG.md` entra no `develop` (D-315). As de `docs/plano/` podem
entrar. O texto da página de Release está aprovado pelo dono (D-362).

**Em 03/12/2026 (D-363):** a #608 entrou na `main` às 08:56, squash `dae8c1d`. O CI da `main` passou, e o Dependabot aceitou
a configuração nova (passo 9). A tag espera a conferência de coerência das docs e a PR que a corrige (passos 10 e 11).
A #610, a PR de docs, entrou na `main` com o squash `dc87f79`. Depois, o dono decidiu que "o que agrega valor entra na
0.7.0" (D-364), e os itens 84, 85 e 87 do roadmap, de texto, entram pela #612 (`release/0.7.0-docs-2`). A #612 entrou na
`main` com o squash `0e071d6`. A Planejadora sincronizou o board da Miro com ele em 03/12/2026, nos dois idiomas, conferido
com um print sem login de cada um.

**O passo 10 e o 11 (03/12/2026):** a auditoria conferiu o board com prints sem login dos quatro quadros, a 1920x1300. Os
fluxogramas em inglês e em português batem com as 22 setas do Mermaid em `0e071d6`. Os seis textos que citam o commit dizem
`0e071d6`, e o diff do `docs/architecture.md` entre o subtítulo e o release é zero. A tag `v0.7.0`, anotada, saiu sobre o
`0e071d6` às 13:52 UTC, com a confirmação do dono. O `release.yml` é o run `47120306286`.

**Os passos 12 a 20 (03/12/2026),** pelo relato da auditoria (D-365):

- **12 e 13.** A tentativa 1 do run `47120306286` falhou no passo que abre o painel num navegador real ("The browser did not
  open its debugging port 35123 in 30000 ms"). Foi uma falha do runner, e nada foi publicado. A auditoria reexecutou só o
  job que falhou, como manda o passo 12. A tentativa 2 passou, com o `real-package`, o `comparison` e o `pack-and-publish`
  verdes e 27 linhas "Your package was pushed".
- **14.** Os 9 pacotes em `0.7.0` no nuget.org, os 8 satélites pedindo `[0.7.0]`, README e ícone em todos, e o núcleo só
  com a `FrameworkReference`. O README publicado do `NetApiFlow.Testing` diz "three times", e o dos storages traz o `503`. O
  PDB do núcleo é servido pelo symbols.nuget.org.
- **15.** Um app novo, com `nuget.config` limpo e cache próprio: o `net10.0` com o bloco `quickstart:program` colado inteiro,
  e o `net8.0` com o template e a nota do `OpenApiDocumentPath`. Os dois compilam com 0 aviso e 0 erro. O painel mostra
  `v0.7.0` e a trace com o passo `Endpoint`, o Runner lista o endpoint, e o console não tem erro.
- **16.** O cache global sem nenhuma pasta `0.7.0*`, e as pastas de sonda removidas.
- **17.** A página de Release no ar às 14:37 UTC, como a mais recente, com a abertura aprovada, as 8 linhas do "check these
  first" e o `[0.7.0]` do `CHANGELOG.md`, no molde da `v0.6.0`.
- **18.** O site conferido servido como o GitHub Pages: o custo da `0.7.0` (15 a 55), sem "13 a 14" e sem o chip de
  `Timeout`, o SqlClient no cartão, a demo com `v0.7.0`, 33 traces, o "Não executado" com a linha da referência e o
  "Cancelado", e 390 px sem rolagem horizontal. O `netapiflow-site#4` entrou com o ok do dono, squash `3127a7e`.
- **19.** A #616 entrou como merge commit, `a886843`, com os pais `48f8a66` e `d39a749`. Os conflitos vieram do merge-base
  `2175e57`, e cada arquivo foi pego inteiro do lado certo. As branches `release/0.7.0` e `chore/back-merge-0.7.0` saíram.
- **20.** A #617 entrou, squash `6d3e4e0`: o `previous-published-version.txt` em `0.7.0`, o `expected-differences.json` em
  `[]`, e a comparação com 22 cenários, 0 diferenças e 0 esperadas. Os `PublicAPI.Unshipped.txt` estavam vazios, sem nada
  a mover.

## O roteiro do núcleo fixo (portão 3, D-343)

Pedido da auditoria, para ela executar sem montar nada na hora. Junta as receitas que já funcionaram: o `testing.md`, o
`design-quality.md`, o `board-miro.md`, o fechamento da Fase 72 (D-326) e a seção 7 do guia de passagem das sessões. Cada
bloco diz o que **o CI já cobre** e o que é **manual**. O pacote é o `0.7.0-audit.<N>` do `develop` do corte, nunca o número
real (D-153 e D-174).

### 0. O pacote e o app

- `dotnet pack NetApiFlow.slnx -c Release -p:Version=0.7.0-audit.<N> -o <scratchpad>/feed`, com um `<N>` novo. Antes, num
  worktree novo, `npm ci && npm run build` em `src/NetApiFlow.Dashboard/ClientApp`.
- Um app por TFM no scratchpad (`dotnet new webapi -f net10.0` e `dotnet new webapi -f net8.0`), cada um com o `nuget.config`
  da seção 7 do guia: `<clear />`, a fonte local `../feed`, o nuget.org e `globalPackagesFolder` em `../packages`. O cache
  global da máquina não é tocado.
- No Git Bash, `MSYS_NO_PATHCONV=1` em todo argumento que começa com `/`, e caminhos no formato Windows para o `dotnet`.
  Nunca `curl -o /dev/null` com essa variável. `dotnet run --no-launch-profile`, para a porta não vir do `launchSettings`.

### 1. O quick start, colado na ordem do leitor

**O CI cobre o `net10.0`:** o job `real-package / real-package` cria um `dotnet new webapi -f net10.0`, cola os blocos do README
na ordem (`scripts/build-user-app.mjs`) e compila com 0 aviso. **Manual: o `net8.0`, e o `net10.0` refeito com o pacote do
corte.**

- **`net10.0`.** Os blocos do `README.md`, marcados para o job: `quickstart:packages` (os dois `dotnet add package`, aqui com
  `--version 0.7.0-audit.<N>`), depois `quickstart:program`, que substitui o `Program.cs` inteiro, e depois
  `quickstart:registrations`, antes do `builder.Build()`, com as classes `IOrderService`, `OrderService`,
  `IOrderRepository` e `OrderRepository` mínimas que o leitor já teria. Compila com 0 aviso.
- **`net8.0`, com Swashbuckle.** Mantém o `Program.cs` do modelo. Entram os `using` do `quickstart:program` no topo, a linha da
  nota do `net8.0` (`AddNetApiFlow(options => options.OpenApiDocumentPath = "/swagger/v1/swagger.json")`), o
  `AddNetApiFlowDashboard()`, o `MapNetApiFlowDashboard()`, o `MapGet("/hello", ...)` e o `quickstart:registrations`. O
  `AddOpenApi()` e o `MapOpenApi()` ficam de fora. Compila com 0 aviso.
- **O que precisa aparecer**, nos dois, em `Development`: o `GET /hello` respondido, e em `/flow/history` a trace `GET /hello`
  com o passo `Endpoint`. O Runner (`/flow/runner`) lista o `GET /hello` (no `net8.0` também o `GET /weatherforecast` do
  modelo, e no `net10.0` também o `/openapi/{documentName}.json`) e o envia. No fechamento da Fase 72 foi assim nos dois TFMs (D-326).
- **O log calado (73.7, item 78).** Num dos dois apps, acrescentar `builder.Logging.ClearProviders()` e repetir: a trace do
  `GET /hello` tem o passo `Endpoint`, e não zero passos.

### 2. As telas do painel e da demo

**O CI cobre pouco:** o `verify-live-panel.mjs` abre o painel num navegador e confere que uma trace em andamento desenha os
passos esperados como "aguardando" e que, depois, os que não rodaram aparecem como "não executado". **Manual: todas as telas,
nos dois temas e nos dois tamanhos.**

- **O navegador:** o `playwright-core` com o Edge, como na seção 7 do guia, ou o Playwright MCP se estiver livre. Tema por
  `emulateMedia({ colorScheme })`, tamanho por `viewport`: `1440x900` e `390x844`.
- **A sonda de cada execução** (`design-quality.md`): a largura igual à pedida, o `prefers-color-scheme` igual ao tema e o
  `app-root` renderizado (`innerHTML` com mais de 1000 caracteres). Sem a sonda, a execução não vale.
- **O que cada tela tem de mostrar:** nenhum erro no console, nenhuma resposta 4xx ou 5xx na rede e nenhuma rolagem horizontal
  (`scrollWidth` não passa do `innerWidth`). Zero no console não prova nada sozinho, e a rede confere que a resposta veio.
- **As sete telas do painel:** o Fluxo com uma trace aberta (`/flow/?trace=<id>`, a URL final depois do redirecionamento de
  `/flow?trace=`), o Histórico (`/flow/history`), os Componentes (`/flow/components`), o Runner (`/flow/runner`), a Arquitetura
  (`/flow/architecture`), os Insights (`/flow/insights`) e o diff (`/flow/diff`, com duas execuções escolhidas).
- **As mesmas sete telas na demo construída** (`npm run build:demo`), servida com `Cache-Control: no-store` e fallback de SPA
  (o `serve-spa.py` de `tests/manual-verification/Fase68AcessibilidadeVerification`, em `localhost:4871`). Conferir no
  navegador qual `main-*.js` carregou contra o `ls dist/demo/browser`.
- **O detector Impeccable** nas telas que mudaram na `0.7.0`, contra a demo estática ou por CDP contra o host vivo
  (`design-quality.md`): zero `low-contrast` e zero `undersized-ui-text`, nos dois temas e nos dois tamanhos. O job
  `visual-quality` do CI não prova isso: ele termina com `|| true` e não troca de tema. A prova é a matriz manual (D-359).
- **O teclado:** o roteiro de Playwright só com o teclado que a Fase 75 deixou em
  `tests/manual-verification/Fase75TecladoVerification/` (#588), nos dois temas.

**Onde cada estado novo da `0.7.0` tem de aparecer:**

| Estado | Tarefa | Onde conferir | Como provocar |
|---|---|---|---|
| A requisição sem endpoint, ao vivo, como `(unmatched)` | 73.3 | No host vivo: o Fluxo, na lista ao vivo, com o selo "Ao vivo" e "Em execução"; e `curl http://localhost:<porta>/flow/api/traces/live` | Um middleware terminal lento num ramo, como o do cenário `slow-request-in-a-terminal-middleware` do `tests/real-package/comparison-app`: `app.Map("/terminal", branch => branch.Run(...))`, com um `Flow.Step` que espera uns segundos lá dentro. Enquanto a requisição a `/terminal` roda, ela aparece com o passo. Um terminal **antes** de um `UseRouting` explícito continua aparecendo só no fim |
| O passo "Cancelado", neutro e sem vermelho | 73.6 | No host vivo: o Fluxo (o nó do grafo e a cascata da gaveta) e o diff; o Histórico mostra a trace como `Cancelled` | Um endpoint que espera dentro de um passo e um cliente que aborta no meio (um `curl --max-time 1` num endpoint que leva 5 s). Um `HttpClient` que estoura o próprio tempo limite continua "Erro" |
| Os passos com o log calado | 73.7 | No host vivo: o Histórico e o Fluxo do `GET /hello`, com o passo `Endpoint` | O app do bloco 1 com `builder.Logging.ClearProviders()` |
| O "Não executado" na demo | 75.3 | Na demo construída: o Fluxo da trace do endpoint de retorno antecipado | Abrir a trace dele na demo |
| O "Cancelado" na demo | 75.3 | Na demo construída: o Fluxo da trace em que o cliente abortou | Abrir a trace dele na demo |
| A demo com 33 traces | 75.3 (#590) | `node scripts/verify-built-demo.mjs --directory src/NetApiFlow.Dashboard/ClientApp/dist/demo/browser` | O script diz 33 de 33 traces e 6 de 6 telas, sem erro. Na `0.6.0` eram 26 traces |
| O alerta do storage sem tabelas | 75.2 (#589) | No host vivo com o PostgreSQL: o alerta (`role="alert"`) no alto do Histórico, nos dois temas, em 1440 e em 390, e o `503` com o `type` no `curl` de `/flow/api/traces` | Um banco vazio e `AddNetApiFlowPostgreSqlStorage(..., options => options.AutoCreateSchema = false)`. Depois de rodar o `schema.sql`, a mesma tela volta e o alerta some, sem reiniciar. O botão de limpar também dá o `503` (#595). O job do banco real não tem esse cenário |
| A referência do "Não executado" | 75.4 (#593) | Na demo construída e no host vivo: o painel de detalhes do Fluxo, nos dois temas e em 390 | Abrir a trace do retorno antecipado (`/summary?cached=true`). A linha diz com qual execução os passos foram comparados, e o link abre essa execução |
| A escolha de outra referência e os avisos da D-357 | 75.4 (#596) | O mesmo painel, nos dois temas e em 390 | "Escolher outra execução" e uma da lista: a URL ganha o `reference=`, o texto diz que a referência foi escolhida, e recarregar a mantém. Um `reference=` de uma trace apagada dá "não existe mais", e um de outra rota dá o aviso de referência inválida. Os dois avisos ficam na tela depois que a URL perde o parâmetro. Trocar de trace tira o `reference=` |

### 3. `Host` e `Origin`, os cabeçalhos e o 404 em `Production`

**O CI cobre no `net10.0`** (`scripts/package-scenarios.mjs`, no job `real-package / real-package`): o `Host` e o `Origin`
alheios com 403 e o próprio com 200; os cabeçalhos de segurança na página, na API e na recusa, sem `unsafe-inline` no
`script-src`; o painel e o MCP com 404 em `Production` sem autorização, e o `Origin` alheio com 403 ali; o cabeçalho de trace em
cada ambiente. **Manual: os mesmos comandos com `curl`, nos dois apps do bloco 1.** Nunca com o `fetch` do Node, que descarta o
`Host` sem avisar e já deu um 200 falso (D-326, `testing.md`).

Em `Development`:

```bash
curl -s -i -H "Host: evil.example" http://localhost:<porta>/flow/api/config | head -1                # 403
curl -s -i -H "Origin: http://evil.example" http://localhost:<porta>/flow/api/config | head -1       # 403
curl -s -i http://localhost:<porta>/flow/api/config | head -1                                        # 200
curl -s -i http://localhost:<porta>/flow/ | grep -i -E "content-security-policy|x-frame-options|x-content-type-options"
```

A página tem `Content-Security-Policy`, `X-Frame-Options: DENY` e `X-Content-Type-Options: nosniff`.

Em `Production` (`ASPNETCORE_ENVIRONMENT=Production`), sem autorização configurada:

```bash
curl -s -i http://localhost:<porta>/flow/ | head -1              # 404
curl -s -i http://localhost:<porta>/flow/api/traces | head -1    # 404
curl -s -i -X POST http://localhost:<porta>/flow/mcp | head -1   # 404 com o MCP instalado, 405 sem ele
curl -s -i http://localhost:<porta>/hello | head -1              # 200
```

Os resultados batem com a `0.6.0` publicada no mesmo app (D-326). O `GET` em `/flow/mcp` com o painel em `/flow` dá 404, e só
com o MCP, sem o painel, dá 405 (D-335). O `POST /flow/mcp` dá 404 só com o MCP instalado. Sem o pacote MCP, qualquer método que não seja `GET` num caminho do painel dá 405, o 405 do roteamento que a D-333 aceitou, igual à `0.6.0` publicada: a auditoria comparou 24 combinações de método e caminho no portão 3 da `0.7.0` (D-359).

### 4. O banco real

**O CI cobre, e é só conferir** (D-326): o run do `CI` no `develop` do corte
(`gh run list --branch develop --workflow CI --limit 1`), o job `real-package / real-package`, o passo "Walk the database
scenarios on PostgreSQL and SQL Server against both". Os quatro cenários por banco (`several-commands`, `filters`, `restart` e
`schema-script`) passam no build novo, e os três primeiros também na `0.6.0` publicada. O `schema-script` roda só no build
novo, porque o `schema.sql` não vai no `.nupkg`. Ficam fora do job o runner do windows e o `net8.0`, e isso fica dito no
registro. O banco sem tabelas (o `503` da #589) também não está no job, e se confere à mão, no bloco 2.

### 5. A comparação com a `0.6.0`

**O CI cobre, e é só conferir:** o job `real-package / comparison` do mesmo run. O log diz quantos cenários rodaram e quantas
diferenças apareceram, e toda diferença tem de estar no `tests/real-package/expected-differences.json`, com a frase dela no
`CHANGELOG.md`. **Os números no corte:** os do `expected-differences.json` do commit do corte. A conta de hoje, com o
código da Fase 73 inteiro: a #575 (73.6) deixou 22 cenários e 10 diferenças, todas esperadas (o `SUMMARY` do job no run
`46773313133`). O que vale é o arquivo do corte e o log do job. O `comparison` roda só no `net10.0`.

### 6. O board da Miro

**Manual** (`board-miro.md`, D-328):

- `git diff <commit do subtítulo>..<commit do corte> -- docs/architecture.md` sem mudança nos blocos Mermaid nem na seção
  "Components". O commit do subtítulo é o que o board cita no topo de cada idioma.
- Um print de cada idioma num navegador sem login (Playwright, `1920x1300`, a URL do board com `?moveToWidget=<id do quadro>`
  e 12 s de espera), com os nós e as setas comparados com o Mermaid. Os ids dos quatro quadros estão no `board-miro.md`. Os
  prints vão para `.playwright-mcp/`, e cada um apaga só os próprios arquivos.
- Se o diff ou o print falhar, a tag espera a Planejadora sincronizar o board.

### O que o roteiro não cobre

IIS in-process, HTTP.sys e um proxy reverso de verdade (a matriz de `PathBase` e proxy do portão 2 diz o que já foi medido),
o runner do windows nos jobs do pacote real, e o `net8.0` na comparação e no banco real.

## Os passos

### A. A `EXECUTORA-RELEASE`, na branch `release/0.7.0` (passos 1 a 9 da skill)

1. `git status` limpo em `develop`, `git pull --ff-only`, e a versão confirmada: `0.7.0` (minor, pré-1.0, sem quebra de API,
   D-320).
2. **O teste com o pacote real (D-176), antes de abrir a branch.** Pacote empacotado de verdade com
   `-p:Version=0.7.0-verify.<n>` (nunca `0.7.0`, D-153 e D-174), em `tests/manual-verification/`: `AddNetApiFlow()` sem
   lambda, em `Development`, com storage real e uma requisição real. Mais o caminho do usuário (D-186): um `dotnet new webapi`
   novo, o README ao pé da letra no `net10.0` e no `net8.0`, e cada tela do painel e da demo num navegador de verdade.
3. `git switch -c release/0.7.0`. No `CHANGELOG.md`, a seção `## [Unreleased]` vira `## [0.7.0] - <data da tag>`, e
   `## [Unreleased]` fica sem subseção.
4. `<Version>` em `Directory.Build.props` para `0.7.0`, e no mesmo commit o `"version"` de
   `src/NetApiFlow.Dashboard/ClientApp/src/assets/demo-fixtures/config.json` (o `DemoFixtureVersionTests` deixa a PR vermelha
   se divergirem).
5. `dotnet pack NetApiFlow.slnx -c Release`: os 9 pacotes, `.nupkg` e `.snupkg`, com `0.7.0` no nome. Contar os 9. Ninguém
   restaura desses `.nupkg` (D-153).
6. **O que NÃO se mexe antes da tag.** `tests/real-package/previous-published-version.txt` fica em `0.6.0`, e
   `expected-differences.json` fica **cheio**, porque o `comparison` roda na tag e é `needs` da publicação (D-260). Não existe
   `CompatibilitySuppressions.xml` no repositório (conferido em `4d02f47`). Se um aparecer no ciclo, a PR que o trouxe diz por
   quê, e ele sai no passo 20.
7. Parar. Push e `gh pr create --base main` só com a confirmação explícita de quem pediu.

### B. A `AUDITORIA`, a PR para a `main`

8. A PR roda os checks. A `main` exige os 8 desde a `0.6.0` (D-261, D-262 e D-270). Se o teste instável conhecido falhar no
   `build-test` do windows (item 11 do roadmap), reexecuta-se o job. Merge em squash, com o título `0.7.0` ou em Conventional
   Commits (`pr-lint.yml`). **O merge só depois de o dono ver o conteúdo da PR e dar o ok** (D-363). Uma pergunta de status
   não é o ok, e a exceção do D-109 não vale para a `main`. A regra nasceu da #608, que entrou antes de o dono ver o que
   entrava.
9. **O `dependabot.yml` passa a valer.** O Dependabot lê a `main`, então o `NetApiFlow*` no `ignore` (item 70, Fase 72) só vale
   depois deste merge. Conferir que a configuração foi aceita. A partir daqui, a nota do `dependencies.md` sobre fechar à mão
   a PR que suba o `NetApiFlow` do `Fase59DesempenhoVerification` deixa de ser necessária, e a Planejadora a tira.

### C. A tag e o `release.yml`

10. **Antes da tag, duas conferências.**
    - **A coerência das docs com a `0.7.0`** (D-363), decisão do dono: o README em inglês e em português, os READMEs dos
      pacotes, o `docs/architecture.md`, o `docs/benchmarks/0.7.0.md` e o site, lidos contra a seção `[0.7.0]` do
      `CHANGELOG.md`, frase a frase nos trechos sobre o que mudou. A auditoria a fez em 03/12/2026, com a `main` em
      `dae8c1d`. No README, quatro pontos: o passo de banco que o cliente cancela fica `Error` com o SqlClient direto,
      porque o driver avisa com `SqlException` (medido com SQL Server real, nos drivers `5.2.2` e `6.1.8`), e o README diz
      `Cancelled`; a lista do que vira `Cancelled` está incompleta; falta o `503` do storage sem tabelas; e "never drawn
      with steps of a later execution" deixou de valer com a escolha da referência. Mais os números da seção de
      desempenho, os códigos internos do plano no `docs/benchmarks/0.7.0.md` e o "more than twice" contra o exemplo com 3
      no README do `NetApiFlow.Testing`. A `EXECUTORA-RELEASE` corrige numa PR de docs, `release/0.7.0-docs`, para a
      `main`. A auditoria a revisa e mostra o diff ao dono, e faz o merge com o ok dele. A #610 entrou com o squash
      `dc87f79`, com o item 86 do roadmap (o `503` nos READMEs dos storages, D-363). Os itens 84, 85 e 87, de texto, entram
      por uma segunda PR, a #612, por decisão do dono (D-364). O 83, de código, fica para a `0.8.0`. O site corrige o dele no
      passo 18.
    - **O board da Miro** (D-328, `.claude/rules/board-miro.md`): o `git diff` do `docs/architecture.md` entre o commit do
      subtítulo do board e o commit do release, sem mudança nos blocos Mermaid nem na seção "Components", e um print de
      cada idioma sem login. A 73.3 muda a sequência, e a Planejadora sincroniza o board depois do merge dela. Se o diff
      mostrar mudança depois do subtítulo, a tag espera a sincronização. **A #612 muda o fluxograma** (item 84: o SqlClient
      ganha caminho próprio, por `DiagnosticListener` ao `SqlClientCommandListener`), então o board está afetado. Depois
      do merge dela, a Planejadora sincroniza os quadros do fluxograma nos dois idiomas, com o squash da #612 na `main` no
      subtítulo, e a auditoria tira os prints sem login. A tag espera os dois (D-364).
11. Confirmação explícita do dono, e a tag `v0.7.0` no `0e071d6`, o squash da #612 na `main` (D-364). Não no `dc87f79` da
    #610, nem no `dae8c1d` da #608. A tag dispara o `release.yml`.
12. **Acompanhar o `release.yml`.** O que mudou desde a `v0.6.0`: o job `real-package`, que é `needs` da publicação, sobe
    PostgreSQL 16 e SQL Server 2022 como serviços (item 56, Fase 72), e a suíte roda também o
    `NetApiFlow.Npgsql8.IntegrationTests` (item 55), nos dois runtimes. **Onde falhar é seguro:** tudo até o push para o
    nuget.org não publica nada. Falha de fora do código (runner, rede, imagem do banco) se reexecuta. Falha no código, com a
    tag já pública, é decisão do dono e da auditoria.
13. Contar as linhas `Your package was pushed` no log: 3 por pacote, **27**.
14. **Conferir o que foi publicado,** no nuget.org: os 9 pacotes em `0.7.0`, o `.nuspec` de cada um dos 8 satélites com
    `version="[0.7.0]"` na dependência do núcleo (D-231), o README e o ícone de cada página, e os símbolos.
15. **O pacote publicado num app novo.** `dotnet new webapi`, `dotnet add package NetApiFlow --version 0.7.0` do nuget.org (com
    o `nuget.config` limpo), o quick start do README no `net10.0` e no `net8.0`, o painel aberto e uma requisição rastreada.

16. **A limpeza do cache** (`.claude/rules/temporary-files.md`). Os pacotes `-verify` e `-audit` saem do cache global e das
    pastas de sonda, pelo script de limpeza autorizado (`~/.claude/scripts/limpar-temporarios.ps1`). Depois, o cache global
    (`~/.nuget/packages/netapiflow*/`) conferido sem nenhuma pasta `0.7.0-*`. Na `0.6.0` o cache contaminado já deu falso
    verde (D-153).

### D. Depois da tag (a `AUDITORIA`, e a `EXECUTORA-RELEASE` no passo 20)

17. **A página de Release** (passo 11 da skill): `gh release create v0.7.0 --title v0.7.0 --notes-file <corpo>`. O corpo não é
    só a seção do `CHANGELOG.md`. Ele segue o molde da página da `v0.6.0`:
    - um parágrafo de abertura escrito, que diz em poucas frases o que a `0.7.0` muda;
    - **"If you update from 0.6.0, check these first:"**, com o que muda o dado que a pessoa já vê: o span `Cancelled` sai
      como `SpanCompleted` no stream; a contagem de erro por componente não conta mais o cancelamento pelo cliente; a
      requisição sem endpoint casado aparece ao vivo (item 51); a reexecução grava a rota da requisição original, e o
      `HttpStatus` gravado é o que o servidor envia (500, ou o código de uma `BadHttpRequestException`, como 413); o filtro por método nos
      storages com um método gravado em caixa mista; e o `EventName` e o `EventId` do aviso do `FallbackPolicy` do painel,
      que viraram `DashboardWouldBeChallenged` (#541); e **o custo publicado na `0.6.0` estava subestimado**, porque o
      harness de benchmark não gravava os passos, e a tabela nova da `0.7.0` grava (D-340); e quem tinha o log calado
      (`ClearProviders()`, sem OpenTelemetry) passa a ver os passos, que antes não eram gravados (item 78, D-341). Para quem
      tem teste, com o texto aceito pela auditoria (D-342): "If your integration tests clear the logging providers
      (`ClearProviders()`) and use no OpenTelemetry, NetApiFlow now records the steps of their requests. An assertion that
      passed because nothing was recorded, such as `ShouldNeverCall`, `ShouldCallAtMost` or `ShouldHaveNoErrors`, can fail
      now, and that failure is real."; e o storage sem tabelas, que responde `503` e não mais `500` (item 40, #589);
    - depois, a seção `[0.7.0]` do `CHANGELOG.md`.
    **O dono aprovou a abertura e as 8 linhas do "check these first" em 02/12/2026** (D-362), como estão abaixo, que é o texto
    do `develop` em `61cac10`. Em 03/12/2026, ele aprovou na abertura a exceção do SqlClient direto (D-363), que o resto da
    frase do cancelamento não cobria. Sem advisory, a página sai logo depois do passo 16.
    **O parágrafo de abertura, aprovado** (D-342, D-362 e D-363):

    > NetApiFlow 0.7.0 changes no public API. It makes the flow you see match what the request did. A request answered by
    > an exception handler or a status code page keeps its own route, and an exception that nothing handles in Production
    > is recorded with the status the client gets. A request that no endpoint matches shows up live as soon as routing
    > fails, and a step the client cancels is shown as cancelled, not as an error, except a command sent straight through
    > SqlClient. Steps are now recorded even when the app clears its logging providers. The cost of tracing was measured again with the steps recorded, which the 0.6.0
    > numbers left out. The dashboard says when the storage has no tables yet, instead of failing on every query, and it
    > shows which run the steps that did not execute were compared with. You can choose another run to compare with.
    > More of it works with the keyboard: the arrow keys in a group of options, a link that skips to the
    > content, and the focus on the title of each new screen.

    As frases vêm da 73.1 e da 73.2, da 73.3, da 73.6, da 73.7, da Fase 74 e da Fase 75, nessa ordem. As da Fase 75 são o
    item 40 (#589), o 81 (#593 e #596) e o teclado (39 e 60, #588). Dois itens da Fase 75 não têm
    frase. O plural (72, #586) é uma correção de texto que o `CHANGELOG` já diz. A demo nova (49, #590) chega a quem lê pelo
    site, no passo 18, e não pelo pacote.

    **A lista "check these first", em inglês, no tom da página da `v0.6.0`, aprovada pelo dono** (D-362). Pedido da
    auditoria. Cada linha diz o que mudou e o que a pessoa faz. A do custo ficou
    definitiva com a #576 (`0c9dc8a`), a #581 e a #583, com os números do README (D-352). A da 73.7 ficou definitiva com a #571 (`fe0eca2`), e diz também que nada
    muda para quem mantém o log ou usa o OpenTelemetry (pedido da auditoria, 01/12/2026). A da 73.6 ficou definitiva com a
    #575 (`7d0d58f`), com o passo manual sem `MarkError`, que continua `Success`. A frase do stream ("It is sent on the stream
    as `SpanCompleted`") tem a prova da #578 e da sonda da auditoria (D-348). A do storage sem tabelas vem da #589 (item 40),
    e a do `DELETE /traces`, da #595:

    > **If you update from 0.6.0, check these first:**
    >
    > - **The startup warning about a `FallbackPolicy` has a new `EventName` and `EventId`.** It is now
    >   `DashboardWouldBeChallenged`, and it names the challenge of your authentication scheme (a 302 with cookies, a 401
    >   with JWT bearer) instead of saying "answers 401". Update any log filter or alert that matches the old name or id.
    > - **A re-executed request keeps its own route, and an unhandled exception keeps its real status.** A request that
    >   `UseExceptionHandler` or `UseStatusCodePagesWithReExecute` answers is recorded with the route of the original
    >   request: a `GET /boom` that throws is `GET /boom`, not `GET /error`, and a URL that no endpoint matches is
    >   `(unmatched)`. An exception that nothing handles in Production is recorded with the status the server sends, 500 or
    >   the status of a `BadHttpRequestException` such as 413, and no longer 200. Check filters and alerts built on the old
    >   route or status. Traces you already stored keep the old values.
    > - **The method filter of the PostgreSQL and SQL Server stores now uses the index.** A method stored in upper or lower
    >   case still matches a filter in any case. A method stored in mixed case, such as `Get`, matches only a filter written
    >   the same way. Kestrel records methods in upper case, so this only touches a custom method written in mixed case.
    > - **A request that no endpoint matches shows up live.** A terminal middleware or a WebSocket request is listed as
    >   running, as `(unmatched)`, as soon as routing fails, and no longer only when it ends. If you read the SSE stream or
    >   use an `IFlowEventListener`, a request to an excluded endpoint inside a branch with its own `UseRouting` can now
    >   send a `TraceStarted` and a `TraceCompleted` (`Success`, no spans) with no `TracePersisted`. Count executions by
    >   `TracePersisted` or by the REST API, not by `TraceCompleted`.
    > - **The cost numbers published with 0.6.0 were too low.** The benchmark host had no logging provider, so ASP.NET Core
    >   created no request `Activity` and no step was recorded. Measured again with every step recorded, tracing a request
    >   with default options adds about 15 to 55 μs to an endpoint with no steps marked and about 35 to 65 μs to one with
    >   four nested steps, 3 to 8 times the same request without the package, on a shared laptop. This corrects the
    >   measurement, not the cost: 0.6.0, measured the same way, allocates the same per request, and a control on a quiet
    >   machine gave it the same time on .NET 10. A step inside a request costs less than in 0.6.0: about 1.4 to 1.6 KB
    >   instead of 3.6 to 4 KB, in a request with 250 steps. If you sized anything on the old numbers, use the new table in
    >   the README.
    > - **Steps are now recorded when your app clears its logging providers.** With `ClearProviders()` and no OpenTelemetry,
    >   ASP.NET Core creates no request `Activity`, and 0.6.0 recorded those requests with no step at all, so the dashboard
    >   showed empty traces. NetApiFlow now records their steps. If your app keeps its logging providers or uses
    >   OpenTelemetry, nothing changes for you. If your integration tests clear the providers, an assertion that passed
    >   because nothing was recorded, such as `ShouldNeverCall`, `ShouldCallAtMost` or `ShouldHaveNoErrors`, can fail now,
    >   and that failure is real.
    > - **A step the client cancels is `Cancelled`, not `Error`.** When the client aborts the request, a step that stops
    >   with an `OperationCanceledException` is recorded as `Cancelled`: the `Endpoint` step, an outbound HTTP call, an
    >   Npgsql command and a step you close with `MarkError`. The steps above it become `Cancelled` too, unless a sibling
    >   failed for real, and the error count of its component no longer counts it. It is sent on the stream as
    >   `SpanCompleted`, not `SpanFailed`. A manual `Flow.Step` that you only dispose, without `MarkError`, still ends as
    >   `Success`, as before. A call that runs out of its own timeout is not cancelled by the client and keeps the status
    >   it had in 0.6.0. Update anything that counted `SpanFailed`, or the error rate of a component, to catch client
    >   cancellations.
    > - **A storage with no tables answers `503`, not `500`.** When the PostgreSQL or SQL Server storage has no tables, as
    >   with `AutoCreateSchema = false` before the `schema.sql` runs, the queries of the dashboard API answer `503` with
    >   `application/problem+json` and the type `urn:netapiflow:problem:storage-schema-missing`. The dashboard shows an
    >   alert that tells you to run the `schema.sql`, and the MCP tools return the same sentence as their error. Nothing is
    >   remembered: once the tables exist, the same query answers again, with no restart. If you watch the dashboard API
    >   or read it from your own client, expect the `503` and its type where you got a `500`. Clearing the traces,
    >   `DELETE /traces`, answers the same `503`.

    As linhas vêm da #541, da #551, da #554, da #556, da D-340 com a #576, da 73.7, da 73.6 e da #589, nessa ordem. A da #551 junta o item 52 e o
    45, porque os dois mudam o que uma trace já gravada mostra.
18. **O site, no mesmo dia,** numa PR no `netapiflow-site` que a Executora escreve, como na Fase 76, e a auditoria mergeia
    (D-350). O passo da Fase 76 roda verde contra a `0.7.0`
    recém-publicada. O texto do custo muda, porque a #576 mudou a frase do README (D-334, D-352). A demo do site é refeita das fixtures
    da tag, que a 75.3 mudou, como na Tarefa 62.4. A conferência do D-363 achou mais três pontos no site: o custo "medido na
    0.6.0", o "Tempo esgotado" entre os estados de etapa e o SqlClient, que falta no cartão de interoperabilidade.
19. O back-merge: PR de `main` para `develop`, com **"Create a merge commit"**, nunca squash (passo 12 da skill). O conflito
    nas linhas do título do `CHANGELOG.md` se resolve ficando com a versão da `main` (D-316). O back-merge leva ao `develop`
    também as duas PRs de docs do passo 10, a #610 e a #612 (D-363 e D-364).
20. **A PR de `chore/*` no `develop`, só depois da publicação e do back-merge (D-260),** e só depois do passo 15, porque o
    nuget.org demora a indexar: `previous-published-version.txt` para `0.7.0` e `expected-differences.json` para `[]`. Nada
    a mover do `PublicAPI.Unshipped.txt` para o `Shipped` se ele seguir só com `#nullable enable` na tag (D-265), e nenhum
    `CompatibilitySuppressions.xml` a apagar.
    **Entre o corte do `release/0.7.0` e o back-merge, nenhuma PR que mexa no `CHANGELOG.md` entra no `develop`** (D-315).
21. A Planejadora registra o release (o README do plano e o `decisoes.md`) e abre a versão seguinte, a da API (grupo B, com o
    ADR-0029). A nota do `dependencies.md` do passo 9 já saiu em 03/12/2026, logo depois do merge da #608 (D-363).

## O que a Planejadora não conferiu

Os passos 10 a 20 são relato da auditoria. A Planejadora conferiu, no GitHub e no nuget.org, em 03/12/2026: a tag anotada
no `0e071d6`; o run `47120306286` com `success` na tentativa 2; a página de Release publicada às 14:37:54Z e marcada como a
mais recente; o `NetApiFlow`, o `NetApiFlow.Dashboard` e o `NetApiFlow.Testing` com `0.7.0` no índice do nuget.org; os pais
do `a886843` e a `main` ancestral do `develop`; a #617 e o `netapiflow-site#4` como MERGED; e, no `develop` em `6d3e4e0`, o
`previous-published-version.txt` com `0.7.0` e o `expected-differences.json` com `[]`. Não conferiu os `.nuspec`, os
símbolos, o app novo, o cache, o site servido, a comparação de 22 cenários e a política do Trusted Publishing.

## Anexo: o que cada PR da `0.7.0` muda nas matrizes do D-318

Pedido da auditoria (30/11/2026), para o portão 2. Para cada PR de código que entrou no `develop` depois da `0.6.0`: o que ela
muda em autorização, em integrações, em `PathBase` e proxy e no mapa de cobertura do CI, ou "nada". A Planejadora tirou cada
linha do corpo da PR e, para as três da Fase 72, cujo corpo ficou como "Work in progress", do fechamento da fase (D-326) e
da lista de arquivos. É o regime mínimo (D-272): ninguém leu o diff para escrever esta tabela. A auditoria confere cada linha
com sonda onde precisar. **A lista cresce a cada merge:** a Planejadora acrescenta a linha da PR quando recebe o recado de
merge.

| PR | Squash | Autorização | Integrações | `PathBase` e proxy | Mapa de cobertura do CI |
|---|---|---|---|---|---|
| #531 | `da11427` | Nada | Nada | Nada | A base do `comparison` passa para a `0.6.0`, o `PublicAPI` da `0.6.0` vai para o `Shipped`, e a supressão do `NetApiFlow.Mcp` sai. É o passo 19 do release da `0.6.0` (D-317) |
| #537 | `72e1a07` | Nada | Nada | Nada | Nada. O painel passa para o Angular `22.3.0` (17 pacotes npm), com o `visual-quality` verde (D-326) |
| #476 | `02544ae` | Nada | Nada | Nada | O analisador do `PublicAPI` sobe de `4.14.0` para `5.6.0`. É ele que derruba o build quando a PR não traz o diff do `Unshipped` (D-265) |
| #540 | `c947a57` | Nada | **O Npgsql 8.** O `NetApiFlow.Npgsql8.IntegrationTests` roda o `Npgsql` `8.0.5` e o EF Core `8.0.10`, o piso do `Storage.PostgreSql`, em `net8.0`, em `net10.0` e no runtime 11 (item 55, D-324). O núcleo ganhou um `InternalsVisibleTo` para esse projeto de teste | Nada | O tipo `node-test` no registro de guardas (item 71), o teste do gerador do `DESIGN.md` (61), a checagem de citações em `scripts/` e `.github/` (64), e o `CHANGELOG.md` ligando o `real-package` e o `comparison` (67). O projeto do Npgsql 8 entra nas listas do `ci.yml` e do `release.yml`, que passam a ter onze projetos. Seis guardas novas. As linhas `NetApiFlow*` e `SQLitePCLRaw*` do `dependabot.yml` só valem a partir da `main` |
| #541 | `727c224` | **O `FallbackPolicy`.** O aviso de partida diz que o middleware responde com o desafio do esquema da aplicação (302 com cookie, 401 com JWT), e não "answers 401". O comportamento não muda. O `EventName` vira `DashboardWouldBeChallenged` e o `EventId` muda (item 66) | Nada | Nada | A guarda `72-fallback-policy-warning-challenge`. Nenhum cenário do `comparison` observa o log |
| #542 | `cc72f49` | Nada | **O PostgreSQL e o SQL Server com o pacote real.** Quatro cenários por banco (`several-commands`, `filters`, `restart` e `schema-script`), contra o build novo e contra a `0.6.0` (item 56). Ficam fora o runner do windows e o `net8.0`, porque o app é `net10.0` | Nada | O job `real-package` sobe `postgres:16-alpine` e `mssql/server:2022-latest`, e é o banco real do núcleo fixo (D-326). Três guardas novas. O job foi de 114 s para 167 s |
| #545 | `f38c899` | Nada | Nada | Nada | Nada. O `eslint` do painel sobe para `10.16.0` |
| #546 | `c220b38` | Nada | O `SQLitePCLRaw.bundle_e_sqlite3` dos testes do EF Core 8 sobe para `2.1.14`. Não é piso, porque só existe em teste | Nada | Nada |
| #551 | `0826758` | Nada. A resposta ao usuário não muda (D-241) | **O `UseExceptionHandler` e o `UseStatusCodePagesWithReExecute`.** A reexecução grava a rota da requisição original, e o 500 sem tratador em `Production` grava o status que o servidor envia (itens 52 e 45). O MCP muda só no valor (`routeTemplate` e `httpStatus`), com a mesma forma | **O `PathBase` com reexecução.** A PR não o comparou com a `0.6.0`. A auditoria mediu com o `0.7.0-audit.4`, sem regressão. Ficaram sem comparação o IIS in-process, o HTTP.sys e o `UseRouting` repetido | Três cenários e uma variante novos no `comparison`: o `/boom` sob o tratador de exceção, o `/gone` sob a página de status e o 500 sem tratador, na variante `production-open-dashboard`. Sete diferenças no `expected-differences.json` e três guardas |
| #554 | `d47223f` | **O `/flow/mcp` em `Production`.** O item 44 fechou sem código (D-333). A auditoria mediu só o MCP, sem o painel, com o `0.7.0-audit.6`: igual à `0.6.0` e ao README (D-335) | **Dois hosts no mesmo processo** (`WebApplicationFactory` e `NetApiFlow.Testing`): o listener do `SqlClient` e o do filtro de autorização agem só na requisição do próprio host (item 47), medido pela auditoria com o `0.7.0-audit.5`. **Os storages:** o filtro por método, o último sucesso de uma rota e o mapa de arquitetura comparam o método por uma lista de três formas e usam o índice (item 48). Um método gravado em caixa mista deixa de casar com um filtro em outra caixa | Nada | Testes de dois hosts, de `WeakReference` (item 53) e dos storages. Três guardas novas, e o 48 sem guarda, por ser defeito de desempenho (D-266). Nenhum cenário novo no `comparison`, que roda um processo por app |
| #556 | `ca47b7e` | Nada. A resposta ao usuário e as regras de acesso não mudam | **O roteamento do ASP.NET Core como fonte.** O `RoutingFailureListener` ouve a métrica `aspnetcore.routing.match_attempts`, só a do `IMeterFactory` do próprio host, e um teste nos dois TFMs e no runtime 11 falha se a medição de `failure` parar de chegar (é contrato de terceiro). Dois hosts no mesmo processo, testados. O roteamento aninhado: o endpoint rastreado do branch termina com o template real, e o excluído é descartado sem passo e sem gravação (item 51, D-330) | **O `PathBase`:** a requisição sem endpoint sob `PathBase` também aparece ao vivo (teste de host real), e a decisão continua pelo caminho completo. IIS e HTTP.sys não foram comparados | O `comparison` termina com 20 cenários e 8 diferenças, a do terminal lento nova, e dois cenários novos de roteamento aninhado sem diferença. As guardas são `73-request-without-endpoint-live` e `73-excluded-nested-endpoint-starts-no-step`. A auditoria conferiu com o `0.7.0-audit.9`, com um `IFlowEventListener` no SSE |
| #566 | `bc532a5` | Nada | Nada | Nada | Nada no CI, porque o benchmark não roda nele. O host de `tests/NetApiFlow.Benchmarks` passa a gravar os passos pelo caso típico (um provedor de log ligado só no `Critical`, que não escreve nada) e falha no `GlobalSetup` se a trace tiver menos passos que o esperado: o `Simple` com 1, o `Nested` com 5 (D-340 e D-342). O `Fase59DesempenhoVerification` leva o mesmo provedor |
| #571 | `fe0eca2` | Nada | **O app sem a `Activity` do servidor** (item 78, D-341). Com `ClearProviders()` e sem OpenTelemetry, a `0.6.0` gravava a trace sem passo nenhum. Agora a requisição sem trace id W3C fica com o que nasce no fluxo dela, e com a `Activity` do servidor nada muda. Um teste grava o `HttpClient` em `Development` com o log calado. A auditoria conferiu com o `0.7.0-audit.10`, nos dois TFMs, com e sem `ClearProviders()`: lambda, method group e SQL real no PostgreSQL com o Npgsql gravam o mesmo que com o log ligado. O `SqlClient` com o log calado não foi provado. Dois hosts no mesmo processo ficam com a guarda de antes, sem teste novo com o log calado | Nada. A PR não comparou `PathBase`, IIS nem HTTP.sys com o log calado | Um cenário novo no `comparison`, `steps-of-a-request-with-silent-logs`: a `0.6.0` lista a requisição presa com `steps=0`, e o build com `steps=1`. Ficam 21 cenários e 9 diferenças. As guardas são `73-steps-without-the-server-activity` e `73-testing-assertions-with-silent-logs`. A alocação por requisição do benchmark, no caso típico, não mudou, e a auditoria trocou a medição de tempo por essa checagem |
| #575 | `7d0d58f` | Nada | **O passo cancelado pelo cliente** (item 46, D-332). Com o `RequestAborted` cancelado e um `OperationCanceledException`, o `Endpoint`, o `HttpClient` de saída, o comando do Npgsql e o `MarkError` saem `Cancelled`, e os ancestrais também, a não ser que um irmão tenha falhado de verdade. No `net8.0`, o `HttpClient` cancelado é marcado pelo `RequestTaskStatus` do evento de fim. O MCP muda só no valor, e o `get_component_stats` não conta o passo como erro (teste de guarda). A auditoria conferiu com o `0.7.0-audit.11`, nos dois TFMs, com o PostgreSQL real: os quatro passam de `Error` (e de `Success` no `HttpClient` do `net8.0` da `0.6.0`) para `Cancelled`, e o controle sem abort segue `Error`. O SSE não tem prova na PR (D-347) | Nada. A PR não comparou `PathBase`, IIS nem HTTP.sys | Um cenário novo no `comparison`, `steps-of-a-request-the-client-aborts` (o `AbortedWork` passa de `Error` a `Cancelled`): ficam 22 cenários e 10 diferenças. A guarda é `73-step-cancelled-by-the-client`, e o teste do MCP é guarda sem vermelho. O painel ganha o estado `Cancelado` (a legenda tem sete), com o gate do front e o `visual-quality` verdes. A alocação por requisição ficou igual à da #571 |
| #578 | `5061bba` | Nada | Nada no código. A prova do que a #575 mudou: o `IFlowEventListener` recebe o passo cancelado como `SpanCompleted` e nunca como `SpanFailed`, e o `get_trace` e o `list_recent_traces` do MCP devolvem `Cancelled` (testes de guarda). A frase do stream entrou no `### Changed` | Nada | Três testes novos e duas guardas (`73-step-cancelled-by-the-client-in-ci` e `73-cancelled-step-is-not-published-as-failed`). Nenhum cenário novo no `comparison` |
| #576 | `0c9dc8a` | Nada | Nada | Nada | Nada no CI, porque o benchmark não roda nele. O harness de `tests/NetApiFlow.Benchmarks` ganha 1, 4, 16 e 64 requisições em paralelo, a requisição sem endpoint casado e o log calado, e o setup falha se a requisição ou os passos não forem gravados. O `docs/benchmarks/0.7.0.md` e a seção de custo do README são da 74.0 (D-352). O `comparison` segue com 22 cenários e 10 diferenças |
| #581 | `a3333e2` | Nada | Nada. O passo é achado do fim da lista de spans, sem cópia, e a árvore gravada não muda: a auditoria conferiu a árvore aninhada idêntica com o `0.7.0-audit.13`, nos dois TFMs, contra a `0.6.0` (item 35) | Nada | Um teste de alocação, `StepRecordingAllocationTests`, com teto de 2.000 B por passo numa requisição de 250 passos, e a guarda `74-step-recording-copies-the-span-list`. Visto vermelho só localmente, com 3.713 B por passo. O `build-test` lista 239 guardas, todas achadas e passando, e o `comparison` segue com 22 cenários e 10 diferenças |
| #589 | `e9b01c1` | Nada. O filtro do `503` roda depois do controle de acesso do painel, então o `404` e o `403` continuam antes | **O storage sem tabelas** (item 40). Um decorator interno do núcleo traduz o `42P01` do PostgreSQL e o `208` do SQL Server: as leituras e os deploys da REST respondem `503` com problem+json e a frase do `schema.sql`, as três ferramentas do MCP devolvem a mesma frase como erro, e o painel mostra um alerta. A gravação e a retenção não mudam, e o `DELETE /traces` não responde o `503`. A auditoria conferiu com o `0.7.0-audit.14` num PostgreSQL 16 vazio, com `AutoCreateSchema = false`: a `0.6.0` dá 500 com a pilha da `PostgresException`, a nova dá o `503`, e depois do `schema.sql` volta a 200 sem reiniciar. O SQL Server ficou com os testes do `Storage.Tests` com o banco real | Nada | Testes da REST, do MCP, do PostgreSQL e do SQL Server reais e do painel. Seis guardas novas, e o `build-test` do run `46968270723` lista 252, todas achadas e passando. O `comparison` segue com 22 cenários e 10 diferenças, sem cenário novo, porque o job não tem um banco sem schema. O primeiro `real-package` caiu por infraestrutura (o Chrome do runner não abriu a porta de depuração) e passou ao rodar de novo |
| #586 | `781b847` | Nada | Nada | Nada | Nada além do painel. O plural de "1 execução" e "1 resultado" nos dois idiomas (item 72), visto vermelho no CI no run `46951417225`. Duas guardas vitest, e o `build-test` lista 241, todas achadas e passando. O `comparison` segue com 22 cenários e 10 diferenças |
| #588 | `767cf7a` | Nada | Nada | Nada | Nada além do painel. O resto do teclado (itens 39 e 60): as setas nos grupos de opção, o link de pular, o foco no título quando o caminho muda, o `Esc` no painel da etapa e a região `live`. O roteiro com as capturas está em `tests/manual-verification/Fase75TecladoVerification/`. Cinco guardas, e o `build-test` lista 246, todas achadas e passando. O `comparison` segue com 22 cenários e 10 diferenças |
| #590 | `ef2029f` | Nada | Nada | Nada | **A demo** (item 49 e o passo cancelado da D-334). Ela passa de 26 para 33 traces: um "Não executado" no `/summary`, com retorno antecipado, e dois "Cancelado" no `/export`, abortado pelo cliente. A trace abortada fica `Success`/499 em `Development` (item 80), como manda a D-351, e o README diz isso. O `demo-fixture-coverage` ganhou 2 testes, e o `build-test` lista 254 guardas, todas achadas e passando. O `comparison` segue com 22 cenários e 10 diferenças. A auditoria conferiu a demo construída, sem erro de console, e o `verify-built-demo` deu 33 de 33 e 6 de 6 |
| #593 | `e3c99af` | Nada | Nada | Nada | Nada além do painel. O fluxo diz com qual execução os passos "Não executado" são comparados, com o id, o horário e um link que a abre (item 81, primeira parte da 75.4, D-355). A API REST não mudou. Duas guardas vitest, e o `build-test` lista 256, todas achadas e passando. O `comparison` segue com 22 cenários e 10 diferenças. A auditoria conferiu na demo: a `b7ed9456` mostra a linha, e o clique abre a `a3e57c5d` |
| #595 | `21c48e2` | Nada | O storage sem tabelas, na retenção (item 40): o decorator passa a traduzir o `ApplyRetentionAsync`, e o `DELETE /traces` responde o mesmo `503` com o `type` estável, no lugar do erro cru do driver. O serviço de retenção registra a falha a cada ciclo, com um aviso, e continua rodando. A auditoria conferiu pelo patch-id que o código rebaseado é o do head `a5a1f4b` que ela aprovou | Nada | A guarda `75-storage-schema-missing-retention` (`ClearingTheTraces_WhenTheDecoratedStoreFindsNoTables_AnswersTheSame503`). O run `46985014867` lista 257 guardas, todas achadas e passando, e o `comparison` segue com 22 cenários e 10 diferenças |
| #596 | `bb4034d` | Nada | Nada. A API REST não muda: o `reference=` é só da URL do painel, e a lista e a execução escolhida vêm do `GET /traces` e do `GET /traces/{traceId}` | Nada | Nada além do painel e da demo. A escolha de outra referência para o "Não executado" (item 81, D-356), com as quatro regras da D-357. Dez guardas, de `81b-choose-reference-url` a `81b-reference-link-keeps-no-choice`. O run `46987298475` lista 267, todas achadas e passando, o `comparison` segue com 22 cenários e 10 diferenças, e a demo construída dá 33 de 33 traces e 6 de 6 telas. A auditoria conferiu oito cenários na demo construída do head, entre eles o `404`, o `503`, a referência de outra rota, a própria trace, uma execução `Error` forjada e o aviso em 390 no escuro |
| `netapiflow-site#3` | `1306c3c` | Nada | Nada | Nada | **O primeiro CI do site** (Fase 76, outro repositório): o quick start das duas páginas compilado num projeto novo, nos dois TFMs, com o pacote do nuget.org sem versão. Roda em toda PR, no `push` da `main`, toda segunda e à mão. Não é obrigatório, porque a `main` do site não tem proteção |

**As PRs só de documentação não mudam nenhuma das quatro:** #530, #532 a #536, #539, #544, #547, #549, #550, #552, #553,
#555, #557 a #565, #567 a #570, #572 a #574, #577, #579, #580, #583 a #585, #587, #591 e #592.

**O que vem:** o release.
