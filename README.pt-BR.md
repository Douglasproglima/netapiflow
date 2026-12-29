# NetApiFlow

Veja, ao vivo, o caminho que cada requisição HTTP percorre dentro da sua própria API ASP.NET Core: Controller/Endpoint, Handler, Services, Repositories, SQL. Com duração de cada etapa, onde ela falhou, o que ficou lento e o que nunca chegou a rodar.

[![NuGet](https://img.shields.io/nuget/v/NetApiFlow.svg)](https://www.nuget.org/packages/NetApiFlow)
[![CI](https://github.com/Douglasproglima/netapiflow/actions/workflows/ci.yml/badge.svg)](https://github.com/Douglasproglima/netapiflow/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 8 | .NET 10](https://img.shields.io/badge/.NET-8%20%7C%2010-512BD4)](https://dotnet.microsoft.com/)

🇺🇸 [Read in English](README.md)

![O grafo de fluxo acendendo ao vivo durante uma requisição](docs/images/flow-demo.gif)

> O GIF acima foi gravado a partir de `samples/SampleApi.Controllers` com o dashboard montado.
> Veja [Início rápido](#início-rápido) para reproduzir você mesmo.

[Site](https://douglasproglima.github.io/netapiflow-site/) · [Demo ao vivo](https://douglasproglima.github.io/netapiflow-site/demo/)

## O que é, e o que não é

O NetApiFlow instrumenta o caminho de chamadas interno da sua própria API, não latência externa,
não métrica de infraestrutura, não tracing distribuído entre serviços. Ele responde "onde *esta*
requisição gastou tempo, dentro do *meu* código", para um único processo ASP.NET Core.

Ele **não é**:

- Um sistema de tracing distribuído (sem propagação de contexto entre serviços). O
  `ActivityListener` próprio do NetApiFlow convive bem com o SDK do OpenTelemetry, sem conflito
  (veja
  [`docs/adr/0002-activitysource-nativo-sem-otel-sdk.md`](docs/adr/0002-activitysource-nativo-sem-otel-sdk.md)),
  e o `NetApiFlow.OpenTelemetry` exporta seus traces para qualquer backend OTLP (veja
  [Exportação OTLP](#exportação-otlp)).
- Um APM (sem alerta, sem dashboard além do que ele mesmo entrega, sem armazenamento de métrica de
  longo prazo além do que você configurar via um pacote de storage).
- Um profiler (ele mede as etapas que você marca, não cada chamada de método do processo).

## Início rápido

Num projeto criado com `dotnet new webapi`:

```bash quickstart:packages
dotnet add package NetApiFlow
dotnet add package NetApiFlow.Dashboard
```

> **Atualize todos os pacotes NetApiFlow juntos.** Cada pacote pede o núcleo exatamente na sua própria
> versão. Se não combinarem, o NuGet avisa na hora do restore: `NU1605` (um erro) quando o núcleo é mais
> velho do que o pacote precisa, e `NU1608` (um aviso, que vale tratar como erro) quando é mais novo.
> Se o app subir com versões que não combinam, cada pacote fora de passo também registra um aviso,
> `CoreVersionDiffers`, que diz as duas versões.

Depois acrescente as linhas do NetApiFlow ao `Program.cs` que o modelo gerou. No .NET 10, `AddOpenApi()`
e `MapOpenApi()` são do próprio modelo, então mantenha as duas: o Executor do dashboard lista os seus
endpoints a partir do documento OpenAPI da sua aplicação, que é `/openapi/v1.json` a menos que você
defina `OpenApiDocumentPath`. A linha `/hello` representa os seus próprios endpoints. No .NET 8, leia a
nota logo abaixo do bloco.

```csharp quickstart:program
using NetApiFlow;
using NetApiFlow.Dashboard;
using NetApiFlow.Dashboard.Endpoints;
using NetApiFlow.Marking;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
builder.Services.AddNetApiFlow();
builder.Services.AddNetApiFlowDashboard();

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapNetApiFlowDashboard(); // montado em /flow por padrão

app.MapGet("/hello", () => "Hello");

app.Run();
```

**No .NET 8**, o modelo `dotnet new webapi` não tem `AddOpenApi()` nem `MapOpenApi()`. Ele usa o
Swashbuckle: `AddSwaggerGen()`, `UseSwagger()` e `UseSwaggerUI()`. Colar essas duas linhas dá `CS1061`.
Mantenha o que o modelo gerou, deixe as duas linhas de fora e aponte o Executor para o documento que o
Swashbuckle serve:

```csharp
builder.Services.AddNetApiFlow(options => options.OpenApiDocumentPath = "/swagger/v1/swagger.json");
```

Sem esse caminho, o Executor diz que não conseguiu carregar o documento OpenAPI e não lista nenhum
endpoint. Nada mais no Início rápido muda.

Chamar de novo `AddNetApiFlow(...)`, `AddNetApiFlowDashboard()`, `AddNetApiFlowMediatR()` ou
`AddNetApiFlowOtlpExport(...)` é seguro, por exemplo num método de extensão seu ou num teste. Nada é
registrado duas vezes, e as opções de cada chamada a `AddNetApiFlow(...)` e
`AddNetApiFlowOtlpExport(...)` valem, na ordem das chamadas.

Controllers MVC e endpoints de Minimal API viram uma etapa sozinhos, sem nada para marcar. Isso
inclui o modelo padrão `dotnet new webapi`. Um endpoint de Minimal API ganha uma etapa `Endpoint`
por requisição rastreada, do momento em que o roteamento o escolhe até o fim da requisição, então
a etapa também conta os middlewares que rodam no meio, como a autenticação. Isso vale também para um
handler com a assinatura de `RequestDelegate`, como `async (HttpContext context) => ...`, quando a rota é mapeada
com um método HTTP, como faz o `MapGet`. O mesmo handler em `app.Map(...)` não ganha a etapa. Os endpoints que o
próprio ASP.NET Core mapeia, como `MapFallbackToFile`, `MapHealthChecks` e os hubs do SignalR, não ganham a etapa
`Endpoint`. Uma requisição que não casa com nenhuma rota, um 404 ou um arquivo estático por exemplo, continua gravada e listada. Não tem
etapas, a não ser que algo que ela executa grave uma, como uma chamada de EF Core ou de `HttpClient` num middleware
terminal (veja a nota sobre `(unmatched)` mais adiante).

Para desligar a etapa automática, defina `CaptureMinimalApiEndpoints = false`. Um endpoint de
Minimal API então só vira etapa com `.WithNetApiFlowTracking()`, no endpoint ou num grupo inteiro
(`app.MapGroup("/api").WithNetApiFlowTracking()`). Marcar um endpoint com a opção ligada não faz
mal: ele nunca ganha duas etapas.

Para desenhar também as camadas abaixo do endpoint, acrescente estas linhas onde você registra os
seus próprios serviços, antes de `builder.Build()`. O `using NetApiFlow.Marking;` no topo do bloco
acima é para a última delas:

```csharp quickstart:registrations
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.TrackFlowByConvention();
```

Toda interface do seu código cuja implementação se chama `*Service`, `*Repository` ou `*Handler`
passa a ser uma etapa, com o tipo de componente correspondente. Chame depois dos registros: um
registro feito depois não é rastreado, e o host registra um aviso com o nome dele.
[Formas de marcar etapas](#formas-de-marcar-etapas) tem as outras maneiras.

Abra `http://localhost:<porta>/flow` e envie uma requisição para o endpoint. Veja
[Segurança do dashboard em produção](#segurança-do-dashboard-em-produção) antes de publicar isso
em qualquer lugar além da sua própria máquina.

## Formas de marcar etapas

O NetApiFlow precisa saber onde uma etapa termina e a próxima começa. Escolha a forma que couber
em cada camada. Elas se combinam livremente na mesma requisição. `AddFlowTracked`,
`DecorateFlowTracked` e `TrackFlowByConvention` ficam no namespace `NetApiFlow.Marking`, então o
`Program.cs` precisa de `using NetApiFlow.Marking;` no topo, ao lado do `using NetApiFlow;` que o
Início rápido já tem. O `using NetApiFlow;` cobre `.WithNetApiFlowTracking()` e `ComponentType`.

| Forma | O que faz | Quando usar |
|---|---|---|
| `.WithNetApiFlowTracking()` | Envolve um endpoint de Minimal API, ou todos os endpoints de um `MapGroup`, numa etapa `Endpoint` | Só com `CaptureMinimalApiEndpoints = false`. Fora isso todo endpoint de Minimal API já ganha a etapa, e os controllers MVC sempre ganham |
| `Flow.Step(...)` | Abre e fecha uma etapa manualmente em volta de um trecho de código | Qualquer código, sem depender de DI |
| `.WithoutNetApiFlowTracking()` | Tira um endpoint, um grupo, o `MapControllers()` ou o `MapHealthChecks()` do rastreamento | Um health check, uma rota de métricas, qualquer rota que nunca deve aparecer no histórico, também sob um `PathBase` |
| `AddFlowTracked<TInterface, TImpl>(...)` | Envolve toda chamada à implementação de uma interface numa etapa, via proxy dinâmico | Uma interface de repositório/serviço já registrada no DI |
| `TrackFlowByConvention()` | Envolve em etapas as interfaces `*Service`, `*Repository` e `*Handler` do seu código, cada uma com o seu tipo de componente | Um app em camadas: uma linha depois dos seus registros |
| `DecorateFlowTracked(predicate, ...)` | O mesmo de cima, aplicado em lote a todo registro que bater com um predicado | Muitas interfaces que seguem uma convenção de nome que você mesmo escolhe |
| `NetApiFlow.MediatR` | Um pipeline behavior que envolve todo `IRequest` tratado pelo MediatR. Registre com `builder.Services.AddNetApiFlowMediatR()` (namespace `NetApiFlow.MediatR`), ao lado do seu `AddMediatR(...)`. Sem essa chamada, nenhuma etapa do MediatR é gravada, e o app loga na partida uma linha em `Information` que diz a chamada | Projetos que já usam MediatR para comandos/queries |
| `NetApiFlow.EntityFrameworkCore` | Um `DbCommandInterceptor` que marca cada comando SQL como uma etapa `Database` | Projetos que usam EF Core |

Forma manual, usada explicitamente:

```csharp
using NetApiFlow;

public async Task<Order?> FindAsync(int id, CancellationToken cancellationToken)
{
    using var step = Flow.Step(nameof(OrderRepository), nameof(FindAsync), ComponentType.Repository);
    return await _dbContext.Orders.FindAsync([id], cancellationToken);
}
```

A classe `Flow` fica no namespace `NetApiFlow`, então o `using NetApiFlow;` basta, inclusive num
`Program.cs` de top-level statements. Se outra biblioteca que você importa também tiver um tipo
chamado `Flow`, escreva `NetApiFlow.Flow.Step(...)`, ou dê um alias a ela, como
`using Tracing = NetApiFlow.Flow;`, e chame `Tracing.Step(...)`.

Uma etapa manual não enxerga a exceção do bloco que ela envolve. Se o bloco lança e você nunca chama
`MarkError`, a etapa é gravada como `Success`, e só a etapa acima dela (o `Endpoint` ou o `Controller`)
fica marcada como falha. Para a própria etapa mostrar a falha, capture a exceção e chame
`step.MarkError(exception)` antes de relançá-la.

Na 0.6.0 esta classe passou de `NetApiFlow.NetApiFlow` para `Flow`, e o dashboard e o servidor MCP são
montados com `MapNetApiFlowDashboard` e `MapNetApiFlowMcp`, e não mais com `UseNetApiFlowDashboard` e
`UseNetApiFlowMcp`. Os nomes antigos deixaram de funcionar na 0.8.0. O CHANGELOG diz o que usar no lugar.

Forma automática, de `samples/SampleApi.Controllers/Program.cs`. `OrderService`/`OrderRepository`
não têm nenhum código do NetApiFlow. Toda chamada a eles é rastreada só por causa deste registro:

```csharp
builder.Services.AddFlowTracked<IOrderRepository, OrderRepository>(ComponentType.Repository);
builder.Services.AddFlowTracked<IOrderService, OrderService>(ComponentType.Service);
```

Uma linha cobre as camadas de sempre. Chame o `TrackFlowByConvention` depois dos seus registros:

```csharp
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.TrackFlowByConvention(); // depois dos registros acima
```

Ele rastreia `*Service` como `Service`, `*Repository` como `Repository` e `*Handler` como
`UseCase`, nas interfaces cuja implementação é um tipo do assembly de entrada da sua aplicação.
Nunca toca num tipo do framework, de um pacote de terceiros ou do NetApiFlow. Quando os
repositórios ficam noutro assembly, informe-o, ou um namespace:

```csharp
builder.Services.TrackFlowByConvention(options =>
{
    options.IncludeAssembly(typeof(OrderRepository).Assembly);
    options.IncludeNamespacePrefix("MyCompany.Orders");
});
```

Qualquer uma das duas chamadas troca o escopo padrão, o assembly de entrada. Debaixo do
`WebApplicationFactory` o assembly de entrada é o host de teste, então nomeie o seu com
`options.IncludeAssembly(typeof(Program).Assembly)`, senão o atalho não rastreia nenhum serviço seu
nesses testes. Um handler de MediatR
fica de fora, porque o `NetApiFlow.MediatR` já abre a etapa dele. Dois casos que o atalho não
cobre saem como aviso no log quando o host sobe, nomeando os tipos: um registro feito depois da
chamada, e um registro feito por fábrica, para o qual o caminho é o
`AddFlowTracked<TInterface, TImplementation>`. Continua opcional, o `AddNetApiFlow()` nunca o liga.

O `DecorateFlowTracked` é a base dele: decora toda interface já registrada no DI cujo tipo de
implementação bater com um predicado que você escreve. Acrescente o assembly ao predicado, ou ele
também casa com tipos do framework e de outros pacotes:

```csharp
builder.Services.DecorateFlowTracked(
    type => type.Assembly == typeof(Program).Assembly && type.Name.EndsWith("Repository"),
    ComponentType.Repository);
```

O predicado recebe o tipo de implementação concreta registrado no DI, nunca a interface. Uma
convenção de nome que só bate na interface (`IOrderRepository`) não funciona. Um tipo do próprio
NetApiFlow nunca é decorado, qualquer que seja o predicado.

### Comandos de banco do EF Core

`NetApiFlow.EntityFrameworkCore` exige dois passos, não um. `AddNetApiFlowEntityFrameworkCore()`
só registra o `FlowDbCommandInterceptor` no DI. Anexar o interceptor a cada `DbContext` é com
você, porque o EF Core não tem registro global de interceptor:

```csharp
using Microsoft.EntityFrameworkCore;
using NetApiFlow.EntityFrameworkCore;

builder.Services.AddNetApiFlowEntityFrameworkCore();

builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
    options.AddInterceptors(sp.GetRequiredService<FlowDbCommandInterceptor>());
});
```

O `FlowDbCommandInterceptor` fica em `NetApiFlow.EntityFrameworkCore`, e o `UseNpgsql` e o `AddInterceptors` ficam em
`Microsoft.EntityFrameworkCore`: mantenha as duas linhas de `using` no topo do `Program.cs`.

O pacote funciona com EF Core 8.0.10 ou superior, no `net8.0` e no `net10.0`. Foi testado no
EF Core 8, 9 e 10.

### Tags numa etapa

Uma etapa aberta com `Flow.Step(...)` aceita tags livres, chave e valor, gravadas naquele
span:

```csharp
using NetApiFlow;

using var step = Flow.Step(nameof(OrderService), nameof(ConfirmAsync), ComponentType.Service);
step.Tag("order.status", order.Status);
step.Tag("payment.provider", provider.Name);
```

O `Tag` aceita um `string`, um `int`, um `long`, um `double`, um `bool` ou um valor de enum. Um
número é gravado como texto na cultura invariante, um `bool` como `true` ou `false`, e um valor de
enum pelo nome do membro. Uma chave ou um valor nulo é ignorado e gera um aviso no log, então uma
tag nunca derruba a requisição.

Chame `Tag` em qualquer momento enquanto a etapa está aberta, não só logo depois de abri-la: as
tags são lidas quando a etapa termina. Chave que começa com `netapiflow.` é reservada e nunca é
gravada. `Limits.MaxTagsPerSpan` limita quantas tags um span guarda (as que passam do limite são
descartadas e contadas), e `Limits.MaxTagValueLength` trunca um valor longo sem perder a tag. Os
dois estão em [Configuração](#configuração).

> **Valor de tag nunca é sanitizado.** Todo outro campo que o NetApiFlow grava é estrutural ou
> passa pelo sanitizador de mensagem de erro. Tag é texto livre que você escolheu guardar, então
> fica persistido e é servido exatamente como foi escrito. Use para identificador e rótulo curto,
> nunca para corpo de requisição, dado de usuário ou credencial.

As tags viajam em `FlowSpan.Tags`: `GET /traces/{traceId}`, `Flow.GetRecentTrace`, a tool
`get_trace` do `NetApiFlow.Mcp` e os dois pacotes de storage carregam todas elas. O painel mostra o
texto do comando, a tag `sql`, nos detalhes de um passo de banco, e nenhuma outra tag nesta versão.

## Asserção de fluxo em teste

Um teste de integração construído sobre `WebApplicationFactory<TEntryPoint>` já tem a resposta
que a própria requisição acabou de produzir. `Flow.GetRecentTrace` lê esse trace direto de um
buffer em memória que guarda, por padrão, os últimos 500 traces concluídos (`Limits.MaxRecentlyCompletedTraces`),
estejam ou não já persistidos. Não
precisa de `Task.Delay` nem de laço de retentativa esperando a escrita assíncrona terminar:

```csharp
using Microsoft.AspNetCore.Mvc.Testing;
using NetApiFlow;

public class OrdersEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task GetOrder_DoesNotTriggerMoreThanOneDatabaseQuery()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/orders/42");

        var traceId = response.Headers.GetValues("X-NetApiFlow-TraceId").Single();
        var trace = Flow.GetRecentTrace(factory.Services, traceId);

        Assert.NotNull(trace);
        Assert.Equal(1, trace.Spans.Count(s => s.Type == ComponentType.Database));
    }
}
```

O projeto de teste precisa do pacote `Microsoft.AspNetCore.Mvc.Testing`, na versão do seu .NET.
`WebApplicationFactory<Program>` também precisa que o projeto de teste enxergue a classe `Program` da
aplicação. O modelo do .NET 10 não exige nada. O modelo do .NET 8 deixa `Program` como `internal`, e o
projeto de teste não compila (`CS0122`) até você acrescentar esta linha ao fim do `Program.cs` da
aplicação:

```csharp
public partial class Program { }
```

`GetRecentTrace` devolve um `FlowTraceDetail` puro (o `FlowTrace` e os `FlowSpan` que ele
registrou), não uma DSL de asserção. A consulta sobre `trace.Spans` é LINQ comum, para expressar
qualquer regra ("no máximo N consultas de banco", "esta rota nunca chama aquele repositório",
"nenhuma etapa falhou"). A biblioteca de asserção é a que o projeto de teste já usa, incluindo o
`Assert` do próprio xUnit. Devolve `null` quando o trace já saiu do buffer em memória (por padrão 500 traces,
`Limits.MaxRecentlyCompletedTraces`, concluídos entre a chamada e a asserção) ou quando o NetApiFlow nunca foi registrado. Nunca
devolve `null` só porque a chamada HTTP falhou.

### `NetApiFlow.Testing`

O mesmo teste, escrito com o pacote opcional `NetApiFlow.Testing`, que dispensa a leitura do
header e a checagem de nulo, e nomeia a regra em vez de escrever o LINQ:

```csharp
using Microsoft.AspNetCore.Mvc.Testing;
using NetApiFlow;
using NetApiFlow.Testing;

public class OrdersEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task GetOrder_DoesNotTriggerMoreThanOneDatabaseQuery()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/orders/42");

        response.GetFlowTrace(factory.Services)
            .ShouldHaveNoErrors()
            .ShouldCallAtMost(ComponentType.Database, 1)
            .ShouldHaveCalled("OrderRepository", "FindAsync")
            .ShouldNeverCall("PaymentGateway");
    }
}
```

São cinco asserções, todas encadeáveis: `ShouldHaveStatus`, `ShouldHaveNoErrors`,
`ShouldCallAtMost`, `ShouldHaveCalled` e `ShouldNeverCall`. `ShouldHaveCalled`/`ShouldNeverCall`
casam só pelo componente quando a operação é omitida, ou pelo par exato quando ela é informada.

O pacote não referencia nada além do próprio `NetApiFlow`, então não impõe biblioteca de asserção
nenhuma ao seu projeto de teste. Uma asserção que falha lança `FlowAssertionException` com
mensagem dizendo o que esperava e o que achou, por exemplo
`Expected at most 1 Database call, found 5.`. Qualquer framework de teste reporta isso como
falha. O `GetFlowTrace` lança a mesma exceção, em vez de devolver `null`, quando a resposta não
traz o header `X-NetApiFlow-TraceId` ou o trace já saiu do buffer.

## Pacotes opcionais

| Pacote | Acrescenta |
|---|---|
| [`NetApiFlow.Dashboard`](https://www.nuget.org/packages/NetApiFlow.Dashboard) | A API REST/SSE e a UI Angular embutida |
| [`NetApiFlow.MediatR`](https://www.nuget.org/packages/NetApiFlow.MediatR) | Rastreamento automático de requests do MediatR |
| [`NetApiFlow.EntityFrameworkCore`](https://www.nuget.org/packages/NetApiFlow.EntityFrameworkCore) | Rastreamento de comandos de banco do EF Core, depois de anexar o interceptor ao seu `DbContext` |
| [`NetApiFlow.Storage.PostgreSql`](https://www.nuget.org/packages/NetApiFlow.Storage.PostgreSql) | Persiste traces no PostgreSQL em vez de memória |
| [`NetApiFlow.Storage.SqlServer`](https://www.nuget.org/packages/NetApiFlow.Storage.SqlServer) | Persiste traces no SQL Server em vez de memória |
| [`NetApiFlow.Mcp`](https://www.nuget.org/packages/NetApiFlow.Mcp) | Um servidor MCP só leitura para um agente de IA consultar traces direto |
| [`NetApiFlow.OpenTelemetry`](https://www.nuget.org/packages/NetApiFlow.OpenTelemetry) | Exporta traces para qualquer backend OTLP (Jaeger, Tempo, Aspire Dashboard, Honeycomb, um coletor) |
| [`NetApiFlow.Testing`](https://www.nuget.org/packages/NetApiFlow.Testing) | Asserções sobre o fluxo gravado, para teste de integração |

O núcleo (`NetApiFlow`) não tem nenhuma dependência além do shared framework do ASP.NET Core.
Cada item acima é opcional.

O `NetApiFlow.MediatR` pede o MediatR 12.5.0, que tem a licença Apache-2.0. A partir do MediatR 13.0.0 a
licença mudou: o pacote traz um `LICENSE.md` que diz Reciprocal Public License 1.5, ou uma licença
comercial da Lucky Penny Software para quem não quer abrir o código do que constrói. Leia esse arquivo
antes de levar a sua aplicação para o MediatR 13 ou superior.

## Como ler o grafo

Cada nó é uma etapa. A cor reforça o estado, mas nunca é o único sinal: cada estado também tem um
ícone e um texto próprios, para o grafo continuar legível para quem tem daltonismo ou numa
impressão em preto e branco.

| Estado | Significado |
|---|---|
| ⏳ Aguardando | Inferido de uma execução bem-sucedida anterior deste endpoint (o "blueprint"); a requisição atual ainda não chegou nesta etapa |
| ▶ Em execução | Executando agora |
| ✓ Concluído | Terminou sem erro, abaixo do limiar de lentidão |
| ⚠ Lento | Terminou sem erro, no limiar configurado de lentidão ou acima dele |
| ✕ Erro | Terminou com exceção ou respondeu um 5xx, ou uma etapa descendente falhou |
| ∅ Não executado | O blueprint esperava esta etapa, mas a requisição terminou sem alcançá-la (ex.: um retorno antecipado, um ramo que nunca foi seguido) |
| ⊘ Cancelado | O cliente abortou a requisição e a etapa parou com uma `OperationCanceledException`, ou uma etapa abaixo dela foi cancelada. Não conta como erro |

O blueprint de um trace é a última execução bem-sucedida do mesmo método e da mesma rota que
começou antes dele. Por padrão, um trace nunca é desenhado com etapas que só uma execução posterior rodou,
então um trace antigo continua igual ao que era quando terminou. A primeira execução de um endpoint
não tem blueprint, então não mostra nó Aguardando nem Não executado. Se a retenção já removeu a
execução que seria o blueprint, o trace é desenhado a partir da anterior a ela, ou sem nenhuma.
Quando um trace tem etapas não executadas, o painel de detalhes diz com qual execução elas foram
comparadas, com o horário, e leva até ela por um link. "Escolher outra execução" lista as execuções
bem-sucedidas da mesma rota e do mesmo método, e dá para escolher uma que rodou depois do trace. A escolha vai na URL (`reference=<id do trace>`),
então sobrevive ao recarregar e a um link copiado. "Voltar à referência padrão" a tira.

Um nó `Database` também mostra um selo de N+1, por exemplo `⚠ ×12`, quando 3 ou mais etapas
`Database` do mesmo trace compartilham o mesmo componente e a mesma operação, mesmo sob pais
diferentes. É essa a forma que um N+1 clássico produz. Uma consulta por iteração do laço, mesmo
formato de SQL, cada uma filha de uma instância diferente da etapa em loop.

Um trace concluído também mostra quanto da sua duração total não está coberto por nenhuma etapa
registrada, por exemplo "30% do tempo (55 ms de 183 ms) não está coberto por nenhuma etapa
registrada". A conta é a união dos intervalos `[startedAt, endedAt)` de cada etapa, não uma soma
ingênua das durações. Assim, uma etapa aninhada ou duas branches paralelas de um `Task.WhenAll`
nunca são contadas em dobro.

Uma etapa só é desenhada como Cancelado quando algo avisa o NetApiFlow de que ela foi cancelada. Estas etapas viram Cancelado:

- a etapa `Endpoint`;
- a chamada HTTP de saída;
- o comando do Npgsql;
- o comando do SqlClient, enviado direto pelo driver, com Dapper ou ADO.NET puro;
- o comando do EF Core;
- as etapas que o NetApiFlow abre em volta do seu código, que fecham com a exceção: a action do controller, o handler do
  MediatR e as classes registradas com `AddFlowTracked` ou `TrackFlowByConvention`;
- uma etapa manual em que você chama `MarkError` com a `OperationCanceledException`.

As etapas acima de uma etapa cancelada também viram Cancelado, a não ser que uma etapa irmã tenha falhado de verdade. Uma
etapa manual que você só descarta, sem `MarkError`, continua gravada como Concluído, como diz a nota depois do exemplo do
`Flow.Step`, desde que nenhuma etapa abaixo dela tenha sido cancelada. O driver do SqlClient avisa o cancelamento de um
comando com uma `SqlException`, e o NetApiFlow só a toma por cancelamento quando o cliente abortou a requisição e a exceção
traz o número de erro 0 do driver, que é o que ele põe num comando cancelado pelo token. Um erro de banco, que tem número
próprio, e o tempo esgotado do comando (número -2) continuam terminando como Erro. O número 0 é o erro genérico do lado do
cliente no driver, então outra falha do lado do cliente que acontece depois de ele sair, como uma conexão que cai, também
termina como Cancelado. O número é lido de `Exception.Data`, que é o que o driver faz hoje e não uma promessa dele. O trace
de uma requisição assim também termina como Cancelado.

Esses sete estados aparecem numa legenda fixa no canto inferior esquerdo do canvas, para não
precisar lembrar o que cada ícone quer dizer. No canto inferior direito ficam os botões de mais
zoom, menos zoom e "ajustar à tela", com a porcentagem atual. Roda do mouse, arrastar e pinça
continuam funcionando igual. Os botões só tornam o mesmo zoom alcançável sem gesto.

Enquanto um trace ainda está rodando, aparece um botão "Pausar ao vivo" no cabeçalho do grafo.
Pausar congela o grafo onde ele está, para você inspecionar uma etapa sem a imagem se mexer. Os
eventos que chegam durante a pausa entram numa fila, não são descartados, e "Retomar ao vivo"
aplica a fila inteira na ordem certa. É outra coisa, diferente do Replay: a pausa continua no
trace em andamento, o Replay percorre um trace que já terminou.

A faixa de métricas acima do grafo tem um cartão de latência p95 com um sparkline das últimas 50
execuções. O número de p95 vem do `GET /metrics`, calculado sobre a janela inteira. O sparkline é
a forma da série recente ao lado dele. Os dois atualizam conforme os traces vão terminando. O cartão e
o sparkline só aparecem numa janela com 1600 px de largura ou mais, e ficam escondidos abaixo disso.

## Testar um endpoint

"Testar um endpoint" (na barra superior do `/flow`, ou a página `/runner`) envia uma requisição de
verdade para a sua API a partir do dashboard, para o grafo ter o que desenhar sem você sair do
navegador nem abrir um cliente REST.

O painel monta o formulário a partir do documento OpenAPI da sua própria aplicação: escolha um
endpoint, preencha parâmetros de rota e de query e um corpo JSON, envie. Isso exige um
`MapOpenApi()` (ou endpoint OpenAPI equivalente) na aplicação hospedeira, e avisa quando não
consegue carregar o documento. As rotas do próprio dashboard ficam de fora da lista.

Quando o documento OpenAPI declara um esquema de segurança (`http`/`bearer`, `apiKey`, `oauth2`,
`openIdConnect`), aparece uma seção "Autorizar" entre os parâmetros e os headers do formulário da
requisição. Cole um valor no campo mascarado de cada esquema. Um preview abaixo dele mostra qual
header ou parâmetro de consulta vai levar o valor, com o valor mascarado, menos os quatro últimos
caracteres (`Authorization: Bearer ••••-123`). O valor certo é aplicado automaticamente em toda requisição cuja rota
exige aquele esquema, e um header adicionado à mão sempre vence o automático. O valor colado vive
só no `sessionStorage` da aba atual: fechar a aba apaga o valor, e nada é gravado em disco.

## Exportar e importar um trace

Um trace aberto no `/flow` pode ser baixado como arquivo `.json` ("Baixar trace (.json)") e
aberto de novo em qualquer outra instância do dashboard ("Importar trace (.json)"). Os dois
acontecem inteiramente no navegador: exportar serializa o trace que já está em memória, importar
lê o arquivo localmente, e nenhum dos dois faz chamada HTTP em nenhum sentido. Quem recebe o
arquivo não precisa de acesso à API que gerou o trace, nem ao banco dele. É isso que torna um
trace mandável para um colega ou colável numa conversa com um agente de IA.

Um trace importado é desenhado pelos mesmos grafo e waterfall de um trace ao vivo. Os cartões de
métrica continuam mostrando os números da instância que você está olhando, e não os do arquivo, e o
feed de eventos fica em "Aguardando eventos", porque um trace importado não tem eventos ao vivo. Ele
leva um selo visível de "Trace importado" enquanto estiver aberto, e tem uma ação
"Voltar aos traces ao vivo" para sair. Ele nunca é persistido: não entra no
`ITraceStore` e nunca aparece em `/history`, `/insights`, `/metrics` nem `/architecture`, então o
trace de outra pessoa não contamina as suas estatísticas. Um arquivo que não é uma exportação do
NetApiFlow mostra uma mensagem de erro clara, nunca uma tela em branco.

Clicar num span de um trace importado monta os ancestrais e os filhos a partir do próprio
arquivo, sem ida ao servidor. Esse detalhe não traz duração mediana nem diferença para a mediana:
as duas vêm de execuções anteriores da mesma operação, e a instância que lê o arquivo não tem
histórico de um trace que ela nunca gravou.

## Comparar duas execuções

Duas execuções da mesma rota podem ser comparadas lado a lado. No `/history`, marque exatamente
duas linhas e clique em "Comparar". Isso abre `/diff?a=<traceIdA>&b=<traceIdB>`, uma URL
compartilhável enquanto as duas execuções ainda existirem no `ITraceStore` de quem abrir o link.

As etapas são casadas por componente e operação, nunca por span id (um span id é único de uma
execução e nunca se repete em duas). Uma etapa repetida dentro da mesma execução, que é o que um
laço N+1 produz, é somada numa linha só, com a contagem de cada lado, em vez de encher a tabela
de linhas quase iguais. Uma etapa que só uma das duas execuções rodou aparece como "Não
executado" do outro lado, com o mesmo ícone e o mesmo texto que o grafo já usa, nunca como etapa
casada com duração zero. Etapa casada mostra a duração dos dois lados e a diferença entre elas.

Comparar duas execuções de rotas diferentes continua funcionando, só que toda etapa cai de um
lado só. A página marca isso como aviso, porque raramente é o que se queria fazer.

## Anotação de deploy

Um marco de deploy no `/history` ajuda a correlacionar um incidente investigado depois com um
deploy feito por outra pessoa, às vezes em outra máquina, em outro dia. Registre um logo depois do
deploy terminar, como uma etapa do seu pipeline de release:

```bash
curl -X POST https://sua-api.exemplo.com/flow/api/deploys \
  -H "Content-Type: application/json" \
  -d '{"label": "v1.4.2"}'
```

O servidor atribui o horário. Um relógio de cliente alguns segundos adiantado ou atrasado nunca
desloca a posição do marco na linha do tempo. O marco aparece no `/history` como uma linha de
largura total, na ordem cronológica entre as execuções ao redor dele, visível para quem abrir o
dashboard, não só para o navegador que criou o marco. Dá para marcar um à mão com o "Marcar deploy"
do `/history`, que usa a hora de agora, a do servidor. O comando acima continua sendo o melhor
jeito, porque ninguém precisa lembrar. Não dá para editar nem apagar um marco já salvo. As linhas
de marco só aparecem quando a lista tem execuções e está ordenada pela data.

O "Limpar traces", na mesma tela, apaga todos os traces guardados depois de uma confirmação. Os
filtros da tela não valem, e os marcos de deploy ficam. A limpeza vale para as tabelas inteiras, e
se outra aplicação ou outra instância grava nelas, os traces dela também somem. Uma requisição em
andamento na instância que recebe a limpeza é descartada e não é gravada. A que roda em outra
instância é gravada. Os traces que ainda esperavam para ser gravados são gravados depois da limpeza
e aparecem de novo. Com um storage lento podem ser muitos, e continuam chegando por um tempo.

## Preferências do dashboard

A interface do dashboard vem em português (pt-BR) por padrão. Troque para inglês pelo seletor de
idioma na barra superior. Ela também segue a preferência clara/escura do sistema automaticamente,
com um alternador manual ao lado do seletor de idioma. As duas escolhas sobrevivem a um
recarregamento. A versão do pacote mostrada vem sempre de uma chamada real a `GET /config`, então
bate com o que está instalado de fato.

Na listagem do histórico (`/history`), cada cabeçalho de coluna ordena o resultado inteiro no
servidor, não só a página atual. Combine "Só lentas" com ordenar por Duração (decrescente) para
ver as execuções mais lentas de todo o histórico.

## Insights

`/insights` é uma visão agregada sobre toda rota rastreável da API hospedeira, numa janela de
tempo escolhida (últimas 24 horas, últimos 7 dias por padrão, ou últimos 30 dias): as rotas mais
lentas por p95, as rotas com mais erros, e rotas mortas, aquelas que existem na API hospedeira mas
não rodaram na janela. Rotas mais lentas e top erros são duas ordenações de `GET /metrics/routes`.
Rotas mortas é o dashboard comparando esse resultado com toda rota que a API hospedeira expõe, que
vem de `GET /endpoints`. Isso inclui a rota que serve o seu documento OpenAPI
(`GET /openapi/{documentName}.json`), que sempre aparece como morta.

O storage pode guardar menos que a janela, porque `Retention.MaxTraces` e `Retention.MaxAge`
(24 horas por padrão) limitam o que ele mantém. Por isso o dashboard também pede a execução mais
antiga guardada na janela, com `GET /traces?from=<início da janela>&sort=startedAt&order=asc&pageSize=1`.
Quando essa execução é mais nova que os primeiros 5% da janela, o Insights avisa que os números só
cobrem as execuções desde a data dela, e rota morta passa a ser a que não rodou desde então.

## Mapa de arquitetura

`/architecture` é o grafo estático de chamadas de uma rota (método HTTP e route template),
montado a partir de todas as execuções registradas numa janela de tempo escolhida, não só a
última: a mesma pergunta que o `/blueprint` responde a partir de um trace ("o que essa rota
normalmente faz"), generalizada para a janela inteira. Escolha uma rota e uma janela. Um passo que
não rodou em toda execução mostra o percentual de ocorrência no próprio texto (ex.:
`TryGetAsync (14%)`), para um caminho condicional como um acerto de cache se destacar. Exporte o
grafo como Mermaid ou SVG, os dois gerados no navegador a partir do dado já carregado, sem
requisição extra.

> **O mapa reflete o que foi persistido, não necessariamente toda execução real.** Com a
> amostragem tail-based (abaixo) ligada e um `SuccessSampleRate` baixo, a maioria das execuções
> persistidas de uma rota é de erro ou lentas, então o mapa pende para esse caminho em vez do
> caminho de sucesso típico. Consequência esperada da amostragem, não um bug.

## Configuração

```csharp
builder.Services.AddNetApiFlow(options =>
{
    options.Enabled = true; // chave geral; false pula toda checagem a custo quase zero
    options.SlowThreshold = TimeSpan.FromMilliseconds(250);
    options.CaptureSqlText = false; // nunca captura valor de parâmetro, só habilita o texto do SQL em si
    options.Retention.MaxTraces = 1000;
    options.Retention.MaxAge = TimeSpan.FromHours(24);
    options.Limits.MaxSpansPerTrace = 300;
    options.Limits.MaxTagsPerSpan = 20; // valor padrão mostrado; tag além do limite é descartada e contada
    options.Limits.MaxTagValueLength = 4000; // valor padrão mostrado; valor maior é truncado, a tag não se perde
    options.IncludePaths("/api/**"); // só rastreia rota que bater; por padrão rastreia tudo
    options.ExcludePaths("/api/health"); // excluída mesmo que também bata com um padrão de inclusão
    options.ExternalSources = ExternalActivitySource.HttpClient | ExternalActivitySource.Npgsql; // padrão é None, exceto em Development
    options.CapturePrePipelineSteps = true; // opt-in; padrão é false, ver abaixo
    options.CaptureMinimalApiEndpoints = true; // valor padrão mostrado; false pede WithNetApiFlowTracking()
    options.TailSampling.Enabled = true; // opt-in; ver Amostragem tail-based abaixo
    options.TailSampling.SuccessSampleRate = 0.1; // valor padrão mostrado
    options.LogCorrelation.Enabled = true; // opt-in; ver Correlação de log abaixo
    options.Limits.MaxLogEntriesPerSpan = 20; // valor padrão mostrado
    options.OpenApiDocumentPath = "/swagger/v1/swagger.json"; // padrão é /openapi/v1.json
});
```

O `Retention.MaxAge` é aplicado por uma passada em segundo plano que roda a cada 5 minutos, e a
primeira passada vem 5 minutos depois de a aplicação subir. Até lá, um trace mais velho que o
`MaxAge` ainda aparece na lista.

Com o storage em memória, que é o padrão, o `Retention.MaxTraces` (1000 por padrão) vale a cada gravação:
quando entra um trace novo acima do limite, sai o que foi gravado há mais tempo. Os storages SQL aplicam o
`MaxTraces` na mesma passada de 5 minutos.

Com o `CaptureSqlText` ligado, o painel mostra o comando nos detalhes de um passo de banco, e quem abre
o painel lê esse comando. Um valor escrito dentro do próprio comando aparece junto: um SQL montado
juntando texto, ou uma consulta do EF Core que usa uma `const` ou um `static readonly`, que o EF Core
escreve direto no comando. O filtro que tira senha, token e e-mail das mensagens de erro não passa pelo
texto do comando. Desligar a opção não apaga o que já foi gravado: os traces antigos continuam mostrando
o comando até a retenção os apagar ou alguém limpar.

`OpenApiDocumentPath` diz ao painel "Testar um endpoint" do dashboard onde a sua aplicação serve
o documento OpenAPI. O padrão é o que o `MapOpenApi()` serve. Aponte para
`/swagger/v1/swagger.json` no Swashbuckle, ou para onde você servir o documento. O painel lista os
seus endpoints a partir desse documento, então um caminho errado deixa o painel sem nada a mostrar.
As requisições a esse caminho nunca são rastreadas, então o documento que o dashboard busca não
aparece nos seus traces. Sob um `PathBase`, veja [Caminhos sob `UsePathBase`](#caminhos-sob-usepathbase).

`CapturePrePipelineSteps` grava o que roda antes do seu controller ser chamado, em rotas de MVC
Controller: uma etapa por filtro de autorização, no componente `AuthorizationFilters`, com o nome
do tipo do filtro como operação, e uma etapa em volta do estágio de Resource filter, no
componente `ResourceFilters`, com o nome da action como operação. Essa última vira a mãe da etapa
`Controller` que já existe no grafo, então os estágios aninham em vez de duplicar. É a resposta
para "a requisição levou 400 ms mas o meu controller levou só 20 ms, onde foi o resto" quando o
tempo foi para um filtro de autorização do MVC ou para um resource filter. Vem desligado por
padrão e não muda nada para quem não ligou. Rota de Minimal API não tem estágio de filtro do MVC,
então não ganha etapa nova de nenhum jeito.

Duas coisas que ele não mostra. Um `[Authorize]` simples é tratado pelo middleware de autorização,
e não por um filtro do MVC, então não gera etapa `AuthorizationFilters`. Um filtro seu que
implementa `IAuthorizationFilter` gera. E o output caching também é um middleware: a primeira
requisição de uma action com cache mostra as etapas, e um acerto de cache não mostra nenhuma, porque
a requisição nunca chega ao MVC.

`CaptureMinimalApiEndpoints` abre a etapa `Endpoint` de um endpoint de Minimal API sem marcação. Ele
escuta o evento de diagnóstico `Microsoft.AspNetCore.Routing.EndpointMatched` do roteamento, que o
framework escreve e não documenta como API, então uma versão futura do framework pode renomeá-lo.
Um teste do repositório falha quando ele deixa de disparar, e o `.WithNetApiFlowTracking()`
continua funcionando de qualquer jeito. A etapa é marcada como falha quando o endpoint lança
exceção e também quando a resposta é um 5xx sem exceção, o que o `.WithNetApiFlowTracking()` não
faz. `MapHealthChecks` e arquivos estáticos não ganham etapa.

`ExternalSources` ingere a `Activity` que o runtime .NET e os drivers de banco mais comuns já
produzem, sem nenhuma mudança de código nos seus serviços.

Em `Development` as três vêm ligadas por padrão, então uma instalação nova já mostra HTTP de saída
e SQL sem configurar nada. Em qualquer outro ambiente o padrão continua `None`. O que você
declarar explicitamente sempre vence, por configuração ou por código, inclusive voltar o valor
para `ExternalActivitySource.None` em desenvolvimento.

`HttpClient` cobre chamada de saída (ADR-0012). A chamada de saída é gravada como `HttpClient`, com a
operação `GET host[:porta]/path`: sem o esquema, e query string e fragment nunca são capturados, a
mesma garantia de qualquer outro span. Um trecho do caminho que guarda um segredo aparece como `*`.

A máscara sabe onde quatro serviços põem a chave na URL, e a mascara seja qual for a cara dela:

| Serviço | Host | O que vira `*` |
|---|---|---|
| Webhook de entrada do Slack | `hooks.slack.com` | os três trechos depois de `/services/` |
| Webhook do Discord | `discord.com`, `discordapp.com` | o id e o token depois de `/api/webhooks/` ou de `/api/v{n}/webhooks/` |
| Bot do Telegram | `api.telegram.org` | o trecho `bot<token>`, também dentro de `/file/` |
| Catch hook do Zapier | `hooks.zapier.com`, `zapier.com` | os dois trechos depois de `/hooks/catch/` |

Então `api.telegram.org/bot123456:AAH.../sendMessage` é gravado como `api.telegram.org/*/sendMessage`.

Em qualquer outro host, um trecho vira `*` quando tem uma sequência de 16 ou mais letras, dígitos, `-`,
`_`, `+`, `=` e `/` codificada que mistura letra e dígito. Uma sequência feita de palavras e números fica:
cada pedaço entre `-`, `_`, `+`, `/` e `=` é um número ou uma palavra toda em minúscula, toda em maiúscula
ou só com a primeira letra maiúscula. Então `dotnet-10-whats-new`, `report-2024-12-29.pdf` e
`dotnet+aspnetcore+2024` ficam, e um JWT, um token base64, um token `ghp_` ou `sk_live_` e um GUID viram `*`.
Uma palavra que mistura maiúscula e minúscula por dentro não conta como palavra, então
`iOS-17-release-notes` é gravado como `*`. Um token do Slack (`xoxb-`, `xoxp-`, `xoxa-` seguido de dígito) e
um token de bot do Telegram (`bot<dígitos>:<token>`) viram `*` pela forma, em qualquer host, quando o
trecho tem uma sequência de 16 caracteres ou mais. Então `xoxb-1234` fica. O GUID não é rota, e mascarar mantém pequeno o número de
operações diferentes. `/api/orders/42` fica como está. A sequência é lida depois de decodificar o
trecho, então `/produtos/promoção` também fica como está.

A mesma regra vale para toda URL dentro de uma mensagem de erro ou de log, e a falha de uma chamada
dessas não traz a chave de volta.

A máscara é uma heurística, e não uma garantia. Num host que ela não conhece, deixa passar um segredo só
com letras, um segredo com menos de 16 caracteres e um segredo no nome do host. Medido com 100 mil
tokens aleatórios de cada tipo, ela deixou passar 1,7% dos tokens base64url de 24 caracteres, 0,4% dos
de 32 e 2,8% dos tokens base64 padrão de 16 bytes. Nenhum deles tinha dígito.

Se uma chamada sua leva um segredo assim, deixe o `HttpClient` fora do `ExternalSources`. Isso tira a
chamada do trace, mas não tira a URL de uma mensagem: a mensagem de uma exceção, e uma linha de log que o
`LogCorrelation` grava, chegam ao painel só com a máscara. Numa mensagem, a máscara só lê uma URL que
começa com `http://` ou `https://`. Ela não lê uma URL sem esquema (`hooks.slack.com/services/...`), uma
URL dentro de um JSON com a barra escapada (`https:\/\/...`), nem uma URL codificada na query de outra
(`?target=https%3A%2F%2F...`).

`Npgsql` cobre comando SQL (ADR-0018), gravado como span `Database` nomeado pelo tipo do comando e
pela tabela principal, por exemplo `SELECT Users`. Quando você também usa
`NetApiFlow.EntityFrameworkCore`, os dois nunca gravam o mesmo comando duas vezes: a `Activity` do
próprio driver é descartada só quando um step `Database` já envolve a chamada, que é exatamente
o que o `FlowDbCommandInterceptor` abre. Dentro de um controller, um serviço, um repositório ou
qualquer outro step, o comando é gravado como filho desse step. Um step `Database` manual em volta
de SQL direto engole os comandos do driver que ficam dentro dele. Sem esse pacote (Npgsql puro, ou
Dapper sobre Npgsql), a `Activity` do driver é o único registro da chamada e é ingerida
normalmente. O texto
completo do SQL só chega ao span com `CaptureSqlText` ligado, mesma regra do interceptor do EF
Core.

`SqlClient` faz o mesmo para SQL Server, então uma consulta Dapper ou um `SqlCommand` cru aparece
como span `Database` em vez de deixar um buraco no fluxo. Contra o `NetApiFlow.EntityFrameworkCore`
vale a mesma regra do Npgsql (descartado só quando um step `Database` já envolve o comando), e a
regra do `CaptureSqlText` vale do mesmo jeito. Uma diferença que vale saber: diferente do Npgsql, o `Microsoft.Data.SqlClient` não publica
`ActivitySource` própria, então o NetApiFlow lê os eventos de diagnóstico do driver. Esses eventos
só trazem um payload legível a partir do `Microsoft.Data.SqlClient` 6.0. Se a sua aplicação fixa
um driver mais antigo, a flag é aceita mas não grava nada, e o NetApiFlow registra isso uma vez,
em nível `Information`, dizendo qual versão é necessária. Melhor que te deixar com a feature
ligada e o fluxo vazio.

Com o `Microsoft.Data.SqlClient` ou o Npgsql direto, um erro que o banco só manda enquanto o seu código
lê as linhas não marca o comando. A etapa do comando fica `Success`, e a origem do erro fica na etapa
que o chamou. O Dapper sobre o `Microsoft.Data.SqlClient` faz o mesmo no `QueryAsync`. Com o EF Core, o
comando é marcado.

Montando o dashboard num caminho diferente do padrão, e protegendo-o:

```csharp
app.MapNetApiFlowDashboard("/internal/flow")
    .RequireAuthorization("AdminOnly"); // ou registre um IFlowAccessFilter no DI
```

Persistindo num banco de verdade em vez de memória (chamar depois de `AddNetApiFlow`, substitui o
storage padrão). `AddNetApiFlowPostgreSqlStorage` está no namespace `NetApiFlow.Storage.PostgreSql`,
então o `Program.cs` também precisa de `using NetApiFlow.Storage.PostgreSql;` no topo, ao lado do
`using NetApiFlow;` que o Início rápido já tem:

```csharp
builder.Services.AddNetApiFlowPostgreSqlStorage(
    connectionString,
    options => options.TablePrefix = "netapiflow_"); // valor padrão mostrado
```

`NetApiFlow.Storage.SqlServer` espelha a mesma forma: `AddNetApiFlowSqlServerStorage`, com
`using NetApiFlow.Storage.SqlServer;`.

O PostgreSQL tem mais duas formas. `AddNetApiFlowPostgreSqlStorage(dataSource)` recebe o `NpgsqlDataSource` do seu
app, então o storage divide o pool dele e nunca o descarta. `AddNetApiFlowPostgreSqlStorage()` sem cadeia de
conexão pega o `NpgsqlDataSource` que você registrou no DI, por exemplo com `AddNpgsqlDataSource`, e o primeiro uso
lança uma mensagem que diz o que registrar se não houver. Um `null` literal no lugar da cadeia de conexão não compila
quando outro argumento vem depois dele (`CS0121`), porque poderia ser uma cadeia de conexão ou um data source. Um `null`
literal sozinho quer dizer nenhuma ação de configuração, então o storage pega o `NpgsqlDataSource` do DI. Nos dois
storages, as opções (`TablePrefix` e `AutoCreateSchema`) também vêm de `services.Configure<...StorageOptions>` e da
seção de configuração `NetApiFlow:Storage:PostgreSql` ou `NetApiFlow:Storage:SqlServer`. Chamar o registro duas
vezes aplica o configure de cada chamada, na ordem, sobre um único conjunto de opções, e um `TablePrefix` que não é
um nome válido derruba o app na partida, com uma mensagem que diz a opção e o valor.

O `NetApiFlow.Storage.SqlServer` depende do `Microsoft.Data.SqlClient` 5.2.2. Com essa versão, o
`ExternalActivitySource.SqlClient` não grava nenhum comando SQL: o driver reporta os eventos num
formato que o NetApiFlow não consegue ler, e o host registra isso uma vez em `Information`. Para
gravar comandos SQL, acrescente o `Microsoft.Data.SqlClient` 6.0 ou superior ao seu próprio projeto
(a 6.1.8 foi testada).

### Tenants

Numa aplicação que atende vários tenants, registre um `IFlowTenantResolver`. O método `Resolve` devolve
o tenant da requisição, ou `null`, e o NetApiFlow o grava no trace como a tag `tenant`. Sem nenhum
resolvedor registrado, os traces não levam a tag `tenant`. A interface está no namespace `NetApiFlow`.

```csharp
public sealed class HeaderTenantResolver : IFlowTenantResolver
{
    public string? Resolve(HttpContext context) => context.Request.Headers["X-Tenant"].FirstOrDefault();
}

builder.Services.AddSingleton<IFlowTenantResolver, HeaderTenantResolver>();
```

`GET /flow/api/traces?tenant=acme` lista só os traces desse tenant.

### Limites

Todo limite tem um valor padrão, e cada um dos abaixo pode ser mudado em `NetApiFlow:Limits` na configuração ou por
`options.Limits`. Um valor fora do intervalo derruba o app na partida, com uma mensagem que diz o
limite e o intervalo. O tamanho das filas é lido uma vez, quando a fila é criada, então a mudança vale na próxima partida.

| Limite | Opção | Padrão |
|---|---|---|
| Traces em andamento ao mesmo tempo | `Limits.MaxActiveTraces` | 500 |
| Traces concluídos guardados para o `Flow.GetRecentTrace` | `Limits.MaxRecentlyCompletedTraces` | 500 |
| Traces esperando para serem persistidos | `Limits.PersistenceQueueCapacity` | 1000 |
| Eventos esperando para serem publicados no dashboard | `Limits.EventQueueCapacity` | 5000 |
| Mensagem de erro, em caracteres (de 1 a 300) | `Limits.MaxErrorMessageLength` | 300 |
| Clientes do dashboard conectados ao stream ao vivo | `Limits.MaxSseClients` | 50 |
| Eventos guardados para reenviar a um cliente que reconecta | `Limits.SseReplayBufferCapacity` | 1000 |
| Eventos na fila de cada cliente conectado | `Limits.SseClientQueueCapacity` | 5000 |

O tamanho de uma URL de saída, 300 caracteres, não tem opção.

Quando o app desliga, o NetApiFlow grava os traces que ainda esperam na fila de `Limits.PersistenceQueueCapacity`,
inclusive os das requisições que ainda estavam em andamento. Ele tem 5 segundos a partir do começo do desligamento, então
o desligamento pode levar até 5 segundos a mais quando há traces na fila. Com o banco fora do ar, ele não espera. O que
não for gravado a tempo é contado em `netapiflow.persistence.dropped` e sai num aviso, com o número.

### Métricas

O NetApiFlow conta o que descarta, ignora ou recusa num `Meter` chamado `NetApiFlow`, com os contadores da tabela abaixo. O host
cria o `Meter` pelo `IMeterFactory` dele, então dois hosts no mesmo processo mantêm medições separadas. Para
ler os contadores com OpenTelemetry, acrescente o meter pelo nome: `metrics.AddMeter("NetApiFlow")`. O
`AddNetApiFlowOtlpExport` exporta só traces, não estes contadores.

| Contador | Conta |
|---|---|
| `netapiflow.traces.dropped` | Traces não rastreados porque já havia `Limits.MaxActiveTraces` em andamento |
| `netapiflow.spans.dropped` | Etapas descartadas porque o trace chegou a `Limits.MaxSpansPerTrace` |
| `netapiflow.logs.dropped` | Entradas de log descartadas porque a etapa chegou a `Limits.MaxLogEntriesPerSpan` |
| `netapiflow.tags.dropped` | Tags descartadas porque a etapa chegou a `Limits.MaxTagsPerSpan` |
| `netapiflow.traces.sampled_out` | Traces que o tail sampling escolheu não gravar |
| `netapiflow.events.dropped` | Eventos que um listener perdeu porque a fila de `Limits.EventQueueCapacity` dele estava cheia |
| `netapiflow.persistence.dropped` | Traces descartados porque a fila de `Limits.PersistenceQueueCapacity` esperando gravação estava cheia, ou não gravados quando o app desligou |
| `netapiflow.persistence.failures` | Traces que falharam ao gravar |
| `netapiflow.sse.clients.refused` | Clientes do stream do painel recusados com 503 porque já havia `Limits.MaxSseClients` conectados |
| `netapiflow.sse.events.dropped` | Eventos tirados da fila de um cliente do stream do painel que ficou para trás |

Desde a 0.9.0, o `netapiflow.persistence.failures` não conta mais os traces descartados pela fila cheia. Se você
alerta sobre a fila cheia, alerte pelo `netapiflow.persistence.dropped`.

### Caminhos sob `UsePathBase`

`ExcludePaths`, `IncludePaths` e `OpenApiDocumentPath` valem para o caminho que você enxerga,
relativo ao `PathBase`, sempre que a requisição casa com um endpoint. Com
`app.UsePathBase("/api")`, `ExcludePaths("/health")` tira `GET /api/health` do rastreamento. O
NetApiFlow decide isso quando o roteamento escolhe o endpoint, que é onde o caminho já é relativo.

Uma requisição que não casa com nenhum endpoint, um arquivo estático servido por `UseStaticFiles` ou
um 404, é decidida pelo caminho cheio, `PathBase` incluído, porque não há endpoint de onde ler. Escreva
o padrão com o prefixo: `ExcludePaths("/api/site.css")`. Um arquivo estático servido como endpoint,
com `MapStaticAssets()`, é um endpoint e segue a primeira regra.

O `OpenApiDocumentPath` também fica de fora quando nada responde nele. O painel pede o documento mesmo
quando o seu app não serve nenhum, e esse 404 não é gravado, também sob um `PathBase`.

As rotas do dashboard (as páginas, a API REST e o stream) e do servidor MCP nunca são rastreadas, com
ou sem `PathBase`. Elas são reconhecidas pelo que são, não pelo texto. Marque as suas rotas do mesmo
jeito, valham os padrões que valerem:

```csharp
app.MapHealthChecks("/healthz").WithoutNetApiFlowTracking();
app.MapGroup("/internal").WithoutNetApiFlowTracking();
```

`WithoutNetApiFlowTracking()` funciona num endpoint de Minimal API, num grupo, no `MapControllers()` e
no `MapHealthChecks()`, e vence `ExcludePaths`, `IncludePaths` e `WithNetApiFlowTracking()` no mesmo
endpoint. Controller marcado por atributo não tem equivalente.

O que foi medido: Kestrel com e sem `UsePathBase`, IIS Express com o ASP.NET Core Module v2, in-process
e out-of-process, e nginx e YARP na frente do Kestrel. Onde o framework define o `PathBase` antes de o
NetApiFlow rodar (IIS) ou o proxy corta o prefixo, o problema nunca existiu: ele vinha do `UsePathBase`
chamado no seu próprio código. O que não foi medido: o IIS completo.

### Rodando sem permissão de DDL

Por padrão o storage cria e atualiza as próprias tabelas no primeiro uso, com um `CREATE TABLE`, um
`ALTER TABLE` e um `UPDATE` no banco da sua aplicação. Várias instâncias da sua app podem subir juntas contra um
banco vazio, porque criam as tabelas uma de cada vez. Uma atualização apaga um índice da tabela de spans que repetia a
chave primária. No SQL Server, um usuário sem permissão de alterar a tabela continua funcionando, e o índice fica até você rodar o script. Se o usuário de banco da aplicação não pode
rodar DDL, desligue isso e crie as tabelas você mesmo (com o mesmo `using` de cima):

```csharp
builder.Services.AddNetApiFlowPostgreSqlStorage(
    connectionString,
    options => options.AutoCreateSchema = false);
```

Com `AutoCreateSchema = false` nada é criado nem alterado. No primeiro uso o storage só confere se as
tabelas e a coluna `route_key` existem. Se faltar algo, ele registra um erro que diz o que falta e
onde está o script, e não derruba a sua requisição. Rode o script do schema você mesmo. Ele vem dentro do pacote:
`new PostgreSqlStorageOptions { TablePrefix = "..." }.GetSchemaScript()`, ou
`new SqlServerStorageOptions { TablePrefix = "..." }.GetSchemaScript()`, devolve o script com o seu `TablePrefix` já no
lugar, e você roda o texto no banco. É o `schema.sql` do repositório, na tag da versão que você instalou
(`https://github.com/Douglasproglima/netapiflow/tree/v<versão>/src`). O script cria o que falta e atualiza tabelas gravadas por uma
versão anterior, e pode ser rodado de novo sem problema. O script do SQL Server separa os lotes com
`GO`, então rode com `sqlcmd`, SSMS ou Azure Data Studio.

Enquanto as tabelas não existem, o dashboard avisa em vez de falhar em silêncio. Toda rota da API do dashboard que lê os
traces gravados (a lista do Histórico, um trace terminado que já saiu da memória, as métricas, o mapa de arquitetura e a referência do fluxo)
responde 503 com `application/problem+json`, com o type `urn:netapiflow:problem:storage-schema-missing` e a mensagem "The trace
storage has no tables yet. Turn on AutoCreateSchema, or run the schema script of the storage, as the README of the storage explains."
(em inglês no corpo da resposta). O painel mostra um alerta com essa frase, as ferramentas do servidor MCP a devolvem como
erro, e `DELETE /flow/api/traces` responde o mesmo 503. A visão ao vivo continua funcionando: um passo de um trace que ainda está em memória abre, sem a mediana dele quando o storage falha ou demora mais de 2 segundos para dá-la. Nada fica guardado: quando o schema
passa a existir, as mesmas rotas voltam a responder 200, sem reiniciar.

Enquanto as tabelas não existem, os traces que a sua aplicação produz não podem ser gravados. Uma
gravação que falha registra um aviso com o tipo e a mensagem da exceção, e o trace seguinte é
tentado normalmente. Depois de três falhas seguidas, o storage descarta por 30 segundos os traces
que chegam e tenta de novo, com um aviso para cada tentativa que falha. Os traces que não foram
gravados são contados em `netapiflow.persistence.failures`. Depois de uma pausa dessas, a primeira
gravação que funciona registra uma linha com quantos traces não foram gravados. Depois de uma ou duas
falhas não há essa linha: cada uma já registrou o seu aviso. O mesmo acontece quando o banco está
inalcançável. A exceção completa é registrada em `Debug`.

Um trace cujo dado o banco recusa é diferente: ele é descartado sozinho, com uma contagem em
`netapiflow.persistence.failures`, e o trace seguinte é gravado normalmente, sem pausa. O aviso no log sai
no máximo uma vez a cada 30 segundos e diz quantos traces foram recusados nesse meio-tempo. Antes de
gravar, os storages do PostgreSQL e do SQL Server cortam o método HTTP em 16 caracteres, e o do SQL Server
corta também a rota em 400. O do PostgreSQL troca ainda o caractere NUL, que ele recusa em texto, por
`\uFFFD`. Um storage escrito por você pode lançar `TraceStoreDataRejectedException` para ter o mesmo
comportamento.

## Segurança do dashboard em produção

> **O dashboard mostra detalhe interno de implementação da sua API: nome de componente, nome de
> operação, nome de tabela SQL, mensagem de erro.** Trate a exposição dele com o mesmo cuidado de
> qualquer outro endpoint de diagnóstico interno.
>
> Fora de `IHostEnvironment.IsDevelopment()`, toda rota do dashboard (REST, SSE e a própria UI)
> responde **404**, a menos que você configure explicitamente um dos dois:
>
> - `.RequireAuthorization("SuaPolicy")`, encadeado em `app.MapNetApiFlowDashboard(...)`.
> - Um `IFlowAccessFilter` próprio registrado no DI, checado em toda requisição,
>   independente do ambiente. A requisição que ele recusa recebe **403**, na API e na página.
>
> Não existe padrão "parcialmente aberto". Sem nenhum dos dois configurados, produção
> responde 404 a toda requisição que uma rota atende. Um método que a rota não atende recebe **405**.
>
> **A mesma regra vale para as duas rotas que escrevem.** `DELETE /flow/api/traces` apaga todos os traces
> guardados, e `POST /flow/api/deploys` acrescenta uma marca de deploy. Quem consegue abrir o dashboard
> consegue chamar as duas, a não ser que você ponha o nome de uma política de autorização em
> `options.DashboardWritePolicy` (ou na chave `NetApiFlow:DashboardWritePolicy`). Aí as duas rotas também
> avaliam essa política, quem falha nela recebe 403 com um `problem+json`, e o `GET /flow/api/config`
> responde `writeAllowed: false` para esse usuário. Quem falha nela não vê os dois botões. A leitura
> continua tão aberta quanto antes. Um `IFlowAccessFilter` registrado continua decidindo sozinho e a
> política não é lida. O `AuthorizeWriteAsync` dele decide as duas rotas que escrevem e o `writeAllowed` do
> `GET /flow/api/config`, então quem ele só deixa ler não vê os dois botões. Um filtro que não o implementa
> responde `true`, e quem o `AuthorizeAsync` admite pode escrever, como antes. Um filtro que recusa as escritas
> no `AuthorizeAsync`, pelo método da requisição, continua funcionando, mas os dois botões aparecem. Se o seu
> faz isso, deixe passar dois `POST` para quem só pode ler: o `/flow/mcp`, porque o MCP manda tudo por `POST`, e
> o `/flow/api/session`, a troca do token descrita abaixo.
>
> **Uma aplicação com `FallbackPolicy` que exige usuário autenticado** (comum em API com JWT)
> recebe no dashboard o desafio do esquema de autenticação dela, em qualquer ambiente: **401** com
> JWT bearer, **302** para a página de login com cookie. O middleware de autorização responde antes
> da checagem do próprio dashboard, e o navegador não manda o token bearer ao navegar para
> `/flow`. Em Development, deixe o dashboard passar:
>
> ```csharp
> var dashboard = app.MapNetApiFlowDashboard();
> if (app.Environment.IsDevelopment())
> {
>     dashboard.AllowAnonymous();
> }
> ```
>
> Fora de Development, encadeie só `.RequireAuthorization("SuaPolicy")`, ou encadeie
> `.AllowAnonymous()` e registre um `IFlowAccessFilter`, que passa a decidir toda requisição.
> Encadear `.AllowAnonymous()` junto com `.RequireAuthorization()` não autoriza nada: o
> `AllowAnonymous` vence a policy, então sem `IFlowAccessFilter` toda rota responde 404.
>
> **Num app que só tem JWT, o `.RequireAuthorization("SuaPolicy")` protege a API do dashboard, mas
> não abre o dashboard no navegador**, porque o navegador não manda o token bearer ao navegar para
> `/flow` e o stream ao vivo não consegue mandar cabeçalho nenhum. Use a troca por cookie descrita
> a seguir, ponha na frente um proxy que autentica a pessoa e injeta o cabeçalho, ou use um
> `IFlowAccessFilter`.
>
> #### Abrindo o dashboard num app que só tem JWT
>
> Ligue a troca quando registrar a autenticação. Ela vem desligada, e sem ela nada muda, inclusive o
> 404 fora de Development. Precisa do pacote `Microsoft.AspNetCore.Authentication.JwtBearer`, que o
> seu app já tem.
>
> ```csharp
> using Microsoft.AspNetCore.Authentication.JwtBearer;
> using NetApiFlow.Dashboard;
>
> builder.Services
>     .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
>     .AddJwtBearer()
>     .AddNetApiFlowDashboardCookie();
>
> builder.Services.AddAuthorization(options =>
>     options.AddPolicy("DashboardAccess", policy => policy
>         .AddAuthenticationSchemes(
>             JwtBearerDefaults.AuthenticationScheme,
>             NetApiFlowDashboardCookieDefaults.AuthenticationScheme)
>         .RequireRole("Admin")));
>
> app.MapNetApiFlowDashboard().RequireAuthorization("DashboardAccess");
> ```
>
> Ao abrir `/flow`, aparece uma tela que pede um token. A pessoa cola o mesmo token bearer que a sua
> API aceita. A página o manda uma vez, no cabeçalho `Authorization` de um `POST` para
> `/flow/api/session`, e nunca o guarda. O seu `JwtBearer` o valida, a sua policy precisa admitir o
> usuário, e a resposta define um cookie `HttpOnly`, `Secure` e `SameSite=Strict`, limitado ao
> caminho do dashboard (com o `PathBase`). O cookie dura o menor valor entre `MaxLifetime` (30
> minutos por padrão, ajuste no callback do `AddNetApiFlowDashboardCookie`; precisa ser maior que
> zero, ou o app não sobe) e o `exp` desse token. Ele nunca é renovado: quando acaba, a tela pede um
> token de novo.
>
> - **O cookie só abre o dashboard.** Ele não autentica a sua API nem o endpoint do MCP, e o seu
>   esquema padrão continua sendo o JWT. A policy do dashboard o aceita porque você lista
>   `NetApiFlowDashboardCookieDefaults.AuthenticationScheme` nela.
> - **A página do dashboard responde sem credencial** enquanto a troca está ligada, porque a tela
>   que pede o token precisa carregar. Ela não tem dado nenhum. Os dados, o stream ao vivo e as duas
>   rotas que escrevem continuam pedindo a sua policy. Em produção, isso quer dizer que qualquer
>   pessoa vê que o dashboard existe, onde hoje ele responde 404.
> - **O cookie é `Secure` mesmo quando o seu app vê HTTP puro**, por exemplo atrás de um proxy que
>   termina o TLS, então o navegador precisa chegar ao app por HTTPS (ou por `localhost`).
> - **Com mais de uma instância, compartilhe as chaves do Data Protection** (`AddDataProtection()`
>   com um repositório de chaves compartilhado). Sem isso, o cookie feito por uma instância recebe
>   401 na outra.
> - **Com `DashboardWritePolicy`,** as rotas que escrevem leem o usuário do cookie, então a policy
>   decide para o cookie como para um token bearer. Um `DELETE` ou um `POST` cuja `Origin` não bate com
>   a do dashboard é recusado, como sempre.
> - **Com um `IFlowAccessFilter`,** mantenha o `.RequireAuthorization(...)` com a policy que lista o
>   esquema do cookie. Aí o filtro vê o usuário do cookie. Com o `.AllowAnonymous()` no lugar dele, o
>   filtro não vê usuário nenhum: a troca responde 204, e um filtro que exige usuário recusa com 403
>   toda chamada depois dela.
>
> Quando a aplicação sobe com um `FallbackPolicy` e um dashboard sem `.AllowAnonymous()` nem
> `.RequireAuthorization()`, o NetApiFlow registra um aviso que nomeia o desafio e o caminho para
> resolver, para ele não ficar sem explicação.

### Quais `Host` e `Origin` são aceitos

O dashboard e o endpoint do MCP conferem o `Host` e a `Origin` de toda requisição, em todo método: a
API REST, o stream ao vivo, os arquivos e o transporte do MCP. A conferência roda depois do seu
próprio pipeline, então o `UseForwardedHeaders` já definiu o `Host`. Uma requisição recusada recebe
**403**, com uma mensagem que diz o motivo e o que mudar.

- **Em Development**, o `Host` tem de ser `localhost`, `127.0.0.1` ou `[::1]`, ou um nome que você
  declara na configuração `AllowedHosts`. Um `"*"` não conta como declarar. É isso que barra o DNS
  rebinding: uma página de outro site, cujo nome resolve para a sua máquina, chega ao dashboard com
  esse nome como `Host`, então só o `Host` consegue recusá-la.
- **Em qualquer ambiente**, uma requisição com `Origin` tem de ter o host e a porta do `Host` que a
  aplicação enxerga. O esquema não é comparado. Uma requisição sem `Origin` passa, como um `GET` da
  mesma página ou um cliente que não é navegador, e um `Origin: null` é recusado.
- **Fora de Development**, o `Host` segue o seu próprio `AllowedHosts` e o `UseForwardedHeaders`.

Para abrir o dashboard em Development por um nome que não seja localhost, por exemplo do celular
pelo endereço da sua máquina na rede local, ou `host.docker.internal`, declare o nome:

```json
{ "AllowedHosts": "localhost;192.168.1.13" }
```

Uma entrada é um nome sem porta, e `*.example.com` casa subdomínios. O ASP.NET Core lê a mesma
configuração no próprio filtro de hosts, então, depois que a lista nomeia hosts específicos, mantenha
`localhost` nela, senão a aplicação responde 400 ao próprio `localhost`.

Atrás de um proxy reverso a aplicação precisa enxergar o `Host` original. Senão a `Origin` que o
navegador manda não casa com ele, o script da página recebe 403, e o dashboard abre em branco.
Mantenha o `Host` no proxy (`proxy_set_header Host $http_host;` no nginx), ou chame o
`UseForwardedHeaders` com `ForwardedHeaders.XForwardedHost` antes do dashboard e deixe o proxy mandar
o `X-Forwarded-Host`. O YARP troca o `Host` por padrão e já manda esse cabeçalho, então nele basta o
`ForwardedHeaders.XForwardedHost` na aplicação.

Um proxy que termina o TLS não precisa de nada para o esquema, porque ele não é comparado.

Um proxy que corta um prefixo do caminho, de modo que `/shop/flow` chega à aplicação como `/flow`,
precisa mandar o `X-Forwarded-Prefix: /shop`, e a aplicação precisa do `ForwardedHeaders.XForwardedPrefix`
no `UseForwardedHeaders`, antes do painel. Sem isso, o painel procura os arquivos no caminho errado.

No YARP, só acrescentar o cabeçalho não basta, porque ele tem uma regra própria para esse cabeçalho.
Desligue essa regra nos transforms da rota e defina o cabeçalho você mesmo:

```json
"Transforms": [
  { "PathRemovePrefix": "/shop" },
  { "X-Forwarded": "Set", "Prefix": "Off" },
  { "RequestHeader": "X-Forwarded-Prefix", "Set": "/shop" }
]
```

### O cabeçalho com o trace id

O NetApiFlow escreve `X-NetApiFlow-TraceId` na resposta de toda requisição rastreada em Development.
Ele carrega o id do trace, um id aleatório que o servidor cria para cada requisição. Não é o trace id
do W3C do cabeçalho `traceparent`: esse fica na tag `w3c.trace_id` do trace e em
`Activity.Current.TraceId`, e o detalhe de um trace no dashboard mostra os dois. É por ele que o
`NetApiFlow.Testing` acha o trace de uma resposta e que o Executor do dashboard abre o grafo da
requisição que enviou. Saber um trace id não abre o dashboard: as rotas dele continuam atrás das
regras acima.

**Antes da 0.6.0 o id do trace era o trace id do W3C.** Duas requisições com o mesmo `traceparent`
dividiam um id e perdiam um trace. Se um teste ou uma linha de log comparava `Flow.CurrentTraceId`
ou este cabeçalho com `Activity.Current.TraceId`, leia o trace id do W3C pela tag.

**A partir da 0.6.0, o cabeçalho só sai em Development por padrão. Para mantê-lo em Production,
defina `EmitTraceIdHeader = true`.**

```csharp
builder.Services.AddNetApiFlow(options => options.EmitTraceIdHeader = true);
```

Ou no `appsettings.json`: `"NetApiFlow": { "EmitTraceIdHeader": true }`. Defina `false` para manter o
trace id fora das suas respostas também em Development. As requisições são rastreadas de qualquer
forma. O `GetFlowTrace` do `NetApiFlow.Testing` lê esse cabeçalho, então ele lança exceção enquanto o
cabeçalho estiver desligado. Um host de teste montado com `WebApplicationFactory` roda em Development
e não precisa de nada. Se os seus testes rodam em outro ambiente, como `Testing` ou `Staging`,
defina `EmitTraceIdHeader = true` no host de teste.

Uma resposta não o carrega, mesmo com o cabeçalho ligado. Em Production sem tratador de exceção,
uma exceção que ninguém trata chega ao servidor, e o servidor monta o 500 sozinho e descarta os
cabeçalhos postos antes. Esse 500 não tem `X-NetApiFlow-TraceId`, embora o trace seja gravado. Medido no Kestrel, no `net8.0` e no
`net10.0`. O NetApiFlow não altera essa resposta. Adicione `UseExceptionHandler` e o 500 é respondido
dentro do seu pipeline, então ele carrega o cabeçalho. Em Development a página de exceção do
desenvolvedor faz isso por você.

### Cabeçalhos de segurança

Toda resposta que o NetApiFlow escreve, no dashboard e no endpoint do MCP, carrega `X-Content-Type-Options: nosniff`,
`Referrer-Policy: no-referrer`, `X-Frame-Options: DENY` e `Content-Security-Policy: frame-ancestors
'none'`. Isso inclui o 403 e o 404 da conferência de acesso dele. O 401 e o 403 que o middleware de autorização
da sua aplicação escreve vêm antes do NetApiFlow e levam só os cabeçalhos que a aplicação põe. Nenhuma outra página consegue mostrar o
dashboard num frame, então outro site não consegue emoldurar o dashboard para enganar um clique.

A página do dashboard em si carrega uma política completa:

```text
default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; base-uri 'self'; object-src 'none'; form-action 'self'; frame-ancestors 'none'
```

O `script-src` não tem `'unsafe-inline'`: o dashboard só roda os arquivos de script que ele traz. O
`style-src` tem, de propósito. O Angular acrescenta os estilos de cada componente como elementos
`<style>` quando a página roda, são dezenas, e um hash para cada um mudaria a cada build. Um estilo
inline não executa código. Se o seu próprio middleware define um `Content-Security-Policy` nessas
rotas, o do dashboard o substitui.

## Servidor MCP

```bash mcp:package
dotnet add package NetApiFlow.Mcp
```

Acrescente estas duas linhas no topo do `Program.cs`, ao lado do `using NetApiFlow;` que o Início
rápido já tem:

```csharp mcp:usings
using NetApiFlow.Mcp;
using NetApiFlow.Mcp.Endpoints;
```

Depois registre o servidor antes de `builder.Build()` e monte-o logo depois:

```csharp mcp:registration
builder.Services.AddNetApiFlowMcp();

var app = builder.Build();
app.MapNetApiFlowMcp(); // montado em /flow/mcp por padrão
```

Três tools só leitura, sobre o mesmo `ITraceStore` que o dashboard lê: `list_recent_traces`,
`get_trace` e `get_component_stats`. Nenhuma tool de escrita existe nesta versão. Nada apaga um
trace nem dispara um replay via MCP.

O `status` do `list_recent_traces` é `Running`, `Success`, `Error`, `Cancelled` ou `Timeout`, e o schema da tool
lista os cinco. A caixa é ignorada, então `success` funciona. Um número, como `1`, ou uma lista, como
`Success,Error`, responde um erro que diz os valores aceitos. O `limit` vai de 1 a 200. O `method` ignora a
caixa, e a `route` ignora a barra final, mas não a caixa.

> **Mesma regra de segurança do dashboard.** Fora de `IHostEnvironment.IsDevelopment()`, toda
> requisição que o endpoint do MCP atende responde **404**, a menos que você configure explicitamente
> `.RequireAuthorization(...)` ou um `IFlowAccessFilter` próprio, igual a
> [Segurança do dashboard em produção](#segurança-do-dashboard-em-produção). Um método que o endpoint
> não atende responde **405**, o que mostra que a rota existe. Por padrão, sem sessão, o endpoint atende
> só `POST`, então `GET`, `HEAD`, `DELETE` e `PUT` respondem 405. Se a sua aplicação mantém sessões de MCP, o
> endpoint atende também `GET` e `DELETE`, e o `HEAD` e o `PUT` respondem 405. Sem sessão, um `GET` de quem não
> tem acesso recebe a mesma resposta que o `POST`: 404, a resposta da sua política de autorização, ou **403**
> quando o seu `IFlowAccessFilter` recusa a requisição. Um
> agente de IA lendo dado de trace tem o mesmo risco de exposição que o dashboard visual.
>
> As três tools só existem no endpoint do NetApiFlow. Uma aplicação que hospeda o próprio servidor
> MCP (`AddMcpServer()` e `MapMcp(...)`) não as serve no endpoint dela, então elas continuam atrás da
> regra acima, e o `/flow/mcp` não serve as tools da aplicação. O `/flow/mcp` só responde às três tools,
> ao handshake e ao `logging/setLevel`. Prompts, resources, completions e qualquer outro método da aplicação recebem
> `-32601 Method '...' is not available`, mesmo quando o `initialize` da aplicação anuncia essas
> capabilities. Uma configuração é a exceção. Quando o
> servidor MCP da aplicação guarda sessões (um `SessionMode` diferente de `Stateless`) e liga
> `PerSessionExecutionContext = true`, a chamada de uma tool não carrega a requisição HTTP que a
> enviou, e o NetApiFlow não consegue saber de qual endpoint ela veio. As tools do NetApiFlow passam
> a não ser servidas em nenhum endpoint, o `/flow/mcp` responde 404, e a aplicação registra um aviso
> na partida dizendo isso. Para tê-las de volta, defina `PerSessionExecutionContext = false` ou use o modo
> stateless.
>
> O endpoint também recusa, com **403**, uma requisição cuja `Origin` não casa com o `Host` que a
> aplicação enxerga. Em Development ele recusa também um `Host` que não seja `localhost`, `127.0.0.1`,
> `[::1]` ou um nome declarado em `AllowedHosts`. Um cliente MCP
> que não é navegador, como o MCP Inspector ou o cliente C# oficial, não manda `Origin`, então não é
> afetado. Os detalhes, e o que configurar atrás de um proxy reverso, estão em
> [Quais `Host` e `Origin` são aceitos](#quais-host-e-origin-são-aceitos). As respostas dele carregam
> os mesmos [cabeçalhos de segurança](#cabeçalhos-de-segurança) do dashboard.

Veja `samples/SampleApi.Controllers/README.md` para como apontar um cliente MCP real (ex.:
Claude Code) para uma instância rodando.

## Exportação OTLP

```bash
dotnet add package NetApiFlow.OpenTelemetry
```

Acrescente `using NetApiFlow.OpenTelemetry;` no topo do `Program.cs`, ao lado do `using NetApiFlow;`
que o Início rápido já tem, e registre a exportação antes de `builder.Build()`:

```csharp
builder.Services.AddNetApiFlowOtlpExport();
```

O núcleo do NetApiFlow já produz `Activity` reais na `ActivitySource` `"NetApiFlow"` (ADR-0002).
`AddNetApiFlowOtlpExport` aponta o SDK do OpenTelemetry para essa fonte e exporta via OTLP, para
qualquer backend compatível: Jaeger, Tempo, Aspire Dashboard, Honeycomb, ou um OpenTelemetry
Collector. Não existe serialização própria do NetApiFlow aqui. O SDK exporta a mesma `Activity`
que o dashboard lê. O trace id que o backend mostra é o trace id do W3C, que o detalhe de um trace
no dashboard lista como "W3C trace". Ele não é o campo "Trace" logo acima, que é o id próprio do
NetApiFlow para a requisição.

Com o `CaptureSqlText` ligado, uma etapa de SQL que o NetApiFlow abre (EF Core e `Microsoft.Data.SqlClient`)
exporta o texto do comando em `db.query.text`, o nome das convenções semânticas do OpenTelemetry. Desde a
0.9.0, a exportação não manda mais o texto em `sql`. Se você consulta ou cria alerta pelo `sql` no seu
backend, troque por `db.query.text`. O painel, a API REST, o stream ao vivo, o MCP, os storages e o arquivo de
trace exportado continuam com a tag `sql`.

Alguns erros do banco só chegam depois que o comando terminou, e o NetApiFlow então marca a etapa que
já tinha fechado. O envio em lote, que é o padrão, leva esse erro. Um exportador que manda cada span
assim que ele termina manda o comando sem ele.

**Se a sua aplicação já configura o OpenTelemetry, use `AddNetApiFlowSource()`, e não
`AddNetApiFlowOtlpExport`.** O `AddNetApiFlowOtlpExport` acrescenta o exportador dele ao tracer
provider da sua aplicação. Nessa aplicação, toda fonte que ela rastreia vai também para o endpoint do
NetApiFlow, e isso pode mandar dado para um destino que você não esperava. O `AddNetApiFlowSource()`
acrescenta a fonte `"NetApiFlow"` ao tracing que você já tem, sem nenhum exportador e
nenhuma outra fonte. As etapas vão então para os exportadores que você já configurou. Uma aplicação
assim já tem `using OpenTelemetry.Trace;` no topo do `Program.cs`. Acrescente
`using NetApiFlow.OpenTelemetry;` ao lado dele:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource("MyApp")
        .AddNetApiFlowSource()
        .AddOtlpExporter());
```

Use o `AddNetApiFlowOtlpExport` quando o NetApiFlow for tudo o que a sua aplicação exporta e você não
quiser montar o OpenTelemetry por conta própria.

Para ler os traces no Datadog, sem Agent e sem Collector, siga o
[guia do Datadog](docs/guides/datadog.md) (em inglês).

```csharp
builder.Services.AddNetApiFlowOtlpExport(options =>
{
    options.IncludeHttpClientSource = true; // padrão: false, ver aviso abaixo
    options.ConfigureOtlpExporter = otlp => otlp.Endpoint = new Uri("http://localhost:4317");
});
```

A exportação lê as variáveis padrão do OTLP: as gerais, como `OTEL_EXPORTER_OTLP_ENDPOINT`, e as de traces,
`OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`, `_PROTOCOL`, `_HEADERS`, `_TIMEOUT` e `_COMPRESSION`. Da mais fraca para a
mais forte: o padrão do exportador, a variável geral, a variável de traces, o seu
`services.Configure<OtlpExporterOptions>` e o `ConfigureOtlpExporter`. Um valor de traces que não dá para ler é
ignorado, com um aviso que diz o nome da variável. Um exportador que você mesmo adiciona com `AddOtlpExporter` não muda.

> **O `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` vai como está.** Com `http/protobuf`, ninguém acrescenta `/v1/traces`,
> então escreva o endereço inteiro. Um endereço base manda os traces para o lugar errado, sem erro. Antes da 0.9.0 a
> exportação ignorava as variáveis de traces.

> **`IncludeHttpClientSource` exporta a chamada de saída a partir da `Activity` do próprio runtime, e
> não da que o NetApiFlow sanitiza.** Habilitá-lo também observa a `ActivitySource` nativa
> `"System.Net.Http"`, espelhando `NetApiFlowOptions.ExternalSources`, para o trace exportado ter os
> mesmos spans de HTTP de saída que o dashboard mostra. Essa `Activity` nunca passa pelo sanitizador
> de URL do NetApiFlow (que só sanitiza o `FlowSpan`), então o que chega ao backend é o que o runtime
> escreveu. Foi medido com uma chamada a `http://host/target?token=SECRET#fragment`: no .NET 10 o span
> leva `url.full` como `http://host/target?*`, e no .NET 8 como `http://host/target`. A query string e
> o fragment não foram exportados em nenhum dos dois. No .NET 8 é o NetApiFlow que escreve esse
> `url.full`, e um trecho do caminho que parece segredo vai como `*`, como no dashboard. No .NET 10 quem
> escreve é o runtime, e o caminho vai como o runtime escreveu. Outra versão do runtime pode se
> comportar de outro jeito, então o padrão continua `false`.

> **A exportação pode mandar mais do que o dashboard mostra.** Com `Enabled = false`, nada é exportado. O
> exportador lê todas as outras etapas por conta própria, então o que limita o dashboard não limita a
> exportação. Isto também chega ao seu backend:
>
> - **Os traces que a amostragem deixa de fora.** A [amostragem tail-based](#amostragem-tail-based) escolhe o
>   que vai para o histórico do dashboard. Ela não diminui o que o seu backend recebe.
> - As etapas acima de `Limits.MaxSpansPerTrace`, que o dashboard descarta.
> - Um `Flow.Step` aberto fora de uma requisição, num serviço em segundo plano por exemplo, que o dashboard
>   não mostra.
> - Uma requisição num caminho que o `ExcludePaths` deixa de fora, quando algo a amostra. Com a instrumentação
>   do ASP.NET Core, o seu amostrador decide essa requisição como qualquer outra, e o span `SERVER` dela, as
>   etapas do `Flow.Step` e as chamadas de saída são exportados. Sem provedor de log, as etapas do `Flow.Step`
>   são exportadas. Sem nenhum dos dois, nada dela é exportado.
>
> Sem a instrumentação do ASP.NET Core, nada amostra a requisição, e o seu amostrador não vale para as etapas
> do NetApiFlow: elas são exportadas em toda requisição rastreada, e as chamadas de saída que o NetApiFlow
> rastreia também, quando você acrescenta a fonte delas. Uma linha de log `Information` diz isso. Com a
> instrumentação, mostrada abaixo, as etapas seguem o seu amostrador. Nos dois casos, um cabeçalho `traceparent`
> que chega com a marca de não gravado é respeitado, desde que o ASP.NET Core abra uma `Activity` para a
> requisição (veja o parágrafo do `ClearProviders` abaixo) e o seu amostrador siga o pai, como o `ParentBased`
> padrão faz.
>
> Se você lê a exportação como trilha de auditoria, saiba que um cliente consegue tirar as próprias requisições
> dela: as etapas de uma requisição que chega com a marca de não gravado não são exportadas. É assim que o
> OpenTelemetry funciona. Até a 0.8.0, o NetApiFlow exportava toda requisição rastreada.

**O trace exportado não tem o span `SERVER`.** O NetApiFlow exporta as próprias etapas. A requisição
em si, o span `SERVER` que o ASP.NET Core abre, não está entre elas, então a primeira etapa de cada
trace aponta para um pai que não está no backend, e o trace lá começa numa etapa com pai faltando.
Para exportar também o span `SERVER`, e para o seu amostrador valer para as etapas, acrescente a
instrumentação do ASP.NET Core. O `NetApiFlow.OpenTelemetry` pede o SDK do OpenTelemetry 1.16.0 ou mais novo, e
a instrumentação pede a API do OpenTelemetry na versão dela. Para deixar numa versão só todos os pacotes do
OpenTelemetry da aplicação, acrescente os pacotes do SDK na mesma versão da instrumentação:

```bash
dotnet add package OpenTelemetry.Instrumentation.AspNetCore --version 1.20.1
dotnet add package OpenTelemetry.Extensions.Hosting --version 1.20.1
dotnet add package OpenTelemetry.Exporter.OpenTelemetryProtocol --version 1.20.1
```

Depois, com `using OpenTelemetry.Trace;` no topo do `Program.cs`:

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation(options =>
        options.Filter = context => !context.Request.Path.StartsWithSegments("/flow")));
```

As etapas do NetApiFlow passam então a ficar abaixo do span `SERVER` e seguem a decisão do seu amostrador:
uma requisição que ele deixa de fora não exporta nenhuma etapa. O `Filter` deixa as requisições do próprio
dashboard fora da exportação. No .NET 8, não use a versão mais nova do pacote de instrumentação: a 1.21.0
puxa o `System.Diagnostics.DiagnosticSource` 11.0.0, o build avisa que ele não suporta `net8.0`, e junto com um
SDK 1.20.1 a aplicação para de responder com uma `MissingMethodException`.

Numa aplicação sem provedor de log (`builder.Logging.ClearProviders()`), o ASP.NET Core só abre uma `Activity`
para a requisição quando alguém a escuta: a instrumentação do ASP.NET Core, ou o próprio NetApiFlow com o
`CapturePrePipelineSteps` ligado. Com um deles, o `traceparent` que chega é lido e respeitado como numa aplicação
com log. Sem nenhum dos dois, ninguém o lê, e a primeira etapa da requisição é a raiz, que o seu amostrador
decide: o `AddNetApiFlowOtlpExport` sozinho exporta então todas as etapas, também as de uma requisição que chegou
com a marca de não gravado.

**Dê um nome ao serviço.** Sem nada configurado, o backend mostra a sua aplicação como
`unknown_service:<nome do processo>`, por exemplo `unknown_service:dotnet`. Defina a variável de
ambiente `OTEL_SERVICE_NAME`, por exemplo `OTEL_SERVICE_NAME=my-orders-api`, e o `service.name`
exportado passa a ser esse valor.

## Amostragem tail-based

```csharp
builder.Services.AddNetApiFlow(options =>
{
    options.TailSampling.Enabled = true; // padrão: false, todo trace completo é persistido
    options.TailSampling.SuccessSampleRate = 0.1; // valor padrão mostrado, guarda 10% do resto
});
```

Desligado por padrão. Todo trace completo é persistido, igual a antes dessa opção existir.
Ligado, a decisão é tomada uma vez, quando o trace está pronto para persistência, antes de
chegar ao `ITraceStore`:

- Trace com erro, ou cuja requisição estourou tempo com o cliente ainda conectado, é sempre
  persistido. Cliente desconectando antes da requisição terminar não conta como erro aqui: segue
  a mesma amostragem de um trace de sucesso, porque um cliente desistindo não diz nada sobre o
  servidor.
- Trace no limiar de `SlowThreshold` ou acima dele é sempre persistido. É o mesmo limiar já
  usado para colorir a UI, não um segundo conceito de "lento".
- Qualquer outro trace (sucesso, não lento, sem desconexão de cliente) é persistido com
  probabilidade `SuccessSampleRate`.

> **A visão ao vivo nunca muda.** `GET /traces/live` e o stream SSE leem do gravador em memória,
> não do storage. Um trace descartado pela amostragem continua aparecendo enquanto roda. Só o
> histórico persistido é afetado. A exportação OTLP também não muda: um trace descartado pela amostragem
> continua indo para o seu backend.

> **`/blueprint`, `/architecture` e as métricas agregadas passam a refletir a amostra, não o
> tráfego real, uma vez ligado.** Um `SuccessSampleRate` baixo pode deixar o `/blueprint` sem
> nenhum trace de sucesso recente para repetir, faz o `/architecture` pender para as execuções de
> erro e lentas, que são sempre guardadas, e `/metrics`, `/metrics/components` e `/metrics/routes`
> contam só o que foi guardado. Esse é o resultado esperado da amostragem, não um bug. `GET
> /config` expõe o estado atual para o `/history` mostrar uma faixa visível quando a amostragem
> está ligada.

## Correlação de log

```csharp
builder.Services.AddNetApiFlow(options =>
{
    options.LogCorrelation.Enabled = true; // padrão: false
    options.LogCorrelation.MinLevel = LogLevel.Warning; // valor padrão mostrado
});
```

Desligado por padrão. Ligado, toda chamada de `ILogger` feita no nível de `MinLevel` ou acima,
enquanto um `FlowStep` está ativo, é correlacionada ao `Logs` daquele span. Fica ao lado do erro
do span, sem precisar abrir uma segunda ferramenta para ver o que a aplicação logou durante
aquela etapa. O mecanismo é um segundo `ILoggerProvider`, registrado ao lado dos provedores que a
sua aplicação já tem (Console, Application Insights etc). Ele nunca substitui nem filtra esses
provedores. O log continua indo para o destino de sempre, sem mudança. Uma chamada de log fora de
uma etapa rastreada (startup, um job de background não instrumentado) nunca é observada por este
provider.

**Com Serilog, passe `writeToProviders: true`.** O `builder.Host.UseSerilog(...)` troca a fábrica
de logs e, por padrão, não repassa os eventos aos outros provedores registrados, então o trace
fica sem logs mesmo com o console ainda imprimindo:

```csharp
using Serilog;

builder.Host.UseSerilog(
    (context, configuration) => configuration.WriteTo.Console(),
    writeToProviders: true);
```

> **A sanitização aqui é o mesmo regex melhor esforço já usado em `FlowStep.MarkError`, não uma
> garantia nova ou mais forte.** Mensagem de log é texto livre escrito pelo seu próprio código, e
> pode em princípio conter qualquer coisa, inclusive dado que o sanitizador baseado em regex não
> reconhece. Por isso a feature nasce desligada, e `MinLevel` nasce em `Warning`: reduza o raio de
> impacto antes de decidir se o trade-off vale a pena para a sua aplicação.

## Dados sensíveis

O NetApiFlow nunca captura, em nenhuma configuração:

- Corpo de requisição ou resposta.
- Argumento de método ou valor de retorno.
- Header ou query string (rota é sempre gravada como template, ex.: `/api/orders/{id}`, nunca a
  URI resolvida).
- Valor de parâmetro SQL, mesmo com `CaptureSqlText = true` (essa flag só captura o texto do
  comando e a tabela principal envolvida). Um valor escrito dentro do próprio comando é capturado
  junto com ele, e quem abre o painel o lê.
- Query string ou fragment de URL de saída, quando `ExternalSources` está habilitado (a chamada é
  gravada como `GET host[:porta]/path`).
- String de conexão, usuário do banco ou endereço do servidor, quando
  `ExternalActivitySource.Npgsql` está habilitado. O driver reporta todos eles na própria
  `Activity`; nenhum é copiado para o span.

A mensagem de um erro ainda pode trazer um desses valores, porque o seu código ou o banco o escreveu
lá. Veja "Um valor da requisição pode voltar dentro da mensagem de uma exceção", abaixo.

> **Uma requisição que não casa com nenhuma rota é gravada como `(unmatched)`, nunca o caminho
> real.** Um 404 de uma URL digitada errado e uma requisição bem-sucedida pra um arquivo estático
> acabam os dois gravados como `(unmatched)`, sem distinção entre eles. É a mesma garantia de
> template acima, só que pro caso em que ainda não existe template nenhum. Se arquivo estático ou
> o próprio documento OpenAPI estiverem poluindo o histórico com ruído de `(unmatched)`,
> `ExcludePaths` tira os dois do rastreamento de vez.
>
> Uma requisição que não casa com nenhuma rota aparece como em execução, como `(unmatched)`, assim
> que o roteamento falha. O que ela faz depois disso aparece enquanto ela roda, como uma chamada de
> EF Core ou de `HttpClient` dentro de um middleware terminal ou de um tratador de WebSocket. Uma
> requisição que casa um endpoint aparece como em execução desde o momento em que o roteamento o
> escolhe.
>
> Dois casos não funcionam assim. Um middleware terminal que roda antes de um `UseRouting` explícito
> nunca chega ao roteamento, então essa requisição continua aparecendo só quando termina. E um
> branch com `UseRouting` próprio falha antes o roteamento do app, porque os endpoints do branch não
> estão mapeados lá: as requisições dele aparecem como `(unmatched)` por um instante, até o
> roteamento do branch casar, e daí em diante com o template do endpoint do branch. Se esse endpoint estiver excluído com `WithoutNetApiFlowTracking()`,
> a requisição pode aparecer como `(unmatched)` por um instante, entre os dois roteamentos, sem
> nenhuma etapa dela. Ela nunca é gravada: o trace é descartado quando o roteamento do branch a casa.

Mensagem de erro é sanitizada e depois truncada em `Limits.MaxErrorMessageLength` caracteres, 300 por padrão, em toda saída: o dashboard, as
ferramentas do MCP, o trace gravado, o log correlacionado e a tag `netapiflow.error.message` da
`Activity`, que é o que um exportador do OpenTelemetry envia. Sanitizar primeiro quer dizer que um
segredo cortado pelo limite não deixa pedaço nenhum.

**Um valor da requisição pode voltar dentro da mensagem de uma exceção.** O NetApiFlow nunca lê o
corpo, mas grava a mensagem da exceção que encerra uma etapa. Se o seu código põe um valor do corpo
nessa mensagem, o valor fica no trace. O `int.Parse` faz isso: com `{"quantity":"my-secret-value-9876"}`,
a mensagem gravada é `The input string 'my-secret-value-9876' was not in a correct format.` O banco
faz o mesmo, também com o `CaptureSqlText` desligado. O SQL Server põe o valor repetido na mensagem da
chave duplicada, como em `The duplicate key value is (...)`. Os dois bancos põem o valor na
mensagem de uma conversão que falha, como em `invalid input syntax for type integer: "..."` no
PostgreSQL. O
sanitizador abaixo remove as formas que ele lista e nada além. Mantenha dados da requisição fora das
mensagens de exceção.

O sanitizador vem ligado por padrão e é um filtro de formas conhecidas, não uma garantia de que
nenhum segredo sobrevive. O que ele remove: e-mail, CPF, CNPJ, sequência numérica de 12 dígitos ou mais, um JWT (três
segmentos base64url começando por `eyJ`), a senha dentro de uma URL (`esquema://usuario:senha@host`), e
o valor de qualquer par `chave=valor`, `chave: valor` ou `"chave": "valor"` em JSON cuja chave
contenha `password`, `passwd`, `pwd`, `token`, `secret`, `api-key` (também `api_key` e `apikey`),
`passphrase`, `private_key` ou `authorization`, em qualquer caixa. Chave entre colchetes,
como `config[password]`, também conta. As chaves do Azure `AccountKey`, `SharedAccessKey`,
`SharedAccessSignature` contam, e um `sig=` numa URL assinada também. Uma URL na mensagem perde os
trechos do caminho que guardam segredo, com a regra da chamada de saída do `HttpClient` descrita em
[Configuração](#configuração).

Como um valor termina:

- Valor entre aspas some inteiro, aspa escapada incluída. Quando é uma string entre aspas em JSON, o
  JSON em volta continua válido.
- O valor de `Authorization` inclui o esquema (`Bearer`, `Basic`, `Digest`, AWS) e os parâmetros.
  Um cabeçalho `Cookie:` ou `Set-Cookie:` perde o resto da linha.
- Um `Bearer <token>` solto é removido.
- Valor sem aspas termina no espaço ou no `;`, como um par de connection string. Então
  `password=ab;cd` deixa `;cd`.

Toda mensagem com uma dessas palavras seguida de `:` ou `=` perde o que vem depois, até uma
inofensiva como `Unexpected token: '}'`, porque um segredo não se distingue dela e vazar um é a
falha pior. Pelo mesmo motivo, `the bearer of the card` perde a palavra depois de `bearer`. Veja
[`docs/adr/0007-nunca-capturar-payload.md`](docs/adr/0007-nunca-capturar-payload.md).

O que ele não toca, ou toca só em parte:

- `Basic <base64>` sozinho, sem `Authorization`.
- `credentials: ...`, como em `Invalid credentials: ana`.
- Cookie no formato `name=value` sem o prefixo `Cookie:`, como `.AspNetCore.Cookies=...`.
- Valor sem aspas com espaço: ele é cortado no primeiro espaço, então `password=duas palavras` deixa
  `palavras`. Só um valor entre aspas pode ter espaço.
- Valor JSON que não é string: `{"token":12345}` vira `{"token":[redacted]`, e a chave de fechamento
  vai junto.
- Senha com `@` sem percent-encoding numa URL: `postgres://u:p@ss@host/db` deixa o que vem depois do
  primeiro `@`.

Duas coisas são gravadas e servidas sem nenhuma sanitização: as tags que você escreve
numa etapa (veja [Tags numa etapa](#tags-numa-etapa)) e, com o `CaptureSqlText` ligado, o texto do comando
SQL.

## Desempenho e overhead

**Os números publicados com a 0.6.0 estavam baixos demais.** O host do benchmark limpava os provedores de log, então o
ASP.NET Core não criava a `Activity` da requisição, e o NetApiFlow não gravava nenhuma etapa: as linhas ligadas mediram uma
requisição sem as etapas dela. Agora o host mantém um provedor de log que não escreve nada, e toda etapa é gravada, como num
app com o log ligado.

Medido com `tests/NetApiFlow.Benchmarks` (BenchmarkDotNet) na 0.7.0, contra um pipeline mínimo do ASP.NET Core com o
NetApiFlow **ausente** (pacote não instalado), **desligado** (`Enabled = false`) e **ligado** (opções padrão). São três
endpoints. O `Simple` não tem nenhuma etapa marcada. O `Nested` tem quatro chamadas aninhadas de `Flow.Step`, espelhando
uma cadeia Controller→Service→Repository→Database. O `Sem endpoint casado` é uma requisição que nenhuma rota casa, e que o
NetApiFlow lista assim que o roteamento falha. O ligado é medido de dois jeitos: um app típico, com o log ligado ou com
OpenTelemetry, e um app com o log calado (`ClearProviders()` e sem OpenTelemetry), em que não existe a `Activity` da
requisição.

Uma requisição por vez, em microssegundos por requisição:

| Cenário | Simple, .NET 8 | Simple, .NET 10 | Nested, 4 etapas, .NET 8 | Nested, 4 etapas, .NET 10 |
|---|---|---|---|---|
| Ausente (pacote não instalado) | 8 | 8 | 11 | 13 |
| Desligado (`Enabled = false`) | 10 | 15 | 23 | 24 |
| Ligado, app típico | 44 | 34 | 62 | 65 |
| Ligado, log calado | 25 | 37 | 45 | 61 |

16 requisições ao mesmo tempo, o tempo do lote dividido por 16, em microssegundos por requisição:

| Cenário | Nested, 4 etapas, .NET 8 | Nested, 4 etapas, .NET 10 | Sem endpoint casado, .NET 8 | Sem endpoint casado, .NET 10 |
|---|---|---|---|---|
| Ausente (pacote não instalado) | 7 | 14 | 5 | 9 |
| Desligado (`Enabled = false`) | 7 | 18 | 5 | 12 |
| Ligado, app típico | 33 | 58 | 12 | 25 |
| Ligado, log calado | 24 | 63 | 15 | 15 |

Mediana de 2 rodadas, com as duas versões medidas em ordem alternada, num notebook Intel Core i7-1255U de 12ª geração com
Windows 10, com o .NET 8.0.34 e o .NET 10.0.15. Uma requisição por vez usa o job médio do BenchmarkDotNet, e 16 ao mesmo
tempo usa o job curto. O notebook estava dividido com outros programas, com a carga de CPU em 69% e 59% no começo das execuções e 6% no fim da última, e duas rodadas do
mesmo lado diferiram até 4 vezes. **Leia os tempos como ordem de grandeza.**

O que se sustenta melhor que o tempo absoluto é a diferença dentro da mesma rodada. Rastrear uma requisição com as opções
padrão soma cerca de 15 a 55 μs ao `Simple` e cerca de 35 a 65 μs ao `Nested`, o que é de 3 a 8 vezes o custo da mesma
requisição sem o pacote. Com o log calado, soma cerca de 12 a 32 μs ao `Simple` e cerca de 30 a 55 μs ao `Nested`. Desligar o
rastreamento (`Enabled = false`) afasta quase tudo isso sem remover o pacote: soma de 2 a 9 μs ao `Simple` e de 2 a 23 μs ao
`Nested` nesta medição. Os 23 μs vêm da ordem das rodadas e da carga da máquina, não do código: um controle na máquina
quieta, com a ordem trocada, deu de 8,6 a 9,5 μs para o `Nested` desligado contra 7,3 a 8,2 μs sem o pacote. A memória é mais estável que o tempo. Uma requisição `Simple` ligada aloca cerca de 12 KB e uma
`Nested` ligada, de 18 a 20 KB, contra cerca de 7 KB de uma requisição sem o pacote.

Com mais requisições ao mesmo tempo, a requisição `Nested` ligada levou cerca de 33 μs por requisição com 16 no .NET 8 e
cerca de 58 μs no .NET 10. **Com 16 e 64 requisições ao mesmo tempo, a fila de persistência descartou traces em algumas
rodadas**, de algumas centenas a alguns milhares numa execução (contados pelo `persistence.failures` na versão medida, e hoje pelo `persistence.dropped`), e até uns 22 000 na 0.7.0 e uns 18 000 na 0.6.0, numa rodada, nas
requisições que nenhuma rota casa. Um trace descartado não é gravado, então essas linhas deixam de fora o custo de gravá-lo. A
0.6.0 descarta do mesmo jeito quando a fila de 1000 traces enche.

O `Flow.Step` em si, comparado com a 0.5.3 publicada na mesma máquina:

- Com `Enabled = false`, um passo custa cerca de 0,5 ns e não aloca nada fora de uma requisição rastreada, contra 68 a 84 ns e
  232 bytes na 0.5.3 (medido para a 0.6.0, não repetido aqui).
- Com `Enabled = true`, dentro de uma requisição rastreada, um passo aloca cerca de 1,4 a 1,6 KB e leva cerca de 1,8 a 2,3 μs
  numa requisição de 250 passos, nesta versão (medido para a 0.7.0). A 0.6.0 alocava cerca de 3,6 a 4 KB e levava cerca de 2,7 a 3,4 μs no mesmo
  passo, porque copiava a lista de spans do trace a cada início e fim de passo, então o custo de um passo crescia com o número
  de passos da requisição. Os 350 bytes publicados para a 0.6.0 deixavam de fora a gravação dos passos. Comparado com a 0.5.3
  na mesma requisição, com os passos gravados nas duas, esta versão é mais barata: a 0.5.3 alocava de 3,4 a 3,7 KB e levava de
  2,9 a 3,9 μs por passo. Os +41 ns da 0.6.0 sobre a 0.5.3 foram medidos sem a gravação e não são um custo em que se apoiar.

Método: cada cenário roda como um processo próprio, isolando o registro do listener de `ActivitySource` do .NET, que vale para
o processo todo, para que um cenário não enviese outro. O relatório completo traz todas as tabelas com as faixas, o hardware, a
carga da máquina e os comandos para repetir a medição: [docs/benchmarks/0.7.0.md](docs/benchmarks/0.7.0.md). O relatório da
0.6.0 continua em [docs/benchmarks/0.6.0.md](docs/benchmarks/0.6.0.md), e as linhas ligadas dele não têm as etapas gravadas.

## Limitações conhecidas

- `Activity.Current` (e portanto o aninhamento de etapas) se perde através de
  `ExecutionContext.SuppressFlow()` ou um thread pool próprio que não propaga o contexto. Os spans
  criados depois dessa fronteira começam uma nova atividade raiz, e o NetApiFlow não os anexa ao
  trace da requisição.
- Uma etapa iniciada com um `ActivityContext` explícito como pai, num thread que não carrega o
  `ExecutionContext` da requisição, não entra em trace nenhum. Antes da 0.6.0 ela era gravada, porque
  dividia o trace id do W3C com a requisição. Inicie a etapa dentro do fluxo da requisição, ou ponha
  `Activity.Current` numa atividade da requisição antes.
- As chamadas gRPC são gravadas, mas a requisição cuja chamada falha aparece como `Success` mesmo
  assim. O gRPC responde HTTP 200 e manda o erro no trailer `grpc-status`, que o NetApiFlow não lê.
  Isso inclui uma `RpcException`, uma exceção não tratada e um prazo estourado. Uma etapa rastreada que
  falha dentro da chamada aparece como erro.
- O rastreamento automático (`AddFlowTracked`, `DecorateFlowTracked` e `TrackFlowByConvention`) não
  acompanha um retorno do tipo `IAsyncEnumerable<T>`. A etapa fecha quando o método devolve o
  enumerador, uma fração de milissegundo depois, e é gravada como `Success`, mesmo que a enumeração
  lance exceção em seguida. Só a etapa acima dela fica marcada como falha.
- O rastreamento automático não envolve uma interface com um método que recebe ou devolve `Span`, `ReadOnlySpan` ou outro
  `ref struct`, recebe ponteiro, devolve por `ref`, ou tem um parâmetro de tipo com `allows ref struct`. No .NET 8, também não envolve uma interface com membro
  `static abstract`. O serviço funciona, nenhum método dele grava etapa, e o host registra um aviso com o nome dele. Nesse
  caso, marque as etapas com `Flow.Step(...)`.
- O rastreamento automático também não funciona sob Native AOT. `AddFlowTracked`,
  `DecorateFlowTracked` e `TrackFlowByConvention` montam o proxy com `DispatchProxy`, que gera um
  tipo em tempo de execução, e os dois últimos ainda casam tipos de implementação por reflexão. Os
  três têm `[RequiresDynamicCode]` (e os dois últimos também `[RequiresUnreferencedCode]`), então
  você recebe um aviso `IL3050`, `IL3053` ou `IL2026` na build. Se publicar mesmo assim, o binário sobe, e a
  primeira chamada a um serviço rastreado falha: a requisição responde 500 com
  `PlatformNotSupportedException: Dynamic code generation is not supported on this platform`. A
  forma de marcação que continua segura sob Native AOT e trimming é o `Flow.Step(...)`: uma
  aplicação que chama só `AddNetApiFlow()` e `Flow.Step(...)` publica com zero aviso de AOT ou trimming
  no net8.0 e no net10.0. Os passos `Publish the core as native AOT, any trim or AOT warning fails` e
  `Publish the net8.0 core host as native AOT, any IL warning in the output fails` do
  `.github/workflows/ci.yml` provam isso, e provam também que um endpoint de Minimal API vira uma
  etapa `Endpoint` no binário nativo.
- O interceptor do `NetApiFlow.EntityFrameworkCore` é outra conversa. O interceptor em si não emite
  aviso nenhum, mas o próprio EF Core declara que não é totalmente compatível com Native AOT, e uma
  aplicação publicada que o usa acusa isso: `IL2026`/`IL3050` no construtor do `DbContext` e
  `IL2104`/`IL3053` nos assemblies do EF Core. Essa limitação é do EF Core, não do NetApiFlow, e
  nenhuma mudança aqui tira ela. Sob Native AOT, marque o acesso a banco com `Flow.Step(...)`
  se você quer uma publicação sem aviso.
- A visão ao vivo é por processo, não por cluster. O `GET /traces/live` lê o gravador em memória da
  réplica que respondeu àquela chamada. Atrás de um balanceador sem sticky session, o `/flow` mostra
  só o tráfego que aquela réplica atendeu, e o navegador pode cair em outra réplica já na
  requisição seguinte. O histórico persistido não sofre disso: com um pacote de storage
  configurado, todas as réplicas escrevem no mesmo banco, então o `GET /traces/{traceId}` e a tela
  de histórico acham o trace independentemente de qual réplica gravou.
- O `net8.0` saiu do ciclo de vida oficial da Microsoft em 10 de novembro de 2026, e o NetApiFlow
  continua publicando um artefato para ele. Ele deixa de ser publicado na primeira versão lançada a
  partir de 10 de maio de 2027. Quem ainda precisar dele depois disso fica na última versão que o
  tem. Manter até lá significa que o pacote tem um alvo que não recebe mais correção da Microsoft,
  o que vale saber se a sua própria política proíbe isso.
- Um app `net11.0` usa o artefato do `net10.0`. O CI roda a suíte de testes inteira no runtime
  .NET 11, no Linux, contra a build de `net10.0`, e o pacote de storage foi testado contra um SQL
  Server real, com o `Microsoft.Data.SqlClient` 7.1.2. Um artefato próprio para o `net11.0` só vai
  existir no dia em que o código usar uma API que só o .NET 11 tem.
- `net9.0` (STS) não é um alvo suportado. O multi-targeting cobre `net8.0` e `net10.0` (as duas
  LTS); quem consome via `net9.0` resolve para o artefato de `net8.0`, incluindo a implementação
  manual de SSE usada lá em vez do `TypedResults.ServerSentEvents` nativo do `net10.0`.

## Contribuindo

Issues e pull requests são bem-vindos. Este projeto segue Conventional Commits e Gitflow. Veja
`docs/gitflow.md` antes de enviar um PR.

## Apoie o projeto

O NetApiFlow é livre e de código aberto. Se ele economizou seu tempo, considere pagar um café
para o autor: chave PIX `douglasproglima@gmail.com`.

## Licença

MIT. Veja [LICENSE](LICENSE).

## Inspiração

O NetApiFlow é inspirado na ideia por trás do [apiflow](https://github.com/joshuamaia/apiflow)
(Spring Boot): visualizar o caminho de uma requisição numa API em tempo real. Nenhum código,
arquivo ou asset daquele projeto foi copiado ou portado. Tudo aqui foi escrito do zero, para
.NET.
