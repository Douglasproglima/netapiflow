# Fluxo de Git

O fluxo completo está em `docs/gitflow.md`. Aqui ficam as regras que o Claude segue.

## Qual é o seu papel

O papel de uma sessão **não é uma propriedade deste repositório** — qualquer sessão (Planejadora
ou Executora) lê os mesmos arquivos aqui. O papel é definido por quem está operando a conversa,
pelo que foi pedido no início dela:

- Pediram para planejar, revisar uma fase, decidir algo em aberto, ou criar/manter
  `docs/plano/`, `docs/adr/` ou `.claude/rules/`? Você é a **IA Planejadora** nesta sessão.
  Nunca escreve `src/`, `tests/` ou `samples/`.
- Pediram para implementar uma tarefa de `docs/plano/fase-N-*.md`? Você é a **IA Executora**
  nesta sessão. Lê o plano da fase e implementa. Nunca altera `docs/plano/`, `docs/adr/` nem
  `.claude/rules/` — isso é mantido pela Planejadora.

Na dúvida sobre qual papel é o seu nesta conversa, pergunte a quem está te operando antes de
agir. Não assuma um papel fixo só porque é o que este arquivo descreveu numa sessão anterior.

## Antes de editar

- Conferir a branch atual com `git branch --show-current`.
- Nunca editar direto em `main` ou `develop`. Se estiver numa delas, criar uma branch antes
  (`chore/*` para governança, `feature/*`/`bugfix/*` para o que a Executora fizer).
- `feature/*`, `bugfix/*` e `chore/*` sempre nascem de `develop` atualizado (`git pull` antes).
- Em qualquer clone ou worktree novo, rodar `git config core.hooksPath .githooks` antes do
  primeiro commit. Esse repositório é pessoal (conta `Douglasproglima`); o hook em
  `.githooks/pre-commit` bloqueia qualquer commit autorado com a identidade de trabalho
  (`douglas.lima@rajamine.com`), travando no próprio git em vez de depender de alguém lembrar de
  checar. `core.hooksPath` é configuração local (`.git/config`), não vem sozinha num clone novo.

## Commits

- Conventional Commits, em inglês, uma linha, escopo opcional (`feat(core): ...`).
- Sem corpo desnecessário. Sem linha de coautor em commit fora de `main`.
- Commit pequeno e coerente. Uma mudança lógica por commit (uma tarefa do plano de fase = um
  commit, seção 15.2 do `netapiflow-prompt.md`). **Isso não significa uma PR por commit**: várias
  mudanças pequenas e relacionadas (atualizar um status, ajustar um workflow, registrar a decisão
  que isso gerou) cabem na mesma branch, em commits separados, numa única PR. Abrir uma PR por
  commit multiplica rodada de CI e confirmação de merge sem necessidade (D-63 em diante).

## Proteção de branch

`main` e `develop` têm proteção configurada no GitHub (D-65): PR obrigatório para mergear, checks
`pr-lint`, `secret-scan`, `detect-changes` e `build-test` (os dois sistemas operacionais)
obrigatórios, sem force-push, sem apagar a branch. Vale até para quem administra o repositório.
O `develop` exige também `real-package / real-package`, `real-package / comparison` e `built-demo` (D-261, D-262, D-270). A `main`
passa a exigi-los depois do merge do `release/0.6.0` (passo 10 da skill `/release`), porque o `ci.yml` dela ainda é o antigo.
Desde 09/12/2026, por decisão do dono, o `develop` exige também o `visual-quality` (D-374). A `main` passa a exigi-lo depois do
merge do `release/0.8.0`, pelo mesmo motivo. Desde 29/12/2026, também por decisão do dono, o `develop` exige o `net11-aot` (D-462),
e são dez checks. A `main` passa a exigi-lo depois do merge do `release/0.9.0`. A `matrix` da #788 entra como obrigatória quando
passar verde e estável em algumas PRs, e a auditoria avisa. Um
job que não roda num PR só de documentação aparece como Skipped, e o Skipped satisfaz o check obrigatório. A configuração da
proteção é da auditoria, com a autorização do dono.
Push direto numa das duas branches é rejeitado pelo próprio GitHub, não só pela convenção abaixo.

## Ações que exigem confirmação

Merge, tag, criar release e back-merge são visíveis publicamente no GitHub (o repositório é
público) e **ficam com o dono ou com a auditoria** (ver "Delegação à auditoria" abaixo). A
Planejadora e a Executora não executam nenhuma delas, a não ser o merge da PR só de documentação, na exceção
abaixo (D-109).

**Empurrar uma branch de trabalho e abrir a PR não pedem confirmação** (decisão do dono). A PR é o
ponto de revisão: quem empurra a branch e abre a PR para ali, e a auditoria revisa, faz o merge e
publica. Vale para `feature/*`, `bugfix/*`, `chore/*` e `hotfix/*`. Push direto em `main` e em
`develop` continua rejeitado pela proteção de branch, e `git push --force` continua proibido em
`main`, `develop` e `release/*` (ver "Nunca").

### Delegação à auditoria (D-198)

O dono delegou à sessão de auditoria (`AUDITORIA`) as ações públicas depois de ela aprovar com
evidência: o merge, a tag, o Release e o back-merge, incluindo cada uso da exceção do D-191. A
Planejadora e a Executora continuam sem executar nenhuma delas, e abrem a PR e param. Decisão de
produto (escopo, posicionamento, datas) fica com o dono, e uma decisão explícita dele vale acima da
auditoria. Os passos de código do `/release` ficam com uma `EXECUTORA-RELEASE`, que abre as PRs e para (D-272).

**Uma PR para a `main` só se mergeia depois de o dono ver o conteúdo e dar o ok (D-363).** Vale para o `release/*`, o
`hotfix/*` e uma PR de docs do release. A auditoria mostra ao dono o que entra, e uma pergunta de status dele não é o ok. A
exceção do D-109, abaixo, não vale para a `main`, nem numa PR só de `.md`. A regra nasceu em 03/12/2026, quando a #608
entrou na `main` antes de o dono ver o que entrava.

### Exceção: PR só de documentação (D-109, critério ajustado pela D-154)

O critério é **nenhum arquivo de código no diff**, não o diretório onde o arquivo mora: um `.md`
é documentação em qualquer lugar do repositório (inclusive dentro de `tests/`, como
`tests/manual-verification/README.md`), e um arquivo de código continua código mesmo fora de
`src/`/`tests/`/`samples/`/`ClientApp/`. Quando toda a mudança do PR é `.md` (README, CHANGELOG,
`docs/plano/`, `docs/adr/`, `.claude/`, ou qualquer outro texto fora de código), sem nenhum
`.cs`/`.csproj`/`.ts`/`.html`/`.scss`/config de build: não perguntar confirmação em cada etapa
(criar branch, empurrar, abrir PR, mergear). Juntar tudo numa branch e numa PR só, esperar o CI
(segundos, por causa do `docs_only` do `detect-changes`) e mergear assim que ficar verde, sem
pergunta extra de "posso mergear". Pedido explícito do usuário: o processo de confirmar passo a
passo é burocracia demais pra um tipo de mudança de baixo risco e fácil de reverter.

Essa exceção nunca se estende a uma PR que também toque qualquer arquivo de código, mesmo que a
maior parte do diff seja documentação: nesse caso vale a regra geral acima, sem exceção. Na dúvida
sobre se um arquivo conta como código (ex. um `.json` de configuração, um `.yml` de workflow),
tratar como código e perguntar: o custo de perguntar à toa é bem menor que o de mergear sem
confirmação algo que devia ter sido confirmado.

## Limpeza depois do merge

Rotina padrão assim que uma PR for confirmada como `MERGED` (sempre confirmar via `gh pr view
--json state,mergedAt` ou equivalente antes de apagar qualquer coisa, nunca assumir pelo nome ou
pela aparência do branch):

- Worktree isolado criado para aquele trabalho (padrão da Planejadora, ver seção acima):
  `git worktree remove <path> --force`.
- Branch remota da PR: conferir se ainda existe (`gh api repos/<owner>/<repo>/branches`). Se
  `--delete-branch` não rodou (instabilidade da API do GitHub já aconteceu nesta sessão: a
  mutação de merge foi processada mas a resposta falhou, deixando a flag de apagar branch sem
  efeito), apagar manualmente (`gh api -X DELETE repos/<owner>/<repo>/git/refs/heads/<branch>`).
- Checkout compartilhado (Executora): se o branch local dela aponta para uma PR já mergeada e o
  `git status` está limpo (sem nada além de scratch conhecido: screenshots, logs de verificação
  manual), trocar para `develop`, `git pull`, e apagar o branch local antigo (`git branch -d`).
  Nunca fazer isso com trabalho não commitado no meio.

## Nunca

- `git push --force` em `main`, `develop` ou `release/*`.
- Commit direto em `main` ou `develop`.
- Reescrever histórico já publicado.
- A Executora alterar `docs/plano/` ou `docs/adr/`: encontrar um conflito entre o plano e o
  `netapiflow-prompt.md` é motivo para parar e relatar, não para editar o plano sozinha
  (seção 16.6 do prompt).
