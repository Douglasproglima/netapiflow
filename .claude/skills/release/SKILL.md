---
name: release
description: Calcula a próxima versão SemVer, abre release/<versao> a partir de develop, prepara o CHANGELOG e o PR para main. Use quando o grupo de fases planejado estiver pronto para publicar no nuget.org.
argument-hint: "[major|minor|patch]"
---

Para a `0.6.0`, a checklist passo a passo, com os portões e a conferência do `release.yml`, está em `docs/plano/release-0.6.0.md`. Para a `0.7.0`, em `docs/plano/release-0.7.0.md` (D-337). Para a `0.8.0`, em `docs/plano/release-0.8.0.md`, aprovada pela auditoria (D-394, D-395). Para a `0.9.0`, em `docs/plano/release-0.9.0.md`.

Prepare a release: $ARGUMENTS (padrão: `minor`, a menos que haja breaking change na API pública
listada em `docs/plano/contratos.md` desde a última release, caso em que é `major`, mas
`MAJOR` fica em `0` até a `1.0.0`, seção 12 do `netapiflow-prompt.md`, então antes da v1.0.0 uma
"major" vira incremento de `MINOR`).

**Quem faz o quê (D-272).** Uma `EXECUTORA-RELEASE` faz os passos de código (1 a 9, e o 13 e o 14 depois da publicação), abre as PRs e
para. A `AUDITORIA` faz os merges, a tag, o Release, o back-merge, os advisories e os checks obrigatórios da `main` (passos
10 a 12). A Planejadora mantém esta skill e registra. Os passos 7 e 13 mexem em `Directory.Build.props`, em `tests/real-package/` e
em `src/*/PublicAPI.*.txt`, que a Planejadora não escreve.

0. **Para a `0.6.0`:** confirme com a `AUDITORIA` que a auditoria de base está fechada
   (`.claude/rules/planning.md`, D-205). Sem esse fechamento, pare e relate. A Tarefa 62.4 (o site conferido contra os pacotes `0.6.0` e atualizado no mesmo dia) é **depois da publicação**: confirme só que ela está pronta para o dia.
   **Para as minors seguintes (D-318):** confirme com a `AUDITORIA` as matrizes atualizadas, o núcleo fixo refeito com o pacote real e, se a minor mudou a API pública (uma linha nova ou removida no `PublicAPI.Shipped.txt` ou no `PublicAPI.Unshipped.txt` já conta) ou é a `1.0`, o inventário completo (`.claude/rules/planning.md`).
1. Rode `git status` em `develop`. Working tree precisa estar limpo.
2. Leia `CHANGELOG.md`, seção `[Unreleased]`, e `docs/plano/README.md` para confirmar quais fases
   foram concluídas desde a última tag (`git tag --sort=-v:refname | head -1`).
3. Calcule a versão SemVer seguinte (`docs/gitflow.md`, seção "Versionamento"). Confirme com quem
   pediu antes de prosseguir se houver ambiguidade entre `minor` e `patch`.
4. **Teste obrigatório com o pacote real em `tests/manual-verification/`, antes de abrir a branch (D-176).** Pacote
   empacotado de verdade (nunca `ProjectReference`), com `-p:Version=<próxima>-verify.<n>`
   (`.claude/rules/packaging.md`, D-174; nunca `-p:VersionSuffix=verify`, que não funciona neste
   repositório). Rodar `AddNetApiFlow()` **sem nenhuma lambda**, em `Development`, com storage
   real configurado (Postgres ou SQL Server via Testcontainers/instância local), fazendo pelo
   menos uma requisição real. Foi o teste com o pacote real, não a suíte automatizada, que achou
   tanto o `MissingMethodException` do `MediatR` (D-140) quanto o bug de opção ligada só por
   configuração (D-175): os dois passavam limpo em `dotnet test NetApiFlow.slnx`, que roda contra
   `ProjectReference`/`InMemoryTraceStore`, não contra o pacote publicado com a configuração mais
   simples que um usuário real usaria. Achado real aqui vira achado antes do release, não depois.
   A receita pronta está em `tests/manual-verification/README.md`, na seção "Options set only in
   configuration" (app `OptionsFromConfigVerification`). Rodar os comandos de lá com um
   `-verify.<n>` novo, nos dois alvos e nos dois modos, sem reescrever nada.
   **E o caminho do usuário (D-186).** Criar um app novo com `dotnet new webapi` e seguir o README ao
   pé da letra, sem completar nada de cabeça. Conferir o documento OpenAPI do app: nenhuma rota do
   NetApiFlow nele. Usar cada tela do dashboard e da demo num navegador de verdade (Playwright), não só
   conferir status HTTP: a auditoria que achou sete problemas (D-185) passou pelas rodadas anteriores
   porque elas conferiam só diffs, CI e status.
5. Crie a branch:
   ```bash
   git switch develop
   git pull --ff-only
   git switch -c release/<versao>
   ```
6. Atualize `CHANGELOG.md`: mova o conteúdo de `[Unreleased]` para `[<versao>] - <data>`, deixe
   `[Unreleased]` vazio para a próxima rodada.
7. Atualize `<Version>` em `Directory.Build.props` para `<versao>`. Não é automático: sem este
   passo, `dotnet pack` continua gerando os pacotes com a versão anterior (achado real na
   primeira vez que esta skill rodou até o fim, v0.2.0). No mesmo commit, atualize `"version"` em
   `src/NetApiFlow.Dashboard/ClientApp/src/assets/demo-fixtures/config.json` para o mesmo número:
   o diálogo Sobre da demo pública lê esse valor, e o teste `DemoFixtureVersionTests` deixa o PR
   vermelho se os dois divergirem.
8. Confira que todos os pacotes NuGet compilam e empacotam na versão nova. O total é o número de
   projetos de `src/` com `PackageId` (hoje 9: `NetApiFlow`, `NetApiFlow.Dashboard`,
   `NetApiFlow.EntityFrameworkCore`, `NetApiFlow.MediatR`, `NetApiFlow.Mcp`,
   `NetApiFlow.OpenTelemetry`, `NetApiFlow.Storage.PostgreSql`, `NetApiFlow.Storage.SqlServer`,
   `NetApiFlow.Testing`): `dotnet pack NetApiFlow.slnx -c Release`, conferindo o número de versão
   no nome de cada `.nupkg`/`.snupkg` gerado. Pacote novo em `src/` entra nessa conta e na
   conferência do passo 10.
9. Pare aqui e peça confirmação explícita antes de `git push` e `gh pr create --base main`. Push,
   PR e tag são ações públicas (ver `.claude/rules/git-workflow.md`).
   **Com a PR aberta, antes do merge: a coerência das docs com a versão (D-363).** A `AUDITORIA` lê, contra a seção
   `[<versao>]` do `CHANGELOG.md`, o `README.md`, o `README.pt-BR.md`, o `README.md` de cada pacote de `src/`, o
   `docs/architecture.md`, o relatório de `docs/benchmarks/` da versão, se houver, e o site. Para cada linha do
   `CHANGELOG`, procura as frases que falam daquele comportamento e as lê uma a uma, inclusive as escritas antes da versão
   que a mudança deixou falsas. Na `0.7.0`, "never drawn with steps of a later execution" caiu com a escolha da
   referência, e nenhuma PR do ciclo tocou nessa frase. Confere também quatro coisas: que uma frase geral vale para cada
   integração que ela cobre (na `0.7.0`, o passo cancelado pelo cliente virava `Cancelled` com o Npgsql e ficava `Error`
   com o SqlClient direto); que cada número bate com o arquivo de `docs/benchmarks/`; que cada exemplo bate com o texto em
   volta; e que nenhum texto público cita código interno do plano, como `D-`, fase ou item do roadmap. A
   `EXECUTORA-RELEASE` corrige na própria `release/<versao>`, antes do merge. O README de um pacote vai dentro do
   `.nupkg` e só muda com uma versão nova, então um erro nele fica no nuget.org até o próximo release. O site muda depois
   da publicação, no repositório dele, e a conferência lista o que ele corrige no dia. O que é produto, e não frase, vai
   para o roadmap. Na `0.7.0`, a conferência veio depois do merge, e a correção entrou numa PR `release/0.7.0-docs` para a
   `main`, com a tag no squash dela. Se acontecer de novo, o caminho é o mesmo.
   **O merge em `main` só depois de o dono ver o conteúdo da PR e dar o ok (D-363).** Uma pergunta de status não é o ok,
   e a exceção do D-109 não vale para a `main` (`.claude/rules/git-workflow.md`).
10. Depois do merge em `main` (squash): **só na `0.6.0`, a `AUDITORIA` torna `real-package / real-package`, `real-package /
    comparison` e `built-demo` checks obrigatórios na `main`** (D-261, D-262, D-270). Os três já são obrigatórios no `develop`. A
    `main` ficou de fora até aqui de propósito: o `ci.yml` dela ainda é o antigo, sem os jobs, e um `hotfix/*` nasce da `main` e
    nunca produziria os checks, então torná-los obrigatórios antes travaria qualquer `0.5.x`. **Só na `0.8.0`, a `AUDITORIA` torna
    `visual-quality` check obrigatório na `main`** (D-374), pelo mesmo motivo: ele já é obrigatório no `develop` desde 09/12/2026, e
    o `ci.yml` da `main` só ganha o job com o release. A configuração é da auditoria, com a autorização do dono. **Antes da tag, a `AUDITORIA` confere o board da Miro
    (D-328, `.claude/rules/board-miro.md`):** o `git diff` do `docs/architecture.md` entre o commit do subtítulo do board e o
    commit do release, sem mudança nos blocos Mermaid nem na seção "Components", e um print de cada idioma num navegador sem
    login, com os nós e as setas comparados com o Mermaid. Se falhar, a tag espera a Planejadora sincronizar o board. Depois disso,
    criar a tag `v<versao>` (**só com confirmação explícita**),
    que dispara `release.yml` (Trusted Publishing, sem API key guardada). Confirme antes de criar
    a tag que a política de Trusted Publishing já foi configurada no nuget.org (tarefa 7.7 em
    `docs/plano/fase-7-documentacao.md`); se for a primeira release, esse passo manual precisa ter
    sido feito antes. Depois que o `release.yml` terminar, conte as linhas `Your package was
    pushed` no log: são três por pacote (`.nupkg` e `.snupkg` no nuget.org, mais o espelho no
    GitHub Packages), ou seja, 3 vezes o total do passo 8 (hoje 27). Menos que isso quer dizer que
    algum pacote não subiu.
11. `release.yml` só publica pacote, nunca cria a página de Release no GitHub. Sem este passo, a
    tag existe e o nuget.org recebe o pacote, mas `gh release list` continua mostrando a versão
    anterior como "Latest" (achado real, v0.2.0 e v0.3.0 ficaram sem Release por duas rodadas
    seguidas). Criar com `gh release create v<versao> --title v<versao> --notes-file <corpo>`,
    corpo sendo a seção `[<versao>]` que acabou de sair de `CHANGELOG.md`. Se a versão tem advisory, **publique os advisories antes** e crie a página depois, para o corpo já ter os números como link (D-316).
12. Depois da tag: merge de `main` de volta em `develop`. `main` e `develop` têm proteção de
    branch (push direto é rejeitado pelo próprio GitHub), então isso sempre é PR, nunca
    fast-forward direto. Mergear com "Create a merge commit" (nunca squash), senão a PR perde o
    vínculo de ancestralidade que o merge deveria estabelecer. O back-merge conflita nas linhas do título do `CHANGELOG.md` (`[Unreleased]` e `[<versao>]`): resolva ficando com a versão da `main` (D-316).
13. **Depois da publicação e do back-merge, nunca antes da tag (D-260),** num PR de `chore/*` no `develop`: apontar
    `tests/real-package/previous-published-version.txt` para a versão nova e esvaziar `tests/real-package/expected-differences.json`
    (`[]`). A tag publica com a lista cheia, porque o job `comparison` roda na tag e faz parte do `needs` da publicação: esvaziar
    antes travaria o release. Esvaziar logo depois é o que impede o primeiro CI do ciclo seguinte de cair, porque a regra "linha que
    não aparece mais falha" acusaria cada linha velha.
    **Na mesma PR, a API pública (D-265):** mover para `PublicAPI.Shipped.txt`, em cada pacote, as linhas que estavam em
    `PublicAPI.Unshipped.txt` **na tag** (`git show v<versao>:src/<Pacote>/PublicAPI.Unshipped.txt`), deixando no `Unshipped` só o
    que entrou no `develop` depois do corte. Uma linha `*REMOVED*` tira a linha dela do `Shipped` e some. O registro de guardas
    não tem passo no release.
    **No mesmo PR, apagar todo `CompatibilitySuppressions.xml` do repositório (D-278, D-402).** Na `0.6.0` era só o de
    `src/NetApiFlow.Mcp/`, e na `0.8.0` são os três da remoção dos nomes antigos (o núcleo, o painel e o MCP). Com a baseline
    na versão que acabou de sair, a supressão é desnecessária, e o `pack` falha com "Supressões
    desnecessárias encontradas", que é erro e não aviso (medido pela auditoria). A baseline do `pack` lê o `previous-published-version.txt`, então a troca da versão e
    a exclusão da supressão vão **na mesma PR**: uma sem a outra quebra o `pack`.
14. **No mesmo dia da publicação, a demo do site (repositório `netapiflow-site`).** O roteiro é o do README de lá, "Atualizar a
    demo". A demo é construída a partir da tag, e o script a confere antes de copiar a pasta. No Git Bash do Windows, os dois
    comandos levam `MSYS_NO_PATHCONV=1`, porque um argumento que começa com `/` vira um caminho do Windows:

    ```bash
    cd src/NetApiFlow.Dashboard/ClientApp
    npm ci
    MSYS_NO_PATHCONV=1 npx ng build --configuration demo --base-href /netapiflow-site/demo/
    cd -
    MSYS_NO_PATHCONV=1 node scripts/verify-built-demo.mjs \
      --directory src/NetApiFlow.Dashboard/ClientApp/dist/demo/browser --base-path /netapiflow-site/demo/
    ```

    Todas as traces e todas as telas têm de passar. Se o script parar dizendo que o `base href` é outro, como
    `C:/Program Files/Git/netapiflow-site/demo/`, faltou o `MSYS_NO_PATHCONV=1` no build: construa de novo. O script não confere
    o redirecionamento do `404.html`, que é do site. Depois do Pages no ar, abra um link direto, como `/netapiflow-site/demo/history`.

Nunca criar a tag nem publicar sem confirmação explícita de quem pediu, mesmo que os passos
anteriores já tenham sido aprovados.
