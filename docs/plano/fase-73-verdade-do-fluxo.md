# Fase 73: a verdade do fluxo (D-320, grupo A da `0.7.0`)

**Estado (02/12/2026): entregue e fechada** (D-348). Liberada pelo dono, depois de a auditoria fechar a Fase 72 (D-326, D-329). A Executora parte do `develop`
em `f38c899`. A 73.1 e a 73.2 entraram no `develop` pela #551 (`0826758`), e o tempo do caminho quente delas se mede na
PR da 73.3 (D-331). A 73.4 entrou no `develop` pela #554 (`d47223f`), e o item 44 fechou como aceito e documentado
(D-333). O relatório da 73.5 chegou, e o item 46 entra na `0.7.0` como Tarefa 73.6 (D-332). A Planejadora revisou a #551 e a
#554 no regime mínimo, a pedido da auditoria, e aprovou a 73.1, a 73.2 e a 73.4 (D-339). O `/revisar-fase 73` do fim olha só
a 73.3 e a 73.6, mais o critério da fase inteira. A #556 (73.3) voltou à Executora com uma mudança pedida pela auditoria:
uma trace descartada para de gravar passos, porque no caso 4(b) o passo do endpoint excluído saía ao vivo no SSE (D-340).
O item 78 do roadmap (sem a `Activity` do servidor, nenhum passo é gravado) entra como Tarefa 73.7, por exceção do dono ao
congelamento (D-341). A mudança da #556 entrou (`ca47b7e`), a PR do harness também (#566, `bc532a5`), e a 73.7 entrou pela
#571 (`fe0eca2`), conferida pela auditoria com o `0.7.0-audit.10`. A 73.6 entrou pela #575 (`7d0d58f`), conferida com o
`0.7.0-audit.11`, e com ela todo o código da fase está no `develop`. A revisão no regime mínimo aprovou a 73.3 e a 73.7, e
deixou quatro pontos da 73.6 sem evidência na PR, o SSE à frente (D-347), que a #578 (`5061bba`) fechou. A auditoria fechou a fase
com o pacote real `0.7.0-audit.12` e o núcleo fixo do D-318 (D-348).

O NetApiFlow existe para mostrar o caminho certo de cada requisição. Oito defeitos antigos, todos de antes da `0.6.0`
(nenhum é regressão dela), fazem a tela mostrar algo errado: a rota do `/boom` aparece como `GET /error 500`, o 500 de
`Production` aparece com status 200, e uma requisição sem endpoint só aparece quando termina. Pela regra do D-205, defeito
antigo vai para a minor seguinte, e esta é ela.

A `0.7.0` **não quebra a API pública** (D-320). Nenhuma tarefa daqui acrescenta ou remove uma linha do `PublicAPI`. Se uma
precisar (o item 46 é o candidato), a Executora **para** e relata.

## Os achados e o que a Planejadora conferiu

| # | Item do roadmap | Conferi |
|---|---|---|
| 52 | A requisição tratada por `UseExceptionHandler` ou por `UseStatusCodePagesWithReExecute` é gravada com a rota da página de erro: o `/boom` vira `GET /error 500`, e um 404 vira `GET /error/{code}`. O template sai do `GetEndpoint()` do fim, que depois da reexecução é o endpoint de erro. A `0.5.3` faz igual | Li a D-258, que registra a causa e que a decisão de rastrear já segue a requisição original. Não li o código |
| 45 | No 500 que o Kestrel monta em `Production` sem tratador de exceção, o trace sai com `Status = Error` e `HttpStatus = 200`, porque o middleware lê `Response.StatusCode` antes de o servidor atribuir o 500. O Runner e o grafo mostram esse valor | Li a D-241. A Executora mediu em Kestrel real na 50.13 |
| 51 | A visão ao vivo de uma requisição sem endpoint casado (middleware terminal, WebSocket, e os spans de EF e de `HttpClient` dela) só aparece quando termina. Na `0.5.3` aparecia `Running` | Li a D-256: a opção A foi escolhida, e a D (publicar depois de uma janela curta por uma varredura única em segundo plano) ficou para esta versão. A D saiu na D-330, trocada pela métrica do roteamento que a Executora mediu em Kestrel real. Não li o código nem a sonda |
| 46 | Um status `Cancelled` de verdade para o span. Hoje todo cancelamento num step fecha o span como `Error` com o `ErrorType` da exceção, e só o trace tem `FlowStatus.Cancelled` | Li a D-242. Um status novo mexe no listener, no painel, no MCP, no `ErrorCount`, na propagação de erro para os ancestrais e no tail sampling |
| 47 | `SqlClientCommandListener` e `FlowAuthorizationFilterListener` assinam por `DiagnosticListener.AllListeners` e não conferem de quem é a requisição. Com dois hosts no mesmo processo (o caso do `WebApplicationFactory`), o listener de um age na requisição do outro. O `EndpointMatchedListener` já confere pelo `RequestServices` | Li a D-243. Num app de produção há um host por processo, então o efeito é de teste |
| 53 | O `Detach` do `FlowTraceResolver` solta o estado no holder, mas `RequestHolder.ServerActivity` é só de leitura: um `ExecutionContext` capturado (um `Timer`, um `Task.Run` longo) segue segurando o objeto `Activity` do servidor | Vi a linha em `src/NetApiFlow/Instrumentation/FlowTraceResolver.cs` (`ServerActivity { get; }`). Achado da auditoria na #464 (D-271) |
| 48 | A consulta do blueprint (`GetLastSuccessfulAsync`) compara o método com `ILIKE` no PostgreSQL e com `UPPER` no SQL Server, e isso impede o índice `(method, route_key)`. Medido com 110 050 traces: a rota rara leva 2,4 a 6,2 ms no PostgreSQL e 6766 leituras lógicas no SQL Server | Li a D-246, com os números da Executora |
| 44 | Em `Production`, `DELETE` e `PUT` em `/flow/mcp` respondem 405 e o resto do produto responde 404 | Li o item. A auditoria mediu em 25/11/2026 (no modo padrão sem sessão: `POST` 404, `GET`, `DELETE` e `PUT` 405). O README já descreve isso (D-298) |
| 78 | Sem a `Activity` do servidor, nenhum passo é gravado. Com `ClearProviders()` e nada que crie a `Activity` da requisição (sem OpenTelemetry e com `CapturePrePipelineSteps` desligado), a trace sai com zero passos. Com o `NetApiFlow.Testing` num `WebApplicationFactory` que cala o log, um `ShouldNeverCall` passa em falso. **Entra por exceção do dono** (D-341) | A auditoria reproduziu em Kestrel com a `0.6.0` e com o `0.7.0-audit.8` (D-340). Não reproduzi |

## Ponto de parada

- **Rota sempre como template.** Se a única forma de achar a rota original (item 52) for gravar o caminho cru, a Executora
  **para**: o princípio do projeto é nunca capturar o caminho com valores. Uma requisição sem endpoint casado grava
  `(unmatched)`, como já grava no ao vivo (D-246).
- **Item 51: nenhuma publicação antes de o roteamento falhar** (D-330). Se um endpoint excluído (`.WithoutNetApiFlowTracking()`,
  `ExcludePaths`) puder aparecer por um instante fora do roteamento aninhado, se a trace de um excluído for gravada, ou se a
  métrica custar mais que o ruído no caminho quente, para e relata. O requisito 3 da Fase 53 (nada excluído aparece como
  `Running`) vale mais que o ao vivo.
- **Item 46: desenho primeiro, e para.** A 73.5 entrega um relatório e **não implementa** antes de a Planejadora responder.
  Se o desenho mexer em tipo público (um `enum`, um membro), o item vai para a versão da API. A Planejadora respondeu em
  30/11/2026, com o aceite da auditoria (D-332): não precisa de tipo público novo, e a implementação é a Tarefa 73.6.
- **Item 48: sem mudança de schema.** Se a solução exigir índice novo, coluna nova ou migração, para: quem roda com
  `AutoCreateSchema = false` não receberia a mudança sozinho.
- **Item 44: sem mexer no roteamento por dentro.** Se a correção exigir uma política de matcher ou tipo interno do ASP.NET
  Core, o item é fechado como "aceito e documentado" com a medida, e o README fica como está.
- **Item 78: sem `Activity` própria do servidor.** Se o conserto precisar criar a `Activity` da requisição no lugar do
  ASP.NET Core, ou mexer na API pública, a Executora para e relata.

## Tarefa 73.0: reproduzir e medir, antes de corrigir

Em host real (Kestrel), `net8.0` e `net10.0`, contra o pacote `0.6.0` do nuget.org e contra o `develop`:

1. **52.** Um app com `UseExceptionHandler("/error")` e um `GET /boom` que lança: a rota gravada. Um app com
   `UseStatusCodePagesWithReExecute("/error/{0}")` e uma URL que não existe: a rota gravada.
2. **45.** `Production` sem tratador e um endpoint que lança: o que o cliente recebe, e o `Status` e o `HttpStatus` da trace.
3. **51.** Uma requisição de middleware terminal e uma de WebSocket: quando cada uma aparece em `/flow/api/traces/live` e o
   que a `0.5.3` mostrava. A linha de base do custo do caminho quente: `EnabledOverheadBenchmarks` contra a `0.6.0`.
4. **44.** A matriz completa de métodos em `/flow/mcp` em `Production`, no modo padrão e com sessões.
5. **47.** Dois hosts no mesmo processo, o listener de um agindo na requisição do outro.
6. **53.** Um `ExecutionContext` capturado depois do fim da requisição e se ele ainda alcança a `Activity` do servidor (com
   um `WeakReference` e uma coleta forçada).
7. **48.** Os planos de consulta nos dois bancos, com o método em caixa alta e em caixa mista.

Se um item **não** reproduzir, a Executora para nele e relata.

## Tarefa 73.1: a rota da requisição original (item 52)

A rota gravada segue a requisição original, como a decisão de rastrear já segue (D-258): a primeira rota casada vale, e a
reexecução para uma página de erro não a troca. O `/boom` grava `GET /boom`, com o 500. Um 404 sem endpoint grava
`(unmatched)`. As traces já gravadas ficam como estão, sem migração.

Testes de host real, **vistos falhando antes**: `UseExceptionHandler` e `UseStatusCodePagesWithReExecute`, nos dois TFMs.

## Tarefa 73.2: o status do 500 sem tratador (item 45)

Quando uma exceção escapa do pipeline antes de a resposta começar, a trace grava o `HttpStatus` que o servidor vai enviar
(500), e não o que a resposta tinha até ali. Quando a resposta já começou, o status gravado continua o que foi enviado.

O teste mora ao lado do teste do limite conhecido da 50.13, em Kestrel real. Não muda a resposta que o usuário recebe
(D-241): só o que o NetApiFlow grava sobre ela.

## Tarefa 73.3: a requisição sem endpoint aparece ao vivo (item 51)

A opção D da D-256 saiu (D-330). No lugar dela, a trace reservada é publicada como `(unmatched)` no instante em que o
roteamento diz que não casou nada.

1. **O desenho.** O `Meter` `"Microsoft.AspNetCore.Routing"` do ASP.NET Core tem o instrumento
   `aspnetcore.routing.match_attempts`. Ele dispara síncrono, na thread da requisição, com a tag
   `aspnetcore.routing.match_status` igual a `failure` quando o roteamento não casa nada e `success` quando casa. Um
   `MeterListener` do NetApiFlow ouve esse instrumento, acha o estado da requisição pelo `AsyncLocal` do `FlowTraceResolver`
   e publica a trace reservada. Sem janela, sem timer e sem trabalho por requisição além da própria métrica. A Executora
   mediu isso numa sonda com Kestrel real, em `net8.0` e `net10.0`.
2. **Um host só.** O `MeterListener` enxerga os meters do processo inteiro. Só vale o instrumento cujo `Meter.Scope` é o
   `IMeterFactory` do próprio host, ou uma guarda equivalente. Teste de host real com dois hosts no mesmo processo, que é o
   caso do `WebApplicationFactory` e do `NetApiFlow.Testing`: um com o NetApiFlow e outro sem, e dois com.
3. **As mesmas portas do `OpenWhenNoEndpointWasMatched`.** `Enabled`, `IncludePaths` e `ExcludePaths` pelo caminho completo,
   a reexecução seguindo a requisição original (a R1 da D-256) e uma publicação só. O callback nunca lança dentro do
   roteamento: o erro é logado e engolido.
4. **O roteamento aninhado** (um `Map` ou um branch com `UseRouting` próprio) não é caso raro só para documentar. Num app
   assim, toda requisição do branch falha antes no roteamento de fora. Medir com o pacote real, nos dois TFMs:
   - (a) um endpoint rastreado no branch: a trace termina com o template real, e não com `(unmatched)`. Isso precisa de um
     caminho que acerte a rota depois da publicação, porque a #551 tira a troca do template no fim;
   - (b) um endpoint excluído por identidade no branch: aparecer ao vivo por um instante é o limite, dito no README. Mas a
     trace **não** é gravada, nem os spans dela (EF, `HttpClient`). Se for gravada, é bloqueio. Um caminho interno de
     completar sem gravar serve.
5. **O middleware terminal antes de um `UseRouting` explícito** não emite a métrica. Continua aparecendo só no fim, e o
   README diz isso.
6. **O custo, em três pontos** (D-331). O `EnabledOverheadBenchmarks` numa máquina quieta, nos dois TFMs, em rodadas
   alternadas, pelo menos duas por lado: a `0.6.0` publicada, o `develop` em `0826758` (a #551, itens 52 e 45) e a branch
   desta tarefa. A branch roda com e sem um ouvinte de métricas do usuário, porque ligar o contador é trabalho por
   requisição. O primeiro par dá o custo dos itens 52 e 45, e o segundo, o do 51. O ruído é a diferença entre duas rodadas
   do mesmo lado, e cada par fica dentro dele. A #551 entrou com a alocação por requisição igual à da `0.6.0` nas oito
   execuções da Executora, mas com o tempo inconclusivo: duas rodadas do mesmo lado variaram até 2x, com a máquina ocupada.
7. **O contrato de terceiro.** O nome do instrumento e o da tag são do ASP.NET Core. Um teste nos dois TFMs e no job do
   runtime 11 falha se a medição de `failure` parar de chegar.
8. **O README, nos dois idiomas:** a frase do limite diz que a requisição sem endpoint aparece ao vivo assim que o roteamento
   falha, que o middleware terminal antes de um `UseRouting` explícito continua aparecendo só no fim, e qual é o limite do
   roteamento aninhado.
9. **O WebSocket, à mão:** a Executora abre um e mostra a captura de tela do painel.
10. **O board da Miro: afetado** (D-328). A sequência do `docs/architecture.md` ganha o passo (o roteamento falha, a métrica
    chega e a trace sai como `(unmatched)`), e a seção "Components" muda.

**Ponto de parada desta tarefa:** a Executora para e relata se a guarda de um host só não tiver uma API pública em que se
apoiar, se o caso 4(b) precisar de um evento novo no SSE (é contrato), se o custo de um dos dois pares do passo 6 passar do
ruído, ou se precisar de um tipo ou membro público novo (o `PublicAPI` não muda na `0.7.0`).

O comportamento muda contra a `0.6.0` publicada, que hoje só mostra a requisição quando ela termina. Entra em `### Changed`
do `CHANGELOG.md`, e em `tests/real-package/expected-differences.json` se um cenário do `comparison` observar a mudança
(D-310 e D-315). A linha do `tests/regression-guards/guards.json` cita o teste visto vermelho.

## Tarefa 73.4: os quatro pequenos (itens 47, 53, 48, 44)

- **47.** Os dois listeners conferem de quem é a requisição pelo `RequestServices`, como o `EndpointMatchedListener`. Teste:
  dois hosts no mesmo processo, e cada listener só age na requisição do próprio host.
- **53.** O `Detach` solta também a referência à `Activity` do servidor. Teste com `WeakReference`: um `ExecutionContext`
  capturado depois do fim da requisição não segura o objeto.
- **48.** O método se compara sem `ILIKE` nem `UPPER`, de um jeito que usa o índice, sem mudar o schema. A Executora mede o
  plano antes e depois nos dois bancos e mostra a leitura lógica e o tempo. Se existir linha gravada com o método em caixa
  mista, o relatório diz o que acontece com ela.
- **44.** `DELETE` e `PUT` em `/flow/mcp` respondem 404 em `Production`, em todos os modos. Se não couber no ponto de parada,
  o item fecha como "aceito e documentado".
  **Fechado em 30/11/2026 como aceito e documentado, sem código** (D-333). A Executora mediu a matriz em `Production` na
  #554. O 405 vem do roteamento do ASP.NET Core, que o devolve para um método sem endpoint num caminho que tem outros. As
  rotas do painel e da API REST também respondem 405 (`POST`, `PUT` e `PATCH` em `/flow/api/traces`, por exemplo), então a
  premissa do item, de que o resto do produto responde 404, não vale. Trocar por 404 exigiria uma política de matcher, que é
  o ponto de parada. O README fica como está. A auditoria conferiu o README com uma sonda em 30/11/2026 (D-335): em
  `Production`, só o MCP, sem o painel, no modo padrão, dá `GET` 405, `POST` 404, `PUT` 405 e `DELETE` 405, na `0.6.0` e no
  pacote `0.7.0-audit.6`, como o README diz.

## Tarefa 73.5: o status `Cancelled` do span (item 46), só o desenho

Um relatório, sem código de produto:

1. A lista exata dos pontos que um status de span novo mexe (o listener, o painel, o MCP, o `ErrorCount`, a propagação para
   os ancestrais, o tail sampling), cada um com o arquivo e a linha.
2. Se existe um jeito de representar o cancelamento **sem** tipo público novo (por exemplo, uma tag no `Activity` que o
   painel lê), e o que ele custa. Se só existe com tipo público novo, o relatório diz qual.
3. A recomendação, e o que o painel mostraria.

A Executora **para** aqui. A Planejadora decide se a implementação entra na `0.7.0` (sem tipo público novo) ou vai para a
versão da API.

**Entregue em 30/11/2026.** O relatório da Executora, resumido:

- **Sem tipo público novo.** `FlowStatus.Cancelled` já é público (`PublicAPI.Shipped.txt`, linha 171), e `FlowSpan.Status` já
  é do tipo `FlowStatus` (linha 105). Conferi as duas linhas.
- **Hoje.** `FlowStep.MarkError` (`FlowStep.cs:68-87`) grava `ErrorType`, `ErrorMessage` e `ErrorOrigin` e põe
  `ActivityStatusCode.Error`. `FlowActivityListener.CompleteFlowSpan` (`FlowActivityListener.cs:282-287`) escolhe entre `Error`
  e `Success`. Só a trace tem `Cancelled` (`NetApiFlowMiddleware.cs:161`).
- **O que muda.** Uma tag interna nova em `FlowTagNames`, que marca o cancelamento. O `CompleteFlowSpan` e os spans de
  `HttpClient` (linhas 347-360) e de comando do Npgsql (linha 394). O `PropagateErrorToAncestors` (linhas 431-445). O
  `FlowRecorder.CompleteSpan` (linha 251) e o `PublishReserved` (linha 135), que escolhem entre `SpanFailed` e
  `SpanCompleted`. O painel: `stateFromSpanStatus` (`graph-builder.ts:251`), a cascata (`details/waterfall.ts`) e o
  `aggregatedState` (`trace-diff-builder.ts:71`). O tipo (`core/models.ts:6`) e o rótulo (`shared/status-label.ts:8`) já
  têm `Cancelled`. O MCP já aceita e devolve `Cancelled` sem código novo.
- **O que não muda.** O tail sampling (`TailSampleDecision.cs:22`) olha o status da trace. As fixtures da demo não têm span
  cancelado.
- **A recomendação** é a opção (b): o span só vira `Cancelled` quando o `RequestAborted` da requisição está cancelado. A
  opção (a), todo `OperationCanceledException`, chamaria de cancelamento do cliente o `Timeout` estourado de um `HttpClient`.
- **Uma correção da Planejadora ao relatório.** O relatório diz que o `ErrorCount` só conta status de trace. Isso vale para o
  `RouteStat` e para o total. O `ComponentStat` agrupa spans (`InMemoryTraceStore.cs:83` conta os spans `Error` e `Timeout`),
  então um passo cancelado pelo cliente sai da contagem de erro do componente. É o que o ADR-0020 já faz com a trace.

## Tarefa 73.6: o status `Cancelled` do span (item 46)

A decisão é a D-332, com o aceite da auditoria. Cabe na `0.7.0` porque não precisa de tipo público novo, e o item já era do
grupo A. Começa depois da 73.3, porque as duas mexem no `FlowRequestState`, e depois da PR só de teste que conserta o
harness de benchmark (D-340). O harness não gravava passo nenhum, e a 73.6 mexe no fechamento de todo passo: a alocação do
ponto de parada abaixo se mede com passos gravados de verdade. Vem também depois da 73.7, que faz o passo ser gravado sem a
`Activity` do servidor (D-341).

1. **A regra.** Um span vira `Cancelled` só quando duas coisas valem no fechamento dele: a exceção é um
   `OperationCanceledException` (o `TaskCanceledException` incluído), e o `RequestAborted` da requisição dele está cancelado. É
   a regra que a trace já usa (`NetApiFlowMiddleware.cs:161`). Em qualquer outro caso o span fica `Error`, como hoje: um
   `HttpClient` que estoura o próprio `Timeout` continua `Error`. O span não ganha `Timeout`.
2. **Onde vale.** Nos spans que o NetApiFlow fecha sabendo o tipo da exceção: o `Flow.Step` e o `FlowStep.MarkError`, o
   `CompleteFlowSpan` e o span de `HttpClient`. Um listener que não recebe o tipo da exceção, como o do comando do Npgsql,
   continua `Error`, e a PR diz quais ficaram assim. A marca do cancelamento é uma tag interna em `FlowTagNames`, nunca uma
   tag pública nem um membro novo.
3. **Os ancestrais.** A propagação segue a ordem `Error`, `Cancelled`, `Success`. Um filho cancelado leva os ancestrais a
   `Cancelled`, e um ancestral que já é `Error` nunca desce para `Cancelled`.
4. **O SSE não ganha evento.** O span `Cancelled` sai como `SpanCompleted`, com o status no corpo, e o `SpanFailed` fica só
   para `Error` (`contratos.md`). Na `0.6.0` o cancelamento pelo cliente saía como `SpanFailed`.
5. **As contagens.** O `ErrorCount` do `ComponentStat` conta os spans `Error` e `Timeout`, e um passo cancelado pelo cliente
   sai dele. A tela de Componentes, o `/metrics/components` e a tool `get_component_stats` mudam para quem tem cancelamento de
   cliente. O tail sampling olha a trace e não muda.
6. **O painel.** Um estado visual `cancelled`, neutro e sem vermelho, no nó do grafo (`stateFromSpanStatus`), na cascata e no
   `aggregatedState` do diff, com cor, ícone e texto juntos e o rótulo que já existe (`status.cancelled`). O ícone já existe
   (`docs/brand/node-states/cancelled.svg`, na cor `--naf-idle`), mas a tabela "Estados de nó" do `docs/brand/tokens.md` não
   tem a linha dele. A PR acrescenta a linha (`Cancelado`, `cancelled.svg`, `--naf-idle`) e regenera o `DESIGN.md` pelo
   script. O detector roda nas telas de Fluxo e de Histórico, nos dois temas e em 390 px.
7. **A captura de um host real** com um passo cancelado pelo cliente, nos dois temas, feita com a sonda do
   `.claude/rules/design-quality.md`: a largura, o tema e o `appHtmlLength` de cada execução. A demo e as fixtures ficam como
   estão.
8. **O MCP.** As tools `get_trace`, `list_recent_traces` e `get_component_stats` devolvem o status do span ou contam com ele.
   A PR diz o que cada uma mostra para um span `Cancelled` e prova com uma chamada.
9. **O `comparison`.** Um cenário novo: um endpoint que espera dentro de um step e um cliente que aborta. Na `0.6.0` o step
   sai `Error`, e agora sai `Cancelled`. A diferença entra no `tests/real-package/expected-differences.json`.
10. **O board da Miro: não afetado**, e a PR diz isso com o motivo. A seta `SpanCompleted or SpanFailed` do `sequenceDiagram`
    continua verdadeira, e nenhum componente nasce. Se a PR mudar um passo, um evento ou uma seta, a linha vira afetada e o
    `docs/architecture.md` muda junto.
11. **A guarda e o registro.** O teste visto vermelho antes (um step cancelado pelo cliente que hoje sai `Error`), nos dois
    TFMs, e a linha do `tests/regression-guards/guards.json`. `### Changed` no `CHANGELOG.md`, com a mudança do SSE e da
    contagem por componente. Nenhuma linha no `PublicAPI`. O dado antigo no banco continua `Error`, sem migração.

**Ponto de parada desta tarefa:** a Executora para e relata se precisar de um tipo ou membro público novo, de um evento SSE
novo ou de um tipo de evento diferente do passo 4, se a alocação por requisição mudar contra o `develop` de antes da 73.6, ou
se o `RequestAborted` só for alcançável no fechamento do span com trabalho novo por requisição.

## Tarefa 73.7: o passo gravado sem a `Activity` do servidor (item 78)

O dono decidiu que entra na `0.7.0`, por exceção ao congelamento, como o item 73 na Fase 72 (D-325 e D-341). É um defeito da
`0.6.0`, e é a verdade do fluxo: um app de teste que cala o log não vê passo nenhum, e uma asserção do `NetApiFlow.Testing`
passa sem olhar nada. Vem depois da PR que conserta o harness (D-340) e antes da 73.6, que mexe no fechamento de passo e é
melhor medida com os passos gravados em todo caso.

1. **Reproduzir antes.** Em Kestrel e em `TestServer`, com `ClearProviders()`, sem OpenTelemetry e com
   `CapturePrePipelineSteps` desligado: a trace sai com zero passos, nem o automático do Minimal API, nos dois TFMs. O
   controle: com os provedores de log, os passos aparecem.
2. **O conserto.** Os passos são gravados mesmo sem a `Activity` do servidor. O caminho provável é o
   `FlowActivityListener.Sample`, ou o `FlowTraceResolver.ForSampling`, achar a requisição pelo `AsyncLocal` do middleware
   quando não há `Activity` do servidor. O desenho é da Executora, dentro da regra do `tracing.md`: uma função só, o
   `FlowTraceResolver`, acha a trace de uma `Activity` (D-269).
3. **O teste vermelho antes**, nos dois TFMs, e a linha no `tests/regression-guards/guards.json`. Mais testes do
   `NetApiFlow.Testing` com o log calado: um `ShouldHaveCalled` que falha hoje e passa depois, e um `ShouldNeverCall`, um
   `ShouldCallAtMost` e um `ShouldHaveNoErrors` que hoje passam em falso e depois deixam de passar quando o passo existe
   (D-342).
4. **As frases que supõem que os passos aparecem sempre,** conferidas com o log calado depois do conserto (D-342): a promessa
   da linha 3 do README ("See, live, the path every HTTP request takes"), o passo `Endpoint` automático do Minimal API (README,
   perto da linha 95), o `ExternalSources` em `Development` ("a new install shows outbound HTTP and SQL", perto da linha 608)
   e os dois exemplos da seção "Asserting on flow in tests" e do `NetApiFlow.Testing`. A PR diz, para cada uma, o que o app
   com o log calado mostra.
5. **Um cenário no `comparison`** com o log calado: na `0.6.0` a trace sai sem passos, e agora com eles. É achado da auditoria
   que se reproduz de fora, então vira cenário permanente do job do pacote real (`contratos-e-consumidores.md`). A diferença
   entra no `tests/real-package/expected-differences.json`.
6. **O custo:** o par antes e depois no harness já consertado, nos dois TFMs, com a alocação por requisição.
7. **O registro.** `### Fixed` no `CHANGELOG.md`, e a página de Release diz em "check these first" que quem tinha o log calado
   passa a ver os passos, e que um teste que passava porque nada era gravado pode falhar agora (`release-0.7.0.md`).
8. **O board da Miro:** o esperado é não afetado, porque nenhuma seta muda, e a seção "Components" não diz como o
   `FlowActivityListener` acha a trace. A PR confere as duas coisas e diz com o motivo.

**Ponto de parada desta tarefa:** a Executora para e relata se precisar criar a `Activity` da requisição no lugar do ASP.NET
Core, se precisar de um tipo ou membro público novo, ou se a alocação por requisição mudar contra o `develop` de antes da 73.7.

## Fora de escopo

- O grupo B (a API pública) e o `Cancelled` público, se o desenho pedir tipo novo.
- Mudar o schema dos storages.
- Mudar a resposta que o usuário recebe em qualquer falha dele (D-241).

## Critério que vale para a fase inteira

- `dotnet build`, `dotnet test`, `dotnet format` limpos nos dois TFMs, e o AOT (`AotCoreVerification` e
  `AotCoreVerificationNet8`) sem aviso `IL`.
- Cada defeito **visto falhando** antes e passando depois, nos dois TFMs, e cada um com a linha no
  `tests/regression-guards/guards.json`.
- O caminho quente (itens 52, 45 e 51): o roteiro de `EnabledOverheadBenchmarks` contra o pacote publicado `0.6.0`, e a
  comparação do `comparison` do pacote real, com cada diferença nova anunciada. O tempo dos itens 52 e 45 se mede na PR da
  73.3, nos três pontos do passo 6 dela (D-331). Se a 73.3 parar antes disso, a medida da `0.6.0` contra o `0826758`
  continua devida antes de a fase fechar. **Medido pela auditoria em 30/11/2026** (D-340): os três pontos, nos dois TFMs,
  com e sem ouvinte de métricas, em duas rodadas alternadas. A alocação é igual, e o tempo mínimo por iteração não mostra
  regressão, com um ruído de até 2x entre rodadas do mesmo lado. A medida vale para o que a 73.1 a 73.3 acrescentam por
  requisição (o middleware e o roteamento), e não para o fechamento de passo, porque o harness não gravava passos.
- Nenhuma linha nova ou removida no `PublicAPI`.
- O board da Miro é consumidor do `docs/architecture.md` desde 30/11/2026 (D-328). As tarefas 73.1, 73.2 e 73.3 mexem no
  caminho da requisição: se a PR muda um passo, um evento ou uma seta do diagrama de sequência, ela atualiza o
  `sequenceDiagram` do `docs/architecture.md` e marca **afetado** na linha do board da seção "Consumidores do contrato".
  A Planejadora sincroniza o board depois do merge. A 73.6 e a 73.7 passam pela mesma regra, e o esperado das duas é não
  afetado (o passo 10 da 73.6 e o 7 da 73.7).
- `CHANGELOG.md`, em inglês: `### Fixed` para os itens 52, 45, 47, 53, 48 e 78, e `### Changed` para o 51 e o 46. O item 44
  fecha sem código e sem linha no `CHANGELOG.md` (D-333).

## Versionamento e fluxo

- `0.7.0`. Branch `bugfix/73-verdade-do-fluxo` a partir de `develop` atualizado, depois da Fase 72 fechada. A Fase 73 pode
  sair em PRs separadas (a 73.1 e a 73.2 primeiro, que mudam o que se vê). Commits pequenos, em inglês, uma linha, sem linha
  de coautor. Abrir a PR e parar.
- A auditoria fecha a fase com o pacote real e o núcleo fixo do D-318 antes de a Fase 74 abrir.

## Relatório final

Para cada item: o comando e a saída antes e depois, nos dois TFMs. O custo do caminho quente nos três pontos do passo 6 da
73.3 (D-331). O relatório do item 46 e a entrega da 73.6. Os itens que não reproduziram ou que fecharam como "aceito e documentado".
