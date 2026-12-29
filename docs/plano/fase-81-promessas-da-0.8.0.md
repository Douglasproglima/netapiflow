# Fase 81: as promessas da `0.8.0` (D-430, primeira fase da `0.9.0`)

**Estado (28/12/2026):** entregue e fechada (D-437). As três tarefas: 81.0 (#726, D-435), 81.1 (#730, D-436) e 81.2 (#731, D-436). A auditoria mediu com o pacote real contra a `0.8.0` publicada, e refaz as medições com o pacote do corte (`release-0.9.0.md`).

A `0.8.0` anunciou três mudanças para a `0.9.0`, no `CHANGELOG.md` e na página de Release. Esta fase as cumpre. Vem primeiro para a
versão poder sair mesmo se o resto for cortado (`versao-0.9.0.md`).

| Tarefa | O que faz | Classe (D-142) |
|---|---|---|
| 81.0 | O export OTLP deixa de mandar o `sql` | Mecânica, com dois pontos de parada. É a de maior risco. **Entregue** (#726, D-435) |
| 81.1 | O `netapiflow.persistence.failures` deixa de contar a fila cheia | Mecânica. **Entregue** (#730, D-436) |
| 81.2 | Saem `IncludePatterns` e `ExcludePatterns` | Mecânica. **Entregue** (#731, D-436) |

As três não dependem uma da outra. A ordem é essa para a de maior risco ter mais tempo de leitura. Uma PR por tarefa.

## Tarefa 81.0: o export OTLP deixa de mandar o `sql`

### Como é hoje

Lido no `develop` em `0009bd8`, sem rodar:

- O SqlClient (`SqlTagNames.TagWithTheStatement`) e o EF Core (`FlowDbCommandInterceptor.StartStep`) gravam o texto do comando na
  `Activity` do passo sob dois nomes, `sql` e `db.query.text`. O OTLP exporta a `Activity`, então manda os dois.
- O `FlowSpan` é uma cópia. O `BuildFlowSpanTags` do `FlowActivityListener` copia as tags da `Activity`, e pula o `db.query.text` quando
  o `sql` existe. É do `FlowSpan` que saem o REST, o SSE, o MCP e os storages.
- O Npgsql segue outro caminho. A `Activity` é do driver, e o `BuildCapturedSqlTags` já grava o texto como `sql` só no `FlowSpan`.

Se a tarefa só apagar o `sql` da `Activity`, o `FlowSpan` passa a mostrar `db.query.text`. Isso quebra quem lê o `sql` no REST, no SSE,
no MCP e no banco. Por isso a cópia muda junto.

### O que muda

1. O SqlClient e o EF Core gravam na `Activity` só o `db.query.text`.
2. A cópia para o `FlowSpan` ganha uma regra: **num passo de SQL que o NetApiFlow abriu, o `db.query.text` vira `sql`**.
3. **Passo de SQL que o NetApiFlow abriu** quer dizer as três coisas juntas: o `CaptureSqlText` ligado, o tipo `Database` e o componente
   `EntityFrameworkCore` ou `SqlClient`. O `FlowSpan` já tem o tipo e o componente.
4. Se esse passo já tem uma tag `sql`, ela fica como está, e o `db.query.text` não é copiado. Isso cobre o pacote do EF Core `0.8.0` com o
   núcleo `0.9.0` e a tag que o app do usuário puser no passo.
5. **Em qualquer outro passo, as tags são copiadas como o usuário as gravou,** sem renomear e sem pular nenhuma.

**Por que o componente, e não uma marca na `Activity`.** Uma tag de marca sairia no export, e trocaria um atributo a mais por outro. Uma
propriedade da `Activity` não sairia, mas o EF Core só chega à `Activity` pelo `Activity.Current`, que é a de outro passo quando o dele
não foi aberto. O componente já está no `FlowSpan` e não custa nada. O caso que ele erra pede um usuário que abra um passo
`Database` com o nome `EntityFrameworkCore` e grave nele um `db.query.text`, e o erro seria só o nome da tag.

### Os casos de teste

"Texto" é o comando capturado. Os casos de 1 a 8 têm o `CaptureSqlText` ligado.

| # | Caso | O que a `Activity` exporta | O que o `FlowSpan` mostra | Muda em relação à `0.8.0`? |
|---|---|---|---|---|
| 1 | SqlClient | `db.query.text` = texto, sem `sql` | `sql` = texto, sem `db.query.text` | O export perde o `sql` |
| 2 | EF Core | Igual ao 1 | Igual ao 1 | O export perde o `sql` |
| 3 | Npgsql nativo | O que o driver grava, sem o NetApiFlow mexer | `sql` = texto, e nenhuma outra tag | Não |
| 4 | EF Core sobre o Npgsql, um comando | Igual ao 2, no passo do EF Core | Um passo só, com `sql` = texto | O export perde o `sql` |
| 5 | Passo do usuário com `sql` = "meu" | `sql` = "meu" | `sql` = "meu", sem `db.query.text` | Não |
| 6 | Passo do usuário com `db.query.text` = "meu" | `db.query.text` = "meu" | `db.query.text` = "meu", sem `sql` | Não |
| 7 | Passo do usuário com as duas, de valores diferentes | As duas, como gravadas | As duas, como gravadas | **Sim, é conserto.** Na `0.8.0`, o `FlowSpan` perde o `db.query.text` do usuário |
| 8 | Passo com as duas tags, tipo `Database` e componente `EntityFrameworkCore`, como o pacote `0.8.0` grava | As duas, como gravadas | Só `sql` | Não |
| 9 | SqlClient e EF Core com o `CaptureSqlText` desligado | Nenhuma das duas | Nenhuma das duas | Não |

O que cada caso pede:

- **Os casos 5, 6 e 7 rodam duas vezes,** com o passo do tipo `Service` e do tipo `Database`, com um componente do usuário. O tipo
  sozinho não pode bastar para renomear.
- **O caso 1 e o 2 provam o export pelo exportador em memória** do `NetApiFlow.OpenTelemetry.Tests`, e não só pela `Activity`. O 5, o 6 e
  o 7 também. O EF Core entra nesse projeto de teste, que hoje só cobre o SqlClient. É referência só de teste.
- **O caso 3 e o 4** ficam no `NetApiFlow.Npgsql.IntegrationTests`. O 3 já tem o teste (`span.Tags.Keys.ShouldBe(["sql"])`), que não muda.
- **O caso 7 é defeito da `0.8.0`,** reproduzido pela auditoria em 28/12/2026, num app `net10.0` novo com os pacotes publicados. Um passo
  `Service`, componente `Billing`, com `sql` e `db.query.text` de valores diferentes, aparece no REST só com o `sql`. O teste ainda precisa
  ser visto falhando antes.
- **O corte continua igual.** O `sql` do `FlowSpan` respeita o `MaxTagValueLength`, e o texto conta como uma tag só no `MaxTagsPerSpan`,
  sem somar no `netapiflow.tags.dropped`.

Os testes que mudam de afirmação:

- `SqlStatementExportTests.Export_OfASqlClientCommandWithCaptureSqlTextOn_...` passa a exigir a falta do `sql`.
- `FlowDbCommandInterceptorTests.Commands_OnTheActivityOfTheStep_...` também.
- O `FlowActivityListenerTests.Sample_WithTheStatementUnderBothNames_...` continua valendo, como o caso 8.
- Alguns testes do EF Core dão ao listener e ao interceptador opções separadas, com o `CaptureSqlText` ligado só no interceptador. Num app
  as opções são as mesmas, e o arranjo do teste passa a ser assim.

### A prova de que as outras superfícies continuam com o `sql`

Cada linha tem um teste que passa por um comando de verdade, e não por um `FlowSpan` montado à mão, menos onde a tabela diz.

| Superfície | O que já prova hoje | O que a tarefa acrescenta |
|---|---|---|
| REST, `GET /traces/{id}` | O cenário de bancos do `real-package` compara `tags.sql` com o texto esperado, com SqlClient e Npgsql em bancos reais | O EF Core, num teste de integração. O `GET /traces/{id}/spans/{spanId}` junto |
| SSE | Nada sobre tag de passo | Um teste do evento de passo concluído, com `sql` e sem `db.query.text` |
| MCP | Nada sobre o `sql` | Um teste do `get_trace`, com `sql` e sem `db.query.text` |
| Storages | O `TraceStoreTestsBase` grava e lê uma tag qualquer. O cenário `restart` do `real-package` relê os passos depois de reiniciar o app, mas não confere o texto | O cenário `restart` compara o `tags.sql` com o texto esperado, nos dois bancos |
| Painel | Nenhuma tela mostra as tags de um passo. O arquivo de trace que ele exporta e importa leva as tags | O gate do front. Ver a nota abaixo |
| Traces gravadas pela `0.8.0` | Já estão no banco com `sql`. Nenhum cenário do CI abre um banco gravado pela versão anterior | Nada no CI. A leitura das tags não muda, e o fechamento abre um banco da `0.8.0` com o pacote novo |

**Uma frase falsa que esta tarefa corrige.** Os dois READMEs dizem que "The dashboard, the REST API and the MCP keep showing `sql`". Pela
leitura do `ClientApp`, nenhuma tela mostra as tags de um passo, então o texto do SQL não aparece no painel. A frase nova cita o REST, o
SSE, o MCP, os storages e o arquivo de trace exportado. A auditoria confirmou no navegador:
no passo do EF Core, a resposta da API traz o `SELECT`, e nem a tela nem o HTML o mostram. Mostrar o texto numa tela é outra coisa, e virou o item 106 do roadmap, fora do
escopo congelado.

### Os textos

- **Os dois READMEs,** na seção do export OTLP: o passo de SQL leva o texto em `db.query.text`, e quem buscava por `sql` troca.
- **O guia do Datadog,** seção 5: sai a frase dos dois atributos e o "stops being exported in 0.9.0". Se o print mostrar o `sql` como
  atributo próprio, o texto diz de que versão ele é.
- **O `CHANGELOG.md`:** a mudança em `### Removed`, com o que trocar. O caso 7 em `### Fixed`.

### Pontos de parada

1. Se o SqlClient ou o EF Core precisar de membro público novo, parar e relatar.
2. Se algum caso de 5 a 7 não puder ser separado dos casos 1 e 2 pela regra, parar e relatar, em vez de criar uma marca.

**Pronto quando:** os nove casos têm teste, os casos 1 e 2 foram vistos falhando antes, cada superfície da segunda tabela tem a prova
citada na PR, e nenhum `sql` do NetApiFlow sai no export.

## Tarefa 81.1: o `persistence.failures` só conta falha

### O que muda

O contador soma hoje em três lugares do `PersistenceWriter`. **Só um sai:**

| Onde | O que é | Na `0.9.0` |
|---|---|---|
| `Enqueue` | A fila de persistência cheia | **Sai do `failures`.** Continua no `netapiflow.persistence.dropped` |
| `RecordFailure` | A gravação que falhou | Continua contando |
| `DiscardWhileWaiting` | A trace descartada nos 30 segundos de espera, depois de três falhas | **Continua contando.** Ela se perdeu por falha do storage |

A descrição do contador no `FlowMetrics` também muda, porque hoje diz "or were dropped because the persistence queue was full".

### Os testes

- `FlowMetricsMeterFactoryTests.Enqueue_WhenTheQueueIsFull_...` passa a esperar 2 no `dropped` e 0 no `failures`, com o nome novo.
- `FlowMetricsTests.PersistenceFailures_IncrementsWhenQueueIsFull` afirma o comportamento antigo. Vira o contrário, com o nome novo.
- O teste de `PersistenceWriterFailureTests` que manda sete traces e grava só três vezes já espera 7 no `failures`. Ele guarda o
  `DiscardWhileWaiting` e **não muda**. Se precisar mudar, a tarefa tirou a linha errada.

### Os textos

- A tabela dos contadores e a frase "In 0.9.0, ..." dos dois READMEs, no presente.
- **A seção de desempenho dos dois READMEs,** perto da linha 1398 em inglês e da 1422 em português. Ela fala das traces que a fila cheia
  descartou e cita o `persistence.failures`. Os números são de versões anteriores, então a frase diz que hoje o contador desse caso é o
  `persistence.dropped`.
- O `CHANGELOG.md`, em `### Changed`: o que deixa de contar, o que continua contando e para onde mover o alerta.

**Pronto quando:** a fila cheia soma só no `dropped`, a gravação que falha e a espera somam só no `failures`, e nenhum texto diz o
contrário.

## Tarefa 81.2: saem `IncludePatterns` e `ExcludePatterns`

### O que muda

- As duas propriedades saem do `NetApiFlowOptions`. O `IncludedPaths`, o `ExcludedPaths` e os métodos ficam como estão.
- O `PublicAPI.Unshipped.txt` do núcleo ganha duas linhas `*REMOVED*`, e mais nada.
- A validação de pacote contra a `0.8.0` deve reprovar o `pack`. O núcleo ganha um `CompatibilitySuppressions.xml` que nomeia só esses dois
  membros. Ele sai na PR que move a linha de base, depois da publicação (D-402).

### Os testes

- **O `ObsoleteMessageTests` fica sem nada para ler,** porque os dois `[Obsolete]` são os únicos do `src`. O `ShouldNotBeEmpty()` sai, e um
  teste novo prova o regex contra um texto fixo, para a guarda não ficar verde por engano. O texto fixo tem: o `[Obsolete("...")]`
  simples, o `[System.Obsolete(...)]`, o `[ObsoleteAttribute(...)]`, o segundo atributo de uma lista, o `[Obsolete]` sem mensagem e o de
  mensagem numa constante. Os quatro primeiros têm a mensagem lida, e os dois últimos são recusados.
- A linha `77-4-obsolete-names-replacement-and-version` do `guards.json` passa a citar o teste que prova o regex, no mesmo commit (D-266).
- **O `PathOptionNamesTests`** perde os testes dos nomes antigos e o `#pragma warning disable CS0618`. Os dois dos nomes novos ficam.
- **O `Configure_WithThePatternProjectionInConfiguration_IgnoresIt` não muda.** Ele usa os nomes como texto e continua provando que essas
  chaves não chegam às opções.

### Os textos

O `CHANGELOG.md`, em `### Removed`, com o substituto de cada uma. Em `0009bd8`, nenhum README, sample ou guia cita os dois nomes, e a tarefa
confere de novo. A busca inclui os apps de `tests/manual-verification/` e o repositório `netapiflow-site`.

**Pronto quando:** os nomes saíram do `src`, o `pack` passa com a supressão que nomeia só os dois, e o `comparison` está verde.

## Os consumidores do contrato

O ponto de partida da seção da PR. Cada PR confirma ou corrige a sua coluna, com a prova.

| Consumidor | 81.0 | 81.1 | 81.2 |
|---|---|---|---|
| A demo estática | Não afetada, as fixtures vêm do REST, que continua com `sql` | Não afetada | Não afetada |
| O painel | Não afetado, nenhuma tela lê a tag. O gate do front | Não afetado | Não afetado |
| O MCP | O `get_trace`, com o teste da tarefa | Não afetado | Não afetado |
| O README | Afetado | Afetado | Conferir |
| Os samples | `dotnet build` | `dotnet build` | `dotnet build` |
| O app do usuário | Quem busca por `sql` no backend de observabilidade | Quem alerta no `failures` pela fila cheia | Quem lê os nomes antigos não compila |
| A API pública | Nada | Nada | Duas linhas `*REMOVED*` |
| O site | Procurar as citações, e mudar depois do release | O mesmo | O mesmo |
| O board da Miro | Não afetado, o diagrama não mostra atributo de export | Não afetado, o diagrama não mostra contador | Não afetado, o diagrama não mostra as propriedades |

## O critério que vale para a fase inteira

- Depois da fase, nenhum texto publicado fala da `0.9.0` no futuro. A busca por "0.9.0" nos READMEs, no guia e no `src` prova isso.
- A fase não anuncia nenhuma remoção nova (`versao-0.9.0.md`).
- A diferença que o `comparison` vir contra a `0.8.0` entra no `expected-differences.json`, com a frase no `CHANGELOG.md`.
- O custo não se mede no harness: as três tarefas só tiram trabalho do caminho da requisição (D-396). A auditoria decide pelo diff.
- As três mudanças são anunciadas, e não defeitos, então não pedem linha nova no `guards.json`. O caso 7 da 81.0 é defeito e pede a sua linha.

## O fechamento

É da auditoria, com o pacote `0.9.0-audit.N` e a `0.8.0` publicada lado a lado. O que o CI não prova e o fechamento mede:

- o export por OTLP de verdade, com um receptor, nos casos 1, 2, 5 e 6;
- um banco gravado pela `0.8.0` e aberto pelo pacote novo: as traces antigas e as novas mostram `sql`;
- o pacote do EF Core `0.8.0` com o núcleo `0.9.0`, que o NuGet só avisa (`NU1608`): o `FlowSpan` continua com `sql`.

## Versionamento e fluxo

- `0.9.0`. Uma PR por tarefa, a partir do `develop`, na ordem 81.0, 81.1 e 81.2.
- O `contratos.md` é da Planejadora. Ele ainda lista as duas propriedades e descreve os dois atributos, e se acerta depois de cada merge.
- A Executora abre a PR e para. O merge é da auditoria (D-198), e termina com a limpeza do ambiente.

## Fora de escopo

- Mostrar o texto do SQL ou as tags de um passo numa tela do painel (item 106 do roadmap).
- O lote dos dez acertos, que é da Fase 82.
- Qualquer nome ou atributo novo no export.

## Relatório final

O que entrou em cada tarefa, com a PR e o squash. A tabela dos nove casos com o teste de cada um. As linhas do `PublicAPI`. As entradas do
`CHANGELOG.md`. O resultado do `comparison`. O que ficou de fora, e por quê.
