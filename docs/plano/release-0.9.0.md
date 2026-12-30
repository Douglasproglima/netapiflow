# O release da `0.9.0`: a checklist, passo a passo

**Estado em 28/12/2026: aprovada pela auditoria (D-434).** Escrita cedo, com só uma PR de código da versão aberta. As partes que
dependem das Fases 81, 82 e 84 dizem isso. **As quatro fases fecharam até 29/12/2026 (D-456).** A PR do release é a #776 (D-457). Depois do corte, a condição do dono abriu mais
mudanças de código, e o que falta está em "O que mudou depois do corte", abaixo. **No mesmo dia, o dono tirou a data da versão:** ela só sai sem defeito nem dívida
técnica conhecida, e a #776 voltou a rascunho. A lista do que ainda entra espera o ok dele.

Quem segue é a auditoria, com a `DEV-0.9.0` como `EXECUTORA-RELEASE` nos passos de código (D-272, D-429). Esta página junta a skill `/release` com o
que é próprio da `0.9.0`. Em conflito, vale a skill para o passo e esta página para o que a versão muda. O molde é o `release-0.8.0.md`, e o que não
mudou fica lá, com o link dito.

**Nenhuma data aqui é prevista.** O release espera as fases fecharem. Nenhum passo público (push para a `main`, merge, tag, Release) sem a confirmação
de quem pediu.

## O que a `0.9.0` tem de diferente da `0.8.0`

- **Ela remove API pública.** Saem o `IncludePatterns` e o `ExcludePatterns` (81.2). Por isso o inventário completo é portão (D-318, item 3).
- **Duas mudanças quebram em silêncio.** O export OTLP para de mandar o `sql` (81.0), e o `netapiflow.persistence.failures` para de contar a fila
  cheia (81.1). O compilador não avisa de nenhuma. As duas abrem a página de Release.
- **O texto do SQL aparece na tela (84.1).** Quem abre o painel passa a ler os comandos, se o `CaptureSqlText` estiver ligado.
- **O painel ganha um botão que apaga dado (84.0).** Ele vale para as tabelas inteiras.
- **A demo é regravada,** com uma requisição que falhou, o SQL e o clique num passo (84.2).
- **A base da comparação é a `0.8.0`.** O `previous-published-version.txt` do `develop` já diz isso.
- **O `visual-quality` já é obrigatório na `main`** (D-426). O passo que o acrescentava não existe mais.

## Antes de abrir a branch: os portões

| # | Portão | Quem confere |
|---|---|---|
| 1 | As fases fechadas: 81, 82 e 84. A 83 fechou só com o desenho (D-432). Cada uma com a revisão da Planejadora no regime mínimo, o fechamento da auditoria com o pacote real, a linha em `decisoes.md` e a do `README.md` do plano | A auditoria fecha, e a Planejadora registra |
| 2 | **As matrizes** de autorização, de integrações e de `PathBase` e proxy, e o mapa de cobertura do CI (D-318, item 1). Saem do inventário do portão 4 | A auditoria |
| 3 | **O núcleo fixo,** refeito inteiro com o pacote real do corte (D-318, item 2). O roteiro está abaixo | A auditoria |
| 4 | **O inventário completo** (D-318, item 3). O roteiro está abaixo, e o registro entra nesta página | A auditoria |
| 5 | **As três medições do fechamento da Fase 81** (D-431), refeitas com o pacote do corte. Ver a seção abaixo | A auditoria |
| 6 | A política de Trusted Publishing do nuget.org continua apontando para este repositório e para o `release.yml` | O dono, pelo relato da auditoria |
| 7 | O `develop` com os checks obrigatórios verdes no head, e `git status` limpo | A `EXECUTORA-RELEASE` |
| 8 | O `[Unreleased]` do `CHANGELOG.md` lido contra o que entrou, tarefa a tarefa. Cada linha do `expected-differences.json` tem a frase dela lá (D-310, D-315) | A auditoria |
| 9 | **Nenhum texto publicado fala da `0.9.0` no futuro,** e a versão não anuncia nenhuma remoção nova. A busca por "0.9.0" cobre o `src`, os READMEs, o guia do Datadog e o site | A auditoria |
| 10 | O custo, pela D-396: medição só se uma PR acrescentou trabalho ao caminho de cada requisição. Fora disso, basta o teste de alocação do CI | A auditoria |
| 11 | Os alertas de segurança do repositório lidos no dia. Hoje há um aberto, o do `domutils`. Um achado novo no produto espera a severidade do dono | A auditoria e o dono |

**Onde os portões estão, em 29/12/2026:**

| # | Estado |
|---|---|
| 1 | Fechado, com a Fase 84 (D-456) |
| 2 e 4 | O inventário está fechado, com as matrizes. O mapa do CI do corte, no run 52501554017 da #776, tem os mesmos números do `fb7b3be` |
| 3 | Os blocos 1, 2, 3 e 6 refeitos com o `0.9.0-audit.19`, abaixo. O 4 e o 5 são jobs, verdes no `fb7b3be`, e com os mesmos números no CI do corte |
| 5 | As três medições refeitas com o `0.9.0-audit.19`, abaixo. A auditoria decidiu que elas valem para o corte, se nenhuma mudança de código entrar antes dele |
| 6 | Fechado. O dono confirmou em 29/12/2026 que a política continua como na `0.8.0`, pelo relato da auditoria (D-457) |
| 7 | Fechado no corte. O `develop` em `722a602` está verde (run 52501263969), e a `release/0.9.0` saiu dele. Os nove checks da #776 estão verdes no `7c81b3f` (run 52501554017). Depois disso, o gif do README e esta página entram na #776, e os checks rodam de novo no head final |
| 8 | Visto pela auditoria no `6e6649a`: o `[Unreleased]` cobria as doze PRs de comportamento. Depois disso só a #772 mudou o pacote de um jeito que se vê, com a linha dela em `### Fixed`, conferida pela auditoria no `fb7b3be`. **Repetido no corte:** a seção `[0.9.0]` é a mesma, e só o título com a data é novo |
| 9 | Visto pela auditoria no `6e6649a`: nem o que está publicado nem o site falam da `0.9.0` no futuro. **Repetido no corte,** com o mesmo resultado |
| 10 | Fechado. A alocação por requisição não mudou além do ruído, abaixo |
| 11 | Visto pela auditoria no `fb7b3be`: o único alerta aberto é o do `domutils`. **Repetido no corte,** com o mesmo resultado, e sem nenhum alerta de segredo |

**O custo (portão 10).** A 82.7 (#748) lê o status em toda requisição de controller que dá certo, e por isso a auditoria mediu. É a alocação por requisição, a mediana de 5 lotes de 2.000, em três rodadas alternadas, em `net10.0`, com o TestServer, da `0.8.0` do
nuget.org contra o `0.9.0-audit.19`:

| Caso | `0.8.0`, em bytes | `0.9.0-audit.19`, em bytes |
|---|---|---|
| Controller com `Ok()` | 17.047, 17.069 e 17.002 | 16.989, 17.024 e 16.995 |
| Controller sem corpo | 16.314 a 16.315 | 16.314 a 16.315 |
| Controller com `Results.Ok()` | 16.858, 16.870 e 16.873 | 16.879, 16.868 e 16.874 |
| Minimal API | 14.800, 14.910 e 14.968 | 14.889, 14.950 e 14.904 |
| Minimal API com três passos | 19.512, 19.531 e 19.538 | 19.529, 19.550 e 19.543 |

**Só a alocação foi medida, e não o tempo.** O custo da 82.8 (#760) no EF Core foi medido pelo DEV, no corpo da PR: de 58 a 167 bytes a mais por operação, com o comando e a leitura.

**O `0.9.0-audit.19`** tem a mesma árvore do `develop` em `fb7b3be`, comparada pelo hash. Outras mudanças de código entraram depois, então o que ele provou se confere de novo, como diz "O que mudou depois do corte".

### O que mudou depois do corte, em 29/12/2026

**A condição do dono para o merge e a tag (D-457):** tudo em dia, a limpeza feita e nenhum achado pendente. Por causa dela, os achados da última
leitura entram antes do merge, e a #772 deixou de ser a última mudança de código.

O que falta, nesta ordem:

1. **As PRs do DEV no `develop`.** Cada uma com a linha no `CHANGELOG.md`, se muda o que o usuário vê, e a revisão da auditoria:
   - a #779, em que o `MapNetApiFlowDashboard` sem o registro dele falha na partida. **Já entrou,** no `c4c6d04`;
   - a #782, dos métodos que o `DispatchProxy` não sabe chamar, como os que recebem `Span`. O serviço respondia 500, e passa a ficar sem etapa, com um aviso no log. **Já entrou,** no `6b784b2`;
   - a #783, das datas sem fuso, na REST e no MCP, e do `/endpoints`, que listava rota nunca rastreada. Traz também a 84.8 e a 84.9, da tela de Fluxo que se atualiza sem parar sob `UsePathBase`. **Já entrou,** no `7ee7cc5`;
   - a #781, do painel e dos textos que ficam no código. **Já entrou,** no `96cee16`;
   - as Tarefas 84.7 e 84.8, que o dono pôs na versão em 29/12/2026: o menu que para depois do logout, na #784, que **já entrou,** no `b2a8378`, e o 404 que o próprio painel grava num app com `PathBase`, na #783, que também **já entrou**;
   - as PRs da fase de estabilização, depois que o dono aprovar a lista.
2. **A segunda passada da `REVISOR-0.9.0`,** sobre o que entrou depois da primeira. Um achado dela é decidido antes de seguir: conserto agora, ou roadmap com o motivo.
3. **O `develop` dentro da `release/0.9.0`,** por merge, sem reescrever a branch. Conferir que as linhas novas do `CHANGELOG.md` caíram na seção `[0.9.0]`,
   e que o `[Unreleased]` ficou vazio. A #781 regravou as fixtures da demo, com a versão `0.8.0` do `develop`: conferir que
   as da `release/0.9.0` dizem `0.9.0`.
4. **O gif novo do README,** na mesma branch. **O dono vê o gif antes do merge.** O atual mostra a `0.3.0`.
5. **O pacote novo e o que ele refaz.** O que o `0.9.0-audit.19` provou vale para a árvore do `fb7b3be`, e não para a do release. A auditoria decide o que
   se refaz, conforme o que as PRs tocaram: o núcleo fixo (portão 3), as três medições (portão 5) e os portões 7, 8, 9 e 11.
6. **O board da Miro** já cita o `ae2b13f`, da #778, nos dois idiomas. Se uma PR do DEV mudar o `docs/architecture.md`, a Planejadora sincroniza de novo antes da tag.
7. **A limpeza** de worktrees, contêineres, sondas e branches, das três sessões, com o que sobrou dito no relato.
8. **O dono lê o conteúdo da #776 e o texto da página de Release (#746), e dá o ok.**

## O que a versão fecha quando chega à `main`

- **O alerta 9 do Dependabot, do `domutils`** (severidade média, só de desenvolvimento). A correção está no `develop` desde a #719 (`c9696f6`), e o alerta
  lê a `main`. Depois do merge, conferir que ele fechou sozinho. Se não fechar, a auditoria olha o `package-lock.json` da `main`.
- **As 9 atualizações do Angular e das ferramentas** da #698 (`5e7f787`), que também só estão no `develop`.
- **O `dependabot.yml` não muda nesta versão,** até aqui. O arquivo do `develop` é igual ao da `main`, conferido em 28/12/2026. Se uma PR o mudar, ela só
  vale depois deste merge.

## O que o `CHANGELOG.md` tem de ter

O texto é da Executora, na PR de cada tarefa. Esta lista serve ao portão 8.

| Seção | De onde vem |
|---|---|
| `### Removed` | O `IncludePatterns` e o `ExcludePatterns`, com o substituto de cada um (81.2). O atributo `sql` do export OTLP, com o que trocar (81.0) |
| `### Changed` | O `persistence.failures`: o que deixa de contar, o que continua e para onde mover o alerta (81.1). As variáveis `OTEL_EXPORTER_OTLP_TRACES_*`, que passam a valer (82.3) |
| `### Added` | Os dois botões do painel (84.0). O texto do SQL nos detalhes do passo, com o aviso do valor escrito no comando (84.1) |
| `### Fixed` | O `db.query.text` do usuário que sumia do passo (81.0, caso 7). O cliente que desiste com o EF Core (82.1). A origem do erro de uma exceção embrulhada, com o que muda para quem lê o `isErrorOrigin` pela API, e o controller que devolve um 5xx sem exceção (82.7). O erro que o banco só manda na leitura, com o EF Core, dizendo que a mensagem do banco passa a ser gravada (82.8). O passo que abre sem o banco e o painel que continua depois de um erro (82.2). O `GET` em `/flow/mcp` (82.4). A legenda do gráfico, que cobria o primeiro passo (84.3). A linha de uma execução em andamento, sem o estilo do tema (84.6) |
| Sem linha | O teste do stream (82.0): a causa era do teste, e o pacote não mudou. Os textos do README (82.5), o script da demo (82.6) e a demo (84.2) |

## As três medições da Fase 81 (portão 5)

O CI não prova nenhuma delas. A auditoria as faz no fechamento da Fase 81 e de novo com o pacote do corte, porque a Fase 82 mexe em caminhos
vizinhos: a 82.1 no EF Core e a 82.3 no exportador.

1. **O export por OTLP de verdade.** Um receptor OTLP, um comando do SqlClient e um do EF Core: chega o `db.query.text`, e não chega o `sql`. Um passo do
   usuário com uma tag `sql` própria continua mandando a tag dele.
2. **Um banco gravado pela `0.8.0`,** aberto pelo pacote novo, no PostgreSQL e no SQL Server. As traces antigas e as novas têm a tag `sql` na API. Com a
   84.1, a tela mostra o comando das duas.
3. **O pacote do EF Core `0.8.0` com o núcleo `0.9.0`,** que o NuGet só avisa (`NU1608`). O passo continua com `sql` na API, e a mistura dá o aviso
   `CoreVersionDiffers` no log.

**O driver da sonda.** O passo do SqlClient só aparece com o `Microsoft.Data.SqlClient` `6.0` ou mais novo, como o README avisa. O pacote do EF Core para SQL
Server traz um `5.x`, e com ele a sonda não mostra o passo. O app da sonda referencia o driver novo de forma direta.

**O que já foi medido, no fechamento da Fase 81 e não no corte.** Para tudo menos a linha do PostgreSQL, a auditoria usou o `0.9.0-audit.1` de `e53b1d1`, em `net10.0`, com o SQL Server LocalDB, o driver `6.1.8` e um
receptor OTLP HTTP que decodifica o protobuf, contra a `0.8.0` do nuget.org.

| O que | Resultado |
|---|---|
| O export do SqlClient e do EF Core | Chega só o `db.query.text`. Na `0.8.0`, chegam os dois |
| O passo do usuário com `sql`, com `db.query.text` e com os dois | Chega como foi gravado. No `FlowSpan`, o caso dos dois guarda os dois, e a `0.8.0` perdia o `db.query.text` |
| O banco SQL Server gravado pela `0.8.0` | Os passos continuam com `sql` |
| O EF Core `0.8.0` com o núcleo novo | O passo continua com `sql`, o export manda os dois, e o log avisa da mistura |
| O banco PostgreSQL gravado pela `0.8.0` | As 20 traces antigas abrem com `sql` nos 20 passos do EF Core. Com mais 20 gravadas pelo pacote novo, são 40, todas com `sql`. A `0.8.0` abre o mesmo banco de volta e lê as 40 |

**A linha do PostgreSQL** é do `0.9.0-audit.4`, de `f92b305`, em `net10.0`, com o `postgres:17-alpine`, o provider `9.0.4` e o `CaptureSqlText` ligado. A leitura
foi pelo `ITraceStore`, sem a API REST e sem o painel. A lista, o filtro por rota e status, a estatística da rota e os marcos de deploy também bateram.

Esta tabela não substitui as medições com o pacote do corte. As que valem para ele são as seguintes.

**As três medições, refeitas com o `0.9.0-audit.19`** pela auditoria, em `net10.0`, contra a `0.8.0` do nuget.org:

| O que | PostgreSQL 17 | SQL Server LocalDB |
|---|---|---|
| O export do EF Core | Só o `db.query.text`. Na `0.8.0`, os dois | Igual |
| O export do comando direto | Pelo Npgsql, nem `sql` nem `db.query.text`, igual à `0.8.0` | Pelo `SqlClient`, só o `db.query.text`. Na `0.8.0`, os dois |
| O passo do usuário com um `sql` próprio | Sai como foi gravado | Igual |
| O passo do usuário com as duas tags | As duas na API. A `0.8.0` perdia o `db.query.text` | Igual |
| O banco gravado pela `0.8.0`, com 40 traces | As 40 abrem, com a tag `sql`. Com mais 40 da versão nova, são 80, e a `0.8.0` lê as 80 de volta | Igual |
| O EF Core `0.8.0` com o núcleo novo | O `sql` na API, o export manda os dois, e o log avisa `CoreVersionDiffers`. O build avisa `NU1608` | Igual |

## O roteiro do núcleo fixo (portão 3)

O pacote é o `0.9.0-audit.<N>` do `develop` do corte, nunca o número real (D-153, D-174). Os blocos 0, 1, 3 e 4 valem como estão no `release-0.7.0.md`, com
os nomes novos que o `release-0.8.0.md` diz no bloco 1. O `net8.0` continua alvo (ADR-0025).

### 2. As telas do painel e da demo

As sete telas do painel no host vivo e as mesmas na demo construída, nos dois temas, a `1440x900` e a `390x844`, com a sonda do `design-quality.md`.

**A linha nova: clicar num passo de cada rota e ler os detalhes.** Vale para o painel e para a demo.

- Uma trace de cada rota que a lista mostra, e nela um passo de cada tipo que aparecer. A do erro e a cancelada entram.
- **O que conta como certo:** o nome do passo clicado, a duração e o status estão nos detalhes, e o console não tem erro. Tela aberta não basta. É
  preciso ler o que está nela.
- Depois do clique, voltar ao resumo e clicar em outro passo. O item 105 era isso: o segundo clique não fazia nada.
- **Por que esta linha existe:** até a 84.2, o clique num passo da demo abria os detalhes vazios (item 110). As fixtures da `0.5.3` à `0.8.0` não têm nenhuma rota de
  passo, e ninguém viu, porque o CI e as pessoas abriam as traces e não clicavam.

**Onde cada estado novo tem de aparecer.** A tabela fechou com a Fase 84.

| Estado | Tarefa | Onde conferir |
|---|---|---|
| O texto do SQL num passo do EF Core, do SqlClient e do Npgsql direto | 84.1 | O host vivo com os dois bancos. A demo, no passo do banco |
| Um comando de mais de 4000 caracteres, com a linha que diz que pode estar cortado | 84.1 | O host vivo, em `390x844` também |
| O botão de copiar em HTTPS ou `localhost`, e a recusa em HTTP por outro nome | 84.1 | O host vivo |
| Os dois botões para quem escreve, e nenhum para quem só lê | 84.0 | O host vivo com a `DashboardWritePolicy` |
| Nenhum dos dois botões na demo | 84.0 | A demo |
| A confirmação de limpar, cancelada e aceita | 84.0 | O host vivo com um banco real |
| A legenda do gráfico em linha, sem cobrir nenhum passo, com e sem a faixa de erro, e no replay | 84.3 | O host vivo, na lista de conferência da tarefa. A demo, em `1440x900` e em `390x844` |
| A requisição que falhou, com a etapa e a mensagem | 84.2 | A demo, na primeira página do Histórico |
| A linha de uma execução em andamento, com uma rota curta e uma longa, no estilo do tema | 84.6 | O host vivo, com duas requisições presas, também em `390x844` |
| Um passo de uma trace em memória, com o banco parado e com o banco travado: abre em cerca de 2 segundos, sem a mediana, e ela volta com o banco | 82.2 | O host vivo |
| Um passo que não abriu: a mensagem "This step could not be opened", nos dois idiomas, e o clique seguinte que pede o passo de novo | 82.2 | O host vivo, com o storage falhando e a trace fora da memória |
| Um passo que não existe mais: a mensagem "This step no longer exists", sem mandar clicar | 82.2 | O host vivo, depois de limpar as traces com uma aberta |
| A Arquitetura quando não lê a lista de endpoints: o aviso no lugar do silêncio | 82.2 | O host vivo, com o pedido bloqueado no navegador |
| A trace que o cliente abandonou com o EF Core no SQL Server: todos os passos cancelados, sem a faixa "Origem do erro" | 82.1 | O host vivo |
| A exceção guardada e lançada de novo: um passo em erro em cada requisição, e a faixa nele | 82.7 | O host vivo |
| Um `SaveChangesAsync` com chave duplicada: a faixa "Origem do erro" aponta o comando SQL, e não o serviço | 82.7 | O host vivo, com o SQL Server e com o PostgreSQL |
| O mesmo no SQL Server, com a chave `IDENTITY` e o `UNIQUE` em outra coluna: a faixa aponta o comando, com a mensagem do banco | 82.8 | O host vivo |
| Uma falha tratada e, depois, outra que derruba a requisição: a faixa aponta a segunda | 82.7 | O host vivo |
| Um controller que devolve `Problem()`, sem exceção: o passo dele em erro, e a faixa nele | 82.7 | O host vivo |

### O que já foi refeito com o `0.9.0-audit.19`

| Bloco | Resultado |
|---|---|
| 1, o Quick start, em `net10.0` e `net8.0` | Compila com 0 aviso. O `GET /hello` tem o passo `Endpoint`, e o Executor lista as rotas |
| 3, `Host` e `Origin` | Os alheios dão 403, e o próprio dá 200. Os três cabeçalhos de segurança estão lá |
| 3, em `Production` | O painel e a API dão 404. O `POST` em `/flow/mcp`, sem o MCP montado, dá 405. A rota do app dá 200 |
| 2, as telas no host vivo | 96 de 96 vistas, nos dois temas e nos dois tamanhos, sem erro no console e sem rolagem lateral |
| 2, os cliques | 162 de 162 sem erro: o trace com erro 24, o trace lento 25, os Componentes 8, os Insights 11, o Histórico 54, a Arquitetura 12, o Executor 19 e o Diff 9 |
| 2, um clique em cada passo de 67 traces | 225 de 225 com os detalhes certos, e 93 deles com o comando SQL |
| 2, o comando SQL (84.1) | 39 rotas nos dois bancos, com a tela igual à tag guardada. Conferidos também: o comando longo, o cortado pelo limite, o passo em andamento, o banco travado, o storage que falha, o teclado, a cópia em `localhost`, por HTTP e com a permissão negada, e os arquivos exportados pela `0.8.0` e pela `0.9.0` |
| 2, quem não pode ler | Em `Production`, sem política dá 404, sem login dá 401 e com o papel errado dá 403. São 100 de 100 em cada caso, sem corpo |
| 2, a legenda (84.3) e a linha em andamento (84.6) | 35 de 35, e 4 de 4 |
| 6, o board da Miro | Aberto sem login em 29/12/2026. Os dois subtítulos citam o `8d6a87d`, e o `docs/architecture.md` não mudou desde ele. Nos dois idiomas, 18 nós e 22 setas no fluxograma, 11 participantes e 24 mensagens na sequência, iguais aos do Mermaid. As 24 setas da sequência foram lidas com os rótulos, nos dois idiomas, e batem com o Mermaid. **Depois disso,** a #778 mudou só a seção "Components", e os subtítulos passaram a citar o `ae2b13f` |

**O que ninguém tinha medido antes,** pela auditoria, com o `0.9.0-audit.19`. Na convivência, o painel era o do `0.9.0-audit.20`. Ela refaz as
três linhas com o pacote do código final. Não faz parte do núcleo fixo de hoje:

| O que | Resultado |
|---|---|
| Convivência: o mesmo app, com e sem o NetApiFlow | As mesmas 37 respostas, em status, corpo e cabeçalhos, no `net10.0` e no `net8.0`. Cobre Razor Pages, controller, arquivos estáticos, envio contínuo, compressão, cache de saída, limite de taxa, prazo da requisição, CORS, upload, range, 304, HEAD, falha no meio da resposta, conexão abortada, WebSocket e SignalR nos três transportes. Mais seis chamadas gRPC, também iguais, menos o cabeçalho `X-NetApiFlow-TraceId`, que é nosso e só sai em `Development`: a simples, o envio contínuo do servidor, a bidirecional, a `RpcException`, a exceção não tratada e o prazo estourado. O painel mostra as seis como `Success`, também as que falharam: está nas limitações do README, e é o item 135 |
| Linhas de configuração esquecidas ou fora de ordem | 17 combinações no `net10.0`, e as seis principais também no `net8.0`. Só o `MapNetApiFlowDashboard` sem o registro dele derrubava a API, e a #779 corrigiu |
| Atualização com dados | Da `0.8.0` para a `0.9.0`, de volta e de novo para a frente, sem perder trace, no PostgreSQL e no SQL Server |

**O painel com login, no navegador,** pela auditoria, com o `0.9.0-audit.21`: cookie, uma política de leitura e uma de escrita, o `PathBase` `/loja` e o SQL Server, em
`net8.0`, em português e no tema claro. Quem não entrou vai para o login, com o endereço de volta. Quem só lê não vê "Marcar deploy" nem "Limpar traces", e quem é admin
vê os dois. O "Erros" sobe ao vivo, sem recarregar. **Limite:** falta o `net10.0`, que ela refaz com o pacote final. Dois achados baixos e antigos saíram daí, os itens 136 e 137, e o dono os pôs na `0.9.0`. Depois do conserto, essa prova se refaz.

**O menu depois do conserto (84.7),** pela auditoria, no navegador, com o pacote real, o login por cookie e o SQL Server, em `net10.0` e `net8.0`, sob `/loja` e na raiz:

- Sessão encerrada: o menu leva ao login com o `ReturnUrl` da tela pedida, e o login volta para ela.
- App parado: a página fica com as mesmas linhas e mostra "Offline". De volta, o mesmo clique abre a tela.
- App trocado por outra versão com a aba aberta: abre a tela da versão nova.
- Sessão válida: troca de tela sem recarregar.

**O envio real ao Datadog,** pela auditoria, em 29/12/2026, com o `0.9.0-audit.22` e um app novo feito pelo guia, com o EF Core sobre o SQLite e o `CaptureSqlText` ligado. Ela conferiu na tela do Datadog:

- `net10.0` e `net8.0` com as quatro variáveis gerais, e `net10.0` só com as `OTEL_EXPORTER_OTLP_TRACES_*`. Os três chegaram.
- 44 spans, iguais aos enviados: 36 certos e 8 com erro, em quatro serviços. A etapa que falhou leva a mensagem, o tipo da exceção e a marca de origem.
- A busca por `@netapiflow.trace_id` acha os três passos da requisição.
- A métrica `netapiflow.spans.dropped`, com o limite em 2, dá um ponto de valor 3, o esperado.
- O controle: com a chave errada, o Datadog responde 403, e nada daquele serviço aparece.

O código da exportação não muda mais nesta versão, e por isso a auditoria decidiu que vale para o pacote final.

**A limpeza desse teste está feita,** com o ok do dono, pelo relato da auditoria: a chave usada foi cancelada e responde 403 na validação, e a variável do Windows foi apagada.

### 5. A comparação com a `0.8.0`

O job `real-package / comparison` do run do corte. Toda diferença está no `expected-differences.json`, com a frase no `CHANGELOG.md`.

### 6. O board da Miro

Como no `board-miro.md` (D-328). A 82.8 muda a seção "Components" do `docs/architecture.md`, sem mudar os diagramas, e a Planejadora
sincroniza o board depois do merge dela. As outras tarefas não o mudam. A auditoria confere pelo `git diff` e por um print de cada idioma sem login.
**O print se tira numa janela anônima** (`browser.newContext()`). O navegador normal do Playwright desta máquina está logado na conta da Miro, com a edição aberta: um print dele não prova que o board é público, e um clique muda o board.

## O roteiro do inventário completo (portão 4)

O roteiro é o da D-409, que está inteiro no `release-0.8.0.md`: as quatro matrizes, a API pública por pacote, o README frase a frase nos dois idiomas, as telas
clicando tudo e as superfícies fora da tela. Ele é feito pelo sistema inteiro, e não pelo que mudou. Abaixo, só o que a `0.9.0` acrescenta.

1. **Autorização.** O botão de limpar e o de marcar deploy, pela tela, com um usuário que escreve, um que só lê e um atrás de proxy com a `Origin` errada, em que a página abre em branco.
   O `GET` em `/flow/mcp`, sem sessão, responde 405 a quem tem acesso. Quem não tem recebe a resposta do portão: 404, ou a da política (82.4).
2. **Integrações.** O cliente que desiste no EF Core, numa leitura e num `SaveChangesAsync`, nos dois bancos (82.1). As variáveis OTLP do sinal contra um
   receptor (82.3). A origem do erro em cada integração (82.7), e o erro que o banco só manda na leitura (82.8).
3. **`PathBase` e proxy.** O caso do YARP que só corta o prefixo, com o que o README passa a dizer (82.5).
4. **O mapa do CI.** O `verify-built-demo` passa a clicar num passo (84.2) e a aceitar o caminho base (82.6).
5. **A API pública.** Duas linhas `*REMOVED*` no núcleo, e nenhuma outra linha em nenhum dos nove pacotes. O `CompatibilitySuppressions.xml` do núcleo nomeia
   só essas duas propriedades (D-402).
6. **O README.** As frases que a versão toca vêm primeiro, uma a uma, na tabela "As frases que a versão cria ou muda", abaixo.
7. **As telas.** O clique num passo, como no núcleo fixo, mas em todas as traces da lista, e não numa por rota.

**O que a `0.8.0` deixou sem cobrir, e esta versão cobre** (D-424):

- a troca do cookie junto de um `IFlowAccessFilter`;
- o `SampleApi.Controllers` rodando, com um PostgreSQL. A 84.2 já o sobe para gravar a demo;
- um storage de terceiro compilado contra uma versão anterior;
- o comportamento do SDK do OpenTelemetry com as variáveis por sinal. A 82.3 o mediu com um receptor HTTP, e o gRPC é do fechamento da Fase 82.

### As frases que a versão cria ou muda

Preparado pela Planejadora em 28/12/2026, contra o `develop` em `b322e21` e a #738 em `e7094e5`, que entrou depois como `b4b82ab` com os mesmos textos. A auditoria executa e fecha cada linha. O app é novo, do `dotnet
new webapi`, com o pacote `0.9.0-audit.<N>`. Cada frase se confere nos dois idiomas, e o português tem de dizer a mesma coisa.

**Já no `develop` ou na #738:**

| # | Onde | O que a frase afirma | Como se prova | Certo quando |
|---|---|---|---|---|
| F1 | "Metrics", a tabela e o "Since 0.9.0" | A fila cheia não soma mais no `netapiflow.persistence.failures` | `Limits.PersistenceQueueCapacity` igual a 1, um `ITraceStore` que demora a gravar, muitas requisições ao mesmo tempo e um `MeterListener` | O `persistence.dropped` sobe, e o `failures` fica em zero |
| F2 | "The traces that were not saved are counted in `netapiflow.persistence.failures`" | O que falha e o que se descarta na espera de 30 segundos somam nele | O storage sem tabelas, três requisições, e mais duas dentro dos 30 segundos | O `failures` conta as cinco |
| F3 | OTLP, "exports the command text under `db.query.text`" e "no longer sends it under `sql`" | O export manda um atributo só | Um receptor OTLP/HTTP, `CaptureSqlText` ligado, um comando do EF Core e um do SqlClient direto | Os dois passos têm `db.query.text`, e nenhum tem `sql` |
| F4 | OTLP, "keep the tag `sql`" | O REST, o SSE, o MCP, os storages e o arquivo exportado continuam com `sql` | `GET /flow/api/traces/{id}`, `curl -N /flow/api/stream`, o `get_trace` com o cliente oficial, a linha gravada no banco e o botão de exportar | Os cinco têm `sql`, e nenhum mostra `db.query.text` |
| F5 | O guia do Datadog, o passo 5 | O texto sai em `db.query.text`, e o Datadog o mostra com outro nome | A primeira metade é a F3. A segunda pede uma conta: a de teste vai até 02/01/2027 | A F3 passa, e o texto aparece no Datadog como `db.statement.text` |
| F6 | O guia do Datadog, "What it sends to Datadog" | O comando sai num atributo só, o `db.query.text`. A frase antiga, "under the two attributes above", saiu na 82.3 | A F3 | A frase e o que o receptor viu batem |
| F7 | "Performance and overhead", o contador das traces descartadas | O contador é o `failures` na versão medida, e o `dropped` hoje | Leitura do código da versão medida, e a F1 | Os dois nomes batem |
| F8 | "While the tables are missing", "a finished trace that has already left memory" | A trace em memória abre sem as tabelas, e a que saiu da memória dá 503 | PostgreSQL sem `AutoCreateSchema`, `Limits.MaxRecentlyCompletedTraces` igual a 1, e duas requisições | A segunda trace dá 200, e a primeira, 503 com o `type` do schema |
| F9 | "The live view keeps working: a step of a trace that is still in memory opens" | O passo abre sem a mediana | No mesmo app, `GET /flow/api/traces/{id}/spans/{spanId}`, e um clique na tela | 200, com `medianDurationMicros` nulo, e o detalhe na tela com "—" |
| F10 | "or takes more than 2 seconds to give it" | Com o banco travado, o passo abre em cerca de 2 segundos | `docker pause` no banco e dois cliques. Depois, `docker unpause` e outro clique | Cerca de 2 segundos, na hora, e a mediana de volta. Um aviso só no log |
| F11 | "Nothing is remembered: once the schema exists, the same routes answer 200 with no restart" | Não muda, mas a 82.2 mexeu nesse caminho | Criar o schema pelo `GetSchemaScript()` com o app no ar | O Histórico e o passo respondem 200, com a mediana |

**Frases cujo texto não muda, e que só agora são verdade em todo caso.** Nenhuma PR as toca, então nenhuma revisão as lê:

| # | Onde | O que a frase afirma | Como se prova | Certo quando |
|---|---|---|---|---|
| F12 | "A step is only drawn as Cancelled when...", com "the EF Core command" e "The steps above a cancelled step become Cancelled too" | Vale também para o EF Core no SQL Server (82.1) | `curl --max-time 1` numa rota com uma consulta lenta e noutra com um `SaveChangesAsync` lento, nos dois bancos | Todos os passos e a trace `Cancelled`. O `CommandTimeout` continua `Error` |
| F13 | A primeira frase do README, "where it failed" | O painel aponta onde a requisição falhou (82.7) | A tabela "O que foi medido" da Tarefa 82.7, linha a linha, no host vivo | A faixa aponta o passo certo em cada uma, e a exceção guardada deixa um passo em erro. **Uma exceção conhecida:** com o `SqlClient` ou o Npgsql direto, e com o `QueryAsync` do Dapper sobre o `SqlClient`, o erro que chega na leitura não marca o comando (item 120), e a `0.8.0` faz o mesmo com os dois drivers. O README avisa disso nos dois idiomas, desde a #760. Conferir a frase com os cinco casos medidos no item 120: dois em que o comando fica `Success`, e três em que ele é a origem |
| F14 | "A manual step does not see the exception of the block it wraps" | O passo sem `MarkError` fica `Success`, e só o de cima falha | Um `Flow.Step` cujo bloco lança, sem o `MarkError` | Igual a hoje, e a origem é o passo de cima |
| F15 | "Export and import a trace", o passo de um trace importado "has no median duration" | O arquivo não traz a mediana | Importar um arquivo da `0.8.0` e um da `0.9.0`, e clicar num passo | O passo abre com "—", e a faixa da origem aparece nos dois |

**Que entraram na Fase 82.** A Planejadora leu cada texto no `develop` em `5c7a350`, nos dois idiomas, e ele diz o que a linha afirma. Falta a execução:

| # | Tarefa | Onde | O que a frase afirma | Como se prova | Certo quando |
|---|---|---|---|---|---|
| F16 | 82.3 | OTLP, no lugar de "The per-signal variables do not work", e o guia do Datadog em dois lugares | As cinco variáveis do sinal valem, e a ordem entre elas, as gerais e o código | Os oito casos da tabela da 82.3, num app novo, contra um receptor. O valor inválido olha o log | O endereço de traces vai como está escrito, sem o `/v1/traces`. Um `AddOtlpExporter` do próprio app não muda. Cada caso chega ao endereço que a tabela diz, e o aviso cita o nome da variável, nunca o valor |
| F17 | 82.4 | O MCP, nos dois READMEs e no `src/NetApiFlow.Mcp/README.md` | O `GET` em `/flow/mcp` dá 405, e o painel não responde mais por ele | `curl -i` com `GET`, `HEAD`, `DELETE` e `PUT`, em `Development` e em `Production`, com e sem política, nos três modos de sessão | Nenhum HTML. Sem sessão, o `GET` dá 405 com `Allow: POST`. O `DELETE` e o `HEAD` dão 405 com `Allow: GET, POST`, embora o `GET` também dê 405, porque a rota dele existe (aceito pela auditoria). Quem não tem acesso vê no `GET` a resposta do portão: 404 sem nada configurado, e a da política quando há uma |
| F18 | 82.5 | "After such a pause, the first save that works logs one line" e "After one or two failures there is no such line" | A linha só sai depois de três falhas seguidas | O banco parado para uma requisição e depois para três, e a volta em cada caso | Nenhuma linha na primeira vez, e uma na segunda, com o número certo |
| F19 | 82.5 | O trecho do proxy reverso | O proxy que corta um prefixo manda o `X-Forwarded-Prefix`, e o app usa o `XForwardedPrefix` | Um YARP que só corta o caminho, sem e com a receita | Sem ela, o painel não acha os arquivos. Com ela, abre e grava |
| F22 | 82.7 | A tabela dos estados de um passo, na linha do `Error` | Um passo fica `Error` também com um 5xx sem exceção | A L13 e a C6 da lista de conferência, mais uma rota de Minimal API | O passo da rota e o do controller em `Error` no 5xx, e em `Success` no 400 e no 404 |
| F23 | 82.5 | "A value of the request can come back inside an exception message", a parte do banco | O SQL Server põe o valor repetido na mensagem, e o PostgreSQL põe o valor na conversão que falha. Vale com o `CaptureSqlText` desligado | A D6 da lista da 84.1, com um e-mail e com um nome, nos dois bancos | O nome aparece onde a frase diz, e o e-mail sai como `[redacted-email]` |
| F24 | 82.7 e 82.8 | "Error messages are sanitized and then truncated", com "in every output" e a tag `netapiflow.error.message` do OTLP | A mensagem passa pelo filtro em todos os lugares da lista | A F23, lendo a tela, o REST, o stream, o MCP, o banco, o log correlacionado e o receptor OTLP | O mesmo texto filtrado em todos. **O valor que sobra também vai para o backend de observabilidade,** e o README já inclui o OTLP na lista |
| F25 | 82.8 | "Some database errors only arrive after the command ended", na parte do OTLP | O envio em lote leva o erro, e o envio na hora manda o comando sem ele | A O6 da lista da 82.8, com um receptor | Os dois como a frase diz. Medido pela auditoria no fechamento da Fase 82 |
| F20 | 84.0 | "Deploy annotations", no lugar de "There's no UI to create one", e "The same rule covers the two routes that write" | A tela marca um deploy e limpa as traces, e quem a `DashboardWritePolicy` recusa não vê os botões. Quem o `IFlowAccessFilter` só deixa ler os vê, e o clique mostra a recusa | Os dois botões, com um usuário que passa na `DashboardWritePolicy` e um que não passa | O que a frase diz da limpeza bate com o banco, com duas instâncias nas mesmas tabelas |
| F21 | 84.1 | O `CaptureSqlText` na configuração, e "NetApiFlow never captures" | O comando aparece na tela, e um valor escrito dentro dele também | Uma consulta com parâmetro, um SQL montado juntando texto e uma consulta do EF Core com uma `const` | O parâmetro nunca aparece. Os outros dois valores aparecem, como a frase avisa |

### O que o inventário já provou

Medido pela auditoria em 28/12/2026, com o `0.9.0-audit.15`, do `develop` em `0aa897b`. Só o Quick start, os blocos de código, a F17 e parte da matriz de autorização rodaram também em `net8.0`. A F5 e a F7 são leitura da Planejadora.

| O que | Resultado |
|---|---|
| Os blocos de código do README | Os 38 são iguais nos dois idiomas. Os de C# compilam em `net8.0` e `net10.0` |
| O Quick start num app novo, nos dois TFMs, num navegador | Três camadas, ao vivo, o Runner com as rotas, nenhum erro no console e nenhuma rota nossa no OpenAPI |
| F1 e F2 | 34 traces no `persistence.dropped` e nenhuma no `failures`. Com o storage falhando, as cinco no `failures` |
| F3, F4 e F6 | Com o EF Core e com o `SqlClient` direto: o REST, o stream, o MCP, o banco e o arquivo exportado têm `sql` e não têm `db.query.text`. O OTLP tem o contrário |
| F5 | A primeira metade é a F3. A segunda, o nome `db.statement.text` no Datadog, foi conferida na tela do Datadog em 29/12/2026, com uma chave nova do dono. O SQL chega em `db.statement.text`, com `@id` no lugar do valor e sem o atributo `sql` |
| F7 | Os nomes batem. Na `v0.7.0`, que é a versão medida, o `PersistenceWriter.cs` soma no `PersistenceFailures` quando a fila está cheia (linha 73), e o `persistence.dropped` ainda não existia. Hoje a F1 mostra que só o `dropped` soma |
| F8, F9 e F11 | Como cada linha diz, por HTTP. O clique na tela da F9, sem as tabelas, mostra "—" |
| F10 | 2,02 s com o banco travado, 4 ms na segunda vez, a mediana de volta depois, e um aviso só |
| F12 | O cliente desiste em 1 segundo, numa consulta e num `SaveChangesAsync`, no PostgreSQL 17 e no SQL Server (LocalDB 2025): a trace e todos os passos `Cancelled`. O `CommandTimeout` continua `Error`, com o comando como origem |
| F13 | A L4 à L12, a C1, a C2, a C4, a N1, a N3 e a N6 como a tabela da 82.7. Com o EF Core, nos dois bancos, a chave repetida, a tabela que não existe, a conversão e o `CommandTimeout` têm uma origem só, o comando. A N2, com e sem embrulho, e a N4, nos dois bancos, têm uma origem, o comando. O status da trace na N4 depende do driver e de quem trata a exceção no app (item 118). Se o cancelamento chega antes de a conexão abrir, não há comando, e a origem é o passo de cima. Na N5, nos dois bancos, o comando fica `Cancelled` e a origem é o Repository. O item 120 saiu como a frase do README diz. **Completa** |
| F14 | Como a linha diz |
| F15 | Um arquivo da `0.8.0` e um da `0.9.0`, importados no painel novo: o passo abre com "—" na mediana, e a faixa aparece nos dois. No da `0.8.0`, ela aponta o serviço, como foi gravado |
| F16 | Vale a medição do fechamento da Fase 82: o `src/NetApiFlow.OpenTelemetry` não mudou desde o `87d8824` |
| F17 | 12 combinações de sessão e acesso, com respostas idênticas em `net8.0` e `net10.0`. Nenhum HTML. Só com o cookie do painel, 401. Sob `UsePathBase` e atrás do YARP, o `GET` dá 405. O cliente oficial lista as três ferramentas nos três modos. O texto do README mudou: o `HEAD` também dá 405, e o `IFlowAccessFilter` que recusa dá 403 |
| F18 | Uma falha não gera a linha da volta. Três geram uma, com o número certo |
| F19 | YARP `2.3.0`. Só o `XForwardedHost` no app basta para o `Host`: a tela abre, e o `POST` de deploy dá 201, em `Development` e em `Production`. Sem a receita, o CSS e o JS dão 404, e a tela fica vazia. Com ela, a tela abre, fica ao vivo, e um `POST` de deploy feito pela página responde 201. O `ExcludePaths("/health")` vale nos dois casos. O README ganhou o ajuste próprio do YARP. **O IIS completo continua sem medição** |
| F22 | Na Minimal API e no controller, o 500 e o 503 em `Error`, e o 400 e o 404 em `Success` |
| F23 e F24 | No SQL Server, com o `CaptureSqlText` desligado, o nome repetido aparece no REST, no stream, no MCP, no banco e no OTLP. O e-mail sai como `[redacted-email]` nos cinco, no log correlacionado e na tela. No PostgreSQL, a chave repetida não mostra o valor. A conversão que falha mostra o valor nos dois bancos, e o README passou a dizer isso |
| F25 | Vale a medição do fechamento da Fase 82: o `src` do núcleo, do EF Core e do OpenTelemetry não mudou desde o `8d6a87d` |
| F20, no `0.9.0-audit.16`, do head `ff990c0` da #761, em `net10.0`, com o PostgreSQL 17 | Com a `DashboardWritePolicy`, quem só lê não vê os botões e quem escreve vê, por cookie e por JWT. A limpeza zera o banco, visto pelas duas instâncias, e os marcos ficam. A requisição em andamento na instância que limpou não é gravada, e a que roda na outra é. Uma trace na memória da outra instância continua abrindo nela |
| Autorização, o `IFlowAccessFilter` que recusa | 403, na API e na página do painel, e no MCP |
| Autorização, o proxy com a `Origin` errada | Não chega aos botões: o `main.js` leva 403, e a página abre em branco. Igual na `0.8.0`, em `Development` e em `Production`. O README passou a dizer isso |

**Não falta nada.** O mapa do CI com o CI do corte está abaixo.

**A demo construída.** Medida pela auditoria no `96b81ac`, o head da #771. Uma vista é uma tela, um tema, um tamanho e um idioma.

| O que | Resultado |
|---|---|
| Um clique em cada passo | 149 de 149, em português e em inglês, com o nome, o status, a mensagem e o comando iguais aos da fixture. A demo do `6e6649a` dava 0 de 148. Refeito com a 84.6, em português: 149 de 149 |
| A requisição que falhou | Três traces de `GET /api/orders/{id:int}/confirm`, nas posições 9, 10 e 11 da primeira página do Histórico. A faixa diz "Origem do erro: OrderService · HTTP 500", o repositório e o banco ficam verdes, e a mensagem é "Order 2 is not Pending (current status: Shipped)." |
| As vistas | 88 de 88, em 11 telas, sem erro no console, sem pedido com falha e sem rolagem lateral |
| Os cliques em `1440x900` | O Fluxo 19 de 19, o trace com erro 26 de 26 e o Histórico 50 de 50. Sem erro também nos Componentes (8), nos Insights (11), na Arquitetura (12), no Executor (17), no Diff (9) e na gaveta aberta (20, sem os cinco controles que ficam atrás dela) |
| O Executor e os Insights | O Executor manda o pedido 1 do confirm e recebe 200. O confirm aparece em "Top erros", com 3 de 14 |
| A primeira tela | Continua no estado vazio, e a execução mais nova é um 200. O cartão "Erros" vai de 0 para 3, em vermelho. A demo passa de 108 para 111 traces: 98 com sucesso, 10 canceladas e 3 com erro |
| O que vai para o site | Um comando só, um `SELECT` de `Orders` por id, com o marcador `@__id_0`. Nenhum IP, caminho de máquina, e-mail nem nome de pessoa nas fixtures |

**O que se perdeu:** a rota `/slow` aparecia três vezes na primeira página do Histórico e agora aparece uma, na posição 6. A explicação do tempo continua abrindo nela.

**A linha de uma execução em andamento (84.6).** Medida pela auditoria com o `0.9.0-audit.19`, num app em `net10.0`, com uma rota curta e uma longa presas, em `1440x900` e `390x844`, no claro e no escuro: 4 de 4. O fundo é transparente, sem borda, a rota sai na
fonte mono e "Em execução" na cor `--naf-flow-text`. O menor contraste é 6,49. O fundo muda ao passar o mouse, o foco é visível, o Enter abre o trace, também em 390, e não há rolagem lateral. Sobram duas diferenças para a lista de "Execuções recentes", que a
auditoria aceitou: o canto de 12 px, e não 10, e a rota em 13 px, e não 12.

**As telas do painel instalado.** Medidas pela auditoria com o `0.9.0-audit.18`, em `net10.0`, com o PostgreSQL 17, 43 traces no começo e rotas de sucesso, erro 500, 404, lenta, com seis consultas iguais e cancelada. Uma vista é um tema, um tamanho e
um idioma: são oito por tela. As 96 montaram sem erro no console, sem pedido com falha, sem rolagem lateral, sem texto por traduzir e sem controle visível sem nome.

| Tela | Vistas certas | Cliques sem erro em `1440x900` | Em `390x844` |
|---|---|---|---|
| Fluxo, ao vivo | 8 de 8 | 19 de 19, fora a gaveta | Não clicado |
| Fluxo com erro | 8 de 8 | 24 de 24 | 14 de 14 |
| Fluxo com seis consultas repetidas | 8 de 8 | 24 de 25. O que falta é o item 128 | Não clicado |
| Fluxo, lento e cancelado | 16 de 16 | Não clicado | Não clicado |
| Fluxo, trace que não existe | 8 de 8 | 15 de 15, fora a gaveta | Não clicado |
| A gaveta "Testar um endpoint", aberta | Não olhada em separado | 20 de 20, e o Escape a fecha | Não clicado |
| Histórico | 8 de 8 | 49 de 51. O que falta é o item 128 | 22 de 22 |
| Componentes | 8 de 8 | 8 de 8 | Não clicado |
| Insights | 8 de 8 | 11 de 11 | 3 de 3 |
| Arquitetura | 8 de 8 | 12 de 12 | Não clicado |
| Executor | 8 de 8 | 17 de 17 | 9 de 9 |
| Diff | 8 de 8 | 9 de 9 | Não clicado |

**O que esses cliques não provam:** foi um clique por vez, com a tela limpa, e dois de cada tipo repetido. Depois de cada um se conferiu que não houve erro, e não o efeito do botão. O seletor de arquivo não foi usado aqui, e foi na T11. "Limpar traces" e "Marcar
deploy" só tiveram a janela aberta, e o efeito dos dois está na conferência da 84.0.

**A lista da 84.3, a legenda do gráfico.** Medida pela auditoria com o `0.9.0-audit.18`, que é o head da #767 somado ao `develop` com a 84.1, num app novo, em memória, em `net10.0`. O mesmo roteiro, na `0.8.0` publicada, acusou a legenda por cima de um
passo em 7 de 8 casos, e a legenda sem os nomes no replay.

| Casos | Resultado |
|---|---|
| G1 e G2, em `1440x900`, com e sem falha, com e sem um passo aberto | Nada coberto. Os sete nomes estão lá, e a legenda (572 por 38 px) não cruza os botões de zoom |
| G3, em `390x844` | Igual, em duas linhas (332 por 60 px), sem rolagem lateral |
| G4 | Igual em português e em inglês, no claro e no escuro. **Nem todas as combinações foram feitas** |
| G5, o replay em 1440 e em 390 | Igual, com o gráfico em 210 e em 199 px |
| G6, `1280x800`, `1600x900` e `820x1180`, mais `768x1024` | Igual |
| G7, 12 passos em fila e 40 em paralelo, em 1440, 1280 e 390 | Nada coberto |
| G8 | Arrastar, a roda, os botões e o ajuste à tela funcionam, e o ajuste volta à posição de abertura |
| G9, a Arquitetura em 1440 e em 390 | Os passos e o zoom nas mesmas posições da `0.8.0`, sem legenda |

**Não é defeito, mas atrapalha uma medição:** ao abrir, a tela desenha uma vez sem saber o tamanho da legenda e se ajusta logo depois. Com o processador limitado a um quarto, o ajuste levou até 317 ms. Uma medida pegou esse instante, com 7 de 40 passos
cobertos. Nas 15 aberturas, o fim foi o certo. A `0.8.0` usa o mesmo cálculo da margem.

**A F21 e a lista de conferência da 84.1.** Medidas pela auditoria com o `0.9.0-audit.17`, do head `fcb4eda` da #766, num app novo com o PostgreSQL 17 e o LocalDB, em `net10.0`. O head do merge só mudou uma palavra da tela depois disso.

| Casos | Resultado |
|---|---|
| F21, em `net8.0` e `net10.0` | O parâmetro nunca aparece. O SQL montado juntando texto, a `const` e o `TagWith` aparecem, como o README avisa |
| 39 rotas, da D1, D3, D4, D6, D11, T1 à T4, C1 e C2, nos dois bancos | O comando na tela é igual, letra por letra, ao que a API guarda. Nenhum elemento criado pelo HTML do comando, nenhum alerta, nenhum pedido para fora e nenhuma rolagem lateral |
| As mesmas 39 na API, contra o `audit.15` | Iguais, menos um passo do `SqlClient` que no `audit.15` tinha ficado `Running` (item 126) |
| D2, com o `EnableSensitiveDataLogging` | O valor do parâmetro não aparece no comando nem na mensagem |
| D5 e D7, com a opção desligada | Sem o comando e sem a tag. O trace antigo continua mostrando |
| D8 e D9 | Sem política, 404. Anônimo, 401. Papel errado, 403. Quem só lê vê o comando e não vê o botão de limpar |
| D10, T5 e T6 | O texto colado é igual ao guardado. Em HTTP por outro nome e com a permissão negada, a tela avisa. O aviso some ao trocar de passo |
| T4, com o limite em 100 | "100 caracteres. Um comando maior que o limite configurado pode aparecer cortado." |
| T7 e T8 | Com as tabelas travadas, o passo novo entra depois de 2 segundos, com o comando e sem a mediana. As duas mensagens da 82.2 aparecem sem a seção do comando |
| T9 e T10 | Sem a seção enquanto o comando roda, e com ela depois. Com erro, o erro e, abaixo dele, o comando |
| T11 e C5 | O arquivo da `0.8.0` e o da `0.9.0` mostram o comando. Nenhuma fixture da demo tem a tag `sql` |
| T12 | O foco é visível, o bloco rola até o fim, e o Tab sai. **Sem um leitor de tela de verdade:** só os nomes e o `role="status"` foram conferidos |

**Não conferidos nesta lista:** a C3 pelo stream e pelo MCP e a C4, porque a PR não muda nenhum `.cs`. A F3 e a F4 cobrem os dois casos no `audit.15`.

**O que a `0.8.0` deixou sem cobrir, medido em 28/12/2026 com o `0.9.0-audit.15`:**

| O que | Resultado |
|---|---|
| Um `ITraceStore` compilado contra a `0.6.0` | Carrega e responde às nove rotas de leitura e ao `DELETE`, em `net8.0` e `net10.0`. O `cancelledCount` sai `null`, como o contrato diz |
| O `SampleApi.Controllers`, com o PostgreSQL 17, em `net10.0` | Os nove cenários do README dele, com os passos como a tabela diz. O export com a desistência ficou `Cancelled`. O `shipping-status` deu 500, porque a API do GitHub recusou o IP por limite de chamadas, e a trace mostra isso: o `HttpClient` em `Error`, com a origem no serviço. A marca de lento foi conferida num app da auditoria com uma rota igual, de 420 ms, e não no sample: a rota e o serviço aparecem como "Lento", e o banco como "Concluído" |
| O `SampleApi.MinimalMediatR`, em `net8.0` | Cinco cenários, com os passos como a tabela diz |
| A troca do token junto de um `IFlowAccessFilter` | Está na matriz de autorização, abaixo |

**O mapa do CI,** no run 52446409312 do `develop`, no `fb7b3be`, com os oito jobs verdes. O run 52501554017, da #776 no `7c81b3f`, tem os mesmos números:

| Job | O que mostrou |
|---|---|
| `build-test`, no ubuntu e no Windows | Verdes. No ubuntu, em `net10.0`: 500 testes no núcleo, 759 de integração, 260 de storage e 251 do MCP |
| O registro de guardas | 311 linhas, e cada uma conferida |
| `real-package` | 35 cenários, e os 35 passaram |
| `real-package / comparison` | 23 cenários, sem nenhuma diferença, e nenhuma era esperada |
| `built-demo` | Sem erro nas 50 traces, nas 6 telas, nas 3 posições da legenda e em um passo de cada uma das 8 rotas |
| `visual-quality` e `secret-scan` | Verdes. O `secret-scan` rodou também na #765, só de documentação |

Os samples e o storage de uma versão anterior continuam sem job. A prova deles é manual, a da tabela de cima.

**A API pública, pacote a pacote.** Os nove pacotes da `0.8.0` publicada contra os do `0.9.0-audit.15`, membro a membro, por reflexão, em `net8.0` e `net10.0`. São 756 linhas na `0.8.0` e 752 na `0.9.0`. As quatro que saem são o `IncludePatterns` e o
`ExcludePatterns` do `NetApiFlowOptions`, com o método de leitura de cada um. Nada entrou, e nada mais mudou. Se a Fase 84 mudar algum `.cs` público, a auditoria repete.

**O README frase a frase.** A auditoria leu o README em inglês inteiro contra o `CHANGELOG.md` da `0.9.0` e contra o que mediu. Os dois idiomas têm a mesma estrutura: 38 seções, 39 blocos, 7 tabelas e 51 itens de lista. O guia do Datadog confere. Dos
READMEs dos pacotes, só o do `NetApiFlow.Mcp` mudou desde a `v0.8.0`, e a F17 o cobre. Quatro frases que não mudaram tocam em código que mudou, e foram medidas no `0.9.0-audit.15`, iguais em `net8.0` e `net10.0`:

| A frase | Resultado |
|---|---|
| O que o `.WithNetApiFlowTracking()` não faz com um 5xx sem exceção | Com o `CaptureMinimalApiEndpoints` em `false`, o 503 deixa a trace em `Error` e o passo em `Success`. Certo |
| Os filtros do MVC com o `CapturePrePipelineSteps` | `AuthorizationFilters`, `ResourceFilters` e `Controller`, um dentro do outro. Com o `StatusCode(503)`, a origem é o `Controller`. Certo |
| O `IAsyncEnumerable` com o `AddFlowTracked` | O passo fica `Success`, e a falha fica no de cima. Certo |
| O tail sampling com o `SuccessSampleRate` em 0 | Ficam só o erro e o lento. O sucesso rápido e o cliente que desiste saem. Certo |

A frase das tags na tela, em "Tagging a step", mudou na 84.1.

**A matriz de autorização.** 21 pedidos em 9 montagens, no `0.9.0-audit.15`. O resultado é o mesmo sob `UsePathBase("/tools")`, em `net10.0`. As sete primeiras montagens deram respostas idênticas em `net8.0` e `net10.0`.

| Montagem | Quem | Leitura | Escrita | MCP (`POST`) |
|---|---|---|---|---|
| `Development`, sem nada | Ninguém | 200 | 204 e 201 | 200 |
| `Production`, sem nada | Qualquer um | 404 | 404 | 404 |
| Política | Sem token; papel errado; papel certo | 401; 403; 200 | 401; 403; 204 e 201 | 401; 403; 200 |
| Filtro por papel e método | Ninguém; leitor; escritor | 403; 200; 200 | 403; 403; 204 e 201 | 403; 403; 200 |
| Política e `DashboardWritePolicy` | Leitor; escritor | 200; 200 | 403; 204 e 201 | 200; 200 |
| Política, troca e `DashboardWritePolicy` | Sem token; cookie de leitor; cookie de escritor | 401; 200; 200 | 401; 403; 204 e 201 | 401 com o cookie, nos três |
| Troca, filtro e `AllowAnonymous` | Cookie de escritor | 403 | 403 | 403 |
| Política, troca e filtro | Cookie de escritor | 200 | 204 e 201 | 401 |
| Política e banco sem tabelas | Sem token; leitor | 401; 503 | 401; 503 | 401; 200 |

- O portão responde antes da mediana: sem token, a rota do passo dá 401, e não 503.
- A página e os arquivos seguem a leitura, menos com a troca ligada, quando dão 200 sem dados.
- A troca do token com a `Origin` de fora dá 403, e o `DELETE` com o cookie e a `Origin` de fora também. A API do app, só com o cookie, dá 401.
- Um método que a rota não atende dá 405 em `Production` sem nada configurado, medido com o `POST` em `/flow/api/session`. Os 20 pedidos com método que a rota atende deram 404.

**A matriz de integrações.** No `0.9.0-audit.15`, igual em `net8.0` e `net10.0`. O OpenTelemetry, o MCP e os dois storages estão na F1 à F4, na F16 e na F17.

| Pacote ou chamada | O que foi medido | Resultado |
|---|---|---|
| `NetApiFlow.MediatR`, com o MediatR `12.5.0` | O handler que responde e o que falha | O passo `UseCase` em `Success` e em `Error` |
| `AddFlowTracked` | Service, Repository e EF Core na mesma requisição | Três camadas, na ordem |
| `TrackFlowByConvention` | O mesmo, mais um registro depois da chamada e um por fábrica | As três camadas, um `UseCase` só por handler do MediatR, e os dois avisos no log, com o nome dos tipos |
| `DecorateFlowTracked` | O predicado pelo sufixo `Repository` | Só o Repository vira passo |
| `Flow.Step`, sem e com o `MarkError` | Um bloco que lança | `Success` e `Error`, como o README diz |
| Dapper sobre o Npgsql | Sozinho e dentro de um passo `Database` manual | Um passo Npgsql. Dentro do manual, só o manual |
| EF Core com o Npgsql ligado | Uma consulta | Um passo só, sem repetir |
| `NetApiFlow.Testing` | As cinco asserções, passando e falhando, e a resposta sem o cabeçalho | Cada uma falha com `FlowAssertionException` e uma mensagem que diz o que achou |

### As linhas das matrizes que mudam

O inventário refaz as matrizes inteiras. Estas são as linhas em que o resultado esperado não é o da `0.8.0`. As da Fase 84 entram no merge de cada tarefa.

| Tarefa | Autorização | Integrações | `PathBase` e proxy | Mapa do CI |
|---|---|---|---|---|
| 81.0 | Nada | O export OTLP do EF Core e do SqlClient manda só o `db.query.text`. O REST, o stream, o MCP, os storages e o arquivo continuam com `sql` (F3 e F4) | Nada | O `restart` relê o `sql` nos dois bancos. O export contra um receptor de verdade é manual |
| 81.1 | Nada | A fila cheia soma só no `persistence.dropped` (F1 e F2) | Nada | Teste no `build-test`. Nenhum job enche a fila com o pacote real |
| 81.2 | Nada | Nada. Quem usava os dois nomes não compila | Nada | O `pack` compara com a `0.8.0` e só passa com a supressão |
| 82.1 | Nada | O EF Core no SQL Server ganha a leitura e a escrita abortadas, com tudo `Cancelled`. O EF Core no PostgreSQL, o SqlClient direto e o Npgsql direto são os controles e não mudam. No export OTLP, conferir o status do passo de cima. O `NetApiFlow.Testing` deixa de ver erro nesse caso | Nada | O `client-aborts-a-save` roda só no SQL Server. No PostgreSQL, a prova é manual |
| 82.2 | A rota do passo dá as mesmas respostas a quem não tem acesso. Conferir que o portão responde antes de a mediana ser pedida | Os dois storages ganham quatro linhas na rota do passo: sem tabelas, travado, parado e de volta. Um storage de terceiro que bloqueia a thread também respeita os 2 segundos | Nada muda. Conferir a rota do passo sob `UsePathBase`, porque o clique é linha nova do núcleo fixo | Nenhum job trava o banco com o painel aberto. A espera de 2 segundos é manual. As duas mensagens novas não aparecem na demo |
| 82.3 | Nada | O export OTLP lê as cinco variáveis de traces, nos oito casos da tarefa, por HTTP e por gRPC. Um exportador do próprio app fica como está. O aviso de um valor que não se lê nunca o repete, porque o `HEADERS` leva a chave da conta: olhar o log inteiro | Nada | O receptor é falso, no `build-test`. Nenhum job usa o pacote real com um receptor |
| 82.4 | O `GET` do MCP sem sessão entra na matriz com as colunas do `POST`: `Development`, `Production` sem nada, a política, o `IFlowAccessFilter`, o bearer e só o cookie do painel. O `McpAuthorizationMatrixTests` percorre toda rota e todo método, então já cobre o `GET` com a política e com o filtro. **Só o cookie não tem teste do `GET`** | O cliente oficial nos três modos de sessão, com o painel de verdade montado | O `GET` sob `UsePathBase` e atrás do proxy que corta o prefixo: 405, e não o HTML do painel. **Não tem teste** | O `real-package` confere o 405 só em `Development`, sem sessão. Os testes do pacote usam uma rota do próprio app no lugar do painel |
| 82.5 | Nada | Nada | A receita do `X-Forwarded-Prefix`: um YARP que só corta o caminho, sem e com ela (F19). A `0.8.0` já registrou o caso como falha de configuração | Nenhum job sobe um proxy. É manual |
| 82.6 | Nada | Nada | Nada no pacote | O `built-demo` confere só a demo da raiz. A demo do site é manual, no passo 14 da skill `/release` |
| 82.7 | Nada | A coluna "a origem do erro" entra para o EF Core, o SqlClient, o Npgsql direto, o `HttpClient`, o MediatR e o `AddFlowTracked`, com e sem embrulho. No export OTLP, a tag `netapiflow.error.origin` sai num passo só quando a exceção é embrulhada, e em nenhum quando a origem é o `HttpClient` ou o Npgsql direto, porque o span é da biblioteca. No MCP, o `get_trace` devolve o mesmo valor. O `get_component_stats` pode contar mais erros, nos casos 6 e 7. No `NetApiFlow.Testing`, o `ShouldHaveNoErrors` passa a falhar nos mesmos casos | Nada | O `duplicate-key` no `real-package`, nos dois bancos, com a chave definida pelo app. Roda só no build novo, então o `comparison` não o vê. O `real-package` deixa de rodar no piso do Npgsql, e quem o prova é o `NetApiFlow.Storage.Tests` |
| 82.8 | Nada | O EF Core ganha o erro na leitura, na escrita e na consulta, nos dois bancos, no EF Core 8, 9 e 10. O stream e o `IFlowEventListener` recebem dois eventos do mesmo passo. O banco guarda uma trace só, já corrigida. No OTLP, o lote e o que manda na hora podem diferir. O `get_component_stats` e o `ShouldHaveNoErrors` veem o erro. O `SqlClient` direto e o Dapper ficam como na `0.8.0` (item 120) | Nada | O `duplicate-key` usa a chave `IDENTITY` nos dois bancos. **O EF Core 8 e o 10 com o SQL Server não estão em nenhum job:** o `real-package` e o projeto do SqlClient usam o 9, e os outros dois só rodam com o SQLite e o PostgreSQL. A auditoria os mediu com o pacote, no fechamento da Fase 82 |
| 84.0 | Os botões por cookie e por JWT, com a `DashboardWritePolicy`. Com o `IFlowAccessFilter`, quem ele só deixa ler vê os botões e recebe 403 no clique (item 124) | Os dois storages: a limpeza zera as tabelas para todas as instâncias, e a fila de gravação não se esvazia (item 123) | Nada. Atrás de um proxy que troca o `Host`, a página abre em branco | Os testes do painel. Nenhum job abre os botões, porque a demo não os mostra |
| 84.1 | Quem lê o painel lê o comando, também quem só lê | Os dois bancos, pelo EF Core, pelo `SqlClient` e pelo Npgsql: a tela mostra a tag `sql` como está guardada. O REST, o stream, o MCP, os storages e o OTLP não mudam | Nada | Os testes do painel. O `built-demo` abre um passo de cada rota e não confere o comando. Quem confere que a demo tem o comando gravado é o teste das fixtures |
| 84.3 | Nada | Nada | Nada | O `built-demo` mede o retângulo da legenda, dos botões de zoom e dos passos em três tamanhos de janela |
| 84.2 | Nada | Nada | Nada no pacote. A demo do site, sob o caminho base dela, é manual, no passo 14 da skill `/release` | O `built-demo` abre um passo de cada rota. Os testes das fixtures conferem a requisição que falhou e o comando |
| 84.6 | Nada | Nada | Nada | Nenhum job vê a linha, porque a demo não tem execução em andamento. É manual |

**O que o CI não prova em nenhuma das linhas acima, e o inventário faz à mão:**

- **O `net8.0` com o pacote real.** Os jobs do `real-package` só rodam em `net10.0`.
- **As telas de erro.** O `built-demo` e o `visual-quality` só abrem a demo, e ela não mostra o passo que não abriu, o que não existe mais nem o aviso da Arquitetura. O detector do
  `design-quality.md` roda nelas contra um host vivo.
- **A diferença contra a `0.8.0` nos cenários novos.** O `duplicate-key` e o `client-aborts-a-save` só rodam no build novo. O vermelho na `0.8.0` vem das medições da auditoria.

**A ordem.** Depois de a Fase 84 fechar e antes do núcleo fixo. O que ele achar, a auditoria decide entre corrigir antes do corte, com a guarda (D-266), e o
roadmap. Uma correção de código refaz o núcleo fixo com um pacote novo.

**O registro** entra nesta página, no molde do da `0.8.0`, e a Planejadora escreve o resumo numa decisão.

## Os passos

### A. A `EXECUTORA-RELEASE`, na branch `release/0.9.0`

1. `git status` limpo no `develop`, `git pull --ff-only`, e a versão confirmada: `0.9.0`, minor. A remoção de API pública vai numa minor antes da `1.0`
   (ADR-0029).
2. **O teste com o pacote real, antes da branch** (D-176, D-186). Pacote `0.9.0-verify.<n>`, a receita de `tests/manual-verification/` e um `dotnet new
   webapi` novo com o README ao pé da letra, no `net10.0` e no `net8.0`.
3. `git switch -c release/0.9.0`. No `CHANGELOG.md`, `## [Unreleased]` vira `## [0.9.0] - <o dia combinado com o dono>`, e um `## [Unreleased]` vazio fica em cima.
   **A data entra antes da tag,** porque o título já precisa estar na branch quando a PR vai para a `main`. O merge e a tag saem nesse mesmo dia, com o dono presente. Se o dia mudar antes do merge, um commit na `release/0.9.0` corrige a data.
4. `<Version>` em `Directory.Build.props` para `0.9.0`, e no mesmo commit o `"version"` do `config.json` das fixtures da demo.
5. `dotnet pack NetApiFlow.slnx -c Release`: 9 pacotes, com `.nupkg` e `.snupkg`.
6. **O que não se mexe antes da tag:** o `previous-published-version.txt`, o `expected-differences.json`, os `PublicAPI.Unshipped.txt` e a supressão da
   81.2. O `comparison` roda na tag e trava a publicação (D-260).
7. Parar. O push e a PR para a `main` só com a confirmação de quem pediu.

### B. A auditoria, a PR para a `main`

8. **A coerência das docs, com a PR aberta e antes do merge** (D-363). Os dois READMEs, os dos nove pacotes, o `docs/architecture.md`, o guia do Datadog e o
   site, lidos contra a seção `[0.9.0]`. O README de um pacote vai dentro dele, e um erro só se corrige na versão seguinte.
9. **O dono vê o conteúdo da PR, com o gif novo, e dá o ok** (D-363). A autorização da D-457 é condicional: antes de pedir o ok, a auditoria diz a ele, item por item, que a condição está cumprida. Uma pergunta de status não é o ok. Depois, o merge em squash, e só se a data do título do `CHANGELOG.md` for a do dia.
10. O alerta do `domutils` fechou, e o CI da `main` está verde no squash.

### C. A tag e o `release.yml`

11. O board da Miro conferido contra o commit do release.
12. **O dono presente e confirmando** (D-361), no mesmo dia do merge, e a tag `v0.9.0` no commit que a auditoria indicar.
13. O `release.yml` até o fim. Contar as linhas `Your package was pushed`: 3 por pacote, **27**.
14. O publicado: os 9 pacotes em `0.9.0`, os 8 satélites pedindo `[0.9.0]` (D-231), o README e o ícone de cada página, e os símbolos.
15. O pacote publicado num app novo, só com o nuget.org, no `net10.0` e no `net8.0`. Abrir o painel e **clicar num passo**.
16. A limpeza: nenhuma pasta `0.9.0-*` no cache global, e as sondas, os contêineres e os feeds locais removidos.

### D. Depois da tag

17. **A página de Release,** com o texto aprovado pelo dono, que está em rascunho no `release-0.9.0-notes.md`: a abertura, a lista "If you update from 0.8, check these first:" e a seção `[0.9.0]`. A lista
    começa pelo que quebra em silêncio:
    1. o `sql` que saiu do export OTLP: uma busca ou um alerta por ele para de achar resultado;
    2. o `persistence.failures`, que não dispara mais com a fila cheia;
    3. o `IncludePatterns` e o `ExcludePatterns`, que não compilam mais;
    4. as variáveis `OTEL_EXPORTER_OTLP_TRACES_*`: quem já as tem definidas pode passar a mandar os dados para outro lugar;
    5. o texto do SQL na tela, para quem já usa o `CaptureSqlText`: quem abre o painel lê os comandos.

    Entra também o app que não sobe mais porque chama o `MapNetApiFlowDashboard` sem o registro (#779). Ele já respondia 500 em tudo.
18. **O site, no mesmo dia,** numa PR no `netapiflow-site` que a auditoria mergeia: a versão, as citações do `sql` e dos nomes removidos, se houver, e a demo
    refeita das fixtures da tag. A PR dos textos já existe, a `netapiflow-site#7`, aprovada e parada à espera deste dia. Ela entra junto da demo e do gif novos, para o site mudar uma vez só. A demo construída com `--base-href /netapiflow-site/demo/` passa no `verify-built-demo.mjs`, com o `--base-path`. Os dois comandos estão no passo 14 da skill `/release`, com o `MSYS_NO_PATHCONV=1`. Depois
    do Pages no ar, abrir a demo publicada e **clicar num passo de cada rota.**
19. O back-merge da `main` no `develop`, com "Create a merge commit". O título do `CHANGELOG.md` fica com a versão da `main` (D-316).
20. **A PR de `chore/*` no `develop`,** depois do back-merge e do passo 15: o `previous-published-version.txt` em `0.9.0`, o `expected-differences.json` em
    `[]`, o `PublicAPI` movido, com as duas linhas removidas saindo do `Shipped`, e o `CompatibilitySuppressions.xml` do núcleo apagado. Tudo na mesma PR, porque
    uma parte sem a outra quebra o `pack` (D-402). Entre o corte e o back-merge, uma PR que mexe no `CHANGELOG.md` só entra no `develop` se o `develop` for levado
    para a `release/0.9.0` antes do merge na `main`. Foi o caso da #778 e da #779. Depois do merge na `main`, nenhuma entra até o back-merge.
21. A Planejadora registra o release na D-460 e acerta o roadmap com o que saiu.
22. **A ordem dos passos 17 a 21:** a página de Release e o site no mesmo dia da tag, depois o back-merge, depois a PR do passo 20, e por último o registro.

## O que espera o dono

- Ver o gif novo e o conteúdo da PR do passo 9, e dar o ok.
- Estar presente e confirmar a tag, no passo 12.
- O texto da página de Release, no passo 17.
- A divulgação: se, onde e por quem (D-329).

## O que a Planejadora não conferiu

- Não li o `ci.yml` nem o `release.yml` para esta página. A lista de checks obrigatórios da `main` eu li na API do GitHub em 28/12/2026: são nove, com o
  `visual-quality`.
- O `CHANGELOG.md`, a tabela dos estados e as linhas do inventário saem dos planos das fases, e não do código. O `CHANGELOG.md` eu comparei com o texto da página de Release (#746), e não com o código.
- O aviso `CoreVersionDiffers` da terceira medição vem do que a `0.8.0` registrou (80.1), e não de um teste meu.

## Anexo: o que cada PR da `0.9.0` muda nas matrizes

Como nos releases anteriores (D-395). A base é o back-merge da `0.8.0` (#716, `e139e61`). Cada linha sai do corpo da PR, no regime mínimo, e a auditoria
confere com sonda onde precisar. **A lista cresce a cada merge.** PR só de documentação não entra.

| PR | Squash | Autorização | Integrações | `PathBase` e proxy | Mapa de cobertura do CI |
|---|---|---|---|---|---|
| #717 | `4a33847` | Nada | Nada | Nada | O `comparison` passa a comparar com a `0.8.0` publicada, com a lista de diferenças vazia. Saem as três supressões da 79.3. É o passo 20 do release da `0.8.0` |
| #698 | `5e7f787` | Nada | Nada | Nada | Grupo npm do painel com 9 atualizações, entre elas o `@angular/*` 22.3.4. O Angular de runtime vai no bundle do painel |
| #719 | `c9696f6` | Nada | Nada | Nada | O `domutils` de `4.0.2` para `4.1.2` no `package-lock.json` do painel. Só de build, fora do pacote |
| #726 | `1e73727` | Nada | O export OTLP do SqlClient e do EF Core manda o texto do comando só em `db.query.text`. O REST, o SSE, o MCP e os storages continuam com `sql`. Um passo do usuário com as duas tags guarda as duas | Nada | O cenário `restart` compara o SQL relido do banco, no PostgreSQL e no SQL Server. Testes novos do export pelo exportador em memória, e do REST, do SSE e do MCP com um comando do EF Core. Guarda nova: `81-0-user-step-query-text` |
| #730 | `a512df0` | Nada | O `netapiflow.persistence.failures` conta só a gravação que falhou e o que se descarta na espera para tentar o storage de novo. A fila cheia soma só no `netapiflow.persistence.dropped`. Quem alerta na fila cheia pelo `failures` troca de contador | Nada | Testes novos: a fila cheia não soma no `failures`, e soma no `dropped` |
| #731 | `f92b305` | Nada | Nada nos exportadores. Saem `IncludePatterns` e `ExcludePatterns`, com duas linhas `*REMOVED*` no núcleo. Nenhuma chave de configuração muda | Nada | O `CompatibilitySuppressions.xml` do núcleo volta com quatro entradas `CP0002`, que saem no passo de depois da publicação. A guarda da mensagem do `[Obsolete]` cita outro teste, porque não há mais nome obsoleto em `src/` |
| #734 | `6960990` | Nada | Nada | Nada | O teste do stream com duas traces ao mesmo tempo lê os seis eventos, na ordem e sem repetição. Só teste, sem mudança no pacote |
| #736 | `e9dc738` | Nada | Com o EF Core no SQL Server, a requisição que o cliente aborta fica `Cancelled` em todos os passos e na trace, na leitura e no `SaveChangesAsync`. A contagem de erro do componente de cima cai nesse caso. No PostgreSQL já era assim | Nada | O cenário `client-aborts-a-save` no `real-package`, só no SQL Server, com o EF Core no `database-app`. Guarda nova: `82-1-efcore-client-abort` |
| #737 | `b322e21` | Nada | Nada | Nada | Grupo npm do painel com 4 atualizações. O `@angular/cdk` e o `@angular/material` 22.3.5 são de runtime. Nenhum código do painel mudou |
| #738 | `b4b82ab` | A rota do passo continua atrás do mesmo portão. Nenhuma rota nova | O passo de uma trace em memória abre com o storage sem tabelas, travado ou parado, sem a mediana. A espera é de no máximo 2 segundos, com uma consulta presa por vez. A trace que saiu da memória continua dando 503 sem as tabelas. O painel tem duas mensagens novas, a do passo que não abriu e a do que não existe mais, e a Arquitetura avisa quando não lê a lista de endpoints | Nada | Testes novos do limite, com o relógio falso, e do 404 no painel. Guardas novas: `82-2-step-without-storage` e `82-2-panel-survives-a-failed-step`. As duas mensagens não aparecem na demo |
| #744 | `937adec` | No modo sem sessão, o `GET` do endpoint do MCP passa pelo mesmo portão e pela mesma política do `POST`. Sem acesso, dá 404, ou o 401 e o 403 da política. Antes, com o painel em `/flow`, dava 200 com o HTML do painel | O `GET` do MCP sem sessão dá 405 com `Allow: POST`. O 405 do `DELETE` e do `HEAD` lista `GET, POST`. Com sessão, nada muda | Nada | A conferência do `GET` num cenário que já existia no `real-package`. Testes da recusa pela política. Guarda nova: `82-4-mcp-get-answered-by-the-dashboard` |
| #748 | `6e506c6` | Nada | Uma origem por falha no EF Core, no SqlClient, no Npgsql direto, no `HttpClient` e nos passos do usuário, com e sem embrulho. A exceção guardada e lançada de novo marca o passo, e a contagem de erro sobe. O controller que responde um 5xx sem exceção fica `Error`. No export OTLP, a tag `netapiflow.error.origin` some quando a origem é o `HttpClient` ou o Npgsql direto. O MediatR e o `AddFlowTracked` ficam para o inventário | Nada | O cenário `duplicate-key` no `real-package`, nos dois bancos. Quatro guardas `82-7-*`. O `real-package` deixa de rodar no piso do Npgsql, que continua provado no `NetApiFlow.Storage.Tests` |
| #751 | `560cb51` | Nada | O export OTLP lê as cinco variáveis `OTEL_EXPORTER_OTLP_TRACES_*`, que vencem as gerais e perdem para o código do app. O endereço de traces vai como está escrito. Um valor que não se lê é ignorado, com um aviso que só diz o nome da variável. Um exportador do próprio app não muda. O gRPC contra um receptor de verdade fica para o fechamento da fase | Nada | Testes novos dos oito casos, contra o receptor falso. Guarda nova: `82-3-per-signal-otlp-variables-ignored`. O teste do caso 5 da 82.7 |
| #752 | `78f9015` | Nada | Nada no código. O README diz quando sai a linha de recuperação do storage e que o banco põe valor da requisição na mensagem | O README diz que um proxy que corta um prefixo precisa do `X-Forwarded-Prefix`, e o app do `ForwardedHeaders.XForwardedPrefix` | Nada |
| #753 | `87d8824` | Nada | Nada | Nada no pacote. O script que confere a demo aceita um caminho base, como o do site | Um teste do servidor do script, no `build-test`. Guarda nova: `82-6-demo-check-under-a-base-path`. O `built-demo` continua na raiz |
| #760 | `8d6a87d` | Nada | O EF Core marca o comando quando o erro chega na leitura, nos dois bancos. O mesmo passo sai como `SpanCompleted` e depois `SpanFailed`. A mensagem do banco passa a ser gravada e vai no OTLP em lote. Limites aceitos: a consulta que esgota as tentativas, e as tentativas anteriores de um `SaveChanges` | Nada | O `duplicate-key` do `real-package` com a chave `IDENTITY`, nos dois bancos, só no build novo. Quatro guardas novas: `82-8-save-fails-while-reading`, `82-8-query-fails-while-reading`, `82-8-database-error-after-the-client-left` e `82-8-postgres-thousandth-row` |
| #761 | `69d1d41` | Os dois botões do Histórico, para quem o `writeAllowed` deixa. Nenhuma rota muda, e quem protege continua sendo o servidor | Nada | Nada | Onze testes no `write-actions.spec.ts`, um deles com três casos. A demo continua sem os botões |
| #763 | `3856310` | Nada | Nada | Nada | Só um teste: o do cliente que desiste durante a leitura cancela por um sinal, e não por tempo |
| #764 | `13bbb8c` | Nada | Nada | Nada | O `secret-scan` roda em toda PR, também na que só muda documentação |
| #766 | `fa64281` | Quem abre o painel passa a ler o comando do passo de banco, com o `CaptureSqlText` ligado | Nada no .NET. O painel mostra a tag `sql` que já existia | Nada | 11 testes novos no painel, um deles com um arquivo exportado pela `0.8.0` publicada |
| #767 | `f910737` | Nada | Nada | Nada | O cenário `graph-overlays-clear-of-steps`, no `built-demo`, com a linha no `guards.json` |
| #771 | `35e8648` | Nada | Nada no .NET. A demo ganha uma requisição que falhou, o comando SQL e os detalhes do passo. O código do interceptador vai também no pacote do painel, sem ser ligado: 0,82 kB | Nada | O cenário `a-step-of-each-route-opens`, no `built-demo`, e os testes das fixtures. Guardas novas: `D84-demo-without-a-failed-request` e `D84-demo-step-opens-empty` |
| #772 | `fb7b3be` | Nada | Nada. Só o estilo da linha de uma execução em andamento | Nada | Nada. Sem guarda, porque um teste de unidade não vê estilo |
| #779 | `c4c6d04` | Nada | O `MapNetApiFlowDashboard` sem o `AddNetApiFlow` ou o `AddNetApiFlowDashboard` falha na partida, com a chamada que falta na mensagem. Antes, o app subia e respondia 500 em tudo | Nada | Testes novos da chamada que falta, com linha no `guards.json` |
| #781 | `96cee16` | Nada | Nada no .NET, fora dois comentários XML: o do `FlowDbCommandInterceptor` e o do `AddNetApiFlowOtlpExport`. No painel, o texto e o selo do nó, o contraste de "Aguardando" e "Não executado", os cortes em janela menor, e a resposta antiga do Executor. As fixtures da demo foram regravadas | Nada | O `built-demo` passa a exigir o selo da consulta repetida. Guardas novas do nó, do selo e do Executor. O que é só estilo não tem guarda |
| #782 | `6b784b2` | Nada | Uma interface com um método que o proxy não sabe chamar é registrada sem ele, pelas três formas do rastreamento automático. O serviço funciona, não grava etapa, e o host avisa no log. Antes, a chamada dava 500, também com `Enabled = false`. Com membro `static abstract`, só no `net8.0` | Nada | Testes novos que chamam cada caso de verdade. Guardas novas: `proxy-on-a-signature-it-cannot-call` e `proxy-on-a-static-abstract-interface` |
| #784 | `b2a8378` | Com a sessão encerrada, o clique no menu leva ao login, e o servidor continua decidindo | Nada no .NET. O painel faz um pedido a mais, só quando uma tela não carrega | O destino leva o caminho base. Medido sob `/loja` e na raiz | Testes novos do tratador, pelo roteador de verdade. Guarda nova: `menu-stops-after-the-session-ends`. O navegador com login é manual |
| #783 | `7ee7cc5` | As rotas do painel continuam com o mesmo acesso | O `from`, o `to` e o `before` sem fuso são lidos como UTC, na REST e no MCP. O `/endpoints` não lista rota nunca rastreada. Nada novo na API pública | Sob `UsePathBase`, nas seis montagens e nos dois .NET: o painel não grava o próprio 404, e a tela de Fluxo faz zero pedidos com o app parado. As rotas parecidas do app continuam gravadas | Seis guardas novas. As datas contra um PostgreSQL de verdade. A contagem de pedidos com o app parado é manual até a matriz de combinações existir |
