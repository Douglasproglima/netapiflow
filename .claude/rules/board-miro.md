# O board da Miro: cópia de leitura do `docs/architecture.md` (D-328)

O board [uXjVEIPM8uk=](https://miro.com/app/board/uXjVEIPM8uk=/) desenha a arquitetura do NetApiFlow em inglês e em português,
para quem prefere ver a ler Mermaid. Está aberto por link, só para ver. A fonte é o `docs/architecture.md`: quando os dois
divergem, vale o arquivo, e o board é que se acerta.

## O que tem nele

Quatro quadros, desenhados com formas nativas da Miro. Em inglês, no alto: "1. Request path" e "2. One request, step by step".
Em português, embaixo: "1. Caminho da requisição" e "2. Uma requisição, passo a passo". O primeiro de cada idioma é o
fluxograma do `docs/architecture.md`, e o segundo é o diagrama de sequência. O subtítulo de cada idioma cita o commit do
`develop` que o board reflete.

| Diagrama | Inglês: quadro e contêiner | Português: quadro e contêiner |
|---|---|---|
| Fluxograma | `3458764691995565875`, `3458764692008406918` | `3458764691997263480`, `3458764692008406921` |
| Sequência | `3458764691995565876`, `3458764692008699662` | `3458764691997263481`, `3458764692008936589` |

## Quando o board muda

Quando uma PR marca **afetado** na linha "O board da Miro" da seção "Consumidores do contrato"
(`contratos-e-consumidores.md`). Nesse caso, o `docs/architecture.md` muda na mesma PR que muda o código, porque ele é a fonte.

Depois do merge, a auditoria avisa no recado de merge, e a Planejadora sincroniza o board, com o squash do `develop` no
subtítulo. Não é a auditoria quem desenha, porque ela confere o board no fechamento de cada fase e antes do release, e quem
desenha não pode ser quem confere. Também não é a Executora, que já passou à tarefa seguinte e trabalha num worktree.

O prazo: o board está em dia antes de a auditoria fechar cada fase e antes do release.

## Como mexer

Receita medida pela sessão que desenhou o board, em 30/11/2026.

1. **A conta certa.** O MCP da Miro já esteve ligado em outra conta. Antes de escrever, rodar `user_who_am_i` e conferir que
   é a conta pessoal do dono, dona do board. Se não for, parar e avisar o dono.
2. **Formas nativas, nunca o widget Mermaid da Miro.** O widget usa caixas de largura fixa e quebra palavras no meio. Carregar
   `canvas_get_canvas_composer_skill` e depois `canvas_load_format_skill` (`diagramming`, com `flowchart` ou `uml_sequence`,
   renderer `native`).
3. **Mudar no lugar.** O patch mantém os atributos que ficam de fora. Apagar só com o dono, porque `data-deleted="true"` é
   definitivo.
4. **As linhas de vida da sequência ficam como filhas diretas do quadro**, fora do contêiner de diagrama. Uma linha vertical
   (`data-type="divider"`) dentro do contêiner aparece deitada na tela, embora a leitura devolva `x1` igual a `x2`, e a Miro
   ignora `data-rotation` nela.
5. **Inglês e português sempre juntos**, no mesmo layout. O português segue o `writing-style.md`.
6. **O subtítulo cita o commit.** Cada idioma passa a citar o squash do `develop` que o board reflete, e os links para o
   código no subtítulo da sequência apontam para esse mesmo commit.
7. **A prova é um print, não a leitura.** A leitura do SVG não prova o desenho. A prova é um print de cada idioma num navegador
   sem login, pelo Playwright, numa janela anônima (`browser.newContext()`). O navegador normal do Playwright está logado na conta
   da Miro, com a edição aberta: um print dele não prova que o board é público, e um clique muda o board. O endereço `https://miro.com/app/board/uXjVEIPM8uk=/?moveToWidget=<id do quadro>` abre direto no
   quadro, com os ids da tabela de cima. A página leva uns 20 segundos para desenhar, e o título passa de "Miro" a "NetApiFlow - Miro"
   quando o board carrega. Na Miro, a roda do mouse dá zoom, e arrastar o fundo move a tela. O Playwright grava em
   `.playwright-mcp/`, que é pasta compartilhada: apagar só os próprios arquivos, pelo nome.
8. **Não mexer no compartilhamento.** Se o board voltar a ficar privado, o dono resolve em "Compartilhar". O link de "Copiar
   link de convite do time" exige conta e nunca vai para a documentação.
9. **Temporários saem** como manda o `temporary-files.md`.

## A conferência da auditoria (núcleo fixo do D-318)

No fechamento de cada fase e antes da tag, a auditoria confere duas coisas:

- O `git diff` do `docs/architecture.md` entre o commit do subtítulo e o commit do fechamento ou do release não tem mudança nos
  blocos Mermaid nem na seção "Components".
- Um print de cada idioma, num navegador sem login, com os nós e as setas comparados com o Mermaid.

Se uma das duas falhar, a fase não fecha e o release para, até a Planejadora sincronizar o board.
