# Onde encontrar o quê

- Identidade do produto, stack, comandos: `CLAUDE.md`.
- Fonte única de verdade do produto (objetivo, não objetivos, arquitetura completa):
  `netapiflow-prompt.md` (fora deste repositório, ver `docs/plano/README.md`).
- Plano mestre, estado de cada fase: `docs/plano/README.md`.
- Tarefas de uma fase específica, com critério de pronto: `docs/plano/fase-N-*.md`.
- Contratos (API pública do núcleo, evento SSE, API REST): `docs/plano/contratos.md`. Não
  implementar divergindo deles sem avisar a Planejadora.
- Decisões travadas, com justificativa: `docs/plano/decisoes.md`.
- Riscos técnicos e como cada um é provado por teste: `docs/plano/riscos.md`.
- Decisão estrutural que vale para o projeto todo: `docs/adr/` (prefixo `ADR-`). Não contradizer
  ADR aceito sem escrever um ADR novo que o substitua. Todo ADR aceito ganha uma Discussion
  correspondente no GitHub (categoria "Architecture Decisions"), criada na mesma PR, como rastro
  público e espaço de comentário da comunidade (D-62, migrado de Issue para Discussion pela
  D-110).
- Regra que vale para todo código, sempre: `.claude/rules/`.

## Papéis

- **IA Planejadora**: escreve `docs/plano/`, `docs/adr/`, `.claude/rules/` e `.claude/skills/`. Nunca escreve
  `src/`, `tests/` ou `samples/`. Revisa cada fase entregue (`/revisar-fase <N>`) antes de liberar a próxima, no
  **regime mínimo** (D-272): confere os critérios "Pronto quando" do plano, o contrato, a linha do `guards.json`, a tabela de
  consumidores e o README e o CHANGELOG contra o corpo da PR e os logs do CI, sem reler o diff e sem rodar nada, e diz o que não
  verificou. A leitura de código e as sondas contra o pacote publicado são da auditoria.
- **IA Executora**: lê `docs/plano/fase-N-*.md` e implementa. Não altera `docs/plano/` nem
  `docs/adr/`. Decisão nova que valha além da tarefa corrente é relatada à Planejadora, que
  decide se vira ADR. A Executora não cria ADR sozinha.
- **EXECUTORA-RELEASE** (D-272): uma sessão de Executora só para o release. Faz os passos de código do `/release` (a versão, o
  CHANGELOG e, depois da publicação, a lista de diferenças esperadas, o `previous-published-version.txt` e os
  `PublicAPI.*.txt`), abre as PRs e para. Os merges, a tag, o Release, os advisories e os checks da `main` são da auditoria, e a
  Planejadora só mantém a skill e registra.

## Fases

- A Executora só avança de fase quando todos os critérios de aceite da fase atual passarem
  (seção 13 do prompt). Não pular fase nem critério.
- Ao fim de cada fase, a Executora entrega um resumo: o que foi feito, como verificar (comandos
  exatos), o que ficou pendente (seção 16.7 do prompt).
- Conflito entre um `docs/plano/fase-N-*.md` e o `netapiflow-prompt.md`: **o prompt prevalece**.
  Parar e relatar, não improvisar (seção 16.6 do prompt).

## Pendências

Risco marcado como `Planejado` (não `Mitigado`) em `docs/plano/riscos.md` não bloqueia a fase,
a menos que o próprio arquivo de fase diga o contrário. Mas a tarefa que prova a mitigação
precisa estar na fase indicada na coluna "Fase" daquele risco. Se chegar lá sem a prova, é
critério de aceite não cumprido.

## Quando um achado de auditoria vira hotfix, não roadmap

Inspeção de código e leitura de documentação não têm fim: sempre dá pra olhar mais fundo e achar
mais uma coisa. Rodada de auditoria externa atrás de rodada de auditoria externa, cada uma achando
algo que a anterior não via, prova isso na prática (D-141).

Critério travado: só vira hotfix um achado com **falha reproduzida de verdade**. Uma exceção real,
um comando que qualquer um roda e vê quebrar, um cenário real que falha, não uma leitura de código
ou de changelog que sugere que algo pode dar errado. O exemplo que fixou a régua foi o
`MissingMethodException` do `NetApiFlow.MediatR` contra `MediatR` 12.5+ (D-140): reproduzido do
zero contra o pacote publicado de verdade, não aceito só pelo relato da auditoria.

Achado sem essa reprodução, por mais correto que pareça, vira item de `docs/plano/roadmap-valor.md`
e espera o ciclo normal de fase. Não é questão de gravidade: um achado teórico grave ainda é
roadmap.

**Reproduzir é condição necessária para hotfix, não suficiente (D-205).** Hotfix só para uma de duas
coisas: regressão nova, um comportamento que funcionava na versão anterior e quebrou; ou falha de
severidade alta, que é perda de dado, exposição grave ou **derrubar a API de produção do usuário** (D-235). Defeito antigo, mesmo reproduzido contra o
pacote publicado, vai na próxima minor. O motivo é que, desde a `0.4.0`, cada versão foi conferida
só pelo próprio diff, e cada furo antigo achado depois virou hotfix. O resto dos critérios do
hotfix (PATCH, sem mudança de API pública) continua valendo para os dois casos.

## A `0.6.0` só sai depois da auditoria de base (D-205)

A `AUDITORIA` fecha, antes da `0.6.0`, uma auditoria de base do sistema inteiro, feita por
inventário e não por diff: o README frase a frase num app novo, o mapa de cobertura do CI, a matriz
de autorização, a matriz de integrações, todas as telas e a demo. `PathBase` e proxy reverso entram
no inventário. O inventário e o fechamento são da auditoria, e a Planejadora não fecha nenhum item no
lugar dela.

## A auditoria de base nas minors seguintes (D-318)

A regra vale de forma reduzida, e a decisão é da `AUDITORIA`. Atualizar as matrizes pelo que mudou não
basta: os furos da `0.6.0` estavam em partes que nenhuma PR do ciclo tocou, e só uma passada pelo
sistema achou. Para cada minor:

1. As matrizes de autorização, de integrações, de `PathBase` e proxy e o mapa de cobertura do CI,
   atualizadas pelo que mudou.
2. Um núcleo fixo, refeito inteiro com o pacote real antes de cada release, mudando ou não: o quick start
   no `net10.0` e no `net8.0` colado na ordem; todas as telas do painel e da demo num navegador, nos dois
   temas e em 390 px; `Host` e `Origin`, os cabeçalhos e o 404 em `Production`; um banco real
   (PostgreSQL e SQL Server) com o filtro e o reinício; e a comparação com a versão publicada. Desde a Fase 72, o banco
   real é o job `real-package`, que roda os dois bancos no build novo e na versão publicada, só em `net10.0` e no ubuntu
   (D-326). Desde 30/11/2026, o núcleo fixo inclui o board da Miro: ele bate com os diagramas do
   `docs/architecture.md` da versão, nos dois idiomas, aberto sem login. A auditoria confere também no fechamento de cada
   fase (`board-miro.md`, D-328). Desde 03/12/2026, entra também a coerência das docs com a versão (D-363): o README nos
   dois idiomas, os READMEs dos pacotes, o `docs/architecture.md`, o relatório de `docs/benchmarks/` da versão e o site,
   lidos contra a seção da versão no `CHANGELOG.md`, frase a frase nos trechos sobre o que mudou, antes do merge na
   `main`. A receita está no passo 9 da skill `/release`. Desde 29/12/2026, por decisão do dono, entram mais três testes:
   a convivência (o mesmo app com e sem o NetApiFlow responde igual), as linhas esquecidas (cada registro ou mapeamento que
   falta dá uma mensagem clara, ou não quebra nada) e a atualização com dados (o banco da versão publicada, aberto pela nova,
   sem perda). O jeito de fazer a passada, e quando o release pode ser proposto, estão no `auditoria.md`.
3. O inventário completo, o README frase a frase e o mapa inteiro, antes da `1.0` e sempre que uma minor
   mudar a API pública. Uma linha nova ou removida no `PublicAPI.Shipped.txt` ou no `PublicAPI.Unshipped.txt`
   já conta como mudança, e quem decide é a auditoria.

Se o dono quiser outra régua, ele decide.

## Quando um item do roadmap pode entrar num loop autônomo da Executora

A Executora nunca cria ADR nem escreve `docs/plano/`/`docs/adr/` sozinha (ver acima). Um item do
roadmap que ainda depende de uma decisão de arquitetura, de produto, ou de uma fase ainda não
desenhada não pode entrar num loop sem supervisão: ou a Executora trava perguntando pro vazio, ou
decide sozinha algo que devia passar pela Planejadora. Antes de liberar qualquer lote do roadmap
para rodar sem supervisão, a Planejadora separa o que é mecânico (fase já escrita, sem decisão em
aberto, precedente já estabelecido) do que exige decisão primeiro, e só o primeiro grupo vai para o
loop (D-142).

## Citar `roadmap-valor.md` dentro de `decisoes.md`

`decisoes.md` é append-only; `roadmap-valor.md` é vivo, a Planejadora reordena e renumera a
tabela sempre que um item é entregue ou a prioridade muda. Uma entrada de `decisoes.md` que cita
só "item N do roadmap" aponta pra uma posição que pode já ter mudado quando alguém ler a decisão
meses depois, e aí a referência leva pro item errado sem avisar.

Toda entrada nova de `decisoes.md` que citar um item do `roadmap-valor.md` cita o número junto
com um trecho curto do próprio texto do item (ex. "item 18 do roadmap, renomear `NetApiFlow`
por causa do CA1724"), não só o número sozinho. O trecho sobrevive à renumeração, o número não.
Entradas antigas que só têm o número (várias existem, de antes desta regra) não precisam de
correção retroativa.
