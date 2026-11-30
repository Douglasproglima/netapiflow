# O release da `0.7.0`: a checklist, passo a passo (rascunho)

**Estado em 30/11/2026: aprovada pela auditoria, com três acertos já feitos (D-337).** A Planejadora escreveu a checklist a
partir da régua do D-318 e do `versao-0.7.0.md`, e a auditoria a revisou. As Fases 73 a 76 ainda estão abertas, então os
portões 1, 2, 3 e 8 dependem delas.

Quem segue: a `AUDITORIA`, com a `EXECUTORA-RELEASE` nos passos de código (D-272). Esta página junta a skill `/release`
(`.claude/skills/release/SKILL.md`) com o que é específico da `0.7.0`, e o molde é o `release-0.6.0.md`. Em conflito, vale a
skill para o passo e esta página para o que a `0.7.0` muda. Nenhum passo público (push, PR, merge, tag, Release) sem a
confirmação de quem pediu.

## Antes de abrir a branch: os portões

| # | Portão | Quem confere |
|---|---|---|
| 1 | A fila de fases fechada: 72 (fechada, D-326), 73, 74, 75 e 76 (esta no repositório do site). Cada uma com a revisão da Planejadora no regime mínimo (`/revisar-fase`, D-272), o fechamento da auditoria com o pacote real, a linha em `decisoes.md` e a linha no `README.md` do plano | A auditoria fecha, e a Planejadora registra |
| 2 | **D-318, item 1.** As matrizes de autorização, de integrações e de `PathBase` e proxy, e o mapa de cobertura do CI, atualizadas pelo que entrou na `0.7.0`. Já medido pela auditoria, para não refazer: **integrações**, dois hosts no mesmo processo (pacote `0.7.0-audit.5`, 30/11/2026), em que o passo de autorização deixou de duplicar e o host com a opção desligada ficou limpo; **autorização**, o `/flow/mcp` em `Production` só com o MCP (`0.7.0-audit.6`, 30/11/2026), com `GET` 405, `POST` 404, `PUT` 405 e `DELETE` 405, igual à `0.6.0` e ao README (D-335); **`PathBase` com reexecução** (`0.7.0-audit.4`, 30/11/2026), sem regressão | A auditoria |
| 3 | **D-318, item 2, o núcleo fixo,** refeito inteiro com o pacote real do `develop` do corte, mudando ou não. Entram: o quick start no `net10.0` e no `net8.0`, colado na ordem; todas as telas do painel e da demo num navegador, nos dois temas e em 390 px, com os estados novos "Cancelado" (73.6) e, na demo, "Não executado" e "Cancelado" (75.3); `Host` e `Origin`, os cabeçalhos e o 404 em `Production`; o banco real com o filtro e o reinício, que desde a Fase 72 é o job `real-package` (D-326); a comparação com a `0.6.0`; e o board da Miro nos dois idiomas, aberto sem login, batendo com o `docs/architecture.md` (D-328) | A auditoria |
| 4 | **D-318, item 3, só se a API pública mudou.** Os nove `PublicAPI.Unshipped.txt` só com `#nullable enable` no corte. Em 30/11/2026, no `develop` `4d02f47`, estão assim. Se uma linha entrar, a auditoria decide se é mudança de API e se o inventário completo vira portão | A auditoria |
| 5 | A política de Trusted Publishing do nuget.org continua apontando para este repositório e para o `release.yml` (tarefa 7.7) | O dono, pelo relato da auditoria |
| 6 | O `develop` com os 8 checks verdes no head, e `git status` limpo | A `EXECUTORA-RELEASE` |
| 7 | O `[Unreleased]` do `CHANGELOG.md` lido contra o que entrou. `### Fixed` para os itens 52, 45, 47, 53 e 48 (já estão lá) e para os da 75 (60, 40 e 72). `### Changed` para o 51 e o 46, com a mudança do SSE e da contagem de erro por componente (D-332). `### Added` para o teclado (39). O item 44 não tem linha (D-333). Cada linha do `expected-differences.json` tem a frase dela no `CHANGELOG` (D-310 e D-315) | A auditoria |
| 8 | **O custo.** A medida em três pontos da D-331 registrada, com o par `0.6.0` contra `0826758`. O arquivo novo de `docs/benchmarks/` da 74.0, e a frase do custo do README sustentada por ele (D-334) | A auditoria |
| 9 | Advisories: nenhum previsto. Se um achado de segurança aparecer no ciclo, a severidade é do dono, e esta lista ganha o passo, como na `0.6.0` | A auditoria e o dono |

## Os passos

### A. A `EXECUTORA-RELEASE`, na branch `release/0.7.0` (passos 1 a 9 da skill)

1. `git status` limpo em `develop`, `git pull --ff-only`, e a versão confirmada: `0.7.0` (minor, pré-1.0, sem quebra de API,
   D-320).
2. **O teste com o pacote real (D-176), antes de abrir a branch.** Pacote empacotado de verdade com
   `-p:Version=0.7.0-verify.<n>` (nunca `0.7.0`, D-153 e D-174), em `tests/manual-verification/`: `AddNetApiFlow()` sem
   lambda, em `Development`, com storage real e uma requisição real. Mais o caminho do usuário (D-186): um `dotnet new webapi`
   novo, o README ao pé da letra no `net10.0` e no `net8.0`, e cada tela do painel e da demo num navegador de verdade.
3. `git switch -c release/0.7.0`. No `CHANGELOG.md`, a seção `## [Unreleased]` vira `## [0.7.0] - <data da tag>`, e
   `## [Unreleased]` fica sem subseção.
4. `<Version>` em `Directory.Build.props` para `0.7.0`, e no mesmo commit o `"version"` de
   `src/NetApiFlow.Dashboard/ClientApp/src/assets/demo-fixtures/config.json` (o `DemoFixtureVersionTests` deixa a PR vermelha
   se divergirem).
5. `dotnet pack NetApiFlow.slnx -c Release`: os 9 pacotes, `.nupkg` e `.snupkg`, com `0.7.0` no nome. Contar os 9. Ninguém
   restaura desses `.nupkg` (D-153).
6. **O que NÃO se mexe antes da tag.** `tests/real-package/previous-published-version.txt` fica em `0.6.0`, e
   `expected-differences.json` fica **cheio**, porque o `comparison` roda na tag e é `needs` da publicação (D-260). Não existe
   `CompatibilitySuppressions.xml` no repositório (conferido em `4d02f47`). Se um aparecer no ciclo, a PR que o trouxe diz por
   quê, e ele sai no passo 20.
7. Parar. Push e `gh pr create --base main` só com a confirmação explícita de quem pediu.

### B. A `AUDITORIA`, a PR para a `main`

8. A PR roda os checks. A `main` exige os 8 desde a `0.6.0` (D-261, D-262 e D-270). Se o teste instável conhecido falhar no
   `build-test` do windows (item 11 do roadmap), reexecuta-se o job. Merge em squash, com o título `0.7.0` ou em Conventional
   Commits (`pr-lint.yml`).
9. **O `dependabot.yml` passa a valer.** O Dependabot lê a `main`, então o `NetApiFlow*` no `ignore` (item 70, Fase 72) só vale
   depois deste merge. Conferir que a configuração foi aceita. A partir daqui, a nota do `dependencies.md` sobre fechar à mão
   a PR que suba o `NetApiFlow` do `Fase59DesempenhoVerification` deixa de ser necessária, e a Planejadora a tira.

### C. A tag e o `release.yml`

10. **Antes da tag, o board da Miro** (D-328, `.claude/rules/board-miro.md`): o `git diff` do `docs/architecture.md` entre o
    commit do subtítulo do board e o commit do release, sem mudança nos blocos Mermaid nem na seção "Components", e um print
    de cada idioma sem login. A 73.3 muda a sequência, e a Planejadora sincroniza o board depois do merge dela. Se o diff
    mostrar mudança depois do subtítulo, a tag espera a sincronização.
11. Confirmação explícita do dono, e a tag `v0.7.0` no commit do squash em `main`. A tag dispara o `release.yml`.
12. **Acompanhar o `release.yml`.** O que mudou desde a `v0.6.0`: o job `real-package`, que é `needs` da publicação, sobe
    PostgreSQL 16 e SQL Server 2022 como serviços (item 56, Fase 72), e a suíte roda também o
    `NetApiFlow.Npgsql8.IntegrationTests` (item 55), nos dois runtimes. **Onde falhar é seguro:** tudo até o push para o
    nuget.org não publica nada. Falha de fora do código (runner, rede, imagem do banco) se reexecuta. Falha no código, com a
    tag já pública, é decisão do dono e da auditoria.
13. Contar as linhas `Your package was pushed` no log: 3 por pacote, **27**.
14. **Conferir o que foi publicado,** no nuget.org: os 9 pacotes em `0.7.0`, o `.nuspec` de cada um dos 8 satélites com
    `version="[0.7.0]"` na dependência do núcleo (D-231), o README e o ícone de cada página, e os símbolos.
15. **O pacote publicado num app novo.** `dotnet new webapi`, `dotnet add package NetApiFlow --version 0.7.0` do nuget.org (com
    o `nuget.config` limpo), o quick start do README no `net10.0` e no `net8.0`, o painel aberto e uma requisição rastreada.

16. **A limpeza do cache** (`.claude/rules/temporary-files.md`). Os pacotes `-verify` e `-audit` saem do cache global e das
    pastas de sonda, pelo script de limpeza autorizado (`~/.claude/scripts/limpar-temporarios.ps1`). Depois, o cache global
    (`~/.nuget/packages/netapiflow*/`) conferido sem nenhuma pasta `0.7.0-*`. Na `0.6.0` o cache contaminado já deu falso
    verde (D-153).

### D. Depois da tag (a `AUDITORIA`, e a `EXECUTORA-RELEASE` no passo 20)

17. **A página de Release** (passo 11 da skill): `gh release create v0.7.0 --title v0.7.0 --notes-file <corpo>`. O corpo não é
    só a seção do `CHANGELOG.md`. Ele segue o molde da página da `v0.6.0`:
    - um parágrafo de abertura escrito, que diz em poucas frases o que a `0.7.0` muda;
    - **"If you update from 0.6.0, check these first:"**, com o que muda o dado que a pessoa já vê: o span `Cancelled` sai
      como `SpanCompleted` no stream; a contagem de erro por componente não conta mais o cancelamento pelo cliente; a
      requisição sem endpoint casado aparece ao vivo (item 51); a reexecução grava a rota da requisição original, e o
      `HttpStatus` gravado é o que o servidor envia (500, ou o código de uma `BadHttpRequestException`, como 413); o filtro por método nos
      storages com um método gravado em caixa mista; e o `EventName` e o `EventId` do aviso do `FallbackPolicy` do painel,
      que viraram `DashboardWouldBeChallenged` (#541);
    - depois, a seção `[0.7.0]` do `CHANGELOG.md`.
    **O texto de abertura passa pelo dono antes de publicar.** Sem advisory, a página sai logo depois do passo 16.
18. **O site, no mesmo dia,** numa PR no `netapiflow-site` que a auditoria mergeia. O passo da Fase 76 roda verde contra a `0.7.0`
    recém-publicada. O texto do custo muda se a Fase 74 mudou a frase do README (D-334). A demo do site é refeita das fixtures
    da tag, que a 75.3 mudou, como na Tarefa 62.4.
19. O back-merge: PR de `main` para `develop`, com **"Create a merge commit"**, nunca squash (passo 12 da skill). O conflito
    nas linhas do título do `CHANGELOG.md` se resolve ficando com a versão da `main` (D-316).
20. **A PR de `chore/*` no `develop`, só depois da publicação e do back-merge (D-260),** e só depois do passo 15, porque o
    nuget.org demora a indexar: `previous-published-version.txt` para `0.7.0` e `expected-differences.json` para `[]`. Nada
    a mover do `PublicAPI.Unshipped.txt` para o `Shipped` se ele seguir só com `#nullable enable` na tag (D-265), e nenhum
    `CompatibilitySuppressions.xml` a apagar.
    **Entre o corte do `release/0.7.0` e o back-merge, nenhuma PR que mexa no `CHANGELOG.md` entra no `develop`** (D-315).
21. A Planejadora registra o release (o README do plano e o `decisoes.md`), tira a nota do `dependencies.md` do passo 9 e abre a
    versão seguinte, a da API (grupo B, com o ADR-0029).

## O que a Planejadora não conferiu

O `release.yml` rodando com os serviços de banco, que só roda na tag. O workflow do site, que ainda não existe (Fase 76). A
política do Trusted Publishing. Os portões 1, 2, 3 e 8, que dependem de fases abertas.
