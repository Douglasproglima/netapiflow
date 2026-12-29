# Fase 85: estabilização da `0.9.0`

**Aprovada pelo dono em 29/12/2026 (D-461).** Ele decidiu no mesmo dia que a `0.9.0` não tem data e só sai sem defeito nem dívida
técnica conhecida. A auditoria levou a lista a ele, com as perguntas do fim deste arquivo, e ele aceitou todas as recomendações.

**O que mudou nesta versão do plano, na retomada de 29/12/2026:**

- Entraram os 23 achados da leitura do `REVISOR-0.9.0`, feita no `develop` em `b2a8378`, como os itens 142 a 164.
- O REVISOR leu depois o diff até `b56315d` (#783, #780 e #787) e mediu de novo, na memória e no SQL Server. Daí vieram os itens 165 e 166,
  as duas causas do 147 e dois fatos novos no 26.
- Os desenhos do 93, do 126 e do 132 mudaram com as medições da DEV.
- O D.1 está entregue.
- As escolhas e as sobras viraram perguntas numeradas, no fim do arquivo.
- Depois da primeira leitura da auditoria, a DEV mediu o 142 e o 132, e o REVISOR mediu o 154, o 158 e o 159. Os desenhos do 142 e do 132
  mudaram de novo, e o 158 virou a pergunta P14.

## A triagem dos 138 itens do roadmap

Conferida contra o `develop` em `b2a8378`, em 29/12/2026, e acertada depois da #783. Situação de cada item:

| Situação | Quantos | Itens |
|---|---|---|
| Entregue ou fechado | 93 | Todos os que não aparecem nas linhas de baixo. O 137 e o 138 entraram pela #783 |
| Defeito aberto | 17 | 26, 93, 107, 108, 111, 116, 117, 118, 120, 123, 124, 126, 128, 132, 133, 134, 135 |
| Dívida técnica ou aviso que falta | 11 | 17, 18, 19, 24, 25, 27, 28, 29, 129, 130, 131 |
| Função nova ou ideia | 11 | 2, 4, 5, 6, 7, 10, 13, 14, 30, 58, 109 |
| Texto ou decisão de produto | 4 | 1, 20, 21, 22 |
| Sem trabalho a fazer | 2 | 62 (nunca reproduzido) e 69 (nota) |

**Como cada entrega foi conferida:** as PRs citadas na linha de cada item estão mergeadas. O código de cada uma não foi relido.

**O que a triagem corrigiu no registro:**

- **15 está entregue.** Nenhuma citação de fase ou decisão sobrou no código, e o CI falha se uma voltar (`scripts/check-citations.mjs`).
- **17, metade entregue.** O teste do limite pela altura existe. Restam os dois avisos visuais.
- **19, metade entregue.** O EF Core 10 roda no CI com o PostgreSQL. Falta com o SQL Server.
- **93 é mais largo.** Medido na `0.8.0` publicada, em `net10.0`: acontece também em `Production` com o `UseExceptionHandler`.
- **27 cresceu.** O laço de espera está repetido em mais de dez arquivos de teste, e não em três.
- **133 e 134 reproduzidos** na `0.8.0` publicada: a página abre com 200, e o script dela dá 404.

## Os itens novos

- **139, 140 e 141**, de 29/12/2026, da auditoria e da DEV. Já estão no roadmap, desde a #780.
- **142 a 164**, os 23 achados da leitura do `REVISOR-0.9.0`, que lê o código como um sênior purista. O número do item é o do achado mais
  141: o achado 1 é o item 142, e o achado 23 é o item 164. Entram no `roadmap-valor.md` quando o dono aprovar a lista.
- **165**, o achado A do REVISOR, da leitura do diff até `b56315d`. É antigo e tem a mesma raiz do 147.
- **166**, a parte do achado 21 que é defeito: os storages tratam o `Kind` da data cada um de um jeito. O REVISOR mediu. A outra parte do
  achado 21, trocar o tipo na API pública, continua como o item 162 e é a pergunta P10.

## A lista única

**Como se sabe:** MEDIDO quer dizer que alguém rodou e viu. CONFERIDO quer dizer que a auditoria leu no código ou no catálogo do
banco, que é a prova dos itens de estrutura. LIDO quer dizer só leitura. Ficam como lidos o 153, o 156 e
o 157 (lote H, com o desenho antes) e o 27 e o 130 (de leitura). Pela regra 6, cada um é medido ou conferido
antes de o lote dele começar.

**Gravidade:** alta põe a API do usuário em risco, grava um segredo, muda o que sai do NetApiFlow para outros sistemas ou deixa qualquer
um na internet calar o histórico. Média é um dado errado ou perdido dentro do NetApiFlow, na tela ou no banco, ou um custo medido grande.
Baixa é ruído, aparência ou custo pequeno.

| Item | O que | Como se sabe | Gravidade | Lote |
|---|---|---|---|---|
| 142 | O NetApiFlow anula a amostragem do OpenTelemetry do usuário | Entregue (#798) | Alta | F |
| 143 | Um método HTTP comprido cala o histórico por 30 s | Entregue (#790) | Alta | F |
| 144 | O storage em memória cresce sem teto entre as passadas da retenção | Entregue (#790) | Alta | F |
| 145 | Um segredo no caminho da URL de saída é gravado | Entregue (#790) | Alta (o REVISOR pôs média) | F |
| 167 | O que a máscara do 145 não pega: segredo só de letras, curto, no subdomínio ou numa mensagem, e o que ela mascara sem ser segredo | Entregue (#800) | Alta | F |
| 132 | As traces em andamento e na fila se perdem no desligamento, nas cinco montagens | Entregue (#807) | Média | A |
| 126 | O passo do SqlClient direto às vezes fica `Running` | Entregue (#807) | Média | A |
| 123 | O histórico volta depois da limpeza | MEDIDO | Média | A |
| 139 | O descarte de uma trace finge um `TraceCompleted` com sucesso | MEDIDO | Média | A |
| 146 | Parâmetro `nvarchar` contra coluna `varchar` no SQL Server | Entregue (#807) | Média | A |
| 147 | O filtro `to` perde a trace do próprio instante, no SQL Server e na memória | Entregue (#807) | Média | A |
| 148 | Uma página grande estoura o `int` | Entregue (#807) | Média | A |
| 111 | O SQL do Npgsql direto sem limite de tamanho, e o README promete o corte | MEDIDO | Média (o REVISOR pôs baixa) | A |
| 107 | Insights fala de um período que os dados não cobrem | MEDIDO | Média | C |
| 108 | Os filtros da demo não filtram | MEDIDO | Média | C |
| 149 | Commands aninhados do MediatR e tipos genéricos com nomes confusos | Entregue (#813) | Média | G |
| 150 | No `net8.0`, o `HttpClient` manda `traceparent` em trabalho de fundo, também com `Enabled = false` | MEDIDO | Média | G |
| 154 | O proxy perde as `InnerExceptions` de um `Task.WhenAll` | Entregue (#813) | Média (o REVISOR pôs menor) | G |
| 159 | O método que devolve `Task` nula deixa o passo aberto, e a exceção nasce no NetApiFlow | Entregue (#813) | Média (o REVISOR pôs menor) | G |
| 151 | O proxy faz reflexão a cada chamada | MEDIDO | Média | H |
| 152 | As estatísticas somam em C#, e cada clique num passo as pede | MEDIDO | Média | H |
| 153 | Uma conexão e uma transação por trace, sem lote | LIDO | Média | H |
| 29 | O MediatR sem registro não avisa | MEDIDO | Média | B |
| 18 | Os pisos nunca medidos | MEDIDO e entregue (#791) | Média | D |
| 168 | O `.trx` do `net8.0` é sobrescrito pelo do `net10.0`, e o registro de guardas só vê o `net10.0` | Entregue (#795) | Média | D |
| 172 | A spec de Componentes falha às vezes com o texto em inglês: o idioma vaza de outra spec | MEDIDO pela DEV2, uma falha em duas rodadas | Média | D |
| 174 | Os testes de alocação falham às vezes: o zero e o limite fixo dependem de quando o JIT troca o código | MEDIDO no CI (run 52600010297) | Média | D, com o 28 |
| 173 | Várias instâncias partindo juntas num banco vazio perdem gravações na criação do schema | Entregue (#807) | Média a alta, perda de dado, uma vez por banco | A |
| 175 | Descartar o app sem `StopAsync` registra `BackgroundService failed`, com o cancelamento do `PersistenceWriter` | MEDIDO pela auditoria, no `develop` e na `0.8.0` | Baixa | A |
| 116 | A falha que o app tratou pinta a rota de vermelho | MEDIDO | Média | E, escolha do dono |
| 120 | O erro na leitura não marca o comando | MEDIDO | Média | E, escolha do dono |
| 135 | O gRPC que falhou aparece como sucesso | MEDIDO | Média | E, escolha do dono |
| 93 | O cliente que desiste no meio da resposta fica `Success` | MEDIDO | Baixa | A |
| 117 | O SQL Server recusa a gravação de várias instâncias numa tabela nova | Entregue (#807) | Baixa | A |
| 166 | Os storages tratam o `Kind` da data cada um de um jeito: dois aceitam tudo como UTC, calados, e o PostgreSQL lança | Entregue (#807) | Baixa | A |
| 165 | Uma data muito antiga no `from` dá 500 no SQL Server e erro sem explicação no MCP | Entregue (#807) | Baixa | A |
| 160 | Um índice repetido nos dois bancos | Entregue (#807) | Baixa | A |
| 161 | O DDL em dois lugares em cada storage | Entregue (#807) | Baixa | A |
| 133 | O painel dentro de um `MapGroup` perde o script | MEDIDO | Baixa | B |
| 134 | O caminho do painel sem a barra no começo | MEDIDO | Baixa | B |
| 26 | A rota do OpenAPI na lista da Arquitetura, do Runner e da Insights | MEDIDO na memória e no SQL Server | Baixa | B |
| 25 | O painel sem o Angular construído dá uma mensagem que não ajuda | MEDIDO | Baixa | B |
| 130 | O nome de um teste do OpenTelemetry engana | LIDO | Baixa | B |
| 28 | Um teste de alocação instável | MEDIDO | Baixa | D, dentro do 174 |
| 27 | O laço de espera repetido nos testes | LIDO | Baixa | B |
| 124 | Quem só lê vê botões que recusam | MEDIDO | Baixa | B, escolha do dono |
| 118 | O mesmo cancelamento pelo app tem dois status | MEDIDO | Baixa | E, escolha do dono |
| 128 | Os botões de copiar o id falham calados | MEDIDO | Baixa | C |
| 131 | O logo do menu abaixo do mínimo da marca | CONFERIDO no código | Baixa | C |
| 17 | Dois avisos visuais do detector | MEDIDO | Baixa | C |
| 129 | O código da demo vai no pacote | MEDIDO | Baixa | C |
| 140 | A largura do nó do grafo é uma conta pelo número de letras | CONFERIDO no código | Baixa | C |
| 141 | A tela de Fluxo pede o `/traces/live` duas vezes | MEDIDO | Baixa | C |
| 169 | Num app sem documento OpenAPI, o painel pede o `/openapi/v1.json` em toda carga da tela de Fluxo, e o navegador mostra um 404 | Entregue (#804) | Baixa | C |
| 170 | A demo grava só a primeira página da lista: o Histórico mostra 50 traces, e as métricas dizem 113 | Entregue (#804) | Baixa | C |
| 171 | A medida do texto do nó copia à mão as fontes do estilo e só foi provada no Chromium | Entregue (#804) | Baixa | C |
| 155 | O `GeneratedRegex` com `NonBacktracking` não gera código | MEDIDO pela auditoria | Baixa | G |
| 156 | O `ConcurrentDictionary.Count` a cada requisição | LIDO | Baixa | H |
| 157 | O `CompleteTrace` copia os passos três vezes | LIDO | Baixa | H |
| 19 | O EF Core 10 com o SQL Server fora do CI | Entregue (#791) | Baixa | D |
| 24 | O aviso do Serilog sem `writeToProviders` | MEDIDO | Baixa | Fora, aceito pelo nome (P7) |
| 162 | `DateTime` e `LogEntry.Level` como texto na API pública | MEDIDO (a parte do `Kind` virou o 166) | Decisão | Fora, num ADR antes da `1.0` (P10) |
| 163 | `InternalsVisibleTo` do núcleo para o EF Core | CONFERIDO no código, e medido pela DEV | Baixa | Fecha sem código (D-463) |
| 164 | As extensões espalhadas em vários namespaces, fora do `Microsoft.Extensions.DependencyInjection` | CONFERIDO no código | Decisão | Fora, no mesmo ADR do 162 (P12) |
| 158 | Um ouvinte de terceiro na fonte do NetApiFlow que lança faz a chamada do usuário falhar | Entregue (#813) | Média | G |

**Onde o plano mudou a gravidade do REVISOR.** O 145 sobe para alta porque grava a chave de um serviço de terceiro no banco e na tela, e o
ADR-0007 manda nunca gravar dado sensível. O 154 e o 159 sobem para média: o 154 muda o que o código do usuário vê, e o 159 grava um passo
errado e faz nascer dentro do NetApiFlow a exceção que o usuário recebe. O 158 não se reproduziu como exceção do NetApiFlow, virou a
pergunta P14 e voltou ao lote G com o sim do dono. O 111 sobe para média porque o custo medido é grande e o README promete um corte que esse caminho não faz.

## Como a fase anda

Cada lote é uma PR, com um commit por item. Dois DEVs trabalham ao mesmo tempo, porque as partes não se cruzam.

| Lote | Quem | Itens | Começa quando |
|---|---|---|---|
| D, testes automáticos e CI | `DEV2-0.9.0` | D.1, matriz, 18, 19, 168 (entregues), 172, 174 (com o 28) | Faltam o 172 e o 174. Não muda o que o usuário vê |
| F, os graves | `DEV-0.9.0` | 142, 143, 144, 145, 167 | Entregue: o 143, o 144 e o 145 na #790 (`c7b6997`), o 167 na #800 (`0022e7d`) e o 142 na #798 (`60cfc49`) |
| A, gravação e storage | `DEV3-0.9.0` | 132, 126, 123, 117, 93, 111, 139, 146, 147, 165, 166, 148, 160, 161, 173, 175 | A PR1 entrou na #807 (`98f873b`), com o 132, o 126, o 117, o 146, o 160, o 161, o 173, o 147, o 165, o 166 e o 148. A PR2 traz o 139, o 123, o 93, o 111 e o 175 |
| C, painel e demo | `DEV2-0.9.0` | 107, 128, 108, 131, 17, 129, 140, 141, 169, 170, 171 | Entregue na #794 (`833d167`), e o 169, o 170 e o 171 na #804 (`d6a6768`) |
| G, instrumentação | `DEV2-0.9.0` | 149, 150, 154, 155, 158, 159 | O lote C entrar, e ele já entrou (#804). A G1 entrou na #813 (`14fec42`), com o 149, o 154, o 158 e o 159. Falta a G2, com o 150 e o 155 |
| B, rotas e registro | `DEV-0.9.0` | 133, 134, 26, 124, 29, 25, 130, 27 | O lote F entrar, sem esperar o A (D-466). O F já entrou (#798). O 133 e o 26 vêm depois do 139, do lote A |
| H, desempenho | `DEV2-0.9.0` | 151, 152, 153, 156, 157 | O desenho está fechado (D-466). Cada item começa quando os arquivos dele estiverem livres, pela tabela do lote |
| E, mudança de comportamento | `DEV-0.9.0` | 135, 118, 116, 120 | O lote A entrar, porque os dois mexem no middleware. O dono já escolheu (D-461). A auditoria liberou depois da PR1 do A: a DEV confere antes se cada item toca os arquivos da PR2 |

**A ordem do REVISOR.** Ele sugeriu os achados 1 a 3 na frente, 4 a 9 num lote só e 10 a 12 com desenho antes. O plano segue isso, com dois
ajustes. O 145 (achado 4) vai para a frente, com os graves. O 146, o 147 e o 148 (achados 5 a 7) vão para o lote A, que já mexe no
`SqlServerTraceStore.cs`, para os dois DEVs não mexerem no mesmo arquivo.

**Os arquivos que todos os lotes tocam** são o `CHANGELOG.md` e o `guards.json`. O segundo lote a entrar traz o `develop` e une o
`guards.json` por `id`.

**O que vale para todo item, sem repetir em cada um:**

1. O teste é visto falhando antes do conserto, e a linha dele entra no `guards.json` (D-266).
2. O corpo da PR traz os consumidores do contrato (D-251).
3. O item que muda o que o usuário vê ganha uma linha no `CHANGELOG.md`. O README muda junto quando hoje avisa do limite.
4. A auditoria testa o lote com o pacote real antes do merge, e não na véspera do release.
5. Se um item se mostrar maior do que o plano diz, ele sai do lote e volta para a Planejadora. O lote não espera por ele.
6. Um item LIDO é medido pela auditoria antes de o lote começar. Se não se reproduzir, sai do lote e volta para a Planejadora.

## Lote D: testes automáticos e CI

### D.1. O CI mais curto

**Entregue** (#787, squash `b56315d`).

Medido no run 52531957308: o job do Ubuntu levava 702 s e o do Windows, 527 s. A rodada no .NET 11 e as publicações AOT saíram para um job
próprio, em paralelo, só no Ubuntu, e a conferência do formato passou a rodar só no Ubuntu. O job novo precisa virar verificação
obrigatória, e isso é da auditoria.

### D.2. A matriz de combinações

**Entregue** (#788).

Um job novo, `matrix`, dentro do `real-package.yml`, em paralelo com os outros. Oito apps `WebApplication` com o pacote real, abertos num navegador:

| | Endereço | Acesso | Dados | .NET |
|---|---|---|---|---|
| 1 | raiz | sem login | memória | 10 |
| 2 | só `UsePathBase` | cookie | PostgreSQL | 10 |
| 3 | só `UsePathBase` | sem login | memória | 8 |
| 4 | `UseRouting` antes do `UsePathBase` | cookie | SQL Server | 8 |
| 5 | `UsePathBase` antes do `UseRouting` | leitura sem escrita | PostgreSQL | 8 |
| 6 | proxy que corta o prefixo | cookie | SQL Server | 10 |
| 7 | `MapGroup` | sem login | memória | 10 |
| 8 | raiz, `Production`, JWT | leitura sem escrita | SQL Server | 8 |

**O app** é um só, em `tests/real-package/matrix-app/`, com a linha escolhida por variável de ambiente. Tem um controller, uma Minimal API e um serviço rastreado. O `Program.cs` segue a ordem do README, e o que muda entre as linhas fica à vista nele.

**O script** é o `scripts/verify-matrix.mjs`. Usa o `app-harness.mjs` e o `browser-session.mjs`, que já existem. O proxy da linha 6 são poucas linhas de `node:http`: corta o prefixo, manda o `X-Forwarded-Prefix` e deixa o stream SSE passar.

**Em cada linha, o script confere:**

1. **As sete telas abrem** (Fluxo, Histórico, comparação, Componentes, Insights, Arquitetura e Runner), sem erro no console e sem resposta 4xx ou 5xx inesperada.
2. **O painel parado não pede nada.** Com a tela carregada e o app sem uso, zero pedidos novos em 10 s, em cada tela. O stream SSE aberto não conta. Uma aba por vez, porque várias esgotam as conexões do navegador e dão um zero falso.
3. **As rotas do painel não são gravadas,** e um 404 comum do app é.
4. **As datas sem fuso** no `from` e no `to` respondem 200.
5. **A sessão que acaba leva ao login,** nas linhas com cookie. O app tem uma rota que encerra a sessão, para o teste não esperar relógio.
6. **Quem só lê** não vê os botões de escrita e recebe a recusa na API, nas linhas 5 e 8.
7. **O app reinicia com a aba aberta,** e o clique seguinte no menu abre a tela.

**O tempo.** Quatro apps por vez, com alvo de até 6 minutos no job. Ele roda ao lado do `build-test`, então não alonga o CI. A espera de 10 s da conferência 2 não diminui: é ela que acha o laço.

**O controle.** A mesma matriz roda uma vez contra a `0.8.0` publicada, e o resultado vai no corpo da PR. As linhas 2, 3, 4 e 7 têm de falhar. Se passarem, o teste não presta.

**A ordem.** A linha 7 falha até o item 133 entrar. Ela nasce no script com a marca "falha conhecida: item 133", que **quebra o CI se a linha passar**. O lote B tira a marca.

**O que a matriz não cobre,** para ninguém supor: os dois idiomas, os dois temas e o celular, que ficam no `visual-quality` e na passada da auditoria; o MCP, que o job do pacote real já testa; e o gRPC, que entra com o item 135.

**Pronto quando:** as linhas passam no `develop`, as quatro do controle falham na `0.8.0`, e o job está no tempo.

### D.3. Os pisos nunca medidos (item 18)

**Entregue** (#791): o MCP desce para `2.2.0`, o `Npgsql` para `8.0.3` e o `FileProviders.Embedded` para `8.0.0` no `net8.0`. O
OpenTelemetry fica em `1.20.1`, e a descida para `1.16.0` vai com o 142.

Um por vez, no jeito do D-181: compilar contra a candidata, rodar a suíte daquele pacote e rodar `dotnet list package --vulnerable --include-transitive`. Os que faltam: `OpenTelemetry.Extensions.Hosting` e o exportador OTLP `1.20.1`,
`ModelContextProtocol.AspNetCore` `2.3.1`, `Npgsql` `8.0.5`, `MediatR` `12.5.0` e `Microsoft.Extensions.FileProviders.Embedded` nos dois .NET.

Se um piso menor funciona e não tem vulnerabilidade, o piso desce. Se não, a tabela da PR diz a versão tentada e o erro. **Baixar um piso não quebra ninguém. Subir não é permitido aqui.**

**Pronto quando:** cada piso tem uma linha na tabela, com a versão medida logo abaixo e o motivo de ela não servir.

### D.4. O EF Core 10 com o SQL Server (item 19)

**Entregue** (#791).

O PostgreSQL já roda com o EF Core 10 no CI. Falta o par com o SQL Server, em `net10.0`, com os testes de comando, de origem do erro e de cancelamento que já existem, ligados por link, como o `NetApiFlow.Npgsql10.IntegrationTests` faz.
O projeto novo leva a linha própria no `Directory.Packages.props`, sem `VersionOverride`.

**Pronto quando:** os mesmos testes passam no EF Core 9 e no 10.

### D.5. O registro de guardas cego para o `net8.0` (item 168)

**Entregue** (#795, squash `d96369b`): o passo espera 22 `.trx` e acha as 343 guardas, e a do `url.full` do .NET 8, da #790, passa no
`.trx` do `net8.0`.

A DEV achou na #790. O `build-test` grava um `.trx` por projeto com nome fixo (`--logger "trx;LogFileName=$1.trx"`), e o do `net10.0`
sobrescreve o do `net8.0`: o `dotnet test` avisa que sobrescreve. O passo `Check that every regression guard still exists and passes`
(`scripts/check-regression-guards.mjs`) só vê os testes do `net10.0`. Dois efeitos. Um teste que só existe no `net8.0` não pode ganhar linha
no `guards.json`, porque o passo não o acha. E um teste listado que passa no `net10.0` e falha no `net8.0` conta como verde no passo. O
`build-test` ainda falha nesse caso, mas pelo `dotnet test`, e não pelo registro. O caso de agora é o teste do `url.full` do
`HttpClientActivityTagBackfill`, que guarda o token do Telegram no export do .NET 8 e ficou sem linha.

O conserto: um `.trx` por framework, com o nome do framework no arquivo, e o passo lendo todos. Uma guarda passa só se for achada e passar
em cada framework em que existe. O passo falha também quando faltam arquivos: ele conta os `.trx` que esperava (cada projeto em cada
um dos frameworks dele, porque alguns só têm o `net10.0`) e para se vier menos, para o mesmo nome repetido não voltar a esconder metade dos testes sem ninguém ver. O
`check-regression-guards.test.mjs` ganha o caso com dois `.trx`, em que a guarda falha só no `net8.0` e o passo fica vermelho, visto
falhando antes do conserto. A linha da guarda da #790 entra quando isto estiver no `develop`.

**Pronto quando:** o passo lê os dois frameworks, e a guarda da #790 tem linha.

### D.6. A spec que depende da ordem (item 172)

A DEV2 achou no `npm run test:ci` do painel. A spec de Componentes falhou uma vez com o texto em inglês onde esperava português, e passou na
rodada seguinte (907 de 907). É anterior ao lote C. Um teste intermitente trava PR no CI sem defeito nenhum no código, e ensina a rodar de
novo até passar, que é o hábito que esconde uma falha de verdade.

A leitura aponta o caminho, sem prova. O `LanguageService` lê o idioma de `localStorage` (`naf-lang`) quando é criado, e o padrão é
`pt-BR`. A spec de Componentes conta com o padrão. Dez specs mexem no idioma, entre elas a `app.spec.ts`, a do `LanguageService`, a do
Histórico e a do Fluxo. Uma que troca para `en` e não limpa, rodando antes no mesmo ambiente, deixa a de Componentes em inglês.

O conserto:

1. **Reproduzir antes.** Rodar a suíte com a ordem aleatória do Vitest, com a semente anotada, até achar uma ordem que falha. Se o
   construtor do Angular não deixar passar a opção, rodar a spec de Componentes logo depois de cada uma das que mexem no idioma. A PR diz
   qual spec deixava o idioma trocado e a ordem que falhava.
2. **Isolar o estado em um lugar só.** Um passo comum a toda spec limpa o idioma guardado antes de cada teste, para nenhuma spec depender da
   ordem. A spec que deixava o idioma trocado também passa a limpar o que mexe.
3. **A spec de Componentes diz o idioma que espera**, em vez de contar com o padrão.

A prova é a ordem que falhava passando, e a suíte com ordem aleatória passando em várias sementes, com o resultado na PR. O item não ganha
linha no `guards.json`: o defeito é do teste, e a guarda é o passo comum do item 2. A PR diz isso, como pede o D-266.

**Pronto quando:** a ordem que falhava passa, e nenhuma spec do painel depende do idioma deixado por outra.

### D.7. Os testes de alocação que dependem do JIT (item 174, com o 28)

A auditoria achou no CI da #804, que não mexe em C#. O `UserRequestDelegateEndpointTests.IsMappedWithAnHttpMethod_WhenCalledAgain_AllocatesNothing`
falhou no `build-test` do Windows, no `net10.0` (run 52600010297): 816 B onde espera 0. No mesmo job, o `net8.0` passou, e os cinco runs
anteriores do `develop` também. O teste aquece com 1000 chamadas e mede 10 mil. A causa provável é o JIT: o aquecimento não garante que o
método já foi promovido ao código final, e a troca, que aloca na thread de quem chama, cai dentro do laço medido. O item 28 é o mesmo
padrão com limite fixo: o `ActivityStopped_ComparedToASpanWithACustomTag_TheNoTagCaseAllocatesLess` deu 2320 B contra um limite abaixo de
1920, no Windows e no `net8.0`. Os dois viram um item só, porque o defeito é do jeito de medir, e não de um teste.

São seis lugares que medem com o `GC.GetAllocatedBytesForCurrentThread`: o `UserRequestDelegateEndpointTests`, o `FlowActivityListenerTests`
(dois), o `OutboundUrlSanitizerTests` e o `StepTests`, no `NetApiFlow.Tests`, e o `StepRecordingAllocationTests`, no
`NetApiFlow.IntegrationTests`.

O conserto: uma medida só, usada pelos seis. Ela aquece, mede várias rodadas seguidas e devolve a menor.

- **O teste do zero continua exigindo zero**, na menor rodada. Uma alocação de verdade no código aparece em toda rodada, e a menor não a
  esconde. A troca do JIT acontece uma vez e some nas rodadas seguintes.
- **A comparação entre dois casos** (o 28) compara as menores rodadas de cada um, e não um limite fixo de bytes.
- Nenhum limite fica mais largo.
- **A mensagem de erro mostra todas as rodadas**, e não só a menor. A menor rodada esconderia uma alocação que acontece de vez em quando,
  como uma lista ou um cache que cresce. Com a mesma entrada isso não deve existir, mas quem investigar precisa ver o padrão.

A prova: a suíte de alocação em laço, num processo novo a cada vez, no Windows e no `net10.0`, antes e depois, com o número de rodadas e de
falhas na PR. Se a falha não aparecer antes, a PR diz isso, e o conserto entra pela causa medida no run 52600010297. Sem linha no
`guards.json`, porque o defeito é do teste, e a PR diz isso (D-266). O 172 e o 174 podem vir na mesma PR, porque os dois só mexem em teste.

**Pronto quando:** os seis usam a mesma medida, e o laço no Windows não acha falha.

## Lote F: os graves

**Entregue.** O 143, o 144 e o 145 entraram na #790 (squash `c7b6997`), o 167 na #800 (`0022e7d`) e o 142 na #798
(`60cfc49`). A #798 mudou a seção "Components" do `docs/architecture.md`, e por isso o board da Miro se sincroniza com o `60cfc49`.

**142, a amostragem do usuário anulada.** O `Sample` do `FlowActivityListener` devolve `AllDataAndRecorded` para toda atividade de uma
trace viva, e o .NET fica com a maior resposta entre os ouvintes. O REVISOR mediu com o OpenTelemetry a 10% (`ParentBased` com
`TraceIdRatio`): 1400 passos de `HttpClient` exportados, contra 301 sem o pacote. Quem chega com `traceparent` terminado em `-00` sai com
`-01`, em 200 de 200, e o serviço seguinte grava o que o primeiro mandou descartar. A auditoria confirmou no `net10.0`, no `audit.28` e na
`0.8.0` publicada. No `net8.0`, o REVISOR mediu 98 contra 1000.

O que vale no fim: quando alguém decide na raiz (o amostrador do usuário, pela instrumentação do ASP.NET Core, ou o serviço anterior, pelo
`traceparent`), o backend do usuário recebe o mesmo número de spans de `HttpClient` e de `Npgsql` com e sem o NetApiFlow, e o
`traceparent` que sai tem a mesma marca. Sem o `NetApiFlow.OpenTelemetry`, isso vale sempre.

**O primeiro desenho não fechou.** Ele tinha duas partes: o `AllData` no núcleo e o pacote ouvindo a fonte `Microsoft.AspNetCore`. A DEV
mediu as duas no `b56315d`, no .NET 8, no 10 e no runtime 11. A primeira vale e fica: com ela, o `HttpClient` exportado e o `traceparent`
que sai com `-01` passaram a bater com o que o amostrador escolheu, e o painel não perdeu nada. A segunda resolveu o `/orders`, com o span
`SERVER` e nenhum órfão, mas trouxe quatro problemas:

1. O pacote passou a exportar o `SERVER` das rotas do painel, do caminho do `ExcludePaths` e do 404. O `traceparent` do caminho do
   `ExcludePaths` saiu com `-01`.
2. No .NET 8 e no 10, o `SERVER` sai com o nome `Microsoft.AspNetCore.Hosting.HttpRequestIn` e sem tag. No runtime 11, sai com o
   `url.query` cru, o `url.path`, o `client.address` e o `network.peer.*`, o que o ADR-0007 proíbe.
3. Com um `TracerProvider` separado do usuário, o `SERVER` sai uma vez em cada exportador.
4. O `AddNetApiFlowSource()` sem a instrumentação do ASP.NET Core, que é o exemplo do README para quem já tem OpenTelemetry, passou de 40
   passos exportados, órfãos, para nenhum. Ninguém decide na raiz, e o `ParentBased` descarta tudo.

A causa é uma só. O pacote só conseguia a decisão da raiz trazendo para o export o span `SERVER`, que não é do NetApiFlow. Tirá-lo depois
pediria mudar a `Activity` que os outros exportadores também leem, ou segurar os passos até a requisição terminar, porque o `HttpClient`
termina antes do `SERVER`.

**O desenho novo: o pacote segue quem decidiu, e só decide quando ninguém decidiu.** São três partes.

1. **No núcleo, o `Sample` devolve `AllData`,** como no primeiro desenho. O núcleo nunca liga a marca de gravado. Sem o pacote, nenhum
   `-01` sai por causa do NetApiFlow.
2. **O pacote decide a raiz só quando ninguém decidiu.** O `NetApiFlow.OpenTelemetry` registra um `ActivityListener` próprio nas fontes
   que o núcleo rastreia (a `NetApiFlow` e as que o `ExternalSources` do app liga, `System.Net.Http` e `Npgsql`), pelas duas entradas (`AddNetApiFlowOtlpExport` e
   `AddNetApiFlowSource`), uma vez por processo. A auditoria mediu na #798 o que acontece quando ele ouve só a `NetApiFlow`: sem a
   instrumentação, a chamada de saída fora de um passo (um endpoint `RequestDelegate`) deixou de ser exportada (20 de 40, contra 40 da
   `0.8.0`), e o serviço chamado perdeu os passos (40, contra 60). No `Sample` de um passo, ele
   olha a `Activity` do servidor da requisição. Se ela chegou com `traceparent`, o serviço anterior decidiu. Se algum ouvinte escuta a fonte
   `Microsoft.AspNetCore` (a instrumentação do ASP.NET Core do usuário, um `TracerProvider` separado, outro agente), quem decidiu foi ele.
   Nos dois casos o pacote não participa, e o passo segue a decisão. Só quando não há `traceparent` e ninguém ouve a fonte do servidor, o
   pacote responde `AllDataAndRecorded` para os passos da requisição, que é o que o núcleo faz hoje. Um passo sem pai é ele mesmo a raiz, e
   aí quem decide é o amostrador do usuário, que ouve a fonte `NetApiFlow`. O pacote não participa. Vale para o passo fora de requisição e
   para a requisição rastreada sem `Activity` do servidor, o caso de um app sem provedor de log (`Logging.ClearProviders()`), que a 73.7
   (#571) passou a gravar. A regra de cima só vale quando existe a `Activity` do servidor.
3. **O pacote não traz nem exporta o span `SERVER`.** Ele não ouve a fonte `Microsoft.AspNetCore`. Quem quer o `SERVER` segue a receita do
   README, que existe desde a `0.6.0` e não muda: a instrumentação do ASP.NET Core, com o `Filter` do painel. Aí a raiz é decidida pelo
   amostrador do usuário, e os passos o seguem.

**Como reconhecer que ninguém decidiu, medido pela DEV** no .NET 8.0.34, no 10.0.16 e no runtime 11.0.1. Sem ouvinte da fonte
`Microsoft.AspNetCore`, o ASP.NET Core cria a `Activity` do servidor pelo construtor, e o `Source.Name` dela é vazio. Com a instrumentação ou
um `TracerProvider`, é `Microsoft.AspNetCore`. A regra, no `Sample` do passo: subir até o ancestral local mais alto. Se ele for a
`Microsoft.AspNetCore.Hosting.HttpRequestIn` com `ParentId`, o passo segue o pai. Sem `ParentId` e com o `Source.Name` preenchido, também
segue. Sem `ParentId` e com o `Source.Name` vazio, o pacote responde `AllDataAndRecorded`. Sem esse ancestral, o passo é a raiz, e o
amostrador do usuário decide. O reconhecimento depende de o núcleo nunca ouvir a fonte `Microsoft.AspNetCore` (`tracing.md`), e um teste
guarda isso.

Duas decisões da auditoria, dentro do desenho aprovado. Um ouvinte cru da fonte do servidor que responde `None` conta como "ninguém
decidiu", porque o critério é o `Source.Name` da `Activity`, e não o `HasListeners`, que vale para o processo inteiro. E sem `Activity` do
servidor, com o `Logging.ClearProviders()`, um `-00` que chega não é lido por ninguém: o passo é a raiz. É o limite que este plano já aceita,
e o README diz.

O que se espera em cada montagem:

| Montagem | Hoje | Com o desenho novo |
|---|---|---|
| Só o `AddNetApiFlowOtlpExport` | 40 passos e 20 `HttpClient`, órfãos. Nada do painel, do `ExcludePaths` e do 404 | Igual |
| O mesmo, com um `traceparent` `-00` chegando | Tudo exportado, e sai `-01` | Nada exportado, e sai `-00` |
| `AddNetApiFlowSource()` sem a instrumentação | 40 passos, órfãos | Igual |
| Chamada de saída fora de um passo (endpoint `RequestDelegate`), sem a instrumentação | 40 `HttpClient` exportados, e o serviço chamado grava 60 passos | Igual |
| `AddNetApiFlowSource()` com a instrumentação e o amostrador a 10% | Todos os passos, e `-01` em toda requisição rastreada | Só as requisições que o amostrador escolheu, com o `SERVER` e nenhum órfão |
| A receita do README: `AddNetApiFlowOtlpExport` com a instrumentação e o `Filter` | O `SERVER`, os passos e o `HttpClient` | Igual, e o amostrador passa a valer |
| Um `TracerProvider` separado com a instrumentação | Cada exportador com o seu | Igual, e os passos seguem a decisão da raiz |
| Requisição rastreada sem `Activity` do servidor (`Logging.ClearProviders()`) | Os passos exportados | O passo sem pai é a raiz, e o amostrador do usuário decide. Com o amostrador padrão, igual a hoje |
| Sem OpenTelemetry | `-01` em toda requisição rastreada | Nenhum `-01` |

**O que sobra, e o README diz.** Sem a instrumentação do ASP.NET Core, ninguém decide na raiz, e o amostrador do usuário não vale para os
passos do NetApiFlow. O pacote exporta os passos de toda requisição rastreada, como hoje, e o trace continua sem o `SERVER`. O README troca a
frase de hoje ("The sampler of your own OpenTelemetry setup does not apply to these spans") por isso, e diz que é a instrumentação que faz o
amostrador valer. Quando o pacote decide sozinho, uma linha de log `Information`, uma vez por processo, diz o mesmo.

**O piso do OpenTelemetry desce para a `1.16.0` nesta PR.** A DEV2 mediu no D.3: a `1.16.0` compila nos dois .NET, passa os 62 testes do
pacote e não tem vulnerabilidade conhecida. A `1.15.3` não compila, e da `1.9.0` à `1.15.2` há vulnerável. A descida vem aqui, e não no D.3,
porque o README manda pôr a instrumentação na mesma versão do SDK que o pacote traz, e com o piso em `1.16.0` quem segue essa frase cai na
mistura de versões que dá `MissingMethodException`. O README passa a dizer como deixar numa versão só os pacotes do OpenTelemetry que o app
tem. O bloco é colado num app novo, nos dois .NET, com o pacote real (D-247), e a descida entra em `### Changed` do `CHANGELOG.md` (D-181).

**O que muda para quem usa** é a pergunta P16, que revê a P9. Os textos que mudam juntos: o `README.md` (perto das linhas 1241 a 1260), o
`README.pt-BR.md` (perto da linha 1254), o `src/NetApiFlow.OpenTelemetry/README.md` (linhas 32 e 33), o XML do `AddNetApiFlowOtlpExport` e
do `AddNetApiFlowSource`, que hoje diz "and nothing else", e o `Program.cs` da sonda em
`tests/manual-verification/Fase59ReadmeVerdadeiroVerification/ProbeApp` (linha 77). O `docs/architecture.md` muda se descrever a
amostragem, e então o board da Miro fica afetado. A PR diz qual dos dois. O CHANGELOG diz em `### Fixed` e em `### Changed`. O `### Changed` diz também o efeito no serviço seguinte: hoje,
uma chamada de saída de um app com o NetApiFlow leva `-01`, e um serviço seguinte com `ParentBased` grava tudo o que vem desse app. Depois,
ela leva a marca que a amostragem do app decidiu, e esse serviço passa a gravar só o que foi amostrado.

**O teste.** A tabela acima vira teste no job do pacote real, com a versão publicada como controle, nos dois .NET e no runtime 11. A linha do
`AddNetApiFlowSource()` sem a instrumentação está nela, porque é a que o primeiro desenho quebrou. O custo do `Sample` novo é medido pela
alocação.

**143, o método HTTP comprido que cala o histórico.** A coluna `method` é `varchar(16)` no `schema.sql` dos dois bancos e no
`SqlServerSchemaInitializer`. O REVISOR mediu no LocalDB: três requisições anônimas com um método de 20 letras fazem três gravações
falharem, e três falhas seguidas abrem o circuito do `PersistenceWriter`. Nada é gravado por 30 s, e qualquer um na internet repete isso.
No PostgreSQL é igual, medido pela auditoria no 16.16: cada gravação falha com o `22001`, "value too long for type character
varying(16)", o circuito abre na terceira, e 100 requisições comuns nos 6 s seguintes não gravam nenhuma trace. São dois defeitos.

1. **O tamanho.** Cada storage corta cada texto ao tamanho da coluna antes de gravar, e não só o método. Hoje são o `method` (16) nos dois
   bancos, e o `route_template` e o `route_key` (400) no SQL Server. O teste percorre as colunas de texto de cada banco e grava em cada uma
   um valor com um caractere a mais. A coluna não cresce, porque crescer pede mudar tabela que já existe, e cortar resolve sem isso.
2. **O circuito.** Um dado que o banco recusa não abre um circuito feito para banco fora do ar. O storage reconhece o erro de dado do
   próprio banco e avisa o núcleo com um tipo de exceção público. No PostgreSQL, é a classe `22` do `SqlState`. No SQL Server, o
   `SqlServerTraceStore` grava pelo `SqlBulkCopy`, e não por `INSERT`, e a DEV mediu no LocalDB, no `develop`: o método de 20 letras dá a
   `SqlException` 4815, "invalid column length from the bcp client", e não a 8152 nem a 2628. Uma rota de 401 caracteres nem chega ao
   banco: o próprio `SqlBulkCopy` lança uma `InvalidOperationException`, sem número e com a mensagem no idioma da máquina. A auditoria
   decidiu com a DEV: no SQL Server, o dado recusado é a `SqlException` 4815, 8152 ou 2628. A `InvalidOperationException` do cliente não
   conta como dado recusado, porque o pool de conexões esgotado também a lança, e esse caso precisa abrir o circuito. O corte do passo 1
   evita que ela aconteça por tamanho. O tipo de exceção público segue o exemplo da `TraceStoreSchemaMissingException` (ADR-0030). O
   gravador descarta essa trace, conta no `netapiflow.persistence.failures`, registra no log, e o circuito não anda. É API pública nova, com a linha no `PublicAPI.Unshipped.txt`.
3. O caractere nulo numa mensagem de erro. No SQL Server, a DEV mediu que ele é gravado igual. No PostgreSQL, que pode recusá-lo em
   `text`, a DEV mede. Se recusar, o corte do passo 1 o troca.

O teste: três requisições com um método de 20 letras, e a quarta, comum, é gravada, nos dois bancos.

**144, a memória sem teto.** Com o storage em memória, o `MaxTraces = 1000` só vale na passada da retenção, a cada 5 minutos
(`RetentionInterval`). Entre uma passada e outra, a lista cresce sem limite. O REVISOR mediu 412.738 traces e 524 MB em 22 s de carga. Uma
API com tráfego cai por falta de memória, o que a regra "nunca derrubar a API do usuário" proíbe.

O conserto: o `InMemoryTraceStore.SaveAsync` tira a mais antiga quando passa do `MaxTraces`, na hora. A passada da retenção continua, para
o `MaxAge`. O teste grava dez vezes o `MaxTraces` e confere o número depois de cada gravação. A carga do REVISOR, refeita, vai no corpo da
PR, com a memória antes e depois.

**145, o segredo no caminho da URL de saída.** O `OutboundUrlSanitizer` tira a query e o fragmento e mantém o caminho. Há serviços que
põem a chave no caminho: o Telegram (`/bot<token>/sendMessage`) e o webhook do Slack (`/services/<time>/<canal>/<segredo>`). O REVISOR
mediu os dois gravados por inteiro.

O conserto: cada segmento do caminho que pareça um segredo vira `*`. Parece segredo o segmento com 16 caracteres ou mais que mistura letra
e dígito, e o formato `<número>:<texto>` do Telegram. Os casos do teste são os dois do REVISOR e um caminho comum (`/api/orders/42`), que
não muda. O CHANGELOG diz em `### Changed` que o caminho de uma chamada de saída pode aparecer com `*`.

**167, o que a máscara do 145 não pega.** A #790 segue a regra do 145 à letra. A auditoria testou com o pacote real, e uma leitura
independente achou o resto. Escapam inteiros:

- Um segredo só de letras. O do webhook do Slack tem 24 caracteres entre letras e dígitos, e cerca de 1 em cada 68 sai sem nenhum dígito. A
  auditoria provou com o pacote real: `ZxkQmNpLvRtYwBcJaHgFdSeQ` saiu inteiro.
- Um segredo curto. O do Zapier (`hooks.zapier.com/hooks/catch/<conta>/<segredo>/`) tem 7 caracteres.
- Um segredo no subdomínio, como no Pipedream (`<segredo>.m.pipedream.net`). A regra não olha o host.
- Uma URL dentro de uma mensagem de exceção ou de log. O `ErrorMessageSanitizer` não tem a regra do caminho.

E ela mascara o que não é segredo. A forma do Telegram pega métodos do Google, como `/v3/projects/123456:translateText` e `/v2:batch`. A
regra dos 16 caracteres pega slug e arquivo com número, como `dotnet-10-whats-new` e `report-2024-12-29.pdf`. O acento escapado
(`promo%C3%A7%C3%A3o`) a DEV corrige na própria #790.

O conserto tem três partes.

1. **Uma regra por serviço conhecido.** Onde o serviço põe a chave na URL, a regra sabe onde ela está e mascara sem adivinhar. A lista,
   lida pela DEV na documentação oficial de cada serviço (D-465):
   - Slack: `hooks.slack.com/services/`, os três segmentos (docs.slack.dev, incoming webhooks).
   - Discord: `/api/webhooks/{id}/{token}` e `/api/v{n}/webhooks/{id}/{token}`, o id e o token
     (docs.discord.com/developers/resources/webhook), no `discord.com` e no `discordapp.com`. O domínio antigo ainda responde, e uma URL
     antiga guardada na configuração aparece numa mensagem de erro.
   - Telegram: `api.telegram.org/bot<token>/` e `api.telegram.org/file/bot<token>/`, o segmento `bot<token>`. O método e o caminho do
     arquivo ficam (core.telegram.org/bots/api).
   - Zapier: `/hooks/catch/{conta}/{segredo}/`, a conta e o segredo, que pode ter vírgulas, no `hooks.zapier.com` e no `zapier.com`
     (help.zapier.com, artigo 8496288690317).

   O Pipedream saiu da lista. Os Workflows dele foram descontinuados, estão fora do ar desde 04/12/2026, e não há documentação viva da forma
   `<segredo>.m.pipedream.net`. Era a única regra que olhava o host, e com ela sai: um segredo no nome do host passa a ser sobra, como na
   P17. A lista fica num lugar só, e a PR diz de qual documentação veio cada forma.
2. **A regra genérica fica para o resto, com menos falso positivo.** Ela passa a medir o trecho contínuo de letras e dígitos, e não o
   segmento inteiro. Parece segredo o trecho de 16 ou mais caracteres que mistura letra e dígito. A forma `<número>:<texto>` sai da regra
   genérica e fica só na regra do Telegram. Quais caracteres separam um trecho do outro, o DEV decide por uma tabela medida: os falsos
   positivos acima não mudam, e nenhum token de formato conhecido escapa (base64url de 24 e de 32 caracteres, JWT, `ghp_`, `sk_live_`).
3. **A mesma regra na mensagem de erro e de log.** O `ErrorMessageSanitizer` aplica as regras do caminho e do host às URLs que acha numa
   mensagem, com o mesmo código do `OutboundUrlSanitizer`.

No .NET 8, o próprio NetApiFlow escreve o `url.full` na `Activity` do runtime (`HttpClientActivityTagBackfill`), e a #790 já aplica a
máscara ali. As regras novas valem também ali. No .NET 10, quem escreve é o runtime, e o `url.full` do span dele, exportado com o
`IncludeHttpClientSource`, sai como o runtime o escreveu. O NetApiFlow não muda a `Activity` de outro, pela mesma razão do 142. O README já
avisa disso, e o padrão do `IncludeHttpClientSource` continua `false`.

O que sobra é a pergunta P17: um segredo curto ou só de letras, num serviço que a lista não conhece, continua passando, e um segredo no nome
do host também (D-465). Não há como reconhecer um segredo qualquer sem mascarar também o que não é.

O teste usa uma tabela de URLs nos dois .NET: um caso por serviço conhecido, com o segredo só de letras do Slack e o curto do Zapier, os
falsos positivos acima, os tokens de formato conhecido e uma mensagem de exceção com uma URL dentro. O README diz quais serviços a máscara
conhece pela forma, e o CHANGELOG diz em `### Changed`.

## Lote A: gravação e storage

**A PR1 entregue** na #807 (squash `98f873b`): o 132, o 126, o 117, o 146, o 160, o 161, o 173, o 147, o 165, o 166 e o 148. A PR2,
do DEV3, traz o 139, o 123, o 93, o 111 e o 175.

**132, as traces perdidas no desligamento.** A DEV mediu com um banco de verdade (LocalDB), nos dois .NET, em cinco montagens: o
`WebApplication`, a classe `Startup`, o `web.ConfigureServices` e o `host.ConfigureServices` antes e depois do `ConfigureWebHostDefaults`.
Nas cinco, as requisições em andamento na parada respondem 200, e só de 0 a 2 das 5 traces delas chegam ao banco. A causa vale para todas:
o `ExecuteAsync` passa o `stoppingToken` ao `SaveAsync`, a gravação em curso é cancelada, e o resto da fila fica sem leitor. Na montagem
com o `host.ConfigureServices` depois, o gravador ainda para antes do servidor HTTP.

O conserto precisa de duas mudanças. A DEV mediu cada uma sozinha e as duas juntas:

| Mudança | Traces das requisições em andamento salvas |
|---|---|
| Só esvaziar a fila no `StoppedAsync` | 4 de 5 em quatro montagens, 5 de 5 na do `host.ConfigureServices` depois |
| Só não cancelar a gravação em curso | 5 de 5 em quatro montagens, 0 de 5 na do `host.ConfigureServices` depois |
| As duas | 5 de 5, e 10 de 10, em dez execuções |

1. **A gravação em curso não usa o `stoppingToken`.** Usa um token próprio, que vence no prazo da parada.
2. **O resto da fila é gravado no `StoppedAsync`** do `IHostedLifecycleService`, que o host chama depois de parar todos os serviços, o
   servidor HTTP incluído, em qualquer ordem de registro. A interface existe no .NET 8 e no 10. Falta medir com o
   `ServicesStopConcurrently`.
3. **Um prazo só para as duas:** 5 s a partir do começo da parada, ou menos, se o token do `StoppedAsync` vencer antes. O prazo é uma
   constante, sem opção nova.
4. **Com o banco fora do ar, não espera.** Com o circuito aberto, conta, registra e sai. Se uma gravação falha durante a parada, o resto
   não é tentado. A DEV não mediu esse caso, e o teste o cobre.
5. O que sobrar, e a trace que chega com a fila já fechada, contam no `netapiflow.persistence.dropped` e saem numa linha de log, com o
   número. Nenhuma some calada.

O custo medido: a parada passou de 0,6 s para até 1,9 s no LocalDB, e para 4 s com um storage lento. O README diz que a parada pode levar
até 5 s a mais quando há traces na fila.

Os testes, nas cinco montagens, com um storage lento: as traces das requisições em andamento na parada e as que esperam na fila são
gravadas. Outro prova que um storage travado não segura a parada além do prazo, e outro, que um banco fora do ar não a atrasa. A sonda da
DEV, com o LocalDB, vai no corpo da PR.

**A prova com o pacote real**, da auditoria, na leitura da #807: com a parada logo depois da carga, a `0.8.0` gravou 0 de 2000 traces
sem avisar, e a PR gravou ou avisou as 2000.

**126, o comando que não fecha.** A DEV mediu com o driver `6.1.8`: de 2 a 5 passos `Running` em 9600 requisições. Com o `8.0.0`, nenhum. A
duração que engolia código do app não se reproduziu, e saiu da lista. O conserto: uma requisição terminada nunca tem um passo do SqlClient
`Running`. No fim da requisição, o passo de comando que ainda estiver aberto fecha, com a duração até ali, junto com os passos que o
`CloseStepsLeftOpen` do middleware já fecha. O aviso do driver que chega depois é ignorado. O teste força a
ordem: termina a requisição antes de o `WriteCommandAfter` chegar.

**O status do comando que ficou aberto (D-467).** A auditoria decidiu na leitura da #807. O comando disparado sem `await` que ainda está
aberto quando a requisição termina fecha `Error`, mas sem ser a origem do erro (`isErrorOrigin` falso). Assim ele não pinta o endpoint e
não entra na taxa de erro de uma requisição que respondeu 200. Se o cliente desistiu, o passo segue o endpoint e fica `Cancelled`. O
motivo é uma medida do REVISOR: com a regra dos passos órfãos, um `WAITFOR` sem `await`, que terminou bem 2 s depois, deixava o endpoint
vermelho. A linha do `isErrorOrigin` no `contratos.md` ganha esse caso depois do merge.

**123, o histórico que volta depois da limpeza.** O `DELETE` descarta o que está na fila da própria instância e espera a gravação em curso, antes de apagar. O teste usa um storage lento. A confirmação do botão e o README deixam de avisar disso e passam a
falar só de outras instâncias.

**117, a gravação que o SQL Server recusa.** A `SaveAsync` do SQL Server repete a gravação uma vez, em outra transação, quando o erro é o 4891 ou o 1205. A transação que falhou não deixou nada gravado, então repetir não duplica. A prova é a carga da auditoria: 4 gravadores numa
tabela nova, sem nenhuma perda. O DEV3 mediu no commit `3eb9ce7`: de 12 a 15 perdas em 4000 gravações antes, e 0 em 12000 depois, com 136 B
a mais por gravação.

**93, o cliente que desiste no meio da resposta.** Medido na `0.8.0`, com uma resposta que já começou:

| Montagem | Trace |
|---|---|
| `Development`, com a página de erro | `Success` 200 |
| `Production`, com `UseExceptionHandler` | `Success` 200 |
| `Production`, sem tratador | `Cancelled` 200 |

O ASP.NET engole a exceção, e o 499 só é escrito quando a resposta não começou. A DEV mediu que, na Minimal API, o passo da rota termina
`Success` nesse caso. Então o "passo da rota cancelado", do desenho anterior, não serve.

O sinal que já existe é o `FlowRequestState.ClientAbortedTheRequest`, verdadeiro quando o cliente desistiu antes de a requisição terminar no
middleware. A regra de hoje, o `ClientAbortWasSwallowedByTheFramework`, pede esse sinal **e** o 499. O conserto: com a resposta já começada,
o sinal sozinho basta, e a trace é `Cancelled`. O HTTP gravado continua 200, que foi o enviado.

1. **O controle:** o cliente que desconecta depois de a requisição terminar continua `Success`. O DEV prova primeiro que o sinal fica falso
   nesse caso, porque o estado é marcado como terminado antes.
2. O sinal não depende de passo nenhum. Vale também com o `CaptureMinimalApiEndpoints = false` e numa trace sem passo, então a sobra do
   desenho anterior deixa de existir, se a medição confirmar. É a pergunta P8.
3. Os três casos da tabela, nos dois .NET, com controller e com Minimal API.

**A condição que faltava, achada na revisão da #816.** O sinal sozinho não basta. A auditoria reproduziu um cliente que recebeu a
resposta inteira e fechou a conexão enquanto um middleware ainda trabalhava depois do `next()`: 10 de 10 traces `Cancelled` na PR, e
`Success` na `0.8.0`. A regra vale pelo resultado, e o mecanismo fica para a PR:

- **`Success`** quando o cliente recebeu a resposta inteira. Vale com um middleware trabalhando depois do `next()`, e isso é obrigatório.
  Vale também com o endpoint trabalhando depois de escrever a resposta inteira, com `Content-Length`, e isso é pedido: se só sair
  embrulhando o corpo da resposta, ou com uma alocação nova por requisição, o DEV3 para, e a auditoria decide.
- **`Cancelled`** quando a resposta foi cortada no meio.

O caso do middleware vira um controle, visto falhando na regra anterior, e o do endpoint também, se entrar. O parágrafo do `Cancelled`
no `contratos.md` espera a regra final da PR.

**O mecanismo, aceito pela auditoria (D-468).** A página de erro e o `UseExceptionHandler` engolem a exceção do cliente que saiu, sem
deixar sinal no middleware. O núcleo passa a assinar o `AppDomain.CurrentDomain.FirstChanceException`, uma vez por processo, para ver
uma `OperationCanceledException` ou uma `IOException` lançada na requisição. A auditoria mediu com o pacote real, no head `b13e609`: quem
lê a resposta inteira e fecha fica `Success`, nos dois casos de cima, e a resposta cortada fica `Cancelled` nos três modos da tabela. O
custo ficou no ruído: 20 mil exceções em 44,7 ms, contra 45,9 ms na `0.8.0`. As três condições do D-468 valem para a PR.

**O resto aceito do 93.** Uma resposta cortada em que o app não lança nada continua `Success`, como na `0.8.0`. Sem exceção, o gancho
não tem o que ver.

**139, o descarte que finge um sucesso.** Num app com `UsePathBase`, uma rota excluída do rastreamento é publicada como `(unmatched)` e descartada em seguida, e o descarte manda um `TraceCompleted` com `Success`. A tela de Fluxo recarrega tudo a cada chamada dessas,
como a de um health check. A auditoria mediu em 29/12/2026, sob `/loja`, com
uma chamada por vez: seis pedidos na tela de Fluxo, o mesmo que uma requisição gravada de verdade, e quatro deles leem o storage (`/metrics`, `/metrics/components` e dois `/traces`). As outras telas fazem um, o `/traces/live`. Na raiz, zero. O `contratos.md` descreve esse evento como de propósito, então o contrato muda junto:

1. O `FlowEventType` ganha `TraceDiscarded = 6`, no fim, e o descarte passa a usá-lo. É API pública nova.
2. O painel tira a linha da lista ao vivo e não recarrega nada.
3. **O `TraceStarted` também faz a tela recarregar.** Trocar só o evento do fim não basta: a exigência é que um descarte não leve nenhum pedido ao storage. O `/traces/live` pode ficar, porque só lê a memória.

**111, o SQL do Npgsql sem limite.** O REVISOR mediu com o `CaptureSqlText` ligado e o `ExternalSources = Npgsql`, no PostgreSQL 16.16.
Pelo Npgsql direto, nenhum limite corta o texto: um comando de 1 MB grava 1.048.591 caracteres na tag `sql`, e um de 100 KB, 102.415. Pelo
EF Core, o mesmo comando grava 4.000, cortado pelo `MaxTagValueLength`. O `GET /flow/api/traces/{id}` devolve 1.049.631 bytes, contra cerca
de 5 KB pelo EF Core. Na memória, 20 traces dessas somaram 40 MB, cerca de 2 MB por trace. No banco, de 12 KB a 1 MB por linha de passo,
conforme o texto comprime. A tela mostra o texto inteiro, e a nota embaixo dela diz que um comando maior que o limite pode aparecer cortado.
O README promete o corte perto da linha 273 e no exemplo perto da linha 602. Para o Npgsql direto, as três frases são falsas.

O conserto: o `BuildCapturedSqlTags` passa pelo mesmo corte do `MaxTagValueLength` dos outros dois caminhos, e as três frases passam a
valer. O teste grava um comando de 1 MB pelo Npgsql direto e confere o tamanho da tag.

**146, o parâmetro que não usa o índice, no SQL Server.** O `AddWithValue` manda texto como `nvarchar`, e as colunas de id e de método são
`varchar`. Com a collation `SQL_Latin1_General_CP1_CI_AS`, a conversão impede a busca pelo índice: o REVISOR mediu 315 leituras contra 4.
O conserto: os parâmetros de coluna `varchar` são criados com o tipo e o tamanho da coluna. A PR traz as leituras antes e depois. Não há
guarda de teste, porque o que se guardaria é o tipo do parâmetro, e isso é testar a implementação. A PR diz isso, como pede o D-266.

**147, o filtro `to` que perde a trace do próprio instante.** O REVISOR mediu no `b56315d`: com o `to` igual ao `startedAt` que a própria
API mostra, a trace volta em 20 de 40 vezes no SQL Server e em 5 de 40 na memória. São duas causas:

1. A API escreve o horário cortado em microssegundos, e o storage guarda o valor inteiro, em unidades de 100 ns. O `to` que a tela manda
   fica, então, um pouco antes do horário guardado.
2. No SQL Server, o `AddWithValue` com um `DateTime` manda o tipo `datetime`, que arredonda o horário, e a coluna é `datetimeoffset`.

O conserto precisa das duas. O horário de início é cortado em microssegundos já na gravação, então os três storages guardam o mesmo valor
que a API mostra. E os parâmetros de data do `SqlServerTraceStore` passam a `DateTimeOffset` em UTC, como a gravação já faz (o REVISOR
citou as linhas 124, 168, 207, 256, 272, 390 e 396). O parâmetro `before`, que hoje é `DateTime2`, segue o mesmo tipo. No PostgreSQL não acontece: a auditoria mediu 40 de 40, com o `to` e com o `from`, porque o
`timestamptz` guarda microssegundos, a mesma precisão do texto da API. O corte na gravação não muda nada para ele. O teste, nos três
storages, grava uma trace e a busca com o `to` igual ao `startedAt` que a API devolve.

**165, a data muito antiga no `from`.** O REVISOR mediu no `b56315d`: `from=1700-01-01` e `from=0001-01-01` dão 500 no SQL Server, pelo
estouro do `SqlDateTime`, e 200 na memória. É a mesma raiz do 147, o parâmetro `datetime`. O `datetime2` aceita essas datas, então o conserto
do 147 deve resolver este também, e o resultado certo é o 200 dos outros storages. Pelo MCP, no SQL Server, o `get_component_stats` com
essas datas, ou com `to=1700-01-01`, volta `isError` só com "An error occurred invoking 'get_component_stats'.", e o log tem o estouro: o
cliente não sabe o que está errado. Na memória funciona. No PostgreSQL também funciona, medido pela auditoria: as três datas dão 200, o
`to=1700` dá a lista vazia, e o MCP responde. O 165 é só do SQL Server. O teste pede as datas nos três storages e pelo MCP.

**166, o `Kind` da data.** Medido nos três storages, nos seis métodos com data (`QueryAsync`, `GetTraceStatsAsync`,
`GetComponentStatsAsync`, `GetRouteStatsAsync`, o `before` do `GetLastSuccessfulAsync` e o `QueryAsync` do `IDeployAnnotationStore`),
numa máquina em UTC-3. A memória e o SQL Server leem todo `DateTime` como UTC, sem olhar o `Kind`: `Utc`, e `Unspecified` com o relógio em
UTC, acham as 10 traces, e `Local`, e `Unspecified` com o relógio local, dão zero, sem erro, porque a janela anda 3 horas (o REVISOR
mediu). O PostgreSQL recusa todo `Kind` que não é `Utc`, até um `Unspecified` que já está em UTC: o Npgsql lança `ArgumentException`,
"Cannot write DateTime with Kind=Local/Unspecified" (a auditoria mediu). O resumo XML do `ITraceStore` diz que um storage pode recusar, e
a linha da 78.0 no `contratos.md` diz "`Kind` conferido pelo storage". A API REST não passa por isso, porque a #783 já marca o `Kind`
como `Utc` antes do storage, e a ferramenta do MCP converte. Quem cai nisso é quem chama o `ITraceStore` direto, e por isso a gravidade é
baixa.

O conserto: os três storages seguem a regra que a ferramenta `get_component_stats` do MCP já usa. `Local` é convertido para UTC, e
`Unspecified` é lido como UTC, porque o contrato é UTC. Ninguém que funciona hoje passa a receber erro, e a data local passa a achar as
traces. A regra tem poucas linhas e fica em cada storage, porque os storages não leem o que é interno do núcleo (ADR-0030). Um teste com os
mesmos casos roda nos três, nos seis métodos. O resumo XML do `ITraceStore` e do `IDeployAnnotationStore` muda junto, e a Planejadora
acerta a linha do `contratos.md` depois do merge.

**148, a página que estoura o `int`.** A conta `(page - 1) * pageSize` passa do `int` com uma página grande. O REVISOR mediu no `b56315d`:
`page=50000000` e `page=2147483647` dão 500 no SQL Server e a página 1 na memória. No PostgreSQL também, medido pela auditoria: 500, com o `2201X`,
"OFFSET must not be negative", porque a conta estoura e fica negativa. A rota não tem teto para a página, pela leitura do `DashboardQuery`. O conserto: a conta é feita em `long` nos três
storages, e uma página além do fim devolve a lista vazia com o total certo. O contrato da rota não muda. O teste, nos três storages, pede a
página `int.MaxValue`. O MCP não tem página: o REVISOR mediu que o `limit` do `list_recent_traces` já recusa o que fica fora de 1 a 200.

**160, o índice repetido.** O `ix_netapiflow_spans_trace_id`, só com o `trace_id`, repete a primeira coluna da chave primária da
tabela de passos, que é (`trace_id`, `span_id`), e não acrescenta nada. A auditoria conferiu no catálogo do PostgreSQL, e o `schema.sql` do
SQL Server tem o mesmo par, pela leitura. Os outros índices não se repetem. O conserto: a instalação nova não cria o repetido. Na que já existe, com `AutoCreateSchema = true`, o inicializador o
apaga na partida, pelo nome, do mesmo jeito que já acrescenta o `route_key` a uma tabela antiga. Com `AutoCreateSchema = false`, o
`schema.sql` traz o `DROP` condicional, e o README do storage diz isso.

**161, o DDL em dois lugares.** Cada storage tem o DDL no `schema.sql` e no inicializador em C#. Os dois podem divergir sem ninguém ver: o
`varchar(16)` do item 143 está nos dois. O conserto é um teste, em cada banco, que cria o schema pelos dois caminhos e compara as colunas,
os tipos e os índices. O inicializador não passa a ler o arquivo, porque isso mudaria o que vai no pacote (item 76).

**173, a corrida na criação do schema.** O DEV3 achou e mediu no LocalDB. Quatro instâncias partindo juntas num banco SQL Server vazio
perdem gravações enquanto o schema é criado, com os erros 2714, 2705 e 1913: 49 de 4000 no `develop`, em 10 tabelas novas. Não é o 4891 ou
o 1205 do 117, que já está fechado. O caso real é o primeiro deploy com várias réplicas, e acontece uma vez por banco. A auditoria o pôs no
lote A pela D-459, na primeira PR, depois do 161.

O conserto: o inicializador do SQL Server cria o schema sob um `sp_getapplock`, uma trava com nome no próprio banco, e as outras instâncias
esperam e encontram o schema pronto. No PostgreSQL, medir antes: dois `CREATE ... IF NOT EXISTS` ao mesmo tempo podem colidir no catálogo
de tipos (`pg_type`) com o 23505. Se reproduzir, o inicializador usa o `pg_advisory_lock` do mesmo jeito. Se não reproduzir, a PR diz o
número medido, e o PostgreSQL fica como está. O teste: N instâncias inicializando juntas num banco vazio, nos dois bancos, visto falhando
antes, e nenhuma gravação perdida depois.

**A prova com o pacote real**, da auditoria, na leitura da #807, no LocalDB: com quatro instâncias num banco vazio, a `0.8.0` perdeu de 4
a 5 traces de 2000 por rodada, e a PR perdeu 0 em três rodadas.

**175, a falha no log ao descartar o app sem parar.** A auditoria achou na leitura da #807, e não é da PR: acontece igual no `develop` e
na `0.8.0`. Descartar o app sem o `StopAsync` registra `fail: Host[9] BackgroundService failed`, com a `OperationCanceledException` do
`PersistenceWriter.ExecuteAsync`. No `develop`, ela nasce do `ReadAllAsync(stoppingToken)`. Quem usa o `WebApplicationFactory` sem parar o
host, ou um teste, vê no log uma falha que não aconteceu.

O conserto: o `ExecuteAsync` sai sem lançar quando o próprio `stoppingToken` foi cancelado. Uma `OperationCanceledException` com o
`stoppingToken` ainda vivo continua sendo erro. O teste descarta o host sem `StopAsync` e confere que nenhum log de erro sai do host, e foi
visto falhando antes. A PR diz também o que acontece com as traces que estavam na fila nesse caminho, porque o 132 promete que nenhuma
some calada. Vem numa PR do lote A depois da #807, que mexe no mesmo `ExecuteAsync`.

## Lote B: rotas e registro

**O B anda junto do A (D-466).** A DEV o faz logo depois do F, enquanto o DEV3 faz o A. Os dois lotes se cruzam em poucos arquivos, e só um
cruzamento é de regra, e não de texto:

- O 133 e o 26 mexem na exclusão de rota (`TracingRoutePolicy`, `FlowRequestState`), e o 139, do lote A, muda o que um descarte publica.
  Os dois vêm depois de o 139 entrar no `develop`, e o teste do 133 (o painel como primeira requisição, sem ser gravado) roda sobre o
  descarte novo.
- O 123 (A) e o 124 (B) mexem nos botões de escrita do Histórico, nas traduções e no `DashboardApiEndpoints`. O 123 também passa pelo
  `DashboardApiEndpoints`, como o 133 e o 26. Esses cruzamentos são de texto: quem entra por último rebaseia sobre o `develop` e roda o gate
  do front e a matriz de novo.
- O 29 e o 25 não tocam nada do A.

O E continua esperando o A, porque os dois mexem no middleware.

**133, o painel dentro de um `MapGroup`.** O caminho base passa a ser o da rota de verdade, com o prefixo do grupo, e não o texto recebido. Uma convenção do endpoint enxerga o caminho completo. O mesmo valor vale para o `<base href>`, o caminho do cookie, o
`DashboardBasePath` e a exclusão das rotas do painel. Sem este último, o painel gravaria os próprios pedidos. O prefixo só se conhece depois do `MapNetApiFlowDashboard`, quando o grupo monta os endpoints, e o valor
tem de estar certo antes da primeira requisição gravada. O teste faz do painel a primeira requisição do app e confere que ela não foi gravada. A linha 7 da matriz confere o resto.

**134, o caminho sem barra.** `"flow"`, `"/flow"` e `"/flow/"` dão no mesmo. O valor é acertado na entrada do `MapNetApiFlowDashboard`. O mesmo vale para o MCP, se ele tiver o defeito.

**26, a rota do OpenAPI na lista.** A Arquitetura, o Runner e a Insights não mostram a rota que serve o `OpenApiDocumentPath`, também quando
ela é um modelo, como `/openapi/{documentName}.json`. O REVISOR mediu no `b56315d`, na memória e no SQL Server, que ela aparece também como
rota morta na Insights. E a linha que a #783 pôs no CHANGELOG diz "no longer lists routes that are never traced", o que é falso enquanto o
26 estiver aberto. O conserto do 26 torna a frase verdadeira. Se o 26 sair do lote, a frase muda na mesma PR que o tirar.

**124, os botões de quem só lê.** O dono escolheu a recomendação da P6 (D-461). Os detalhes estão no lote E, na seção do 124.

**163, o `InternalsVisibleTo` para o EF Core.** Fecha sem código (D-463). A DEV tirou a concessão, compilou e desfez: quatro erros, e
nenhum uso por reflexão. Os quatro membros servem a uma coisa só, o erro do banco que chega durante a leitura e marca como erro o passo já
fechado. Pela regra 3 do ADR-0030, a concessão fica: o pacote não é a implementação de referência de um ponto de extensão que terceiros
implementam, e pede o núcleo na versão exata (D-231).

**29, o MediatR sem registro.** Na partida, com o rastreamento ligado, o núcleo procura nos serviços registrados o tipo de nome `MediatR.IMediator`. Se achar, e o `AddNetApiFlowMediatR()` não tiver sido chamado, sai uma linha de log `Information` que diz a chamada que falta. O núcleo não ganha
referência ao MediatR.

**25, o painel sem o Angular construído.** A exceção diz a pasta e os dois comandos (`npm ci` e `npm run build`).

**130 e 27, os testes.** O nome do teste do OpenTelemetry diz o que ele prova. O 28, o teste de alocação, passou para o 174, no lote D. O laço de espera vira um só por projeto de teste, sem mudar nenhum prazo.

## Lote C: painel e demo

**Entregue** na #794 (squash `833d167`), testada pela auditoria com o pacote real (`audit.34` contra o `audit.32`). O 169, o 170 e
o 171 entraram depois, na #804 (squash `d6a6768`).

**107, o período que a tela não cobre.** Insights diz de quando é a execução mais antiga que entrou na conta, quando ela é mais nova que o período escolhido. A frase "sem execução" fala desse intervalo real. Vale também para as outras telas que somam por período, se tiverem o mesmo texto.

**128, o botão de copiar.** Os dois botões usam o aviso que o botão do comando SQL já tem, nos dois idiomas. O código de copiar passa a ser um só.

**108, os filtros da demo.** O interceptador aplica o status, a rota, o período e a página sobre a lista gravada. O teste confere que "Erro" só devolve erros e que o total bate.

**131, o logo.** A auditoria conferiu no código: o menu mostra o logo completo com 36 px de largura e de altura (`app.html`, perto da
linha 235), e o `tokens.md`, na linha 131, diz que abaixo de 40 px os anéis e o centro somem. O logo do menu passa a ter 40 px, o mínimo da regra da marca, se couber sem apertar o menu. Não se muda a regra para servir ao código (D-76).

**17, os dois avisos visuais.** `tiny-text` no Runner e `flat-type-hierarchy` em Insights. Se o código diverge do guia, o código muda. Se segue o guia, a PR mostra a linha do guia, e o aviso fica registrado como aceito.

**129, o código da demo no pacote.** O build do painel troca o interceptador por um arquivo vazio, como já faz com o `environment`. A PR diz os bytes de antes e de depois.

**140, a largura do nó do grafo.** Hoje ela é uma conta pelo número de letras, repetida em três arquivos, com a mesma largura média para toda letra: o `graph-builder.ts` (perto da linha 111), o
`architecture-graph-builder.ts` (linhas 15 a 22) e o `flow-graph.component.ts` (perto das linhas 34, 276 e 300). A auditoria conferiu os
dois últimos, e a Planejadora, o primeiro. Foi ali que a #781 errou duas vezes. O texto passa a ser medido de verdade (`measureText` do canvas, com a fonte do nó), num
lugar só, usado pelas duas telas. A fonte precisa estar carregada antes da medida. O teste usa os textos que já escaparam da caixa, em português e em inglês.

**169, o documento OpenAPI pedido em toda carga da tela de Fluxo.** A auditoria achou no teste da #794, e já estava no `audit.29`. Num app sem documento
OpenAPI, o painel pede o `/openapi/v1.json` a cada carga da tela de Fluxo, e o navegador mostra um 404 no console. Quem pede é o formulário
do Runner (`endpoint-form.component.ts`), que também mora na tela de Fluxo como diálogo e carrega o documento no construtor, com o diálogo
fechado. O conserto: o formulário pede o documento só quando aparece, na tela do Runner ou com o diálogo aberto, e uma vez por carga da
página. No Runner, o 404 continua aparecendo, porque ali a tela mostra o aviso de que o documento não carregou. O teste conta zero pedidos ao
documento com a tela de Fluxo aberta e o diálogo fechado.

**170, a demo com a lista pela metade.** A auditoria achou na revisão da #794. O `scripts/generate-demo-fixtures.mjs` grava o
`api/traces` uma vez, sem página, e baixa o detalhe só das traces dessa primeira página. O `traces.json` da demo ficou com 50 itens e
`totalCount` 113. Com o filtro do 108, o Histórico sem filtro passa a mostrar 50, enquanto o `metrics.json` diz 113 e cada rota do Insights
diz 21 execuções. O conserto é no gravador: seguir as páginas até o fim e gravar o detalhe de todas. O `verify-built-demo` passa a comparar o
total do Histórico com o total das métricas, que é a prova do "com o número dito" do D-251 e vale também para o site, que usa as mesmas
fixtures.

**171, a medida do texto do nó.** O `step-text.ts`, novo na #794 para o 140, copia à mão as famílias, os tamanhos e os pesos do
`_tokens.scss` e do `flow-graph.component.scss`. Se um token mudar, a medida diverge sem aviso, e o texto volta a ser cortado ou a sobrar
espaço. Ele também mede com `OffscreenCanvas`, provado só no Chromium, onde roda o `built-demo`. O conserto: a medida lê a fonte do estilo
calculado de um elemento com a mesma classe do texto do nó, e mede com um canvas do documento, que existe em todo navegador. A cópia sai, e
não há o que comparar. A estimativa por letra fica para quando não há canvas, como nos testes do `jsdom`. A prova é a do 140, que mede o
texto no navegador e continua passando.

O 169, o 170 e o 171 vieram juntos na #804 (squash `d6a6768`), depois do merge da #794, que a auditoria quis revisar sem crescer.

**141, o pedido em dobro.** Na tela de Fluxo, cada evento faz sair dois `/traces/live` iguais, com 1 ms de diferença, um do `app.ts` e outro do `flow-page.component.ts`. Os dois passam a usar uma fonte só, compartilhada. O teste conta um pedido por evento.

## Lote G: instrumentação

Vem em duas PRs da DEV2: a G1, com o 149, o 154, o 159 e o 158, e a G2, com o 150 e o 155.

**149, os nomes que se confundem.** O passo do MediatR usa `typeof(TRequest).Name`. Dois comandos aninhados com o mesmo nome, como
`CreateOrder.Command` e `CancelOrder.Command`, o padrão de quem organiza o código por funcionalidade, saem os dois como `Command`. O proxy
faz o mesmo com o tipo genérico, que sai como ``Repo`1``. O REVISOR mediu os dois.

O conserto: uma função só dá o nome legível de um tipo, com o tipo de fora (`CreateOrder.Command`) e os argumentos do genérico
(`Repo<Order>`). Ela vale no MediatR, no proxy e em todo lugar que hoje usa `Type.Name` para nomear um passo. O que muda para quem usa:
esses nomes mudam uma vez, e a primeira comparação com uma execução antiga da mesma rota mostra o passo como novo. O CHANGELOG diz em
`### Changed`, e, se o job `comparison` acusar a diferença, a linha entra no `expected-differences.json`.

**150, o `traceparent` em trabalho de fundo, só no `net8.0`.** O `HttpClientActivityTagBackfill` assina o `HttpHandlerDiagnosticListener`
sempre, também com `Enabled = false` e sem o `ExternalActivitySource.HttpClient`. Com a assinatura, o `HttpClient` do .NET 8 cria uma
`Activity` para a chamada e manda o `traceparent`, também fora de uma requisição. O REVISOR mediu.

O conserto: sem o `Enabled` ou sem a fonte do `HttpClient`, o pacote não assina. Com os dois, a assinatura responde que não ao pedido de
criar a `Activity` quando a chamada está fora de uma trace do NetApiFlow. Um OpenTelemetry do usuário que assine o mesmo ouvinte continua
decidindo por ele mesmo. O teste, no `net8.0`: uma chamada de `HttpClient` num `BackgroundService`, sem `traceparent`, com e sem o pacote.

**154, o `Task.WhenAll` que perde exceções.** O REVISOR mediu, 9 de 9. Sem o NetApiFlow, as `InnerExceptions` da `Task` têm 2 itens.
Com ele, têm 1, e a outra exceção some. O `catch` de um `await` recebe o mesmo tipo nos dois casos, então o NetApiFlow não troca a
exceção: ele perde as outras. O passo grava `System.AggregateException` como tipo do erro. O conserto: o proxy devolve uma `Task` que falha
com as mesmas exceções da original, e o passo grava o tipo que o `await` de quem chama recebe. O teste compara as `InnerExceptions` com e
sem o proxy.

**155, o `GeneratedRegex` que não gera código.** Com o `RegexOptions.NonBacktracking`, o gerador não escreve o código e só cria o `Regex`
em tempo de execução. São 15 casos, medidos pela auditoria no `RegexGenerator.g.cs` do `net10.0`: 13 no núcleo (2 no `SqlCommandDescriber` e 11 no
`ErrorMessageSanitizer`), todos com a nota de que o código não foi gerado por causa do `NonBacktracking`, e 2 no `FlowDbCommandInterceptor` do
EF Core. O atributo promete o que não faz. O conserto: manter o `NonBacktracking`, porque o texto
vem de fora (a mensagem de erro, a URL), e trocar o atributo por um campo `static readonly`. Nada muda para quem usa, e o item não tem
guarda de teste.

**159, o método que devolve `Task` nula.** O REVISOR mediu, 2 de 2. O passo fica `Running` para sempre, sem `EndedAt`, também depois de
gravado, e a trace fecha como `Success`. E a `NullReferenceException` que quem chama recebe nasce dentro do NetApiFlow: o `WrapTask` faz
`await` de `null`, e o `finally` chama o `CloseSpan(null, step)`, que lança de novo antes do `step.Dispose()`. O conserto: quando o método
devolve `null`, o proxy fecha o passo na hora e devolve o `null` como veio, sem embrulhar. A exceção que quem chama recebe passa a ser a do
próprio `await` dele, como sem o NetApiFlow. O teste confere o passo fechado e a exceção igual à do controle.

**158, o ouvinte de terceiro que lança.** O dono disse sim à P14 (D-461): a regra de nunca derrubar a API do usuário cobre também o
ouvinte de outro pacote que lança ao ouvir um passo da fonte `NetApiFlow`. O desenho está na P14: a proteção fica onde o passo abre e fecha,
no `Flow.Step` e nos outros pontos que abrem uma atividade da fonte, com log limitado, o `Activity.Current` devolvido ao que era e sem
deixar para trás a entrada que o `StartStep` já tinha posto na lista dos passos. O teste usa um ouvinte que lança no `ActivityStarted` e
outro que lança no `ActivityStopped`, e confere que a chamada do usuário devolve o mesmo que sem o NetApiFlow. A PR mede o custo pela
alocação. A frase do `tracing.md` muda antes, na PR das regras.

**O desvio aceito no 158.** A auditoria aceitou, em 29/12/2026, uma mudança no desenho, pela medida da DEV2 no .NET 8 e no 10. Quando o
ouvinte de outro pacote lança no início, os ouvintes registrados depois dele não recebem o início, e o `Activity.Current` já é a atividade
nova. Se o passo fosse abandonado na hora, ficaria `Running` para sempre quando o nosso ouvinte roda primeiro. Então o passo segue aberto,
com o `Current` nele, e o `Current` volta ao que era no `Dispose`. O teste confere, nos quatro casos (lança no início ou no fim, com o
ouvinte antes ou depois do nosso), que o `Current` depois da chamada é o de antes. Além de pegar a exceção, o `FlowActivitySource` repassa
ao `FlowActivityListener` o início ou o fim que o outro ouvinte cortou. O log novo, `AnotherListenerThrew` (849780006), sai no máximo uma
vez a cada 30 s. A regra do `tracing.md` continua certa: depois da chamada, o `Current` é o de antes, e o passo não fica para trás.

## Lote H: desempenho

O desenho de cada item está fechado (D-466). Cada um começa por uma medida, pela alocação, com o job curto do BenchmarkDotNet
(`tests/NetApiFlow.Benchmarks`), e o tempo só onde o item pede. A PR traz o antes e o depois. Se a medida não mostrar ganho, o item fecha
como "medido, sem ganho", como o item 43.

A ordem segue os arquivos que cada item toca:

| Item | Toca | Pode começar |
|---|---|---|
| 157 | O `CompleteTrace` do `FlowRecorder` | Já |
| 156 | O `FlowRecorder`, na entrada e na saída de toda trace ativa | Depois do 139 (lote A), que mexe no descarte |
| 151 | O `FlowInterceptorProxy` e o `Flow.Step` | Depois do lote G, porque o 149, o 154, o 158 e o 159 mexem nos mesmos dois |
| 152 | As consultas de estatística dos dois bancos e o `ITraceStore` | Depois do lote A, porque o 146, o 147, o 165 e o 166 mexem nas mesmas consultas |
| 153 | O `PersistenceWriter`, o `SaveAsync` dos bancos e o `ITraceStore` | Depois do lote A (132, 123 e 117) e do 143 (lote F) |

**157, as três cópias dos passos.** O `ActiveTrace.Spans` copia a lista a cada leitura, sob a trava (`[.. _spans]`), e o `CompleteTrace`
lê três vezes: no `SpanCount`, no `RememberCompleted` e no `TraceReadyForPersistence`. O conserto: uma leitura só, numa variável, usada nos
três. O `SpanCount` passa a vir da mesma lista que se grava. A medida: a alocação por requisição com 10 passos, antes e depois. O teste que
já existe do fechamento cobre o comportamento.

**156, o `Count` a cada requisição.** O `TryStartTrace` lê o `_activeTraces.Count` duas vezes (linhas 63 e 96 do `FlowRecorder`), e o
`ActiveTraceCount` também. No `ConcurrentDictionary`, o `Count` pega todas as travas do dicionário. O conserto: um contador próprio, com
`Interlocked`, que sobe em todo `TryAdd` que deu certo e desce em todo `TryRemove` que deu certo, por qualquer caminho de saída (o fim, o
descarte, o que mais houver). O teto continua aproximado, como já é, porque a leitura e a inserção não são atômicas. O teste: com muitas
traces abertas e fechadas ao mesmo tempo, por todos os caminhos de saída, o contador termina igual ao `Count`. Um contador que deriva
bloquearia toda trace nova sem aviso. A medida: o tempo do `TryStartTrace` com 8 threads ao mesmo tempo, antes e depois.

**O custo que o 151 herda da #813.** O 154 usa o `Unwrap`, porque a variante com `TaskCompletionSource` perdia o `InnerException` do timeout
do `HttpClient`. O custo, medido em Release, é de 96 B a mais sem trace e de 176 B com o passo numa trace, por `Task` pendente, e está no
corpo da #813. O 151 mexe no mesmo `FlowInterceptorProxy` e pode revisitar essa conta.

**151, a reflexão do proxy a cada chamada.** O REVISOR mediu cerca de 665 B e 3,3 µs por chamada, 352 B com `Enabled = false`, e cerca de
350 B num `Flow.Step` fora de uma requisição. A cada chamada, o `Invoke` refaz o que não muda: compara o tipo de retorno com `Task`,
`ValueTask` e as formas genéricas, e, para `Task<T>` e `ValueTask<T>`, faz `MakeGenericMethod(...).Invoke(null, [result, step])`, que
monta o método e um vetor novo. O conserto:

1. Um plano por `MethodInfo`, num `ConcurrentDictionary`: a forma do retorno e, para as genéricas, um delegate criado uma vez. A chamada
   usa o delegate, sem `Invoke` e sem vetor.
2. Com `Enabled = false`, o `Invoke` chama o alvo direto, sem abrir passo.
3. O `Flow.Step` fora de uma requisição devolve um passo vazio, sem alocar.

O alvo: com `Enabled = false`, só o vetor de argumentos que o `DispatchProxy` já aloca. Fora de uma requisição, o `Flow.Step` não aloca.
Dentro de uma, a PR mede e diz quanto caiu. O caminho continua com o `RequiresDynamicCode`. Os testes que já existem do proxy cobrem o
comportamento.

**152, as estatísticas somadas em C#.** O `GetComponentStatsAsync`, o `GetTraceStatsAsync` e o `GetRouteStatsAsync` do PostgreSQL e do SQL
Server trazem cada duração do banco e calculam em C#. O REVISOR mediu 25 MB com 5 mil traces. E o `SpanMedianReader` chama o
`GetComponentStatsAsync` inteiro a cada clique num passo, para usar uma linha. O conserto:

1. **Os dois bancos calculam no SQL**, com `GROUP BY`. A mediana e o p95 usam o `PERCENTILE_DISC`, e não o `PERCENTILE_CONT` que este
   plano dizia antes. O C# de hoje (`Percentile`, nos três storages) pega o valor da posição `ceil(p * n)` da lista ordenada, sem
   interpolar, que é a definição do `PERCENTILE_DISC`. Com o `CONT`, os números mudariam entre versões e entre o banco e a memória. No SQL
   Server, o `PERCENTILE_DISC` é função de janela (`OVER (PARTITION BY ...)`), e não agregado: a consulta precisa de um `DISTINCT`
   por cima, ou de uma subconsulta, para sair uma linha por grupo. A média segue o `(long)` do C#, que corta: no SQL Server, o
   `AVG` sobre `bigint` já corta, e no PostgreSQL, que devolve `numeric`, o corte é explícito. A memória continua em C#.
2. **Um método novo no `ITraceStore` lê a estatística de um passo só** (componente e operação), com implementação padrão que chama o
   `GetComponentStatsAsync` e filtra. Um storage escrito para a versão anterior continua carregando (D-246). Os dois bancos o implementam
   com `WHERE`, e o `SpanMedianReader` passa a usá-lo. A PR mostra o diff do `PublicAPI.Unshipped.txt`.

O teste: as mesmas traces gravadas nos três storages dão os mesmos números nos três métodos, campo por campo, com quantidades que caem na
borda do p95 (20 durações, por exemplo). E o método novo devolve a mesma linha da lista. A medida: a memória e o tempo de cada método com 5
mil traces, antes e depois, nos dois bancos.

**153, uma conexão e uma transação por trace.** O `PersistenceWriter` lê da fila uma trace por vez e chama o `SaveAsync` de cada uma
(linha 97), e o `SaveAsync` de cada banco abre uma conexão e uma transação. **Medir antes:** a partir de quantas requisições por segundo a
fila de 1000 (`PersistenceQueueCapacity`) enche, num PostgreSQL e num SQL Server locais, com traces de 10 passos. A régua é de 2 mil
requisições por segundo, e a auditoria pode ajustar. Se a fila não enche abaixo dela, o item fecha como medido, sem ganho. Se enche:

1. O gravador, depois de ler uma trace, junta o que já está na fila, sem esperar, até 100 traces, e grava o lote.
2. Um método novo no `ITraceStore` grava um lote, com implementação padrão que chama o `SaveAsync` de cada trace (D-246). Os dois bancos o
   implementam numa conexão e numa transação.
3. Se o lote falha, ele volta a ser gravado uma trace por vez, para que só a trace recusada (143) fique de fora e a nova tentativa do 117
   valha para cada uma.
4. Na parada, o lote respeita o prazo do 132.

O teste: um lote com uma trace recusada grava as outras, e um storage escrito para a versão anterior continua gravando pelo padrão. A
medida: as requisições por segundo em que a fila enche, antes e depois.

## Lote E: mudança de comportamento

A Planejadora recomenda uma opção em cada item, nas perguntas P2 a P6. **Nada disto começa sem o ok do dono.**

**135, os detalhes.** A convenção, lida em 29/12/2026 no [documento de gRPC](https://github.com/open-telemetry/semantic-conventions/blob/main/docs/rpc/grpc.md), diz que no servidor são erro `UNKNOWN`, `DEADLINE_EXCEEDED`, `UNIMPLEMENTED`, `INTERNAL`, `UNAVAILABLE` e `DATA_LOSS`.

- Aqui, `DEADLINE_EXCEEDED` é `Timeout`, `CANCELLED` é `Cancelled` e os outros cinco são `Error`. O resto continua `Success`, como um 404 de HTTP.
- O código vem do trailer `grpc-status`, ou do cabeçalho, quando a resposta não tem corpo. O núcleo lê isso pelo ASP.NET, sem pacote novo.
- A mensagem do `grpc-message` **não** é gravada, porque pode trazer dado do usuário. O código vai numa tag da trace, para a tela explicar um erro com HTTP 200.
- O passo da rota acompanha o status, como no 5xx sem exceção.
- A matriz ganha uma chamada gRPC que falha, nos dois .NET.

**118, os detalhes.** O ADR-0020 já diz que o cancelamento sem o cliente desistir é `Timeout`. Falta cumprir isso no SQL Server, que avisa com uma `SqlException`, e quando um tratador engole a exceção e responde 5xx. O `CommandTimeout` do driver é outro erro e continua `Error`. **Medir antes:** o número de
erro que o driver usa no cancelamento também pode sair em outra falha grave.

**116, os detalhes.** Hoje o erro de um passo sobe para todos os de cima, mesmo quando o app o tratou. A exceção que o app não trata já marca cada passo por onde passa, então uma falha de verdade continua vermelha de ponta a ponta. O cancelamento segue a mesma regra. É mudança de
comportamento desde a Fase 1: o README, o `contratos.md`, os testes que fixam a regra antiga e a demo mudam juntos, e o CHANGELOG diz em `### Changed`.

**120, os detalhes.** Quando uma `DbException` chega a um passo e nenhum passo abaixo a explica, o último comando do driver direto, dentro dele, é marcado como a origem. Se houver mais de um comando possível, nada é marcado, porque apontar o comando errado é pior. O `SqlClient` traz o id da conexão na
exceção, e ele só ajuda se der para ler sem reflexão. A conversão que falha no código do app não é `DbException` e continua como hoje. O README diz o que sobra.

**124, os detalhes.** O `IFlowAccessFilter` ganha um método novo, `AuthorizeWriteAsync`, com implementação padrão que responde `true`. Os filtros que já existem continuam compilando e funcionando (D-246). As duas rotas de escrita e o `writeAllowed` perguntam a ele. É API pública nova, e a linha entra
no `PublicAPI.Unshipped.txt`.

## As perguntas para o dono

**Respondidas em 29/12/2026 (D-461).** A auditoria mostrou as perguntas ao dono, cada uma com a recomendação, e ele respondeu: "Aceito as
recomendações". Todas valem como recomendado. Na conversa, a auditoria fez também a P15: a Planejadora acerta numa PR só de regras o
`packaging.md` e o `dotnet-core.md`, que estavam desatualizados. A mesma PR muda a frase do `tracing.md` da P14.

Cada pergunta tem a recomendação da Planejadora.

**P1. A lista e os lotes.** O senhor aprova a lista única acima, com os oito lotes e a ordem da tabela "Como a fase anda"? Recomendação:
sim. É o que libera os lotes F, A, C, G, B e H.

**P2. 135, o gRPC que falhou.** Hoje aparece como sucesso. Recomendação: seguir a convenção do OpenTelemetry, nos detalhes acima. Para quem
já usa, chamadas gRPC com falha passam a contar como erro.

**P3. 118, o mesmo cancelamento com dois status.** Hoje dá `Timeout` ou `Error`, conforme o driver e o tratador. Recomendação: `Timeout`
sempre, como o ADR-0020 já manda. Para quem já usa, alguns `Error` viram `Timeout`, e a taxa de erro não muda, porque os dois contam.

**P4. 116, a falha que o app tratou.** Hoje ela pinta a rota de vermelho. Recomendação: só fica vermelho o passo que falhou. Para quem já
usa, há menos passos em vermelho, e a contagem de erro por componente cai.

**P5. 120, o erro que o banco só manda na leitura.** Hoje o comando não é marcado como origem. Recomendação: marcar quando dá para ter
certeza. Para quem já usa, mais comandos aparecem como origem, e na dúvida fica como hoje. **A sobra, para aceitar pelo nome:** com mais de
um comando possível no mesmo passo, nada é marcado; e a conversão que falha no código do app continua sem origem no comando. O senhor aceita
essa sobra?

**P6. 124, os botões de quem só lê.** Hoje quem só lê vê botões que o servidor recusa. Recomendação: o `IFlowAccessFilter` ganha a pergunta
sobre escrita, com resposta padrão `true`. Para quem não mudar o filtro, nada muda.

**P7. 24, o aviso do Serilog sem `writeToProviders`.** Não há como reconhecer essa montagem sem escrever um log de sonda no console de todo
app. Recomendação: fica fora, e o README continua explicando a linha que falta. O senhor aceita pelo nome?

**P8. 93, a sobra.** Com o sinal novo, a desistência no meio da resposta vira `Cancelled` também sem nenhum passo na trace, e a sobra do
desenho anterior some. Se a medição do DEV mostrar um caso em que o sinal falha, esse caso fica como `Success`, e a PR diz qual. O senhor
aceita essa sobra, se ela aparecer?

**P9. 142, a amostragem.** (Revista pela P16, depois da medição da DEV.) Para respeitar a amostragem do usuário, duas coisas mudam no `NetApiFlow.OpenTelemetry`. Os passos do
NetApiFlow passam a seguir o amostrador dele, e hoje o README promete o contrário. E o pacote passa a exportar também o span `SERVER` de cada
requisição amostrada, que hoje o README manda acrescentar à mão, com a instrumentação do ASP.NET Core. Para quem usa o pacote, o backend
recebe um span a mais por requisição amostrada, e a trace deixa de começar num passo sem pai. Para quem amostra menos de 100%, o backend
passa a receber menos do que hoje, porque a amostragem volta a valer. Recomendação: sim, porque sem isso o defeito grave continua. O painel
não muda.

**P10. 162, `DateTime` e `LogEntry.Level` na API pública.** A parte que é defeito, o `Kind` da data, virou o item 166, no lote A. A
pergunta fica só com a mudança de API. Trocar por `DateTimeOffset` e por um tipo próprio de nível quebra a API e muda
o formato da API REST, do stream, do MCP e da demo. É o resto do item 32, que a D-381 deixou de fora. Recomendação: fora da `0.9.0`, com um
ADR antes da `1.0`, que é a janela para quebrar (ADR-0029). O senhor aceita como dívida com prazo, pelo nome?

**P11. 163, o `InternalsVisibleTo` do núcleo.** O do painel já foi decidido: fica, porque os dois saem juntos e na versão exata (ADR-0030,
D-231). O do `NetApiFlow.EntityFrameworkCore` nunca foi registrado em decisão nenhuma. Recomendação: o DEV mede o que o pacote do EF Core
usa do núcleo. Se for pouco, segue o desenho do ADR-0030 para os storages; se não, fica pelo mesmo motivo do painel, registrado. O senhor
concorda?

**P12. 164, o namespace das extensões.** O costume do .NET é pôr os `AddX` no namespace `Microsoft.Extensions.DependencyInjection`, e
os `MapX` e `UseX` no `Microsoft.AspNetCore.Builder`, para ninguém precisar de `using`. Aqui, cada pacote tem o seu: `NetApiFlow.Dashboard`,
`NetApiFlow.Dashboard.Endpoints` (o `MapNetApiFlowDashboard`), `NetApiFlow.EntityFrameworkCore`, `NetApiFlow.Mcp`, `NetApiFlow.MediatR`,
`NetApiFlow.OpenTelemetry`, `NetApiFlow.Storage.PostgreSql` e `NetApiFlow.Storage.SqlServer`. A API pública do núcleo usa três: o
`NetApiFlow`, com o `AddNetApiFlow` e as classes de opção, o `NetApiFlow.Domain`, com o `FlowTrace` e o `FlowSpan`, e o
`NetApiFlow.Marking`, com o `AddFlowTracked` e o `TrackFlowByConvention`. O `NetApiFlow.Configuration` só tem tipo interno. Por isso o
quick start do README abre com quatro `using`. A auditoria conferiu no código do `b56315d`, e a Planejadora acertou o namespace das
opções pelo `PublicAPI.Shipped.txt`, depois da resposta do dono, sem mudar a decisão.

Manter quer dizer manter esses vários `using`, e não um só. Mudar quebra o binário e muda os blocos de código do README, nos dois idiomas.
Recomendação: fora da `0.9.0`, no mesmo ADR da P10, antes da `1.0`, para a API pública quebrar uma vez só, e não duas. O senhor aceita como
dívida com prazo, pelo nome?

**P13. As funções novas.** Os 11 itens de função nova ou ideia (2, 4, 5, 6, 7, 10, 13, 14, 30, 58 e 109) ficam para depois da `0.9.0`,
porque nenhum é defeito. Recomendação: sim.

**P14. 158, um ouvinte de terceiro na fonte do NetApiFlow.** O REVISOR mediu, com o EF Core 9 e o SQLite: o `StartStep` não lança sozinho,
porque o comando sem texto não chega até ele e o nosso ouvinte já tem `try/catch`. Mas um `ActivityListener` de terceiro que escuta a fonte
`NetApiFlow` e lança no `ActivityStarted` faz a consulta do usuário falhar com a exceção dele. Sem o NetApiFlow, a consulta passa. Vale para
todo passo que o NetApiFlow abre, e não só para o do EF Core, porque o .NET não protege um ouvinte do outro. A regra de hoje, no
`tracing.md`, fala da exceção da própria instrumentação.

Recomendação: sim, a regra cobre também esse caso, porque a falha só chega ao código do usuário pelo passo que o NetApiFlow abriu. A
proteção fica onde o passo abre e fecha (o `Flow.Step` e os outros pontos que abrem uma atividade da fonte), com log limitado, o
`Activity.Current` devolvido ao que era, e sem deixar para trás a entrada do passo que o `StartStep` já tinha posto na lista. O custo de um
`try` que não lança é quase nenhum, e a PR mede pela alocação. Se o senhor disser sim, o item volta ao lote G, e a frase do `tracing.md` muda
com o seu ok.

**P16. 142, o desenho novo, que revê a P9.** Respondida em 29/12/2026: sim, como recomendado (D-464). A P9 dizia que o pacote passaria a exportar o span `SERVER`. A DEV mediu, e isso
levou ao backend as rotas do painel, o caminho do `ExcludePaths` e, no runtime 11, a query string crua. E o exemplo do README para quem já
tem OpenTelemetry deixou de exportar qualquer coisa. O desenho novo não exporta o `SERVER`: o pacote segue quem decidiu na raiz e só decide
sozinho quando ninguém decidiu, exportando os passos como hoje. Para quem usa, mudam três coisas. Com a instrumentação do ASP.NET Core, o
amostrador passa a valer para os passos. Um `traceparent` `-00` passa a ser respeitado em toda montagem. E o piso do OpenTelemetry desce
para a `1.16.0`, com o README dizendo como alinhar as versões. Sem a instrumentação, nada muda, e o README diz que é ela que faz o amostrador
valer. Uma consequência para quem tem tracing no serviço seguinte: hoje, uma chamada de saída de um app com o NetApiFlow leva `-01`, e um
serviço seguinte com `ParentBased` grava tudo o que vem desse app. Depois, sem OpenTelemetry no app, ela leva `-00`, e esse serviço deixa de
gravar o que vem dele. É o certo, porque o NetApiFlow não devia ligar a amostragem de ninguém, e já estava no `AllData` da P9. Mas quem olha
o serviço seguinte vê o volume cair, e o CHANGELOG diz isso em `### Changed`. Recomendação: sim, porque fecha o defeito grave sem regressão
em nenhuma montagem medida.

**P17. 167, a sobra da máscara.** Respondida em 29/12/2026: aceita pelo nome, como recomendado (D-464). A máscara passa a conhecer pela forma exata os serviços que põem a chave na URL: o Slack, o
Discord, o Telegram, o Zapier e o Pipedream. O resto fica com a regra genérica. Um segredo curto ou só de letras, num serviço que a lista não
conhece, continua passando, porque não há como reconhecer um segredo qualquer sem mascarar também o que não é. O README diz isso.
Recomendação: aceitar pelo nome. Depois da resposta, o Pipedream saiu da lista, porque o serviço saiu do ar, e entraram as formas do Discord
com a versão e do Zapier no `zapier.com` (D-465).

## Pronto quando

1. Os oito lotes estão no `develop`, com o CI verde e a matriz sem nenhuma marca de falha conhecida.
2. Cada item da lista aprovada está entregue, fechado como medido sem ganho, ou aceito pelo dono, pelo nome.
3. A auditoria fez uma passada completa depois do último lote e não achou defeito.
