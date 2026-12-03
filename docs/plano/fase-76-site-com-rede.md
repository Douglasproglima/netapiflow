# Fase 76: o site com uma rede (D-320, grupo F da `0.7.0`)

**Estado (30/11/2026): entregue e auditada** (D-338). A `netapiflow-site#3` (squash `1306c3c`) foi auditada e mergeada pela
auditoria. O workflow `quick-start` do site monta um projeto novo por página e por TFM (português e inglês, `net10.0` e
`net8.0`), instala os pacotes sem versão, como o leitor, cola o código na ordem e compila. As actions estão fixadas por SHA, e
a auditoria conferiu pela API que batem com as tags `v7.0.1` e `v6.1.0`. As permissões são só de leitura, sem segredo, e o
script recusa uma linha de pacote com versão. A sonda com o nome obsoleto `UseNetApiFlowDashboard` deu vermelho só na página
em inglês, nos dois TFMs (run `46526650557`), e o verde veio com a sonda desfeita (run `46526819770`). Na `main`, o primeiro
run do `push` passou (run `46527314392`).
**Fica de fora:** o agendamento semanal (segunda, 06:17 UTC) só roda a partir da `main` e ainda não rodou, e o check não é
obrigatório, porque a `main` do site não tem proteção. O passo compila e não sobe o app.

Corria **em paralelo** às Fases 72 a 75 e não esperava nenhuma delas: o trabalho é no repositório do site
(`netapiflow-site`), que é outro (D-320).

O quick start do site já quebrou uma vez (Fase 62) e foi refeito à mão na `0.6.0` (Tarefa 62.4, `netapiflow-site#2`).
Nada o confere sozinho: o README do repositório principal tem um job que o cola e compila num app novo (Fase 70), e o
site não tem nenhum. Esta fase dá ao site o mesmo.

## O achado e o que a Planejadora conferiu

| # | Item do roadmap | Conferi |
|---|---|---|
| 50 | O quick start do site (repositório `netapiflow-site`) não tem rede nenhuma, e já quebrou antes. Dar ao site um passo que cola e compila o quick start dele num app novo, como o job do pacote real da Fase 70 faz com o README | Li o item e a D-319. A prova da 62.4 foi à mão, pela Executora, em `net10.0` e `net8.0`. **Não li o repositório do site** |

## O que a divulgação deixa de fora

Os itens 1 (divulgar o `NetApiFlow.Testing` como coisa separada), 20 (a seção "Why not OpenTelemetry?") e 21 (o
`NetApiFlow.Testing` como porta de entrada) **não estão nesta fase**. Até 30/11/2026, o plano dizia que eles esperavam o
dono decidir canal e data da divulgação. O dono respondeu que o NetApiFlow já foi divulgado no LinkedIn, que a `0.7.0` não
foi divulgada porque nem está pronta, e que o plano não precisa se preocupar com data de divulgação (D-329). Os três
continuam fora porque o escopo da `0.7.0` está congelado, e só entram se o dono decidir.

## Ponto de parada

- O repositório do site tem o padrão próprio de branch e de commit. A Executora o segue, **empurra a branch, abre a PR e
  para**. A auditoria audita, faz o merge e publica (D-198).
- A prova do passo vem do **pacote do nuget.org**, nunca de uma referência de projeto nem de um feed local.
- Se o passo precisar de um segredo, de uma permissão nova do repositório ou de uma ação de terceiro sem versão fixa, a
  Executora para e relata.

## Tarefa 76.0: ver como o quick start do site está escrito hoje

As duas páginas (inglês e português): onde mora o bloco do quick start, em que formato (HTML, Markdown, um componente), e a
nota do `net8.0`. A Executora diz se dá para **extrair** o código do bloco sem ele estar duplicado em outro lugar. Se o
código estiver só na página, o passo lê a página.

O que a Planejadora viu em 30/11/2026, sem clonar (D-334):

- O site é HTML e CSS estático, publicado pelo GitHub Pages no modo legacy (Jekyll), da `main`, na raiz. Não tem nenhum
  workflow nem proteção na `main`: o passo é o primeiro workflow do repositório.
- O código está só na página, em blocos `pre` com ids estáveis nas duas páginas (`index.html` e `en/index.html`):
  `quick-start-packages`, `quick-start-program` e `quick-start-net8`, com spans de realce. O passo tira as tags e desfaz as
  entidades.
- **A página não declara versão.** Os blocos são `dotnet add package NetApiFlow` e `dotnet add package NetApiFlow.Dashboard`,
  sem `--version`.
- **O bloco do `net8.0` não é um `Program.cs` inteiro.** A página manda manter o que o modelo gerou, deixar `AddOpenApi` e
  `MapOpenApi` de fora e trocar o `AddNetApiFlow` pela linha com `OpenApiDocumentPath`. A 76.0 diz como o passo monta esse
  `Program.cs` do jeito que o leitor monta. É o trecho com mais chance de dar errado.

## Tarefa 76.1: o passo que cola e compila

1. Um workflow no repositório do site que, para cada idioma, **extrai o código do quick start da página**, cria um
   `dotnet new webapi` novo, instala os pacotes do **nuget.org** como o leitor instala, sem versão, e imprime a versão que
   o restore resolveu (D-334), cola os blocos
   **na ordem em que o leitor os cola** (a lição da #409) e compila.
2. `net10.0` e `net8.0`. A nota do `net8.0` da página é o que o passo segue para esse TFM.
3. Roda em toda PR do site, **e em agenda** (uma vez por semana): o nuget.org pode publicar uma versão que quebre o quick start
   sem nenhuma PR do site.
4. O passo falha com uma mensagem que diz qual idioma, qual TFM e o erro do compilador.
5. **Provado vermelho:** uma sonda com o quick start quebrado de propósito (um nome antigo, como
   `UseNetApiFlowDashboard`) deixa o passo vermelho, e depois verde com o texto certo.
6. **As ferramentas.** `actions/checkout` e `actions/setup-dotnet` fixados por SHA, os SDKs 8 e 10, sem segredo. O script de
   extração fica em `.github/`, porque o Jekyll não publica pasta que começa com ponto: em qualquer outro lugar ele vira
   página pública. A validação roda no Actions do site. Durante a janela de medição da auditoria, a Executora não compila
   nada nesta máquina.

## Fora de escopo

- Redesenho, textos novos de marketing, novas páginas, e a divulgação (itens 1, 20 e 21).
- A demo do site (refeita da tag no release, como na 62.4).
- Qualquer mudança no repositório `netapiflow`.

## Critério que vale para a fase inteira

- O passo roda sozinho nas duas páginas, nos dois TFMs, com o pacote do nuget.org.
- O vermelho da sonda e o verde visto no CI.
- `grep -rn "—"` sem ocorrência nos textos em português e nos READMEs do site (o critério da Fase 62).

## Versionamento e fluxo

- Repositório `netapiflow-site`, branch e commits no padrão dele. A Executora empurra a branch, abre a PR e para. A
  auditoria audita, faz o merge e publica.

## Relatório final

Onde o código do quick start mora e como o passo o extrai. A saída do passo verde e do vermelho da sonda, nos dois TFMs. A
agenda escolhida.
