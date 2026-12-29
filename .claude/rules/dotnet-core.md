---
paths:
  - "src/**/*.cs"
---

# Núcleo e pacotes .NET

## Camadas e dependência

| Projeto | Pode depender de | Nunca depende de |
|---|---|---|
| `NetApiFlow` | `Microsoft.AspNetCore.App` (FrameworkReference) | EF Core, MediatR, driver de banco, SDK do OpenTelemetry |
| `NetApiFlow.Dashboard` | `NetApiFlow` | EF Core, MediatR, driver de banco |
| `NetApiFlow.EntityFrameworkCore` | `NetApiFlow`, EF Core | MediatR, driver de banco direto |
| `NetApiFlow.MediatR` | `NetApiFlow`, MediatR | EF Core, driver de banco |
| `NetApiFlow.Storage.PostgreSql` | `NetApiFlow`, Npgsql | EF Core, Dapper (ADR-0004) |
| `NetApiFlow.Storage.SqlServer` | `NetApiFlow`, Microsoft.Data.SqlClient | EF Core, Dapper (ADR-0004) |
| `NetApiFlow.Testing` | `NetApiFlow` | Qualquer framework de asserção de terceiro (Shouldly incluído, ADR-0022) |

Violação desta tabela é bloqueante: não "ajustar depois". Teste de arquitetura na Fase 1
(tarefa 1.1) prova isso para o núcleo.

## Organização de pastas em `NetApiFlow` (núcleo, D-84)

Toda classe/interface/enum novo do núcleo entra numa pasta temática, nunca solto na raiz do
projeto. Critério por categoria, não por fase:

| Pasta | O que entra |
|---|---|
| `Contracts/` | DTO e enum público (modelo de requisição/resposta, não comportamento) |
| `Configuration/` | Classe de opção pública (`*Options`) e setup/validador interno dela |
| `DependencyInjection/` | Extensão pública de `IServiceCollection`/`IEndpointRouteBuilder` e serviço interno de wiring |
| `Abstractions/` | Interface pública que o usuário implementa (ponto de extensão) |
| `Domain/` | Só `FlowTrace`/`FlowSpan` (exceção consciente, D-84): os dois ficam isolados do resto da API pública, em `namespace NetApiFlow.Domain`, por serem o modelo de domínio mais puro. Não adicionar mais nada aqui sem avisar a Planejadora |
| `Instrumentation/`, `Recording/`, `Marking/`, `Middleware/`, `Routing/`, `Sanitization/`, `Storage/`, `Events/` | Implementação interna por responsabilidade técnica, já existentes, continuam como estão |

Só `Flow.cs` (fachada estática), `FlowStep.cs` (struct que ela devolve) e
`AssemblyInfo.cs` ficam soltos na raiz, de propósito: são a porta de entrada do pacote e o
arquivo de metadado de build, respectivamente.

Todo tipo **público** do núcleo fica no namespace plano (`namespace NetApiFlow;`), independente da
pasta física: a pasta organiza o Solution Explorer, não muda o contrato de quem consome o pacote.
As classes de opção, por exemplo, moram em `Configuration/` e são públicas em `NetApiFlow`. Há duas
exceções públicas: o `NetApiFlow.Domain` (D-84) e o `NetApiFlow.Marking`, com o `AddFlowTracked`, o
`TrackFlowByConvention` e o `FlowConventionOptions`, que o `contratos.md` registra desde a `0.1.0`.
O `PublicAPI.Shipped.txt` e o `PublicAPI.Unshipped.txt` são a prova: nenhum outro namespace aparece neles.

Tipo **interno** pode seguir o namespace da pasta (`NetApiFlow.Configuration`,
`NetApiFlow.Instrumentation` e outros), e muitos seguem. Esta regra dizia antes que todo arquivo fora
de `Domain/` era plano, o que não vale hoje para os internos (D-461).

Tipo público novo não abre namespace novo sem avisar a Planejadora. Juntar as extensões num namespace
só, ou no `Microsoft.Extensions.DependencyInjection`, é o item 164, que fica para um ADR antes da `1.0`
(D-461).

## Visibilidade e API pública

- A superfície pública de cada pacote é a definida em `docs/plano/contratos.md`. Nada além
  disso nasce `public` sem avisar a Planejadora. Toda mudança pública aparece também como um diff do `PublicAPI.Unshipped.txt` do
  pacote na PR, e o build falha com `RS0016` ou `RS0017` quando a PR não o traz (D-265).
- Tudo que não precisa ser público é `internal`. Preferir `sealed` por padrão em classe que não
  foi desenhada para herança.
- Todo membro `public` tem comentário XML (`<summary>`, `<param>`, `<returns>`, `<exception>`
  quando relevante), em inglês. `GenerateDocumentationFile` é `true` em `Directory.Build.props`.

## Código

- Identificadores em inglês (D-02). `Nullable` ligado e warning é erro
  (`TreatWarningsAsErrors`). Não desligar regra de análise para passar o build sem antes
  entender por que ela disparou.
- Async com `CancellationToken` em tudo que faz I/O (inclusive persistência, HTTP, banco).
  Nome do parâmetro sempre `cancellationToken`.
- `record` para modelo de domínio imutável (`FlowTrace`, `FlowSpan`), conforme
  `docs/plano/contratos.md`.
- Toda exceção lançada **dentro** da própria instrumentação (listener, interceptor, proxy,
  middleware) é capturada e logada, nunca propagada para o código do usuário. Ver
  `.claude/rules/tracing.md`.
- Todo `Add*` de registro, novo ou alterado, é seguro de chamar mais de uma vez: `TryAdd` ou `TryAddEnumerable`, e o `configure`
  de cada chamada vale, na ordem, sobre um único objeto de opções (D-276). Chamada repetida tem teste de host real.
- Sempre usar `{}` em `if`, `else`, `foreach`, `while`, sem exceção.
- Comentário segue a regra de ouro do `CLAUDE.md`: sintoma de nome ruim, não solução. Nunca cita
  fase, etapa de plano ou número de ADR.

## Multi-targeting

- `net8.0;net10.0` em todo `.csproj` de produto (ADR-0003). Divergência de API entre os dois
  alvos isolada com `#if NET10_0_OR_GREATER`, no menor número de arquivos possível.
- Não assumir API só disponível em `net10.0` fora de um bloco `#if`.
- `net11.0` só vira alvo próprio no dia em que o código usar uma API exclusiva do 11 (ADR-0025). Até
  lá a suíte roda também no runtime 11, contra a build de `net10.0`.
