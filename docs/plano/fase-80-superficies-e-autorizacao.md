# Fase 80: as superfícies novas e a autorização (D-353, quarta fase da `0.8.0`)

**Estado (19/12/2026):** **aberta** (D-405), com a Fase 79 fechada, para os acréscimos nascerem já com os nomes novos. A
primeira é a 80.0, e a tabela abaixo diz o que pode parar. A 80.0 (#682, `116d942`) e a 80.10 (#680, `0d4f656`) entraram e
passaram na revisão da Planejadora no regime mínimo (D-408). A 80.2 (#684, `b783d9f`) também (D-411), a 80.8 (#686, `4f3f8c8`) também (D-413), a 80.7 (#690, `fdb4260`) também (D-415), a 80.1 (#696, `0620e85`) também (D-416), a 80.5 (#699, `051d2e6`) também (D-418), a 80.3 (#701, `92a9d6f`) também (D-419), a 80.4 (#703, `9d14841`) também (D-420), e a 80.6 (#706, `896ae2a`) também (D-421). As doze tarefas estão entregues. A sonda de fechamento achou dois defeitos, corrigidos pela #708 (`c697150`, D-422). A fase está fechada (21/12/2026, D-414). Cada tarefa abaixo sai de uma linha da folha da API da `0.8.0` (`contratos.md`, seção 4), e a decisão por trás de cada
linha está nas D-381 a D-387, no ADR-0030 e no ADR-0031.

O escopo vem do `versao-0.8.0.md`, com um ajuste da Fase 78: o item 58 saiu da `0.8.0` (ADR-0030), e os contadores do 34
foram para a Fase 79. Ficam o 57, o 59, o 34, o 36, o 76, o 37, o 38, o 31, o 41, o 23, o 88 e o 89. Por último, o guia do
Datadog (90). Depois, a D-392 acrescentou o aviso do item 97 no README (Tarefa 80.10), e a D-393, os prints do Datadog no site
(Tarefa 80.11).

## Pronta para abrir: o que é mecânico e o que para (D-400)

A auditoria pediu, antes de a fase abrir, a separação do D-142: o que a Executora faz sem parar e o que ainda pede decisão.
Nenhuma tarefa espera decisão do dono. Toda decisão de desenho já está na folha da API (D-381 a D-387) e nos ADR-0030 e
ADR-0031. O que sobra são três pontos de parada já previstos, que a Executora relata e a Planejadora decide.

| Tarefa | Classe | O que ainda pode parar, e quem decide |
|---|---|---|
| 80.0 | Mecânica | O `CS0433` apareceu e está decidido: `extern alias` no projeto de teste (D-404). O nome da constante passa pelo crivo da 78.0 na PR |
| 80.1 | Mecânica | Nada. Usa uma subpasta nova de `src/Shared/`, com só a API pública do núcleo (D-410) |
| 80.2 | Mecânica | Os nomes finais passam pelo crivo na PR. O custo segue a D-396 |
| 80.3 | Mecânica | Se o inicializador tiver passo que o script não tem, o teste de equivalência já é a saída prevista. O nome do método do script passa pelo crivo |
| 80.4 | Mecânica | Nada. Usa o `Limits.MaxSseClients` da 80.2 |
| 80.5 | Mecânica | Nada. Usa uma subpasta nova de `src/Shared/`, com só a API pública do núcleo (D-410) |
| 80.6 | Mecânica | Os nomes finais (o método, a classe de opções, a constante e a rota de troca) passam pelo crivo na PR. A duração padrão ficou decidida pela D-400 |
| 80.7 | Mecânica | Nada |
| 80.8 | Mecânica | Nada. Os números são constantes do painel (D-387) |
| 80.9 | Entregue | Nada. O adendo de métricas entrou na #674 (D-401) |
| 80.10 | Mecânica | Nada. Só texto |
| 80.11 | Mecânica | Nada. O merge espera o release (D-393) |

## Três coisas que valem para a fase inteira

**O arquivo-fonte ligado tem uma pasta só.** Ele aparece em três decisões: o 57, o 31 e o 59. É a terceira repetição, e por
isso a Tarefa 80.0 cria a pasta em `src` onde todos moram, compilados em cada pacote por `<Compile Include="..."
Link="..." />`, `internal`. Um projeto de teste que vê dois tipos com o mesmo nome completo falha com `CS0433`. Se isso
acontecer, a Executora para e relata, e a Planejadora decide entre cópias com um teste que as compara e outro caminho. Aconteceu
na 80.0, e a decisão é o `extern alias` no projeto de teste (D-404, passo 6 da tarefa).

**Cada nome público novo passa pelo crivo de nome da 78.0** antes de entrar no `PublicAPI.Unshipped.txt`. A folha dá o desenho
preferido e, em alguns casos, um nome de trabalho. O nome final sai na PR, e a Planejadora o confere no regime mínimo.

**A matriz de autorização é refeita uma vez só,** no fim da Tarefa 80.6, a partir da matriz de hoje que o relatório da 78.2
levantou. A auditoria a confere.

## Tarefa 80.0: a pasta dos arquivos ligados e a exceção pública (item 57)

A folha decidiu (D-382 e ADR-0030):

1. A `TraceStoreSchemaMissingException` passa a ser pública, no namespace `NetApiFlow`. O painel a captura para o 503, e um
   storage de terceiro pode lançá-la para ganhar o mesmo 503.
2. Os cinco tipos internos que os storages usam do núcleo (`IntervalLogLimiter`, `PersistenceRetryInterval`,
   `RouteTemplateNormalizer`, `SchemaMissingTraceStore` e `SchemaMissingDeployAnnotationStore`) ficam `internal`, compilados em cada storage a partir da pasta nova.
3. As duas concessões dos storages saem do `AssemblyInfo.cs` do núcleo. A do painel fica.
4. **A frase do 503 muda.** Hoje ela manda rodar "the schema.sql of the storage package", e o arquivo não está no pacote. É
   defeito publicado desde a `0.7.0`. A frase nova manda ligar o `AutoCreateSchema` ou rodar o script do schema do storage,
   como o README dele explica. Ela não cita o membro de um storage, porque a constante é do núcleo (D-385).
5. O nome `MessageForTheUser` e o texto passam pelo crivo de nome antes de a constante virar pública.

Linhas: o tipo, o construtor e as três constantes, no núcleo. Consumidores: o painel, o MCP (o `StorageSchemaMissingMcpTests`
muda junto), o README dos dois storages, a API pública e a tradução do painel: o banner do 503 mostra a chave
`storage.schemaMissing` do `translations.ts`, e não o `detail`, e as duas traduções mudam junto (D-406). A PR traz a linha no `guards.json` do defeito da frase, com o teste
visto falhando antes (D-266).

6. **O `CS0433` do `NetApiFlow.Storage.Tests`** (D-404). Os `ProjectReference` dos dois storages nesse projeto ganham
   `Aliases="global,pg"` e `Aliases="global,sql"`. Só os nomes ambíguos levam o prefixo (`pg::` ou `sql::`, com o
   `extern alias` no topo do arquivo), e só nos arquivos que os usam. Se um teste precisar do tipo ligado no núcleo, o
   `ProjectReference` do núcleo ganha `Aliases="global,core"` pela mesma regra. Nenhum teste é enfraquecido para comparar pelo
   nome. O `StorageRegistrationTests` passa a afirmar o tipo do storage certo. O `CS0246` do `StorageSchemaMissingRestTests`
   se resolve ligando o arquivo no projeto de teste. Se o `extern alias` não resolver, a Executora para e relata, e a saída é
   a cópia por storage do ADR-0030, com o teste que compara.

**Pronto quando:** os storages compilam sem a concessão do núcleo, os testes dos storages passam, o 503 do painel e o erro do
MCP mostram a frase nova, e a pasta dos arquivos ligados existe.

## Tarefa 80.1: a versão do núcleo nos satélites (item 59)

A folha decidiu (D-384):

1. Cada satélite compara, na partida do host, o `AssemblyInformationalVersion` do núcleo (antes do `+`) com o dele, por
   igualdade ordinal.
2. Se diferirem, avisa uma vez, com `LogLevel.Warning` e `EventId` fixo, com o texto do relatório da 78.3.
3. Um arquivo ligado numa subpasta nova de `src/Shared/`, ao lado da `Storage/` e da `Routing/` da 80.0 (por exemplo,
   `src/Shared/Versioning/`), registrado dentro dos pontos de entrada que já existem: o painel, o MCP, os dois
   storages, o EF Core, o MediatR e o `AddNetApiFlowOtlpExport`.
4. Ficam de fora o `AddNetApiFlowSource`, que só recebe o `TracerProviderBuilder`, e o `NetApiFlow.Testing`.
5. O limite aceito: um `MissingMethodException` durante o registro estoura antes do aviso.
6. **Só a API pública do núcleo** (D-410). Desde a 80.0, os storages não têm a concessão do núcleo, e o MCP, o EF Core, o
   MediatR e o OpenTelemetry nunca tiveram. A versão do núcleo sai de um tipo público dele, e a do satélite, do assembly em que
   o arquivo foi compilado.
7. **O teste de host e o `CS0433`.** O tipo `internal` do arquivo existe em sete assemblies. Um projeto de teste que veja o de
   dois deles, como o `NetApiFlow.Storage.Tests` com os dois storages, o nomeia pelo `extern alias` do D-404 (`pg::` e `sql::`).
   O teste precisa de uma forma de dar as duas versões ao verificador, porque no build do repositório elas são sempre iguais.

Sem linha pública. O teste da 77.0 cobre o `EventId`: o arquivo é um só em `src/Shared/`, então a lista de pares do
`LoggerMessageEventIdTests` ganha uma linha, e não sete, com o `EventId` e o `EventName` escritos como literais.

Consumidores (D-400): o app do usuário, que passa a ver um aviso novo quando mistura versões dos pacotes; o README, na frase
da instalação que diz que os pacotes do NetApiFlow se atualizam juntos (D-231), que passa a citar o aviso nos dois idiomas; e o
`real-package`, em que o núcleo e os satélites têm a mesma versão e o aviso não aparece. A demo, o painel, o MCP e a API
pública não mudam. O `CHANGELOG.md` ganha a linha em `### Added`. O texto do aviso é um log em inglês, e não passa pelo
`translations.ts`. O board da Miro não é afetado, a não ser que a PR mude a seção "Components" do `docs/architecture.md`.

**Pronto quando:** um teste de host com versões diferentes vê o aviso uma vez, e com versões iguais não vê nada.

## Tarefa 80.2: os limites (item 34)

A folha decidiu (D-384):

1. Oito propriedades `int` novas no `LimitsOptions`, com o padrão de hoje: `MaxActiveTraces` (500),
   `MaxRecentlyCompletedTraces` (500), `PersistenceQueueCapacity` (1000), `EventQueueCapacity` (5000),
   `MaxErrorMessageLength` (300, de 1 a 300, e só encurta, D-407), `MaxSseClients` (50), `SseReplayBufferCapacity` (1000) e
   `SseClientQueueCapacity` (5000).
2. A chave é `NetApiFlow:Limits:<Nome>`. A validação é na partida, no formato das quatro de hoje.
3. O `MaxActiveTraces` vira um campo copiado no construtor do recorder, sem ler `IOptions` no caminho quente.
4. As filas são lidas uma vez, na criação do canal.
5. **O `MaxErrorMessageLength` só encurta** (D-407). O passo que o próprio NetApiFlow abre corta a mensagem em 300 ao gravar
   a tag na `Activity`, sem acesso às opções, e os exportadores leem essa tag. Com o teto em 300, a opção vale igual para o erro
   do trace, os logs, os spans de fora e os passos, e o contrato da tag não muda. A validação na partida recusa um valor maior
   que 300, com uma mensagem que diz o intervalo. O README e o `CHANGELOG.md` dizem o intervalo, sem exceção por fonte.

Linhas: 16 no núcleo. Consumidores: o README, na seção dos limites. Os contadores que mostram o estouro já entraram na 79.1.

**O custo (D-395, ajustado pela D-396).** A medida curta (`--job short`, nos três pontos da D-331, contra a `0.7.1`, com a régua da D-342) só é pedida quando a PR acrescenta trabalho ao caminho de cada requisição. Fora disso, basta o teste de alocação, que roda no CI (`StepRecordingAllocationTests` e os de `StepTests`). A auditoria confere no diff de cada PR qual dos dois casos vale. Na 80.2 vale o teste de alocação, porque a tarefa copia um campo no
construtor e lê as filas uma vez, a não ser que o diff diga outra coisa.

**Pronto quando:** um teste de host prova que o binder preenche o `Limits`, que é uma propriedade só de leitura, cada
propriedade tem o teste da validação, e o teste de alocação está verde na PR.

## Tarefa 80.3: os storages (itens 36 e 76)

A folha decidiu (D-384 e D-385):

1. O `PostgreSqlStorageOptions` e o `SqlServerStorageOptions` passam a ser ligados ao `IOptions<T>`, sem assinatura nova. O
   `TablePrefix` e o `AutoCreateSchema` vêm também de `services.Configure<T>` e da seção `NetApiFlow:Storage:PostgreSql` (e
   `:SqlServer`). A validação do prefixo passa para a partida.
2. Duas chamadas do `Add*` valem sobre um objeto só (D-276), com o teste que chama duas vezes.
3. No PostgreSQL, duas sobrecargas novas: com o `NpgsqlDataSource`, que divide o pool do app e não o descarta, e sem ele, que
   o resolve do DI e falha com mensagem acionável se não houver.
4. Um membro por storage devolve o script do schema com o `TablePrefix` validado. O desenho preferido é um método de instância
   nas duas classes de opções, sem tipo novo.
5. O recurso embutido é o próprio `schema.sql` do repositório, e o inicializador passa a ler o mesmo recurso. Se o
   inicializador tiver passos que o script não tem, um teste prova a equivalência no lugar da unificação.
6. O cenário `schema-script` do `real-package` passa a rodar o que o membro devolve.

Um `null` literal no segundo argumento do `AddNetApiFlowPostgreSqlStorage` passa a dar `CS0121`. É uma quebra só de
código-fonte, aceita, e o `CHANGELOG.md` a diz.

Linhas: 2 no `NetApiFlow.Storage.PostgreSql` pelas sobrecargas, e 1 em cada storage pelo script. Consumidores: o README dos
dois storages, o `schema.sql` (que é contrato), o `real-package` e o snapshot dos `.nuspec`, se o pacote mudar de conteúdo.

Esta tarefa prova o risco R-38 (D-399).

**O que o `develop` já tem e a tarefa precisa respeitar** (D-412):

- **A verificação de versão da 80.1.** Ela entra no `AddNetApiFlowPostgreSqlStorage` e no `AddNetApiFlowSqlServerStorage`
  antes desta tarefa. As duas sobrecargas novas do PostgreSQL registram a mesma verificação, de preferência por um caminho
  comum às três. Um teste prova o aviso por uma das sobrecargas novas.
- **A validação na partida fica no próprio storage.** O validador do núcleo (`NetApiFlowOptionsValidator`) é `internal`, e os
  storages não têm mais a concessão do núcleo (80.0). A mensagem segue o formato da 80.2: o nome da opção, o que está errado e
  o valor recebido.
- **A frase do schema que falta** (80.0, D-406). A `TraceStoreSchemaMissingException.MessageForTheUser` manda rodar o script do
  schema "as the README of the storage explains". O README de cada storage passa a citar o membro novo. Se a PR mudar a frase,
  ela muda junto no REST, no MCP e no `storage.schemaMissing` do `translations.ts`, nos dois idiomas, com as três guardas
  `80-0-schema-missing-*` atualizadas.
- **Os consumidores que faltavam.** A API pública: as linhas no `PublicAPI.Unshipped.txt` dos dois storages. O `CHANGELOG.md`:
  `### Added` para as sobrecargas, a ligação ao `IOptions<T>` e o membro do script, e `### Changed` para o `CS0121`. Os blocos do
  README que chamam o `AddNetApiFlowPostgreSqlStorage` passam um lambda, e não `null`, e continuam compilando: a PR os cola num
  app novo (D-247). Um storage escrito para uma versão anterior não é afetado, porque a interface não muda. O painel, o MCP, a
  demo e os samples não mudam. O board da Miro não é afetado, a não ser que a seção "Components" passe a citar o script.

**Pronto quando:** o teste das duas chamadas passa, as sobrecargas têm teste contra o banco real, o script devolvido com um
prefixo próprio cria as tabelas num banco vazio, e o `real-package` roda o script do membro.

## Tarefa 80.4: os contratos de borda (itens 37 e 38)

A folha decidiu (D-385):

1. O `detail` em todas as respostas de erro do REST do painel, com os textos do relatório da 78.4. O 503 do stream cita
   `Limits.MaxSseClients`.
2. Os seis parâmetros de consulta que hoje falham no binding passam a receber `string?` e a converter à mão.
3. Um caminho inexistente sob `/flow/api/` responde 404, e não mais 200 com o `index.html`.
4. No MCP, o `status` do `list_recent_traces` ganha `enum` com os cinco nomes, aceitando outra caixa. O texto numérico, o
   número sem nome e a lista passam a dar erro com a lista dos valores. O `limit` ganha `minimum` e `maximum`.
5. A descrição de `method` e `route` diz o que se mediu sobre a caixa e a barra final.

Sem linha pública. `### Changed` no `CHANGELOG.md`, com uma linha para o 404 e uma para a quebra do texto numérico.
Consumidores: o painel, o MCP (os testes e o README da seção), a demo, se ela gravar alguma resposta de erro (D-251), o
`contratos.md`, nas seções do REST e do MCP, e a tradução do painel, se uma tela mostrar uma chave do `translations.ts` no lugar
do `detail` (D-406).

**O que o `develop` já tem e a tarefa precisa respeitar** (D-412):

- **O `Limits.MaxSseClients` existe** desde a 80.2 (#684), com esse nome, no `LimitsOptions`. O 503 do stream o cita assim.
- **Duas respostas de erro nasceram antes desta tarefa.** O 503 do storage sem tabelas (80.0) já leva o `detail` com a
  `MessageForTheUser`. O 403 da política de escrita (80.5) vem antes desta tarefa na ordem da Executora e já nasce com `detail`.
  Esta tarefa confere que os dois estão no formato das demais respostas de erro, e não muda o texto deles sem passar pelo D-406.
- **O `real-package / comparison`.** O 404 no lugar do `index.html` e o erro do `status` numérico mudam o comportamento contra a
  `0.7.1`. Se o job acusar a diferença, ela entra no `expected-differences.json`, com a frase dela no `CHANGELOG.md`.
- **O board da Miro** não é afetado, e os samples e a API pública não mudam.

**Pronto quando:** um teste de host em `Production` prova que o `detail` chega a quem erra cada parâmetro, nenhuma tela do
painel começa com `api/` (conferido), e o schema do MCP é provado com o cliente oficial, nas três revisões do protocolo e nos
dois TFMs (D-282).

## Tarefa 80.5: os portões e o papel só leitura (itens 31 e 41)

A folha decidiu (D-383):

1. Os dois portões, do painel e do MCP, passam a um arquivo ligado numa subpasta nova de `src/Shared/` (por exemplo,
   `src/Shared/AccessGate/`), com dois ganchos: a recusa 404 do
   `CannotTellTheEndpoint` e o `MarkCurrent` do MCP. A política de CSP do documento fica só no painel. Nada muda na ordem das
   verificações nem nos textos de recusa. Isso substitui a parte (1) da D-234, e a tabela única de testes continua.
2. `NetApiFlowOptions.DashboardWritePolicy` (`string?`, padrão `null`), com a chave `NetApiFlow:DashboardWritePolicy`. Com um
   nome, o `DELETE /flow/api/traces` e o `POST /flow/api/deploys` avaliam também essa política e respondem 403 com
   `problem+json` se ela falhar. Com o `IFlowAccessFilter` registrado, o filtro continua decidindo sozinho (ADR-0015).
3. O `GET /flow/api/config` ganha o campo `writeAllowed`, calculado por requisição. **Nenhuma tela muda** (D-417). O painel não
   tem botão de limpar traces nem de marcar deploy: o `ApiService.deleteTraces()` e o `createDeploy()` existem desde a `0.1.0`, e
   nenhuma tela os chama. O campo fica como contrato para um botão futuro (item 98 do roadmap) e para quem chama a API REST.

Linhas: 2 no núcleo. Consumidores: a demo, com o campo nos `demo-fixtures` (D-251), o README e o `contratos.md`. Se o
`ClientApp` só mudar nas fixtures, o detector do `design-quality.md` não roda, e o gate do front continua valendo. O README
deixa de falar de um botão que não existe (D-417).

4. **Um teste que acha as rotas de escrita sozinho** (R-39, D-399). Ele lê as rotas da API do painel registradas no host e
   falha se uma rota com método que não seja `GET`, `HEAD` ou `OPTIONS` não avaliar o `DashboardWritePolicy`. Assim, uma rota
   de escrita nova numa versão futura não fica fora do papel só leitura sem ninguém ver. A troca do cookie da 80.6 é a exceção,
   dita no teste, porque é ela que autentica. O MCP fica fora, porque o protocolo usa `POST` também para ler e ele não
   tem ferramenta que escreva (folha da 78.2).
5. **O que a forma da 80.0 pede ao arquivo ligado** (D-410). Hoje o `RequestOriginGuard` e o `SecurityHeaders` existem
   duplicados em `Endpoints/` dos dois pacotes, e diferem só no namespace, no sujeito da mensagem e na política de CSP, que fica
   no painel. O arquivo ligado tem um namespace só, e as duas cópias saem. Ele usa só a API pública do núcleo, porque o MCP não
   tem a concessão (ADR-0030). O que o portão do painel usar de interno do núcleo fica no gancho do painel. Hoje nenhum projeto de
   teste vê o interno dos dois pacotes, porque o MCP não dá concessão a ninguém e o painel só a dá ao `NetApiFlow.IntegrationTests`,
   e por isso não há `CS0433`. Se aparecer, a saída é o `extern alias` do D-404.
6. **Os consumidores que faltavam** (D-410). O MCP: as recusas e os textos continuam os mesmos, provados pelo
   `McpAuthorizationMatrixTests`. A API pública: as duas linhas no `PublicAPI.Unshipped.txt` do núcleo. O `CHANGELOG.md`, em
   `### Added`. O 403 leva `detail` no formato da 80.4, e a frase é contrato (D-406): se o painel a mostrar, ela entra no
   `translations.ts` nos dois idiomas. Os samples não mudam, porque a opção nasce `null`. O board da Miro é afetado se a seção
   "Components" do `docs/architecture.md` ganhar a política de escrita, o que é o esperado, porque ela descreve o acesso ao
   painel. A Planejadora sincroniza depois do merge.

**Pronto quando:** a tabela única de testes passa nos dois pacotes, um teste prova o 403 com a política de escrita e o
`writeAllowed` falso, o teste das rotas de escrita passa, e a demo construída abre com o campo novo.

## Tarefa 80.6: o painel num app só com JWT (item 23, ADR-0031)

O ADR-0031 decidiu a opção 3, um cookie curto trocado uma vez pelo bearer, e as nove condições dele valem aqui. As que pedem
prova:

1. A troca é desligada por padrão. Quem não a liga fica com o comportamento de hoje, inclusive o 404 em produção.
2. O token vai no cabeçalho `Authorization` de um `POST` à rota de troca, passa pelo `RequestOriginGuard` e é validado pelo
   `JwtBearer` do app. Nunca é guardado.
3. O cookie é `HttpOnly`, `Secure`, `SameSite=Strict`, no caminho do painel, e expira no menor entre a duração configurada e o
   `exp` do JWT, sem renovação. A duração configurada tem padrão de 30 minutos e é validada na partida: precisa ser maior
   que zero (D-400). O `Secure` é sempre ligado (`CookieSecurePolicy.Always`), e não `SameAsRequest`: atrás de um
   proxy que termina o TLS, sem `ForwardedHeaders`, o app vê HTTP, e o `SameAsRequest` emitiria o cookie sem `Secure`. O
   caminho do cookie inclui o `PathBase`.
4. **O cookie só autentica as rotas do painel.** Um teste de host prova que o cookie mandado a uma rota da API do app que pede
   autorização recebe 401, e que o esquema do app continua sendo o JWT. Outro prova o caminho contrário: a política do painel
   aceita o esquema do cookie de forma explícita.
5. Com a troca ligada, a casca do painel responde sem credencial. As rotas de dados, o stream e as rotas que escrevem continuam
   exigindo a política.
6. O README diz o requisito do Data Protection com várias instâncias.
7. **O README conserta a frase do `.RequireAuthorization("YourPolicy")`** fora de `Development`, que num app só de JWT protege
   a API do painel, mas não o abre no navegador.

Linhas: cerca de oito no `NetApiFlow.Dashboard` (um método sobre o `AuthenticationBuilder`, uma classe de opções e a constante
do nome do esquema), nenhuma no núcleo. A rota de troca é contrato novo da API REST, e o `contratos.md` a registra.

Consumidores: o painel (a tela de colar o token, com o detector), o README nos dois idiomas, com o bloco compilado num app novo
(D-247), a demo, que não liga a troca e não muda, e o board da Miro, se o diagrama mostrar o caminho do painel.

**O que o `develop` já tem e a tarefa precisa respeitar** (D-412):

- **A 80.5 vem antes.** O `RequestOriginGuard` que a rota de troca usa é o do arquivo ligado da 80.5, em `src/Shared/`. O teste
  das rotas de escrita da 80.5 já existe quando esta tarefa começa, e ela acrescenta a rota de troca como a exceção dita nele.
- **O cookie e a política de escrita.** Com o `DashboardWritePolicy` (80.5) ligado, quem escreve pelo navegador chega com a
  identidade do cookie. A política de escrita aceita o esquema do cookie como a de leitura (condição 4), e um teste de host prova
  um `DELETE /flow/api/traces` com o cookie, com a política de escrita passando e falhando. O README diz isso junto do
  `DashboardWritePolicy`.
- **A validação da duração** segue o formato da 80.2: o nome da opção, "must be greater than zero" e o valor recebido.
- **A 80.4 vem antes.** As respostas de erro da rota de troca levam `detail` no formato dela.
- **Os textos novos do painel vão ao `translations.ts`, nos dois idiomas** (D-406): a tela de colar o token, os rótulos e os
  erros que ela mostra.
- **Os consumidores que faltavam.** A API pública: as linhas no `PublicAPI.Unshipped.txt` do painel. O `CHANGELOG.md`: `### Added`
  para a troca, e `### Fixed` para a frase do `.RequireAuthorization("YourPolicy")`. A PR diz se a frase consertada tem guarda
  (D-266). O app do usuário: a rota de troca não aparece no documento OpenAPI dele. O MCP: o cookie não autentica o endpoint do
  MCP, e um teste de host prova isso. O board da Miro é afetado, porque a seção "Components" do `docs/architecture.md` descreve
  o acesso ao painel e ganha a troca. A Planejadora sincroniza depois do merge.

No fim desta tarefa, a matriz de autorização é refeita, com o 41, o 31 e o 23.

Esta tarefa prova o risco R-37 (D-399).

**Pronto quando:** os testes de CSRF, de expiração, de troca de instância e de isolamento do cookie passam, um teste prova o
`Secure` com o app vendo HTTP atrás de um proxy e o caminho do cookie com `PathBase`, as duas linhas entram na matriz de
`PathBase` e proxy do D-318, um app só de JWT abre o painel num navegador em `Production`, e a matriz de autorização nova
está na PR. Um `DELETE` com o cookie passa pelo `RequestOriginGuard`: com um `Origin` de fora, é recusado; com o `Origin`
certo, é aceito ou recusado conforme a política de escrita (D-415).

## Tarefa 80.7: a contagem de canceladas (item 88)

A folha decidiu (D-386):

1. O `TraceStats` ganha `int? CancelledCount { get; init; }`, sem `required`. `null` quer dizer que o storage não informa, e
   `0` quer dizer que não há nenhuma.
2. Os três storages o preenchem com a lista de status que já leem.
3. O `GET /flow/api/metrics` ganha `cancelledCount`, e o `errorRate` não muda.
4. O cartão "Bem-sucedidas" mostra `total - erros - canceladas`. Com `null`, mostra o número de hoje marcado, com a dica nos
   dois idiomas.

Linhas: 2 no núcleo. No `CHANGELOG.md`, `### Added` para o `CancelledCount` e o `cancelledCount`, e `### Fixed` para o
cartão (D-400). Consumidores: o painel, a demo (a fixture `api/metrics` regravada, D-251)
e o app do usuário com storage próprio. A PR traz a linha no `guards.json`, com o teste de que uma trace cancelada não conta
como bem-sucedida, visto falhando antes (D-266).

**Pronto quando:** um storage compilado contra a `0.7` continua carregando e devolvendo as estatísticas (a linha "app do
usuário" da tabela de consumidores), e a demo construída mostra o cartão certo.

## Tarefa 80.8: explicar o trace lento (item 89)

A folha decidiu (D-387):

1. O cálculo fica no painel, com o `GET /metrics/components` que ele já lê. Sem requisição nova e sem campo novo.
2. Uma etapa fugiu do tempo de sempre quando a duração é `>=` o `p95`, `>=` três vezes a mediana, e passa da mediana por
   5 ms ou mais, com 10 execuções ou mais na estatística.
3. Entre as marcadas, o painel aponta a de maior tempo próprio, com o negativo das filhas paralelas tratado como zero.
4. Sem histórico, ou sem nenhuma marcada, o painel diz isso e cita a etapa de maior tempo próprio.
5. Com o tail sampling ligado, a explicação aparece com a ressalva de que o tempo de sempre vem de uma amostra.
6. Os números são constantes do painel, não opções.
7. As frases do relatório da 78.6 entram nos dois idiomas, revisadas pelo `writing-style.md`.

Sem linha pública. Consumidores: o painel (o gate do front e o detector do `design-quality.md`) e a demo, regravada com 10
execuções ou mais por rota e aberta construída (D-251).

**Pronto quando:** os testes do painel cobrem as cinco situações (uma marcada, várias com pai e filha, filhas paralelas, sem
histórico e tail sampling), e a demo construída mostra a explicação numa trace lenta.

## Tarefa 80.9: o guia do Datadog (item 90)

**Entregue** na #661 (`a94ceb4`), com o adendo de métricas, o item 6, na #674 (`c2e8b7e`). As duas foram aprovadas na revisão
da Planejadora no regime mínimo (D-397, D-401).

Um guia do NetApiFlow com o Datadog via OTLP, testado de ponta a ponta, que mostra o `db.query.text` da 79.2 (D-369).
**A conta já existe, e a tarefa roda fora da ordem da fase** (D-390). O dono criou o trial de 14 dias em 19/12/2026, e ele
acaba por volta de 02/01/2027. A tarefa depende só do `db.query.text` da 79.2, então ela roda logo depois do merge da 79.2,
antes da 79.3 e antes de a Fase 80 abrir. O resto da Fase 80 segue a ordem de baixo.

1. O app do guia usa um pacote construído a partir do `develop` com a 79.2, com `-p:Version=0.8.0-verify.<n>` e o
   `nuget.config` de `tests/manual-verification/` (D-153). Nunca o número real da `0.8.0`.
2. O guia mostra traces. Se ele quiser mostrar as métricas, isso espera a 79.1, que troca o `Meter` de lugar.
3. O guia não leva chave de API, e-mail nem nome da conta, nem no texto nem nos prints.
4. Se o guia não fechar dentro do trial, a PR diz o que ficou sem prova numa conta real, e o dono decide se cria outra conta.
5. Antes do release, a auditoria confere que nada das Fases 79 e 80 mudou o que o guia mostra. A única tarefa que toca o
   exportador é a 80.1, e ela só acrescenta um aviso de log.
6. **O adendo de métricas** (D-394). O guia entrou mostrando só traces (#661, `a94ceb4`). Depois do merge da 79.1, uma PR de
   docs acrescenta as métricas do `Meter` `NetApiFlow` chegando ao Datadog, com um pacote `0.8.0-verify.<n>` que já tem a
   79.1 e a mesma regra dos prints. Ele cai dentro do trial e antes do release. Se o trial acabar antes, vale o item 4. Depois
   do adendo, ou no fim do trial, o dono revoga a chave do guia no Datadog (`release-0.8.0.md`).

**Pronto quando:** o guia está em `docs/`, cada passo foi seguido numa conta real, e um print mostra o trace com os atributos.

## Tarefa 80.10: o aviso das variáveis OTLP por sinal (item 97)

Com o `AddNetApiFlowOtlpExport`, as variáveis `OTEL_EXPORTER_OTLP_TRACES_*` são ignoradas em silêncio. São as que as páginas
do Datadog e de outros backends mandam definir. O app sobe, não dá erro e não manda nada. A auditoria decidiu só o aviso,
sem código (D-392).

1. A seção "OTLP export" do `README.md` e a do `README.pt-BR.md` ganham o aviso, com o mesmo conteúdo: as variáveis por sinal
   (`OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` e as irmãs) não valem com o `AddNetApiFlowOtlpExport`. O que vale no lugar: as variáveis
   gerais (`OTEL_EXPORTER_OTLP_ENDPOINT`, `OTEL_EXPORTER_OTLP_PROTOCOL` e `OTEL_EXPORTER_OTLP_HEADERS`), ou o
   `ConfigureOtlpExporter`.
2. O aviso diz o motivo numa frase: o `AddNetApiFlowOtlpExport` usa o `AddOtlpExporter`, e o exportador só lê as variáveis por
   sinal com o `UseOtlpExporter`.
3. Duas fontes, citadas na PR, sem sonda nova. As variáveis gerais: o guia do Datadog (#661, `a94ceb4`), seguido numa conta
   real. As variáveis por sinal: o README do `OpenTelemetry.Exporter.OpenTelemetryProtocol` 1.20.1, a versão que o pacote traz.
4. O aviso não manda trocar para o `UseOtlpExporter` junto com o `AddNetApiFlowOtlpExport`. O exportador lança
   `NotSupportedException` quando os dois se misturam. Quem já configura o OpenTelemetry usa o `AddNetApiFlowSource()`, como a
   seção já diz.
5. O texto segue o `writing-style.md`, nos dois idiomas.

Sem linha pública e sem código. Consumidores: o README, sem bloco de código novo. Se o aviso trouxer um bloco, ele é colado
num app novo e compilado (D-247). O guia do Datadog continua igual.

**Pronto quando:** os dois READMEs têm o aviso, com as duas fontes citadas na PR.

## Tarefa 80.11: os prints do Datadog no site (pedido do dono)

O dono pediu, em 19/12/2026, que os prints do guia do Datadog também fossem para o site. O trabalho é no repositório
`netapiflow-site`, como a Fase 76 (D-338), e segue o padrão de branch e de commit dele. A Executora empurra a branch, abre
a PR e para. O merge é da auditoria (D-198).

O que a Planejadora leu do site em 19/12/2026, na `main` (`3127a7e`): duas páginas estáticas, `index.html` em português e
`en/index.html` em inglês, com o mesmo conteúdo, um `assets/site.css` e o workflow do quick start da Fase 76. A seção "O resto
do pacote" ("The rest of the package" em inglês) tem um cartão OTLP que cita Jaeger, Tempo, Aspire Dashboard e Honeycomb.

**A decisão: uma seção nova nas duas páginas que já existem, e não uma página nova.** É uma integração só. Uma página de
integrações com um item é estrutura para o que ainda não existe, e pediria navegação nova nos dois idiomas. Se uma segunda
integração ganhar prints, aí se decide a página.

1. **Onde.** Uma seção logo depois de "O resto do pacote", nas duas páginas, com um título que diga o que se vê (por exemplo,
   "O trace no Datadog"). Uma frase curta diz que o NetApiFlow manda os traces ao Datadog por OTLP, sem Agent e sem Collector,
   como o guia mostra. O cartão OTLP passa a citar o Datadog junto dos outros backends.
2. **As imagens.** Os quatro prints de `docs/images/datadog/` do repositório principal (`a94ceb4`), copiados sem mudar nenhum
   byte para uma pasta `assets/datadog/` do site, sem tirar prints novos. A PR mostra o hash de cada um nos dois lados. Cada
   imagem leva `loading="lazy"`, `width` e `height`, e uma legenda curta que diz o que ela mostra, tirada do texto do guia: a
   lista de spans, o flame chart, o texto do SQL no `db.query.text` e a busca pelo `netapiflow.trace_id`.
3. **Antes de copiar, a Executora olha cada print de novo,** com a regra da 80.9: nenhuma chave de API, e-mail, nome de conta
   ou de organização. Se aparecer algum, ela para e relata, e não edita a imagem.
4. **Os idiomas.** As duas páginas ganham a seção, cada uma no seu idioma, com o `alt` e a legenda traduzidos. Os prints são da
   tela do Datadog, em inglês, nas duas. O guia só existe em inglês. A página em português diz isso no link ("o guia, em
   inglês"), e não se traduz o guia nesta tarefa.
5. **Sem passo a passo no site.** O site mostra o resultado e aponta para o guia, que é a fonte dos passos. Copiar as variáveis
   e o código para o site criaria uma segunda cópia que diverge sem ninguém ver. Sem bloco de código, o workflow do quick
   start não muda.
6. **Só traces.** A seção não fala de métricas do NetApiFlow. O adendo de métricas do guia só vem depois da 79.1, e o site não
   promete o que o guia ainda não mostra. O `compute_stats` do guia, que liga as métricas de trace do próprio Datadog, também
   fica de fora.
7. **A marca.** O nome Datadog aparece no texto e nos prints, que mostram o uso real. O logotipo do Datadog não entra no site.
8. **O texto** segue o `writing-style.md`, nos dois idiomas.

**O momento.** A PR abre depois da 79.1, quando a auditoria a puser na fila, e **fica aberta até o release da `0.8.0`**. O merge
é no dia da publicação, junto da atualização do site para a `0.8.0`, como o passo 18 do `release-0.7.0.md` fez com a `0.7.0`.
Há dois motivos. O guia pede o NetApiFlow `0.8.0`, e o `db.query.text` do terceiro print não existe na `0.7.x` publicada: o site
no ar antes do release mostraria um atributo que quem instala hoje não recebe. E o link para o guia aponta para a `main`
(`blob/main/docs/guides/datadog.md`), onde o guia só chega com o release.

Consumidores: só o site. Nenhuma linha pública, nenhum código do repositório principal, e a demo do site não muda.

**Pronto quando:** as duas páginas têm a seção com os quatro prints, legenda e `alt` no idioma da página; os hashes batem com os
de `docs/images/datadog/`; o link para o guia responde depois do release; e um print de cada página, nos dois temas e em
390 px, está na PR.

## O fechamento (D-414)

A fase fechou em 21/12/2026. Cada tarefa entrou por uma PR própria, revisada pela Planejadora no regime mínimo (D-272), e a
auditoria fechou com o pacote real.

| Tarefa | Item | PR | Squash | Revisão | Situação |
|---|---|---|---|---|---|
| 80.0 | 57 | #682 | `116d942` | D-408 | Entregue |
| 80.1 | 59 | #696 | `0620e85` | D-416 | Entregue. A sonda com pacotes reais em descompasso fica para o fechamento, pela auditoria |
| 80.2 | 34 | #684 | `b783d9f` | D-411 | Entregue |
| 80.3 | 36 e 76 | #701 | `92a9d6f` | D-419 | Entregue, com a prova do R-38 |
| 80.4 | 37 e 38 | #703 | `9d14841` | D-420 | Entregue, com quatro guardas novas |
| 80.5 | 31 e 41 | #699 | `051d2e6` | D-418 | Entregue, sem tela nova (D-417). Afetou o board, sincronizado com `051d2e6` |
| 80.6 | 23 | #706 e #708 | `896ae2a` e `c697150` | D-421 e D-422 | Entregue. A sonda de fechamento achou o cookie autenticando o MCP com a política compartilhada, e a #708 corrigiu, com a guarda `80-6-cookie-mcp`. Afetou o board, sincronizado com `896ae2a` |
| 80.7 | 88 | #690 | `fdb4260` | D-415 | Entregue, com a demo regravada pelo gerador corrigido da #686 |
| 80.8 | 89 | #686 | `4f3f8c8` | D-413 | Entregue |
| 80.9 | 90 | #661 e #674 | `a94ceb4` e `c2e8b7e` | D-397 e D-401 | Entregue, com o adendo de métricas. A chave do trial foi revogada |
| 80.10 | 97 | #680 | `0d4f656` | D-408 | Entregue, só texto |
| 80.11 | Pedido do dono | site#5 | | | Aberta no `netapiflow-site`, e fica aberta até o passo 18 do release (D-393). Não segura o fechamento |

**O que o fechamento conferiu, além das linhas:**

- **A API pública**, medida pelo `git diff v0.7.1..bb20488` dos `PublicAPI.*.txt`, e não pela memória das PRs. A Fase 80 pôs 25
  linhas no núcleo (5 da 80.0, 16 da 80.2, 2 da 80.5 e 2 da 80.7), 4 nos storages (3 no PostgreSQL e 1 no SQL Server, da 80.3) e 8
  no painel (80.6). A #708 não mudou nenhuma. A versão inteira, no mesmo diff: o núcleo tem 31 linhas, que são as 25 da fase, as 2
  da 79.0 e as 4 `*REMOVED*` da 79.3. O painel tem 9, as 8 da 80.6 e 1 `*REMOVED*` da 79.3. O MCP tem 1 `*REMOVED*`, da 79.3. Cada
  linha estava prevista na folha (`contratos.md`, seção 4), e a revisão de cada tarefa conferiu a sua.
- **A matriz de autorização nova**, refeita inteira pela auditoria com o pacote real: 22 casos num app só de JWT, todos batendo
  (o parágrafo abaixo).
- **As duas linhas da matriz de `PathBase` e proxy do D-318.** Testes de host na #706 e um proxy reverso real no fechamento, em
  três montagens (o parágrafo abaixo).
- **As entradas do `CHANGELOG.md`.** A revisão de cada tarefa conferiu a sua linha. A #708 pôs duas em `### Fixed`.
- **Os riscos.** O R-37 (80.6), o R-38 (80.3) e o R-39 (80.5) passaram a `Mitigado` em `riscos.md`, com a prova citada.

**O pacote real do fechamento (auditoria, 21/12/2026).** A primeira rodada, com o `0.8.0-audit.6` em `896ae2a`, achou dois
defeitos: o cookie do painel autenticava o MCP quando o MCP usava a mesma política do painel, e o aviso `CoreVersionDiffers`
mandava voltar à versão menor. A #708 (`c697150`) corrigiu os dois (D-422). A segunda rodada empacotou os nove pacotes de
`c697150` como `0.8.0-audit.8`, e o núcleo sozinho como `0.8.0-audit.9`. A sonda rodou num app `net10.0` novo, em `Production`,
com o `JwtBearer` real e o trecho do README colado na ordem.

- **A matriz de autorização do app só de JWT bateu nos 22 casos.** A casca anônima dá 200, e a API e o stream anônimos dão 401.
  Um caminho desconhecido sob `/flow/api` dá 404 com `problem+json`. A troca dá 401 sem token, 403 com o papel errado e 403 com
  o `Origin` de fora. Para o Viewer, dá 204, com o cookie `__Secure-`, `HttpOnly`, `Secure`, `SameSite=Strict` e `Path=/flow`, que
  expira no `exp` do token (10 min) e não nos 30. O `writeAllowed` sai `false` para o Viewer e `true` para o Admin. O `DELETE` do
  Viewer dá 403 com o `detail`, e o do Admin dá 403 com o `Origin` de fora e 204 com o certo. O cookie dá 401 na API do app, e o
  stream com o cookie dá 200. No MCP, com a mesma política do painel listando o cookie, só o cookie dá 401, o bearer dá 200, o
  bearer mais o cookie dá 200 e o anônimo dá 401. O `status=Success,Error` dá 400.
- **No navegador**, num contexto limpo do Playwright, a tela pede o token, e o painel abre depois dele. O `document.cookie`, o
  `localStorage` e o `sessionStorage` ficam vazios, e o token não fica no DOM.
- **O descompasso de versão.** O núcleo `audit.9` com o painel e o PostgreSQL `audit.8` dá `NU1608` no build, e o
  `CoreVersionDiffers` aparece uma vez na partida, mandando todos os pacotes para a `audit.9`.
- **O `GetSchemaScript`** com o prefixo `acme_` troca o prefixo em 21 pontos, sem nenhum `netapiflow_` fora dos comentários, e um
  prefixo inválido dá `ArgumentException`.
- **O proxy reverso real**: um YARP 2.3.0 na frente do mesmo app, por HTTP, em três montagens. Sem `UseForwardedHeaders`, a troca
  dá 403, com a recusa do `Origin` que nomeia o `Host`, como o README descreve. Com o `UseForwardedHeaders` e o `XForwardedHost`, a
  troca dá 204, a configuração com o cookie dá 200, e o `DELETE` dá 204 com o `Origin` certo e 403 com o de fora. Com o
  `UsePathBase("/tools")` no proxy, que manda o `X-Forwarded-Prefix`, e o app com o `XForwardedPrefix`: a casca responde com
  `base href="/tools/flow/"`, o cookie sai com `Path=/tools/flow`, a configuração dá 200, o `DELETE` dá 204 com o `Origin` certo e
  403 com o de fora, um caminho desconhecido sob `/tools/flow/api` dá 404, e no MCP só o cookie dá 401 e o bearer 200. No
  navegador, o painel e o Histórico abrem sob `/tools`, com o `document.cookie` vazio. Um YARP que só corta o prefixo não manda o
  `X-Forwarded-Prefix`, e aí a casca sai com `/flow/`. É configuração do proxy, e virou o item 99 do roadmap.
- **O que a sonda não cobriu:** o PostgreSQL e o SQL Server reais, que ficaram com o job `real-package` do CI, verde em `c697150`;
  e o `net8.0`, que fica para o núcleo fixo do release.

**O board da Miro.** A 80.5 e a 80.6 mudaram só a seção "Components" do `docs/architecture.md`, e nenhum bloco Mermaid. A
Planejadora sincronizou o board com `051d2e6` (D-418) e com `896ae2a` (D-421), nos seis subtítulos dos dois idiomas, e a
auditoria conferiu as duas vezes por print sem login. O `docs/architecture.md` não mudou entre `896ae2a` e `bb20488`.

**O portão 4 vem logo depois.** Com a fase fechada, o portão 1 do `release-0.8.0.md` está completo, e o inventário completo
(portão 4, "O roteiro do inventário completo", D-409) começa com o pacote do `develop` desse momento, antes do núcleo fixo.

## Fora de escopo

- O item 58, que saiu da `0.8.0` (ADR-0030).
- O que a Fase 79 deprecia ou remove.
- Promover a opção pública os números do trace lento. Eles se revisam com dado real.
- O `get_trace` do MCP com a explicação do trace lento. Vira item do roadmap se um agente precisar.

## Critério que vale para a fase inteira

- Cada linha nova do `PublicAPI.Unshipped.txt` está prevista na folha. Cada uma dispara o inventário do D-318, item 3, e a
  auditoria decide.
- Cada PR tem a seção "Consumidores do contrato", com o board da Miro dito.
- Toda tarefa que toca o `ClientApp` roda o detector do `design-quality.md` e traz a contagem antes e depois.
- A demo construída é aberta em cada tarefa que a afeta (D-251).
- O congelamento da `0.8.0` continua valendo.

## Versionamento e fluxo

- `0.8.0`. Uma PR por tarefa, a partir do `develop`. A 80.0 vem primeiro, porque cria a pasta que a 80.1 e a 80.5 usam. A 80.5
  vem antes da 80.6. A 80.2 vem antes da 80.4, porque o 503 do stream cita o `Limits.MaxSseClients` que a 80.2 cria (D-400).
  As outras não dependem entre si. A 80.9 roda antes, logo depois da 79.2 (D-390). A 80.10 é só
  texto e não depende de nenhuma. A 80.11 abre depois da 79.1 e é mergeada no dia do release (D-393).
- A Executora abre a PR e para. O merge é da auditoria (D-198).
- O fechamento da fase é da auditoria, com o pacote real e o inventário do D-318.

## Relatório final

O que entrou em cada tarefa, com o PR e o squash. As linhas do `PublicAPI` que mudaram, por pacote, contra a folha. A matriz de
autorização nova. As entradas do `CHANGELOG.md`. O que ficou de fora, e por quê.
