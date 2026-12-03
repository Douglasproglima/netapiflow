# Fase 75: o painel, o teclado e a demo (D-320, grupo D da `0.7.0`)

**Estado (02/12/2026):** entregue e fechada (D-358). A auditoria fechou a fase com o CI do `develop` em `bb4034d`, o
board da Miro conferido e as telas da fase vistas PR a PR na demo construída. As PRs de código: #586 (72), #588 (39 e 60), #589 e #595 (40), #590 (49 e o passo cancelado), #593 e #596 (81).
A fase abriu com o fechamento da Fase 74 (D-354). A D-334 acrescentou o estado "cancelado", que a Tarefa 73.6 criou, à passada do
teclado e à demo. A D-351 conferiu o plano contra o código do `develop` em `a5f2a44` e trouxe as decisões da auditoria
sobre os itens 60, 40, 72 e 49. A D-355 pôs o item 81 na fase, a Tarefa 75.4, por decisão do dono, e a D-356 acrescentou a escolha de
outra referência.

A Fase 68 fez só o essencial do teclado: foco visível, a gaveta como diálogo e o foco que caía no `body`. Esta fase faz o
resto, mais três ajustes do painel e um buraco da demo pública: ela não tem nenhuma execução que pule um passo, então o nó
"Não executado", a função central da visão de fluxo, nunca aparece nela.

A `0.7.0` **não quebra a API pública** (D-320). Esta fase mexe no `ClientApp`, no sample e nas fixtures da demo, e não
acrescenta nem remove linha do `PublicAPI`.

## Os achados e o que a Planejadora conferiu

| # | Item do roadmap | Conferi |
|---|---|---|
| 39 | O resto do teclado: setas no `radiogroup`, link de pular para o conteúdo, `Esc` no painel da etapa, região `live` | Li a Fase 68 (o que ela fez e o que deixou) e a D-236. No código (D-351): sete `radiogroup` feitos de `button role="radio"`, e nenhum trata as setas; nenhum link de pular; o `Esc` não faz nada no painel da etapa, que fica na coluna da página, e o "Voltar ao resumo" não devolve o foco ao nó; um único `aria-live`, o do chip de conexão; a #575 não anuncia o passo cancelado. Não testei o teclado |
| 60 | Levar o foco do teclado ao título da tela nova em toda troca de rota. Hoje, abrir um trace por um link (uma linha do Histórico, "Ver todas") troca a rota e o foco volta ao topo, como numa carga completa | Achado da Executora na Fase 68 (D-288). Quem usa o teclado passa por toda a barra de cima a cada navegação. No código (D-351): nenhum controle de foco na navegação; o título é o `h1` compartilhado da barra de cima, e não um título de cada tela; o Histórico reescreve a URL a cada filtro (`router.navigate` com `replaceUrl`); o "Ver todas" leva ao `/history`, e não a um trace |
| 40 | O painel mostrar o erro de schema ausente (hoje só o log diz) | Li o item (D-236). No código (D-351): o verificador do schema loga o erro e segue, a API REST não trata o erro do storage, e cada consulta sai 500; o `/config` não diz nada do storage, e o painel mostra só "Falha ao carregar" |
| 72 | A tela Arquitetura escreve "1 execuções nesta janela": o plural em português para o número 1 | Achado da auditoria na `0.6.0` (D-315). No código (D-351): erram com 1, nos dois idiomas, o `architecture.totalExecutions` e o `history.results.count` |
| 49 | A demo gravada não tem nenhuma execução que pule um passo: nas 20 traces com blueprint anterior, o blueprint tem os mesmos passos da trace. Pede um endpoint de retorno antecipado no sample, gravado na regeneração das fixtures | Auditoria de 21/11/2026 (D-252). **Mexe em código do sample**, por isso não coube na regeneração do release. Nas fixtures (D-351): 26 traces, todas `Success`, 20 com blueprint, nenhuma pula passo e nenhum span sai `Cancelled` |
| 81 | O painel não diz qual execução serviu de referência para os passos "Não executado". Se ela pegou o cache e pulou o banco, a etapa some do grafo sem explicação. Veio de um comentário de um usuário no LinkedIn, e o dono pôs na `0.7.0` (D-355) | No código do `develop` em `767cf7a`: o fluxo pede o `GET /blueprint` com o `before` da trace e guarda só os passos da resposta (`flow-page.component.ts`, perto da linha 274, `blueprint?.spans`). A resposta já é a trace inteira (`TraceDetailDto`), com o id e o início. A demo responde o `api/blueprint` com um arquivo de trace das próprias fixtures (`manifest.json`). O replay e a trace importada não pedem referência, e a requisição sem endpoint casado também não. Para a escolha de outra referência (D-356), o `GET /traces` já filtra por `status=Success`, `method` e `route`, e o `GET /traces/{traceId}` abre a escolhida (`contratos.md`) |

O item 62 (a corrida do formulário do Runner) **não entra**: não foi reproduzido em 100 tentativas. Volta só se alguém o
reproduzir com um backend real (D-320).

## Ponto de parada

- **Cor, tipografia e espaçamento vêm de `docs/brand/tokens.md`** (ADR-0009, `design-quality.md`). Se um valor que a
  correção precisa não existir lá, a Executora **para** e a Planejadora o escreve. Valor inventado para calar o detector é
  proibido (D-76).
- O detector (`npx impeccable detect`) bloqueia só `low-contrast` e `undersized-ui-text`. Se uma correção fizer uma das duas
  aparecer, para e relata.
- **Item 49:** o endpoint novo do sample muda a demo pública, e a demo do site (`netapiflow-site`) só é refeita no release,
  da tag (como na 62.4). A Executora **não** mexe no repositório do site. O passo cancelado não pede `Flow.Step`: um serviço
  registrado com `AddFlowTracked` marca o cancelamento sozinho (`FlowInterceptorProxy`, D-351). Se o endpoint exigir outra
  forma de marcar que o sample ainda não usa, para e relata.
- **Item 40:** se a resposta 503 precisar de um tipo ou membro público novo, a Executora para e relata.
- O foco nunca pode ser roubado: se mover o foco ao título atrapalhar quem navega por link com o teclado, ou colidir com a
  gaveta da Fase 68, para e relata.

## Tarefa 75.0: reproduzir e medir, antes de corrigir

Em navegador de verdade, só com o teclado, nos dois temas, no desktop e no `390x844`, no painel e na demo estática:

1. **39.** Hoje, para cada um dos quatro pontos: o que o `Tab` e as setas fazem no `radiogroup`, se existe o link de pular,
   o que o `Esc` faz no painel da etapa, e se a mudança de estado (uma trace nova, um erro, um passo cancelado) chega a um
   leitor de tela. O estado "cancelado" do grafo e da cascata (73.6) entra na passada (D-334).
2. **60.** Onde o foco está depois de cada troca de rota: de uma linha do Histórico para o trace, o "Ver todas" (que leva
   ao `/history`), os links entre as seis telas do menu lateral, o `/diff`, e a mudança de um filtro do Histórico.
3. **40.** Um host com `AutoCreateSchema = false` e sem o schema: o que o painel mostra e o que só o log diz.
4. **72.** Todo contador do painel que usa plural, nos dois idiomas, inclusive os que mostram passos cancelados depois da
   73.6 (D-334): a lista dos que erram com 0 e com 1.
5. **49.** Em `tests/` e nas fixtures da demo: quantas traces, quantas com blueprint anterior, e que nenhuma pula um passo.

## Tarefa 75.1: o teclado (itens 39 e 60)

- **Setas no `radiogroup`:** as setas movem a seleção, `Tab` entra e sai do grupo, no padrão WAI-ARIA do `radiogroup`.
- **Link de pular:** o primeiro elemento focável da página leva ao conteúdo principal, visível só no foco.
- **`Esc` no painel da etapa:** fecha o painel e devolve o foco ao nó que o abriu, como a gaveta da Fase 68. A gaveta tem o
  próprio `Esc`, preso ao `document`, que confere `defaultPrevented`: com a gaveta aberta, o `Esc` é dela.
- **Região `live`:** o que muda sem ação do usuário (uma trace nova, um erro, um passo cancelado, "Aguardando") é
  anunciado, sem repetir a cada evento do stream. Um teste prova que a região não anuncia a cada tick.
- **Foco na troca de rota (item 60, D-351):** o foco vai ao `h1` compartilhado da barra de cima, com `tabindex="-1"`, só
  quando o **caminho** muda. Quando só a query muda (os filtros do Histórico, o `?trace=`), o foco fica onde está. Abrir um
  trace do Histórico para o `/flow` muda o caminho e conta. Na primeira carga da página, o foco não se move, porque o
  navegador já está no começo. Um teste prova que filtrar o Histórico não tira o foco do filtro.
- **A limpeza no caminho:** quem tocar o `node-state-presentation.ts` e o `flow-graph-viewbox.ts` tira os comentários que
  ainda falam em "six states" (a legenda tem sete desde a #575).

## Tarefa 75.2: o painel e o plural (itens 40 e 72)

- **40 (D-351).** A API REST traduz, em cada consulta, o erro de tabela inexistente do storage (PostgreSQL `42P01`, SQL
  Server `208`) para 503 com `application/problem+json`, um `type` estável e o texto que aponta o `schema.sql`. Nada fica
  guardado no store: quando o schema existir, a resposta volta a ser 200 sozinha, mesmo que o usuário rode o `schema.sql`
  depois da partida. O painel não referencia o Npgsql nem o SqlClient, então o código do banco se reconhece no storage, e
  o núcleo já dá `InternalsVisibleTo` ao painel e aos dois storages. O MCP não tem esse `InternalsVisibleTo` hoje, e a PR
  diz como ele reconhece o erro.
  - Os consumidores: o painel mostra o texto, nos dois idiomas; o MCP devolve um erro claro, com a mesma frase, em vez de
    um 500 genérico; a demo não muda.
  - Um cenário no `comparison`, se der: na `0.6.0` a consulta dá 500, e agora dá 503.
  - Muda o `contratos.md`, com uma resposta nova da REST, e não o `PublicAPI`. A Planejadora escreve o contrato depois do
    merge, conferido com o squash, como fez com a #567.
- **72 (D-351).** Os dois contadores que erram com 1, nos dois idiomas: o `architecture.totalExecutions` ("{count}
  execuções nesta janela") e o `history.results.count` ("{n} resultados"). Ficam como estão o `history.compare.count`
  ("1/2 selecionadas", uma fração) e os rótulos de KPI ("Executadas", "Não executadas"). O `history.filter.activeCount`,
  que nenhum template usa, sai na tarefa que tocar o arquivo. Teste de componente com 0, 1 e 2.

## Tarefa 75.3: a demo que pula um passo (item 49) e o passo cancelado (D-334)

1. Um endpoint de retorno antecipado no sample (por exemplo, "cliente não encontrado" antes de chamar o repositório), de
   modo que o blueprint tenha um passo que a trace não executa. **O gerador** (`scripts/generate-demo-fixtures.mjs`) chama
   toda rota `GET` do OpenAPI com `id=1` e para com erro fora de 2xx. Então o endpoint responde 2xx com `id=1` e pula o passo
   por outro valor, que entra na lista explícita de cenários do gerador, como o `/api/orders/999` (D-351).
2. **Um endpoint irmão, em que o cliente aborta a requisição durante um passo** (D-334), para a demo gravar um passo
   cancelado pelo cliente com o estado da 73.6. Sem ele, o estado "cancelado" nunca aparece na demo nem na passada da
   auditoria por todas as telas. O gerador aborta com `AbortController`, no padrão do `scripts/compare-with-published.mjs`,
   e o `fetch` dele não tem timeout hoje: a rota não pode travar a varredura do OpenAPI. O serviço registrado com
   `AddFlowTracked` marca o cancelamento sem `Flow.Step` (o `OrderService.GetSlowlyAsync` serve de base). Se o gerador não
   conseguir abortar uma requisição, a Executora para e relata.
   **O que a demo mostra (D-351):** o roteiro das fixtures roda o sample em `Development`, e ali a trace do passo cancelado
   sai `Success` com 499, pelo item 80 do roadmap (D-346). A demo grava assim, porque é a verdade do produto em
   `Development`. Ela mostra o estado do passo, não o conserto do item 80, e o relatório e o texto da demo dizem isso numa
   frase, citando o item 80.
3. As fixtures da demo regeneradas pelos dois endpoints. A visão de fluxo da demo mostra o nó "Não executado" e o nó
   "Cancelado".
4. O roteiro de verificação das fixtures atualizado, e a prova no navegador (captura de tela) nos dois temas.
5. **Os consumidores.** A demo construída diz o novo número de traces (D-251). O site usa as mesmas fixtures e é refeito na
   regeneração do release.
6. A demo publicada só muda no release (a Tarefa 62.4 refaz a demo da tag). A Executora diz isso no relatório.

## Tarefa 75.4: a referência do "Não executado" (item 81, D-355)

Exceção do dono ao congelamento (D-355 e D-356). Pode sair em duas PRs, a referência visível e a escolha. Vem depois da
75.3, porque é ela que põe na demo uma execução que pula um passo,
e sem isso a demo não tem "Não executado" para mostrar a referência.

1. **Reproduzir antes:** uma trace com um passo "Não executado" no fluxo, e o painel não diz qual execução serviu de
   referência. Um teste do componente que procura o id da referência falha antes da mudança.
2. **O que muda, só no painel:** o fluxo guarda, além dos passos, o id e o início da execução de referência, que a
   resposta do `GET /blueprint` já traz. Quando o grafo tem pelo menos um passo "Não executado" que veio da referência,
   o fluxo diz qual execução foi, com o horário e um link que abre essa trace no fluxo. Sem referência, como na primeira
   execução de uma rota, nada aparece. A Executora confere no `graph-builder` de onde vem cada "Não executado" e diz no
   corpo da PR.
3. **O lugar e o texto** seguem o `docs/design/*/guide.md`, nos dois idiomas do painel. O link é um `<a>` de verdade,
   que o teclado da 75.1 alcança. A Executora propõe o lugar no corpo da PR, com a captura nos dois temas e em 390.
4. **Escolher outra referência** (D-356, decisão do dono):
   - Junto da referência, uma ação para trocá-la. Ela lista as execuções bem-sucedidas da mesma rota e do mesmo método,
     as mais recentes primeiro, pelo `GET /traces` com `status=Success`, `method` e `route`. A trace que o fluxo desenha
     não entra na lista. A lista e a ação são alcançáveis pelo teclado, como manda a 75.1.
   - Escolhida uma, o fluxo pede a trace pelo `GET /traces/{traceId}` e desenha o "Não executado" contra os passos dela.
   - A escolha fica na URL do fluxo, num parâmetro próprio, para sobreviver ao recarregar e ir junto num link. Sem o
     parâmetro, vale a referência de hoje, a do `GET /blueprint` com o `before`. Uma ação volta a ela.
   - O texto deixa claro quando a referência é uma escolha, e não a padrão. Uma escolhida pode ser posterior à trace.
   - **O erro ao abrir a escolhida (D-357).** Só o `404` diz que ela não existe mais, porque a retenção a apagou: o fluxo
     avisa, tira o parâmetro e volta à referência padrão. Qualquer outro erro (um `503` do schema, um `500`, uma falha de
     rede, um `401` ou um `403`) mantém o parâmetro na URL, para um recarregar tentar de novo, mostra "Não foi possível
     carregar a execução escolhida" e desenha com a referência padrão enquanto isso.
   - **A referência inválida (D-357).** O parâmetro vem da URL, e um link antigo ou uma edição à mão podem trazer qualquer
     trace. Se o método ou a rota da escolhida forem outros, se o status dela não for `Success`, ou se ela for a própria
     trace, o fluxo mostra um aviso próprio, tira o parâmetro e volta à padrão. A conferência usa os campos que o
     `GET /traces/{traceId}` já devolve.
   - **Os avisos não somem sozinhos (D-357).** O aviso que o fluxo liga ao tirar o parâmetro fica na tela depois que a URL
     muda, até a pessoa escolher outra referência ou trocar de trace. Tirar o parâmetro não pode desligá-lo: foi o defeito
     que a auditoria achou na #596.
   - **A escolha pertence à trace (D-357).** Trocar de trace tira o `reference=`, e o link da referência abre a execução
     sem ele.
   - Cada regra acima tem um teste visto falhando antes e a linha no `guards.json`. Onde a URL importa, o teste usa o
     roteador de verdade, e não um `ActivatedRoute` fixo com o `navigate` simulado.
   - Só execução bem-sucedida entra na lista, porque a referência padrão é um sucesso, e uma execução com erro marcaria
     como "Não executado" tudo o que ela não chegou a fazer.
5. **Os consumidores.** O contrato REST não muda. A demo construída mostra a referência no "Não executado" que a 75.3
   gravou, e o link abre a trace dela (D-251). O README ganha uma frase perto da legenda do "Not executed"
   (`README.md`, perto da linha 398), nos dois idiomas, que diz também como escolher outra. O MCP não muda. A demo
   precisa, para a rota com o "Não executado" da 75.3, da lista de sucessos e da trace escolhida, gravadas na
   regeneração das fixtures, e o `demo-fixture-coverage` acusa a que faltar. O site é refeito das fixtures no release.
6. **Ponto de parada:** se a referência ou a escolha não couberem sem mudar o `TraceDetailDto`, uma rota ou um parâmetro
   da API REST, a Executora para e relata.

## Fora de escopo

- O item 62 (a corrida do formulário do Runner), até alguém reproduzir.
- Qualquer redesenho, tela nova ou texto de marketing.
- O repositório do site.
- O grupo B (a API pública).

## Critério que vale para a fase inteira

- `npm run lint`, `npm run format:check`, `npm run test:ci` e `npm run build` limpos no `ClientApp`, e `dotnet build`,
  `dotnet test` e `dotnet format` nos dois TFMs (o sample muda).
- Cada ponto do teclado **visto falhando antes**, com captura de tela, e passando depois, nos dois temas. O roteiro de
  Playwright, só com o teclado, fica em `tests/manual-verification/` como o da Fase 68.
- O detector nas telas afetadas, nos dois temas e no desktop e no `390x844`, com a **contagem de avisos antes e depois**
  (`design-quality.md`). Zero `low-contrast` e zero `undersized-ui-text`.
- Cada correção com a linha no `tests/regression-guards/guards.json`.
- `CHANGELOG.md`, em inglês: `### Fixed` para o 60, o 40 e o 72, `### Added` para o resto do teclado (item 39) e para a referência do "Não executado" (item 81).

## Versionamento e fluxo

- `0.7.0`. Branch `feature/75-painel-teclado-e-demo` a partir de `develop` atualizado, depois da Fase 74 fechada. Pode sair
  em PRs separadas (o teclado, o painel, a demo). Commits pequenos, em inglês, uma linha, sem linha de coautor. Abrir a PR e
  parar.
- A auditoria fecha a fase com o pacote real, todas as telas nos dois temas e em 390, e o núcleo fixo do D-318.

## Relatório final

O roteiro do teclado antes e depois, nos dois temas. A contagem de avisos do detector. A captura da demo com o nó "Não
executado" e o nó "Cancelado". A lista de contadores com o plural que a 75.0 achou. A resposta 503 com o PostgreSQL e com o
SQL Server, e o painel e o MCP com o schema ausente. A captura do fluxo com a referência do "Não executado", no painel e na demo, e com outra referência escolhida.
