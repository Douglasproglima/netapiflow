# ADR-0030: os storages deixam a concessão do núcleo, e o painel a mantém

## Status
Aceito (19/12/2026, D-379)

## Discussion
[#651](https://github.com/Douglasproglima/netapiflow/discussions/651)

## Contexto

O núcleo dá `InternalsVisibleTo` a dez assemblies. Sete são projetos de teste e ficam. As outras três são pacotes publicados:
o `NetApiFlow.Dashboard`, o `NetApiFlow.Storage.PostgreSql` e o `NetApiFlow.Storage.SqlServer`. Dois itens do roadmap pediam
para tirá-las: o 57 ("tirar dois `InternalsVisibleTo` do núcleo", os dos storages) e o 58 ("tirar o `InternalsVisibleTo` do
painel"). Os dois estão na `0.8.0`, a versão da API (D-353).

O roadmap supunha um custo pequeno. Os storages usariam do núcleo só o `IntervalLogLimiter`, e o painel só o `FlowRecorder` e
o `ActiveTrace`, para leitura. A Tarefa 78.1 mediu de outro jeito. Numa sonda, a Executora tirou as três concessões e compilou
até zerar os erros, porque o primeiro `dotnet build` esconde parte da lista (o relatório está na PR #645).

- **Os dois storages usam cinco tipos internos**, os mesmos nos dois: o `IntervalLogLimiter`, o `PersistenceRetryInterval`, o
  `RouteTemplateNormalizer` e os decoradores `SchemaMissingTraceStore` e `SchemaMissingDeployAnnotationStore`. A auditoria
  conferiu os cinco no `develop` em `1a53773`.
- **O painel usa seis itens internos**, e dois deles escrevem no núcleo: o `ClearActiveTraces()`, que o `DELETE /traces`
  chama, e a propriedade `DashboardBasePath`, que o painel preenche para o núcleo nunca rastrear as rotas dele. A auditoria
  conferiu as duas escritas.

Uma coisa separa os dois casos. Um storage é uma implementação do `ITraceStore`, e terceiros escrevem as deles: o
`InMemoryTraceStore` e os dois storages SQL são a referência. Se os nossos precisam de um tipo interno para funcionar, um
storage de terceiro não consegue fazer o mesmo. O painel não é um ponto de extensão. Ninguém escreve outro painel contra o
`FlowRecorder`, e ele é publicado junto com o núcleo, pedindo a versão exata dele (D-231).

## Evidência

- O relatório da 78.1, na PR #645, com a lista dos cinco tipos e dos seis itens, arquivo e linha.
- A exceção `TraceStoreSchemaMissingException` é capturada pelo painel (`DashboardApiEndpoints.cs`, linhas 75 a 80) para
  responder o 503 do `schema.sql`, e é lançada pelo núcleo e pelos storages. Ela precisa ser um tipo só.
- O `RouteTemplateNormalizer` produz a `route_key` que o storage grava e compara. Ela tem de sair igual à do núcleo, senão o
  filtro por rota erra sem aviso.
- Para tirar a concessão do painel, a superfície pública ganharia cerca de dez linhas: uma interface de leitura das traces
  vivas, um membro de escrita para o `DELETE /traces`, o `DashboardBasePath`, o `ShouldTrace` do Runner e o normalizador.
- O contrato do `DELETE /traces` (`contratos.md`) diz que ele limpa o `ITraceStore` e as traces em andamento do
  `FlowRecorder`.

## Decisão

**1. Os storages deixam a concessão do núcleo.** As duas linhas `InternalsVisibleTo` dos storages saem do `AssemblyInfo.cs`
do núcleo, na Fase 80.

- A `TraceStoreSchemaMissingException` passa a ser pública e muda do namespace `NetApiFlow.Storage`, hoje só interno, para o
  `NetApiFlow`, ao lado do `ITraceStore`. A API pública não ganha um quarto namespace (decisão da 78.0). Um storage de
  terceiro pode lançá-la e ganha o mesmo 503 do painel.
- Os cinco tipos internos que os storages usam (`IntervalLogLimiter`, `PersistenceRetryInterval`, `RouteTemplateNormalizer`,
  `SchemaMissingTraceStore` e `SchemaMissingDeployAnnotationStore`) ficam `internal` dentro de cada storage. O jeito preferido é um arquivo-fonte só, compilado nos
  três projetos por `<Compile Include="..." Link="..." />`, porque assim não há deriva entre as cópias.
- Se um arquivo ligado puxar outro tipo interno do núcleo, a Executora para e relata.
- Se o `NetApiFlow.Storage.Tests`, que recebe concessão do núcleo e dos dois storages, falhar com `CS0433` por ver dois tipos
  com o mesmo nome, cada storage fica com uma cópia no próprio namespace. Nesse caso, um teste compara, numa tabela de
  templates, a saída do normalizador de cada storage com a do núcleo.

**2. O painel mantém a concessão.** Decisão do dono, em 19/12/2026, à pergunta da auditoria: o item 58 sai da `0.8.0` e volta ao
roadmap como não planejado, com o custo medido. Nenhuma linha pública nova, e o `DELETE /traces` mantém o contrato.

**3. A regra que fica.** Um pacote publicado só recebe `InternalsVisibleTo` do núcleo se cumprir as duas condições:

- ele não é a implementação de referência de um ponto de extensão que terceiros também implementam;
- ele pede o núcleo na versão exata do mesmo release (D-231).

O painel cumpre as duas. Os storages não cumprem a primeira.

**As linhas previstas do `PublicAPI.Unshipped.txt` do núcleo, na Fase 80:** a da classe
`NetApiFlow.TraceStoreSchemaMissingException` e as dos membros públicos que o analisador listar. Hoje são três constantes
(`DataKey`, `ProblemType` e `MessageForTheUser`) e o construtor que recebe a exceção de dentro. A Fase 80 confere a lista ao codar, e a auditoria decide pelo D-318, item 3. Nenhum outro pacote
ganha linha.

| Opção para o painel | Resultado |
|---|---|
| **A. Manter a concessão** | **Escolhida pelo dono** |
| B. Uma superfície pública de cerca de dez linhas, com um membro de escrita à parte para o `DELETE /traces` | Descartada: duas linhas deixariam um terceiro escrever no núcleo, para um ganho só de organização |
| C. O `DELETE /traces` só chama o storage | Descartada: muda o contrato, e as traces recém-concluídas continuariam abertas por link |
| D. O recorder limpa o próprio buffer quando a retenção zera o storage | Descartada: dá ao `ApplyRetentionAsync` um efeito colateral escondido |

## Consequências

Quem escreve um storage passa a ter a mesma ferramenta que os nossos para o caso do banco sem tabelas: lança a
`TraceStoreSchemaMissingException`, e o painel responde 503 com a explicação. Hoje só os storages da casa conseguem isso.

Os storages ficam com uma cópia interna, ou um arquivo ligado, de cinco tipos pequenos. É código repetido de propósito. A
alternativa seria pôr na API pública o limitador de log e o normalizador de rotas, que ninguém de fora deveria usar.

O painel continua acoplado aos internos do núcleo. Uma mudança interna no `FlowRecorder` pode quebrar o painel, e quem pega
isso é a compilação do próprio repositório, porque os dois saem juntos e na versão exata. Se um dia o painel virar ponto de
extensão, ou se alguém pedir para ler as traces vivas de fora, o item 58 volta com o desenho medido na 78.1.

O item 31 do roadmap ("unificar o `DashboardAccessGate` e o `McpAccessGate`") pode pedir uma concessão ao MCP. A regra do
item 3 da decisão diz quando isso é aceitável, e a decisão é da 78.2.

## Errata

**19/12/2026, D-388.** O texto aceito dizia "os outros quatro tipos" e listava cinco nomes. A auditoria mediu no `develop`: os
storages usam os cinco, e não usam a `TraceStoreSchemaMissingException` diretamente, porque quem a lança são os dois
decoradores. A contagem foi corrigida para cinco. A decisão não muda.

**19/12/2026, D-404.** O `CS0433` apareceu na Tarefa 80.0: o `NetApiFlow.Storage.Tests` vê os internos dos dois storages e usa os
tipos ligados pelo nome, e são 12 erros por TFM em cinco arquivos de teste. O texto aceito previa, nesse caso, uma cópia por
storage no próprio namespace, com um teste que as compara. A saída é outra, e fica toda no projeto de teste: os
`ProjectReference` dos dois storages no `NetApiFlow.Storage.Tests` ganham `Aliases="global,pg"` e `Aliases="global,sql"`, e
só os nomes ambíguos, nos arquivos que os usam, levam o `pg::` ou o `sql::`. O código de produção continua com um arquivo-fonte
só, que é o motivo da decisão 1 (sem deriva entre as cópias), e o teste de comparação deixa de ser preciso. A cópia por storage
volta a valer só se o `extern alias` não resolver. A decisão não muda.
