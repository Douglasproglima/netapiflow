# Fase 84: o painel (D-430, quarta fase da `0.9.0`)

**Estado (28/12/2026):** rascunho parcial. A auditoria leu e aprovou as duas tarefas, com três acréscimos já feitos. O texto só fecha com
as respostas do dono que faltam.
Começa depois da Fase 82.

| Tarefa | Item | O que faz | Classe (D-142) |
|---|---|---|---|
| 84.0 | 98 | Os botões de limpar as traces e de marcar um deploy | Mecânica, com um ponto de parada |
| 84.1 | 100 | A demo mostra uma requisição que falhou | Mecânica. É sempre a última da fase |

O que este plano diz do código vem de leitura do `develop` em `eaf35b6`, sem rodar.

## Tarefa 84.0: os dois botões (item 98)

As rotas existem desde a `0.1.0`: `DELETE /flow/api/traces` e `POST /flow/api/deploys`. O `ApiService` do painel já tem as duas chamadas, e nenhuma
tela as usa. Os dois botões ficam no **Histórico**, que é onde as traces e os marcos aparecem.

### Quem vê os botões

- **Só quem pode escrever.** Os dois aparecem quando o `GET /config` responde `writeAllowed: true`.
- **Na dúvida, somem.** O painel tem uma configuração de reserva para quando o `GET /config` falha, e ela diz `writeAllowed: true`. Com botão na
  tela, isso passa a oferecer o que talvez não possa. A reserva passa a dizer `false`, e um campo ausente vale o mesmo.
- **Na demo, não aparecem, e o `writeAllowed` não resolve isso.** As fixtures copiam a resposta de um host real, então o `config.json` da demo diz
  `writeAllowed: true`, e elas não se editam à mão. A condição inclui o `environment.isDemoMode`.
- **Por que isso importa:** o interceptador da demo procura a gravação pela rota e não olha o método. Um `DELETE api/traces` voltaria 200 com a lista
  gravada. O visitante leria que apagou tudo, e nada teria acontecido.
- **Esconder não é a proteção.** Quem protege é o servidor, com o 403 de hoje. Se a permissão mudar com a tela aberta, o clique mostra a recusa.

### Limpar as traces

1. O botão abre uma confirmação. Nada é apagado antes dela.
2. **O texto diz o tamanho do estrago:** apaga todas as traces, para todo mundo que usa este painel, também as do banco, e não dá para desfazer.
   **Vale para as tabelas inteiras.** Se outra aplicação, ou outra instância desta, grava nas mesmas tabelas, as traces dela também somem. A
   confirmação e o README dizem isso.
3. **Diz que os filtros não valem.** O Histórico tem filtros, e quem filtrou uma rota pode achar que vai apagar só ela.
4. **Diz que os marcos de deploy ficam.** A rota não os apaga.
5. O foco começa em "Cancelar". O Esc e o clique fora cancelam.
6. Durante o pedido, o botão de confirmar fica desabilitado. Dois cliques não geram dois pedidos.
7. Depois, a lista fica vazia e volta para a primeira página, e o resultado é anunciado para leitor de tela.

**A medir e relatar:** o que acontece com uma requisição em andamento durante a limpeza. A rota também esvazia as traces em memória. Pela leitura,
essa requisição some do painel e não é gravada. Medir também a trace que terminou e ainda está na fila de gravação: ela pode aparecer logo
depois da limpeza. O que a medição mostrar entra no texto da confirmação.

**Fora:** apagar só o que está filtrado, e avisar as outras abas abertas. Elas mostram a lista antiga até recarregar.

### Marcar um deploy

1. O botão abre um diálogo com um campo, o nome do deploy, como `v1.4.2`. Vazio ou só com espaços, não envia.
2. **O texto diz que a hora é a de agora, a do servidor.** Não dá para marcar um deploy antigo.
3. **Diz que o marco não se edita nem se apaga,** como hoje.
4. O Enter envia. Dois envios seguidos não criam dois marcos.
5. Depois, uma mensagem confirma o nome e a hora, porque **o marco nem sempre aparece na tela.** O Histórico só mostra marcos quando a lista tem
   traces e está ordenada pela data. Quando ele puder aparecer, a lista se atualiza.

### Os erros, nos dois diálogos

O diálogo fica aberto e mostra a mensagem, sem perder o que foi digitado:

- **403:** há dois motivos possíveis. O usuário só pode ler, ou a `Origin` não bate com o `Host`, o que acontece atrás de proxy. A tela não pode
  afirmar o primeiro quando é o segundo. Ela diz que o servidor recusou e mostra o `detail` da resposta;
- **503 das tabelas que faltam:** a frase que o painel já tem;
- **outro erro ou sem rede:** diz que não deu para confirmar. A ação pode ter acontecido no servidor, então a lista se atualiza.

O **401** é diferente: o diálogo fecha, porque a tela de pedir o token toma o lugar do painel, e um diálogo aberto ficaria por cima dela.

### Os textos e o README

- Todas as frases nos dois idiomas (D-406).
- **O README diz hoje que não existe tela para criar um marco** ("There's no UI to create one from the dashboard itself in this release"). Sai, nos
  dois idiomas. A receita com o `curl` fica, porque marcar pelo pipeline continua sendo o melhor jeito.
- O trecho das duas rotas que escrevem ganha uma frase: quem não pode escrever não vê os botões.
- `CHANGELOG.md`, em `### Added`.

### Os testes e a prova

- Testes do painel para: `writeAllowed` verdadeiro, falso, ausente e com o `GET /config` falhando; a demo sem os botões, com o
  `config.json` gravado, que diz `true`; cancelar sem nenhum
  pedido; dois cliques e um pedido só; o nome vazio; e cada um dos erros acima.
- **Num navegador, com um app vivo.** A demo não mostra os botões, e o `visual-quality` do CI só abre a demo. Então o detector do
  `design-quality.md` roda à mão com cada diálogo aberto, nos dois temas, a `1440x900` e a `390x844`.
- **Só pelo teclado:** abrir, cancelar com o Esc, confirmar, e o foco voltar para o botão que abriu.
- **Com a `DashboardWritePolicy`:** um usuário que passa e um que não passa.

**Consumidores:** o painel e a tradução; o README; a demo, que precisa continuar sem os botões; a matriz de autorização, só para conferir, porque
as rotas não mudam. A API pública, o MCP e o board da Miro não são afetados.

**Ponto de parada:** se a tela pedir rota nova ou mudança em alguma das duas rotas, para e relata.

**Pronto quando:** os dois botões funcionam num navegador contra um app vivo, com PostgreSQL ou SQL Server; quem só lê não os vê; nada é apagado sem
a confirmação; o README está certo nos dois idiomas; e o detector não tem achado bloqueante com os diálogos abertos.

## Tarefa 84.1: a demo com uma requisição que falhou (item 100)

A demo é a vitrine, e a origem do erro é o recurso principal. Hoje ela tem 108 traces e nenhuma com erro: são 98 com sucesso e 10 canceladas.

### O que muda no gravador

O sample já sabe falhar. O pedido 2 nasce `Shipped`, e a rota de confirmar só aceita `Pending`. Então `GET /api/orders/2/confirm` lança uma
exceção no serviço, depois que o repositório respondeu.

1. **Um cenário novo no `generate-demo-fixtures.mjs`:** `/api/orders/2/confirm`, 3 vezes. Os outros continuam com 10, que é o mínimo da explicação
   do trace lento.
2. **Ele é o último da lista de cenários.** O Histórico da demo mostra só as 50 traces mais novas, e hoje os primeiros cenários já ficam de
   fora. No fim, o erro aparece na primeira página. Também garante que a mesma rota já teve sucesso antes, e o painel tem com o que comparar.
3. **O gravador confere e para com erro** se a lista gravada não tiver nenhuma trace com `Error`. Foi assim, em silêncio, que o erro sumiu na
   `0.6.0`.

Nada é editado à mão nas fixtures. Um sample novo não é preciso.

### O teste que guarda

No `demo-fixture-coverage.spec.ts`, em cima das fixtures gravadas:

- a primeira página do Histórico tem pelo menos uma trace `Error`;
- essa trace tem um passo marcado como a origem do erro, com o tipo e a mensagem;
- o passo é o do serviço, e o do repositório terminou com sucesso;
- o `errorCount` das métricas é maior que zero.

**Visto falhando antes,** com as fixtures de hoje. A linha entra no `guards.json` (D-266).

### O que conferir com os olhos, na demo construída

- **O Fluxo:** abrir a trace pelo Histórico. A etapa que falhou, a mensagem e o banner da origem do erro aparecem.
- **A primeira tela.** Comparar, antes e depois, o que o Fluxo mostra ao abrir a demo sem escolher uma trace. O gravador ainda manda os oito pedidos do
  Runner depois dos cenários, então o erro não deve ser a trace mais nova. Se mesmo assim ele virar a primeira coisa que o visitante vê, a
  Executora relata com um print, e a auditoria leva ao dono.
- **O Insights:** a tabela de rotas com mais erros deixa de estar vazia.
- **Os cartões e o Runner:** os números batem com a lista, e o Runner continua mandando o pedido 1, com sucesso.
- **A mensagem não tem nada que não possa ir para o site.** A esperada é "Order 2 is not Pending (current status: Shipped).".
- **O filtro por status não funciona na demo,** e não se conserta aqui. É o item 108 do roadmap: filtrar por "Erro" devolve a lista inteira. A
  Executora confirma rodando e relata.

Os textos do site que citam os números da demo mudam com o release, e não aqui.

**Consumidores:** a demo, com o `npm run build:demo` e o `verify-built-demo.mjs`; o site, que recebe as fixtures no release; o `scripts/README.md`,
que descreve os cenários. O `CHANGELOG.md` não muda, porque nada do pacote muda.

**Pronto quando:** a demo construída mostra o erro na primeira página do Histórico, todas as traces dela abrem sem erro de rede, com o número dito, e
o teste novo está verde.

## O critério que vale para a fase inteira

- O gate do front limpo: `lint`, `format:check`, `test:ci` e `build`.
- **Nenhuma linha nova ou removida no `PublicAPI`,** e nenhuma rota nova.
- Cada PR com a seção "Consumidores do contrato" e a contagem de avisos do detector, antes e depois.
- Textos públicos sem número de decisão, fase ou item.
- **O custo:** nenhuma das duas tarefas toca o caminho da requisição.

## O fechamento

É da auditoria: os dois botões com o pacote real num banco real, com um usuário que escreve e um que só lê, e a demo construída num navegador.

## Versionamento e fluxo

- `0.9.0`, a partir do `develop`. Uma PR por tarefa. **A 84.1 é a última da fase,** depois de tudo que muda a tela ou as respostas gravadas, para a demo
  ser regravada uma vez só.
- A Executora abre a PR e para. O merge é da auditoria (D-198), e termina com a limpeza do ambiente.

## Fora de escopo

- Apagar um marco de deploy, ou dar outra hora a ele.
- Apagar só as traces filtradas.
- Um marco de deploy na demo.
- Os filtros do Histórico na demo, o item 108.
- A atualização do site, que é passo do release.

## Relatório final

As duas PRs com o squash, o que a medição da limpeza mostrou, os números novos da demo, o resultado do filtro na demo, a guarda nova com o vermelho, e
o que ficou de fora, e por quê.
