# Fase 77: a rede antes da migração (D-353, primeira fase da `0.8.0`)

**Estado (03/12/2026):** a `0.7.0` saiu (D-365), e a Planejadora conferiu este arquivo contra o `develop` do release, em
`a886843`, o back-merge. A PR sai do draft depois do aviso à auditoria, que o lê antes de a fase abrir.

A `0.8.0` é a versão da API: o grupo B inteiro, com a migração de uma vez (D-353). Esta fase vem antes de qualquer renome. Ela
põe a rede que torna a migração segura: o `EventId` fixo de cada log, o teste que confere a mensagem de todo `[Obsolete]`, o
`detect-changes` que não roda o pacote real à toa, os testes que falham sem motivo sob carga e o job `visual-quality` que
prova o detector de verdade (item 82, D-362). O item 75, uma frase do README, entra junto por ser pequeno (D-353). O item
83, o passo do SqlClient direto que o cliente cancela e fica `Error`, é o primeiro item da `0.8.0`, por decisão do dono
(D-364), e a Executora o faz antes das outras tarefas.

**Esta fase não muda a API pública.** Nenhuma linha nova ou removida no `PublicAPI`. As mensagens dos três `[Obsolete]` mudam, e
eles só saem na Fase 79.

## Os achados e o que a Planejadora conferiu

Conferido no `develop` em `61cac10`, em 02/12/2026, e de novo no `develop` em `a886843`, o back-merge da `0.7.0`, em
03/12/2026. Os números de linha abaixo são os do `a886843`.

| # | Item do roadmap | Conferi |
|---|---|---|
| 74 | Fixar o `EventId` e o `EventName` de cada `LoggerMessage` do `src` com o valor que o gerador produz hoje, e um teste que falha se um nascer sem `EventId`. O Serilog e os logs do OpenTelemetry exportam os dois, e quem monta alerta ou filtro usa os dois. Na #541, um renome de método trocou `DashboardWouldAnswer401` (`1424307601`) por `DashboardWouldBeChallenged` (`1166760198`) sem ninguém ver | São 35 atributos `[LoggerMessage]` em 22 arquivos de `src/`, e nenhum fixa o `EventId` nem o `EventName`, no `a886843` como no `61cac10`. O roadmap dizia 33, e dois entraram depois. Sem o `EventId`, o gerador o calcula a partir do nome do método, e por isso um renome o troca |
| 77 | O `detect-changes` do `ci.yml` compara a ponta do `develop` com a head da PR, e não a merge-base. Quando a branch nasce antes de um merge de código no `develop`, uma PR só de `.md` deixa de ser `docs_only` e roda o pacote real à toa (a #557) | O passo `Determine if only docs changed` faz `git diff --name-only "$BASE_SHA" "$HEAD_SHA"`, com dois argumentos, e no `pull_request` o `BASE_SHA` é o `pull_request.base.sha`. O checkout já usa `fetch-depth: 0`. No `push`, o par é o `before` e o `after`, e ali a comparação direta está certa |
| 75 | A frase do README sobre o `OpenTelemetry.Instrumentation.AspNetCore` 1.21.0 no `net8.0` diz que "NuGet warns". Quem avisa é o build, pelo `.targets` do próprio pacote (`buildTransitive`, `warning :` sem código), e o `restore --force` não imprime nada. O "app stops answering" vale para a mistura com o SDK 1.20.1, que o `NetApiFlow.OpenTelemetry` traz | A frase está no `README.md`, perto da linha 1060 ("NuGet warns that it does not support `net8.0`"), e no `README.pt-BR.md`, perto da 1073 ("o NuGet avisa que ele não suporta `net8.0`"). O back-merge da `0.7.0`, com a #610 e a #612, mudou o README, mas não esta frase. O conselho, de não usar a 1.21.0 no .NET 8, está certo, e a página do pacote (`src/NetApiFlow.OpenTelemetry/README.md`) também |
| 11 | Testes sensíveis a timing sob carga de CI, seis ocorrências: a D-54 (`TracingIntegrationTests.Request_WithTaskWhenAll_ParallelSpansHaveCorrectParent`), a D-125 (`TailSamplingIntegrationTests.GetArchitecture_WithTailSamplingEnabled_...`), a D-127 (o spike do Npgsql), o `CancellationClassificationIntegrationTests.ClientDisconnectingMidRequest_CompletesTraceAsCancelled`, um teste Angular não identificado e o `DashboardSseTests.Stream_WithConcurrentTraces_NeverMixesEventsAcrossTraces` (run `45718648579`) | Li o item e as três decisões. Os cinco testes de .NET existem com o nome de hoje: o `TracingIntegrationTests.Request_WithTaskWhenAll_ParallelSpansHaveCorrectParent`, o `TailSamplingIntegrationTests.GetArchitecture_WithTailSamplingEnabled_ReflectsOnlyPersistedExecutions_DroppedFastSuccessPathNeverAppears`, o `CancellationClassificationIntegrationTests.ClientDisconnectingMidRequest_CompletesTraceAsCancelled` e o `DashboardSseTests.Stream_WithConcurrentTraces_NeverMixesEventsAcrossTraces`, os quatro em `NetApiFlow.IntegrationTests`, e o `NpgsqlInteropSpikeTests.Spike_RawNpgsqlWithoutEntityFrameworkCore_ReportsParentOfNativeActivity` da D-127, que mantém o namespace `NetApiFlow.NpgsqlInteropSpike` e mora em `NetApiFlow.Npgsql.IntegrationTests`. O teste Angular continua sem nome |
| Sem item | O teste de guarda do ADR-0029, pedido da auditoria (D-353): todo `[Obsolete]` do `src` diz na mensagem a versão em que o membro sai | Há três `[Obsolete]` no `src`, os da `0.6.0`, e os três dizem só "Use ...": `NetApiFlow.cs:6` ("Use NetApiFlow.Flow."), o `UseNetApiFlowDashboard` (`NetApiFlowDashboardEndpointRouteBuilderExtensions.cs:58`) e o `UseNetApiFlowMcp` (`NetApiFlowMcpEndpointRouteBuilderExtensions.cs:36`). O dono decidiu que saem na `0.8.0` (D-353) |
| 83 | Com o SqlClient direto, o passo que o cliente cancela fica `Error`, e não `Cancelled`, porque o driver avisa o cancelamento com uma `SqlException`. A auditoria mediu com SQL Server real, nos drivers `5.2.2` e `6.1.8` (D-363). O dono o pôs como o primeiro item da `0.8.0` (D-364) | Li no `develop` em `48f8a66` e de novo no `a886843`, com as mesmas linhas. O `SqlClientCommandListener` fecha o passo com `step.MarkError(exception)` no evento de erro do comando (`SqlClientCommandListener.cs`, perto da linha 176). O `FlowStep.MarkError` só põe a marca de cancelamento quando a exceção é `OperationCanceledException` (`FlowStep.cs`, perto da linha 86). O `FlowActivityListener` só classifica `Cancelled` com essa marca e com o `ClientAbortedTheRequest` (perto das linhas 290 a 292). A `SqlException` não passa no primeiro teste. **Não conferi** o que o driver põe na exceção quando o token é cancelado, nem o caminho do EF Core com SQL Server |
| 82 | O job `visual-quality` do CI sempre termina verde e não prova o portão de contraste e texto pequeno (D-76). O dono o pôs nesta fase ("Aprovado, concordo", D-362) | No `ci.yml`, o job roda o sample vivo em `Development`, faz três requisições e chama o `npx impeccable detect --github` duas vezes, em `390x844` e no tamanho padrão, contra seis URLs. As duas chamadas terminam com `\|\| true`. Nenhuma troca o tema, e a primeira URL é o `/flow?trace=`, que o painel redireciona para o `/flow/?trace=` (`design-quality.md`). O job só roda quando o `ClientApp` muda (`clientapp_changed`). O roteiro `detect-matrix.mjs` do D-288 já faz o trabalho, medido com o Edge no Windows |

## Ponto de parada

- **O `EventId` fixo é o número que o gerador produz hoje, nunca um número novo.** Um número novo seria uma mudança para quem já
  filtra. O valor de referência é o da `v0.7.0` publicada. Se um método mudou de nome entre a `0.7.0` e a abertura da fase, a
  Executora para e relata, porque aí o valor publicado e o de hoje diferem.
- **Se o analisador do `PublicAPI` pedir uma linha por causa da mensagem de um `[Obsolete]`,** a Executora para e relata. A
  fase não muda a API pública.
- **O item 11 não troca uma espera por outra maior.** Um teste instável se corrige pela causa (a ordem, a sincronização, o
  relógio do teste), ou fica registrado como não reproduzido. Aumentar um timeout ou um `Task.Delay` para o teste passar não
  conta como conserto. Se a causa estiver no código de produto, e não no teste, a Executora para e relata, porque aí é defeito
  e entra pela regra do hotfix ou da minor (D-205).
- **O item 83 não decide pelo texto da mensagem.** O texto é do driver e pode mudar com a versão ou com o idioma. O critério
  usa o que a exceção carrega (o tipo, o `Number`, a `Class`, o `InnerException`) mais o `ClientAbortedTheRequest`. Se nada além da mensagem separar o cancelamento de um erro de verdade,
  a Executora para e relata, e a Planejadora decide se o `ClientAbortedTheRequest` sozinho basta.

## Tarefa 77.0: o `EventId` fixo (item 74)

1. **Reproduzir antes:** um teste que lista os pares de `EventId` e `EventName` de todos os `LoggerMessage` do `src` e os
   compara com uma lista guardada no teste. Antes da mudança, um renome de método muda o par e o teste não existe. Com o teste,
   renomear um método numa branch de prova deixa o teste vermelho. A PR mostra esse vermelho.
2. **O que muda:** cada `[LoggerMessage]` do `src` ganha o `EventId` e o `EventName` explícitos, com os valores que o gerador
   produz para a `v0.7.0` publicada. O código gerado (o `LoggerMessage.g.cs` do `obj/`) mostra o par de cada método.
3. **O teste de nascimento:** um `LoggerMessage` novo, sem `EventId`, falha o teste. Como o teste enxerga o atributo é da
   Executora: se o atributo não chegar ao assembly compilado, o teste lê o código-fonte de `src/`.
4. **Os consumidores:**
   - o app do usuário vê os mesmos pares da `0.7.0`, e de agora em diante um renome interno não os troca;
   - o `CHANGELOG.md` ganha uma linha em `### Changed` dizendo isso;
   - o README não tem `EventId` hoje, e não muda;
   - o MCP, o painel, a demo, os samples, a API pública, o site e o board não mudam.
5. **A guarda:** a linha no `guards.json` cita o teste dos pares, com o vermelho do renome de prova.

**Pronto quando:** os 35 `[LoggerMessage]`, ou o número do dia, têm o `EventId` e o `EventName` explícitos, iguais aos da
`v0.7.0`. O teste dos pares e o de nascimento passam, e o vermelho do renome de prova está na PR.

## Tarefa 77.1: o `detect-changes` pela merge-base (item 77)

1. **Reproduzir antes:** o caso da #557. Uma branch nasce, um merge de código entra no `develop`, e a branch muda só um `.md`.
   Com o diff de dois argumentos, o `docs_only` sai `false`.
2. **O que muda:** no `pull_request`, o diff é a partir da merge-base (`"$BASE_SHA...$HEAD_SHA"`). O `push` fica como está.
   O caminho sem `BASE_SHA` utilizável, que trata tudo como build completo, também fica.
3. **Os consumidores:** o mapa de cobertura do CI. Uma PR de código continua com o próprio código no diff, então nenhum check
   que devia rodar deixa de rodar. A PR prova os dois lados: uma PR só de `.md` com um merge de código no meio sai
   `docs_only=true`, e uma PR de código sai `docs_only=false`. O produto, a demo, o painel e o board não mudam.
4. **A guarda:** se o cálculo sair do YAML para um script em `scripts/`, um teste do tipo `node-test` (item 71) prova o caso
   da #557, com a linha no `guards.json`. Se ficar no YAML, a PR diz por que não tem guarda (D-266).

**Pronto quando:** uma PR só de documentação, aberta antes de um merge de código no `develop`, sai `docs_only=true`, e uma PR
de código continua rodando o pacote real. Os dois casos têm o log do `detect-changes` na PR.

## Tarefa 77.2: a frase do "NuGet warns" (item 75)

1. **O que muda:** a frase do `README.md`, perto da linha 1060, e a do `README.pt-BR.md`, perto da 1073, passam a dizer que
   quem avisa é o build, e que a aplicação para de responder na mistura com o SDK 1.20.1, que o `NetApiFlow.OpenTelemetry`
   traz (o README diz isso, perto da linha 1044). O conselho continua o mesmo: não usar a 1.21.0 no .NET 8.
2. **Os consumidores:** o README, sem bloco de código mudado, nos dois idiomas e sem travessão. A página do pacote já está
   certa. O site, se tiver a frase, a Executora aponta, e a mudança dele é do passo do site do release.
3. **A guarda:** não tem, porque é a precisão de uma frase. A PR diz isso.

**Pronto quando:** as duas frases dizem o que o build faz e em que caso a aplicação para, e quem lê chega ao mesmo conselho.

## Tarefa 77.3: os testes sensíveis a timing (item 11)

1. **Antes de tudo:** os cinco de .NET existem com o nome de hoje (a tabela de cima). Falta o teste Angular, se der para
   achá-lo pelo histórico do CI.
2. **Reproduzir:** cada um sob carga, rodado muitas vezes seguidas, com o número de rodadas e de falhas na PR. Os testes de
   .NET nos dois TFMs.
3. **Cada um termina de um de dois jeitos:** a causa achada e corrigida no teste, com as rodadas antes e depois; ou "não
   reproduzido em N rodadas", com o N. Nenhum fica com uma espera maior no lugar da causa.
4. **Os consumidores:** só os testes. O produto não muda, e se mudar, vale o ponto de parada.
5. **A guarda:** o próprio teste corrigido já roda no CI. A linha no `guards.json` entra para o que tiver um defeito de teste
   visto falhando antes, e a PR diz o motivo dos que não têm.

**Pronto quando:** cada um dos seis tem um dos dois finais, com os números na PR.

## Tarefa 77.4: o teste de guarda do `[Obsolete]` (ADR-0029)

1. **Reproduzir antes:** um teste que lê todo `[Obsolete]` do `src` e exige, na mensagem, o substituto e a versão em que o
   membro sai. Hoje os três da `0.6.0` falham, porque dizem só "Use ...".
2. **O que muda:** as mensagens dos três passam a dizer a versão em que saem, a `0.8.0`, e continuam dizendo o substituto. A
   Fase 79 os remove. Até lá, o teste vale para toda depreciação nova da Fase 79.
3. **Os consumidores:** a mensagem do aviso de compilação de quem ainda usa os nomes antigos, que passa a dizer a versão. O
   `CHANGELOG.md` não ganha linha agora, porque a remoção entra em `### Removed` na Fase 79. A API pública, pelo ponto de
   parada, não muda.
4. **A guarda:** a linha no `guards.json` cita o teste, com o vermelho das três mensagens antigas.

**Pronto quando:** o teste passa com as três mensagens novas, e o vermelho das antigas está na PR.

## Tarefa 77.5: o `visual-quality` que prova o detector (item 82, D-362)

1. **Reproduzir antes:** uma PR de prova com um texto abaixo de 11 px ou um contraste abaixo de 4,5:1 numa tela. Com o job de
   hoje, ela fica verde. A PR mostra esse verde falso.
2. **O que muda:** o job constrói a demo (`npm run build:demo`), a serve e roda o detector pelo roteiro do D-288 ou por um
   script em `scripts/` que faça o mesmo:
   - os dois temas e os dois tamanhos (`1440x900` e `390x844`), emulados por CDP;
   - a sonda de cada execução (`design-quality.md`): sem ela, a execução é inválida, e o job falha;
   - o alvo é a URL final, sem o redirecionamento do `/flow?trace=`;
   - o job falha só em `low-contrast` e `undersized-ui-text` (D-76), e os outros achados aparecem como aviso no resumo;
   - uma falha do navegador no CI, como a porta de depuração que não abre, se reexecuta, e não se cala com `|| true`. Se a
     reexecução também falhar, o job falha.
   O roteiro do D-288 foi medido com o Edge no Windows. No runner do ubuntu, a Executora diz qual navegador usa e prova a
   sonda nele.
3. **Os consumidores:** o mapa de cobertura do CI. O job continua rodando só quando o `ClientApp` muda. O produto, a demo,
   o README e o site não mudam. Tornar o job obrigatório na proteção do `develop` é da auditoria com o dono
   (`git-workflow.md`), e a PR só pergunta. Depois do merge, a Planejadora atualiza o `design-quality.md` para dizer que o CI
   prova o portão.
4. **A guarda:** se a decisão de falhar sair para um script em `scripts/`, um teste `node-test` prova que um `low-contrast`
   falha e um `ai-color-palette` não, com a linha no `guards.json`. Se não sair, a PR diz por que não tem guarda (D-266).

**Pronto quando:** o job fica vermelho na PR de prova, com um `low-contrast` ou um `undersized-ui-text`, e verde no
`develop`. Cada execução tem a sonda, e nenhum `|| true` sobra no passo do detector.

## Tarefa 77.6: o cancelamento pelo cliente no SqlClient direto (item 83, D-364)

A primeira tarefa a abrir PR, por decisão do dono. A 73.6 fez o passo que o cliente cancela sair `Cancelled` quando ele para
com uma `OperationCanceledException`. O SqlClient direto ficou de fora, porque o driver avisa com uma `SqlException`, e o
README da `0.7.0` diz isso.

1. **Reproduzir antes:** um teste no `NetApiFlow.SqlClient.IntegrationTests`, com SQL Server real, em que o cliente aborta a
   requisição no meio de um comando lento (um `WAITFOR DELAY`, por exemplo). Hoje o passo do comando sai `Error`. A PR mostra
   esse vermelho e diz o que o driver entrega no evento de erro: o tipo da exceção, o `Number`, a `Class` e o
   `InnerException`, no `6.1.8` e no piso que o listener lê (o `6.0`).
2. **O que muda:** o passo do comando que falha depois de o cliente abortar a requisição sai `Cancelled`, com a mesma regra
   da 73.6: os passos acima dele também viram `Cancelled`, a não ser que um irmão tenha falhado de verdade, e o erro não
   conta na contagem do componente. Um erro de banco de verdade, sem o cliente ter abortado, continua `Error`. O critério
   segue o ponto de parada: nada de comparar o texto da mensagem.
3. **Os consumidores:**
   - o stream SSE: o span passa a sair como `SpanCompleted`, não `SpanFailed`;
   - o MCP: as ferramentas que devolvem o status do passo e a contagem de erro do componente;
   - o painel: já desenha o "Cancelado" da 73.6, e o gate do front basta;
   - o README, nos dois idiomas: a frase da `0.7.0` que diz que o SqlClient direto fica `Error` muda;
   - o job do pacote real: um cenário permanente com o cliente abortando um comando do SqlClient no SQL Server, porque o
     achado se reproduz de fora (`contratos-e-consumidores.md`). Na comparação com a `0.7.0` publicada, a diferença do
     status entra no `expected-differences.json`, com a frase dela no `CHANGELOG.md` (D-310 e D-315);
   - a demo e o site não mudam, porque a demo não tem um passo do SqlClient cancelado.
   A Executora confere também o mesmo cenário pelo EF Core com SQL Server. Se ele já sai `Cancelled`, a PR diz. Se sai
   `Error`, a Executora para e relata, e a Planejadora decide se entra nesta tarefa ou vira item novo.
4. **A guarda:** a linha no `guards.json` cita o teste do passo 1, com o vermelho de antes.

**Pronto quando:** o teste com SQL Server real sai `Cancelled` com o cliente abortando e `Error` com um erro de banco de
verdade, o cenário novo do pacote real passa, e o README e o `CHANGELOG.md` dizem o mesmo que o código.

## Fora de escopo

- Qualquer renome, depreciação ou membro novo da API pública: são as Fases 79 e 80.
- Os itens 79 e 80 do roadmap, fora da `0.7.0` pelo congelamento e sem decisão para a `0.8.0`.

## Critério que vale para a fase inteira

- `dotnet build`, `dotnet test` e `dotnet format` limpos nos dois TFMs, e o AOT sem aviso `IL`.
- Nenhuma linha nova ou removida no `PublicAPI`.
- Cada tarefa com a tabela "Consumidores do contrato" no corpo da PR (`contratos-e-consumidores.md`).
- Cada correção com a linha no `guards.json`, ou o motivo de não ter (D-266).
- `CHANGELOG.md`, em inglês: `### Changed` para o `EventId` fixo e para o passo do SqlClient direto que o cliente cancela
  (83), que muda a contagem de erro do componente, como a 73.6. O item 77, o 11 e o 82 não mudam nada para quem instala.

## Versionamento e fluxo

- `0.8.0`. A fase abre depois de a `0.7.0` sair e de a auditoria ler este arquivo. Uma PR por tarefa, ou duas tarefas pequenas
  juntas (a 77.2 com a 77.4, por exemplo). Commits pequenos, em inglês, uma linha, sem linha de coautor. Abrir a PR e parar.
- O congelamento da `0.8.0` vale desde a abertura (`versao-0.8.0.md`).
- A auditoria fecha a fase com o pacote real antes de a Fase 78 abrir.

## Relatório final

O que o SqlClient entrega no cancelamento, o teste vermelho e o verde do item 83 e o cenário novo do pacote real. A lista dos
pares de `EventId` e `EventName` fixados. O log do `detect-changes` nos dois casos. As duas frases novas do README.
O final de cada um dos seis testes, com as rodadas. As três mensagens novas dos `[Obsolete]`. O run vermelho e o verde do
`visual-quality`, com a sonda de cada execução.
