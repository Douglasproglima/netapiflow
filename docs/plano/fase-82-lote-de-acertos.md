# Fase 82: o lote dos acertos (D-430, segunda fase da `0.9.0`)

**Estado (28/12/2026):** entregue em `develop` e fechada (D-449). Aberta pela D-437. A 82.0 (#734, D-439), a 82.1 (#736, D-441), a 82.2 (#738, D-443), a 82.3 (#751, D-447), a 82.4 (#744, D-444), a 82.5 (#752, D-447), a 82.6 (#753, D-448), a 82.7 (#748, D-445) e a 82.8 (#760, D-449) estão entregues.

São nove dos dez itens do lote. O décimo, o 100 (a demo sem erro), fica na Fase 84, para a demo ser regravada uma vez só. A 82.7 entrou depois (D-438).

| Tarefa | Item | O que faz | Classe (D-142) |
|---|---|---|---|
| 82.0 | 96 | O teste do stream para de falhar à toa | Mecânica. **Entregue** (#734, D-439), com a causa confirmada |
| 82.1 | 94 | O cliente que desiste não vira falha no passo de cima, com o EF Core | Mecânica. **Entregue** (#736, D-441), sem membro público |
| 82.2 | 102 e 105 | O passo abre sem o banco, e o painel sobrevive a um erro | Mecânica. **Entregue** (#738, D-443). O ponto de parada foi atingido e virou o limite de 2 segundos (D-440) |
| 82.3 | 97 | As variáveis `OTEL_EXPORTER_OTLP_TRACES_*` passam a valer | Mecânica. **Entregue** (#751, D-447). O ponto de parada não foi atingido |
| 82.4 | 101 | O `GET` em `/flow/mcp` responde 405 | Mecânica. **Entregue** (#744, D-444). O ponto de parada não foi atingido |
| 82.5 | 103 e 99 | Três textos do README | Mecânica, só texto. **Entregue** (#752, D-447) |
| 82.6 | 104 | O script que confere a demo aceita a do site | Mecânica. **Entregue** (#753, D-448) |
| 82.7 | 112, 113, 114 e 115 | A origem do erro é o passo onde a exceção nasceu | Mecânica. **Entregue** (#748, D-445). Entrou depois, por decisão do dono (D-438, D-442). O teste do caso 5 veio na #751 |
| 82.8 | 119 | O erro que o banco só manda na leitura marca o comando, com o EF Core | Mecânica. **Entregue** (#760, D-449). O ponto de parada não foi atingido. Entrou depois, por decisão do dono (D-446) |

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

**O ponto de parada foi atingido, e a auditoria decidiu limitar a espera na mesma PR** (28/12/2026, D-440). Ele dizia: se o clique com o banco fora do ar
esperar mais de 2 segundos, a Executora relata o número. Ela mediu na #738, com uma trace em memória, no PostgreSQL 17 e no SQL Server 2022:

| Situação | PostgreSQL | SQL Server |
|---|---|---|
| Banco no ar | 0,04 s | 0,33 s |
| Banco travado, primeiro e segundo clique | 45,0 s e 15,0 s | 35,3 s e 35,0 s |
| Banco parado, primeiro e segundo clique | 0,08 s e 0,01 s | 15,0 s e 0,01 s |

**O limite da espera:**

1. O passo espera a mediana por no máximo 2 segundos. Passou disso, abre sem ela, com a mesma linha de log da falha.
2. A resposta não depende de o driver obedecer ao cancelamento, nem de ele devolver a tarefa logo. Um storage que bloqueia a thread antes de devolver a
   tarefa também tem de respeitar os 2 segundos. Se o limite não pegar esse caso, a consulta sai da thread da requisição. Tem teste próprio.
3. **Uma consulta presa por vez.** Presa é a que passou dos 2 segundos e não terminou. Enquanto ela existir, o clique seguinte abre na hora, sem a mediana, e
   não começa outra. O storage pode dividir o pool de conexões com o app do usuário, e uma consulta presa por clique tomaria as conexões dele. Dois cliques
   com o banco no ar não se bloqueiam.
4. Quando a consulta presa termina, com resultado ou com erro, o clique seguinte volta a pedir a mediana. O erro dela não pode aparecer solto no processo.
5. Nenhuma opção pública.

**Medir também a mediana com o banco no ar,** com 1.000 e 50.000 traces, nos dois bancos. A consulta lê as estatísticas de todos os componentes. Se ela passar
de 2 segundos num banco saudável, o limite tira a mediana de quem hoje a tem. Nesse caso, parar e relatar.

### No painel (105)

O `switchMap` do `api.getSpan`, no `flow-page.component.ts`, não trata erro. O primeiro erro encerra a assinatura, e os cliques seguintes não
fazem nada.

1. **O conserto:** o erro é tratado dentro do `switchMap`, com o `catchAsResult` que o resto do painel usa. O clique seguinte volta a pedir.
2. **O painel avisa.** No lugar dos detalhes, uma mensagem nos dois idiomas (D-406) diz que o passo não pôde ser aberto. Com o 503 do
   schema, o alerta de hoje continua. O detalhe do passo anterior não fica na tela sob o passo novo.
   - **O 404 tem frase própria** (D-441). Ela diz que o passo não existe mais e não manda clicar de novo, porque nenhum clique resolve. Acontece, pela leitura do
     código, depois de alguém limpar as traces. Também acontece com uma trace que a amostragem não guardou e que já saiu da memória. Tem teste próprio.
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

**Pronto quando:** sem as tabelas, o passo de uma trace em memória abre; com o banco travado, ele abre em cerca de 2 segundos, e o clique seguinte abre na hora,
sem outra consulta; quando o banco volta, a mediana volta; e, depois de um erro, o clique seguinte faz a requisição.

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
| 6 | A do sinal com valor que não se lê, e a geral certa | A geral, com o aviso, e o app sobe |
| 7 | O app com exportador próprio, ao lado do nosso | O do app não muda |
| 8 | A do sinal e um `services.Configure<OtlpExporterOptions>(...)` do app, sem o `ConfigureOtlpExporter` | O que o app escreveu |

**O caso 6 é mais largo do que parecia.** Medido pela auditoria na versão do DEV, em 28/12/2026: uma chave repetida no `HEADERS` ou um `TIMEOUT` igual a 0 impedia o app de
subir, e na `0.8.0` ele sobe. Os dois são valor que não se lê, e um nome de cabeçalho inválido também. Cada um tem teste, e o aviso não diz o valor.

**O caso 8 existe hoje:** o README do exportador documenta essa forma, e o `OwnTracingTests` a usa. O código do app já vence a variável geral, e
continua vencendo a do sinal. Ler a variável dentro do `AddOtlpExporter`, que é o lugar óbvio, passa por cima dele.

**Ponto de parada:** os casos 7 e 8 puxam para lados opostos, porque as opções sem nome são compartilhadas. Se os dois não couberem juntos só
com a API pública do exportador, parar e relatar.

**Os textos:** sai o aviso "The per-signal variables do not work" dos dois READMEs, e entra a ordem. No guia do Datadog, mudam a seção das
variáveis e o primeiro item de "If nothing shows up", dizendo a partir de que versão vale. No `CHANGELOG.md`, em `### Changed`: quem tem as
duas definidas passa a mandar para o endereço do sinal.
O `CHANGELOG.md` e os dois READMEs dizem também que o endereço do sinal vai como está escrito, sem o `/v1/traces`. Quem já tem a variável com o endereço base passa a
mandar para o lugar errado, e nada avisa.

**Na mesma PR, uma sobra da 81.0 no guia do Datadog.** A lista "What it sends to Datadog" ainda diz "under the two attributes above". Desde a #726 é um atributo só, o
`db.query.text`.

**Na mesma PR, em commit próprio, o teste que faltou na 82.7 (D-445).** O cliente aborta, o passo de baixo fica `Cancelled`, o código embrulha a exceção dele, e a
origem é o passo de cima.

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

**Os textos.** Três arquivos dizem hoje o que esta tarefa muda: o `README.md`, o `README.pt-BR.md` e o `src/NetApiFlow.Mcp/README.md`. A frase é "When the
dashboard is mounted at `/flow`, a `GET` on `/flow/mcp` is answered by the dashboard, and it is a 404 outside `Development`". Ela sai. A frase de antes, a de que
um método que o endpoint não atende dá 405, também se confere: o `GET` passa a ter rota própria, atrás do portão. Então, fora de `Development` e sem política, ele dá
404 e não 405. O `DELETE` e o `PUT` ficam como a medição do passo 1 mostrar.

**Ponto de parada:** se não der para saber o modo só com a API pública do SDK, parar e relatar.

**Pronto quando:** o `GET` dá 405 no quick start, os três modos passam com o cliente oficial, e a matriz de autorização não mudou.

## Tarefa 82.5: três textos do README (itens 103 e 99, e o valor na mensagem do banco)

- **O log de recuperação (103).** Ele só sai depois de três falhas seguidas, quando o storage volta. Com uma ou duas falhas, cada uma já saiu
  como aviso, e não há linha de volta. Foi medido pela auditoria na `0.8.0`. O código não muda.
- **O prefixo no proxy (99).** O trecho do proxy cita só o `X-Forwarded-Host`. Passa a dizer que um proxy que corta um prefixo precisa mandar o
  `X-Forwarded-Prefix`, e o app precisa do `ForwardedHeaders.XForwardedPrefix`, antes do painel. Sem isso, o painel procura os arquivos no
  caminho errado.

- **O valor na mensagem do banco.** Entrou em 28/12/2026, por decisão da auditoria. O trecho "A value of the request can come back inside an exception message" só cita o `int.Parse`. Passa a
  dizer que o banco faz o mesmo, também com o `CaptureSqlText` desligado: o SQL Server põe o valor repetido na mensagem da chave duplicada, e o PostgreSQL põe o
  valor na mensagem de uma conversão que falha. O filtro só apaga os formatos que ele lista. Medido pela auditoria nos dois bancos.

Os dois idiomas. Se o texto ganhar um bloco de código, ele é colado num app novo e compilado (D-247). Se der, o caso do prefixo é provado com
um YARP que só corta o caminho, como na sonda da auditoria.

**Pronto quando:** os três trechos dizem isso nos dois idiomas, e a PR cita a prova de cada um.

## Tarefa 82.6: o script que confere a demo (item 104)

O `verify-built-demo.mjs` serve a pasta na raiz. A demo do site é construída com `--base-href /netapiflow-site/demo/`, e aí tudo dá 404.

1. O script ganha um argumento com o caminho base. O padrão é `/`, então o CI e o `design-quality-gate.mjs`, que usa o mesmo servidor,
   continuam iguais.
2. O servidor atende só abaixo do caminho base. Fora dele, 404, como no GitHub Pages.
3. Se o `base href` do `index.html` for diferente do argumento, o script falha na hora e diz os dois valores.
4. Um teste no `verify-built-demo.test.mjs` para o caminho base, e o uso no `scripts/README.md`.
5. **O `scripts/README.md` está atrasado, e a mesma PR o acerta.** Ele diz que o script abre três telas, o Histórico, os Componentes e o Runner. O script abre seis: faltam o
   Insights, a Arquitetura e o diálogo Sobre.
6. **No Git Bash do Windows, o argumento que começa com `/` é reescrito** e vira `C:/Program Files/Git/...`. O uso no `scripts/README.md` diz para rodar com
   `MSYS_NO_PATHCONV=1`. Quem esquecer cai no item 3, que mostra os dois valores.

**Pronto quando:** o script passa na demo construída para a raiz e na construída para o site. A skill `/release` é da Planejadora, que põe nela o build e esse comando
depois do merge.

## Tarefa 82.7: a origem do erro (itens 112, 113, 114 e 115)

> **Entrou com o escopo congelado, por decisão do dono em 28/12/2026 (D-438),** relatada pela auditoria. O primeiro sim dele foi para o item 112. Os
> itens 113 e 114 apareceram no desenho desta tarefa, têm a mesma causa e mexem no mesmo código. O dono os aprovou em seguida, no mesmo dia. É defeito
> antigo, então não é hotfix (D-205). O item 115 apareceu quando a auditoria rodou a lista de conferência, e o dono também disse sim (D-442).

O painel promete mostrar onde a requisição falhou. Em casos comuns, ele aponta o passo errado ou nenhum.

### O que foi medido na `0.8.0` publicada

A auditoria mediu os dois primeiros casos com o EF Core, no SQL Server e no PostgreSQL. A Planejadora mediu os outros num app `net10.0`, com passos do
`Flow.Step` e o storage em memória, lendo pelo `ITraceStore`. O `HttpClient` só vira passo em `Development`,
e foi medido lá. A auditoria viu na tela da `0.8.0` publicada a falha tratada e a exceção guardada, com o `TrackFlowByConvention`.

| O que acontece | O que é gravado hoje |
|---|---|
| `SaveChangesAsync` com chave duplicada, nos dois bancos | Duas origens: o serviço e o comando. A tela mostra o serviço |
| `CommandTimeout` do EF Core no PostgreSQL | Duas origens. No SQL Server, uma, a certa |
| O usuário embrulha a exceção de um passo de baixo | Duas origens |
| `Task.WhenAll` com duas falhas | Três origens: os dois passos e o serviço |
| Uma chamada do `HttpClient` sem conexão, **sem embrulho nenhum** | Duas origens: o serviço e o `HttpClient` |
| Uma falha tratada e, depois, outra que derruba a requisição | Duas origens, as duas certas. A tela mostra a primeira, que é a tratada |
| **A mesma exceção relançada em outra requisição** | **Nenhuma origem, e todos os passos `Success`, numa trace `Error`** |

**O último caso é o pior.** O .NET guarda a exceção de um `Lazy<T>` que falhou e lança a mesma de novo. A primeira requisição sai certa. Todas as
seguintes saem sem nenhum passo vermelho e sem a faixa da origem. O inicializador estático faz o mesmo, medido pela auditoria.

### A causa, pela leitura do código

O `FlowStep.MarkError` guarda numa tabela a exceção que já tem dono. A tabela não diz **quem** é o dono. Daí saem três enganos:

- a exceção que embrulha é outro objeto, então o passo de cima vira dono dela;
- o `HttpClient` e o Npgsql direto marcam a origem no `FlowActivityListener`, que não tem o objeto da exceção e não o registra;
- o dono pode ser um passo de outra requisição, e o passo de agora perde a origem e o status.

### A regra

**Um passo é a origem quando a exceção dele não veio de um passo de baixo.** Ela veio de baixo quando a exceção, ou qualquer uma dentro dela, já foi marcada
por um passo descendente, na mesma trace, que terminou `Error`.

| # | O caso | A origem |
|---|---|---|
| 1 | A mesma exceção sobe por vários passos | O de baixo, como hoje |
| 2 | O usuário ou o EF Core embrulha a exceção, uma ou mais vezes | O de baixo |
| 3 | Uma `AggregateException` com a falha de dois passos | Os dois passos, e não o de cima |
| 4 | Uma exceção nova, sem a antiga dentro | Os dois, como hoje |
| 5 | O passo de baixo ficou `Cancelled`, e o usuário embrulha a exceção dele | O de cima. É um controle da 82.1 |
| 6 | A mesma exceção guardada, em outra requisição, ao mesmo tempo ou depois | O passo de cada requisição, com `Error` |
| 7 | A mesma exceção num passo irmão, depois de tratada | O irmão também, com `Error`. Hoje ele fica `Success` |
| 8 | O `HttpClient` sem resposta, com e sem embrulho | O `HttpClient` |
| 9 | Um comando do Npgsql direto que falha, com e sem embrulho | O comando |
| 10 | O EF Core avisa um cancelamento que não é do cliente | O comando. Hoje devem ser duas origens, porque o interceptador cria uma exceção própria. Falta medir |

**Os casos 8 a 10 não têm o objeto da exceção.** Neles, o passo de cima compara o que tem com o que o de baixo gravou: o tipo e a mensagem no Npgsql, a
`HttpRequestException` ou o cancelamento no `HttpClient`, e o cancelamento no EF Core.

**Três cuidados:**

- **A memória.** Uma exceção guardada vive até o app fechar. O registro do dono não pode segurar a trace nem a `Activity` dela.
- **A thread.** Dois passos em paralelo, ou duas requisições, podem marcar a mesma exceção ao mesmo tempo.
- **Nunca derrubar a API.** A busca dentro da exceção tem um teto, e o que passar dele fica como hoje.

### O 5xx sem exceção num controller (115)

**Medido pela auditoria na `0.8.0` publicada:** num controller, o `return Problem()` e o `return StatusCode(503)` gravam a trace `Error` com o passo do controller em
`Success`. Não há origem nem faixa. Na Minimal API, a rota fica `Error` e é a origem.

**A causa, pela leitura do código:** o `FlowControllerActionFilter` só olha a exceção da ação. Quem marca um 5xx sem exceção é o `NetApiFlowMiddleware`, e só no
passo implícito da rota, que um controller não tem.

**A regra: um 5xx sem exceção marca o passo do controller como origem, igual à Minimal API.** Depois da ação, o filtro olha o status que o resultado leva
(`IStatusCodeActionResult`) e, se ele não levar nenhum, o da resposta. O passo usa o mesmo `MarkFailedWithoutException`.

| O que a ação faz | O passo do controller | A faixa |
|---|---|---|
| `return Problem()` e `return StatusCode(503)` | `Error`, como origem, sem tipo nem mensagem | O controller |
| Escreve `Response.StatusCode = 500` e volta vazia | Igual | O controller |
| Trata a falha de um passo de baixo e devolve `Problem()` | Igual. Ficam duas origens, como na Minimal API. Hoje é uma só, a do passo de baixo | O passo de baixo, pela regra da tela |
| Devolve um `IResult`, como o `Results.Problem()` | Igual. **A Executora mede antes**, porque ele não é um `IStatusCodeActionResult` | O controller |
| Devolve 400 ou 404 | Não muda: `Success` | Nenhuma |
| Deixa uma exceção subir | Não muda: um dono só, o passo onde ela nasceu | O dono |
| O cliente aborta | Não muda: `Cancelled` | Nenhuma |

**O limite:** um filtro ou um resultado que muda o status depois da ação fica de fora. O passo do controller já fechou. A trace sai `Error`, e o passo, `Success`, como
hoje. O `.WithNetApiFlowTracking()` também não marca um 5xx sem exceção. O README já diz isso, e esta tarefa não muda.

### No painel (114)

Corrigir o servidor não basta: uma trace pode ter duas origens certas, como no caso 4. O `find` pega a primeira.

**A regra: a tela mostra a origem da exceção que derrubou a requisição.**

1. Pega a exceção do passo mais de cima que falhou **e tem exceção gravada**, pelo tipo e pela mensagem. Se houver mais de um no mesmo nível, o último a
   terminar. O passo da rota pode estar em `Error` sem exceção nenhuma, quando o código trata a falha e devolve um 5xx.
2. Se há uma origem com essa exceção, é ela. Havendo mais de uma, a última a terminar.
3. Se não há, a exceção foi embrulhada. Desce até o último passo que a tem e, abaixo dele, fica com a última origem a terminar.
4. Sem esses dados, a primeira da lista, como hoje.

**O limite, aceito pela auditoria (D-442):** se o código trata uma falha e depois devolve um 5xx por outro motivo, sem exceção, a faixa aponta o passo que falhou
assim mesmo. A trace não permite separar os dois casos.

O clique na faixa continua abrindo esse passo. Nenhum texto novo.

**As traces já gravadas passam pela mesma regra, sem tratamento próprio** (decidido com a auditoria, D-438). Numa exceção embrulhada, a faixa continua no passo
em que está hoje. A outra saída era mostrar a origem mais funda, e ela ficou de fora por três motivos:

- a mais funda erra quando o passo de baixo falhou e foi tratado, e a requisição caiu por outro motivo. Esse erro valeria também para as traces novas;
- a trace não diz que versão a gravou, então a tela não separa as antigas das novas;
- a retenção padrão guarda no máximo 24 horas, então as antigas saem sozinhas.

### A entrega

1. **Depois da 82.1,** porque as duas mexem no `FlowStep`. E antes da 84.2, que regrava a demo com um erro.
2. **Medir antes,** no `develop` já com a 82.1: os casos 8 a 10, e a ação de controller que devolve um `IResult`. O inicializador estático a
   auditoria já mediu: é igual ao `Lazy<T>`.
3. **Uma PR, quatro commits:** a regra com o objeto da exceção, os casos sem ele, o 5xx do controller, e o painel.
4. **As guardas.** Uma linha para cada item no `guards.json`: a do 112 é o `SaveChangesAsync` com chave duplicada, em banco real; a do 113 é a mesma exceção em
   duas requisições; a do 114 é o teste do painel com a falha tratada; a do 115 é o `return Problem()` num controller. Todas vistas falhando antes.
5. **O `real-package`.** Um cenário permanente: a chave duplicada, nos dois bancos, com uma origem só. O `database-app` só tem o provider do EF Core para o SQL
   Server, que entrou com a 82.1. Falta o `Npgsql.EntityFrameworkCore.PostgreSQL`, e a versão é a que os outros projetos usam (`9.0.4`).
6. **O `CHANGELOG.md`,** em `### Fixed`. A linha diz o que muda para quem lê o `isErrorOrigin` pela API REST: uma exceção embrulhada passa a ter uma origem
   só, a do passo onde nasceu. Diz também que a contagem de erro de um componente pode subir, por causa dos casos 6 e 7 e do 5xx sem exceção num controller.
7. **Os dois READMEs,** na tabela dos estados de um passo. Hoje o `Error` é "Finished with an exception, or a descendant step failed", e falta o 5xx sem exceção. Já
   faltava para a Minimal API.

**Quem lê a origem,** conferido no código do `develop`. O formato não muda em nenhum.

| Consumidor | O que faz com ela | Muda? |
|---|---|---|
| O painel | A faixa "Origem do erro" do Fluxo é o único lugar que usa o valor | Sim, a regra de cima |
| O arquivo da trace | O painel exporta o campo e, ao importar, exige que ele exista e seja booleano. Um arquivo antigo abre com as origens que tem | O valor, nas traces novas |
| O REST e o SSE | Repassam o campo no passo | O valor |
| O MCP | O `get_trace` devolve o passo inteiro, com o campo. As outras duas ferramentas não o têm | O valor |
| O export OTLP | Não lê o campo, mas a tag `netapiflow.error.origin` do passo sai com as outras. Nada no pacote a filtra | O valor. A PR confere com o exportador em memória |
| O `NetApiFlow.Testing` | Nenhuma asserção de origem. O `ShouldHaveNoErrors` lê o status dos passos | Nos casos 6 e 7 e no 5xx do controller, a asserção já falhava pelo status da trace. A mensagem passa a citar o passo que falhou |
| Os dois storages | Gravam e leem a coluna. A estatística por componente conta pelo status | Só a contagem, nos casos 6 e 7 e no 5xx do controller. É o que o `get_component_stats` do MCP devolve |
| A demo | Nenhuma trace dela tem erro hoje. A 84.2 grava uma, já com a regra nova | Depois, na 84.2 |

O `comparison` pode ver diferença, e ela entra no `expected-differences.json`.

**Pontos de parada:**

- se algum caso de 8 a 10 pedir membro público, ou um palpite além do que está escrito, ele sai da tarefa, e a Executora relata;
- se a regra pedir que um passo guarde a exceção depois de fechar, parar e relatar.

**Pronto quando:** os dez casos e as linhas da tabela do controller têm teste nos dois TFMs, a tela aponta o passo certo em cada linha da tabela do que foi medido, e nenhuma linha do `PublicAPI`
muda. O teste do painel cobre também uma trace gravada pela `0.8.0`, com as duas origens do embrulho: ela abre como abre hoje, com a faixa no mesmo passo.

### A lista de conferência da auditoria

Preparada pela Planejadora em 28/12/2026. Traz o que a `0.8.0` publicada grava ao lado do que se espera depois da 82.7. **O esperado sai da regra acima, e não de uma
execução.** "Origem" é um passo com `isErrorOrigin: true`. "Faixa" é a "Origem do erro" do Fluxo.

**O app.** `net10.0`, com o painel, em `Development`, porque o `HttpClient` só vira passo lá. Nas rotas, `Run("X", ...)` abre um passo com o `Flow.Step`, chama o
`MarkError` no `catch` e relança. `Fail("m")` lança uma `InvalidOperationException` com essa mensagem. Os passos do `AddFlowTracked` passam pelo mesmo
`MarkError`, então o caso de verdade se repete com eles em L1, L6 e L8.

**Como ler.** `GET /flow/api/traces/{id}`, olhando `component`, `status`, `isErrorOrigin` e `errorType` de cada passo. Depois, a trace aberta no Fluxo e um clique na
faixa, que abre o passo que ela cita.

| # | Como provocar | A `0.8.0` grava | A `0.8.0` mostra na faixa | O esperado gravado | O esperado na faixa | Caso |
|---|---|---|---|---|---|---|
| L1 | `SaveChangesAsync` com chave duplicada, no SQL Server e no PostgreSQL | Origens: o serviço (`DbUpdateException`) e o comando | O serviço (vista na tela) | Uma origem: o comando. O serviço continua `Error` | O comando | 2 |
| L2 | `CommandTimeout` do EF Core, no PostgreSQL | Origens: o serviço (`InvalidOperationException`) e o comando | O serviço (pela leitura) | Uma: o comando | O comando | 2 |
| L3 | O mesmo, no SQL Server | Uma: o comando | O comando (pela leitura) | Igual | Igual | Controle |
| L4 | `Run("Service")` que pega a falha do `Run("Repo")` e lança `new ApplicationException("wrapper", e)` | Origens: `Service` e `Repo` | `Service` (pela leitura) | Uma: `Repo`. `Service` continua `Error` | `Repo` | 2 |
| L5 | `Run("Service")` com `Task.WhenAll` de `Run("A")` e `Run("B")`, que falham, relançando o `all.Exception` | Origens: `Service`, `A` e `B` | `Service` (pela leitura) | Duas: `A` e `B` | Dos dois, o que terminou por último | 3 |
| L6 | `Run("Gateway")` com um `GetStringAsync` numa porta fechada, sem embrulho | Origens: `Gateway` (`HttpRequestException`) e `HttpClient` (`connection_error`) | `Gateway` (pela leitura) | Uma: `HttpClient` | `HttpClient` | 8 |
| L7 | `Run("Service")` que trata a falha do `Run("Cache")` e depois chama o `Run("Repo")`, que falha | Origens: `Cache` e `Repo` | `Cache` (vista na tela, com outros nomes) | Igual: as duas estão certas | `Repo` | 4 e o item 114 |
| L8 | `Run("Settings")` que lê um `Lazy<string>` que lança, **duas requisições seguidas** | 1ª: `Settings`. 2ª: nenhuma origem, e todos os passos `Success` numa trace `Error` | 1ª: `Settings`. 2ª: nenhuma (vista na tela, com outros nomes) | Nas duas, `Settings` com `Error`, e o passo da rota `Error` | `Settings` nas duas | 6 |
| L9 | `Run("Repo")` falha e é tratada, e a mesma exceção sai de um `Run("Fallback")` ao lado, também tratada. A rota responde 200 | Origem: `Repo`. `Fallback` fica `Success` | Nenhuma: a trace é `Success`, e a faixa só existe em `Error` e `Timeout` (pela leitura) | Duas: `Repo` e `Fallback`, com `Error` | Nenhuma, como hoje. Só o gravado muda | 7 |
| L10 | L5 com o `await Task.WhenAll(...)` puro, com `A` acabando antes de `B`, e depois ao contrário | Origens: `A` e `B`. O `Service` traz a falha de quem terminou primeiro | `A`, nas duas (pela leitura) | Igual: já está certo | O que terminou primeiro: `A` e, ao contrário, `B`. É a falha que derrubou a requisição | 1 e o item 114 |
| L11 | A rota trata a falha do `Run("Service")` com o `Run("Repo")` dentro e devolve `Results.Problem()`, um 500 sem exceção | Origens: `Repo` e **o passo da rota**, sem tipo nem mensagem | A rota (pela leitura) | Igual | `Repo` | O item 114 |
| L11b | O mesmo num controller, com `return Problem()` | Origem: `Repo`. O passo do controller fica `Error` por herança | `Repo` (pela leitura) | `Repo` e o controller | `Repo` | Item 115 |
| L12 | L9, com a rota devolvendo `Results.Problem()` | Origens: `Repo` e a rota. `Fallback` fica `Success` | A rota (pela leitura) | `Repo`, `Fallback` e a rota | `Fallback`: tem a mesma exceção do `Repo` e terminou por último | 7 e o item 114 |
| L13 | Num controller, sem falha nenhuma embaixo: `return Problem()`, `return StatusCode(503)`, `Response.StatusCode = 500` com a volta vazia, e um `Results.Problem()` | Nos dois primeiros, trace `Error`, o controller `Success` e nenhuma origem. Os outros dois, falta medir | Nenhuma | Uma: o controller, com `Error` | O controller | Item 115 |

**Os controles. Nenhum pode mudar:**

| # | Como provocar | A `0.8.0` grava, e a `0.9.0` também |
|---|---|---|
| C1 | `Run("Service")` com `Run("Repo")` que falha, sem embrulho | Uma origem: `Repo`. Faixa: `Repo` |
| C2 | `Run("Service")` que pega a falha do `Run("Repo")` e lança `new ApplicationException("new one")`, sem a antiga dentro | Duas: `Service` e `Repo`. Faixa: `Service`, porque a exceção que derrubou a requisição nasceu nele |
| C3 | Uma tabela que não existe, com o EF Core, nos dois bancos | Uma: o comando |
| C4 | Uma rota que só devolve `Results.Problem()`, sem falha nenhuma embaixo | Uma: o passo da rota. Faixa: a rota |
| C6 | Num controller, `return NotFound()` e `return BadRequest()` | Nenhuma. Trace e passo `Success` |
| C5 | Uma trace de L4 gravada pela `0.8.0` e aberta no painel novo, pelo banco e por um arquivo importado | As duas origens, com a faixa em `Service`, como hoje |

**O que faltava medir.** A auditoria mediu N1, N3 e N6 na `0.8.0` publicada, em 28/12/2026. A Executora mede N2 e N4 antes do código, e o `IResult` da L13:

| # | Como provocar | A `0.8.0` grava | O esperado | Caso |
|---|---|---|---|---|
| N1 | Um inicializador estático que lança, duas requisições. A segunda recebe a mesma `TypeInitializationException` | 1ª: certa. 2ª: como a L8, trace `Error`, os passos `Success` e nenhuma origem | O passo da requisição como origem, com `Error`, nas duas | 6 |
| N2 | Um comando do Npgsql direto que falha, com e sem embrulho | Falta medir | Uma: o comando | 9 |
| N3 | O `HttpClient` de L6, com embrulho | Duas: `Gateway` e `HttpClient` | Uma: o `HttpClient` | 8 |
| N4 | O EF Core com o token cancelado pelo app, e o cliente conectado | Falta medir | Uma: o comando | 10 |
| N5 | O cliente aborta, e o código embrulha a exceção do driver numa própria | Falta medir a origem | O comando `Cancelled`, e a origem no serviço. A auditoria já viu o `Error` com o `audit.5`. Falta ler a origem | 5 |
| N6 | L8 com 20 requisições ao mesmo tempo | 1 trace certa, e 19 com os passos `Success` e nenhuma origem | Cada trace com o próprio `Settings` em `Error`, e nenhuma com a origem de outra | 6 |

**Fora da tela, na L4 e na L8:**

- o `get_trace` do MCP e a linha gravada no banco têm o mesmo `isErrorOrigin` do REST;
- no export OTLP, a tag `netapiflow.error.origin` sai só no passo da origem;
- o `get_component_stats` conta o erro da segunda requisição da L8, que hoje não conta;
- a mensagem do `ShouldHaveNoErrors` cita o `Settings` na segunda.

## Tarefa 82.8: o erro que o banco só manda na leitura (item 119)

> **Entrou com o escopo congelado, por decisão do dono em 28/12/2026 (D-446),** relatada pela auditoria. É defeito antigo, então não é hotfix (D-205). A ordem: 82.5, 82.8 e 82.6.

### O que foi medido

A Planejadora rodou uma sonda em 28/12/2026, com o SQL Server LocalDB, no EF Core `8.0.10` em `net8.0` e no `10.0.0` em `net10.0`. A ordem dos avisos foi a mesma nos dois.

| O caso | O que o EF Core avisa, na ordem |
|---|---|
| `SaveChangesAsync` com o erro na leitura (chave `IDENTITY`, `UNIQUE` em outra coluna) | O comando terminou, o leitor fechou, e **depois** `SaveChangesFailed`, com o contexto e a exceção |
| Uma consulta com o erro na leitura | O comando terminou, `QueryIterationFailed` com a exceção e **sem** o contexto, e depois o leitor fechou |
| Erro na execução (chave definida pelo app, tempo esgotado) | O comando falhou. É o caminho que já funciona |
| O `COMMIT` falha | O comando terminou bem, e `SaveChangesFailed` com a exceção do banco **sem** o `DbUpdateException` em volta |
| Um `UPDATE` que não acha a linha | O comando terminou bem, e nenhum dos dois avisos sai |
| O código do app falha enquanto lê | `QueryIterationFailed` com a exceção do app |

Os dois avisos saem pelo `DiagnosticListener` do EF Core, sem nada novo para o usuário ligar. Eles só acontecem na falha.

### O desenho

**O passo continua fechando onde fecha hoje. Se o erro chegar depois, ele é corrigido.**

1. **O interceptador guarda o último comando que abriu um leitor:** por contexto, no `SaveChanges`, e por passo de cima, na consulta. São referências fracas, para um leitor que ninguém
   fecha não segurar memória. **A referência sai quando outro comando do mesmo contexto começa, falha ou é cancelado,** e quando o `SaveChanges` termina. Sem isso, num `SaveChanges` com dois
   comandos, o primeiro ficaria vermelho pela falha do segundo.
2. **O pacote do EF Core assina os dois avisos,** uma vez por host, e só eles.
3. **No `SaveChangesFailed`,** o culpado é o último comando daquele contexto. Só vale quando a exceção é um `DbUpdateException` com um erro do banco dentro, também sob o
   `RetryLimitExceededException`. Isso deixa de fora o `COMMIT`, a conexão que não abre e a linha que não existe.
4. **No `QueryIterationFailed`,** o culpado é o comando em leitura cujo passo de cima é o passo atual. Só vale para um erro do banco, e não para uma exceção do app. **Com dois comandos em leitura
   ao mesmo tempo no mesmo passo, não se escolhe:** fica como hoje.
5. **A correção** é um membro interno do núcleo: marca o erro no passo já fechado, e o passo gravado é refeito com `Error`, o tipo, a mensagem e a origem. Como o aviso
   chega antes de a exceção subir, a regra da 82.7 funciona sem mudança, e o passo de cima deixa de ser origem.

**Quatro cuidados, pedidos pela auditoria:**

- **O contexto reaproveitado.** Com o `AddDbContextPool`, o mesmo objeto serve outra requisição. A referência de uma não pode sobrar para a outra.
- **A nossa exceção.** Quem lança dentro de um observador do `DiagnosticListener` lança dentro do `SaveChanges` do usuário. O observador engole e grava no log, com `EventId` e `EventName` fixos.
- **Dois hosts no mesmo processo,** como nos testes com o `WebApplicationFactory`. O `DiagnosticListener` é do processo. Cada host só corrige o que é dele, um aviso não corrige duas vezes, e a
  assinatura sai quando o host é descartado.
- **A trace que já terminou,** como numa leitura em segundo plano. Nada acontece: nem erro, nem trace gravada de novo.

**O que não muda, conferido na sonda:** a duração do passo, porque marcar um passo fechado não mexe nela; o aninhamento, porque o que o app abre durante a leitura continua filho do passo de
cima; e a API pública. O núcleo ganha uma linha de `InternalsVisibleTo` para o pacote do EF Core, como já tem para o painel.

### O que muda para quem lê

- **No stream SSE e no `IFlowEventListener`,** o mesmo passo sai como `SpanCompleted` e, em seguida, como `SpanFailed`. O `contratos.md` passa a dizer que vale o último. O painel não trata os dois nomes, a
  não ser pela cor no feed.
- **No export OTLP,** a marca chega depois de o span fechar. O exportador em lote lê o span mais tarde, então deve levar o erro. Um exportador que manda na hora não leva. Falta medir.
- **A contagem de erro** do componente `EntityFrameworkCore` sobe.
- **Um dado que hoje não é gravado passa a ser.** Neste caso, a `0.8.0` só grava a mensagem genérica do EF Core. Agora grava a do banco, que no SQL Server traz o valor repetido: `The duplicate
  key value is (...)`. O filtro apaga um e-mail e os outros formatos da lista, e um nome fica. A linha da 82.8 no `CHANGELOG.md` diz isso. O README já avisa desde a 82.5.

### O custo

- **Uma requisição sem EF Core:** nada muda.
- **Um comando com leitor:** guardar uma referência. Na sonda, assinar os dois avisos não aumentou a alocação por consulta (7.728 B sem e 7.639 B com, no `net8.0`; 8.473 e 8.377 no
  `net10.0`). O custo de guardar a referência não foi medido. A PR mede a alocação, com a regra do D-396.
- **O tamanho:** uma PR, com três partes: o membro interno do núcleo, o pacote do EF Core e os testes. É menor que a 82.7.

### Os caminhos que não servem

- **Fechar o passo no fim da leitura.** A duração passa a incluir a leitura, e o que o app abre no meio vira filho do SQL.
- **Fechar no fim da leitura, com a hora de fim guardada.** Resolve a duração e o aninhamento, mas o passo aparece rodando enquanto o app lê. No `SaveChanges` não basta, porque a falha chega
  depois de o leitor fechar.
- **Trocar o leitor por um nosso, que vê a exceção.** Quebra quem espera o tipo do driver, como um `SqlDataReader`.

### A prova

- Testes nos dois TFMs, em banco real: cada linha da tabela, com `SaveChanges` síncrono e assíncrono; o segundo comando de um lote; uma nova tentativa automática; duas consultas em paralelo; e o
  cliente que aborta durante a leitura, que continua `Cancelled`.
- **No PostgreSQL,** uma conversão que falha só na linha 1000. A primeira linha sai certa hoje, e as seguintes devem ter o mesmo defeito. Falta medir.
- O cenário `duplicate-key` do `real-package` ganha a tabela com `IDENTITY` no SQL Server, e a linha no `guards.json`.
- **O `docs/architecture.md`, na seção "Components":** o item do `NetApiFlow.EntityFrameworkCore` só descreve o interceptador. Passa a dizer que o pacote também assina os avisos do
  `DiagnosticListener` do EF Core e corrige um passo já fechado. Os blocos Mermaid não mudam, porque "SpanCompleted or SpanFailed" continua certo para o fim de cada passo. Por isso **o board da Miro
  fica afetado** na tabela de consumidores, e a Planejadora o sincroniza depois do merge (D-328).
- O `CHANGELOG.md`, em `### Fixed`, com o que muda na contagem de erro, nos eventos e na mensagem gravada. A linha da 82.7 passa a valer também para este caso.

**Fica de fora:** o `SqlClient` direto (item 120), que não tem aviso nenhum depois que a leitura começa; e a tentativa que falhou e foi repetida pelo EF Core com sucesso, que
continua `Success`.

**Ponto de parada:** se a correção precisar de membro público, ou se o culpado só puder ser escolhido por palpite, parar e relatar.

**Pronto quando:** cada linha da lista abaixo tem teste ou medição, nenhuma linha do `PublicAPI` muda, e a PR diz a alocação de um comando com leitor, antes e depois.

### A lista de conferência

**O esperado sai do desenho e da sonda, e não de uma execução do código novo.** SQL Server, com uma tabela `Id IDENTITY` e `Name` com `UNIQUE`, salvo onde a linha diz outra coisa. Os valores
são inventados.

**Primeiro, o dado sensível:**

| # | O que se provoca | O esperado | O que não pode |
|---|---|---|---|
| S1 | Repetir um e-mail no `Name` | A mensagem do banco no comando, com `[redacted-email]` | O e-mail na tela, na API ou no banco |
| S2 | Repetir um nome no `Name`, com o `CaptureSqlText` ligado e desligado | A mensagem do banco com o nome. O `CHANGELOG.md` e o README avisam | A tag `sql` com a opção desligada |
| S3 | Uma mensagem do banco com mais de 300 caracteres | Cortada pelo `Limits.MaxErrorMessageLength`, depois do filtro | Um pedaço de segredo que o corte deixou |

**O erro que chega na leitura:**

| # | O que se provoca | O esperado |
|---|---|---|
| E1 | O valor repetido, com `SaveChanges` e `SaveChangesAsync` | Uma origem: o comando, com `Error` e a mensagem do banco. O serviço continua `Error`. A faixa leva ao comando |
| E2 | Três linhas novas no mesmo `SaveChanges`, com a segunda repetida | O comando do lote como origem |
| E3 | Uma conversão que falha, com `ToList`, `ToListAsync` e `FirstAsync` | O comando como origem |
| E4 | O valor repetido com a nova tentativa automática ligada para esse erro | O último comando como origem. Os das tentativas anteriores ficam `Success`, que é o limite aceito |
| E5 | No PostgreSQL, uma conversão que só falha na linha 1000 | O comando como origem. Medir antes o que a versão atual grava |
| E6 | A E1 com o código tratando a exceção, e a rota respondendo 200 | O comando `Error`, como origem, numa trace `Success` |

**O comando errado não leva a culpa:**

| # | O que se provoca | O esperado |
|---|---|---|
| G1 | Dois comandos num `SaveChanges`: o primeiro abre o leitor e dá certo, o segundo falha na execução | Só o segundo `Error` |
| G2 | O `COMMIT` falha depois de um comando que deu certo | O comando `Success`. A origem no passo de cima |
| G3 | Um `UPDATE` que não acha a linha (`DbUpdateConcurrencyException`) | O comando `Success`. A origem no passo de cima |
| G4 | A conexão não abre, num contexto que já gravou antes | O comando anterior `Success` |
| G5 | O código do app falha enquanto lê | O comando `Success` |
| G6 | Duas consultas em paralelo no mesmo passo, e uma falha com as duas em leitura | As duas como hoje, `Success` |
| G7 | O `AddDbContextPool` com um objeto só: uma requisição grava, e a seguinte falha sem chegar ao banco | O comando da primeira continua `Success` |
| G8 | Dois hosts no mesmo processo, com a falha num deles | Um passo corrigido, uma vez só, no host certo. Depois de descartar um host, o outro continua |

**O resto:**

| # | O que se provoca | O esperado |
|---|---|---|
| O1 | O nosso observador falha de propósito | O `SaveChanges` do usuário lança a exceção dele, e não a nossa. Um aviso no log |
| O2 | Uma leitura em segundo plano que falha depois de a requisição terminar | Nenhum erro, e a trace gravada uma vez só |
| O3 | A duração e os filhos: um passo do app aberto dentro de um `await foreach` | A duração do comando sem a leitura, e o passo como filho do passo de cima |
| O4 | O cliente aborta durante a leitura | O status de hoje, em cada passo |
| O5 | O stream SSE na E1 | `SpanCompleted` e depois `SpanFailed` do mesmo passo. O Fluxo aberto ao vivo termina com o passo vermelho |
| O6 | O export OTLP na E1, com o exportador em lote e com um que manda na hora | O primeiro com o erro. O segundo, sem. **Medir, e o README diz se for assim** |
| O7 | A alocação de uma consulta que dá certo, contra o `develop` | O número, na PR (D-396) |

## O critério que vale para a fase inteira

- `dotnet build`, `dotnet test` e `dotnet format` limpos nos dois TFMs, e o gate do front na 82.2.
- **Nenhuma linha nova ou removida no `PublicAPI`.** Se alguma tarefa pedir, para e relata.
- Cada PR com a seção "Consumidores do contrato". Nenhum diagrama muda. O board da Miro só é afetado pela 82.8, que muda a seção "Components".
- Toda linha de log nova nasce com `EventId` e `EventName` fixos. A 82.2, a 82.3, a 82.7 e a 82.8 têm uma cada.
- Textos públicos sem número de decisão, fase ou item.
- **O custo.** A 82.1 e a 82.7 mexem no caminho de um passo que falhou, e não no de sucesso. As outras não tocam o caminho da requisição. A auditoria
  decide pelo diff se pede medição (D-396).

## O fechamento

É da auditoria, com o pacote real e a `0.8.0` publicada lado a lado. O que ele olha além do CI: o clique num passo com o banco fora do ar, num
navegador; as variáveis do sinal contra um receptor OTLP de verdade; e o `GET` do MCP com um cliente real.

### O que já está provado e o que falta

Esqueleto escrito pela Planejadora em 28/12/2026, com o `develop` em `1a1c971`, e atualizado no mesmo dia com as medições da auditoria em `87d8824`. Cada prova vem do corpo da PR, do log do CI ou do relato da auditoria, e a decisão citada diz de onde. **Uma linha só
sai de "falta" com a medição da auditoria.**

| Tarefa | O "Pronto quando" | Já provado | Falta |
|---|---|---|---|
| 82.0 | O vermelho na PR, e o teste repetido nos dois TFMs | O vermelho nos dois TFMs, com a causa. As 30 rodadas são relato da PR (D-439) | Nada |
| 82.1 | O aborto `Cancelled` em tudo, na leitura e no `SaveChangesAsync`, nos dois bancos, com os cinco casos de controle | Testes nos dois TFMs e o pacote real, em `net10.0`, nos dois bancos (D-441) | Nada |
| 82.2 | O passo abre sem as tabelas e com o banco travado, a mediana volta, e o clique depois de um erro faz a requisição | O tempo com o banco travado, a volta da mediana e as duas mensagens na tela (D-443). O clique com o banco fora do ar, num navegador (abaixo) | Nada |
| 82.3 | Os oito casos com o receptor falso, sem mudar o ambiente do processo | Os oito testes. O pacote real contra um receptor HTTP, em 34 casos (D-447), e contra o OpenTelemetry Collector, por gRPC e por HTTP (abaixo) | Nada |
| 82.4 | O `GET` dá 405 no quick start, os três modos passam com o cliente oficial, e a matriz de autorização não muda | O 405 no `real-package`. Os três modos medidos na PR, e os testes com o cliente oficial. O `GET` sem acesso recebe a resposta do portão (D-444). O `GET` com um cliente real, no pacote (abaixo) | Nada |
| 82.5 | Os três trechos nos dois idiomas, com a prova na PR | Os três (D-447) | Nada. O roteiro do inventário refaz dois deles, o F18 e o F19 |
| 82.6 | O script passa na demo da raiz e na do site | A da raiz no CI. A do site pela auditoria: 50 de 50 traces e 6 de 6 telas, e o script reprova com uma fixture a menos (D-448) | Nada |
| 82.7 | Os dez casos e a tabela do controller nos dois TFMs, a tela certa em cada linha, e a trace da `0.8.0` como hoje | A lista de conferência gravada, e 17 situações na tela (D-445). O teste do caso 5 veio na #751. O export OTLP quando a origem é um comando do Npgsql direto, e o C4 pelo banco, na tela (abaixo) | Nada. O MediatR e o `AddFlowTracked` ficam para o inventário, e não seguram a fase |
| 82.8 | Cada linha da lista com teste ou medição, sem linha no `PublicAPI`, e a alocação na PR | As 24 linhas da lista: 22 com teste na PR, e a O6 e a O7 com medição. A auditoria mediu o pacote com o EF Core 8, 9 e 10 nos dois bancos (abaixo). Nenhuma linha no `PublicAPI`, e a alocação está na PR | Nada. O EF Core 8 e o 10 com o SQL Server continuam fora do CI, por decisão da auditoria |

**O export OTLP contra um receptor de verdade.** Medido pela auditoria em 28/12/2026, com o `0.9.0-audit.12` de `87d8824`, em `net10.0`, contra o OpenTelemetry Collector oficial `0.167.0`, com as
variáveis de ambiente do processo:

| O que está definido | O que chegou |
|---|---|
| O `TRACES_ENDPOINT` com o `TRACES_PROTOCOL` em `grpc` | Os 7 passos das 4 requisições, por gRPC |
| O mesmo, com a variável geral apontando para uma porta fechada | Chegou por gRPC. A variável de traces vence |
| O `TRACES_ENDPOINT` com `http/protobuf`, no endereço com `/v1/traces` | Os 7 passos |
| O `TRACES_HEADERS` e o `TRACES_COMPRESSION` em `gzip`, por gRPC, num receptor HTTP/2 da auditoria | O valor de traces, e não o da geral, com gzip |
| Os mesmos quatro casos na `0.8.0` | Nada chegou ao endereço de traces |
| Um comando do Npgsql direto que falha | O passo de cima e o da rota com `Error` e `netapiflow.error.type` `Npgsql.PostgresException`. Nenhum span com `netapiflow.error.origin` igual a `True`, como o `CHANGELOG.md` diz |
| Um `Results.Problem()` sem falha embaixo | `netapiflow.error.origin` igual a `True` no passo da rota |

**Uma ressalva:** uma execução do segundo caso não terminou nos 20 segundos do limite da sonda. A máquina estava carregada com os testes da 82.8, e o mesmo app levou de 4 a 19 segundos na repetição. A
auditoria repetiu o caso oito vezes, e as oito terminaram.

**O MCP, o banco fora do ar e a faixa, na tela.** Medido pela auditoria no mesmo pacote, em `net10.0`, num app novo com o painel, o MCP e o storage do PostgreSQL:

| O que | O que aconteceu |
|---|---|
| 82.4, o SDK oficial em TypeScript, `@modelcontextprotocol/sdk` `1.32.3` | Depois do `initialize`, faz o `GET` e recebe 405 uma vez. Lista as três ferramentas, chama o `list_recent_traces` e não relata erro. O `GET` cru dá 405 com `Allow: POST`, sem corpo |
| O mesmo cliente na `0.8.0` | O `GET` voltou 200 com a página do painel, e o cliente o fez duas vezes na mesma sessão |
| 82.2, a porta do banco recusando a conexão, e um passo de uma trace que só está no banco | "Não foi possível abrir este passo. Clique nele de novo para tentar.", em 2,3 s. O segundo clique refaz o pedido e mostra o mesmo, em 2,1 s |
| O mesmo, com uma trace ainda na memória | O passo abre com o erro, os horários e a duração, e com "—" na mediana. As métricas e a lista de execuções dizem que falharam, e os eventos ao vivo continuam |
| O banco de volta | O clique abre em 148 ms, com a mediana |
| 82.7, o C4: a trace do `Results.Problem()` lida do PostgreSQL depois de reiniciar o app | "Origem do erro: Minimal API · HTTP 500" |
| O comando do Npgsql direto que falha, também lido do banco, com e sem embrulho | A faixa aponta o passo do Npgsql nas duas |

**A 82.8.** Medida pela auditoria em 28/12/2026, no código `cd84276`, empacotado como `0.9.0-audit.13`, num app novo, com o SQL Server (LocalDB) e o PostgreSQL 17. O EF Core
`8.0.10` em `net8.0`, e o `9.0.4` e o `10.0.0` em `net10.0`: os três deram o mesmo. O `src` da PR (#760, `2a1b4db`) é igual ao desse
código, conferido pela auditoria.

| O que | O resultado |
|---|---|
| As linhas da lista | Como o esperado, menos a O1, que só o teste da PR prova |
| E5, no PostgreSQL: a conversão que falha na linha 2 ou na 1000 | No `develop`, o comando ficava `Success` e a origem era o serviço. Na linha 1, já saía certo. Com a 82.8, as três marcam o comando |
| E2, no PostgreSQL: o lote com a segunda linha repetida | Tinha o mesmo defeito, e agora marca o comando |
| O `EnableRetryOnFailure()` sem mudar nada | O comando marcado no `SaveChanges` e na consulta, nos dois bancos |
| Uma consulta que esgota as tentativas (`RetryLimitExceededException`) | Os comandos `Success` e a origem no serviço, como no `develop`. **É um limite aceito pela auditoria,** e vai para a PR e para o `CHANGELOG.md`. No `SaveChanges`, o último comando é marcado |
| O6, o envio em lote, que é o padrão do `AddNetApiFlowOtlpExport` | A mensagem do banco, com o valor repetido, vai para o backend na tag `netapiflow.error.message`. O rascunho da página do Release já avisa (#746) |
| O6, o envio na hora | O passo vai sem o erro |
| O7, a alocação por requisição com o PostgreSQL, no `develop` e na 82.8 | Consulta, 86.553 e 86.575 B. Gravação, 84.930 e 84.118 B. Sem banco, 9.419 e 9.411 B. Nenhuma diferença que se veja |
| O7, medida na PR com o SQLite | Consulta, mais 119 B em `net8.0` e mais 167 B em `net10.0`. `SaveChanges`, mais 58 B nos dois. Com o PostgreSQL, isso não se separa do ruído |
| A tela, no SQL Server, com a chave `IDENTITY`, uma coluna `UNIQUE` e o `EnableRetryOnFailure()` | "Origem do erro: EntityFrameworkCore · HTTP 500". O clique abre o comando, com `Microsoft.Data.SqlClient.SqlException` e a mensagem do banco, com o valor repetido |
| Os eventos ao vivo | O comando aparece como `SpanCompleted` e depois como `SpanFailed` |
| A trace relida do SQL Server, depois de reiniciar o app | Igual, com a origem no comando |

**Decidido pelo dono em 28/12/2026:** a mensagem do banco fica inteira, com o valor repetido, e a página do Release avisa (D-449).

**O critério da fase inteira,** conferido no `git diff` de `ce58689` a `8d6a87d`:

| O critério | O estado |
|---|---|
| Nenhuma linha no `PublicAPI` | Nenhuma, e nenhum `CompatibilitySuppressions.xml` mudou |
| Linha de log nova com `EventId` e `EventName` fixos | Quatro: `SpanMedianUnavailable` (82.2), `UnreadableTracesVariable` (82.3), `AnsweredStatusUnreadable` (82.7) e `LateDatabaseErrorNotRecorded` (82.8) |
| Textos públicos sem número de decisão, fase ou item | Nenhum achado nos READMEs, no `CHANGELOG.md`, no guia, no `docs/architecture.md` e no `scripts/README.md` |
| O custo | A 82.7 medida (D-445), e a 82.8 na O7, acima |
| As guardas | Catorze novas: uma na 82.1, duas na 82.2, uma na 82.3, uma na 82.4, uma na 82.6, quatro na 82.7 e quatro na 82.8 |

**O board da Miro.** Entre `896ae2a` e `8d6a87d`, o `docs/architecture.md` só mudou no item do EF Core da seção "Components". Nenhum bloco Mermaid mudou, e por isso nenhuma forma do board mudou. A Planejadora sincronizou em 28/12/2026:
os seis textos que citam o commit, nos dois idiomas, com os links, passaram a citar o `8d6a87d`.

**O print de cada idioma, pela auditoria,** em 28/12/2026, às 20:30, numa janela anônima, sem conta, com a Miro mostrando "Somente leitura". Os dois subtítulos citam o `8d6a87d`. O fluxograma tem as 18 caixas e
as 22 setas do Mermaid. A sequência tem os 11 participantes, as 24 mensagens, os blocos `alt`, `else`, `opt` e `loop` e as notas. As linhas de vida estão em pé, e nada está cortado. Os blocos Mermaid dos
dois commits são idênticos, conferidos pelo hash. O destino dos links vale pela leitura da Planejadora na API: a auditoria não os abriu.

## Versionamento e fluxo

- `0.9.0`. A partir do `develop`, na ordem 82.0 a 82.6. **A 82.8 entra entre a 82.5 e a 82.6.** A 82.7 vem logo depois da 82.1, e as outras não mudam de número nem de ordem. É a única que depende de outra. A 82.2, a 82.3 e a 82.5 mexem no README, então cada uma
  parte do `develop` já com a anterior.
- A Executora abre a PR e para. O merge é da auditoria (D-198), e termina com a limpeza do ambiente.

## Fora de escopo

- O item 100, a demo com erro, e o 98, os botões: Fase 84.
- O item 93, a trace que o cliente aborta depois de a resposta começar.
- Uma linha de log a cada recuperação do storage.

## Relatório final

O que entrou em cada tarefa, com a PR e o squash. Os números medidos na 82.1 e na 82.2. As guardas novas, com o vermelho de cada uma. As
entradas do `CHANGELOG.md`. O que ficou de fora, e por quê.
