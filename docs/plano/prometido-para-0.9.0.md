# O que a `0.8.0` já prometeu para a `0.9.0` (levantamento, em rascunho)

**Estado (19/12/2026):** rascunho, pedido pela auditoria. Isto **não é o escopo da `0.9.0`**, que é decisão do dono. É só a lista
do que o código, o `CHANGELOG.md`, os READMEs e o guia do Datadog já dizem que muda na `0.9.0`. Quem lê a `0.8.0` publicada
vai cobrar exatamente isto.

## Como foi feito

No `develop` de 19/12/2026, com a Fase 80 em andamento:

- Todo `[Obsolete` em `src/`, fora do `ClientApp`: dois, os dois no núcleo.
- Todo "0.9.0" no `CHANGELOG.md`, no `README.md`, no `README.pt-BR.md`, em `docs/` e em `src/`.

A Fase 80 ainda pode acrescentar uma promessa. Esta lista se refaz no corte da `0.8.0`, no passo 21 do `release-0.8.0.md`,
quando a Planejadora abre a `0.9.0`.

## A lista

| # | Pacote | O que | Como está na `0.8.0` | O que a `0.9.0` faz | Tarefa e decisão | Onde está prometido |
|---|---|---|---|---|---|---|
| 1 | `NetApiFlow` | `NetApiFlowOptions.IncludePatterns` | `[Obsolete("Use IncludedPaths. It is removed in 0.9.0.")]`, com `EditorBrowsable(Never)`, e devolve a mesma lista que o `IncludedPaths` | Sai | 79.0 (#658), item 32, folha 78.0 | `NetApiFlowOptions.cs`, `### Deprecated` do `CHANGELOG.md` |
| 2 | `NetApiFlow` | `NetApiFlowOptions.ExcludePatterns` | O mesmo, com "Use ExcludedPaths." | Sai | 79.0 (#658), item 32, folha 78.0 | `NetApiFlowOptions.cs`, `### Deprecated` do `CHANGELOG.md` |
| 3 | `NetApiFlow` e `NetApiFlow.EntityFrameworkCore` | O atributo `sql` no export OTLP | O export manda o `sql` e o `db.query.text`, com o mesmo texto | O export deixa de mandar o `sql`. O `FlowSpan`, o REST, o SSE, o MCP e os storages continuam com o `sql` | 79.2 (#660), item 42, D-381 | `### Deprecated` do `CHANGELOG.md`, a seção OpenTelemetry dos dois READMEs e o guia do Datadog |
| 4 | `NetApiFlow` | O contador `netapiflow.persistence.failures` | Conta as falhas de gravação e também as traces que a fila de persistência cheia descartou | Conta só as falhas de gravação. A fila cheia fica só no `netapiflow.persistence.dropped` | 79.1 (#666), itens 33 e 34, D-384 | `### Deprecated` do `CHANGELOG.md` e a seção das métricas dos dois READMEs |

Só as linhas 1 e 2 são `[Obsolete]`. As linhas 3 e 4 são mudanças de comportamento que o compilador não avisa, e quem usa
só descobre pelo `CHANGELOG.md` ou pelo painel de observabilidade.

## O que muda junto, se a `0.9.0` cumprir a lista

- **O teste dos `[Obsolete]`.** O `ObsoleteMessageTests` (guarda `77-4-obsolete-names-replacement-and-version`) usa
  `ShouldNotBeEmpty()`. Sem as linhas 1 e 2, o `src` fica sem nenhum `[Obsolete]`, e o teste falha. O plano da `0.9.0` diz a
  ordem, ou troca o `ShouldNotBeEmpty()` por um teste do regex sobre um texto fixo com as quatro formas que a 77.4 provou, com a
  linha do `guards.json` mudando no mesmo commit (D-266, `fase-79-nomes-e-depreciacoes.md`).
- **A API pública.** As linhas 1 e 2 viram `*REMOVED*` no `PublicAPI.Unshipped.txt` do núcleo. A validação de pacote contra a
  `0.8.0` publicada pede supressões, como as da 79.3, que saem depois da publicação (D-402).
- **A comparação com a `0.8.0`.** As linhas 3 e 4 mudam o que o `real-package / comparison` vê, se algum cenário olhar o export
  ou o contador. A diferença entra no `expected-differences.json`, com a frase dela no `CHANGELOG.md`.
- **A linha 3 tem uma nota da folha.** A cópia das tags não pode renomear uma tag `sql` que o próprio usuário gravou
  (`fase-79-nomes-e-depreciacoes.md`, Tarefa 79.2, passo 4).
- **Os textos que dizem "0.9.0".** As frases dos dois READMEs e do guia do Datadog que dizem "em 0.9.0" passam ao presente, na
  mesma PR da mudança.
- **As chaves de configuração documentadas não mudam.** O `NetApiFlow:IncludePaths` e o `NetApiFlow:ExcludePaths` são as chaves
  que o `NetApiFlowOptionsSetup` lê hoje (#658), e quem as usa não é afetado. Não conferi se uma chave com o nome antigo
  (`NetApiFlow:IncludePatterns`) chega hoje à propriedade antiga pelo `Bind` da seção. O plano da `0.9.0` confere, porque, se
  chegar, tirar a propriedade faz essa chave parar de valer em silêncio.

## O que não está prometido

- O item 58, que saiu da `0.8.0` (ADR-0030). Não há promessa de data para ele.
- O critério da `1.0`. A `0.9.0` não é candidata a ela, e o critério é do dono (ADR-0029, `versao-0.8.0.md`, pergunta 5).
- O `net8.0`. Ele continua alvo enquanto a regra do ADR-0025 valer, e a major do SourceLink fica de fora até ele sair
  (`dependencies.md`, D-389).
