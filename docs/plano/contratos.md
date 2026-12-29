# Contratos

Definidos antes da implementação (seção 15.4 do `netapiflow-prompt.md`). A Executora não diverge
destes contratos sem avisar a Planejadora. Mudança aqui depois de uma fase começar é decisão da
Planejadora, não ajuste silencioso durante a implementação.

**Conferido inteiro contra o código em 29/12/2026,** no `ae2b13f` do `develop`, antes do release da `0.9.0`. As seções 1 a 3 dizem o que o
código faz hoje. A seção 4 é o registro do que se decidiu para a `0.8.0`. A lista exata dos membros públicos é a dos arquivos
`PublicAPI.Shipped.txt` e `PublicAPI.Unshipped.txt` de cada pacote, que o build confere.

## 1. Núcleo: superfície pública

Tudo que não está nesta lista nasce `internal`. `FlowTrace` e `FlowSpan` ficam num namespace sem
nenhum `using` de ASP.NET, EF Core ou driver de banco (provado por teste de arquitetura, tarefa
1.1 em `fase-1-nucleo-de-captura.md`).

```csharp
namespace NetApiFlow;

public static class Flow
{
    /// <summary>Marks the start of a tracked step. Dispose the returned <see cref="FlowStep"/>
    /// to close it.</summary>
    public static FlowStep Step(string component, string operation,
                                 ComponentType type = ComponentType.Custom);

    /// <summary>The NetApiFlow trace id of the request currently executing, the same value as the
    /// <c>X-NetApiFlow-TraceId</c> response header, or <c>null</c> when tracing is disabled or there is no
    /// ambient trace. It is not the W3C trace id: read that from <c>Activity.Current.TraceId</c>.</summary>
    public static string? CurrentTraceId { get; }

    /// <summary>A trace that finished recently, read straight from memory, without waiting for
    /// the persistence queue. Built for integration tests asserting on the trace their own
    /// request just produced (D-58 item 6): read <c>X-NetApiFlow-TraceId</c> off the response,
    /// then call this. Only looks at the in-memory buffer, never falls back to
    /// <see cref="ITraceStore"/>: <c>null</c> if the trace already aged out of it.</summary>
    public static FlowTraceDetail? GetRecentTrace(IServiceProvider services, string traceId);
}

public readonly struct FlowStep : IDisposable
{
    public void Tag(string key, string value);
    public void Tag(string key, int value);
    public void Tag(string key, long value);
    public void Tag(string key, double value);
    public void Tag(string key, bool value);
    public void Tag<TEnum>(string key, TEnum value) where TEnum : struct, Enum;
    public void MarkError(Exception exception);
    public void Dispose();
}

/// <summary>A single <c>ILogger</c> call correlated to the span active when it happened (ADR-0017).
/// Never populates <c>FlowSpan.Tags</c>: a separate field, its own opt-in, its own sanitization.</summary>
public sealed record LogEntry
{
    public required DateTime Timestamp { get; init; }
    public required string Level { get; init; }
    public required string Message { get; init; }
    public string? ExceptionType { get; init; }
    public string? ExceptionMessage { get; init; }
}

public enum ComponentType { Endpoint, Controller, UseCase, Service, Repository, Database, Http, Custom }
public enum FlowStatus { Running, Success, Error, Cancelled, Timeout }

public interface IFlowEventListener
{
    ValueTask OnEventAsync(FlowEvent flowEvent, CancellationToken cancellationToken);
}

public interface ITraceStore
{
    ValueTask SaveAsync(FlowTrace trace, IReadOnlyList<FlowSpan> spans, CancellationToken cancellationToken);
    ValueTask<FlowTraceDetail?> GetAsync(string traceId, CancellationToken cancellationToken);
    ValueTask<PagedResult<FlowTraceSummary>> QueryAsync(TraceQuery query, CancellationToken cancellationToken);
    ValueTask<IReadOnlyList<ComponentStat>> GetComponentStatsAsync(StatsQuery query, CancellationToken cancellationToken);
    ValueTask<TraceStats> GetTraceStatsAsync(StatsQuery query, CancellationToken cancellationToken);
    ValueTask<IReadOnlyList<RouteStat>> GetRouteStatsAsync(StatsQuery query, CancellationToken cancellationToken);
    ValueTask<ArchitectureMap> GetArchitectureMapAsync(string method, string routeKey, StatsQuery query, CancellationToken cancellationToken);
    ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, CancellationToken cancellationToken);
    ValueTask<FlowTraceDetail?> GetLastSuccessfulAsync(string method, string routeKey, DateTime before, CancellationToken cancellationToken);
    ValueTask<int> ApplyRetentionAsync(RetentionPolicy policy, CancellationToken cancellationToken);
}

public sealed record DeployAnnotation
{
    public required string Id { get; init; }
    public required DateTime Timestamp { get; init; }
    public required string Label { get; init; }
}

public interface IDeployAnnotationStore
{
    ValueTask SaveAsync(DeployAnnotation annotation, CancellationToken cancellationToken);
    ValueTask<IReadOnlyList<DeployAnnotation>> QueryAsync(DateTime from, DateTime until, CancellationToken cancellationToken);
}

public interface IFlowTenantResolver { string? Resolve(HttpContext context); }

/// <summary>Thrown by a store when its tables do not exist. A third-party store can throw it to get the same 503 and
/// the same MCP error as the official ones (ADR-0030).</summary>
public sealed class TraceStoreSchemaMissingException : Exception
{
    public const string DataKey = "netapiflow.schema-missing";
    public const string ProblemType = "urn:netapiflow:problem:storage-schema-missing";
    public const string MessageForTheUser = "The trace storage has no tables yet. ...";
    public TraceStoreSchemaMissingException(Exception inner);
}
```

A classe estática `NetApiFlow.NetApiFlow`, o nome antigo de `Flow`, saiu na `0.8.0`. O `GetLastSuccessfulAsync` com o `before` é
membro de interface com implementação padrão, e os outros do `ITraceStore` não são.

`IDeployAnnotationStore` (Fase 28, D-60) é irmã de `ITraceStore`, não extensão dela: marca um
deploy na timeline do histórico, compartilhado entre todo mundo que abre o dashboard, nunca só no
navegador de quem registrou o marco. `Timestamp` é sempre atribuído pelo servidor, nunca recebido
do cliente. Sem `DeleteAsync` (YAGNI até aparecer um pedido real de apagar um marco).
`InMemoryDeployAnnotationStore` é a implementação padrão do núcleo;
`AddNetApiFlowPostgreSqlStorage`/`AddNetApiFlowSqlServerStorage` substituem os dois stores
(`ITraceStore` e `IDeployAnnotationStore`) na mesma chamada, mesmo backing que os traces já usam.

```csharp
/// <summary>Shared gate for every diagnostic surface (Dashboard, MCP, any future one). ADR-0015.</summary>
public interface IFlowAccessFilter { ValueTask<bool> AuthorizeAsync(HttpContext context); }

public sealed class NetApiFlowOptions
{
    public bool Enabled { get; set; } = true;
    public TimeSpan SlowThreshold { get; set; } = TimeSpan.FromMilliseconds(250);
    public bool CaptureSqlText { get; set; }
    public ExternalActivitySource ExternalSources { get; set; } = ExternalActivitySource.None;

    /// <summary>Captures Authorization and Resource filter stages (MVC Controllers only) as
    /// steps, via <c>DiagnosticListener</c>/native filter (ADR-0019). Default: <see langword="false"/>.</summary>
    public bool CapturePrePipelineSteps { get; set; }

    /// <summary>Root-relative path of the OpenAPI document the dashboard's "Run an endpoint"
    /// panel reads. Default: <c>/openapi/v1.json</c>, what <c>MapOpenApi()</c> serves. Requests to
    /// this path are never traced.</summary>
    public string OpenApiDocumentPath { get; set; } = "/openapi/v1.json";

    /// <summary>Writes <c>X-NetApiFlow-TraceId</c> on the response of every traced request, so a
    /// caller can find the trace and <c>NetApiFlow.Testing</c> can read it. Default:
    /// <see langword="true"/> in Development and <see langword="false"/> everywhere else.</summary>
    public bool EmitTraceIdHeader { get; set; }

    /// <summary>The name of a policy that <c>DELETE /traces</c> and <c>POST /deploys</c> must also satisfy.
    /// Default: <see langword="null"/>, the same access as the reads. A registered
    /// <see cref="IFlowAccessFilter"/> decides alone, and this is not read.</summary>
    public string? DashboardWritePolicy { get; set; }

    /// <summary>Opens an <see cref="ComponentType.Endpoint"/> step for every Minimal API endpoint,
    /// without <c>WithNetApiFlowTracking()</c>. Default: <see langword="true"/>. An endpoint that is
    /// already marked keeps a single step, and an MVC action keeps only the controller step.</summary>
    public bool CaptureMinimalApiEndpoints { get; set; } = true;
    public RetentionOptions Retention { get; }
    public LimitsOptions Limits { get; }
    public TailSamplingOptions TailSampling { get; }
    public LogCorrelationOptions LogCorrelation { get; }
    public IReadOnlyList<string> IncludedPaths { get; }
    public IReadOnlyList<string> ExcludedPaths { get; }
    public NetApiFlowOptions IncludePaths(params string[] patterns);
    public NetApiFlowOptions ExcludePaths(params string[] patterns);
}

/// <summary>Tail-based sampling of persisted traces (D-82). Default: disabled, every completed
/// trace is persisted, same behavior as before this option existed.</summary>
public sealed class TailSamplingOptions
{
    /// <summary>Enables tail-based sampling. Default: <see langword="false"/>.</summary>
    public bool Enabled { get; set; }

    /// <summary>Fraction (0.0-1.0) of successful, non-slow traces to persist. A trace with
    /// <see cref="FlowStatus.Error"/> or <see cref="FlowStatus.Timeout"/>, or a duration at or
    /// above <see cref="NetApiFlowOptions.SlowThreshold"/>, is always persisted, regardless of
    /// this value. A <see cref="FlowStatus.Cancelled"/> trace follows the same sampling rate as
    /// <see cref="FlowStatus.Success"/> (ADR-0020): a client disconnecting is routine churn, not
    /// a server-side problem worth guaranteeing coverage for. Default: <c>0.1</c> (keep 10%).</summary>
    public double SuccessSampleRate { get; set; } = 0.1;
}

/// <summary>Log and exception correlation per step, via an internal <c>ILoggerProvider</c> (ADR-0017).
/// Default: disabled.</summary>
public sealed class LogCorrelationOptions
{
    /// <summary>Enables log correlation. Default: <see langword="false"/>.</summary>
    public bool Enabled { get; set; }

    /// <summary>Minimum <see cref="Microsoft.Extensions.Logging.LogLevel"/> captured. Default:
    /// <see cref="Microsoft.Extensions.Logging.LogLevel.Warning"/>.</summary>
    public LogLevel MinLevel { get; set; } = LogLevel.Warning;
}

/// <summary>Ecosystem <c>ActivitySource</c> instances NetApiFlow also listens to (ADR-0012). Opt-in, "None" by default.</summary>
[Flags]
public enum ExternalActivitySource
{
    None = 0,

    /// <summary>Outbound calls from <see cref="System.Net.Http.HttpClient"/>, mapped to a <see cref="ComponentType.Http"/> span.</summary>
    HttpClient = 1,

    /// <summary>SQL commands from Npgsql's own <c>ActivitySource</c> (ADR-0018), mapped to a
    /// <see cref="ComponentType.Database"/> span, recorded as a child of the step that issued the
    /// command. Dropped only when a <see cref="ComponentType.Database"/> step already wraps the call
    /// (the one <c>NetApiFlow.EntityFrameworkCore</c> opens), checked through
    /// <see cref="System.Diagnostics.Activity.Parent"/>, so a command is never recorded twice.</summary>
    Npgsql = 2,

    /// <summary>SQL commands from Microsoft.Data.SqlClient's own <see cref="System.Diagnostics.DiagnosticListener"/>
    /// (the driver never exposes an <c>ActivitySource</c>, unlike Npgsql; confirmed by the Fase 37
    /// investigation, correcting this contract's original text), mapped to a
    /// <see cref="ComponentType.Database"/> span, recorded as a child of the step that issued the
    /// command and dropped under the same rule as <see cref="Npgsql"/>: only when a
    /// <see cref="ComponentType.Database"/> step already wraps it. The driver's event
    /// payload is only strongly typed from version 6.0 on; on an older pinned version the listener
    /// recognizes the gap and records nothing, rather than failing.</summary>
    SqlClient = 4,
}

public sealed class RetentionOptions
{
    public int MaxTraces { get; set; } = 1000;
    public TimeSpan MaxAge { get; set; } = TimeSpan.FromHours(24);
}

public sealed class LimitsOptions
{
    public int MaxSpansPerTrace { get; set; } = 300;

    /// <summary>Maximum log entries correlated per span (ADR-0017), before extra entries are
    /// discarded. Default: 20.</summary>
    public int MaxLogEntriesPerSpan { get; set; } = 20;

    /// <summary>Maximum custom tags recorded per span, before extra tags are discarded.
    /// Default: 20.</summary>
    public int MaxTagsPerSpan { get; set; } = 20;

    /// <summary>Maximum length of a single tag value, before it is truncated. Default: 4000.</summary>
    public int MaxTagValueLength { get; set; } = 4000;

    public int MaxActiveTraces { get; set; } = 500;
    public int MaxRecentlyCompletedTraces { get; set; } = 500;
    public int PersistenceQueueCapacity { get; set; } = 1000;
    public int EventQueueCapacity { get; set; } = 5000;

    /// <summary>From 1 to 300: the option only shortens (D-407).</summary>
    public int MaxErrorMessageLength { get; set; } = 300;

    public int MaxSseClients { get; set; } = 50;
    public int SseReplayBufferCapacity { get; set; } = 1000;
    public int SseClientQueueCapacity { get; set; } = 5000;
}

public static class NetApiFlowServiceCollectionExtensions
{
    public static IServiceCollection AddNetApiFlow(this IServiceCollection services,
                                                    Action<NetApiFlowOptions>? configure = null);
}

// Os dois tipos abaixo ficam em NetApiFlow.Marking, e não em NetApiFlow.
namespace NetApiFlow.Marking;

public static class FlowTrackedServiceCollectionExtensions
{
    public static IServiceCollection AddFlowTracked<TInterface, TImplementation>(
        this IServiceCollection services, ComponentType componentType,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TInterface : class where TImplementation : class, TInterface;

    public static IServiceCollection DecorateFlowTracked(
        this IServiceCollection services, Func<Type, bool> predicate,
        ComponentType componentType = ComponentType.Service);

    /// <summary>Tracks the application's own services, repositories and handlers by name:
    /// <c>*Service</c> as <see cref="ComponentType.Service"/>, <c>*Repository</c> as
    /// <see cref="ComponentType.Repository"/>, <c>*Handler</c> as <see cref="ComponentType.UseCase"/>.
    /// Only types of the entry assembly, or of the assemblies and namespaces named in
    /// <paramref name="configure"/>, are ever decorated, never a framework, third-party or NetApiFlow
    /// type. Call it after your own registrations: a registration made later is not decorated, and
    /// the host logs a warning naming it. A registration made by factory cannot be decorated, and the
    /// host logs a warning naming it too.</summary>
    public static IServiceCollection TrackFlowByConvention(
        this IServiceCollection services, Action<FlowConventionOptions>? configure = null);
}

public sealed class FlowConventionOptions
{
    /// <summary>Adds an assembly to the scope. Any call replaces the default scope, the entry assembly.</summary>
    public FlowConventionOptions IncludeAssembly(Assembly assembly);

    /// <summary>Adds a namespace prefix to the scope. Any call replaces the default scope, the entry assembly.</summary>
    public FlowConventionOptions IncludeNamespacePrefix(string prefix);
}

namespace NetApiFlow;

public static class NetApiFlowEndpointFilterExtensions
{
    public static TBuilder WithNetApiFlowTracking<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder;

    // As duas sobrecargas abaixo ficam escondidas do IntelliSense ([EditorBrowsable(Never)]) e encaminham para a genérica.
    // A resolução de sobrecarga as prefere em MapGet e MapGroup, então não são [Obsolete] (D-277).
    public static RouteHandlerBuilder WithNetApiFlowTracking(this RouteHandlerBuilder builder);
    public static RouteGroupBuilder WithNetApiFlowTracking(this RouteGroupBuilder builder);
}

public static class NetApiFlowEndpointConventionExtensions
{
    /// <summary>Marks the endpoint, or every endpoint of a group, as never traced. Read from the matched endpoint's
    /// metadata, so it holds under <c>UsePathBase</c>.</summary>
    public static TBuilder WithoutNetApiFlowTracking<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder;
}
```

**Interface que o proxy não sabe chamar (`0.9.0`).** Com um método que recebe ou devolve `Span` ou outro `ref struct`, recebe ponteiro ou devolve por `ref`, as três formas do rastreamento
automático registram o serviço sem o proxy. Ele funciona, não grava etapa, e o host avisa no log. No `net8.0`, vale também para um membro `static abstract`.

**Validação na partida.** Um limite, a retenção ou o `SlowThreshold` em zero ou negativo, o `SuccessSampleRate` fora de 0 a 1, o
`MaxErrorMessageLength` fora de 1 a 300, o `OpenApiDocumentPath` sem a barra no começo e um padrão vazio em `IncludePaths` ou
`ExcludePaths` derrubam o app na partida, com uma mensagem que diz a opção e o valor.

`NetApiFlow.MediatR` expõe `AddNetApiFlowMediatR(this IServiceCollection)` (registra o
`IPipelineBehavior<,>` que gera span `UseCase`, além do `AddMediatR(...)` do próprio MediatR).
`NetApiFlow.EntityFrameworkCore` expõe `AddNetApiFlowEntityFrameworkCore(this IServiceCollection)`
(registra o interceptor; ainda precisa de `optionsBuilder.AddInterceptors(...)` no `DbContext`,
porque o EF Core não tem registro global de interceptor). Formalizado na revisão da Fase 2. São públicos também os dois tipos que
fazem o trabalho: o `FlowTrackingBehavior<TRequest, TResponse>`, no MediatR, e o `FlowDbCommandInterceptor`, no EF Core.

**Chamadas repetidas (Fase 66, D-276).** `AddNetApiFlow`, `AddNetApiFlowDashboard`, `AddNetApiFlowMediatR` e
`AddNetApiFlowOtlpExport` são seguros de chamar mais de uma vez. O `configure` de cada chamada vale, na ordem das chamadas, sobre
um único objeto de opções, e nada é registrado duas vezes: um listener, um exportador, um step por requisição. Uma única chamada
dá o mesmo resultado de antes.

Formalizado na revisão da Fase 1 (estava ausente desta lista desde o bootstrap, embora a seção 9
do prompt já descrevesse essa forma de configuração em código).

**Passos de SQL de fonte externa (Fase 58, D-285).** O texto do comando vem de `db.query.text` (Npgsql 10) e, na falta dela, de `db.statement` (Npgsql 8 e 9). O nome do passo de um comando SQL é o verbo e a **tabela**, o último identificador do nome com ou sem schema (`dbo.Users`, `[dbo].[Users]`, `"public"."orders"` e `master.dbo.Users` dão a tabela), só com identificador e nunca com valor, e o núcleo e o `NetApiFlow.EntityFrameworkCore` usam a mesma regra. A abertura de conexão do Npgsql 10 (atividade sem texto SQL e com nome começando por `CONNECT `) nunca vira passo: sem texto ela é ignorada, também quando falha (a falha é da etapa que a abriu, como no Npgsql 8 e 9), e uma atividade de comando que o app renomeou para `CONNECT ...` e que traz texto é adicionada como passo completo quando termina. O SqlClient não emite `ActivitySource`, e a conexão dele nunca é passo.

**O texto do comando nos passos que o NetApiFlow abre (Fase 81, D-435).** Com o `CaptureSqlText` ligado, o SqlClient e o EF Core gravam na `Activity` só o `db.query.text`, e é só ele que o OTLP exporta. A cópia para o `FlowSpan` o renomeia para `sql` quando o `CaptureSqlText` está ligado, o tipo é `Database` e o componente é `EntityFrameworkCore` ou `SqlClient`. Se o passo já tem uma tag `sql`, ela fica, e o `db.query.text` não é copiado. O REST, o SSE, o MCP, os storages e o arquivo de trace exportado mostram `sql`. Em qualquer outro passo, as tags são copiadas como o usuário as gravou, inclusive as duas juntas.

**Identidade da trace (ADR-0028).** `FlowTrace.TraceId` é um id próprio de cada requisição rastreada, aleatório, de
32 caracteres hexadecimais, gerado pelo NetApiFlow. **Não** é o W3C trace id: este fica na tag `w3c.trace_id` da
trace, e toda atividade do NetApiFlow carrega a tag `netapiflow.trace_id`. O cabeçalho `X-NetApiFlow-TraceId`, o
REST, o SSE, o MCP, `Flow.CurrentTraceId` e o `traceId` de `Flow.GetRecentTrace` usam o id do
NetApiFlow. Duas requisições com o mesmo W3C trace id são duas traces.

**Exclusão por metadado (ADR-0027, Fase 53).** `WithoutNetApiFlowTracking()` grava um metadado interno no endpoint, e o núcleo decide no `EndpointMatched`, que é onde o `Request.Path` já é relativo ao `PathBase`. O painel (REST, SSE, estáticos) e o MCP a chamam nos grupos deles, e é por isso que as rotas do NetApiFlow nunca são rastreadas. A extensão é genérica sobre `IEndpointConventionBuilder` (cobre `MapGet`, grupo, `MapControllers()` e `MapHealthChecks()`), o tipo do metadado é `internal`, e o metadado **vence** `ExcludePaths`, `IncludePaths` e `WithNetApiFlowTracking()` no mesmo endpoint. Controller por atributo não existe.

**O que a Fase 53 entregou, no contrato (#420, D-258).** `ExcludePaths`, `IncludePaths` e `OpenApiDocumentPath` valem contra o caminho relativo ao `PathBase` quando há endpoint casado, e contra o caminho cheio quando nenhum endpoint casa (um arquivo estático, um 404), que é o limite dito no README. A decisão de uma requisição reexecutada (`UseStatusCodePagesWithReExecute`, `UseExceptionHandler`) segue a da requisição original, como na `0.5.3`. A partir da `0.7.0`, a rota gravada também segue a original (#551): o `/boom` tratado por `UseExceptionHandler` grava `GET /boom`, e uma URL que nenhum endpoint casa grava `(unmatched)`. **Duas mudanças visíveis:** (1) a trace de uma requisição que casa um endpoint abre já com a rota conhecida, então `TraceStarted`, a lista ao vivo e a lista REST mostram `/orders/{id}` onde mostravam `(unmatched)` até o fim; (2) uma requisição que não casa nenhum endpoint (middleware terminal, WebSocket) é gravada **só quando termina**, junto com os spans dela, e não aparece em `/traces/live`, no stream nem em `GET /traces/{traceId}` enquanto roda (D-256). **O item (2) mudou na `0.7.0`** (D-330, #556): a requisição aparece assim que o roteamento falha, como diz o parágrafo do `TraceStarted` na seção do stream. A API pública nova é só a extensão acima.

**Nome da etapa `Endpoint` de um Minimal API (Tarefa 51.9).** O par `(component, operation)` sai de
metadados do endpoint, nunca do `DisplayName`, e é o mesmo para a etapa de `WithNetApiFlowTracking()` e
para a etapa sem marcação. Método com nome, sem marca de compilador: `Tipo.Método`. Lambda ou função
local: `component = "Minimal API"` e `operation` com o nome de `WithName` ou, sem ele, os verbos e a
rota normalizada (`GET /hello`). Os verbos se juntam com `, ` (`GET, PUT /rota`), e um endpoint sem metadado de verbo traz só a rota. Um
endpoint que não é `RouteEndpoint` grava `component = "Minimal API"` e `operation` com o `DisplayName`, ou
`Endpoint` se ele for nulo. Controller de MVC e Razor Pages mantêm `Controller.Action`. A regra e as
medições estão em `docs/plano/fase-51-sem-marcacao.md`, Tarefa 51.9.

### `NetApiFlow.Dashboard`: superfície pública

```csharp
namespace NetApiFlow.Dashboard;

public static class NetApiFlowDashboardServiceCollectionExtensions
{
    public static IServiceCollection AddNetApiFlowDashboard(this IServiceCollection services);
}

namespace NetApiFlow.Dashboard.Endpoints;

public static class NetApiFlowDashboardEndpointRouteBuilderExtensions
{
    public static IEndpointConventionBuilder MapNetApiFlowDashboard(
        this IEndpointRouteBuilder endpoints, string basePath = "/flow");
}

namespace NetApiFlow.Dashboard;

// O cookie curto do painel para um app só com JWT (ADR-0031). Sem esta chamada, a rota de troca não existe.
public static class NetApiFlowDashboardAuthenticationBuilderExtensions
{
    public static AuthenticationBuilder AddNetApiFlowDashboardCookie(
        this AuthenticationBuilder builder, Action<NetApiFlowDashboardCookieOptions>? configure = null);
}

public sealed class NetApiFlowDashboardCookieOptions
{
    /// <summary>Must be greater than zero.</summary>
    public TimeSpan MaxLifetime { get; set; } = TimeSpan.FromMinutes(30);
}

public static class NetApiFlowDashboardCookieDefaults
{
    public const string AuthenticationScheme = "NetApiFlow.Dashboard";
}
```

`MapNetApiFlowDashboard` (o nome antigo, `UseNetApiFlowDashboard`, saiu na `0.8.0`) monta a API REST/SSE sob `{basePath}/api` e a UI Angular embutida sob
`basePath`, com fallback de SPA. Devolve um `IEndpointConventionBuilder` para encadear
`RequireAuthorization(...)`, que vale para as duas partes juntas (ADR-0006). Fora de
`IHostEnvironment.IsDevelopment()`, sem `RequireAuthorization` nem `IFlowAccessFilter` (núcleo,
ADR-0015; antes `IDashboardAuthorizationFilter`, declarado localmente aqui até a Fase 10)
registrado no DI, toda rota do dashboard responde `404`; com um dos dois e a autorização negada,
responde `403`. Tudo que não está nesta lista (`DashboardAccessGate`,
`DashboardIndexHtmlCache`, `DashboardEmbeddedFiles`, `MapNetApiFlowDashboardApi`) é `internal`.
Formalizado na revisão da Fase 5.

### `NetApiFlow.Mcp`: superfície pública

```csharp
namespace NetApiFlow.Mcp;

public static class NetApiFlowMcpServiceCollectionExtensions
{
    public static IServiceCollection AddNetApiFlowMcp(this IServiceCollection services);
}

namespace NetApiFlow.Mcp.Endpoints;

public static class NetApiFlowMcpEndpointRouteBuilderExtensions
{
    public static IEndpointConventionBuilder MapNetApiFlowMcp(
        this IEndpointRouteBuilder endpoints, string basePath = "/flow/mcp");
}
```

### `NetApiFlow.Testing`: superfície pública

Congelada pelo ADR-0022, implementada na Fase 39. Sem dependência de terceiro: só referencia
`NetApiFlow` (núcleo), de propósito, para não impor Shouldly (ou qualquer outro framework de
asserção) ao projeto do usuário.

```csharp
namespace NetApiFlow.Testing;

public static class FlowTraceAssertions
{
    public static FlowTraceDetail ShouldHaveStatus(this FlowTraceDetail trace, FlowStatus status);
    public static FlowTraceDetail ShouldHaveNoErrors(this FlowTraceDetail trace);
    public static FlowTraceDetail ShouldCallAtMost(this FlowTraceDetail trace, ComponentType type, int maxCount);
    public static FlowTraceDetail ShouldNeverCall(this FlowTraceDetail trace, string component, string? operation = null);
    public static FlowTraceDetail ShouldHaveCalled(this FlowTraceDetail trace, string component, string? operation = null);
}

/// <summary>Thrown by <see cref="FlowTraceAssertions"/> and <see cref="FlowTestingHttpResponseExtensions"/>
/// on assertion failure. Left uncaught, any test framework reports it as a failed test.</summary>
public sealed class FlowAssertionException : Exception
{
    public FlowAssertionException(string message);
}

public static class FlowTestingHttpResponseExtensions
{
    /// <summary>Reads <c>X-NetApiFlow-TraceId</c> off the response and calls
    /// <see cref="Flow.GetRecentTrace"/>, throwing <see cref="FlowAssertionException"/>
    /// instead of returning <see langword="null"/> when the trace is not found.</summary>
    public static FlowTraceDetail GetFlowTrace(this HttpResponseMessage response, IServiceProvider services);
}
```

`MapNetApiFlowMcp` (o nome antigo, `UseNetApiFlowMcp`, saiu na `0.8.0`) monta o servidor MCP (transporte HTTP, `ModelContextProtocol.AspNetCore`) sob
`basePath`. Mesma régua da Dashboard (ADR-0006/ADR-0013), com o filtro compartilhado do núcleo
(ADR-0015): fora de `IHostEnvironment.IsDevelopment()`, sem `RequireAuthorization(...)` nem
`IFlowAccessFilter` registrado no DI, toda rota do MCP responde `404`. Três tools na v1, todas só
leitura, implementadas sobre `ITraceStore`: `list_recent_traces` (filtro por `status`, `method`,
`route`, e `limit` de 1 a 200, padrão 50), `get_trace` (por `traceId`) e `get_component_stats` (`from` e `to`, em UTC se vierem sem fuso). As três leem só o
storage, então uma requisição em andamento não aparece no MCP. Não depende de
`NetApiFlow.Dashboard`: os dois dependem só de `NetApiFlow` (núcleo) para `IFlowAccessFilter`.
Formalizado na revisão da Fase 10.

**O que a Fase 67 mudou no MCP (D-277).** As três tools e o `TraceLookupResult` são `internal`: o `tools/list` e o `tools/call` seguem iguais, e a mudança está nas linhas `*REMOVED*` do `PublicAPI.Unshipped.txt` e no `CompatibilitySuppressions.xml`, que o passo 13 do `/release` apaga. O `??=` do `serverInfo.name`, que a Fase 67 pôs, foi trocado na Fase 71 (D-282): veja o parágrafo seguinte.

**O que a Fase 71 mudou no MCP (D-282).** As tools do NetApiFlow existem só no `/flow/mcp`, e o endpoint MCP de um app que hospeda o próprio servidor não as serve. O `/flow/mcp` responde só `initialize`, `server/discover`, `ping`, `tools/list`, `tools/call` e `logging/setLevel`, mais as notificações `initialized`, `cancelled` e `progress`: o resto recebe `-32601`, e a notificação fora da lista é descartada. Os prompts, os resources e as completions do app não passam pelo `/flow/mcp`, e o `initialize` dele ainda anuncia as capabilities do app, sem nada por trás (resíduo aceito). A decisão é da marca que o gate liga depois de liberar o acesso, e não do `HttpContext`. O `tools/call` é decidido pelo método que o executaria, e não pelo nome: uma tool do app com o nome de uma do NetApiFlow não atravessa o `/flow/mcp`, e na partida sai um aviso. O `/flow/mcp` responde `NetApiFlow` como `serverInfo.name`, e o endpoint do app mantém o nome dele. Com `PerSessionExecutionContext = true` e sessões, o `/flow/mcp` responde `404`, as tools ficam fora de todo endpoint e um aviso sai na partida. Sem API pública nova.

**O que mudou no MCP depois disso.** Desde a `0.8.0`, o schema do `list_recent_traces` traz os cinco status num `enum` e os limites do
`limit`, um status em número ou em lista dá erro com os valores aceitos, e quem só tem o cookie do painel recebe `401` (ADR-0031).
Desde a `0.9.0`, um `GET` sem sessão responde `405` com `Allow: POST` (82.4).

### `NetApiFlow.OpenTelemetry`: superfície pública

```csharp
namespace NetApiFlow.OpenTelemetry;

public static class NetApiFlowOpenTelemetryServiceCollectionExtensions
{
    public static IServiceCollection AddNetApiFlowOtlpExport(
        this IServiceCollection services,
        Action<NetApiFlowOtlpExportOptions>? configure = null);
}

public sealed class NetApiFlowOtlpExportOptions
{
    public bool IncludeHttpClientSource { get; set; }
    public Action<OtlpExporterOptions>? ConfigureOtlpExporter { get; set; }
}

public static class NetApiFlowTracerProviderBuilderExtensions
{
    public static TracerProviderBuilder AddNetApiFlowSource(this TracerProviderBuilder builder);
}
```

`AddNetApiFlowOtlpExport` registra o SDK do OpenTelemetry (`AddOpenTelemetry().WithTracing(...)`)
observando a fonte `"NetApiFlow"` (a mesma `ActivitySource` do núcleo, ADR-0002) e, se
`IncludeHttpClientSource` for `true`, também `"System.Net.Http"` (ADR-0012), antes de
`AddOtlpExporter`. Não lê nem reescreve `FlowSpan`/`ITraceStore`: exporta a `Activity` nativa
diretamente, sem depender do pipeline do dashboard. ADR-0016. Formalizado na revisão da Fase 13.

`AddNetApiFlowSource` faz `AddSource("NetApiFlow")`, sem exportador e sem outra fonte. É a forma para quem **já** configura o
OpenTelemetry, e os spans do NetApiFlow vão só para os exportadores do app (Fase 66, B7, D-276).

Desde a `0.9.0`, ele registra também um processador no provider (item 142, D-464). O processador liga, uma vez por processo, um
`ActivityListener` das fontes que o núcleo rastreia: a `NetApiFlow` e as que o `ExternalSources` do app liga (`System.Net.Http` com a flag
`HttpClient`, `Npgsql` com a flag `Npgsql`; o padrão é `ExternalActivitySource.None`). Esse ouvinte decide o bit `Recorded`
só quando ninguém decidiu a requisição. Ninguém decidiu quando a `Activity` local mais alta é a do servidor
(`Microsoft.AspNetCore.Hosting.HttpRequestIn`), sem `traceparent` e com o `Source.Name` vazio, que é o sinal de que nenhum ouvinte da fonte
`Microsoft.AspNetCore` a criou. Aí ele responde `AllDataAndRecorded`. Em qualquer outro caso, não participa:

- Um ouvinte da fonte `Microsoft.AspNetCore` que cria a `Activity` (a instrumentação do ASP.NET Core, um `TracerProvider`, outro agente)
  decidiu, e os passos seguem o pai. Um ouvinte cru que responde `None` não a cria, e conta como ninguém decidiu.
- Um `traceparent` que chega decidiu, e os passos seguem o pai.
- Sem `Activity` do servidor (`Logging.ClearProviders()`), o passo é a raiz, e o amostrador do app decide. Um `-00` que chega não é lido
  por ninguém.

O ouvinte só responde enquanto houver um provider vivo com o processador. Na primeira vez em que decide, um log `Information` diz que o app
exporta os passos de toda requisição rastreada. O pacote não ouve a fonte `Microsoft.AspNetCore` e não exporta o span `SERVER`. O núcleo
responde `AllData`, e não mais `AllDataAndRecorded`, então sem o pacote nenhuma chamada de saída leva `-01` por causa do NetApiFlow.
`AddNetApiFlowOtlpExport` não mudou o que exporta: num app com OpenTelemetry próprio, ele manda **todas** as fontes do app para o
endpoint do NetApiFlow, e o README avisa disso. Ele usa `AddNetApiFlowSource` para a fonte `"NetApiFlow"`, e
`IncludeHttpClientSource` passa a ser lido quando o provider é montado, não na chamada.

Desde a `0.9.0`, o `AddNetApiFlowOtlpExport` lê também as cinco variáveis `OTEL_EXPORTER_OTLP_TRACES_*` (`ENDPOINT`, `PROTOCOL`,
`HEADERS`, `TIMEOUT` e `COMPRESSION`). Elas vencem as gerais e perdem para o código do app (82.3).

### `NetApiFlow.Storage.PostgreSql` e `NetApiFlow.Storage.SqlServer`: superfície pública

```csharp
namespace NetApiFlow.Storage.PostgreSql;

public static class NetApiFlowPostgreSqlServiceCollectionExtensions
{
    public static IServiceCollection AddNetApiFlowPostgreSqlStorage(
        this IServiceCollection services, string connectionString,
        Action<PostgreSqlStorageOptions>? configure = null);

    // Divide o pool do app e nunca descarta o data source.
    public static IServiceCollection AddNetApiFlowPostgreSqlStorage(
        this IServiceCollection services, NpgsqlDataSource dataSource,
        Action<PostgreSqlStorageOptions>? configure = null);

    // Pega o NpgsqlDataSource do DI, e diz o que registrar se não houver.
    public static IServiceCollection AddNetApiFlowPostgreSqlStorage(
        this IServiceCollection services,
        Action<PostgreSqlStorageOptions>? configure = null);
}

public sealed class PostgreSqlStorageOptions
{
    public string TablePrefix { get; set; } = "netapiflow_";

    /// <summary>Creates and upgrades the tables on first use, with a <c>CREATE TABLE</c>, an
    /// <c>ALTER TABLE</c> and an <c>UPDATE</c> against the application's database. Default:
    /// <see langword="true"/>. With <see langword="false"/> nothing is created or changed and the
    /// tables must already exist; <see cref="GetSchemaScript"/> returns the script that creates them.</summary>
    public bool AutoCreateSchema { get; set; } = true;

    /// <summary>The <c>schema.sql</c> embedded in the package, with the <c>TablePrefix</c> in place.</summary>
    public string GetSchemaScript();
}

// NetApiFlow.Storage.SqlServer tem só a forma da connection string: AddNetApiFlowSqlServerStorage(
// this IServiceCollection, string connectionString, Action<SqlServerStorageOptions>?)
// e SqlServerStorageOptions com o mesmo TablePrefix, o mesmo AutoCreateSchema e o mesmo GetSchemaScript().
```

Chamar depois de `AddNetApiFlow(...)`: substitui o `ITraceStore` em memória pelo storage
persistente (`services.Replace(...)`, singleton). `TablePrefix` é validado contra
`^[A-Za-z_][A-Za-z0-9_]*$` antes de compor nome de tabela (identificador não é parametrizável em
SQL); prefixo inválido derruba o app na partida, com uma mensagem que diz a opção e o valor. Desde a `0.8.0`, as opções vêm também de
`services.Configure<...StorageOptions>` e das seções `NetApiFlow:Storage:PostgreSql` e `NetApiFlow:Storage:SqlServer`. Tudo que não está nesta lista (`PostgreSqlTraceStore`, `SqlServerTraceStore`,
`*SchemaInitializer`, `*TableNames`) é `internal`. Formalizado na revisão da Fase 6.

### DTOs de apoio de `ITraceStore`

`PagedResult<T>`, `FlowTraceSummary`, `TraceQuery`, `ComponentStat`, `StatsQuery` e
`RetentionPolicy` existem desde a Fase 1 com a forma implementada em `src/NetApiFlow/Contracts/*.cs`,
cobrindo os filtros da seção 7.1 item 3 (status, método, rota, tenant, período, duração mínima,
paginação) e as métricas da seção 7.1 item 4 (execuções, erros, mediana, média, p95, máximo).
Nasceram provisórios e são contrato desde a Fase 3: mudar um deles é mudança de API pública.

`GetTraceStatsAsync` e `TraceStats` foram acrescentados a `ITraceStore` durante a tarefa 3.2
(D-18 em `docs/plano/decisoes.md`): o contrato de `/metrics` precisa de agregado por trace
inteiro (total, erros, média, p95, máximo), que não existe em `GetComponentStatsAsync`
(agregado por componente/operação) nem dá para derivar dele de forma confiável. Mesmo padrão de
`ComponentStat`: contagem bruta, não taxa pronta.

```csharp
public sealed record TraceStats
{
    public required int TotalTraces { get; init; }
    public required int ErrorCount { get; init; }

    /// <summary><see langword="null"/> when the store does not report it, 0 when there are none.</summary>
    public int? CancelledCount { get; init; }

    public required long AverageDurationMicros { get; init; }
    public required long P95DurationMicros { get; init; }
    public required long MaxDurationMicros { get; init; }
}
```

`errorRate` do payload de `/metrics` é calculado pela camada de API (`ErrorCount / TotalTraces`,
`0` quando `TotalTraces` é `0`), não pelo `ITraceStore`. `ErrorCount` (aqui, em `ComponentStat` e
em `RouteStat`) conta `FlowStatus.Error` **e** `FlowStatus.Timeout`, nunca `FlowStatus.Cancelled`
(ADR-0020): um cliente cancelando não indica problema no servidor, um timeout interno indica.

`GetRouteStatsAsync` e `RouteStat` foram acrescentados a `ITraceStore` na Fase 14 (D-81): agregado
por rota do trace (`Method`, `RouteTemplate`), mesmo molde de `ComponentStat` mas sobre
`FlowTrace`, não `FlowSpan`. Base da visão agregada estilo Pulse (`GET /metrics/routes`).

```csharp
public sealed record RouteStat
{
    public required string Method { get; init; }
    public required string RouteTemplate { get; init; }
    public required int ExecutionCount { get; init; }
    public required int ErrorCount { get; init; }
    public required long MedianDurationMicros { get; init; }
    public required long AverageDurationMicros { get; init; }
    public required long P95DurationMicros { get; init; }
    public required long MaxDurationMicros { get; init; }
}
```

`RouteTemplate` é sempre normalizado (D-124): barra inicial, sem barra final, preservando o
restante do texto do `RoutePattern` como vem (incluindo parâmetro e restrição, ex.
`/api/orders/{id:int}`). A normalização acontece na gravação (middleware) e em todo ponto de
entrada que recebe um `route` de fora (`/traces`, `/blueprint`, `GET /endpoints`), usando o mesmo
helper interno. Nenhum `ITraceStore` precisa normalizar por conta própria pra essa parte: ao
chegar nele, o valor já está no formato canônico (barra) dos dois lados da comparação.

**`GetArchitectureMapAsync`/`GetLastSuccessfulAsync` recebem `routeKey`, não `routeTemplate`
(D-164): o parâmetro mudou de nome porque a comparação ignora restrição de parâmetro, não é mais
igualdade exata de string.** O valor que o chamador passa pode vir de um documento OpenAPI
(Runner), que nunca carrega restrição (`:int`, `:guid`, `?`, catch-all); o valor gravado em
`FlowTrace.RouteTemplate` sempre carrega, quando a rota declarou uma. Sem esse tratamento,
`/api/orders/{id}` (Runner) nunca encontraria execuções gravadas como `/api/orders/{id:int}`.
`NetApiFlow.Storage.PostgreSql` e `NetApiFlow.Storage.SqlServer` resolvem isso com uma coluna
interna adicional (`route_key`, nunca exposta em nenhum DTO público), computada pelo mesmo helper
que normaliza a barra; o chamador (`NetApiFlow.Dashboard`) normaliza o valor recebido antes de
repassar. **Um `ITraceStore` próprio** (fora dos dois pacotes oficiais) precisa replicar esse
comportamento nesses dois métodos especificamente: comparar ignorando restrição de parâmetro, não
assumir igualdade de string com `RouteTemplate`. O `QueryAsync` recebe o `RouteTemplate` como foi escrito, e os três storages
oficiais o comparam pela mesma chave sem restrição, então `/api/orders/{id}` acha o que foi gravado como `/api/orders/{id:int}`
(medido em memória e no PostgreSQL em 29/12/2026). O `GetRouteStatsAsync` agrupa pelo template gravado, com a restrição.

`GetArchitectureMapAsync` e `ArchitectureMap` foram acrescentados a `ITraceStore` na Fase 16
(D-83): grafo estático da rota (`method`, `routeTemplate`), união de todas as execuções
registradas na janela de `StatsQuery`, não um trace em particular. Nó por `(Component,
Operation)` distinto observado; aresta por relação pai-filho distinta observada entre nós.
`ExecutionCount` de um nó é quantas execuções da rota, na janela, passaram por aquele passo;
`TotalExecutions` é o total de execuções da rota na janela (mesmo denominador para todo nó e
aresta); o nó raiz (sem pai) tem sempre `ExecutionCount == TotalExecutions`. Base do mapa de
arquitetura vivo (D-60 item E).

```csharp
public sealed record ArchitectureNode
{
    public required string Component { get; init; }
    public required string Operation { get; init; }
    public required ComponentType Type { get; init; }
    public required int ExecutionCount { get; init; }
}

public sealed record ArchitectureEdge
{
    public required string FromComponent { get; init; }
    public required string FromOperation { get; init; }
    public required string ToComponent { get; init; }
    public required string ToOperation { get; init; }
    public required int CallCount { get; init; }
}

public sealed record ArchitectureMap
{
    public required int TotalExecutions { get; init; }
    public required IReadOnlyList<ArchitectureNode> Nodes { get; init; }
    public required IReadOnlyList<ArchitectureEdge> Edges { get; init; }
}
```

`TotalExecutions`, `Nodes` e `Edges` vêm vazios/zero (`TotalExecutions = 0`, as duas listas
vazias) quando a rota não tem nenhuma execução na janela, nunca `null`: mesma convenção de
`/metrics` (campos de duração vêm `0`, nunca ausentes).

`GetAsync` e `GetLastSuccessfulAsync` passaram a devolver `FlowTraceDetail?` em vez de
`FlowTrace?` (D-19 em `docs/plano/decisoes.md`), achado durante a tarefa 3.2: os três
consumidores reais desses dois métodos (`GET /traces/{traceId}`, `GET
/traces/{traceId}/spans/{spanId}` e `GET /blueprint`) sempre precisam do trace **e** dos spans
juntos, nunca só do trace. Forçar uma segunda chamada ao store para buscar os spans seria uma
troca de rede a mais em todo acesso, permanente, contra os storages de banco da Fase 6.

```csharp
public sealed record FlowTraceDetail
{
    public required FlowTrace Trace { get; init; }
    public required IReadOnlyList<FlowSpan> Spans { get; init; }
}
```

`SaveAsync` continua recebendo trace e spans como parâmetros separados: é escrita, não leitura,
e os dois já chegam como peças distintas de quem monta a chamada (`PersistenceWriter`). Mudar
`SaveAsync` por simetria não tem benefício real, só mexeria em código que já funciona.

Notas de implementação, não normativas (a Executora decide o detalhe, mas não a forma pública
acima):

- `FlowStep` é `readonly struct` por decisão D-09: com tracing desligado, carrega `Activity? =
  null` e `Dispose` não faz nada. Zero alocação no caminho frio.
- `Flow.Step`, `FlowStep.Tag` e `FlowStep.MarkError` não lançam em argumento nulo, porque rodam no código do usuário em produção (D-277): um argumento nulo em `Step` vira uma etapa não rastreada, uma tag com chave ou valor nulo é ignorada e `MarkError(null)` não faz nada, cada caso com um aviso de no máximo uma vez a cada 30 segundos. `Tag` grava número como texto invariante, `bool` como `true` ou `false` e enum como o nome do membro. Os pontos de entrada de configuração (`Add*`, `Map*`, `Use*`, a `connection string` dos storages) lançam na partida, com o nome do parâmetro ou uma mensagem que diz o que passar.
- `DispatchProxy` (`AddFlowTracked<TInterface, TImpl>`, `DecorateFlowTracked(predicate)`) e os
  filtros de Controller/Minimal API usam `Flow.Step(...)` por baixo. Não precisam de API
  pública própria além da extensão de `IServiceCollection` (seção 6.3 do prompt).
- `FlowTrace`/`FlowSpan` seguem o modelo de domínio da seção 6.4 do prompt, literalmente.

## 2. Evento SSE

Quadro na rede:

```
id: 1427
event: SpanCompleted
data: {"eventId":1427,"type":"SpanCompleted","traceId":"4bf92f3577b34da6a3ce929d0e0e4736","timestamp":"2026-10-19T13:42:11.123456Z","span":{...}}

```

Corpo do `data`, JSON camelCase:

```json
{
  "eventId": 1427,
  "type": "SpanCompleted",
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "timestamp": "2026-10-19T13:42:11.123456Z",
  "span": {
    "spanId": "00f067aa0ba902b7",
    "parentSpanId": "0020000000000001",
    "sequence": 7,
    "component": "StockService",
    "operation": "ReserveAsync",
    "type": "Service",
    "startedAt": "2026-10-19T13:42:11.121624Z",
    "endedAt": "2026-10-19T13:42:11.123456Z",
    "durationMicros": 1832,
    "status": "Success",
    "isErrorOrigin": false,
    "tags": {},
    "logs": []
  }
}
```

**No stream, um campo nulo não vai no evento.** Um passo que deu certo não traz `errorType` nem `errorMessage`, a raiz não traz
`parentSpanId`, e um passo em andamento não traz `endedAt` nem `durationMicros`. A API REST faz o contrário: manda o campo com `null`.

Eventos de `TraceStarted` e `TraceCompleted` trazem a chave `trace` (forma de `FlowTrace`) em vez
de `span`. Os seis tipos de evento são os da seção 6.5 do prompt: `TraceStarted`, `SpanStarted`,
`SpanCompleted`, `SpanFailed`, `TraceCompleted`, `TracePersisted`.

**Um span com status `Cancelled` sai como `SpanCompleted`** (D-332, a partir da `0.7.0`). O `SpanFailed` é só para o status
`Error`, e o status vem no corpo do span. Um span vira `Cancelled` só quando a exceção dele é um cancelamento e o cliente
abortou a requisição. Até a `0.6.0`, esse span saía `Error`, como `SpanFailed`.

**O mesmo span pode sair duas vezes, e vale o último** (D-449, a partir da `0.9.0`). Com o EF Core, o banco pode mandar o erro só
enquanto o resultado é lido, depois de o passo fechar. Nesse caso, o stream e o `IFlowEventListener` recebem o `SpanCompleted` e
depois o `SpanFailed` do mesmo `spanId`. O storage grava o span uma vez só, já com o erro.

**O `httpStatus` de uma trace `Cancelled`** (D-375, a partir da `0.8.0`). Se a resposta ainda não começou, a trace grava 499. Se
a resposta já começou, grava o status que foi enviado. O número é só o que a trace guarda: o servidor continua mandando ao cliente
o que mandaria sem o NetApiFlow. A trace só fica `Cancelled` quando o cliente aborta a requisição (o `RequestAborted`), então um
timeout interno nunca vira 499. Até a `0.7.0`, uma trace `Cancelled` em `Production` sem tratador de exceção gravava o 200
padrão (item 91, Tarefa 77.8). O mesmo número chega pela API REST, pelo stream SSE e pelo MCP.

O `TraceStarted` de uma requisição que casa um endpoint traz a rota real. **Uma requisição que não casa nenhum endpoint**
(middleware terminal, WebSocket) emite o `TraceStarted` como `(unmatched)` no instante em que o roteamento diz que não casou
nada, e os eventos dos spans dela saem enquanto ela roda (D-330, a partir da `0.7.0`). O aviso vem da métrica
`aspnetcore.routing.match_attempts` do ASP.NET Core, com `aspnetcore.routing.match_status` igual a `failure`, e cada host só
ouve a do próprio `IMeterFactory`. Até a `0.6.0`, essa requisição só aparecia quando terminava (D-256).

Dois casos continuam aparecendo só no fim: um middleware terminal antes de um `UseRouting` explícito, que não emite a métrica,
e um host sem `IMeterFactory`, que não a assina.

**No roteamento aninhado** (um `Map` ou um branch com `UseRouting` próprio), toda requisição do branch falha antes no
roteamento de fora e sai como `(unmatched)`. Se o branch casa um endpoint rastreado, a rota é corrigida em memória: a lista ao
vivo passa a mostrar o template real, e o `TraceCompleted` o traz. O `TraceStarted` já enviado fica com `(unmatched)`, e não
há evento novo de correção. Se o branch casa um endpoint excluído por identidade (`.WithoutNetApiFlowTracking()`), a trace é
descartada no instante do casamento: nenhum passo dele começa, nada é gravado, e não há `TracePersisted`. O stream recebe um
`TraceCompleted` dela com `status` `Success` e zero spans, e ao vivo ela só apareceu como `(unmatched)`. O `TraceCompleted` é
o único jeito de fechar no stream uma trace que já saiu como `TraceStarted`: sem ele, um cliente a deixaria em `Running` para
sempre, e um evento novo seria mudança do contrato do SSE. O `Success` com zero spans é neutro de propósito, para não revelar
nada de um endpoint que o usuário excluiu. **Um `TraceCompleted` sem `TracePersisted` pode ser uma trace descartada**, e quem
conta execuções conta pelo `TracePersisted` ou pela API REST, não pelo `TraceCompleted`. O painel já faz assim: usa o
`TraceCompleted` só para recarregar as listas pela API REST, então não mostra essa trace.

Regras do stream:

- `eventId` é sequencial por processo (não reinicia por trace) e é o valor usado como
  `Last-Event-ID` na reconexão.
- **`GET /stream` aceita o último id recebido de duas formas (D-22):** o header `Last-Event-ID`
  (reconexão automática do próprio navegador, que o `EventSource` nativo já faz sozinho) **ou**
  a query string `?lastEventId=<id>` (reconexão manual feita pelo código da aplicação, porque
  `EventSource` não permite setar headers numa conexão nova criada por código). Se os dois
  vierem, o header vale. Sem nenhum dos dois, começa do zero. Aditivo: não muda nada de quem já
  usava só o header.
- `event:` sempre presente, para o cliente filtrar sem desserializar o corpo.
- Heartbeat a cada 15 segundos, para o proxy intermediário não derrubar a conexão por
  inatividade. **Formato diverge por TFM (D-20):** em `net8.0` é um comentário SSE puro
  (`: ping`), fiel à letra deste contrato; em `net10.0`, `TypedResults.ServerSentEvents` só
  expõe `SseItem<T>` (sempre com `data:`), então o heartbeat ali é um evento sintético
  `event: ping` com `data: ""`. Efeito prático idêntico (mantém a conexão viva); o cliente deve
  ignorar qualquer evento `ping`, nunca depender do formato exato.
- **Ping de handshake (D-20, não previsto na versão original deste contrato):** a primeira coisa
  que o servidor escreve, antes de qualquer evento real ou do primeiro heartbeat, é um evento
  `event: ping` com `data: {}` e **sem `id:`**. Existe para forçar o flush dos headers HTTP assim
  que a conexão abre; sem ele, nada chega ao cliente até o primeiro evento real ou o primeiro
  heartbeat de 15s, o que inclui os próprios headers da resposta. O cliente deve tratá-lo como
  qualquer evento `ping`: ignorar.
- Até `Limits.MaxSseClients` clientes ao mesmo tempo, 50 por padrão. O seguinte recebe `503` com `problem+json`.
- A fila de cada cliente guarda `Limits.SseClientQueueCapacity` eventos, 5000 por padrão. De um cliente que fica para trás saem os mais antigos.
- Buffer de replay circular de `Limits.SseReplayBufferCapacity` eventos, 1000 por padrão: reconexão com
  `Last-Event-ID` dentro da janela recebe o que perdeu; fora da janela, recebe só os eventos
  novos a partir da reconexão (sem erro, sem garantia de completude total, documentado como
  limitação conhecida).

## 3. API REST

Base configurável, padrão `/flow/api`. Só DTO, JSON camelCase. Todo campo de duração é
`*Micros` (`long`, microssegundos). Todo timestamp é UTC, formato ISO 8601
(`yyyy-MM-ddTHH:mm:ss.ffffffZ`). Parâmetro de query ausente = sem filtro naquele campo.
**Uma data que chega sem fuso vale como UTC,** e com fuso é convertida para UTC, em todo `from`, `to` e `before`, e também no `from` e no
`to` do MCP. É assim com os três storages (a partir da `0.9.0`).
Erro de validação de entrada (ex.: `page < 1`) responde `400` com
`application/problem+json` (`ProblemDetails` padrão do ASP.NET Core). Desde a `0.8.0`, o `detail` diz o que está errado e como
corrigir, também no `404` de trace e de passo. Um caminho que não existe sob `/flow/api/` responde `404`, e não a página do painel.
O storage sem tabelas responde `503`, com um `type` próprio ("O storage sem tabelas: `503`", no fim desta seção).

As rotas do próprio NetApiFlow nunca são rastreadas (nunca aparecem como span `Endpoint` ou
`Controller` no próprio dashboard). Congelado na tarefa 3.1: a partir daqui, mudança é decisão
da Planejadora, igual a qualquer outro contrato deste arquivo.

### GET `/traces`

Lista paginada com filtros, mapeados de `TraceQuery` (`src/NetApiFlow/TraceQuery.cs`).

Query string:

| Parâmetro | Tipo | Obrigatório | Filtra |
|---|---|---|---|
| `status` | `Running` \| `Success` \| `Error` \| `Cancelled` \| `Timeout`, em qualquer caixa | não | `FlowTrace.Status`. Número ou lista responde `400` |
| `method` | string | não | `FlowTrace.Method`, sem diferenciar maiúscula de minúscula |
| `route` | string | não | `FlowTrace.RouteTemplate`, inteiro (não é glob), com a barra normalizada (D-124) e sem a restrição do parâmetro: `{id}` acha `{id:int}`. A caixa conta |
| `tenant` | string | não | tag `tenant` do trace (seção 6.9 do prompt) |
| `from` | ISO 8601 | não | `StartedAt >= from` |
| `to` | ISO 8601 | não | `StartedAt <= to` |
| `minDurationMicros` | long | não | `DurationMicros >= minDurationMicros` |
| `page` | int, padrão `1` | não | 1-based |
| `pageSize` | int, padrão `50`, máximo `200` | não | acima do máximo responde `400` |
| `sort` | `startedAt` \| `duration` \| `httpStatus` \| `method` \| `route` | não | ordena por este campo (D-41, tarefa 7.9) |
| `order` | `asc` \| `desc` | não | direção da ordenação (D-41) |

`sort`/`order` mapeiam para `TraceQuery.SortBy`/`TraceQuery.SortDirection`
(`TraceSortField`/`SortDirection`, ambos opcionais, aditivos à tarefa 3.1). Sem `sort`, a ordem é
por `StartedAt`, e sem `order`, decrescente. Só `order=asc` devolve as mais antigas primeiro. Valor fora da lista em `sort` ou `order`
responde `400` (`ProblemDetails` citando os valores aceitos), nunca ignora em silêncio.

Regra igual nos três `ITraceStore` (`InMemoryTraceStore`, PostgreSQL, SQL Server), provada por
`TraceStoreTestsBase` contra os três:

- Desempate fixo: `StartedAt` decrescente, depois `TraceId`. Sem isso, linhas com valor igual
  trocam de página entre uma consulta e outra.
- `null` sempre por último, nas duas direções (`durationMicros` de trace em andamento,
  `httpStatus` ausente).
- `route` ordena pelo template, comparação ordinal, sem diferenciar maiúscula de minúscula.
- SQL: coluna do `ORDER BY` vem de um `switch` sobre o enum já convertido, nunca de texto da
  query string concatenado.
- `duration_micros` ganha índice em `schema.sql` dos dois bancos (Postgres e SQL Server).

Resposta `200`, forma de `PagedResult<FlowTraceSummary>`:

```json
{
  "items": [
    {
      "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
      "method": "GET",
      "routeTemplate": "/api/orders/{id}",
      "httpStatus": 200,
      "status": "Success",
      "startedAt": "2026-10-19T13:42:11.121624Z",
      "durationMicros": 18432,
      "truncated": false
    }
  ],
  "totalCount": 137
}
```

### GET `/traces/live`

Traces em andamento (`FlowStatus.Running`), direto do `FlowRecorder` em memória, nunca do
`ITraceStore`. Sem paginação: o teto é o próprio limite de 500 traces simultâneos (seção 6.7).
A partir da `0.7.0`, a lista inclui a requisição que não casou nenhum endpoint, como `(unmatched)`, desde a falha do
roteamento (D-330). Os limites estão no parágrafo do `TraceStarted`, na seção do stream.

Resposta `200`, `FlowTraceSummary[]` (mesma forma da lista acima; `httpStatus` e
`durationMicros` vêm `null` enquanto o trace não termina).

### GET `/traces/{traceId}`

Trace consolidado com spans. Procura primeiro no `FlowRecorder` (trace ainda em andamento ou
recém-concluído), depois no `ITraceStore` configurado.

Resposta `200`:

```json
{
  "traceId": "4bf92f3577b34da6a3ce929d0e0e4736",
  "method": "GET",
  "routeTemplate": "/api/orders/{id}",
  "httpStatus": 200,
  "status": "Success",
  "startedAt": "2026-10-19T13:42:11.121624Z",
  "endedAt": "2026-10-19T13:42:11.139201Z",
  "durationMicros": 17577,
  "spanCount": 3,
  "truncated": false,
  "errorMessage": null,
  "tags": { "tenant": "acme" },
  "spans": [
    {
      "spanId": "00f067aa0ba902b7",
      "parentSpanId": null,
      "sequence": 0,
      "component": "OrdersController",
      "operation": "GetOrder",
      "type": "Controller",
      "startedAt": "2026-10-19T13:42:11.121624Z",
      "endedAt": "2026-10-19T13:42:11.139201Z",
      "durationMicros": 17577,
      "status": "Success",
      "errorType": null,
      "errorMessage": null,
      "isErrorOrigin": false,
      "tags": {},
      "logs": [
        {
          "timestamp": "2026-10-19T13:42:11.130000Z",
          "level": "Warning",
          "message": "Order total recalculated after a discount rule conflict",
          "exceptionType": null,
          "exceptionMessage": null
        }
      ]
    }
  ]
}
```

`logs` (Fase 17, ADR-0017) é só preenchido com `NetApiFlowOptions.LogCorrelation.Enabled = true`
(padrão `false`); com a feature desligada, vem sempre `[]`, nunca ausente. `message` e
`exceptionMessage` passam pelo mesmo `ErrorMessageSanitizer` já usado em `errorMessage`.

`isErrorOrigin` é `true` no passo onde a exceção nasceu, e também no passo do endpoint ou do controller que respondeu
um 5xx sem exceção. Desde a `0.9.0`, um passo que embrulha a exceção de um passo de baixo não é origem (D-445).
Se o passo de baixo terminou `Cancelled`, porque o cliente desistiu, a origem é o passo que lançou a exceção nova. Uma trace
pode ter mais de uma origem: uma falha tratada seguida de outra, ou duas em paralelo. A faixa "Origem do erro" do painel
mostra só a da falha que derrubou a requisição.

Um passo de comando do SqlClient que ainda está aberto quando a requisição termina, como o de um comando disparado sem `await`,
fecha `Error` com `isErrorOrigin` falso, e o erro fica nele: não pinta o endpoint (D-467, #807). O `errorMessage` dele é "NetApiFlow:
the SQL command did not report its end before the request finished." Se a requisição falhou com uma exceção, o passo fecha com ela,
como os outros passos que o middleware fecha. Se o cliente desistiu, fica `Cancelled`.

Campos de nível superior = `FlowTrace` (seção 1), mais `spans: FlowSpan[]` na ordem de
`Sequence`. `404` se o `traceId` não existir em nenhum dos dois.

### GET `/traces/{traceId}/spans/{spanId}`

Span com ancestrais, filhos e comparação com a mediana normal daquela operação
(`ComponentStat.MedianDurationMicros` para o par `Component`/`Operation` do span).

Resposta `200`:

```json
{
  "span": { "...": "forma de FlowSpan, igual à lista de spans acima" },
  "ancestors": [
    { "spanId": "...", "component": "OrdersController", "operation": "GetOrder" }
  ],
  "children": [
    { "spanId": "...", "component": "OrderRepository", "operation": "FindAsync" }
  ],
  "medianDurationMicros": 15200,
  "deltaFromMedianMicros": 2377
}
```

`ancestors` vem ordenado da raiz para o pai direto (exclui o próprio span). `children` é só um
nível (filhos diretos, não a árvore inteira: a árvore completa já está em `/traces/{traceId}`).
`medianDurationMicros` e `deltaFromMedianMicros` vêm `null` se não houver histórico suficiente
no `ITraceStore` para aquele componente/operação. Desde a `0.9.0`, vêm `null` também quando o storage
falha ou passa de 2 segundos para dar a mediana, e o passo que está em memória abre assim mesmo
(D-440). Nada na resposta diz qual dos motivos foi. `404` se o `traceId` ou o `spanId` não
existirem.

### GET `/blueprint`

Spans da última execução bem-sucedida do endpoint, usados pelo frontend para inferir etapas
"não executadas" (seção 7.2 do prompt).

Query string: `method` (obrigatório), `route` (obrigatório, route template exato, normalizado
antes de comparar, D-124), `before` (opcional, data e hora em ISO 8601, normalmente o `startedAt`
da trace que o painel desenha).

Com `before`, a resposta é a última execução bem-sucedida que começou **estritamente antes** dele,
então uma trace nunca é o blueprint dela mesma e uma execução posterior não muda o desenho de uma
anterior. Sem `before`, a mais recente, como antes. O membro `GetLastSuccessfulAsync(method,
routeKey, before, cancellationToken)` do `ITraceStore` é de interface com implementação padrão,
para um storage de um release anterior continuar carregando (D-246, D-248). O `before` do store é
UTC.

Resposta `200`, mesma forma de `/traces/{traceId}` (trace + spans). `204` sem corpo se não
houver execução bem-sucedida anterior daquele método/rota (e, com `before`, anterior a ele).
`400` se faltar `method` ou `route`, ou se `before` não for uma data e hora válidas.

### GET `/endpoints`

Endpoints da própria API hospedeira, via `EndpointDataSource`. O documento OpenAPI não é lido. Ficam de fora os endpoints sem método HTTP, os que estão sob o caminho do painel,
o `OpenApiDocumentPath`, o que o `ExcludePaths` e o `IncludePaths` tiram e, a partir da `0.9.0`, todo endpoint com
`WithoutNetApiFlowTracking()`, o que inclui os do MCP montado em qualquer caminho.

Resposta `200`:

```json
[
  { "method": "GET", "routeTemplate": "/api/orders/{id}", "displayName": "HTTP: GET /api/orders/{id}" }
]
```

`displayName` é o `DisplayName` que o ASP.NET Core dá ao endpoint. Lista ordenada por `routeTemplate`, depois `method`.

### GET `/metrics`

Totais da janela de tempo pedida, sobre o `ITraceStore`.

Query string: `from`, `to` (ambos opcionais, forma de `StatsQuery`).

Resposta `200`:

```json
{
  "totalTraces": 1842,
  "errorCount": 63,
  "cancelledCount": 4,
  "errorRate": 0.034,
  "averageDurationMicros": 21500,
  "p95DurationMicros": 88200,
  "maxDurationMicros": 412000
}
```

`cancelledCount` (`0.8.0`) é `null` quando o storage não informa quantas foram canceladas, e `0` quando não há nenhuma.

`errorCount` é a contagem bruta (D-30): `TraceStats.ErrorCount` já existe em `ITraceStore` desde a
tarefa 3.2 (D-18), a API só não o repassava no payload, obrigando quem consome `/metrics` a
reconstruir um inteiro a partir de `errorRate` por arredondamento. `errorRate` continua no payload
(`ErrorCount / TotalTraces`, fração, `0.034` = 3,4%, não percentual), para quem só precisa da taxa
não quebrar. Campos `*DurationMicros` vêm `0` quando `totalTraces` é `0` (nunca `null`, para o
frontend não precisar tratar ausência).

### GET `/metrics/components`

Estatísticas por componente e operação, forma de `ComponentStat[]` (`src/NetApiFlow/ComponentStat.cs`).

Query string: `from`, `to` (opcionais, forma de `StatsQuery`).

Resposta `200`:

```json
[
  {
    "component": "OrderRepository",
    "operation": "FindAsync",
    "executionCount": 412,
    "errorCount": 3,
    "medianDurationMicros": 1200,
    "averageDurationMicros": 1450,
    "p95DurationMicros": 3100,
    "maxDurationMicros": 9800
  }
]
```

Ordenado por `executionCount` decrescente.

### GET `/metrics/routes`

Acrescentada na Fase 14 (D-81), base da visão agregada estilo Pulse (D-60). Estatísticas por
rota da própria API hospedeira, forma de `RouteStat[]`.

Query string: `from`, `to` (opcionais, forma de `StatsQuery`, mesmo contrato de `/metrics/components`).

Resposta `200`:

```json
[
  {
    "method": "GET",
    "routeTemplate": "/api/orders/{id}",
    "executionCount": 612,
    "errorCount": 9,
    "medianDurationMicros": 18200,
    "averageDurationMicros": 21500,
    "p95DurationMicros": 88200,
    "maxDurationMicros": 412000
  }
]
```

Ordenado por `executionCount` decrescente, mesma convenção de `/metrics/components`. "Rotas mais
lentas" e "top erros" são ordenações diferentes do mesmo payload, feitas pelo frontend, não dois
endpoints separados. "Rotas mortas" (rota sem nenhuma execução na janela) não é campo deste
payload: o frontend cruza esta lista com `GET /endpoints`, que já lista toda rota rastreável da
API hospedeira independente de ter sido executada ou não.

### GET `/architecture`

Acrescentada na Fase 16 (D-83), base do mapa de arquitetura vivo (D-60 item E). Mapa estático de
uma rota, forma de `ArchitectureMap`.

Query string: `method` (obrigatório), `route` (obrigatório, route template exato, normalizado
antes de comparar como todo `route` desta API, D-124, mesma convenção de `/blueprint`), `from`/`to`
(opcionais, forma de `StatsQuery`).

Resposta `200`:

```json
{
  "totalExecutions": 412,
  "nodes": [
    { "component": "OrdersController", "operation": "GetOrder", "type": "Controller", "executionCount": 412 },
    { "component": "OrderService", "operation": "FindAsync", "type": "Service", "executionCount": 412 },
    { "component": "OrderCache", "operation": "TryGetAsync", "type": "Custom", "executionCount": 58 },
    { "component": "OrderRepository", "operation": "FindAsync", "type": "Repository", "executionCount": 354 }
  ],
  "edges": [
    { "fromComponent": "OrdersController", "fromOperation": "GetOrder", "toComponent": "OrderService", "toOperation": "FindAsync", "callCount": 412 },
    { "fromComponent": "OrderService", "fromOperation": "FindAsync", "toComponent": "OrderCache", "toOperation": "TryGetAsync", "callCount": 58 },
    { "fromComponent": "OrderService", "fromOperation": "FindAsync", "toComponent": "OrderRepository", "toOperation": "FindAsync", "callCount": 354 }
  ]
}
```

`400` se faltar `method` ou `route`, mesma régua de `/blueprint`. Nunca `404`/`204`: rota sem
nenhuma execução na janela devolve `200` com `totalExecutions: 0` e as duas listas vazias, mesma
convenção de `/metrics`. A percentagem de ocorrência de cada nó/aresta (`executionCount`/
`callCount` dividido por `totalExecutions`) é calculada pelo frontend, não pela API, mesmo
tratamento de `errorRate` em `/metrics`.

### DELETE `/traces`

Limpa todas as traces do `ITraceStore`, as em andamento e as recém-concluídas que estão em memória. Os marcos de deploy ficam. Só em
`IHostEnvironment.IsDevelopment()`, ou com `RequireAuthorization`/`IFlowAccessFilter`
configurado (ADR-0006). Com a `DashboardWritePolicy`, quem não a cumpre recebe `403` com `problem+json`. `204` sem corpo em caso de sucesso. `404` fora de Development sem
autorização configurada (mesma regra do resto do dashboard, risco R-09).

### GET `/stream`

Server-Sent Events, contrato completo na seção 2 deste arquivo.

### GET `/config`

Acrescentada na Fase 4 (D-24): expõe ao frontend valores de `NetApiFlowOptions` que afetam
apresentação. Sem query string, sem corpo.

```json
{
  "slowThresholdMicros": 250000,
  "version": "0.1.0",
  "tailSamplingEnabled": false,
  "successSampleRate": 0.1,
  "openApiDocumentPath": "/openapi/v1.json",
  "hostPathBase": "",
  "writeAllowed": true
}
```

`writeAllowed` (`0.8.0`) diz se quem fez esta requisição pode usar as duas rotas que escrevem. É calculado a cada requisição. É
`true` sem a `DashboardWritePolicy`, e também com um `IFlowAccessFilter` registrado, que decide sozinho. O painel esconde os dois botões do
Histórico quando é `false`.

`version` (D-33) é lido de `AssemblyInformationalVersionAttribute` do assembly `NetApiFlow`, o
mesmo valor de `<Version>` em `Directory.Build.props`. Usado pela sidebar do dashboard (tarefa
7.0c, item 4).

`tailSamplingEnabled`/`successSampleRate` (Fase 15, D-82) espelham
`NetApiFlowOptions.TailSampling`, para o dashboard avisar quando o histórico persistido não é
100% do tráfego real.

`openApiDocumentPath` (Fase 29, D-111) espelha `NetApiFlowOptions.OpenApiDocumentPath` (padrão
`/openapi/v1.json`), o caminho raiz-relativo de onde o host serve o próprio documento OpenAPI.
O painel "Testar um endpoint" lê daqui em vez de assumir o caminho padrão do `MapOpenApi()`,
porque a maioria dos projetos .NET existentes serve OpenAPI por Swashbuckle, em outro caminho.

`hostPathBase` (Fase 37, item 1 do roadmap de valor) é `HttpContext.Request.PathBase` lido no
momento da própria chamada a `/config`, string vazia quando o host não usa `PathBase` nenhum.
Existe porque `<base href>` do dashboard combina `{PathBase}{DashboardPath}`, e o painel "Testar
um endpoint" monta a URL do endpoint do usuário a partir da raiz real do host
(`{origin}{PathBase}{caminho do OpenAPI}`), nunca a partir do `<base href>` combinado, porque o
caminho do OpenAPI do usuário já é relativo à raiz do próprio host, não ao caminho onde o
dashboard foi montado.

### POST `/deploys`

Acrescentada na Fase 28 (D-60): cria um marco de deploy. Corpo `{ "label": string }`, `400` sem
`label` (vazio ou só espaço). `timestamp` sempre `DateTime.UtcNow` gerado no servidor, nunca
recebido do cliente, para um relógio de cliente divergente não contaminar a posição do marco na
timeline. `201` com o `DeployAnnotation` criado no corpo. Um corpo que não é JSON responde `415`, e um JSON inválido, `400`. A
`DashboardWritePolicy` vale aqui como no `DELETE /traces`.

### POST `/session`

Só existe com o `AddNetApiFlowDashboardCookie()` (`0.8.0`, ADR-0031). Troca um bearer válido, no cabeçalho `Authorization`, por um
cookie, e responde `204` com o `Set-Cookie`. O nome dele é `__Secure-NetApiFlow.Dashboard`. É `HttpOnly`, `Secure` e
`SameSite=Strict`, vale só no caminho do painel e não se renova. Expira no menor entre o `MaxLifetime` e o `exp` do token. Sem o
bearer no cabeçalho, `400`. Com um token que não foi aceito ou já venceu, `401`. Com a troca ligada, a página do painel abre sem
credencial, e a API continua pedindo.

### GET `/deploys`

`from`/`to` obrigatórios na query string (`400` se faltar um), janela de busca por
`DeployAnnotation.Timestamp`, inclusive dos dois lados. Usado por `/history` para popular os
marcos intercalados com as execuções.

### O storage sem tabelas: `503`

Acrescentado na Tarefa 75.2 (o item 40 do roadmap, "o painel mostrar o erro de schema ausente"), pela #589, squash
`e9b01c1`. Com o PostgreSQL ou o SQL Server sem as tabelas, como com `AutoCreateSchema = false` e sem o `schema.sql`
aplicado, a rota que consulta o storage responde `503` com `application/problem+json`. Os campos que o NetApiFlow fixa
são estes:

```json
{
  "type": "urn:netapiflow:problem:storage-schema-missing",
  "title": "The trace storage has no tables",
  "status": 503,
  "detail": "The trace storage has no tables yet. Turn on AutoCreateSchema, or run the schema script of the storage, as the README of the storage explains."
}
```

- **O `type` é o contrato.** Um cliente reconhece o caso pelo `type`, e não pelo `503` sozinho. O painel faz assim.
- **Quais rotas.** As que leem o `ITraceStore` (`GET /traces`, `GET /traces/{traceId}`, `GET /traces/{traceId}/spans/{spanId}`,
  `GET /blueprint`, `GET /metrics`, `GET /metrics/components`, `GET /metrics/routes` e `GET /architecture`) e as duas de
  deploy (`POST /deploys` e `GET /deploys`), e o `DELETE /traces`, que limpa as traces pela retenção (#595, `21c48e2`).
  O filtro é do grupo `/flow/api`, mas só uma consulta ao storage o dispara: o `GET /traces/live`, o `GET /endpoints`,
  o `GET /config` e o `GET /stream` não mudam.
- **A gravação e a retenção.** A gravação das traces não passa pela tradução: quem grava é o `PersistenceWriter`, em
  segundo plano, e ele loga a falha. A retenção passa desde a #595, e o serviço de retenção registra a falha a cada ciclo,
  com um aviso, e continua rodando.
- **O OpenAPI do app.** O documento OpenAPI do app do usuário não muda, porque o grupo segue fora da descrição.
- **Como se detecta.** Um decorator interno, compilado dentro de cada pacote de storage, traduz o `42P01` do
  PostgreSQL (`undefined_table`) e o `208` do SQL Server (`Invalid object name`) para a `TraceStoreSchemaMissingException`. Ela é
  pública desde a `0.8.0`, e um storage de terceiro que a lança ganha o mesmo `503`.
- **O passo de uma trace em memória.** Desde a `0.9.0`, `GET /traces/{traceId}/spans/{spanId}` responde `200` sem as tabelas quando a
  trace ainda está em memória, só que sem a mediana (82.2).
- **Sem estado.** Cada consulta decide de novo. Depois de aplicar o `schema.sql`, a mesma rota responde `200`, sem reiniciar
  o host.
- **A autorização vem antes.** O filtro do `503` roda depois do controle de acesso do painel, então o `404` e o `403` do fim
  desta seção continuam valendo antes dele.
- **O MCP.** O `get_trace`, o `list_recent_traces` e o `get_component_stats` devolvem como erro da ferramenta a mesma frase
  do `detail`, e não mais o erro genérico. O MCP não tem `InternalsVisibleTo` do núcleo e reconhece o caso pela chave
  `netapiflow.schema-missing` no `Exception.Data`.
- **O painel.** Um interceptor HTTP reconhece o `503` com esse `type` e mostra um alerta (`role="alert"`) no alto da tela, nos
  dois idiomas, com a instrução. O alerta some quando a mesma rota volta a responder.

---

Autorização vale para as quinze rotas de sempre e para a `/session`, sem exceção (ADR-0006): fora de
`IHostEnvironment.IsDevelopment()`, sem `RequireAuthorization` nem
`IFlowAccessFilter` configurado, toda rota responde `404`. Com um dos dois
configurado e o usuário sem a claim exigida, `403` (risco R-09, mitigação na Fase 5). Sem credencial, a política do app responde
antes, com `401` ou o redirecionamento do esquema dela.

**O `Host` e a `Origin` vêm antes da autorização do NetApiFlow,** no painel e no MCP, e a recusa é um `403` em texto. O `Host` só se
confere em `Development`: vale um nome de loopback ou um declarado em `AllowedHosts`, e o `*` não conta. A `Origin`, quando vem, tem de
bater com o `Host` em todo ambiente.

---

## 4. A folha da API da `0.8.0`

**É registro do que se decidiu para a `0.8.0`, e não o estado de hoje.** Três coisas mudaram na `0.9.0`: os nomes antigos do 32 saíram, o painel
ganhou os dois botões que o 41 dizia não ter (84.0), e o `sql` saiu do export OTLP.

Decidida na Fase 78 (D-381 a D-387), e lida inteira pela auditoria em 19/12/2026, contra os sete relatórios da Executora na PR #645. As Fases 79 e 80 implementam cada linha, e uma linha nova do `PublicAPI` que não esteja aqui é motivo para parar e relatar. Cada membro novo, renomeado, depreciado ou removido segue o ADR-0029: o nome novo entra ao lado, o antigo ganha `[Obsolete]` com mensagem que cita o substituto e a `0.9.0`, e sai na `0.9.0`.

| Tarefa | Itens | Membro ou contrato | Caminho do ADR-0029 | Linha do `PublicAPI.Unshipped.txt` | Estado |
|---|---|---|---|---|---|
| 78.0 | 32 | `NetApiFlowOptions.IncludedPaths` e `ExcludedPaths`, propriedades novas de leitura, com a mesma palavra do método `IncludePaths` e da chave `NetApiFlow:IncludePaths`. As antigas `IncludePatterns` e `ExcludePatterns` ganham `[Obsolete("Use IncludedPaths. It is removed in 0.9.0.")]` (e o par com `ExcludedPaths`) e devolvem a mesma lista. Nenhuma chave de configuração muda | Membro novo | `+NetApiFlow.NetApiFlowOptions.IncludedPaths.get -> System.Collections.Generic.IReadOnlyList<string!>!` e a de `ExcludedPaths`. As duas antigas saem como `*REMOVED*` na `0.9.0`. **Feito na #731 (D-436):** quem lê os nomes antigos não compila mais | Decidido em 19/12/2026 |
| 78.0 | 32 | `RetentionOptions` e `RetentionPolicy` ficam: uma é a opção ligada à configuração, a outra é o valor que o `ITraceStore.ApplyRetentionAsync` recebe. Só o resumo XML do `RetentionOptions` deixa de dizer "Retention policy" | Nenhum | 0 | Decidido em 19/12/2026 |
| 78.0 | 32 | As 14 datas da API pública continuam `DateTime`, e nenhuma é `DateTimeOffset`. O contrato é UTC. Desde a #807 (item 166 da Fase 85), os três storages do NetApiFlow tratam o `Kind` do mesmo jeito, nas consultas e na anotação de deploy: `Local` é convertido para UTC, e `Unspecified` é lido como UTC. Nenhum recusa a data. O resumo XML do `ITraceStore` e do `IDeployAnnotationStore` diz isso | Nenhum. Trocar o tipo com o mesmo nome não tem caminho, e dois dos pontos são parâmetros do `ITraceStore` e do `IDeployAnnotationStore`, que terceiros implementam | 0 | Decidido em 19/12/2026 |
| 78.0 | 32 | Os namespaces, as classes de extensão, os tipos de opção e o parâmetro `until` do `IDeployAnnotationStore.QueryAsync` ficam. Os dois `using` do painel e do MCP são o desenho, não um defeito | Nenhum. Mover ou renomear uma classe de extensão dá `CS0121` a quem importa os dois `using`, e nem o `[Obsolete]` nem o `OverloadResolutionPriority` desempatam (provado no relatório) | 0 | Decidido em 19/12/2026 |
| 78.0 | 42 | O atributo do OTLP. O SqlClient e o EF Core gravam, além da tag `sql`, a tag `db.query.text` na `Activity` do passo, e a cópia das tags para o `FlowSpan` ignora o `db.query.text` quando o `sql` existe. O OTLP exporta os dois na `0.8.0` e só o `db.query.text` na `0.9.0`. O `FlowSpan`, o REST, o SSE, o MCP e os storages continuam com `sql` nas duas versões. **A parte da `0.9.0` entrou com a #726 (D-435)** | Contrato de borda. Entra em `### Added` e em `### Deprecated` do `CHANGELOG.md` da `0.8.0` | 0 | Decidido em 19/12/2026 |
| 78.0 | 33 | O `FlowMetrics` deixa de ser estático: `internal sealed`, criado pelo `IMeterFactory` do host, registrado como singleton e recebido pelas quatro classes que o usam. São sete contadores, e o nome do `Meter` continua `NetApiFlow`. O `AddNetApiFlow` chama `AddMetrics()` | Nenhum, é interno | 0 | Decidido em 19/12/2026 |
| 78.1 | 57 | `TraceStoreSchemaMissingException` passa a ser pública no núcleo. O painel a captura para o 503 do `schema.sql`, e um storage de terceiro pode lançá-la para ganhar o mesmo 503. Os cinco tipos internos que os storages usam (`IntervalLogLimiter`, `PersistenceRetryInterval`, `RouteTemplateNormalizer`, `SchemaMissingTraceStore` e `SchemaMissingDeployAnnotationStore`) ficam `internal` dentro de cada storage. Os storages não usam a exceção diretamente: quem a lança são os dois decoradores, e as duas concessões dos storages saem do `AssemblyInfo.cs` do núcleo. Na Fase 80, o nome `MessageForTheUser` passa pelo crivo de nome da 78.0, porque vira API pública | Tipo novo (a exceção). Os outros, nenhum | `+NetApiFlow.TraceStoreSchemaMissingException` e os membros que o analisador listar. Ela sai do namespace interno `NetApiFlow.Storage` para o `NetApiFlow`, ao lado do `ITraceStore`, para a API pública não ganhar um quarto namespace | Decidido em 19/12/2026 (ADR-0030) |
| 78.1 | 58 | O painel mantém a concessão do núcleo, e o `DELETE /traces` mantém o contrato. O item 58 sai da `0.8.0`, por decisão do dono (ADR-0030) | Nenhum | 0 | Decidido em 19/12/2026 |
| 78.2 | 41 | O papel só leitura: `NetApiFlowOptions.DashboardWritePolicy` (`string?`, padrão `null`, a mesma política da leitura, como hoje), com a chave `NetApiFlow:DashboardWritePolicy`. Com um nome, as duas rotas que escrevem (`DELETE /flow/api/traces` e `POST /flow/api/deploys`) avaliam também essa política pelo `IAuthorizationService` e respondem 403 com `problem+json` se ela falhar. Com o `IFlowAccessFilter` registrado, o filtro continua decidindo sozinho (ADR-0015). O `GET /flow/api/config` ganha o campo `writeAllowed`, calculado por requisição. O painel não tem tela que escreva, e o campo fica como contrato para um botão futuro (item 98 do roadmap) e para quem chama a API REST (D-417). O MCP não tem tool que escreva e não muda | Membro novo, e contrato de borda (o campo do `/config`). Consumidores: a demo estática, com o campo nos `demo-fixtures` (D-251). Nenhuma tela do painel muda (D-417) | `+NetApiFlow.NetApiFlowOptions.DashboardWritePolicy.get -> string?` e o `.set` | Decidido em 19/12/2026 |
| 78.2 | 31 | Os dois portões, do painel e do MCP, passam a um arquivo-fonte só, `internal`, compilado nos dois pacotes por `<Compile Include="..." Link="..." />`: o `RequestOriginGuard` recebe o sujeito da mensagem como argumento, o `SecurityHeaders` básico e a sequência do portão, com dois ganchos (a recusa 404 do `CannotTellTheEndpoint` e o `MarkCurrent` do MCP). A política de CSP do documento fica só no painel. Nada muda na ordem das verificações nem nos textos de recusa, e a tabela única de testes (D-234) continua. A checagem do 41 mora nesse arquivo. Sem concessão nova ao MCP (regra do ADR-0030) | Nenhum | 0 | Decidido em 19/12/2026. Substitui a parte (1) da D-234 |
| 78.2 | 23 | O painel num app só com JWT: um cookie curto, trocado uma vez pelo bearer, desligado por padrão (ADR-0031). O token vai no cabeçalho `Authorization` de um `POST` a uma rota de troca do painel, validado pelo `JwtBearer` do app e nunca guardado. O cookie é `HttpOnly`, `Secure`, `SameSite=Strict`, no caminho do painel, e expira no menor entre a duração configurada e o `exp` do JWT, sem renovação. Só as rotas do painel aceitam o esquema, de forma explícita. Com a troca ligada, a casca do painel responde sem credencial. A frase do README sobre o `.RequireAuthorization("YourPolicy")` muda em qualquer caso | Membro novo no `NetApiFlow.Dashboard`, e contrato de borda (a rota de troca). Consumidores: o painel, o README e a demo estática, que não liga a troca | Cerca de oito no `NetApiFlow.Dashboard`: um método sobre o `AuthenticationBuilder`, uma classe de opções com a duração máxima e a constante do nome do esquema. Nomes finais na Fase 80, pelo crivo da 78.0. Nenhuma no núcleo | Decidido em 19/12/2026 (ADR-0031) |
| 78.3 | 34 | Oito propriedades `int` novas no `LimitsOptions`, com o padrão de hoje: `MaxActiveTraces` (500), `MaxRecentlyCompletedTraces` (500), `PersistenceQueueCapacity` (1000), `EventQueueCapacity` (5000), `MaxErrorMessageLength` (300, de 1 a 300, só encurta; o teto de 16384 caiu na D-407), `MaxSseClients` (50), `SseReplayBufferCapacity` (1000) e `SseClientQueueCapacity` (5000). Chave `NetApiFlow:Limits:<Nome>`. Validação na partida, no formato das quatro de hoje. O `MaxActiveTraces` vira um campo copiado no construtor do recorder, sem ler `IOptions` no caminho quente. A Fase 80 prova, com um teste de host, que o binder preenche o `Limits`, que é só de leitura | Membro novo | 16: o `get` e o `set` de cada uma, no núcleo | Decidido em 19/12/2026 |
| 78.3 | 34 | As métricas dos limites, aditivas: `netapiflow.persistence.dropped` (a fila de persistência cheia), `netapiflow.sse.clients.refused` (o 503 do cliente SSE além do limite) e `netapiflow.sse.events.dropped` (o evento que sai da fila de um cliente SSE). O `netapiflow.persistence.failures` continua contando também a fila cheia na `0.8.0`, para não quebrar quem alerta nele, e deixa de contá-la na `0.9.0`. **Feito na #730 (D-436):** a fila cheia só soma no `persistence.dropped`. A saída do buffer de recentes, o replay do SSE e os truncamentos não ganham contador: são rotação ou sanitização, não perda. A Fase 80 confere se o `false` do `TryReserveTrace` é contado | Contrato de borda (o que o app exporta). `### Added` para os três contadores e `### Deprecated` para a parte do `failures`, no `CHANGELOG.md`. Consumidor: o README, na lista de métricas | 0 | Decidido em 19/12/2026 |
| 78.3 | 36 | O `PostgreSqlStorageOptions` e o `SqlServerStorageOptions` passam a ser ligados ao `IOptions<T>` (`AddOptions<T>().Configure(configure)`), sem assinatura nova: o `TablePrefix` e o `AutoCreateSchema` vêm também de `services.Configure<T>` e da seção `NetApiFlow:Storage:PostgreSql` (e `:SqlServer`), e a validação do prefixo passa para a partida. Isso também faz duas chamadas do `Add*` valerem sobre um objeto só (D-276), com teste. A cadeia de conexão não entra nas opções. No PostgreSQL, duas sobrecargas novas: `(IServiceCollection, NpgsqlDataSource, Action<PostgreSqlStorageOptions>?)`, que divide o pool do app e não descarta o data source, e `(IServiceCollection, Action<PostgreSqlStorageOptions>?)`, que resolve o `NpgsqlDataSource` do DI e falha com mensagem acionável se não houver. Um `null` literal no lugar da cadeia de conexão passa a dar `CS0121` quando outro argumento vem depois dele, uma quebra só de código-fonte para quem já recebia `ArgumentNullException`. O `null` sozinho compila e quer dizer sem configure (medido em 29/12/2026, D-458) | Membro novo | 2, no `NetApiFlow.Storage.PostgreSql`. Nenhuma no SQL Server | Decidido em 19/12/2026 |
| 78.3 | 59 | Os satélites conferem, na partida do host, o `AssemblyInformationalVersion` do núcleo (antes do `+`) com o deles, por igualdade ordinal, e avisam uma vez com `LogLevel.Warning` e `EventId` fixo, com o texto do relatório. Um arquivo-fonte ligado, `internal`, registrado dentro dos pontos de entrada que já existem: o painel, o MCP, os dois storages, o EF Core, o MediatR e o `AddNetApiFlowOtlpExport`. Ficam de fora o `AddNetApiFlowSource`, que só recebe o `TracerProviderBuilder`, e o `NetApiFlow.Testing`, que não tem ponto de entrada de `IServiceCollection`. Limite: um `MissingMethodException` durante o registro estoura antes do aviso | Nenhum | 0 | Decidido em 19/12/2026 |
| 78.4 | 37 | O `detail` em todas as respostas de erro do REST do painel, com os textos do relatório: os 400 de validação, os 400 de binding (os seis parâmetros de consulta passam a receber `string?` e a converter à mão, provado por teste de host em `Production`), o 415 e os três 400 separados do `POST /deploys`, os 404 de trace e de span (dois textos) e o 503 do stream, que cita `Limits.MaxSseClients`. Os `type` e os `status` de hoje ficam. Um caminho inexistente sob `/flow/api/` passa de 200 com o `index.html` para 404, e a Fase 80 confere que nenhuma tela do painel começa com `api/`. `### Changed` no `CHANGELOG.md`. Nada no `expected-differences.json`, porque o `comparison` não observa corpo de erro | Contrato de borda (a API REST) | 0 | Decidido em 19/12/2026 |
| 78.4 | 38 | No MCP, o `status` do `list_recent_traces` ganha `enum` com os cinco nomes, e a descrição os lista. O servidor continua aceitando outra caixa. O texto numérico (`"1"`), o número sem nome (`"99"`) e a lista (`"Success,Error"`) passam a dar erro com a lista dos valores, em vez de filtrar ou voltar vazio em silêncio. O `limit` ganha `minimum` 1 e `maximum` 200 no schema. A descrição de `method` e `route` diz o que se mediu sobre a caixa e a barra final. O `traceId`, o `from`, o `to` e o `found: false` do `get_trace` não mudam. A Fase 80 prova o schema com o cliente oficial, nas três revisões do protocolo e nos dois TFMs (D-282). `### Changed`, com a linha da quebra do texto numérico | Contrato de borda (o MCP). Consumidores: os testes do MCP, o README da seção MCP | 0 | Decidido em 19/12/2026 |
| 78.4 | 76 | A opção C: um membro público por storage devolve o script do schema já com o `TablePrefix` validado, a partir de um recurso embutido. O desenho preferido é um método de instância no `PostgreSqlStorageOptions` e no `SqlServerStorageOptions`, que lê o próprio `TablePrefix`, sem tipo novo. O recurso embutido é o próprio `schema.sql` do repositório, e o inicializador passa a ler o mesmo recurso, para o DDL existir uma vez só por storage. Se o inicializador tiver passos que o script não tem, um teste prova a equivalência no lugar da unificação. O cenário `schema-script` do `real-package` passa a rodar o que o membro devolve. A frase do 503 deixa de dizer que o arquivo está no pacote: manda ligar o `AutoCreateSchema` ou rodar o script do storage, como o README dele explica, sem citar o membro de um storage, porque a constante é do núcleo. O defeito da frase, publicado desde a `0.7.0`, entra na Fase 80 com a linha no `guards.json`, e o `StorageSchemaMissingMcpTests` muda junto. O texto final passa pelo crivo da 78.0 antes de a constante virar pública (item 57) | Membro novo, e a frase do 503 é contrato de borda. `### Added` e `### Fixed` | 1 por storage, 2 no total. Nome final na Fase 80 | Decidido em 19/12/2026 |
| 78.5 | 88 | O `TraceStats` ganha `int? CancelledCount { get; init; }`, sem `required`, com `null` para "o storage não informa" e `0` para "informa, e não há nenhuma". Os três storages o preenchem com a lista de status que já leem, sem consulta nem coluna nova. O `GET /flow/api/metrics` ganha `cancelledCount` (`int` ou `null`), e o `errorRate` não muda. O cartão "Bem-sucedidas" mostra `total - erros - canceladas`. Com `null`, mostra o número de hoje marcado, com a dica de que pode incluir canceladas porque o storage não informa a contagem (a forma I), nos dois idiomas. Sem consulta extra ao `GET /traces`. A Fase 80 prova que um storage compilado contra a `0.7` continua carregando e devolvendo as estatísticas, e traz a linha no `guards.json` (D-266) | Membro novo, e contrato de borda (a resposta do `/metrics`). `### Fixed` no `CHANGELOG.md`. Consumidores: o painel, a demo (a fixture `api/metrics` regravada, D-251) e o app do usuário com storage próprio. MCP e `expected-differences.json` não afetados | 2 no núcleo | Decidido em 19/12/2026 |
| 78.6 | 89 | O painel explica o trace lento com o `GET /metrics/components` que já lê, sem requisição nova e sem campo novo no REST nem no MCP. Uma etapa "fugiu do tempo de sempre" quando a duração é `>=` o `p95` do componente e operação, `>=` três vezes a mediana, e passa da mediana por 5 ms ou mais, com 10 execuções ou mais na estatística. Entre as marcadas, o painel aponta a de maior tempo próprio (a duração menos a soma das filhas, com o negativo das filhas paralelas tratado como zero), e não a de maior excesso, que aponta sempre o pai. Sem histórico, ou sem nenhuma marcada, o painel diz isso e cita a etapa de maior tempo próprio. Com o tail sampling ligado (`GET /config`), a explicação aparece com a ressalva de que o tempo de sempre vem de uma amostra. Os números são constantes do painel, não opções: vêm de um sample e de uma demo pequenos e se revisam com dado real | Nenhum na API. Consumidores: o painel (gate do front e o detector do `design-quality.md`) e a demo, regravada com 10 execuções ou mais por rota e aberta construída (D-251) | 0 | Decidido em 19/12/2026 |
