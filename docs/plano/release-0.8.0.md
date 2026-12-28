# O release da `0.8.0`: a checklist, passo a passo (D-394)

**Estado em 22/12/2026: o release está fechado, do passo 1 ao 20 (D-426 e D-427).** A tag `v0.8.0` está no `996deef`. O back-merge é a #716, o site saiu no `netapiflow-site#6`, e o passo 20 é a #717.

**Estado em 19/12/2026: aprovada pela auditoria, com quatro ajustes (D-395).** Ela leu o rascunho inteiro e decidiu o custo, o
`visual-quality` na `main`, a regra da tag e o anexo das matrizes.
A auditoria pediu o rascunho em 19/12/2026, com cinco pontos: o passo do site com o merge da PR da 80.11, o núcleo fixo do
D-318 com o board da Miro e a comparação com a `0.7.1`, a remoção dos obsoletos na ordem da 79.3, o adendo de métricas do
guia do Datadog com a revogação da chave, e o que espera o dono.

Quem segue: a auditoria, com uma `EXECUTORA-RELEASE` nos passos de código (D-272). O molde é o `release-0.7.0.md`, e esta
página junta a skill `/release` (`.claude/skills/release/SKILL.md`) com o que é específico da `0.8.0`. Em conflito, vale a
skill para o passo e esta página para o que a `0.8.0` muda. Nenhum passo público (push para a `main`, merge, tag, Release) sem
a confirmação de quem pediu.

**Nenhuma data aqui é prevista.** O release espera as Fases 79 e 80 fecharem, e nenhuma das duas tem data. A única data que
o plano conhece é o fim do trial do Datadog, por volta de 02/01/2027 (D-390).

## O que a `0.8.0` tem de diferente da `0.7.0`

- **Ela muda a API pública.** A `0.7.0` saiu com os nove `PublicAPI.Unshipped.txt` vazios. A `0.8.0` acrescenta membros (Fase
  80), deprecia membros (79.0) e remove os três `[Obsolete]` da `0.6.0` (79.3). Por isso o D-318, item 3, é portão: o
  inventário completo, o README frase a frase e o mapa inteiro do CI (`versao-0.8.0.md`).
- **A base da comparação é a `0.7.1`,** o hotfix publicado em 19/12/2026 (D-378). O `previous-published-version.txt` do
  `develop` diz `0.7.1`.
- **A matriz de autorização é refeita inteira,** no fim da Tarefa 80.6, com o cookie curto do ADR-0031 (D-380).
- **Há um guia novo com uma conta de terceiro,** o do Datadog (80.9, #661), e uma tarefa no site que entra no ar no dia da
  publicação (80.11, D-393).

## Antes de abrir a branch: os portões

| # | Portão | Quem confere |
|---|---|---|
| 1 | A fila de fases fechada: 77 (fechada, D-377), 78 (fechada, D-388), 79 (fechada, D-405) e 80 (fechada, D-414). Cada uma com a revisão da Planejadora no regime mínimo (D-272), o fechamento da auditoria com o pacote real, a linha em `decisoes.md` e a linha no `README.md` do plano. A 80.11 é a exceção: a PR dela fica aberta até o passo 18 (D-393) | A auditoria fecha, e a Planejadora registra |
| 2 | **D-318, item 1.** As matrizes de autorização, de integrações e de `PathBase` e proxy, e o mapa de cobertura do CI, pelo que entrou na `0.8.0`. A de autorização é a nova, da 80.6. A matriz de `PathBase` e proxy inclui o cookie da 80.6 com `CookieSecurePolicy.Always` e o `Path` sob `PathBase` (nota da auditoria na D-388) | A auditoria |
| 3 | **D-318, item 2, o núcleo fixo,** refeito inteiro com o pacote real do `develop` do corte. O roteiro está na seção "O roteiro do núcleo fixo", abaixo | A auditoria |
| 4 | **D-318, item 3, que é portão nesta versão.** O inventário completo, o README frase a frase e o mapa inteiro do CI. Cada linha do `PublicAPI.Unshipped.txt` no corte está prevista na folha da API (`contratos.md`, seção 4) ou numa decisão posterior, e a lista vai para o registro do portão, por pacote. Os três `CompatibilitySuppressions.xml` da 79.3 (o do núcleo, o do `NetApiFlow.Dashboard` e o do `NetApiFlow.Mcp`) nomeiam só o que a 79.3 removeu, e nada além disso (D-402). O roteiro está na seção "O roteiro do inventário completo", abaixo (D-409). O registro fica na seção "O registro do inventário completo", abaixo. **O portão passou (D-424)** | A auditoria |
| 5 | A política de Trusted Publishing do nuget.org continua apontando para este repositório e para o `release.yml` (tarefa 7.7) | O dono, pelo relato da auditoria |
| 6 | O `develop` com todos os checks obrigatórios verdes no head, e `git status` limpo. Desde a D-374, o `visual-quality` também é obrigatório no `develop` | A `EXECUTORA-RELEASE` |
| 7 | O `[Unreleased]` do `CHANGELOG.md` lido contra o que entrou, fase a fase. Ver "O que o `CHANGELOG.md` tem de ter", abaixo. Cada linha do `expected-differences.json` tem a frase dela no `CHANGELOG` (D-310 e D-315) | A auditoria |
| 8 | **A ordem da remoção dos obsoletos, conferida no corte.** O `src` tem os `[Obsolete]` da 79.0 e não tem mais os três da `0.6.0`. O `ObsoleteMessageTests` (guarda `77-4-obsolete-names-replacement-and-version`) está verde, conferindo as mensagens da 79.0 com "It is removed in 0.9.0.". Ver "A remoção dos obsoletos", abaixo | A auditoria |
| 9 | **O guia do Datadog e o adendo de métricas.** Nada das Fases 79 e 80 mudou o que o guia mostra (D-390, item 5). O adendo de métricas está no guia, ou a PR dele diz o que ficou sem prova (ver "O guia do Datadog", abaixo) | A auditoria |
| 10 | **O custo, decidido pela auditoria (D-395, ajustado pela D-396).** A medida curta (`--job short`, nos três pontos da D-331, contra a `0.7.1`, com a régua da D-342) só é pedida quando a PR acrescenta trabalho ao caminho de cada requisição. Fora disso, basta o teste de alocação, que roda no CI (`StepRecordingAllocationTests` e os de `StepTests`). A auditoria confere no diff de cada PR qual dos dois casos vale. Na 79.1 vale o teste de alocação: os contadores só somam nos caminhos de estouro, e fora deles só há um campo preenchido no construtor, conferido pela auditoria na #666 (`2b629bd`). Na 80.2 vale o mesmo, a não ser que o diff dela diga outra coisa | A auditoria |
| 11 | Advisories: nenhum previsto. Se um achado de segurança aparecer no ciclo, a severidade é do dono, e esta lista ganha o passo | A auditoria e o dono |

**O anexo das matrizes** está no fim desta página, como na `0.7.0`, a pedido da auditoria (D-395). Ele cresce a cada recado de
merge.

## O que o `CHANGELOG.md` tem de ter

O texto de cada linha é da Executora, na PR de cada tarefa. Esta lista diz só onde cada coisa entra, para o portão 7.

| Seção | De onde vem |
|---|---|
| `### Added` | As propriedades `IncludedPaths` e `ExcludedPaths` (79.0). O `db.query.text` (79.2). Os três contadores novos (79.1). As superfícies da Fase 80: a exceção pública (80.0), o aviso de versão do núcleo nos satélites (80.1), o `LimitsOptions` (80.2), as sobrecargas dos storages e o método que devolve o `schema.sql` embutido (80.3), o papel só leitura (80.5), o cookie curto do painel (80.6), o membro e o campo da contagem de canceladas (80.7) e a explicação do trace lento (80.8) |
| `### Deprecated` | O `IncludePatterns` e o `ExcludePatterns` (79.0). O atributo `sql` no OTLP (79.2). O `netapiflow.persistence.failures`, que na `0.9.0` conta só as falhas reais de gravação (79.1, D-384) |
| `### Removed` | A classe `NetApiFlow`, o `UseNetApiFlowDashboard` e o `UseNetApiFlowMcp`, cada um com o substituto (79.3) |
| `### Changed` | Os contratos de borda da 80.4: o `detail` nas respostas de erro e o `enum` dos status do MCP, que recusa o `"1"` (D-385). Da Fase 77, já no `[Unreleased]` em `8116856`: o HTTP 499 em `Production` (77.8), o comando do SqlClient abortado como `Cancelled` (77.6) e o `EventId` fixo (77.0) |
| `### Fixed` | Da Fase 77, já no `[Unreleased]` em `8116856`: o `RequestDelegate` com o passo `Endpoint` (77.9) e a trace abortada como `Cancelled` em `Development` (77.7). Da Fase 80: o cartão "Bem-sucedidas" que contava a trace cancelada (80.7) e a frase do 503 do storage sem tabelas (80.0) |

O `[0.7.1]` já está no `CHANGELOG.md` desde o hotfix. O `[Unreleased]` da `0.8.0` vem depois dele.

## A remoção dos obsoletos (Tarefa 79.3)

A ordem da Fase 79 existe por causa do `ObsoleteMessageTests`, que termina com `ShouldNotBeEmpty()`: sem nenhum
`[Obsolete]` no `src`, ele fica vermelho sem defeito. Por isso o `[Obsolete]` novo da 79.0 entrou antes (#658, `e49b9e1`), e a
remoção dos três da `0.6.0` é a última tarefa da fase.

No release, isso pede três conferências, todas no portão 8 ou no 3:

- O `src` do corte tem os `[Obsolete]` da 79.0 e nenhum dos três nomes da `0.6.0`.
- O app do `comparison` (`tests/real-package/comparison-app/Program.cs`) chama o `MapNetApiFlowDashboard`, sem o `#pragma`, e o
  job `real-package / comparison` passa contra a `0.7.1` publicada.
- O README e o `README.pt-BR.md` não dizem mais que os nomes antigos funcionam, e o quick start colado num app novo compila
  com os nomes novos (bloco 1 do roteiro).

**O site.** A 79.3 procura no `netapiflow-site` citações dos três nomes. Se houver, a mudança vai na PR do site do passo 18,
junto da atualização para a `0.8.0`.

**Na `0.9.0`.** Quando as depreciações da 79.0 saírem, o plano daquela versão diz a ordem ou troca o `ShouldNotBeEmpty()` por
um teste do regex sobre um texto fixo (`fase-79-nomes-e-depreciacoes.md`). Isso não é deste release.

## O guia do Datadog: o adendo de métricas e a chave

O guia entrou na #661 (`a94ceb4`) mostrando só traces, porque as métricas esperam a 79.1, que troca o `Meter` de lugar
(80.9, item 2). Falta o adendo de métricas, e depois a revogação da chave `netapiflow-guia` pelo dono.

1. **O adendo de métricas** é uma PR de docs no guia, da Executora, depois do merge da 79.1, com um pacote
   `0.8.0-verify.<n>` do `develop` que já tem a 79.1 (D-153). Ele mostra os contadores do `Meter` `NetApiFlow` chegando ao
   Datadog numa conta real, com a mesma regra dos prints: nenhuma chave, e-mail ou nome de conta.
2. **Ele cai antes do release.** O adendo precisa da conta, e a conta só existe até o fim do trial, por volta de 02/01/2027.
   O release precisa das Fases 79 e 80 inteiras fechadas, e a Fase 80 nem abriu: tem onze tarefas por fazer, com a
   matriz de autorização refeita. O adendo depende só da 79.1. Então a ordem natural é o adendo dentro do trial, e o release depois.
   Isso não é uma data prevista para o release, é a dependência de cada um.
3. **Se o trial acabar antes do adendo,** vale a regra da D-390: a PR diz o que ficou sem prova numa conta real, e o dono
   decide se cria outra conta. O release não espera o adendo. Sem ele, o guia sai como está, só com traces, e o portão 9
   registra isso.
4. **A revogação da chave** é do dono, no Datadog, logo depois do merge do adendo, ou no fim do trial se o adendo não sair.
   Ela não depende do release. A auditoria pergunta ao dono e registra a resposta no portão 9. A chave nunca entra no
   repositório, nem no plano.
5. **Depois do trial, ninguém refaz o guia com o pacote publicado.** O guia foi seguido com um build anterior ao release. O
   portão 9 confere pelo código que nada mudou o que o guia mostra: o exportador (a 80.1 só acrescenta um aviso de log), o
   nome dos atributos e o nome dos contadores. Se algo tiver mudado, o guia ganha uma nota antes da tag, e o dono decide se
   cria outra conta para refazer o passo afetado.

## O roteiro do núcleo fixo (portão 3)

O mesmo do `release-0.7.0.md` (D-343), com o pacote `0.8.0-audit.<N>` do `develop` do corte, nunca o número real (D-153 e
D-174). Os blocos 0, 3, 4 e 6 valem como estão lá. Abaixo, só o que muda.

### 1. O quick start, colado na ordem do leitor

Como na `0.7.0`, no `net10.0` e no `net8.0` com Swashbuckle. O que muda: os blocos do README já usam só os nomes novos
(79.3). Uma sonda com o `UseNetApiFlowDashboard` no lugar do `MapNetApiFlowDashboard` não compila, e a mensagem do compilador
não cita o `[Obsolete]`, porque o membro não existe mais.

O `net8.0` continua na `0.8.0`, a não ser que ela saia em 10/05/2027 ou depois (ADR-0025).

### 2. As telas do painel e da demo

As sete telas do painel e as mesmas na demo construída, nos dois temas, a `1440x900` e a `390x844`, com a sonda do
`design-quality.md`. Desde a 77.5, o `visual-quality` prova o portão de contraste e texto pequeno contra a demo construída
(D-374). A matriz manual continua para o host vivo.

**Onde cada estado novo da `0.8.0` tem de aparecer.** A tabela fica para o fechamento da Fase 80, porque os estados vêm dela.
No mínimo:

| Estado | Tarefa | Onde conferir |
|---|---|---|
| A contagem de canceladas no cartão do Fluxo, e a forma I quando o storage não a informa | 80.7 | O host vivo e a demo |
| A explicação do trace lento, com a ressalva do tail sampling | 80.8 | A demo regravada, com 10 execuções ou mais por rota, e o host vivo |
| O painel com o cookie curto: a casca anônima e a troca do bearer | 80.6 | O host vivo, num app só com JWT, com a opção ligada e desligada |
| A trace que o cliente aborta, `Cancelled` em `Development` e 499 em `Production` | 77.7 e 77.8 | O host vivo |

### 3. `Host` e `Origin`, os cabeçalhos e o 404 em `Production`

Como na `0.7.0`. A matriz de autorização nova da 80.6 diz o que muda nas respostas. Com o cookie curto ligado, a casca do painel
responde sem autenticação (ADR-0031, condição 8), e a API do painel continua exigindo a política. Os dois sentidos vão para o
registro.

### 5. A comparação com a `0.7.1`

O job `real-package / comparison` do run do corte. Toda diferença está no `expected-differences.json`, com a frase dela no
`CHANGELOG.md`. A lista do corte é a que vale.

### 6. O board da Miro

Como na `0.7.0` (`board-miro.md`, D-328). A 79.1 e as superfícies da Fase 80 podem afetar o board. A Planejadora sincroniza
depois de cada merge que a PR marcar como afetado, e a auditoria confere no fechamento de cada fase e antes da tag.

## O roteiro do inventário completo (portão 4, D-409)

A `0.8.0` muda a API pública: tem as linhas `*REMOVED*` da 79.3 e as linhas novas da 79 e da 80. Por isso vale o item 3 do
D-318, e a auditoria decidiu fazer o inventário. Ele é feito pelo sistema inteiro, e não pelo que mudou, porque os furos da
`0.6.0` estavam em partes que nenhuma PR do ciclo tinha tocado (D-205, D-318). O precedente é a auditoria de base da `0.6.0`
(`auditoria-de-base.md`, D-210). Este roteiro só diz o que o inventário cobre e quando ele roda. O inventário é da auditoria.

### O que ele cobre

1. **As quatro matrizes, inteiras.** O anexo abaixo diz o que cada PR mudou, e o inventário refaz cada matriz do zero, sem
   partir do anexo.
   - **Autorização.** Toda rota do painel (REST, stream, casca e arquivos) e todo endpoint do MCP, em `Development` e em
     `Production`, sem política, com a política, com o `IFlowAccessFilter` e com o `DashboardWritePolicy` (80.5). Inclui a troca
     do bearer e o cookie curto (80.6), nos dois sentidos: o cookie não abre a API do app, e a política do painel o aceita.
     Os testes de host (`DashboardAuthorizationMatrixTests` e `McpAuthorizationMatrixTests`) são o ponto de partida, e o que
     eles não cobrem vai para o registro.
   - **Integrações.** Cada pacote opcional num app novo: o EF Core, o MediatR, o `SqlClient`, o `Npgsql`, os dois storages, o
     MCP, o OpenTelemetry com o export OTLP (o `db.query.text` da 79.2 e o aviso das variáveis por sinal da 80.10) e o
     `NetApiFlow.Testing`. Os contadores do `Meter` `NetApiFlow` (79.1) entram aqui.
   - **`PathBase` e proxy.** Cada rota do painel e do MCP sob `UsePathBase` e atrás de um proxy que termina o TLS. As duas linhas
     da 80.6 entram: o `Secure` do cookie com o app vendo HTTP, e o caminho do cookie com o `PathBase`.
   - **O mapa de cobertura do CI.** Cada job e o que ele prova: o `build-test` nos dois sistemas, o registro de guardas, o
     `real-package` com o `comparison`, o `built-demo`, o `visual-quality` e o `secret-scan`. Para cada consumidor da tabela do
     `contratos-e-consumidores.md`, o passo que o prova, ou "manual" e quem faz.

2. **A API pública.** Cada linha do `PublicAPI.Unshipped.txt` de cada pacote no corte está prevista na folha da API
   (`contratos.md`, seção 4) ou numa decisão posterior (D-407 em diante). As seis linhas `*REMOVED*` batem com o `### Removed`
   do `CHANGELOG.md`, e as três supressões nomeiam só o que a 79.3 removeu (D-402). A lista vai para o registro, pacote a pacote.

3. **O README frase a frase, nos dois idiomas.** O `README.md` e o `README.pt-BR.md`, os READMEs dos nove pacotes
   (`src/<Pacote>/README.md`) e o guia do Datadog. Cada frase que afirma um comportamento é conferida contra o pacote real num app
   novo, e cada bloco de código é colado na ordem do leitor e compilado (D-247). As frases que a `0.8.0` toca são as primeiras
   da lista: os nomes que saíram (79.3), o `IncludedPaths` e o `ExcludedPaths` (79.0), os contadores (79.1), o `db.query.text`
   (79.2), os limites e o `MaxErrorMessageLength` de 1 a 300 (80.2, D-407), o script do schema (80.3), o `writeAllowed` (80.5),
   o painel num app só de JWT e o Data Protection (80.6), as variáveis OTLP por sinal (80.10) e a frase do 503, que o README
   diz que o painel mostra (80.0, D-406). O inglês e o português dizem a mesma coisa.

4. **As telas, clicando tudo.** As sete telas do painel no host vivo e na demo construída, nos dois temas, a `1440x900` e a
   `390x844`, com a sonda do `design-quality.md`. Além do núcleo fixo, que olha a tela, o inventário usa cada controle: cada
   filtro, cada botão, cada link e cada estado vazio, de erro e de carregamento. Os estados novos da `0.8.0` estão na tabela do
   bloco 2 do núcleo fixo, acima. A tradução de cada texto novo existe nos dois idiomas (D-406).

5. **As superfícies de contrato fora da tela.** Cada rota REST do `contratos.md` responde no formato dito, com o `detail` da
   80.4. Cada tool do MCP com o cliente oficial, nas três revisões do protocolo e nos dois TFMs (D-282). O stream SSE, com o
   `Limits.MaxSseClients` da 80.2. O `schema.sql` e o script que o membro da 80.3 devolve. Os samples compilam e rodam.

### Em que ordem ele entra nos passos

1. **Depois de a Fase 80 fechar** (portão 1), com o pacote `0.8.0-audit.<N>` do `develop` desse momento. Antes disso, a
   superfície ainda muda.
2. **Antes do núcleo fixo** (portão 3). O inventário pode achar defeitos, e o núcleo fixo tem de ser refeito com o pacote do
   corte final. Se o inventário não achar nada que mude código, o mesmo pacote serve aos dois.
3. **O que ele achar,** a auditoria decide: corrigir no `develop` antes do corte, com a PR normal e a sua guarda (D-266), ou ir
   para o `roadmap-valor.md`, com o motivo. Cada correção que mudar código refaz o núcleo fixo no pacote novo.
4. **As matrizes do portão 2 saem do inventário.** O anexo continua como o registro do que cada PR mudou, e as matrizes
   refeitas são o estado da `0.8.0`.
5. **Depois do portão 4 verde,** os portões 5 a 11 e o passo 1. No passo 10, a coerência das docs (D-363) confere só o que mudou
   na branch do release, porque o README já passou frase a frase.
6. **O registro** é da auditoria, como na `0.6.0`. A Planejadora registra numa D o resumo, o que ficou para o roadmap e o que não
   foi coberto.

## O registro do inventário completo (portão 4)

Feito pela auditoria entre 21 e 22/12/2026. O roteiro está na seção anterior. A Planejadora registra o resumo na D-424.

**O pacote e o app.** A primeira passada usou os nove pacotes do `develop` `8833cb3`, empacotados como `0.8.0-audit.8`. Os achados
viraram a #711 (`3dd030d`), e a matriz de integrações rodou depois dela, com o `0.8.0-audit.10`. Os apps são novos (`dotnet new
webapi`), em `net10.0`, com o `nuget.config` isolado e o cache de pacotes fora do global. O ambiente é `Development` para as telas e
`Production` para a autorização. O quick start também foi compilado e rodado em `net8.0`.

### 1. As quatro matrizes

**Autorização.** Medida com o pacote real num app só de JWT, em `Production`, além dos dois testes de host que o CI roda. As colunas
de `Development` e de `Production` sem política vêm dos testes de host e do núcleo fixo do `real-package`. As outras vêm das sondas
do fechamento da Fase 80 (`audit.8`, 22 casos) e do inventário.

| Superfície | `Development`, sem política | `Production`, sem política | Com a política | Com o `IFlowAccessFilter` | Com o `DashboardWritePolicy` | Com o cookie curto |
|---|---|---|---|---|---|---|
| As rotas REST de leitura | 200 | 404 | 401 sem credencial, 200 com ela | o filtro decide (testes de host) | 200 para quem lê | 200 com o cookie |
| O `DELETE /flow/api/traces` e o `POST /flow/api/deploys` | 204 | 404 | 204 | o filtro decide | 403 com `detail` para quem só lê, 204 para quem escreve | 204 com o `Origin` certo, 403 com o de fora |
| O stream SSE | 200 | 404 | 401 sem credencial | o filtro decide | 200 | 200 com o cookie |
| A casca e os arquivos do painel | 200 | 404 | 401 | o filtro decide | 200 | 200 sem credencial e sem dados |
| A troca do bearer (`POST {painel}/api/session`) | não existe sem a troca | não existe sem a troca | 401 sem token, 403 com papel errado, 204 com o certo | não medido | não se aplica | 403 com o `Origin` de fora |
| A API do app, com o cookie | não se aplica | não se aplica | 401 | não se aplica | não se aplica | 401 |
| O MCP (`tools/list` e `tools/call`) | 200 | 404 | 401 sem credencial, 200 com o bearer | o filtro decide | não se aplica | 401 só com o cookie, 200 com o bearer, mesmo com a política do painel (#708) |

O que os dois testes de host não cobrem, e foi feito à mão: o JwtBearer real, a troca pelo navegador num contexto limpo (o cookie
nunca aparece no `document.cookie` nem no storage) e o cookie do painel no MCP com a política compartilhada, que era o defeito da
#708. A troca com o `IFlowAccessFilter` não foi medida.

**Integrações.** Cada pacote num app novo, com o pacote real.

| Pacote | O que se mediu | Resultado |
|---|---|---|
| `NetApiFlow.EntityFrameworkCore` | SQLite em memória, com o interceptador no `DbContext`, e `CaptureSqlText` ligado | O passo `Database` sai com o `sql` |
| `NetApiFlow.MediatR` | MediatR 12.5.0, com um handler chamado pelo endpoint | O passo `UseCase` sai |
| O `SqlClient` | O job `real-package`, no SQL Server real, contra o build e contra a `0.7.1` | Verde em `3dd030d` |
| O `Npgsql` | O job `real-package`, no PostgreSQL real, contra os dois | Verde em `3dd030d` |
| `NetApiFlow.Storage.PostgreSql` | O `real-package`, com o filtro, o reinício e o script do `GetSchemaScript`. Na máquina, o script com o prefixo `acme_` | Verde. Localmente, 21 trocas, nenhum `netapiflow_` fora dos comentários e um prefixo inválido dá `ArgumentException` |
| `NetApiFlow.Storage.SqlServer` | O `real-package`, como o de cima | Verde em `3dd030d` |
| `NetApiFlow.Mcp` | O `tools/list` com o bearer e com o cookie, e o cliente oficial nas três revisões (CI) | 200 com o bearer, 401 só com o cookie |
| `NetApiFlow.OpenTelemetry`, com o export OTLP, o `db.query.text` (79.2) e o aviso das variáveis por sinal (80.10) | Um receptor OTLP/HTTP no próprio app | O POST chega com o `db.query.text` e o `sql`. O aviso das variáveis por sinal é frase do README, sem código, e confere com o código (`AddOtlpExporter`) |
| `NetApiFlow.Testing` | O bloco do README compilado num teste xUnit, e a suíte do pacote no CI | Compila e passa |
| Os contadores do `Meter` `NetApiFlow` (79.1) | Um `MeterListener`, com `MaxSseClients` igual a 1 e um segundo cliente | O segundo cliente toma 503, e o `netapiflow.sse.clients.refused` conta 1 |

**`PathBase` e proxy.** Um YARP 2.3.0 real, na frente do app só de JWT.

| Montagem | Painel | MCP | Resultado |
|---|---|---|---|
| Sob `UsePathBase` | `base href="/tools/flow/"`. O painel e o Histórico abrem no navegador | Só o cookie dá 401, e o bearer dá 200 | Passa, com o proxy mandando `X-Forwarded-Prefix` e o app com `XForwardedPrefix` |
| Atrás de um proxy que termina o TLS | Sem `UseForwardedHeaders`, a troca dá 403, com a recusa do `Origin`. Com `XForwardedHost`, dá 204 | Igual ao painel | Passa, como diz o README |
| O `Secure` do cookie, com o app vendo HTTP (80.6) | O cookie sai `Secure` com o app em HTTP | Não se aplica | Passa |
| O caminho do cookie com o `PathBase` (80.6) | `Path=/tools/flow` | Não se aplica | Passa |

Um YARP que só corta o prefixo não manda o `X-Forwarded-Prefix`. Isso é configuração do proxy e virou o item 99 do roadmap.

**O mapa de cobertura do CI.**

| Job | O que prova | Resultado |
|---|---|---|
| `build-test` (ubuntu) | O build, o formato, as citações, as suítes nos dois TFMs e no runtime 11, os scripts, o registro de guardas, o AOT e o gate do front quando o `ClientApp` muda | Verde em `baf3c3e` |
| `build-test` (windows) | O build e as suítes nos dois TFMs | Verde |
| O registro de guardas | Cada teste do `guards.json` existe e passa | 293 de 293 |
| `real-package` | O app novo com os blocos do quick start e do MCP do README, o roteiro HTTP em `Development` e em `Production`, o navegador e os dois bancos, contra o build e contra a `0.7.1` | Verde |
| `real-package / comparison` | O mesmo roteiro contra o build e contra a versão publicada | 23, 6 e 6, o esperado |
| `built-demo` | A demo construída abre e carrega as traces | Verde |
| `visual-quality` | O detector nas telas, quando o painel muda | Verde na última PR que tocou o painel (#706) |
| `secret-scan` | Segredos no diff | Verde |
| `pr-lint` e `detect-changes` | O título da PR, e o que roda em cada PR | Verdes |

| Consumidor | O passo, ou manual e quem faz |
|---|---|
| A demo estática | `built-demo`. A auditoria também abriu as 6 telas da demo, nos dois temas e nos dois tamanhos |
| O painel | O gate do front no `build-test` e o `visual-quality` |
| O MCP | O `NetApiFlow.Mcp.Tests` no `build-test`, com o cliente oficial |
| O README | O `real-package` cola o quick start e o MCP. O resto é manual: a auditoria compilou os 71 blocos neste inventário |
| Os samples | O `build-test` os compila. Rodar é manual: a auditoria rodou os dois |
| O app do usuário | O teste do OpenAPI sem rota nossa, no `build-test`. O storage de versão anterior é manual |
| A API pública | O build falha sem o `PublicAPI.Unshipped.txt` (`RS0016` e `RS0017`) |
| O site | Manual. A regeneração do release, no passo do site |
| O board da Miro | Manual. A Planejadora sincroniza, e a auditoria confere sem login |

### 2. A API pública

| Pacote | Linhas no `PublicAPI.Unshipped.txt` | Previstas na folha ou numa decisão posterior | Fora das duas |
|---|---|---|---|
| `NetApiFlow` | 31: 27 novas e 4 `*REMOVED*` | `IncludedPaths` e `ExcludedPaths` (78.0, item 32), a `TraceStoreSchemaMissingException` com 5 linhas (78.1, item 57), o `CancelledCount` (78.5, item 88), as 16 do `LimitsOptions` (78.3, item 34), o `DashboardWritePolicy` (78.2, item 41) e as 4 remoções (79.3) | 0 |
| `NetApiFlow.Dashboard` | 9: 8 novas e 1 `*REMOVED*` | As 8 do cookie (78.2, item 23, "cerca de oito") e o `UseNetApiFlowDashboard` (79.3) | 0 |
| `NetApiFlow.EntityFrameworkCore` | 0 | | 0 |
| `NetApiFlow.MediatR` | 0 | | 0 |
| `NetApiFlow.Mcp` | 1 `*REMOVED*` | O `UseNetApiFlowMcp` (79.3) | 0 |
| `NetApiFlow.OpenTelemetry` | 0 | | 0 |
| `NetApiFlow.Storage.PostgreSql` | 3 | O `GetSchemaScript` (78.4, item 76) e as duas sobrecargas novas (78.3, item 36) | 0 |
| `NetApiFlow.Storage.SqlServer` | 1 | O `GetSchemaScript` (78.4, item 76) | 0 |
| `NetApiFlow.Testing` | 0 | | 0 |

As seis linhas `*REMOVED*` aparecem nas três entradas do `### Removed` do `CHANGELOG.md`. As três supressões citam só o que a
79.3 removeu: o tipo `NetApiFlow.NetApiFlow`, o `UseNetApiFlowDashboard` e o `UseNetApiFlowMcp`, cada um duas vezes, uma por TFM
(D-402).

### 3. O README frase a frase

| Documento | Frases conferidas | Blocos colados e compilados | Divergências |
|---|---|---|---|
| `README.md` | 424 afirmações contra o código de `8833cb3`, com 377 verdadeiras, 2 falsas e 45 não verificáveis ou duvidosas (números medidos, comportamento de terceiro) | 31 de 31. Dois precisavam de um `using` que o texto não dizia | As 2 falsas e 4 duvidosas viraram a #711 (A2, A4 a A8). As outras viraram os itens 102 e 103 do roadmap |
| `README.pt-BR.md` | As 41 seções comparadas com o inglês, título a título | 31 blocos: 22 iguais ao inglês e 9 que só diferem em comentário, todos compilados | 1: faltava o Npgsql na lista do Cancelado (A3, #711) |
| Os READMEs dos nove pacotes | Lidos junto do README principal | Os 6 blocos compilam | Nenhuma |
| O guia do Datadog | Lido | Os 3 blocos compilam | Nenhuma |

| Frase | Inglês | Português | Resultado |
|---|---|---|---|
| Os nomes que saíram (79.3) | Confere | Confere | Passa |
| O `IncludedPaths` e o `ExcludedPaths` (79.0) | Confere | Confere | Passa |
| Os contadores (79.1) | "One counter for each limit" estava errado | Igual | Corrigido na #711 (A5) |
| O `db.query.text` (79.2) | Confere, e o OTLP real mostra os dois atributos | Confere | Passa |
| Os limites e o `MaxErrorMessageLength` de 1 a 300 (80.2, D-407) | "Truncated to 300 characters" estava fixo, e a tag da `Activity` ignorava a opção | Igual | Corrigido na #711 (A1 e A4) |
| O script do schema (80.3) | Confere | Confere | Passa |
| O `writeAllowed` (80.5) | Confere | Confere | Passa |
| O painel num app só de JWT e o Data Protection (80.6) | "Has to come with the `Origin`" era falso | Igual | Corrigido na #711 (A2) |
| As variáveis OTLP por sinal (80.10) | Confere com o código | Confere | Passa. O comportamento do SDK não foi medido |
| A frase do 503 que o painel mostra (80.0, D-406) | Confere com o `translations.ts` | Confere | Passa |

### 4. As telas, clicando tudo

O host vivo é um app com rotas de sucesso, de erro, lenta e cancelada (51 traces). A demo foi construída de `8833cb3`, com 108 traces.

| Tela | Host vivo, claro e escuro, `1440x900` e `390x844` | Demo construída | Controles usados | Achados |
|---|---|---|---|---|
| Fluxo | 4 de 4, com uma trace de erro | 4 de 4 | O grafo, o zoom e os cartões | Nenhum |
| Histórico | 4 de 4 | 4 de 4 | Os filtros e a paginação | Nenhum |
| Diff | 4 de 4, com duas traces da mesma rota | Não se aplica | A comparação | Nenhum |
| Componentes | 4 de 4 | 4 de 4 | A tabela | Nenhum |
| Insights | 4 de 4 | 4 de 4 | A janela | Nenhum. O `/openapi/{documentName}.json` aparece como rota morta, como diz o README |
| Arquitetura | 4 de 4 | 4 de 4 | O mapa | Nenhum |
| Runner | 4 de 4 | 4 de 4 | A lista do OpenAPI | Nenhum |

Em cada combinação, a sonda conferiu a página montada, nenhum erro de console, nenhuma requisição falha e nenhuma rolagem lateral.
Os cartões da demo mostram 108 traces e 98 bem-sucedidas (80.7). Os textos novos da 0.8.0 aparecem nos dois idiomas, e a tela do
token tem os dois.

### 5. As superfícies de contrato fora da tela

| Superfície | O que se mediu | Resultado |
|---|---|---|
| As rotas REST do `contratos.md`, com o `detail` da 80.4 | O 404 sob `/flow/api`, o `status=Success,Error`, o `page=abc` e o 403 da escrita | Todos com `problem+json` e `detail` |
| As tools do MCP com o cliente oficial, nas três revisões e nos dois TFMs (D-282) | O `ListRecentTracesSchemaTests` no CI, com `2025-06-18`, `2025-11-25` e a padrão | Verde |
| O stream SSE, com o `Limits.MaxSseClients` (80.2) | `MaxSseClients` igual a 2, e um terceiro cliente | 503 com `detail` que cita a opção |
| O `schema.sql` e o script do `GetSchemaScript()` (80.3) | O script com prefixo, e o banco real no CI | Passa |
| Os samples compilam e rodam | `SampleApi.MinimalMediatR` e `SampleApi.Controllers` | O MinimalMediatR roda, e o painel responde. O Controllers compila e pede um PostgreSQL, que não rodou porque o Docker da máquina ficou parado |

### O que o inventário achou

| Achado | Reproduzido | Decisão: o `develop`, com a guarda (D-266), ou o roadmap, com o motivo | PR ou item |
|---|---|---|---|
| A1. A tag `netapiflow.error.message` da `Activity`, que o OTLP exporta, ignorava o `Limits.MaxErrorMessageLength` | Sim. Com o limite em 20, a tag saiu com 120 | O `develop`, com a guarda `80-inventory-error-tag-limit` | #711 |
| A2. "Has to come with the `Origin`" era falso | Sim, pelo código e pela linha 944 | O `develop` | #711 |
| A3. Faltava o Npgsql na lista do Cancelado no português | Sim | O `develop` | #711 |
| A4. Os 500 e os 300 apareciam como valores fixos | Sim | O `develop` | #711 |
| A5. "One counter for each limit" | Sim | O `develop` | #711 |
| A6. O 401 do middleware de autorização sai sem os cabeçalhos de segurança | Sim, com o 401 medido | O `develop`, só a frase | #711 |
| A7. O MCP também atende o `logging/setLevel` | Sim, pelo código | O `develop` | #711 |
| A8. Dois blocos precisavam de um `using` que o texto não dizia | Sim, compilando | O `develop` | #711 |
| A demo não tem nenhuma trace de erro desde a 0.6.0 | Sim, `errorCount` 0 | O roadmap. Não é da 0.8.0 | Item 100 |
| Com a troca ligada, um GET anônimo em `/flow/mcp` devolve a casca | Sim. É a mesma página estática da tela do token, sem dados | O roadmap | Item 101 |
| O detalhe de um passo dá 503 sem o schema | Não. Veio da leitura do código | O roadmap | Item 102 |
| O log de recuperação só sai depois de 3 falhas | Não. Veio da leitura do código | O roadmap | Item 103 |

### O resultado

O portão 4 passa. O inventário achou um defeito de código, numa opção nova desta versão, e sete frases do README, e todos entraram
no `develop` pela #711, com a guarda do defeito. Ficaram quatro itens no roadmap, do 100 ao 103, nenhum da 0.8.0. O que não foi
coberto: a troca do cookie com o `IFlowAccessFilter`, o sample `SampleApi.Controllers` rodando, o comportamento do SDK do OpenTelemetry
com as variáveis por sinal, e um storage escrito para uma versão anterior. Os bancos reais ficaram com o job `real-package`. O
núcleo fixo do D-318 é refeito antes da tag, com o pacote do release.

## Os passos

### A. A `EXECUTORA-RELEASE`, na branch `release/0.8.0`

1. `git status` limpo em `develop`, `git pull --ff-only`, e a versão confirmada: `0.8.0`, minor. É pré-1.0, então a quebra da
   API pública vai numa minor, com o ADR-0029.
2. **O teste com o pacote real (D-176), antes de abrir a branch.** Pacote com `-p:Version=0.8.0-verify.<n>`, em
   `tests/manual-verification/`. O caminho do usuário (D-186): um `dotnet new webapi` novo, o README ao pé da letra no
   `net10.0` e no `net8.0`, e cada tela do painel e da demo num navegador.
3. `git switch -c release/0.8.0`. No `CHANGELOG.md`, `## [Unreleased]` vira `## [0.8.0] - <data da tag>`, e
   `## [Unreleased]` fica sem subseção.
4. `<Version>` em `Directory.Build.props` para `0.8.0`, e no mesmo commit o `"version"` de
   `src/NetApiFlow.Dashboard/ClientApp/src/assets/demo-fixtures/config.json`.
5. `dotnet pack NetApiFlow.slnx -c Release`: os 9 pacotes, `.nupkg` e `.snupkg`. Contar os 9.
6. **O que NÃO se mexe antes da tag.** `previous-published-version.txt` fica em `0.7.1`, e o `expected-differences.json` fica
   cheio, porque o `comparison` roda na tag e é `needs` da publicação (D-260). Os `PublicAPI.Unshipped.txt` ficam com as linhas
   da `0.8.0`, inclusive as `*REMOVED*` da 79.3, até o passo 20.
7. Parar. Push e `gh pr create --base main` só com a confirmação de quem pediu.

### B. A auditoria, a PR para a `main`

8. **Antes deste passo, o `visual-quality` vira obrigatório na `main`** (D-395). A auditoria conferiu: a `main` exige o
   `pr-lint`, o `secret-scan`, o `detect-changes`, o `build-test` nos dois sistemas, o `real-package / real-package`, o
   `real-package / comparison` e o `built-demo`, e não exige o `visual-quality`, embora o `ci.yml` dela já tenha o job. A
   auditoria pede a autorização do dono e o acrescenta aos checks obrigatórios da `main`, para a PR do release já rodar com
   ele obrigatório. Depois, a PR roda os checks da `main`. Merge em squash. **O merge só depois de o dono ver o conteúdo da PR e dar o ok** (D-363). Uma pergunta de status
   não é o ok.
9. **O `dependabot.yml` passa a valer.** A linha do `Microsoft.SourceLink.GitHub`, só a major (79.4, D-389), passa a valer com
   este merge. Conferir que a configuração foi aceita. Daí em diante, o comando da #642 deixa de ser o que segura a major, e a
   Planejadora tira a nota do `dependencies.md` que fala dele.

### C. A tag e o `release.yml`

10. **Antes da tag, duas conferências.** A coerência das docs com a `0.8.0` (D-363): o README nos dois idiomas, os READMEs
    dos pacotes, o `docs/architecture.md`, o guia do Datadog e o site, lidos contra a seção `[0.8.0]` do `CHANGELOG.md`. O aviso
    das variáveis OTLP por sinal (80.10) está nos dois READMEs. E o board da Miro, com o `git diff` do `docs/architecture.md`
    entre o subtítulo do board e o commit do release, e um print de cada idioma sem login.
11. O dono presente e confirmando (D-361), e a tag `v0.8.0` no commit que a auditoria indicar. A tag dispara o `release.yml`.
12. Acompanhar o `release.yml`. Tudo até o push para o nuget.org não publica nada. Falha de fora do código se reexecuta.
13. Contar as linhas `Your package was pushed`: 3 por pacote, **27**.
14. Conferir o que foi publicado: os 9 pacotes em `0.8.0`, os 8 satélites pedindo `[0.8.0]` (D-231), o README e o ícone de
    cada página, os símbolos, e o `schema.sql` embutido nos dois pacotes de storage (80.3).
15. O pacote publicado num app novo, com o `nuget.config` limpo, no `net10.0` e no `net8.0`.
16. A limpeza do cache: nenhuma pasta `0.8.0-*` no cache global, e as pastas de sonda removidas.

### D. Depois da tag

17. **A página de Release,** no molde da `v0.7.0`: um parágrafo de abertura, a lista "If you update from 0.7, check these
    first:" e a seção `[0.8.0]` do `CHANGELOG.md`. O texto é escrito depois de a Fase 80 fechar, a partir das PRs, e passa
    pelo dono. Candidatos à lista, porque mudam o que a pessoa já usa: os três nomes removidos; o `sql` do OTLP, que sai na
    `0.9.0`; o `persistence.failures`, que muda de sentido na `0.9.0`; o `IncludePatterns` e o `ExcludePatterns` depreciados;
    o `enum` do MCP que recusa o `"1"`; o `detail` nas respostas de erro; a trace cancelada da Fase 77; e o `schema.sql` que
    passa a vir embutido no pacote.
18. **O site, no mesmo dia,** numa PR no `netapiflow-site` que a auditoria mergeia, como na `0.7.0`. Três coisas:
    - **O merge da PR da 80.11,** os prints do Datadog, que ficou aberta desde a 79.1 (D-393). Antes do merge, o link para
      `blob/main/docs/guides/datadog.md` responde, porque o guia já chegou à `main`.
    - A atualização do site para a `0.8.0`: os nomes removidos, se a 79.3 achou algum, e a demo refeita das fixtures da tag,
      com a explicação do trace lento (80.8).
    - O passo da Fase 76 verde contra a `0.8.0` recém-publicada.
    A ordem entre a PR da 80.11 e a da atualização é da auditoria. Se as duas mexerem na mesma seção, a segunda se rebasea.
19. O back-merge: PR de `main` para `develop`, com "Create a merge commit", nunca squash. O conflito no título do
    `CHANGELOG.md` fica com a versão da `main` (D-316).
20. **A PR de `chore/*` no `develop`,** depois da publicação, do back-merge e do passo 15: `previous-published-version.txt`
    para `0.8.0`, `expected-differences.json` para `[]`, e as linhas do `PublicAPI.Unshipped.txt` para o `Shipped`, pacote a
    pacote (D-265). Na mesma PR saem os três `CompatibilitySuppressions.xml` da 79.3, do núcleo, do `NetApiFlow.Dashboard` e do
    `NetApiFlow.Mcp` (D-278, D-402). A baseline do `pack` lê o `previous-published-version.txt`, e com ela na `0.8.0` as
    supressões ficam desnecessárias, o que reprova o `pack`. Uma mudança sem a outra quebra o build. Entre o corte e o back-merge, nenhuma PR que mexa no `CHANGELOG.md` entra no `develop` (D-315).
21. A Planejadora registra o release e abre a `0.9.0`, que remove o que a `0.8.0` depreciou.

## O que espera o dono

- **O `visual-quality` obrigatório na `main`:** a autorização para a auditoria o acrescentar, antes do passo 8 (D-395).
- **O ok da `main`** (D-363): ver o conteúdo da PR do passo 8 e dizer que pode entrar.
- **A tag e a publicação, com o dono presente e confirmando,** no passo 11. É a regra das instruções do dono à auditoria, de
  03/12/2026: "Tag e publicação no nuget.org só com o dono presente e confirmando." É a mesma do D-361.
- **O texto da página de Release:** a abertura e a lista "check these first", no passo 17.
- **A revogação da chave `netapiflow-guia`** no Datadog, depois do adendo ou no fim do trial (seção do guia, item 4).
- **Se o trial acabar antes do adendo:** criar outra conta ou soltar o guia só com traces (D-390).

**A pergunta escrita para o dono:** a `0.8.0` vai ser divulgada? Se sim, onde e por quem. O dono disse que o plano não precisa
se preocupar com data de divulgação (D-329), e os itens 1, 20 e 21 continuam com ele.

## O que a Planejadora não conferiu

Este rascunho foi escrito do plano das Fases 79 e 80, do `versao-0.8.0.md`, do `release-0.7.0.md` e das decisões até a D-395,
no `develop` em `8116856`. A Planejadora não leu o `ci.yml` nem o `release.yml` atuais. A proteção da `main` do passo 8 é a que a auditoria conferiu em
19/12/2026. A lista do
`CHANGELOG.md` sai do plano, e só a parte da Fase 77, da 79.0 e da 79.2 foi conferida no arquivo, em `8116856`. A tabela dos estados novos do painel está incompleta de propósito, e fecha com a
Fase 80.

## Anexo: o que cada PR da `0.8.0` muda nas matrizes do D-318

Pedido da auditoria (D-395), para o portão 2, como o anexo do `release-0.7.0.md`. A base é o back-merge da `0.7.0` (#616,
`a886843`), e o anexo inclui o hotfix da `0.7.1` (#647 na `main` e o back-merge #649). Para cada PR de código que entrou
depois: o que ela muda em autorização, em integrações, em `PathBase` e proxy e no mapa de cobertura do CI, ou "nada". Cada
linha saiu do corpo da PR, no regime mínimo (D-272): ninguém leu o diff para escrever esta tabela, e a auditoria confere cada
linha com sonda onde precisar. Três linhas trazem um dado que não está no corpo: as #609 e #627 dizem "de desenvolvimento"
pelo `package-lock.json` e pelo título, e a #641 diz "só de build" pela regra de empacotamento. **A lista cresce a cada
merge:** a Planejadora acrescenta a linha da PR quando recebe o recado.

| PR | Squash | Autorização | Integrações | `PathBase` e proxy | Mapa de cobertura do CI |
|---|---|---|---|---|---|
| #617 | `6d3e4e0` | Nada | Nada | Nada | `previous-published-version.txt` passa de `0.6.0` para `0.7.0`, e o job `comparison` passa a comparar com a 0.7.0 publicada. `expected-differences.json` volta a `[]`. Nenhuma guarda nova. É o passo 20 do release da `0.7.0` |
| #621 | `8f43a9c` | Nada | Cliente aborta a requisição atrás de `UseDeveloperExceptionPage` ou `UseExceptionHandler`: a trace deixa de ser `Success` e passa a `Cancelled`, com HTTP 499. O passo implícito `Endpoint` também fica `Cancelled`. Item 80 do roadmap | Nada | Guarda `77-7-aborted-trace-behind-exception-page`. O cenário `steps-of-a-request-the-client-aborts` passa a observar o status da trace, e a diferença contra a 0.7.0 entra em `expected-differences.json` |
| #622 | `be491b8` | Nada | SqlClient usado direto (Dapper, ADO.NET): o comando que o cliente aborta deixa de ser `Error` e passa a `Cancelled`, no passo e na trace. O critério é `HelpLink.EvtID` igual a `"0"` mais o aborto do cliente. Medido com os drivers 6.0.2 e 6.1.8. Item 83 | Nada | Guarda `77-6-sqlclient-command-aborted-by-the-client`. `SqlClient.IntegrationTests` 39 de 39, mais 9 testes de `DriverCancellation`. Cenário novo `database:sqlserver:client-aborts-a-command` no `real-package`, só no build novo. `comparison`: 22 cenários e 0 diferenças |
| #625 | `f68c50d` | Nada | Log: os 35 `[LoggerMessage]` de `src` passam a declarar `EventId` e `EventName` literais, com os pares da 0.7.0 publicada. Renomear um método não muda mais o par. Item 74 | Nada | Dois testes novos que leem `src`, um para o par mantido e outro para o par no nascimento. Guardas `77-0-logger-message-pair-kept` e `77-0-logger-message-born-with-pair` |
| #609 | `cf31a56` | Nada | Nada | Nada | `cross-spawn` sobe de 7.0.6 para 7.1.2 no `package-lock.json` do painel, como dependência de desenvolvimento |
| #627 | `f67beaf` | Nada | Nada | Nada | `minimatch` sobe de 11.0.9 para 11.0.10 no `package-lock.json` do painel, como dependência de desenvolvimento |
| #629 | `da2b6a1` | Nada | Nada | Nada | `xunit.runner.visualstudio` sobe de 4.0.1 para 4.0.2 em `Directory.Packages.props`. É só de teste |
| #630 | `4ceec0b` | Nada | Nada | Nada | Na PR, `detect-changes` lista os arquivos a partir do merge-base (`$BASE_SHA...$HEAD_SHA`). Uma PR só de `.md` aberta antes de um merge de código passa a dar `docs_only=true`. O `push` não muda. Teste em `scripts/detect-changes.test.mjs` e guarda `77-1-detect-changes-from-the-merge-base`. Item 77 |
| #628 | `3f43a48` | Nada | Nada | Nada | Grupo npm do painel com 10 atualizações: oito pacotes `@angular/*` sobem de 22.3.0 para 22.3.2, e `prettier` sobe de 3.10.1 para 3.10.2. Os `@angular/*` de runtime vão no bundle do painel |
| #632 | `d83bc66` | Nada | README nos dois idiomas: a frase do `OpenTelemetry.Instrumentation.AspNetCore` 1.21.0 no .NET 8 passa a citar o aviso do `System.Diagnostics.DiagnosticSource` 11.0.0 e o `MissingMethodException` com o SDK 1.20.1. O conselho não muda. Item 75 | Nada | Teste `ObsoleteMessageTests.EveryObsoleteInSrc_NamesItsReplacementAndTheVersionItLeaves`: todo `[Obsolete]` de `src` precisa dizer o substituto e a versão da remoção. Guarda `77-4-obsolete-names-replacement-and-version`. A 77.2 fica sem guarda |
| #633 | `3e84d2d` | Nada | Nada | Nada | `openBrowser` tenta abrir o navegador uma segunda vez, depois que o primeiro sai. Vale para `real-package` e `built-demo`. O spec de rotas do Angular deixa de carregar as páginas. Guardas `77-3-browser-open-retried-once`, `77-3-routes-spec-does-not-load-the-pages` e `77-3-browser-second-start-after-exit`. Cinco testes .NET não se reproduziram. Item 11 |
| #634 | `af4a4b1` | Nada | Nada | Nada | `visual-quality` constrói a demo e roda o detector em 24 execuções (6 telas, 2 temas, 2 tamanhos), cada uma com sonda. Só `low-contrast` e `undersized-ui-text` bloqueiam. O job deixa de terminar sempre verde. Saída nova `visual_quality_changed` no `detect-changes`. Guardas `77-5-visual-quality-blocks-on-contrast-and-small-text` e `77-5-visual-quality-runs-when-the-gate-changes`. Item 82 |
| #636 | `9ec4a10` | Nada | Cliente aborta em `Production` sem tratador de exceção: quando a resposta ainda não começou, a trace grava HTTP 499 em vez de 200. O status enviado ao cliente não muda. Item 91 | Nada | A teoria do cancelamento ganha a asserção do 499. Cenário novo `steps-of-a-request-the-client-aborts-in-production` no `comparison`: 23 cenários, 2 diferenças, 2 esperadas. Guarda `77-8-aborted-trace-records-499-without-a-handler` |
| #639 | `0b2dab0` | Nada | Endpoint Minimal API mapeado como `RequestDelegate` com verbo passa a ter o passo `Endpoint`, também com SqlClient e EF Core. `MapFallbackToFile`, `MapHealthChecks` e os hubs do SignalR continuam sem passo. Itens 79 e 92 | Nada | Testes novos em `ImplicitEndpointStepTests`, `UserRequestDelegateEndpointTests` e `EndpointStepWhenTheClientAbortsIntegrationTests`. Cenário `minimal-api-client-aborts-a-command` no `real-package`. Quatro diferenças novas anunciadas no `comparison`. Guardas `77-9-request-delegate-endpoint-step`, `77-9-aborted-request-delegate-command-keeps-endpoint-step` e `77-9-package-minimal-api-client-aborts-a-command` |
| #647 (na `main`) | `605ffb8` | Nada | Piso: no `net8.0`, `NetApiFlow.Mcp` passa a declarar `System.Text.Json` 10.0.16, por GHSA-jhxf-6qff-p2jg e GHSA-mr7c-36pq-2g89, porque o `ModelContextProtocol.AspNetCore` 2.3.1 trazia a 10.0.13. `System.Text.Json` entra no `ignore` do Dependabot. É o hotfix `0.7.1` (D-378) | Nada | `previous-published-version.txt` aponta para `0.7.0`, e `expected-differences.json` fica vazio. O snapshot do `.nuspec` do `NetApiFlow.Mcp` ganha a linha nova. `comparison`: 22 cenários e 0 diferenças. Sem guarda, porque o `NuGetAudit` (`NU1903`) e o snapshot já seguram o defeito |
| #649 | `074b68f` | Nada | Traz ao `develop` o piso do `System.Text.Json` 10.0.16 do `NetApiFlow.Mcp` no `net8.0`. O restore para de falhar com `NU1903` | Nada | `previous-published-version.txt` passa de `0.7.0` para `0.7.1`. `expected-differences.json` mantém as 6 entradas do ciclo. `comparison`: 23 cenários, 6 diferenças, 6 esperadas. Entra o snapshot do `.nuspec` do MCP com a linha nova. É o back-merge da `0.7.1` |
| #641 | `a1a7251` | Nada | Nada | Nada | Em `Directory.Packages.props`, `Microsoft.NET.Test.Sdk` sobe de 18.12.0 para 18.13.0 (só de teste), e `Microsoft.SourceLink.GitHub` sobe de 10.0.404 para 10.0.405 (só de build). A major 11 ficou de fora (#642, item 95) |
| #655 | `5cb1463` | Nada | Nada | Nada | O `css-what` transitivo do painel sobe de 8.0.0 para 8.1.0 no `package-lock.json`, por GHSA-4x64-245j-54h4. É só de build da toolchain do Angular, fora do `dist/` e do `.nupkg`. Gate do front verde, com 738 testes. Substitui a #643 do Dependabot |
| #648 | `f5ae916` | Nada | Nada | Nada | Grupo npm do painel com 17 atualizações: `@angular/*` para 22.3.3 ou 22.3.4, `@angular/build` e `@angular/cli` para 22.3.1, `@dagrejs/dagre` 3.1.5, `eslint` 10.17.0, `jsdom` 31.3.0, `prettier` 3.10.3, `typescript-eslint` 8.76.0 e `@types/d3-selection` 3.0.14. Os `@angular/*` de runtime vão no bundle do painel |
| #658 | `e49b9e1` | Nada | Nada. Muda só a API pública (`IncludedPaths` e `ExcludedPaths`, item 32), e as chaves de configuração continuam as mesmas | Nada | Teste novo `PathOptionNamesTests`. O teste dos `[Obsolete]` de `src` passa a conferir as duas mensagens novas, que citam a 0.9.0. `PublicAPI.Unshipped.txt` do `NetApiFlow` ganha 2 linhas. Sem guarda, porque é renomeação com depreciação |
| #660 | `027c15e` | Nada | OpenTelemetry e OTLP: com `CaptureSqlText` ligado, o passo SQL do SqlClient e do EF Core grava `db.query.text` no `Activity`, junto com `sql`. O export OTLP manda os dois na 0.8.0, e o `sql` sai na 0.9.0. REST, SSE, MCP e storages continuam só com `sql`. Item 42 | Nada | Testes novos: `SqlStatementExportTests` (export real com exportador em memória), dois casos em `FlowActivityListenerTests` e o caso `true` de `FlowDbCommandInterceptorTests`. Nenhuma linha em `expected-differences.json`. Sem guarda, porque é adição |
| #666 | `079baa5` | Nada | **O `Meter` do `IMeterFactory` do host** (item 33). Dois hosts no mesmo processo passam a ter medições separadas. O nome do `Meter` (`NetApiFlow`) e o dos contadores não mudam, e um `MeterListener` pelo nome continua vendo os dez. Três contadores novos: `netapiflow.persistence.dropped`, `netapiflow.sse.clients.refused` e `netapiflow.sse.events.dropped`. O `netapiflow.persistence.failures` continua contando a fila cheia na `0.8.0`. O `AddNetApiFlowOtlpExport` segue só com traces | Nada | `FlowMetricsMeterFactoryTests` e `LimitCountersIntegrationTests`, novos, com o `tests/Shared/MeterProbe.cs` ligado aos dois projetos. Nenhuma linha em `expected-differences.json`. Sem guarda, porque é acréscimo e troca de origem do `Meter`. Custo: o teste de alocação, pela D-396 |
| #671 | `2563c7a` | Nada | Nada | Nada | Só o `.github/dependabot.yml`: a major do `Microsoft.SourceLink.GitHub` no `ignore` do NuGet (item 95), na forma da linha do `SQLitePCLRaw*`. Só vale quando a `0.8.0` chegar à `main` (passo 9). Nenhum job e nenhum teste mudam. Sem guarda, porque não é defeito do produto |
| #677 | `fc12a69` | Nada | O MCP: o `UseNetApiFlowMcp` sai, e fica o `MapNetApiFlowMcp`. O painel: o `UseNetApiFlowDashboard` sai, e fica o `MapNetApiFlowDashboard`. A classe `NetApiFlow.NetApiFlow` sai, e fica a `Flow`. Os três encaminhavam desde a `0.6.0` (79.3, ADR-0029) | Nada | O `ObsoleteNamesIntegrationTests` sai com os nomes (4 testes, e o `IntegrationTests` passa de 613 para 609). O `comparison-app` passa a `MapNetApiFlowDashboard`, sem o `#pragma` e sem o alias, e continua compilando contra a `0.7.1`. Três `CompatibilitySuppressions.xml` (núcleo, painel e MCP), que saem no passo 20 (D-402). Nenhuma linha em `expected-differences.json`. Sem guarda, porque é remoção planejada |
| #682 | `116d942` | Nada | Os storages: perdem a concessão do núcleo e compilam os cinco helpers de `src/Shared/` como fontes ligadas (ADR-0030). A `TraceStoreSchemaMissingException` fica pública no namespace `NetApiFlow`, e um storage de terceiro pode lançá-la para ganhar o 503. O MCP lê o `DataKey` público. A frase do 503 e do erro do MCP muda, e o banner do painel muda nos dois idiomas (D-406) | Nada | Os `extern alias` do D-404 no `NetApiFlow.Storage.Tests`. Três guardas novas (`80-0-schema-missing-sentence-rest`, `-mcp` e `-banner`), e a `75-storage-schema-missing-banner` aponta para o nome novo do teste: 285 guardas. Cinco linhas no `PublicAPI` do núcleo. O `visual-quality` rodou, com o detector de 4 execuções e 1 aviso antes e depois. Nenhuma linha em `expected-differences.json` |
| #684 | `b783d9f` | Nada | O app do usuário: oito opções novas em `LimitsOptions`, lidas de `NetApiFlow:Limits:<Nome>`, com os padrões da `0.7.1`. Um valor fora do intervalo para o app na partida. O `MaxErrorMessageLength` vai de 1 a 300 e só encurta, e vale igual para o erro do trace, os logs, os spans de fora e os passos (D-407). O painel recebe o `MaxSseClients` e os dois tamanhos do stream pelo `SseBroadcaster` | Nada | Os testes dos padrões, do binder e da validação (17 casos e o 300 aceito), e os de comportamento do recorder, do sanitizador e do broadcaster. Dezesseis linhas no `PublicAPI` do núcleo. Nenhuma guarda nova, porque não corrige defeito: 285 guardas. O `comparison` deu 23, 6 e 6, sem linha nova em `expected-differences.json` |
| #686 | `4f3f8c8` | Nada | O painel: os detalhes de uma trace concluída e lenta pedem o `GET /metrics/components`, uma vez por trace, e explicam onde foi o tempo, com a ressalva do tail sampling lida do `GET /config`. Nenhuma rota, campo ou opção nova. A demo foi regravada com 10 execuções por cenário, e o gerador passa a pedir o `api/deploys` com `from` e `to` | Nada | O `slow-trace-explanation.spec.ts` (11 casos) e 8 casos novos no `flow-details-panel.component.spec.ts`. O `built-demo` deu 50 de 50 traces e 6 de 6 telas, e o `visual-quality` passou. Nenhuma guarda nova, e o conserto do gerador diz por que não tem: 285 guardas |
| #690 | `fdb4260` | Nada | O storage de terceiro: o `TraceStats` ganha o `CancelledCount`, um `int?` sem `required`, e um storage compilado contra a `0.7.1` carrega e responde `null`. Os três storages o preenchem sem consulta nova. O `GET /flow/api/metrics` ganha o `cancelledCount`, `null` quando o storage não informa, e o `errorRate` não muda. O cartão "Bem-sucedidas" deixa de contar as canceladas, e com `null` mostra o número antigo com "~" e a dica nos dois idiomas | Nada | Duas guardas novas (`80-7-cancelled-not-successful-card` e `80-7-cancelled-count-in-trace-stats`): 287 guardas. O `Storage.Tests` foi a 232 e o `IntegrationTests` a 613. Duas linhas no `PublicAPI` do núcleo. A demo foi regravada pelo gerador corrigido da #686, com 106 fixtures, e o `built-demo` deu 50 de 50 e 6 de 6. O `comparison` deu 23, 6 e 6 |
| #696 | `0620e85` | Nada | O app do usuário: cada um dos sete satélites registra, no próprio `Add*`, um `IHostedService` que compara a versão do núcleo carregado com a dele e dá um aviso, `CoreVersionDiffers`, uma vez na partida, quando diferem. Nunca lança. O `AddNetApiFlowSource` e o `NetApiFlow.Testing` ficam de fora | Nada | O `CoreVersionCheck` em `src/Shared/Versioning/`, ligado nos sete. Testes de registro e de versão diferente e igual, com o `Storage.Tests` pelos aliases `pg::` e `sql::`, e um teste de custo com 1 aviso em 5 requisições. Uma linha na lista de pares do `LoggerMessageEventIdTests`. Nenhuma linha pública e nenhuma guarda nova: 287 guardas. O `comparison` deu 23, 6 e 6 |
| #699 | `051d2e6` | O papel só leitura: o `NetApiFlowOptions.DashboardWritePolicy`, com a chave `NetApiFlow:DashboardWritePolicy`. O `DELETE /flow/api/traces` e o `POST /flow/api/deploys` avaliam a política depois do portão e respondem 403 com `problem+json` e `detail`. Fechado por padrão: uma política não declarada, ou sem `AddAuthorization`, dá 403, com o aviso `WritePolicyNotDeclared`. Com o `IFlowAccessFilter`, o filtro decide sozinho. O portão do painel e o do MCP são um arquivo só, `src/Shared/AccessGate/`, sem mudar a ordem nem os textos de recusa | O `GET /flow/api/config` ganha o `writeAllowed`, sem tela nova (D-417). O MCP não muda | Nada | O `DashboardWritePolicyTests` (9 testes) e o teste que acha as rotas de escrita sozinho (R-39), visto falhando antes. O `IntegrationTests` foi a 636. Duas linhas no `PublicAPI` do núcleo e uma na lista de pares da 77.0. Nenhuma guarda nova: 287. A demo ganhou o campo no `config.json`, e o `built-demo` deu 50 de 50 e 6 de 6. O `comparison` deu 23, 6 e 6 |
| #701 | `92a9d6f` | Nada | Os dois storages: as opções vêm do `IOptions<T>`, por `services.Configure<T>`, pelo `configure` da chamada e pela seção `NetApiFlow:Storage:PostgreSql` (e `:SqlServer`), e duas chamadas valem sobre um objeto só. O prefixo é validado na partida. O PostgreSQL ganha duas sobrecargas com o `NpgsqlDataSource`, que dividem o pool do app e nunca o descartam. O `GetSchemaScript()` de cada classe de opções devolve o `schema.sql` embutido com o prefixo. Um `null` literal no segundo argumento do `AddNetApiFlowPostgreSqlStorage` passa a dar `CS0121` | Nada | O `Storage.Tests` foi a 260, com os testes das sobrecargas, do script com prefixo próprio num banco vazio e da equivalência com o schema criado sozinho (R-38). O cenário `schema-script` do `real-package` roda o script do membro, nos dois bancos. Quatro linhas no `PublicAPI` dos storages. Nenhuma guarda nova: 287. O `comparison` deu 23, 6 e 6 |
| #703 | `9d14841` | Nada | A API REST: todo erro tem `detail` no `problem+json`, com o valor recebido e como corrigir. Um caminho inexistente sob `/flow/api/` dá 404 com `problem+json`, e não mais o `index.html`. O `status` do `GET /traces` aceita só os cinco nomes, como o MCP, e deixou de aceitar número e soma. O 503 do stream cita o `Limits.MaxSseClients`, e o `POST /deploys` separa o 415, o JSON malformado e o `label` ausente. O MCP: o `status` do `list_recent_traces` vira `enum` dos cinco nomes, e o `limit` vai de 1 a 200 | Nada | O `DashboardErrorDetailTests`, num host em `Production`, e o `ListRecentTracesSchemaTests` com o cliente oficial, 22 casos por TFM. O `IntegrationTests` foi a 681 e o `Mcp.Tests` a 242. Quatro guardas novas, 291. Sem linha pública. O `comparison` deu 23, 6 e 6, e o `built-demo` 50 de 50 |
| #706 | `896ae2a` | O painel num app só de JWT, desligado por padrão. O `AddNetApiFlowDashboardCookie()` liga o `POST {painel}/api/session`, que troca o token validado pelo `JwtBearer` do app por um cookie `__Secure-NetApiFlow.Dashboard`: `HttpOnly`, `Secure` sempre, `SameSite=Strict`, com o caminho do painel sob o `PathBase`. Ele dura o menor entre o `MaxLifetime` (30 min) e o `exp` do token, e nunca renova. A troca passa pelo portão, pela política e pelo `RequestOriginGuard`. O cookie autentica só o painel: a API do app e o MCP dão 401 com ele. Com a troca ligada, a casca do painel carrega sem credencial e sem dados | A rota de troca fica fora do OpenAPI do app. O MCP não muda | O caminho do cookie segue o `PathBase`, e o `Secure` vale com o app vendo HTTP e `X-Forwarded-Proto: http`, provado por teste de host. O proxy reverso real fica com a auditoria, no inventário | O `DashboardCookieExchangeTests`, nos dois TFMs. O `IntegrationTests` foi a 711, e o `test:ci` a 827. Oito linhas no `PublicAPI` do painel. Nenhuma guarda nova: 291. O `visual-quality` passou, o `comparison` deu 23, 6 e 6, e o `built-demo` 50 de 50 |
| #708 | `c697150` | A correção da 80.6, achada pela sonda de fechamento. O portão do MCP recusa com 401 uma requisição cuja única identidade seja a do cookie do painel, também quando o MCP usa a mesma política do painel e ela lista o esquema do cookie. O bearer continua passando. O nome do esquema vem de uma constante só, e o valor e o `PublicAPI` não mudam | O MCP: o `tools/list` com o cookie deixa de responder 200. O aviso `CoreVersionDiffers` manda todos os pacotes para a maior das duas versões, e não mais de volta à antiga | Nada | O teste do cookie no MCP com a política compartilhada, visto falhando antes, e a guarda `80-6-cookie-mcp`: 292. Os 7 casos da mensagem de versão, que a PR diz não terem sido vistos falhando. O `IntegrationTests` foi a 721. O `comparison` deu 23, 6 e 6 |
| #711 | `3dd030d` | Nada no código. O README deixa de dizer que o `Origin` tem de vir: um `DELETE` ou um `POST` sem `Origin` passa, e só um `Origin` diferente do painel é recusado. Os cabeçalhos de segurança saem em toda resposta do NetApiFlow, o 403 e o 404 do portão incluídos, e não no 401 e no 403 do middleware de autorização do app, que vêm antes | A tag `netapiflow.error.message` da `Activity`, que o OTLP exporta, passa a seguir o `Limits.MaxErrorMessageLength` num passo dentro de uma requisição, e fora dela continua em 300. O README cita o `logging/setLevel` do MCP, e os blocos do EF Core e do Serilog ganham os usings | Nada | A guarda `80-inventory-error-tag-limit`, vista falhando antes: 293. O `IntegrationTests` foi a 724. O `comparison` deu 23, 6 e 6 |

**As PRs só de documentação não mudam nenhuma das quatro:** #618, #605, #619, #620, #623, #624, #626, #631, #635, #637,
#638, #646, #650, #652, #654, #645, #656, #657, #659, #661, #662, #663, #664, #665, #667, #668, #669,
#670, #672, #674, #675, #676, #678, #679, #680, #681, #683, #685, #687, #688, #689, #691, #692, #693, #694, #697, #700, #702, #704, #705, #707, #709
e esta.
