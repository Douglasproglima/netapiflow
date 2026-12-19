# O release da `0.8.0`: a checklist, passo a passo (D-394)

**Estado em 19/12/2026: rascunho, em DRAFT, esperando a leitura da auditoria.** Nada daqui vale antes de a auditoria aprovar.
A auditoria pediu o rascunho em 19/12/2026, com cinco pontos: o passo do site com o merge da PR da 80.11, o núcleo fixo do
D-318 com o board da Miro e a comparação com a `0.7.1`, a remoção dos obsoletos na ordem da 79.3, o adendo de métricas do
guia do Datadog com a revogação da chave, e o que espera o dono.

Quem segue: a auditoria, com uma `EXECUTORA-RELEASE` nos passos de código (D-272). O molde é o `release-0.7.0.md`, e esta
página junta a skill `/release` (`.claude/skills/release/SKILL.md`) com o que é específico da `0.8.0`. Em conflito, vale a
skill para o passo e esta página para o que a `0.8.0` muda. Nenhum passo público (push para a `main`, merge, tag, Release) sem
a confirmação de quem pediu.

**Nenhuma data aqui é prevista.** O release espera as Fases 79 e 80 fecharem, e nenhuma das duas tem data. A única data que
o plano conhece é o fim do trial do Datadog, por volta de 02/01/2027 (D-390).

## O que a `0.8.0` tem de diferente da `0.7.0`

- **Ela muda a API pública.** A `0.7.0` saiu com os nove `PublicAPI.Unshipped.txt` vazios. A `0.8.0` acrescenta membros (Fase
  80), deprecia membros (79.0) e remove os três `[Obsolete]` da `0.6.0` (79.3). Por isso o D-318, item 3, é portão: o
  inventário completo, o README frase a frase e o mapa inteiro do CI (`versao-0.8.0.md`).
- **A base da comparação é a `0.7.1`,** o hotfix publicado em 19/12/2026 (D-378). O `previous-published-version.txt` do
  `develop` diz `0.7.1`.
- **A matriz de autorização é refeita inteira,** no fim da Tarefa 80.6, com o cookie curto do ADR-0031 (D-380).
- **Há um guia novo com uma conta de terceiro,** o do Datadog (80.9, #661), e uma tarefa no site que entra no ar no dia da
  publicação (80.11, D-393).

## Antes de abrir a branch: os portões

| # | Portão | Quem confere |
|---|---|---|
| 1 | A fila de fases fechada: 77 (fechada, D-377), 78 (fechada, D-388), 79 e 80. Cada uma com a revisão da Planejadora no regime mínimo (D-272), o fechamento da auditoria com o pacote real, a linha em `decisoes.md` e a linha no `README.md` do plano. A 80.11 é a exceção: a PR dela fica aberta até o passo 18 (D-393) | A auditoria fecha, e a Planejadora registra |
| 2 | **D-318, item 1.** As matrizes de autorização, de integrações e de `PathBase` e proxy, e o mapa de cobertura do CI, pelo que entrou na `0.8.0`. A de autorização é a nova, da 80.6. A matriz de `PathBase` e proxy inclui o cookie da 80.6 com `CookieSecurePolicy.Always` e o `Path` sob `PathBase` (nota da auditoria na D-388) | A auditoria |
| 3 | **D-318, item 2, o núcleo fixo,** refeito inteiro com o pacote real do `develop` do corte. O roteiro está na seção "O roteiro do núcleo fixo", abaixo | A auditoria |
| 4 | **D-318, item 3, que é portão nesta versão.** O inventário completo, o README frase a frase e o mapa inteiro do CI. Cada linha do `PublicAPI.Unshipped.txt` no corte está prevista na folha da API (`contratos.md`, seção 4) ou numa decisão posterior, e a lista vai para o registro do portão, por pacote | A auditoria |
| 5 | A política de Trusted Publishing do nuget.org continua apontando para este repositório e para o `release.yml` (tarefa 7.7) | O dono, pelo relato da auditoria |
| 6 | O `develop` com todos os checks obrigatórios verdes no head, e `git status` limpo. Desde a D-374, o `visual-quality` também é obrigatório no `develop` | A `EXECUTORA-RELEASE` |
| 7 | O `[Unreleased]` do `CHANGELOG.md` lido contra o que entrou, fase a fase. Ver "O que o `CHANGELOG.md` tem de ter", abaixo. Cada linha do `expected-differences.json` tem a frase dela no `CHANGELOG` (D-310 e D-315) | A auditoria |
| 8 | **A ordem da remoção dos obsoletos, conferida no corte.** O `src` tem os `[Obsolete]` da 79.0 e não tem mais os três da `0.6.0`. O `ObsoleteMessageTests` (guarda `77-4-obsolete-names-replacement-and-version`) está verde, conferindo as mensagens da 79.0 com "It is removed in 0.9.0.". Ver "A remoção dos obsoletos", abaixo | A auditoria |
| 9 | **O guia do Datadog e o adendo de métricas.** Nada das Fases 79 e 80 mudou o que o guia mostra (D-390, item 5). O adendo de métricas está no guia, ou a PR dele diz o que ficou sem prova (ver "O guia do Datadog", abaixo) | A auditoria |
| 10 | **O custo. Pergunta para a auditoria:** a 79.1 troca o `Meter` estático pelo `IMeterFactory`, e a 80.2 troca limites fixos por opções. As duas passam pelo caminho de cada requisição. A auditoria decide se pede a medida em três pontos da D-331 contra a `0.7.1`, ou se basta o teste de alocação da 74 verde | A auditoria |
| 11 | Advisories: nenhum previsto. Se um achado de segurança aparecer no ciclo, a severidade é do dono, e esta lista ganha o passo | A auditoria e o dono |

**O anexo das matrizes.** Na `0.7.0`, a Planejadora montou, a pedido da auditoria, uma tabela com o que cada PR de código muda
nas quatro matrizes, tirada do corpo da PR (`release-0.7.0.md`, anexo). Se a auditoria quiser o mesmo para a `0.8.0`, a
Planejadora o monta a partir das PRs desde o back-merge da `0.7.0` (#616, `a886843`) e o atualiza a cada recado de merge.

## O que o `CHANGELOG.md` tem de ter

O texto de cada linha é da Executora, na PR de cada tarefa. Esta lista diz só onde cada coisa entra, para o portão 7.

| Seção | De onde vem |
|---|---|
| `### Added` | As propriedades `IncludedPaths` e `ExcludedPaths` (79.0). O `db.query.text` (79.2). Os três contadores novos (79.1). As superfícies da Fase 80: a exceção pública (80.0), o aviso de versão do núcleo nos satélites (80.1), o `LimitsOptions` (80.2), as sobrecargas dos storages e o método que devolve o `schema.sql` embutido (80.3), o papel só leitura (80.5), o cookie curto do painel (80.6), a contagem de canceladas (80.7) e a explicação do trace lento (80.8) |
| `### Deprecated` | O `IncludePatterns` e o `ExcludePatterns` (79.0). O atributo `sql` no OTLP (79.2). O `netapiflow.persistence.failures`, que na `0.9.0` conta só as falhas reais de gravação (79.1, D-384) |
| `### Removed` | A classe `NetApiFlow`, o `UseNetApiFlowDashboard` e o `UseNetApiFlowMcp`, cada um com o substituto (79.3) |
| `### Changed` | Os contratos de borda da 80.4: o `detail` nas respostas de erro e o `enum` dos status do MCP, que recusa o `"1"` (D-385). Da Fase 77, já no `[Unreleased]` em `8116856`: o HTTP 499 em `Production` (77.8), o comando do SqlClient abortado como `Cancelled` (77.6) e o `EventId` fixo (77.0) |
| `### Fixed` | Da Fase 77, já no `[Unreleased]` em `8116856`: o `RequestDelegate` com o passo `Endpoint` (77.9) e a trace abortada como `Cancelled` em `Development` (77.7) |

O `[0.7.1]` já está no `CHANGELOG.md` desde o hotfix. O `[Unreleased]` da `0.8.0` vem depois dele.

## A remoção dos obsoletos (Tarefa 79.3)

A ordem da Fase 79 existe por causa do `ObsoleteMessageTests`, que termina com `ShouldNotBeEmpty()`: sem nenhum
`[Obsolete]` no `src`, ele fica vermelho sem defeito. Por isso o `[Obsolete]` novo da 79.0 entrou antes (#658, `e49b9e1`), e a
remoção dos três da `0.6.0` é a última tarefa da fase.

No release, isso pede três conferências, todas no portão 8 ou no 3:

- O `src` do corte tem os `[Obsolete]` da 79.0 e nenhum dos três nomes da `0.6.0`.
- O app do `comparison` (`tests/real-package/comparison-app/Program.cs`) chama o `MapNetApiFlowDashboard`, sem o `#pragma`, e o
  job `real-package / comparison` passa contra a `0.7.1` publicada.
- O README e o `README.pt-BR.md` não dizem mais que os nomes antigos funcionam, e o quick start colado num app novo compila
  com os nomes novos (bloco 1 do roteiro).

**O site.** A 79.3 procura no `netapiflow-site` citações dos três nomes. Se houver, a mudança vai na PR do site do passo 18,
junto da atualização para a `0.8.0`.

**Na `0.9.0`.** Quando as depreciações da 79.0 saírem, o plano daquela versão diz a ordem ou troca o `ShouldNotBeEmpty()` por
um teste do regex sobre um texto fixo (`fase-79-nomes-e-depreciacoes.md`). Isso não é deste release.

## O guia do Datadog: o adendo de métricas e a chave

O guia entrou na #661 (`a94ceb4`) mostrando só traces, porque as métricas esperam a 79.1, que troca o `Meter` de lugar
(80.9, item 2). Falta o adendo de métricas, e depois a revogação da chave `netapiflow-guia` pelo dono.

1. **O adendo de métricas** é uma PR de docs no guia, da Executora, depois do merge da 79.1, com um pacote
   `0.8.0-verify.<n>` do `develop` que já tem a 79.1 (D-153). Ele mostra os contadores do `Meter` `NetApiFlow` chegando ao
   Datadog numa conta real, com a mesma regra dos prints: nenhuma chave, e-mail ou nome de conta.
2. **Ele cai antes do release.** O adendo precisa da conta, e a conta só existe até o fim do trial, por volta de 02/01/2027.
   O release precisa das Fases 79 e 80 inteiras fechadas, e a Fase 80 nem abriu: tem onze tarefas por fazer, com a
   matriz de autorização refeita. O adendo depende só da 79.1. Então a ordem natural é o adendo dentro do trial, e o release depois.
   Isso não é uma data prevista para o release, é a dependência de cada um.
3. **Se o trial acabar antes do adendo,** vale a regra da D-390: a PR diz o que ficou sem prova numa conta real, e o dono
   decide se cria outra conta. O release não espera o adendo. Sem ele, o guia sai como está, só com traces, e o portão 9
   registra isso.
4. **A revogação da chave** é do dono, no Datadog, logo depois do merge do adendo, ou no fim do trial se o adendo não sair.
   Ela não depende do release. A auditoria pergunta ao dono e registra a resposta no portão 9. A chave nunca entra no
   repositório, nem no plano.
5. **Depois do trial, ninguém refaz o guia com o pacote publicado.** O guia foi seguido com um build anterior ao release. O
   portão 9 confere pelo código que nada mudou o que o guia mostra: o exportador (a 80.1 só acrescenta um aviso de log), o
   nome dos atributos e o nome dos contadores. Se algo tiver mudado, o guia ganha uma nota antes da tag, e o dono decide se
   cria outra conta para refazer o passo afetado.

## O roteiro do núcleo fixo (portão 3)

O mesmo do `release-0.7.0.md` (D-343), com o pacote `0.8.0-audit.<N>` do `develop` do corte, nunca o número real (D-153 e
D-174). Os blocos 0, 3, 4 e 6 valem como estão lá. Abaixo, só o que muda.

### 1. O quick start, colado na ordem do leitor

Como na `0.7.0`, no `net10.0` e no `net8.0` com Swashbuckle. O que muda: os blocos do README já usam só os nomes novos
(79.3). Uma sonda com o `UseNetApiFlowDashboard` no lugar do `MapNetApiFlowDashboard` não compila, e a mensagem do compilador
não cita o `[Obsolete]`, porque o membro não existe mais.

O `net8.0` continua na `0.8.0`, a não ser que ela saia em 10/05/2027 ou depois (ADR-0025).

### 2. As telas do painel e da demo

As sete telas do painel e as mesmas na demo construída, nos dois temas, a `1440x900` e a `390x844`, com a sonda do
`design-quality.md`. Desde a 77.5, o `visual-quality` prova o portão de contraste e texto pequeno contra a demo construída
(D-374). A matriz manual continua para o host vivo.

**Onde cada estado novo da `0.8.0` tem de aparecer.** A tabela fica para o fechamento da Fase 80, porque os estados vêm dela.
No mínimo:

| Estado | Tarefa | Onde conferir |
|---|---|---|
| A contagem de canceladas no cartão do Fluxo, e a forma I quando o storage não a informa | 80.7 | O host vivo e a demo |
| A explicação do trace lento, com a ressalva do tail sampling | 80.8 | A demo regravada, com 10 execuções ou mais por rota, e o host vivo |
| O painel com o cookie curto: a casca anônima e a troca do bearer | 80.6 | O host vivo, num app só com JWT, com a opção ligada e desligada |
| A trace que o cliente aborta, `Cancelled` em `Development` e 499 em `Production` | 77.7 e 77.8 | O host vivo |

### 3. `Host` e `Origin`, os cabeçalhos e o 404 em `Production`

Como na `0.7.0`. A matriz de autorização nova da 80.6 diz o que muda nas respostas. Com o cookie curto ligado, a casca do painel
responde sem autenticação (ADR-0031, condição 8), e a API do painel continua exigindo a política. Os dois sentidos vão para o
registro.

### 5. A comparação com a `0.7.1`

O job `real-package / comparison` do run do corte. Toda diferença está no `expected-differences.json`, com a frase dela no
`CHANGELOG.md`. A lista do corte é a que vale.

### 6. O board da Miro

Como na `0.7.0` (`board-miro.md`, D-328). A 79.1 e as superfícies da Fase 80 podem afetar o board. A Planejadora sincroniza
depois de cada merge que a PR marcar como afetado, e a auditoria confere no fechamento de cada fase e antes da tag.

## Os passos

### A. A `EXECUTORA-RELEASE`, na branch `release/0.8.0`

1. `git status` limpo em `develop`, `git pull --ff-only`, e a versão confirmada: `0.8.0`, minor. É pré-1.0, então a quebra da
   API pública vai numa minor, com o ADR-0029.
2. **O teste com o pacote real (D-176), antes de abrir a branch.** Pacote com `-p:Version=0.8.0-verify.<n>`, em
   `tests/manual-verification/`. O caminho do usuário (D-186): um `dotnet new webapi` novo, o README ao pé da letra no
   `net10.0` e no `net8.0`, e cada tela do painel e da demo num navegador.
3. `git switch -c release/0.8.0`. No `CHANGELOG.md`, `## [Unreleased]` vira `## [0.8.0] - <data da tag>`, e
   `## [Unreleased]` fica sem subseção.
4. `<Version>` em `Directory.Build.props` para `0.8.0`, e no mesmo commit o `"version"` de
   `src/NetApiFlow.Dashboard/ClientApp/src/assets/demo-fixtures/config.json`.
5. `dotnet pack NetApiFlow.slnx -c Release`: os 9 pacotes, `.nupkg` e `.snupkg`. Contar os 9.
6. **O que NÃO se mexe antes da tag.** `previous-published-version.txt` fica em `0.7.1`, e o `expected-differences.json` fica
   cheio, porque o `comparison` roda na tag e é `needs` da publicação (D-260). Os `PublicAPI.Unshipped.txt` ficam com as linhas
   da `0.8.0`, inclusive as `*REMOVED*` da 79.3, até o passo 20.
7. Parar. Push e `gh pr create --base main` só com a confirmação de quem pediu.

### B. A auditoria, a PR para a `main`

8. A PR roda os checks da `main`. **Pergunta para a auditoria:** a `main` já exige o `visual-quality`, como o `develop` desde a
   D-374? Merge em squash. **O merge só depois de o dono ver o conteúdo da PR e dar o ok** (D-363). Uma pergunta de status
   não é o ok.
9. **O `dependabot.yml` passa a valer.** A linha do `Microsoft.SourceLink.GitHub`, só a major (79.4, D-389), passa a valer com
   este merge. Conferir que a configuração foi aceita. Daí em diante, o comando da #642 deixa de ser o que segura a major, e a
   Planejadora tira a nota do `dependencies.md` que fala dele.

### C. A tag e o `release.yml`

10. **Antes da tag, duas conferências.** A coerência das docs com a `0.8.0` (D-363): o README nos dois idiomas, os READMEs
    dos pacotes, o `docs/architecture.md`, o guia do Datadog e o site, lidos contra a seção `[0.8.0]` do `CHANGELOG.md`. O aviso
    das variáveis OTLP por sinal (80.10) está nos dois READMEs. E o board da Miro, com o `git diff` do `docs/architecture.md`
    entre o subtítulo do board e o commit do release, e um print de cada idioma sem login.
11. Confirmação explícita do dono, e a tag `v0.8.0` no commit que a auditoria indicar. A tag dispara o `release.yml`.
12. Acompanhar o `release.yml`. Tudo até o push para o nuget.org não publica nada. Falha de fora do código se reexecuta.
13. Contar as linhas `Your package was pushed`: 3 por pacote, **27**.
14. Conferir o que foi publicado: os 9 pacotes em `0.8.0`, os 8 satélites pedindo `[0.8.0]` (D-231), o README e o ícone de
    cada página, os símbolos, e o `schema.sql` embutido nos dois pacotes de storage (80.3).
15. O pacote publicado num app novo, com o `nuget.config` limpo, no `net10.0` e no `net8.0`.
16. A limpeza do cache: nenhuma pasta `0.8.0-*` no cache global, e as pastas de sonda removidas.

### D. Depois da tag

17. **A página de Release,** no molde da `v0.7.0`: um parágrafo de abertura, a lista "If you update from 0.7, check these
    first:" e a seção `[0.8.0]` do `CHANGELOG.md`. O texto é escrito depois de a Fase 80 fechar, a partir das PRs, e passa
    pelo dono. Candidatos à lista, porque mudam o que a pessoa já usa: os três nomes removidos; o `sql` do OTLP, que sai na
    `0.9.0`; o `persistence.failures`, que muda de sentido na `0.9.0`; o `IncludePatterns` e o `ExcludePatterns` depreciados;
    o `enum` do MCP que recusa o `"1"`; o `detail` nas respostas de erro; a trace cancelada da Fase 77; e o `schema.sql` que
    passa a vir embutido no pacote.
18. **O site, no mesmo dia,** numa PR no `netapiflow-site` que a auditoria mergeia, como na `0.7.0`. Três coisas:
    - **O merge da PR da 80.11,** os prints do Datadog, que ficou aberta desde a 79.1 (D-393). Antes do merge, o link para
      `blob/main/docs/guides/datadog.md` responde, porque o guia já chegou à `main`.
    - A atualização do site para a `0.8.0`: os nomes removidos, se a 79.3 achou algum, e a demo refeita das fixtures da tag,
      com a explicação do trace lento (80.8).
    - O passo da Fase 76 verde contra a `0.8.0` recém-publicada.
    A ordem entre a PR da 80.11 e a da atualização é da auditoria. Se as duas mexerem na mesma seção, a segunda se rebasea.
19. O back-merge: PR de `main` para `develop`, com "Create a merge commit", nunca squash. O conflito no título do
    `CHANGELOG.md` fica com a versão da `main` (D-316).
20. **A PR de `chore/*` no `develop`,** depois da publicação, do back-merge e do passo 15: `previous-published-version.txt`
    para `0.8.0`, `expected-differences.json` para `[]`, e as linhas do `PublicAPI.Unshipped.txt` para o `Shipped`, pacote a
    pacote (D-265). Entre o corte e o back-merge, nenhuma PR que mexa no `CHANGELOG.md` entra no `develop` (D-315).
21. A Planejadora registra o release e abre a `0.9.0`, que remove o que a `0.8.0` depreciou.

## O que espera o dono

- **O ok da `main`** (D-363): ver o conteúdo da PR do passo 8 e dizer que pode entrar.
- **A tag:** a confirmação explícita, no passo 11.
- **O texto da página de Release:** a abertura e a lista "check these first", no passo 17.
- **A revogação da chave `netapiflow-guia`** no Datadog, depois do adendo ou no fim do trial (seção do guia, item 4).
- **Se o trial acabar antes do adendo:** criar outra conta ou soltar o guia só com traces (D-390).

**Perguntas escritas para o dono:**

1. A `0.8.0` vai ser divulgada? Se sim, onde e por quem. O dono disse que o plano não precisa se preocupar com data de
   divulgação (D-329), e os itens 1, 20 e 21 continuam com ele.
2. A tag sai com o dono presente, como na `0.7.0` (D-361), ou a auditoria pode criá-la com o ok dele dado antes?

## O que a Planejadora não conferiu

Este rascunho foi escrito do plano das Fases 79 e 80, do `versao-0.8.0.md`, do `release-0.7.0.md` e das decisões até a D-393,
no `develop` em `8116856`. A Planejadora não leu o `ci.yml`, a proteção da `main` nem o `release.yml` atuais. A lista do
`CHANGELOG.md` sai do plano, e só a parte da Fase 77, da 79.0 e da 79.2 foi conferida no arquivo, em `8116856`. A tabela dos estados novos do painel está incompleta de propósito, e fecha com a
Fase 80.
