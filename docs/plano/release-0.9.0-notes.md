# Rascunho da página de Release da `0.9.0`

**Estado (29/12/2026):** rascunho da Planejadora, em DRAFT. A auditoria confere cada frase, e o dono lê e aprova antes de qualquer merge na `main`.

O texto público é a parte em inglês, abaixo. Ela entra na página do GitHub no passo 17 do `release-0.9.0.md`, seguida da seção `[0.9.0]` do `CHANGELOG.md`.

**Duas frases esperam código, em 29/12/2026,** as duas na #783: a do 404 que o painel grava (84.8) e a da tela de Fluxo que se atualiza sem parar (84.9). Elas se conferem com o texto do `CHANGELOG.md` quando a PR entrar. As da #779, da #781 e da #782 já estão conferidas, e a das datas com a lista de rotas também, contra o `e8eb0f6` da #783. A do menu depois do logout (84.7) está conferida contra o `32926a6` da #784.

**Decidido pelo dono em 28/12/2026:** a mensagem do banco fica inteira, com o valor repetido, e a página avisa na lista "check these first". A auditoria mediu que a mensagem também vai para o backend de
observabilidade, no envio em lote, e o aviso diz isso.

---

## O resumo para o dono ler antes da `main`

Este texto não vai para a página pública.

**1. O que muda para quem usa**

- **O painel aponta onde a falha nasceu.** Antes, um erro embrulhado por outro podia marcar dois ou três passos. Agora marca um só, o que falhou. Se o banco recusa um valor repetido num `SaveChangesAsync`, a origem é o comando SQL.
- **O comando SQL aparece nos detalhes do passo,** com um botão de copiar. Só para quem liga o `CaptureSqlText`, que vem desligado.
- **O painel continua útil quando o banco cai.** Os passos das requisições que ainda estão na memória abrem, só sem a comparação com o tempo de costume.
- **Dois botões no Histórico:** limpar todos os traces e marcar um deploy. Os dois pedem confirmação.
- **A legenda do gráfico não cobre mais os primeiros passos.**
- **A lista das requisições em andamento,** na tela de Fluxo, segue o tema do painel. Antes, cada linha era um botão cinza do navegador.
- **Esquecer uma linha de configuração do painel não derruba mais o app em silêncio.** Antes, ele subia e respondia erro em todas as rotas. Agora ele não sobe, e a mensagem diz qual linha falta.
- **Um serviço com método que recebe `Span` volta a funcionar com o rastreamento automático.** Antes, ele respondia erro. Agora funciona, só que sem aparecer como etapa, e um aviso no log diz qual é.
- **As telas cabem melhor em janelas menores.** Textos, cartões e botões que saíam cortados ou cobriam o gráfico agora cabem. O texto das etapas "Aguardando" e "Não executado" ficou legível.
- **O Executor não mostra mais a resposta antiga** ao lado do erro de um envio que o formulário recusou.
- **O menu do painel não para mais quando a sua sessão acaba.** Antes, o clique não fazia nada. Agora ele leva ao login.
- **Abrir o painel não grava mais um 404 dele mesmo,** num app que roda sob um prefixo, como `/loja`, e não tem documento OpenAPI.
- **A tela de Fluxo não pede mais dados sem parar,** num app que usa `UsePathBase`. Antes, cada aba aberta fazia cerca de 4 pedidos por segundo, com o app parado, e eles iam ao seu banco.
- **O cliente que desiste não conta mais como erro,** com o EF Core no SQL Server. No PostgreSQL já era assim.
- **A demo do site** ganha uma requisição que falhou, e o clique num passo passa a abrir os detalhes, com o comando SQL no passo do banco. Antes, o clique abria vazio. O site recebe a demo nova no dia do release.

**2. O que pode surpreender quem atualiza**

- **Duas mudanças não dão nenhum aviso.** No envio para ferramentas como o Datadog, o atributo `sql` sai, e fica só o `db.query.text`. E o contador `netapiflow.persistence.failures` deixa de contar a fila cheia. Uma busca ou um alerta antigo para de achar.
- **O código que lê o `IncludePatterns` ou o `ExcludePatterns` não compila mais.** A troca é de nome, e a página mostra o antes e o depois.
- **Quem abre o painel passa a ler os comandos SQL,** se a opção estiver ligada. O valor de um parâmetro não aparece. Um valor escrito dentro do comando aparece.
- **A mensagem do banco pode trazer um dado, mesmo com a opção desligada.** No SQL Server, a chave repetida mostra o valor. O filtro tira um e-mail, e não um nome. Você decidiu manter a mensagem inteira e avisar.
- **O app pode não subir depois da atualização,** se faltar a linha `AddNetApiFlow` ou `AddNetApiFlowDashboard`. Só acontece com quem já recebia erro em todas as rotas.
- **As contagens de erro mudam.** Sobem onde a falha ficava escondida, e descem onde o cliente desistiu.
- **As variáveis de ambiente do OpenTelemetry só para traces passam a valer.** Quem as tinha configurado, sem efeito, pode ver os traces irem para outro endereço.
- **No Datadog e parecidos, a marca de origem do erro some em dois casos:** a chamada HTTP que não teve resposta, e o comando mandado direto pelo Npgsql. No painel, a origem continua.

**3. O que ficou de fora, e por quê**

- **O erro que o banco manda durante a leitura, sem o EF Core** (item 120). O passo do comando continua verde. É antigo, e o README avisa.
- **O passo do SQL Server direto que às vezes não fecha** (item 126). É raro, já era assim na `0.8.0`, e o conserto pede desenho.
- **O cancelamento feito pela própria aplicação,** que sai como tempo esgotado ou como erro, conforme o banco e o app (item 118). A falha aparece nos dois casos.
- **Limpar os traces não esvazia a fila de gravação** (item 123). Alguns voltam a aparecer. A confirmação do botão avisa.
- **Quem usa um filtro de acesso próprio vê os botões mesmo sem poder usá-los** (item 124). O clique é recusado, e nada se apaga.
- **As execuções que esperam para ser gravadas se perdem quando o app desliga** (item 132). É antigo, o README avisa, e mexer no desligamento agora é risco maior que o ganho.
- **Dois jeitos raros de montar o painel não funcionam:** dentro de um grupo de rotas, e com o caminho escrito sem a barra (itens 133 e 134).
- **O resumo por rota e por hora** (ADR-0032). Espera a sua leitura, depois do release.
- **O código da demo que vai junto no pacote do painel,** sem nunca rodar (item 129). É só tamanho, e o ganho de tirá-lo não foi medido.

**4. Os números, em 29/12/2026**

São do primeiro corte. As PRs que ainda entram mudam as três primeiras linhas e a dos testes, e a tabela se refaz no fim.

| O que | Quanto |
|---|---|
| Mudanças de comportamento nos pacotes | 13 PRs, mais 3 que só atualizam dependências do painel |
| API pública | Saem duas propriedades, `IncludePatterns` e `ExcludePatterns`. Nada entra |
| Defeitos com um teste que impede a volta | 311. Eram 293 na `0.8.0` |
| Testes no CI, em `net10.0` | 500 no núcleo, 759 de integração, 260 de storage e 251 do MCP, fora os pacotes menores |
| Pacote real, no CI | 35 cenários, todos certos. Outros 23 comparados com a `0.8.0`, sem diferença |
| Demo construída | 50 traces e 6 telas, sem erro, e um passo aberto em cada uma das 8 rotas |
| Tamanho inicial do painel | 612 kB. O limite combinado é 650 |

**O que falta antes da `main`:** as últimas correções do código, a conferência da auditoria com o pacote feito delas, o gif novo do README, que você vê antes, a sua leitura da página abaixo e o seu ok.

---

## O texto da página

NetApiFlow 0.9.0 is about finding the failure. The dashboard now points at the step where the error started, also when your code or EF Core wraps the exception on the way up. With `CaptureSqlText` on, the details of a SQL step show the command. When the database is the one that is failing, you can still open the steps of the requests that are in memory. This version also removes what 0.8.0 had marked as going away.

**If you update from 0.8, check these first:**

- **The OTLP export no longer sends `sql`.** The command text goes only under `db.query.text`. A search or an alert on `sql` in your observability backend stops finding anything, and nothing tells you. Change `sql` to `db.query.text`. In Datadog, that attribute appears as `db.statement.text`. The REST API, the live stream, the MCP and your stored traces keep `sql`.
- **`netapiflow.persistence.failures` no longer counts a full queue.** It counts only traces that could not be saved. If you alert on the full queue, move the alert to `netapiflow.persistence.dropped`.
- **`IncludePatterns` and `ExcludePatterns` are gone.** Use `IncludedPaths` and `ExcludedPaths`, which return the same lists. Your code will not compile until you change them. The methods `IncludePaths(...)` and `ExcludePaths(...)`, which set the routes, and your configuration keys do not change.

  ```diff
  - var traced = options.IncludePatterns;
  - var skipped = options.ExcludePatterns;
  + var traced = options.IncludedPaths;
  + var skipped = options.ExcludedPaths;
  ```

- **Your app may stop at startup, if a registration is missing.** `MapNetApiFlowDashboard` now needs `AddNetApiFlow` and `AddNetApiFlowDashboard` before it, and the message says which one is missing. Before, the app started and answered 500 to every request, so an app that works today is not affected.
- **Your SQL is now on the screen, if you use `CaptureSqlText`.** Anyone who can open the dashboard can read the commands. Parameter values are never captured, but a value written inside the command itself is part of the text. Turning the option off does not erase the commands already recorded. Check who has access.
- **A value can appear in a database error, with `CaptureSqlText` off too.** With EF Core, an error that the database sends while the result is read, common on SQL Server, used to be recorded only as the general message of EF Core. Now the message of the database is recorded, and for a duplicate key on SQL Server it has the repeated value: `The duplicate key value is (...)`. If you use `AddNetApiFlowOtlpExport`, that message also goes to your observability backend, in the tag `netapiflow.error.message`. E-mail addresses and the other known formats are removed. A name is not.
- **The trace-only OTLP variables now work.** `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` and its siblings used to be ignored by `AddNetApiFlowOtlpExport`. If you have them set, they now win over the general ones, so your traces may start going to another address. The endpoint is used exactly as you wrote it. With `http/protobuf`, no `/v1/traces` is added, so a base address there sends your traces to the wrong place, and nothing tells you. What you set in code still wins over both.
- **Error counts per component can go up.** Some failures left the step that failed green, and now they mark it. If you read `isErrorOrigin` from the REST API, the live stream or the MCP, a wrapped exception now has one origin, not two or three.
- **`netapiflow.error.origin` is missing from some requests in your observability backend.** It is `True` only on the step that threw the exception. When an `HttpClient` call gets no response, or a command you send straight through Npgsql fails, no exported span has it. A search or an alert on that tag no longer finds those requests. The dashboard still shows their origin.
- **Error counts per component can go down, with EF Core on SQL Server.** When the client abandons a request during a query or a `SaveChangesAsync`, your services and the endpoint now end as `Cancelled`, no longer as an error.
- **Update all the NetApiFlow packages together.** Each package asks for the core at exactly its own version.

**What is new:**

- **The error origin is the step that failed.** A duplicate key in `SaveChangesAsync` points at the SQL command, not at the service above it, and a call that gets no connection points at the HTTP call. If your code handles one failure and then another one ends the request, the dashboard points at the second. A controller that returns a 5xx without an exception now shows its step as failed.
- **The SQL command in the details of a step,** with a button to copy it. It is off until you turn on `CaptureSqlText`.
- **A dashboard that keeps working when its database does not.** When the database fails or hangs, a step of a request that is still in memory still opens. You only lose the comparison with its usual time, after a wait of at most 2 seconds. After an error, the next click works again, with no reload.
- **Two buttons in the History page:** clear all the traces and mark a deploy. Both ask first. Someone your `DashboardWritePolicy` refuses does not see them. Clearing removes the traces for everyone who uses the same tables, and it cannot be undone. Traces that were still waiting to be saved show up again.
- **A graph legend that stays out of the way.** It is now a row at the bottom of the graph, always with the names, and it no longer covers the first steps when a trace opens.
- **A client that gives up is not a failure.** With EF Core on SQL Server, an abandoned query or `SaveChangesAsync` now ends as `Cancelled` from the command up to the endpoint. PostgreSQL already did.
- **A service that takes a `Span` works with automatic tracking.** `AddFlowTracked`, `DecorateFlowTracked` and `TrackFlowByConvention` broke a service with a method that .NET cannot proxy, such as one that takes a `Span<T>`, also with NetApiFlow turned off. That service now runs without a step, and a warning in the log names it.
- **Dates without a time zone are read as UTC** in the REST API and in the MCP. With PostgreSQL, the REST API used to answer 500 and the MCP tool used to fail. A date with a time zone is converted, which the MCP got wrong. `GET /endpoints`, and so the list of dead routes, no longer shows a route you took out of tracing.
- **The dashboard fits smaller windows.** The page scrolls instead of the footer cards covering the graph, and cards, buttons and columns are no longer cut. The Waiting and Not executed steps are now readable in both themes.
- **The Runner no longer shows an old answer** next to the message of an empty path parameter or an invalid body.
- **The menu keeps working when your session ends.** With a cookie login, a click after the session ended used to do nothing. It now takes you to the sign-in page.
- **Opening the dashboard no longer records a 404 of its own** in an app that uses `UsePathBase` and has no OpenAPI document.
- **The Flow page no longer refreshes without end** in an app that uses `UsePathBase`. Each open tab used to make about 4 requests per second with nothing happening in the app, and with a storage package they reached your database.
- **The MCP endpoint answers 405 to a `GET` when it has no session,** as the MCP specification asks. With the dashboard mounted, it used to answer with an HTML page.

The full list of changes follows.
