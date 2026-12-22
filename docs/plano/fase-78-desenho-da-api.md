# Fase 78: o desenho da API, sem código de produto (D-353, segunda fase da `0.8.0`)

**Estado (19/12/2026):** entregue e fechada (D-388). Os sete relatórios da Executora estão como comentário na PR #645, e a
folha da API da `0.8.0` entrou no `develop` com ela (squash `03fdfe0`). As decisões estão nas D-381 a D-387, e o ADR-0030 e o
ADR-0031 foram aceitos pelo dono (D-379, D-380). A auditoria leu a folha inteira antes do merge.

A `0.8.0` é a versão da API e a única migração de uma vez (D-353). Esta fase desenha a API nova inteira antes de qualquer
código da Fase 79 e da Fase 80. Assim, uma fase não renomeia o que a seguinte renomearia de novo. **Esta fase não escreve
código de produto,** e nenhum `PublicAPI.*.txt` muda nela.

O que sai dela:

- o `contratos.md` com a folha da API da `0.8.0`: cada membro novo, renomeado, depreciado e removido, e cada contrato de borda
  que muda, com o caminho do ADR-0029 para cada um;
- dois ADRs, como pede o `versao-0.8.0.md`: o ADR-0030, a superfície pública no lugar dos `InternalsVisibleTo` (itens 57 e
  58), e o ADR-0031, o painel numa API só com JWT (item 23);
- o critério de "explicar o trace lento" (item 89, D-369), e o contrato dele, se o cálculo for no servidor;
- a lista das linhas que cada `PublicAPI.Unshipped.txt` vai ganhar nas Fases 79 e 80. Cada linha nova dispara o inventário
  do D-318, item 3, e a auditoria decide.

## Quem faz o quê

O molde é a Tarefa 73.5, o desenho do status `Cancelled` do span: um relatório, sem código de produto, e a decisão depois.

- **A Executora levanta e prova.** Cada tarefa abaixo pede um inventário com o arquivo e a linha, e as sondas que respondem
  às perguntas dela. Uma sonda que precise de código fica num worktree descartável, numa branch local `spike/78-*`. Se a
  auditoria pedir para ver, a branch vai ao remoto sem PR, e sai no fim da fase (`temporary-files.md`).
- **Cada relatório é um comentário na PR de docs da Planejadora** (D-367). Na abertura da fase, a Planejadora abre em draft
  a PR do `contratos.md`, e cada relatório da Executora vira um comentário nela. Fica público, como as Discussions dos ADRs,
  e nada nele é sigiloso, porque é análise de código. A Executora manda à auditoria e à Planejadora só o link do
  comentário. A auditoria dá a visão dela no mesmo fio, e a Planejadora decide e escreve.
- **A Planejadora decide e escreve** o `contratos.md`, os dois ADRs e o registro em `decisoes.md`. O que for decisão de
  produto vai ao dono, pela auditoria.
- **Os ADRs nascem como `Proposto`.** O dono os aceita, como aceitou o ADR-0029 (D-327), e cada ADR aceito ganha a sua
  Discussion (`planning.md`).
- **A auditoria lê o desenho inteiro** antes de a Fase 79 abrir.

## Os achados e o que a Planejadora conferiu

Conferido no `develop` em `e26557a`, em 03/12/2026. A Executora refaz cada número no `develop` da abertura.

| # | Item do roadmap | Conferi |
|---|---|---|
| 32 | Namespaces espalhados e nomes inconsistentes na API pública (`IncludePatterns` e `IncludePaths`, `Retention*`, `DateTime` e `DateTimeOffset`) | O `PublicAPI.Shipped.txt` do núcleo tem 501 linhas, e os dos outros oito pacotes, de 5 a 20. **Não conferi** cada nome do item, nem quantos namespaces o núcleo usa |
| 42 | O atributo `sql` do OTLP virar `db.query.text`, o nome da convenção do OpenTelemetry | A tag `sql` não é só do OTLP. O `SqlClientCommandListener` (linha 150), o `FlowDbCommandInterceptor` do EF Core (linha 144) e o `FlowActivityListener` (linha 425) a gravam no passo, e o passo vai para o REST, o SSE, o MCP e os storages. O `db.query.text` já é o nome que o núcleo lê do Npgsql (`NpgsqlActivityTagNames.cs:8`). **Não conferi** quem lê a tag `sql` |
| 33 | O `Meter` estático virar `IMeterFactory` | O `FlowMetrics` é `internal static` (`FlowMetrics.cs:5`), com o `MeterName` `"NetApiFlow"` (linha 7), um `Meter` estático (linha 9) e quatro contadores. Hoje não há linha pública |
| 57 | Tirar os dois `InternalsVisibleTo` do núcleo para os storages. O roadmap diz que eles só usam o `IntervalLogLimiter` | O `AssemblyInfo.cs` do núcleo dá a concessão aos dois storages nas linhas 11 e 12. O `IntervalLogLimiter` aparece em três arquivos de cada storage (`*TraceStore`, `*DeployAnnotationStore` e `*SchemaVerifier`). **Não conferi** se eles usam mais algum tipo interno |
| 58 | Tirar o `InternalsVisibleTo` do painel, com uma interface pública pequena e só de leitura sobre as traces vivas | A concessão está na linha 5 do `AssemblyInfo.cs`. O painel lê o `FlowRecorder` em `DashboardApiEndpoints.cs` (o `GetActiveTraces()` na linha 146 e o `GetPublishedActiveTrace` nas linhas 165 e 183), **e também escreve:** o `DELETE /traces` chama o `ClearActiveTraces()` na linha 240. Uma interface só de leitura não cobre esse uso |
| 31 | Unificar o `DashboardAccessGate` e o `McpAccessGate` | As duas cópias estão em `NetApiFlow.Dashboard/Endpoints/DashboardAccessGate.cs` e `NetApiFlow.Mcp/Endpoints/McpAccessGate.cs`. O roadmap supôs que o núcleo daria `InternalsVisibleTo` ao MCP, e a 58 vai no sentido contrário: tira a concessão do painel |
| 41 | Papel só leitura para `DELETE /flow/api/traces` e `POST /flow/api/deploys`, que hoje usam a política da leitura | As duas rotas estão no `contratos.md`, seção 3. **Não conferi** se há outra rota ou tool do MCP que escreva |
| 23 | O painel numa API só com JWT. A navegação até `/flow` não leva o bearer, e hoje o caminho é um `IFlowAccessFilter` próprio com `AllowAnonymous()` | Li o item e o ADR-0015 (o `IFlowAccessFilter` único no núcleo). **Não reproduzi** |
| 34 | Os limites fixos (500 traces, 300 spans, fila de 1000 e os outros) virarem `LimitsOptions` | **Não conferi** a lista dos limites |
| 36 | Sobrecargas dos storages com `NpgsqlDataSource` e `IOptions` | Os dois `PublicAPI.Shipped.txt` dos storages têm 8 linhas cada. **Não conferi** as assinaturas |
| 37 | `Problem` com `detail` nas respostas de erro do REST | O `DashboardApiEndpoints.cs` responde `Results.Problem` em nove lugares. Cinco só têm o 400, sem `detail` (as linhas 96, 249, 319, 351 e 381). Quatro têm: o `503` do storage sem tabelas (linha 77), o campo de ordenação e a direção inválidos, que dizem os valores aceitos (linhas 104 e 117), e o `before` (linha 264) |
| 38 | Schema e `enum` nas tools do MCP | O `NetApiFlow.Mcp` tem 6 métodos com `[McpServerTool]`. **Não conferi** os parâmetros |
| 59 | Os satélites conferirem a versão do núcleo na partida e avisarem quando diferir | Li o item. Não há linha pública prevista |
| 76 | Decidir se o `schema.sql` dos storages vai no `.nupkg` | Os dois `schema.sql` estão em `src/NetApiFlow.Storage.PostgreSql/` e `src/NetApiFlow.Storage.SqlServer/`, e nenhum `.csproj` dos storages os cita, então eles não entram no pacote |
| 89 | Explicar o trace lento: apontar a etapa que fugiu da própria mediana, como "`OrderRepository.FindAsync` levou 480 ms, e a mediana dele é 12 ms". Feedback de um usuário de Datadog: o APM diz que o serviço está lento, mas não diz onde (D-369) | O `ComponentStat` é público e já tem, por componente e operação, o `ExecutionCount`, a `MedianDurationMicros` e a `P95DurationMicros` (`PublicAPI.Shipped.txt` do núcleo, linhas 48, 52 e 56), e o `GET /metrics/components` os devolve com `from` e `to` (`contratos.md`). O tail sampling descarta a execução rápida de sucesso (o teste `GetArchitecture_WithTailSamplingEnabled_ReflectsOnlyPersistedExecutions_DroppedFastSuccessPathNeverAppears`), então a mediana guardada pode sair maior que a real |
| 88 | O cartão "Bem-sucedidas" conta a trace `Cancelled` como sucesso: total menos erros (D-366) | O `TraceStats` é público (`Contracts/TraceStats.cs:4`). O `MetricsSummary` do painel é interno. O `ErrorCount` conta `Error` e `Timeout` nos três storages, e o cartão faz `totalTraces - errorCount` (`metric-cards.component.ts:127`) |

## Ponto de parada

- **Nenhum código de produto entra no `develop` nesta fase.** Uma sonda vive só na branch `spike/78-*`.
- **Todo renome segue o ADR-0029.** O nome novo entra ao lado, e o antigo ganha `[Obsolete]`, encaminha com o mesmo
  comportamento e sai na `0.9.0`. Se um renome não tiver esse caminho, a Executora para e relata, e a Planejadora desenha o
  membro novo. São exemplos a troca de tipo no mesmo nome (`DateTime` para `DateTimeOffset`), o membro novo numa interface
  que terceiros implementam sem implementação padrão e a troca de namespace de um tipo `sealed` ou `static`.
- **Um contrato de borda emite os dois nomes por uma minor, quando dá** (ADR-0029). Quando não dá, a mudança vai em
  `### Changed`, com a linha no `expected-differences.json`. O relatório diz qual dos dois caminhos cada contrato toma, e
  por quê.
- **A interface do 58 não escreve sem decisão.** O `ClearActiveTraces()` é escrita. Se o painel precisar dele, o relatório
  diz as opções, e a Executora para antes de propor um membro público que escreva no estado do núcleo.
- **O 31 não reabre uma concessão que a 58 fecha.** Se unificar os dois gates pedir `InternalsVisibleTo` para o MCP, ou
  manter a do painel, a Executora para e relata.
- **O 23 é de segurança.** Um desenho que guarde token no navegador, ponha token na URL ou abra o painel sem autenticação
  para, e a decisão é da Planejadora com a auditoria. Se ele mudar o que o README promete sobre o acesso ao painel, a
  decisão vai ao dono.
- **A tag `sql` gravada nos storages não some de uma vez.** As traces já gravadas têm `sql`. Se o desenho do 42 trocar o
  nome da tag no passo, e não só no OTLP, o relatório diz o que o painel e o MCP mostram para uma trace antiga, e a
  Executora para antes de propor que uma trace antiga perca a consulta.

## Tarefa 78.0: o inventário da API pública e os renomes (itens 32, 42 e 33)

1. **O inventário:** por pacote, os namespaces e os tipos públicos dos nove `PublicAPI.Shipped.txt`, contados.
2. **Os nomes do 32:** o `IncludePatterns` e o `IncludePaths`, os `Retention*`, as propriedades em `DateTime` e em
   `DateTimeOffset`, e o que mais o inventário achar com o mesmo padrão. Cada um com o arquivo e a linha.
3. **A proposta de cada renome:** o nome novo, o membro antigo com `[Obsolete]` encaminhando, a mensagem (o substituto e a
   `0.9.0`, que o teste da 77.4 confere) e o tipo do caminho: renome simples, membro novo (troca de tipo) ou tipo novo
   (troca de namespace). Para cada troca de namespace, se dá para manter o tipo antigo como `[Obsolete]` e como. Se não der,
   o namespace fica, e o relatório diz por quê.
4. **As chaves `NetApiFlow:`:** cada opção renomeada muda uma chave de configuração. O relatório diz a chave nova e se a
   antiga continua sendo lida por uma minor (contrato de borda).
5. **O 42:** quem grava e quem lê a tag `sql` (os três que gravam estão nos achados), o que o OTLP exporta hoje, e a
   proposta: a `0.8.0` exporta `sql` e `db.query.text`, e a `0.9.0` só o `db.query.text`. O ponto de parada da tag gravada
   vale aqui.
6. **O 33:** a troca do `Meter` estático pelo `IMeterFactory`, sem linha pública: como cada host ganha o seu `Meter`, e a
   prova de que um ouvinte pelo nome `NetApiFlow` continua vendo os quatro instrumentos. Se pedir linha pública, a Executora
   para e relata.

**Pronto quando:** cada nome do 32 tem o nome novo e o caminho do ciclo, ou a parada com o motivo. O 42 e o 33 têm a
proposta.

## Tarefa 78.1: a superfície no lugar dos `InternalsVisibleTo` (itens 57 e 58)

1. **A lista exata:** na branch `spike/78-*`, tirar cada uma das três concessões do `AssemblyInfo.cs` do núcleo (linhas 5, 11 e
   12) e compilar. Os erros de compilação são a lista do que cada pacote usa do núcleo. A Executora a compara com o
   roadmap: o 57 diz que os storages só usam o `IntervalLogLimiter`, e o 58 diz que o painel usa o `FlowRecorder` e o
   `ActiveTrace`. São três das dez concessões do arquivo. As outras sete são de projetos de teste (o `NetApiFlow.Tests`, o
   `NetApiFlow.IntegrationTests`, o `NetApiFlow.Storage.Tests`, os três `NetApiFlow.Npgsql*.IntegrationTests` e o
   `NetApiFlow.SqlClient.IntegrationTests`), ficam, e a sonda não as tira. O `NetApiFlow.Testing` não tem concessão e não
   usa nada interno, como a auditoria conferiu.
2. **O 57:** se a lista dos storages for só o `IntervalLogLimiter`, a proposta é a do roadmap: uma cópia do helper em cada
   storage, sem superfície pública. São duas cópias, e a abstração só entraria na terceira (`CLAUDE.md`). Se houver mais
   tipos, a Executora para e relata.
3. **O 58:** a proposta de uma interface pública pequena sobre as traces vivas, implementada pelo `FlowRecorder`, com:
   - cada membro e o tipo dele, e o que o painel ainda usaria de interno;
   - o que é cópia e o que é vivo, e o que acontece quando duas threads leem e o recorder escreve;
   - o que o `DELETE /traces` faz no lugar do `ClearActiveTraces()` (o ponto de parada);
   - como o painel a obtém do contêiner de DI, e o que um terceiro pode fazer com ela.
4. **O custo:** se a interface põe uma alocação no caminho quente, a Executora mede com o harness da Fase 74, só a alocação
   (`--job short`).

**Pronto quando:** a lista exata das três concessões está no relatório, e o 57 e o 58 têm a proposta. A Planejadora escreve o
ADR-0030 com a superfície e as linhas do `PublicAPI` previstas.

## Tarefa 78.2: a autorização (itens 41, 31 e 23)

Os três mudam a matriz de autorização, que a Fase 80 refaz uma vez só (`versao-0.8.0.md`).

1. **A matriz de hoje:** cada rota do painel, cada método do MCP e a política que cada um usa, com o arquivo e a linha. A
   Fase 80 a refaz a partir desta.
2. **O 41:** as rotas e as tools que escrevem (o `DELETE /flow/api/traces`, o `POST /flow/api/deploys` e o que mais a matriz
   achar), e a proposta da opção do papel só leitura: o nome, o padrão (o de hoje, a mesma política da leitura) e onde se
   configura.
3. **O 31:** as diferenças entre os dois gates hoje, e onde a implementação única mora sem concessão nova: um arquivo-fonte
   compilado nos dois pacotes, um tipo público, ou outro caminho. A tabela única de casos de teste (D-234) continua.
4. **O 23, numa sonda:** um app só com JWT, sem cookie. O relatório diz:
   - o que acontece hoje ao abrir `/flow` com o `.RequireAuthorization()` que o README sugere;
   - o caminho de hoje, o `IFlowAccessFilter` com o `AllowAnonymous()`;
   - as opções para o painel levar a credencial, cada uma com o risco (token no navegador, token na URL e no log de acesso,
     CSRF), o que muda no README e como convive com o `IFlowAccessFilter` do ADR-0015.
   Nenhuma opção se implementa nesta fase. O ponto de parada do 23 vale aqui.

**Pronto quando:** a matriz de hoje está no relatório, e o 41, o 31 e o 23 têm a proposta. A Planejadora escreve o ADR-0031
(o 23) e o desenho do 41 e do 31 no `contratos.md`.

## Tarefa 78.3: as opções e os acréscimos (itens 34, 36 e 59)

1. **O 34:** cada limite fixo do núcleo e dos pacotes, com o arquivo, a linha e o valor. Para cada um, o que acontece quando
   ele estoura e qual métrica o conta. A proposta do `LimitsOptions`: o nome e o tipo de cada opção, o padrão (o valor de
   hoje), a validação na partida e a chave `NetApiFlow:`.
2. **O 36:** as assinaturas exatas das sobrecargas novas dos dois storages, com o `NpgsqlDataSource` (só no PostgreSQL) e com
   o `IOptions`, e o que cada uma faz que as de hoje não fazem.
3. **O 59:** que versão cada satélite compara com a do núcleo (qual atributo do assembly), quando, e a mensagem do aviso. O
   `EventId` nasce fixo, e o teste da 77.0 o cobre. Não há linha pública prevista. Se houver, a Executora para e relata.

**Pronto quando:** o 34, o 36 e o 59 têm a proposta, com as linhas do `PublicAPI` previstas.

## Tarefa 78.4: os contratos de borda (itens 37, 38 e 76)

1. **O 37:** cada resposta de erro do REST de hoje (a rota, o status e o corpo) e a proposta do `detail` de cada uma. O
   `detail` diz o que está errado e como corrigir, como as linhas 104 e 117 já dizem os valores aceitos. O relatório diz se o
   `comparison` observa algum desses corpos, porque aí a mudança entra no `expected-differences.json`.
2. **O 38:** cada tool do MCP, com cada parâmetro, o tipo e os valores que passam hoje. A proposta do schema e do `enum`, e o
   que um cliente antigo recebe quando manda um valor que o `enum` recusa e que hoje passa. O nome das tools não muda.
3. **O 76:** como o `schema.sql` chega a quem instala. As opções: no `.nupkg`, como arquivo de conteúdo ou como recurso
   embutido (com ou sem um membro público que o devolva), ou no repositório, como hoje. Para cada uma, o que muda no
   README, no `contratos.md` e no cenário `schema-script` do `real-package`, que hoje usa o arquivo do repositório e só no
   build novo (item 76).

**Pronto quando:** o 37, o 38 e o 76 têm a proposta, cada contrato com o caminho do ADR-0029 (os dois nomes por uma minor, ou
`### Changed` com a linha no `expected-differences.json`).

## Tarefa 78.5: a contagem de canceladas (item 88, D-366)

1. **Onde o número nasce e para onde vai:** cada lugar que monta um `TraceStats` (os três storages e o storage de um
   terceiro, pelo `ITraceStore`), o `MetricsSummary` do `GET /metrics`, as tools do MCP que devolvem métricas e o cartão.
2. **A proposta:** o membro novo do `TraceStats` (o nome, o tipo e o padrão), o campo novo no `GET /metrics` e a conta nova do
   cartão. O membro novo segue o D-246: um storage escrito para a versão anterior continua carregando. O ponto delicado é o
   storage de um terceiro que não preenche o membro. Com o padrão 0, o cartão continuaria com a conta errada, sem avisar.
   O relatório diz como o cartão distingue "zero canceladas" de "o storage não informa" (um `int?`, por exemplo, ou outro
   caminho) e o que ele mostra no segundo caso.
3. **Só a trace cancelada.** O `Timeout` já conta como erro, e não muda.

**Pronto quando:** o 88 tem a proposta, com as linhas do `PublicAPI` previstas e o que muda no REST e no MCP.

## Tarefa 78.6: explicar o trace lento (item 89, D-369)

O pedido veio de um usuário de Datadog: o APM diz que o serviço está lento, mas não diz onde, e o dev acaba espalhando log.
Num trace lento, o painel aponta a etapa que fugiu da própria mediana. O painel diz onde o tempo foi, e o porquê o dev
investiga a partir da etapa. O código é da Fase 80.

1. **Onde o cálculo mora.** O relatório compara duas opções:
   - no painel, com o `/metrics/components` que ele já lê, sem campo novo no REST;
   - no servidor, com um campo novo no detalhe da trace e no MCP, para que um agente de IA também receba a explicação.
   No servidor, as linhas do `PublicAPI` e o contrato do REST e do MCP entram na folha da API.
2. **O critério de "fugiu".** A proposta de partida, que o relatório testa contra traces reais (a demo e o sample) antes
   de a Planejadora fixar os números:
   - a etapa passa do `p95` do próprio componente e operação **e** leva pelo menos três vezes a mediana. Só o `p95`
     marcaria, por definição, uma em cada vinte execuções, e numa trace com vinte etapas quase sempre haveria uma marcada;
   - entre as que fugiram, o painel aponta primeiro a que mais passou da mediana em tempo (a duração menos a mediana),
     porque é ela que explica para onde o tempo foi;
   - um piso em tempo, para não apontar uma etapa de 0,1 ms que levou 0,4 ms. O relatório propõe o valor.
   O relatório diz quantas etapas cada variante marca nas traces medidas.
3. **Sem histórico.** Com poucas execuções na janela, a mediana não serve. A proposta: abaixo de um mínimo de execuções,
   que o relatório propõe, a etapa não é apontada, e o painel diz "sem histórico suficiente" em vez de comparar. A própria
   execução lenta entra na estatística, e o relatório diz o quanto isso pesa com poucas execuções.
4. **A janela e o que fica guardado.** Qual período a mediana usa, e o efeito da retenção e do tail sampling, que descarta a
   execução rápida de sucesso e puxa a mediana para cima. Se o critério só funcionar com um dado que o storage não guarda,
   a Executora para e relata.
5. **O texto.** Onde o painel mostra a explicação (o detalhe da trace, a cascata) e a frase, nos dois idiomas do painel.

**Pronto quando:** o relatório traz as duas opções do lugar do cálculo, o critério testado com os números, a regra sem
histórico e o efeito do tail sampling. A Planejadora fixa o critério e, se o cálculo for no servidor, escreve o contrato na
folha da API.

## O que a Planejadora escreve no fechamento

- **O `contratos.md`:** uma seção "A API da `0.8.0`", com os renomes, os acréscimos, as remoções (os três `[Obsolete]` da
  `0.6.0`), os contratos de borda que mudam e as linhas previstas de cada `PublicAPI.Unshipped.txt`.
- **O ADR-0030 e o ADR-0031,** como `Proposto`, para o dono aceitar.
- **O registro em `decisoes.md`** de cada decisão da fase.
- **Os arquivos das Fases 79 e 80,** depois de a auditoria ler o desenho.

## Fora de escopo

- Código de produto. Os `PublicAPI.*.txt` não mudam nesta fase.
- O resto da `0.8.0` que não é desenho: a Fase 77 inteira, com o 80 e o 83.
- Item sem decisão do dono para a `0.8.0`, como o 79 do roadmap.

## Critério que vale para a fase inteira

- Cada item do grupo B, mais o 76, o 23, o 88 e o 89, tem o desenho escrito no `contratos.md` ou num dos dois ADRs.
- Cada linha nova ou removida do `PublicAPI` nas Fases 79 e 80 está prevista no `contratos.md`.
- Os dois ADRs estão aceitos pelo dono, e a auditoria leu o desenho inteiro.
- Nenhuma branch `spike/78-*` nem worktree de sonda sobra (`temporary-files.md`).

## Versionamento e fluxo

- `0.8.0`. A fase abre depois de a Fase 77 fechar e de a auditoria ler este arquivo.
- A Executora não abre PR nesta fase. Na abertura, a Planejadora abre em draft a PR de docs do `contratos.md`, e cada
  relatório vira um comentário nela, na ordem das tarefas: a 78.0 primeiro, porque os nomes novos valem para o que as outras
  propõem (D-367).
- Os dois ADRs e o registro em `decisoes.md` entram nessa PR ou numa outra de documentação, e a auditoria as lê.
- O congelamento da `0.8.0` vale desde a abertura (`versao-0.8.0.md`).

## Relatório final

O inventário dos nove pacotes. A proposta de cada renome, com o caminho do ciclo. A lista exata das três concessões e a
proposta do 57 e do 58. A matriz de autorização de hoje e as propostas do 41, do 31 e do 23. As propostas do 34, do 36, do 59,
do 37, do 38, do 76, do 88 e do 89, este com o critério testado. As linhas do `PublicAPI` previstas, por pacote. O que ficou parado, e por quê.
