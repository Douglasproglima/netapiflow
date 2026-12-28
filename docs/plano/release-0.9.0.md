# O release da `0.9.0`: a checklist, passo a passo

**Estado em 28/12/2026: aprovada pela auditoria (D-434).** Escrita cedo, com só uma PR de código da versão aberta. As partes que
dependem das Fases 81, 82 e 84 dizem isso.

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
| `### Fixed` | O `db.query.text` do usuário que sumia do passo (81.0, caso 7). O cliente que desiste com o EF Core (82.1). A origem do erro de uma exceção embrulhada, com o que muda para quem lê o `isErrorOrigin` pela API (82.7). O passo que abre sem o banco e o painel que continua depois de um erro (82.2). O `GET` em `/flow/mcp` (82.4) |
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

O corte refaz as três medições, e esta tabela não as substitui.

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
- **Por que esta linha existe:** na demo, o clique num passo abre os detalhes vazios (item 110). As fixtures da `0.5.3` à `0.8.0` não têm nenhuma rota de
  passo, e ninguém viu, porque o CI e as pessoas abriam as traces e não clicavam.

**Onde cada estado novo tem de aparecer.** A tabela fecha com a Fase 84.

| Estado | Tarefa | Onde conferir |
|---|---|---|
| O texto do SQL num passo do EF Core, do SqlClient e do Npgsql direto | 84.1 | O host vivo com os dois bancos. A demo, no passo do banco |
| Um comando de mais de 4000 caracteres, com a linha que diz que pode estar cortado | 84.1 | O host vivo, em `390x844` também |
| O botão de copiar em HTTPS ou `localhost`, e a recusa em HTTP por outro nome | 84.1 | O host vivo |
| Os dois botões para quem escreve, e nenhum para quem só lê | 84.0 | O host vivo com a `DashboardWritePolicy` |
| Nenhum dos dois botões na demo | 84.0 | A demo |
| A confirmação de limpar, cancelada e aceita | 84.0 | O host vivo com um banco real |
| A requisição que falhou, com a etapa e a mensagem | 84.2 | A demo, na primeira página do Histórico |
| Um passo de uma trace em memória, com o banco parado e com o banco travado: abre em cerca de 2 segundos, sem a mediana, e ela volta com o banco | 82.2 | O host vivo |
| Um `SaveChangesAsync` com chave duplicada: a faixa "Origem do erro" aponta o comando SQL, e não o serviço | 82.7 | O host vivo, com o SQL Server e com o PostgreSQL |
| Uma falha tratada e, depois, outra que derruba a requisição: a faixa aponta a segunda | 82.7 | O host vivo |

### 5. A comparação com a `0.8.0`

O job `real-package / comparison` do run do corte. Toda diferença está no `expected-differences.json`, com a frase no `CHANGELOG.md`.

### 6. O board da Miro

Como no `board-miro.md` (D-328). Os planos das Fases 81 e 82 não preveem mudança no `docs/architecture.md`, e a 84 também não. A auditoria confere mesmo
assim, pelo `git diff` e por um print de cada idioma sem login.

## O roteiro do inventário completo (portão 4)

O roteiro é o da D-409, que está inteiro no `release-0.8.0.md`: as quatro matrizes, a API pública por pacote, o README frase a frase nos dois idiomas, as telas
clicando tudo e as superfícies fora da tela. Ele é feito pelo sistema inteiro, e não pelo que mudou. Abaixo, só o que a `0.9.0` acrescenta.

1. **Autorização.** O botão de limpar e o de marcar deploy, pela tela, com um usuário que escreve, um que só lê e um atrás de proxy com a `Origin` errada.
   O `GET` em `/flow/mcp` responde 405 a quem tem acesso e 404 a quem não tem (82.4).
2. **Integrações.** O cliente que desiste no EF Core, numa leitura e num `SaveChangesAsync`, nos dois bancos (82.1). As variáveis OTLP do sinal contra um
   receptor (82.3).
3. **`PathBase` e proxy.** O caso do YARP que só corta o prefixo, com o que o README passa a dizer (82.5).
4. **O mapa do CI.** O `verify-built-demo` passa a clicar num passo (84.2) e a aceitar o caminho base (82.6).
5. **A API pública.** Duas linhas `*REMOVED*` no núcleo, e nenhuma outra linha em nenhum dos nove pacotes. O `CompatibilitySuppressions.xml` do núcleo nomeia
   só essas duas propriedades (D-402).
6. **O README.** As frases que a versão toca vêm primeiro: o `sql` no export e onde ele continua, o `persistence.failures`, as variáveis do sinal, o que
   funciona sem o banco, o log de recuperação, o prefixo do proxy, os botões, o texto do SQL na tela e **o valor escrito dentro do comando**, que agora
   aparece.
7. **As telas.** O clique num passo, como no núcleo fixo, mas em todas as traces da lista, e não numa por rota.

**O que a `0.8.0` deixou sem cobrir, e esta versão cobre** (D-424):

- a troca do cookie junto de um `IFlowAccessFilter`;
- o `SampleApi.Controllers` rodando, com um PostgreSQL. A 84.2 já o sobe para gravar a demo;
- um storage de terceiro compilado contra uma versão anterior;
- o comportamento do SDK do OpenTelemetry com as variáveis por sinal, que a 82.3 mede.

**A ordem.** Depois de a Fase 84 fechar e antes do núcleo fixo. O que ele achar, a auditoria decide entre corrigir antes do corte, com a guarda (D-266), e o
roadmap. Uma correção de código refaz o núcleo fixo com um pacote novo.

**O registro** entra nesta página, no molde do da `0.8.0`, e a Planejadora escreve o resumo numa decisão.

## Os passos

### A. A `EXECUTORA-RELEASE`, na branch `release/0.9.0`

1. `git status` limpo no `develop`, `git pull --ff-only`, e a versão confirmada: `0.9.0`, minor. A remoção de API pública vai numa minor antes da `1.0`
   (ADR-0029).
2. **O teste com o pacote real, antes da branch** (D-176, D-186). Pacote `0.9.0-verify.<n>`, a receita de `tests/manual-verification/` e um `dotnet new
   webapi` novo com o README ao pé da letra, no `net10.0` e no `net8.0`.
3. `git switch -c release/0.9.0`. No `CHANGELOG.md`, `## [Unreleased]` vira `## [0.9.0] - <data da tag>`, e um `## [Unreleased]` vazio fica em cima.
4. `<Version>` em `Directory.Build.props` para `0.9.0`, e no mesmo commit o `"version"` do `config.json` das fixtures da demo.
5. `dotnet pack NetApiFlow.slnx -c Release`: 9 pacotes, com `.nupkg` e `.snupkg`.
6. **O que não se mexe antes da tag:** o `previous-published-version.txt`, o `expected-differences.json`, os `PublicAPI.Unshipped.txt` e a supressão da
   81.2. O `comparison` roda na tag e trava a publicação (D-260).
7. Parar. O push e a PR para a `main` só com a confirmação de quem pediu.

### B. A auditoria, a PR para a `main`

8. **A coerência das docs, com a PR aberta e antes do merge** (D-363). Os dois READMEs, os dos nove pacotes, o `docs/architecture.md`, o guia do Datadog e o
   site, lidos contra a seção `[0.9.0]`. O README de um pacote vai dentro dele, e um erro só se corrige na versão seguinte.
9. **O dono vê o conteúdo da PR e dá o ok** (D-363). Uma pergunta de status não é o ok. Depois, o merge em squash.
10. O alerta do `domutils` fechou, e o CI da `main` está verde no squash.

### C. A tag e o `release.yml`

11. O board da Miro conferido contra o commit do release.
12. **O dono presente e confirmando** (D-361), e a tag `v0.9.0` no commit que a auditoria indicar.
13. O `release.yml` até o fim. Contar as linhas `Your package was pushed`: 3 por pacote, **27**.
14. O publicado: os 9 pacotes em `0.9.0`, os 8 satélites pedindo `[0.9.0]` (D-231), o README e o ícone de cada página, e os símbolos.
15. O pacote publicado num app novo, só com o nuget.org, no `net10.0` e no `net8.0`. Abrir o painel e **clicar num passo**.
16. A limpeza: nenhuma pasta `0.9.0-*` no cache global, e as sondas, os contêineres e os feeds locais removidos.

### D. Depois da tag

17. **A página de Release,** com o texto aprovado pelo dono: a abertura, a lista "If you update from 0.8, check these first:" e a seção `[0.9.0]`. A lista
    começa pelo que quebra em silêncio:
    1. o `sql` que saiu do export OTLP: uma busca ou um alerta por ele para de achar resultado;
    2. o `persistence.failures`, que não dispara mais com a fila cheia;
    3. o `IncludePatterns` e o `ExcludePatterns`, que não compilam mais;
    4. as variáveis `OTEL_EXPORTER_OTLP_TRACES_*`: quem já as tem definidas pode passar a mandar os dados para outro lugar;
    5. o texto do SQL na tela, para quem já usa o `CaptureSqlText`: quem abre o painel lê os comandos.
18. **O site, no mesmo dia,** numa PR no `netapiflow-site` que a auditoria mergeia: a versão, as citações do `sql` e dos nomes removidos, se houver, e a demo
    refeita das fixtures da tag. A demo construída com `--base-href /netapiflow-site/demo/` passa no `verify-built-demo.mjs`, com o argumento da 82.6. Depois
    do Pages no ar, abrir a demo publicada e **clicar num passo de cada rota.**
19. O back-merge da `main` no `develop`, com "Create a merge commit". O título do `CHANGELOG.md` fica com a versão da `main` (D-316).
20. **A PR de `chore/*` no `develop`,** depois do back-merge e do passo 15: o `previous-published-version.txt` em `0.9.0`, o `expected-differences.json` em
    `[]`, o `PublicAPI` movido, com as duas linhas removidas saindo do `Shipped`, e o `CompatibilitySuppressions.xml` do núcleo apagado. Tudo na mesma PR, porque
    uma parte sem a outra quebra o `pack` (D-402). Entre o corte e o back-merge, nenhuma PR que mexa no `CHANGELOG.md` entra no `develop`.
21. A Planejadora registra o release e acerta o roadmap com o que saiu.

## O que espera o dono

- Ver o conteúdo da PR do passo 9 e dar o ok.
- Estar presente e confirmar a tag, no passo 12.
- O texto da página de Release, no passo 17.
- A divulgação: se, onde e por quem (D-329).

## O que a Planejadora não conferiu

- Não li o `ci.yml` nem o `release.yml` para esta página. A lista de checks obrigatórios da `main` eu li na API do GitHub em 28/12/2026: são nove, com o
  `visual-quality`.
- O `CHANGELOG.md`, a tabela dos estados e as linhas do inventário saem dos planos das fases, e não do código. Fecham com a Fase 84.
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
