# Fase 79: os nomes e as depreciações (D-353, terceira fase da `0.8.0`)

**Estado (19/12/2026):** **entregue e fechada** (D-405). As cinco tarefas entraram e passaram na revisão da Planejadora no regime
mínimo: a 79.0 (#658, `e49b9e1`), a 79.2 (#660, `027c15e`), a 79.1 (#666, `079baa5`), a 79.4 (#671, `2563c7a`) e a 79.3
(#677, `fc12a69`) (D-397, D-398, D-401, D-403). A auditoria fechou a fase com o pacote real, e o board da Miro foi
sincronizado com `fc12a69`. A Fase 78 fechou com a folha da API da `0.8.0` no `contratos.md`, seção 4, e a
auditoria a leu inteira. Cada tarefa abaixo sai de uma linha dessa folha, e a decisão por trás de cada linha está nas D-381 a
D-387.

O escopo vem do `versao-0.8.0.md`: o item 32 (os nomes inconsistentes da API pública), o 42 (o atributo `sql` do OTLP virar
`db.query.text`), o 33 (o `Meter` estático virar `IMeterFactory`) e a remoção dos três `[Obsolete]` da `0.6.0`. Tudo o que
entra em `### Deprecated` e `### Removed` fica nesta fase, para o `CHANGELOG.md` contar a migração num lugar só. Por isso a
parte dos contadores do item 34 entra aqui, junto do 33: o `netapiflow.persistence.failures` muda de sentido na `0.9.0`, e o
anúncio é uma depreciação (D-384).

A Fase 80 vem depois, para os acréscimos nascerem já com os nomes novos.

## A ordem, por causa do teste da 77.4

O teste `NetApiFlow.Tests.Deprecation.ObsoleteMessageTests.EveryObsoleteInSrc_NamesItsReplacementAndTheVersionItLeaves`
(guarda `77-4-obsolete-names-replacement-and-version`) lê todo `[Obsolete]` do `src` e termina com `ShouldNotBeEmpty()`. O
`ShouldNotBeEmpty()` prova que o regex acha alguma coisa. O efeito colateral é que, sem nenhum `[Obsolete]` no `src`, o teste
fica vermelho sem defeito nenhum.

Hoje só existem os três da `0.6.0`. A folha tem uma depreciação nova em C#, a do `IncludePatterns` e do `ExcludePatterns`
(Tarefa 79.0). **Ela entra primeiro, e a remoção dos três é a última tarefa da fase.** Assim o teste nunca fica sem o que
conferir, e não muda.

**Na `0.9.0`,** quando as depreciações desta fase saírem, o plano daquela versão diz a ordem ou troca o `ShouldNotBeEmpty()`
por um teste do regex sobre um texto fixo com as quatro formas que a 77.4 provou, com a linha do `guards.json` mudando no
mesmo commit (D-266).

## Tarefa 79.0: o item 32, os nomes do `NetApiFlowOptions`

A folha decidiu (D-381):

1. `NetApiFlowOptions.IncludedPaths` e `ExcludedPaths`, propriedades novas de leitura, que devolvem a mesma lista de hoje.
   A palavra é a do método `IncludePaths` e da chave `NetApiFlow:IncludePaths`.
2. As antigas `IncludePatterns` e `ExcludePatterns` ganham `[Obsolete("Use IncludedPaths. It is removed in 0.9.0.")]` e o par
   com `ExcludedPaths`. Elas continuam devolvendo a mesma lista.
3. Nenhuma chave de configuração muda.
4. O resumo XML do `RetentionOptions` deixa de dizer "Retention policy". O `RetentionOptions` e o `RetentionPolicy` ficam,
   porque um é a opção e o outro é o valor que o `ITraceStore.ApplyRetentionAsync` recebe.
5. O resumo XML dos tipos públicos com data diz que a data é UTC. As 14 datas continuam `DateTime`.
6. Os namespaces, as classes de extensão, os tipos de opção e o parâmetro `until` ficam. O relatório da 78.0 provou que
   mover uma classe de extensão dá `CS0121`.

Linhas do `PublicAPI.Unshipped.txt` do núcleo: as duas propriedades novas. O XML não muda linha.

Consumidores: a API pública (o diff do `Unshipped`), o README, se ele citar as propriedades antigas, e os samples. O
`CHANGELOG.md` ganha `### Added` e `### Deprecated`.

**Pronto quando:** as duas propriedades novas existem, as antigas têm o `[Obsolete]` com a mensagem exata e devolvem a mesma
lista (um teste prova os dois caminhos), e o teste da 77.4 confere a mensagem nova.

## Tarefa 79.1: o item 33 e os contadores dos limites

A folha decidiu (D-381 e D-384):

1. O `FlowMetrics` deixa de ser estático: `internal sealed`, criado pelo `IMeterFactory` do host, registrado como singleton e
   recebido pelas quatro classes que o usam. O nome do `Meter` continua `NetApiFlow`, e o `AddNetApiFlow` chama
   `AddMetrics()`.
2. Três contadores novos, aditivos: `netapiflow.persistence.dropped` (a fila de persistência cheia),
   `netapiflow.sse.clients.refused` (o 503 do cliente SSE além do limite) e `netapiflow.sse.events.dropped` (o evento que sai
   da fila de um cliente SSE).
3. O `netapiflow.persistence.failures` continua contando também a fila cheia na `0.8.0`, para não quebrar quem alerta nele.
   O `CHANGELOG.md` anuncia em `### Deprecated` que, na `0.9.0`, ele conta só as falhas reais de gravação.
4. A tarefa confere se o `false` do `TryReserveTrace` (`FlowRecorder.cs`, perto da linha 94) é contado. Se não for, ele passa
   a contar no `netapiflow.traces.dropped`.

O SSE mora no painel, e os dois contadores do SSE são do mesmo `Meter`. O jeito de o painel chegar ao `FlowMetrics` sem
linha pública é a concessão que ele mantém (ADR-0030).

Sem linha pública. Consumidores: o README, na lista de métricas, nos dois idiomas. Os nomes das métricas são o formato do que
o app exporta, e por isso são contrato (`contratos-e-consumidores.md`).

**Pronto quando:** dois hosts no mesmo processo têm medições separadas (um teste com dois `IMeterFactory` prova), os três
contadores novos contam o estouro de cada limite num teste, o `persistence.failures` conta as duas coisas como hoje, e o
README lista as métricas novas. E um teste prova o caminho do app do usuário: um `MeterListener` que assina o `Meter` pelo
nome `NetApiFlow` continua vendo os sete contadores de hoje e os três novos depois da troca para o `IMeterFactory`. É o
caminho de quem usa o `AddMeter("NetApiFlow")` do OpenTelemetry, e o `NetApiFlow.OpenTelemetry` só cuida de traces, então
nenhum teste da casa o prova hoje. A sonda da 78.0 mostrou que funciona, e o teste a fixa.

**O custo (D-395, ajustado pela D-396).** A medida curta (`--job short`, nos três pontos da D-331, contra a `0.7.1`, com a régua da D-342) só é pedida quando a PR acrescenta trabalho ao caminho de cada requisição. Fora disso, basta o teste de alocação, que roda no CI (`StepRecordingAllocationTests` e os de `StepTests`). A auditoria confere no diff de cada PR qual dos dois casos vale. Na 79.1 vale o teste de alocação: os contadores só somam nos caminhos
de estouro, e fora deles só há um campo preenchido no construtor. A auditoria conferiu na #666 (`2b629bd`).

## Tarefa 79.2: o item 42, o `db.query.text`

A folha decidiu (D-381), no desenho B:

1. O SqlClient e o EF Core gravam, além da tag `sql`, a tag `db.query.text` na `Activity` do passo.
2. A cópia das tags para o `FlowSpan` ignora o `db.query.text` quando o `sql` existe. O `FlowSpan`, o REST, o SSE, o MCP e os
   storages continuam com `sql`.
3. O OTLP exporta os dois na `0.8.0`. Na `0.9.0`, só o `db.query.text`.
4. Nota para a `0.9.0`: a cópia não pode renomear uma tag `sql` que o próprio usuário gravou.

Sem linha pública. Consumidores: o OTLP (os testes do exportador), o README da seção OpenTelemetry e o guia do Datadog da
Fase 80, que mostra o atributo novo. O `CHANGELOG.md` ganha `### Added` e `### Deprecated`.

**Pronto quando:** um teste com o exportador prova os dois atributos no span exportado, e um teste prova que o `FlowSpan` não
ganha o `db.query.text` como tag nova.

## Tarefa 79.3: a remoção dos três `[Obsolete]` da `0.6.0`

A última tarefa da fase. Conferidos no `develop` em `d83bc66`, depois da 77.4 (#632). As três mensagens já dizem
"It is removed in 0.8.0.":

| Membro | Arquivo | Substituto |
|---|---|---|
| A classe estática `NetApiFlow` | `src/NetApiFlow/NetApiFlow.cs` | `Flow` |
| `UseNetApiFlowDashboard` | `src/NetApiFlow.Dashboard/Endpoints/NetApiFlowDashboardEndpointRouteBuilderExtensions.cs` | `MapNetApiFlowDashboard` |
| `UseNetApiFlowMcp` | `src/NetApiFlow.Mcp/Endpoints/NetApiFlowMcpEndpointRouteBuilderExtensions.cs` | `MapNetApiFlowMcp` |

Os três passaram por duas minors publicadas com o aviso, a `0.6.0` e a `0.7.0`, e o ADR-0029 deixa remover na seguinte.

O que a remoção toca:

- O `PublicAPI.Unshipped.txt` de três pacotes, o núcleo, o painel e o MCP, com as linhas `*REMOVED*`. É mudança da API
  pública, e a auditoria decide o inventário do D-318, item 3.
- O `CHANGELOG.md`, em `### Removed`, dizendo para onde ir.
- O README nos dois idiomas. Hoje o `README.md` (linha 168) e o `README.pt-BR.md` (linha 171) dizem que os nomes antigos
  continuam funcionando, e essa frase muda na mesma PR.
- Os READMEs de cada pacote, em `src/*/README.md`. Em `d83bc66` nenhum deles cita os três nomes, e a tarefa confere de novo.
- A demo e as fixtures, se citarem esses nomes. Em `d83bc66`, o único achado no `ClientApp` é um teste que exige que o estado
  vazio **não** mostre `NetApiFlow.Step`, e ele continua valendo.
- O `scripts/readme-blocks.test.mjs`, que guarda o bloco do MCP do README com `app.UseNetApiFlowMcp()`. Ele muda junto com o
  README.
- O app do `comparison`, em `tests/real-package/comparison-app/Program.cs`, que chama `UseNetApiFlowDashboard` sob um
  `#pragma warning disable CS0618`. Ele passa a chamar `MapNetApiFlowDashboard` e perde o `#pragma`. O
  `MapNetApiFlowDashboard` existe desde a `0.6.0`, então o mesmo app continua compilando contra a `0.7.1` publicada. A prova
  é o job `real-package / comparison` verde nos dois lados, e a auditoria confere.
- O `tests/NetApiFlow.IntegrationTests/ObsoleteNamesIntegrationTests.cs`, que prova o encaminhamento dos nomes antigos e sai
  com eles.
- Os apps de `tests/manual-verification/` que usam os nomes antigos (o `DashboardPackageVerification`, o
  `EfCoreFloorVerification`, o `NpgsqlCommandInsideStepVerification` e o `OptionsFromConfigVerification`) e o README da
  pasta. O app que fixa de propósito uma versão publicada antiga, como linha de base, mantém os nomes antigos. O que compila
  contra o build atual passa ao nome novo. A tarefa diz qual dos dois casos vale para cada app.
- Os samples, que hoje não usam os nomes antigos. A tarefa confere de novo.
- O site, no repositório `netapiflow-site`. A tarefa procura citações do `UseNetApiFlowDashboard`, do `UseNetApiFlowMcp` e da
  classe `NetApiFlow`. Se houver, a mudança vai no repositório do site depois do release, como nas outras versões.

Todos esses arquivos entram na seção "Consumidores do contrato" da PR.

A validação de pacote contra a baseline `0.7.1` reprova o `pack` com a remoção: `CP0001` no núcleo e `CP0002` no
`NetApiFlow.Dashboard` e no `NetApiFlow.Mcp`. A PR cria um `CompatibilitySuppressions.xml` em cada um dos três, que nomeia só o
que ela removeu, como a #481 fez (D-278, D-402). Os três saem no passo 20 do release, junto com a baseline.

**Pronto quando:** os três nomes saíram do `src`, o teste da 77.4 continua verde com a depreciação da 79.0, o `comparison`
passa nos dois lados, e o README não diz mais que os nomes antigos funcionam.

## Tarefa 79.4: a major do SourceLink no `dependabot.yml` (item 95)

Decisão do dono (D-389). O `Microsoft.SourceLink.GitHub` 11 puxa o `System.IO.Hashing` 11.0.1, que não suporta `net8.0`, e
todo build `net8.0` dos pacotes passa a imprimir um aviso (D-388). Hoje quem segura a major é o "@dependabot ignore this major
version" da #642, guardado no GitHub e fora do repositório.

1. Uma linha no bloco `ignore` do NuGet em `.github/dependabot.yml`, ao lado da do `SQLitePCLRaw*`:
   `dependency-name: "Microsoft.SourceLink.GitHub"` com `update-types: ["version-update:semver-major"]`. O patch e o minor
   continuam com o Dependabot.
2. A linha só passa a valer quando a `0.8.0` chegar à `main`, porque o `dependabot.yml` só vale na branch padrão. Até lá,
   continua valendo o comando da #642.

Sem linha pública e sem consumidor do contrato. O `.yml` conta como código, então a PR segue a regra geral e não a exceção
do D-109.

**Pronto quando:** a linha está no `dependabot.yml`, na forma do `SQLitePCLRaw*`, e o `dependencies.md` não precisa mudar,
porque já a cita.

## Fora de escopo

- Os acréscimos da folha, que são da Fase 80: o `LimitsOptions` (34), os storages (36 e 76), os contratos de borda (37 e 38),
  a versão do núcleo nos satélites (59), a exceção pública (57), a autorização (41, 31 e 23), as canceladas (88) e o trace
  lento (89).
- O item 58, que saiu da `0.8.0` (ADR-0030).
- Remover o que esta fase deprecia. Isso é da `0.9.0`.

## Critério que vale para a fase inteira

- Cada linha do `PublicAPI.Unshipped.txt` que a fase muda está prevista na folha da API do `contratos.md`.
- Toda depreciação nova diz o substituto e "It is removed in 0.9.0.", e o teste da 77.4 a confere.
- O `CHANGELOG.md` tem as entradas de `### Added`, `### Deprecated` e `### Removed` da fase.
- O board da Miro: cada PR diz se é afetado (`board-miro.md`). A Tarefa 79.1 é candidata, se o diagrama mostrar as métricas.
- O congelamento da `0.8.0` continua valendo (`versao-0.8.0.md`).

## Versionamento e fluxo

- `0.8.0`. Uma PR por tarefa, de `feature/*` ou `chore/*` a partir do `develop`, na ordem 79.0, 79.2, 79.1 e 79.3. A 79.2 vem antes
  da 79.1 para o guia do Datadog (Tarefa 80.9) começar mais cedo, dentro do trial, e a 80.9 entra na fila logo depois da
  79.2 (D-390). A 79.1 e a 79.2 não dependem uma da outra, e a 79.3 espera as três. A 79.4 não depende de nenhuma e entra quando a fila deixar, antes
  do fechamento da fase.
- A Executora abre a PR e para. O merge é da auditoria (D-198).
- O fechamento da fase é da auditoria, com o pacote real, como na Fase 77.

## Relatório final

O que entrou em cada tarefa, com o PR e o squash. As linhas do `PublicAPI` que mudaram, por pacote. As entradas do
`CHANGELOG.md`. O resultado do `comparison` na 79.3. O que ficou de fora, e por quê.
