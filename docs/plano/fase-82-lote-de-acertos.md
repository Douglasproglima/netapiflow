# Fase 82: o lote dos acertos (D-430, segunda fase da `0.9.0`)

**Estado (28/12/2026):** aberta (D-437). A auditoria leu e aprovou o plano, com dois acréscimos já feitos. A Fase 81 fechou, e a primeira tarefa é a 82.0.

São nove dos dez itens do lote. O décimo, o 100 (a demo sem erro), fica na Fase 84, para a demo ser regravada uma vez só.

| Tarefa | Item | O que faz | Classe (D-142) |
|---|---|---|---|
| 82.0 | 96 | O teste do stream para de falhar à toa | Mecânica, se a causa abaixo se confirmar |
| 82.1 | 94 | O cliente que desiste não vira falha no passo de cima, com o EF Core | Mecânica, com um ponto de parada |
| 82.2 | 102 e 105 | O passo abre sem o banco, e o painel sobrevive a um erro | Mecânica, com um ponto de parada |
| 82.3 | 97 | As variáveis `OTEL_EXPORTER_OTLP_TRACES_*` passam a valer | Mecânica, com um ponto de parada |
| 82.4 | 101 | O `GET` em `/flow/mcp` responde 405 | Mecânica, com um ponto de parada |
| 82.5 | 103 e 99 | Dois textos do README | Mecânica, só texto |
| 82.6 | 104 | O script que confere a demo aceita a do site | Mecânica |

Uma PR por tarefa. As causas abaixo vêm de leitura do código no `develop` em `0009bd8`, sem rodar nada. **Cada tarefa reproduz antes de
consertar,** e, se a causa for outra, relata antes de seguir.

## Tarefa 82.0: o teste do stream que conta errado (item 96)

O teste é o `DashboardSseTests.Stream_WithConcurrentTraces_NeverMixesEventsAcrossTraces`. Falhou uma vez no CI: leu um evento da `a` e três
da `b`, e esperava dois de cada.

**A causa provável é do teste, e não do stream.** O roadmap dizia que cada trace emite dois eventos. São três: `TraceStarted`,
`TraceCompleted` e `TracePersisted`, que sai quando o storage grava, em outra thread. O teste termina a `b` antes da `a` e lê só quatro
eventos. Se a gravação da `b` for rápida, a ordem é: `a` começou, `b` começou, `b` terminou, `b` gravada. Dá exatamente um e três.

1. **Reproduzir:** o teste espera a gravação da `b` antes de terminar a `a`. Com isso, a contagem de hoje deve falhar sempre.
2. **O conserto:** o teste lê os seis eventos e exige, em cada trace, os três tipos nessa ordem, cada `EventId` uma vez só. Fica mais forte
   do que era, porque passa a pegar também um evento repetido.
3. **Procurar o mesmo engano** nos outros testes que leem um número fixo de eventos do stream.
4. **O limite da investigação.** A Executora provoca essa ordem e, se o teste não falhar, o roda 200 vezes em cada TFM. Se a causa não
   aparecer aí, a tarefa entrega o teste que registra o tipo e o `EventId` dos eventos quando falhar, relata, e a fase segue.

Sem linha no `guards.json` nem no `CHANGELOG.md`, se a causa for do teste: não houve defeito no pacote.

**Pronto quando:** o vermelho provocado está na PR, e o teste passa repetido nos dois TFMs. Ou o limite foi atingido, e o teste que registra os
eventos entrou.

## Tarefa 82.1: o cliente que desiste, com o EF Core (item 94)

Um cliente aborta no meio de um comando do EF Core. O passo do banco fecha `Cancelled`, e o `Endpoint` fecha `Error`.

**A causa provável, para o SQL Server.** O driver avisa o cancelamento com uma `SqlException`. O interceptador do EF Core marca o passo dele com
uma `OperationCanceledException` nova, e não com a `SqlException`. Quando a `SqlException` sobe, nenhum passo a assumiu, então o primeiro
de cima vira a origem do erro. O `FlowStep.MarkError` só reconhece como cancelamento a `OperationCanceledException`.

1. **Medir antes, com SQL Server real,** na `0.8.0` publicada e no `develop`: a requisição abortada com o EF Core, num Minimal API e num
   controller, em `Development` e em `Production`. Medir também com o PostgreSQL. **A medição tem uma leitura e uma escrita,** com o
   `SaveChangesAsync`, nos dois bancos. Nenhum teste do repositório cobre hoje um `SaveChangesAsync` abortado.
2. **O conserto:** o passo que recebe uma exceção que o `DriverCancellation.IsReportedBy` reconhece ganha a mesma marca de cancelamento, com a
   mesma condição do SqlClient direto: o cliente abortou a requisição. Vale para qualquer passo por onde a exceção sobe.
   - **A exceção embrulhada pelo EF Core conta.** O `SaveChangesAsync` deve embrulhar a falha do driver numa `DbUpdateException`, que não é
     `DbException`, e o `IsReportedBy` de hoje a recusa. A regra olha a causa dentro dela. A medição confirma o tipo.
   - **A exceção que o usuário embrulha não conta.** Uma `OrderException` com a `SqlException` dentro continua `Error`, porque foi o código
     dele que a lançou. Por isso a regra reconhece a exceção do EF Core, e não qualquer causa interna.
   - O núcleo continua sem depender do EF Core. O status da trace, que usa o mesmo `IsReportedBy` no middleware, segue a mesma regra.
3. **O que não pode mudar,** com teste para cada um:
   - sem abort, a mesma `SqlException` continua `Error`;
   - o `CommandTimeout` continua `Error`;
   - o SqlClient direto continua como na `0.8.0`;
   - uma exceção do próprio usuário, lançada depois do abort, continua `Error`;
   - uma exceção do próprio usuário que embrulha a do driver continua `Error`.
4. **A guarda** no `guards.json`, com o teste em SQL Server real visto falhando, e um cenário permanente no `real-package`, ao lado do
   `client-aborts-a-command`.
5. **O `CHANGELOG.md`,** em `### Fixed`. A linha diz que a contagem de erro do componente de cima cai nesse caso.

**Ponto de parada:** se o conserto pedir membro público, parar e relatar.

**Pronto quando:** a trace inteira do aborto fica `Cancelled`, sem nenhum passo `Error`, na leitura e no `SaveChangesAsync`, nos dois bancos, e
os cinco casos de controle passam.

## Tarefa 82.2: o passo abre sem o banco, e o painel sobrevive ao erro (itens 102 e 105)

Vão na mesma PR, em dois commits, porque um clique mostra os dois.

### No servidor (102)

O `GetSpanDetail` acha o passo em memória e depois pede a mediana ao storage. Sem as tabelas, a rota inteira dá 503.

1. **A regra:** o passo que está em memória abre sempre. Se o storage falhar ao dar a mediana, a resposta sai com `medianDurationMicros` e
   `deltaFromMedianMicros` nulos, que o contrato já permite.
2. **Vale para qualquer falha do storage,** e não só para a falta das tabelas. A exceção é o cancelamento da própria requisição, que segue o
   caminho de hoje. A falha vira uma linha de log, sem repetir a cada clique.
3. **O que não muda:** a trace que não está em memória continua dando 503 sem as tabelas, e 404 quando não existe.
4. **Medir com o banco fora do ar,** nos dois bancos: quanto tempo o clique espera. Hoje ninguém sabe.

**Ponto de parada:** se o clique com o banco fora do ar esperar mais de 2 segundos, a Executora relata o número. Limitar essa espera é
decisão de desenho, e não entra sozinha.

### No painel (105)

O `switchMap` do `api.getSpan`, no `flow-page.component.ts`, não trata erro. O primeiro erro encerra a assinatura, e os cliques seguintes não
fazem nada.

1. **O conserto:** o erro é tratado dentro do `switchMap`, com o `catchAsResult` que o resto do painel usa. O clique seguinte volta a pedir.
2. **O painel avisa.** No lugar dos detalhes, uma mensagem nos dois idiomas (D-406) diz que o passo não pôde ser aberto. Com o 503 do
   schema, o alerta de hoje continua. O detalhe do passo anterior não fica na tela sob o passo novo.
3. **O teste, igual ao que a auditoria fez no navegador:** um clique num passo dá erro, o storage volta, e o clique seguinte abre o passo sem
   recarregar a página.
4. **O resto do painel, já lido.** Os outros `switchMap` do `ClientApp` que chamam a API tratam o erro. Falta o tratamento em
   `architecture.component.ts`, na lista de endpoints: é um pedido único, e o erro só deixa a lista vazia, sem aviso. A tarefa confere e
   põe a mensagem que a tela já tem.

### Os textos e a guarda

- **Os dois READMEs,** no trecho das tabelas que faltam: a trace terminada só responde 503 depois de sair da memória. "The live view keeps
  working" passa a ser verdade, e diz que o passo abre sem a mediana.
- **Duas linhas no `guards.json`,** uma de cada lado. A do painel cita o nome completo do teste do Vitest.
- **O `CHANGELOG.md`,** em `### Fixed`, com as duas.
- **O detector** nas telas do Fluxo, nos dois temas e nos dois tamanhos (`design-quality.md`).

**Pronto quando:** sem as tabelas, o passo de uma trace em memória abre; e, depois de um erro, o clique seguinte faz a requisição.

## Tarefa 82.3: as variáveis OTLP por sinal (item 97)

O README do exportador diz que o `AddOtlpExporter` não lê as variáveis `OTEL_EXPORTER_OTLP_TRACES_*`. O `AddNetApiFlowOtlpExport` usa esse método,
então as ignora em silêncio. Ele passa a lê-las.

**As cinco:** `ENDPOINT`, `PROTOCOL`, `HEADERS`, `TIMEOUT` e `COMPRESSION`.

**A ordem, do mais fraco para o mais forte:** o padrão do exportador, a variável geral, a variável do sinal, o
`Configure<OtlpExporterOptions>` do app, e o `ConfigureOtlpExporter`.

1. **A leitura usa a mesma configuração do app** que o exportador usa para as gerais, e não o ambiente direto.
2. **O endpoint do sinal vai como está,** sem o exportador acrescentar `/v1/traces`. É a regra da especificação, e o teste compara o endereço que
   o receptor viu.
3. **Um valor que não se lê é ignorado,** com um aviso que diz o nome da variável e **nunca o valor**, porque os headers levam a chave da conta. A
   variável geral continua valendo.
4. **Só o nosso exportador muda.** O app que tem o próprio `AddOtlpExporter` não pode passar a ler essas variáveis por nossa causa. As opções
   sem nome são compartilhadas, então este caso tem teste.

| # | O que está definido | O que vale |
|---|---|---|
| 1 | Só a geral | A geral, como hoje |
| 2 | Só a do sinal | A do sinal |
| 3 | As duas | A do sinal |
| 4 | As duas e o `ConfigureOtlpExporter` | O `ConfigureOtlpExporter` |
| 5 | A do sinal só para o endpoint, e a geral para os headers | Cada uma no seu campo |
| 6 | A do sinal com valor inválido, e a geral certa | A geral, com o aviso |
| 7 | O app com exportador próprio, ao lado do nosso | O do app não muda |
| 8 | A do sinal e um `services.Configure<OtlpExporterOptions>(...)` do app, sem o `ConfigureOtlpExporter` | O que o app escreveu |

**O caso 8 existe hoje:** o README do exportador documenta essa forma, e o `OwnTracingTests` a usa. O código do app já vence a variável geral, e
continua vencendo a do sinal. Ler a variável dentro do `AddOtlpExporter`, que é o lugar óbvio, passa por cima dele.

**Ponto de parada:** os casos 7 e 8 puxam para lados opostos, porque as opções sem nome são compartilhadas. Se os dois não couberem juntos só
com a API pública do exportador, parar e relatar.

**Os textos:** sai o aviso "The per-signal variables do not work" dos dois READMEs, e entra a ordem. No guia do Datadog, mudam a seção das
variáveis e o primeiro item de "If nothing shows up", dizendo a partir de que versão vale. No `CHANGELOG.md`, em `### Changed`: quem tem as
duas definidas passa a mandar para o endereço do sinal.

**Pronto quando:** os oito casos têm teste com o receptor falso do projeto de teste, e nenhum teste muda o ambiente do processo.

## Tarefa 82.4: o `GET` em `/flow/mcp` (item 101)

No modo sem sessão, o SDK do MCP não abre o `GET`. A rota do painel que pega tudo abaixo de `/flow` responde no lugar, com o HTML e 200. A
especificação do MCP pede `text/event-stream` ou 405 (`versao-0.9.0.md`).

1. **Medir antes** o `GET`, o `DELETE` e o `HEAD`, nos três modos de sessão, com e sem o painel, e com o caminho padrão e um fora de `/flow`.
2. **A regra:** onde o SDK não abre o `GET`, o pacote do MCP responde 405, com o `Allow` dos métodos que existem. Onde o SDK abre, não muda.
3. **A nova rota é do mesmo grupo da do MCP.** O portão de acesso vale para ela, e o `RequireAuthorization` que o usuário encadear também. Quem
   não tem acesso continua recebendo a resposta de hoje do portão, e não o 405.
4. **Dois cuidados que a leitura mostra.** Duas rotas `GET` no mesmo caminho dão erro de ambiguidade nos modos com sessão. Uma rota com `Order`
   maior que zero perde para a do painel. Então o pacote precisa saber o modo antes de abrir a rota.
5. **O documento OpenAPI do app** continua sem rota nossa.

**Os consumidores:** o MCP, com o cliente oficial nos três modos; o painel, cujas outras páginas abaixo de `/flow` continuam abrindo; e a
matriz de autorização. O achado se reproduz de fora, então vira cenário do `real-package`. A linha no `guards.json` e o `CHANGELOG.md`, em
`### Fixed`.

**Ponto de parada:** se não der para saber o modo só com a API pública do SDK, parar e relatar.

**Pronto quando:** o `GET` dá 405 no quick start, os três modos passam com o cliente oficial, e a matriz de autorização não mudou.

## Tarefa 82.5: dois textos do README (itens 103 e 99)

- **O log de recuperação (103).** Ele só sai depois de três falhas seguidas, quando o storage volta. Com uma ou duas falhas, cada uma já saiu
  como aviso, e não há linha de volta. Foi medido pela auditoria na `0.8.0`. O código não muda.
- **O prefixo no proxy (99).** O trecho do proxy cita só o `X-Forwarded-Host`. Passa a dizer que um proxy que corta um prefixo precisa mandar o
  `X-Forwarded-Prefix`, e o app precisa do `ForwardedHeaders.XForwardedPrefix`, antes do painel. Sem isso, o painel procura os arquivos no
  caminho errado.

Os dois idiomas. Se o texto ganhar um bloco de código, ele é colado num app novo e compilado (D-247). Se der, o caso do prefixo é provado com
um YARP que só corta o caminho, como na sonda da auditoria.

**Pronto quando:** os dois trechos dizem isso nos dois idiomas, e a PR cita a prova de cada um.

## Tarefa 82.6: o script que confere a demo (item 104)

O `verify-built-demo.mjs` serve a pasta na raiz. A demo do site é construída com `--base-href /netapiflow-site/demo/`, e aí tudo dá 404.

1. O script ganha um argumento com o caminho base. O padrão é `/`, então o CI e o `design-quality-gate.mjs`, que usa o mesmo servidor,
   continuam iguais.
2. O servidor atende só abaixo do caminho base. Fora dele, 404, como no GitHub Pages.
3. Se o `base href` do `index.html` for diferente do argumento, o script falha na hora e diz os dois valores.
4. Um teste no `verify-built-demo.test.mjs` para o caminho base, e o uso no `scripts/README.md`.

**Pronto quando:** o script passa na demo construída para a raiz e na construída para o site. A skill `/release` é da Planejadora, que troca o
servidor improvisado por esse comando depois do merge.

## O critério que vale para a fase inteira

- `dotnet build`, `dotnet test` e `dotnet format` limpos nos dois TFMs, e o gate do front na 82.2.
- **Nenhuma linha nova ou removida no `PublicAPI`.** Se alguma tarefa pedir, para e relata.
- Cada PR com a seção "Consumidores do contrato". O board da Miro não deve ser afetado, porque nenhum diagrama muda. A 82.4 confere.
- Toda linha de log nova nasce com `EventId` e `EventName` fixos. A 82.2 e a 82.3 têm uma cada.
- Textos públicos sem número de decisão, fase ou item.
- **O custo.** A 82.1 mexe no caminho de um passo que falhou, e não no de sucesso. As outras não tocam o caminho da requisição. A auditoria
  decide pelo diff se pede medição (D-396).

## O fechamento

É da auditoria, com o pacote real e a `0.8.0` publicada lado a lado. O que ele olha além do CI: o clique num passo com o banco fora do ar, num
navegador; as variáveis do sinal contra um receptor OTLP de verdade; e o `GET` do MCP com um cliente real.

## Versionamento e fluxo

- `0.9.0`. A partir do `develop`, na ordem 82.0 a 82.6. Nenhuma depende da outra. A 82.2, a 82.3 e a 82.5 mexem no README, então cada uma
  parte do `develop` já com a anterior.
- A Executora abre a PR e para. O merge é da auditoria (D-198), e termina com a limpeza do ambiente.

## Fora de escopo

- O item 100, a demo com erro, e o 98, os botões: Fase 84.
- O item 93, a trace que o cliente aborta depois de a resposta começar.
- Limitar a espera pelo banco no detalhe do passo, se a medição da 82.2 não pedir.
- Uma linha de log a cada recuperação do storage.

## Relatório final

O que entrou em cada tarefa, com a PR e o squash. Os números medidos na 82.1 e na 82.2. As guardas novas, com o vermelho de cada uma. As
entradas do `CHANGELOG.md`. O que ficou de fora, e por quê.
