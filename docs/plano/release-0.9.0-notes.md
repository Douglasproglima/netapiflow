# Rascunho da página de Release da `0.9.0`

**Estado (28/12/2026):** rascunho da Planejadora, em DRAFT. A auditoria confere cada frase, e o dono lê e aprova antes de qualquer merge na `main`.

O texto público é a parte em inglês, abaixo. Ela entra na página do GitHub no passo 17 do `release-0.9.0.md`, seguida da seção `[0.9.0]` do `CHANGELOG.md`.

**Nenhuma frase espera mais código.** As que esperavam a 84.0 e a 84.1 perderam a marca em 28/12/2026, com as duas tarefas no `develop`. Se a Fase 84 mudar mais alguma coisa que a página deva dizer, a frase
entra depois do merge.

**Decidido pelo dono em 28/12/2026:** a mensagem do banco fica inteira, com o valor repetido, e a página avisa na lista "check these first". A auditoria mediu que a mensagem também vai para o backend de
observabilidade, no envio em lote, e o aviso diz isso.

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
- **The MCP endpoint answers 405 to a `GET` when it has no session,** as the MCP specification asks. With the dashboard mounted, it used to answer with an HTML page.

The full list of changes follows.
