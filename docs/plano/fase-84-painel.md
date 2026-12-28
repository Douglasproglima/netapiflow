# Fase 84: o painel (D-430, quarta fase da `0.9.0`)

**Estado (28/12/2026):** planejada. A auditoria leu e aprovou as três tarefas (D-433). Começa depois da Fase 82.

| Tarefa | Item | O que faz | Classe (D-142) |
|---|---|---|---|
| 84.0 | 98 | Os botões de limpar as traces e de marcar um deploy | Mecânica, com um ponto de parada |
| 84.1 | 106 | O texto do SQL nos detalhes do passo | Mecânica, com um ponto de parada |
| 84.2 | 100 e 110 | A demo mostra uma requisição que falhou, e o clique num passo funciona nela | Mecânica. É sempre a última da fase |

O que este plano diz do código vem de leitura do `develop` em `eaf35b6`, sem rodar, salvo onde o texto diz outra coisa.

**Relido em 28/12/2026 contra a 82.2 (#738, em `e7094e5`) e contra o plano da 82.7.** Nenhuma das três muda de desenho. O que muda está marcado em cada uma. As
linhas exatas se conferem de novo quando a Fase 82 fechar.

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

**Uma trace aberta no Fluxo quando alguém limpa:** o clique num passo dela dá 404. A tela mostra a frase que a 82.2 tem para esse caso, a de que o passo não existe
mais. A Executora confere no navegador, com um banco real.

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

## Tarefa 84.1: o texto do SQL nos detalhes do passo (item 106)

Com o `CaptureSqlText` ligado, o texto do comando já chega ao painel na tag `sql` do passo, e nenhuma tela o mostra.

### Onde e quando aparece

- **Nos detalhes do passo,** quando ele é do tipo `Database` e tem a tag `sql` com algum texto. Vale para qualquer passo assim, também um que o usuário
  gravou com o `Flow.Step`.
- **Sem a tag, a seção não aparece,** e a tela não fala da opção. Quem explica como ligar o `CaptureSqlText` é só o README.
- **A posição:** depois do erro e do aviso de N+1, e antes das listas de passos.
- **O painel de detalhes tem três estados desde a 82.2:** o passo, o passo que não pôde ser aberto e o resumo da trace. O comando entra só no primeiro.
- **Com o banco fora do ar, o comando aparece mesmo assim,** se a trace está em memória. O texto vem do passo, e só a mediana depende do storage.
- **Vale para a trace em andamento, a do Histórico e a de um arquivo importado.** O arquivo exportado pela `0.8.0` já traz a tag `sql`, então também
  mostra. Um teste usa um arquivo desses, gravado de verdade pela `0.8.0`.

### Como aparece

1. **Texto puro.** O comando entra pela interpolação do Angular, nunca como HTML. Um teste usa um comando com `<img src=x onerror=...>` e prova que
   nenhum elemento nasce dele.
2. **As quebras de linha do comando ficam,** em fonte de largura fixa. Uma palavra longa quebra. Em 390 px, nada rola na horizontal.
3. **O bloco tem altura máxima e rola na vertical,** para um comando enorme não empurrar o resto. O bloco que rola recebe foco pelo teclado e tem nome
   para leitor de tela.
4. **O botão de copiar** copia o texto guardado, sem mudança nenhuma, e avisa na tela e para leitor de tela que copiou.
5. **Quando a cópia não é possível, a tela diz.** O navegador só libera a área de transferência em HTTPS ou em `localhost`, e um painel interno em HTTP
   é comum. O botão de copiar o id da trace, que já existe, falha calado nesse caso. Este não pode. O texto continua selecionável.

### O comando cortado

O `Limits.MaxTagValueLength` corta o texto em 4000 caracteres, por padrão, e nada na resposta diz que cortou. O painel também não sabe o limite, que é
configurável.

**A saída, sem campo novo na API:** uma linha embaixo do bloco, sempre, com o tamanho e o aviso:

> 58 caracteres. Um comando maior que o limite configurado pode aparecer cortado.

- O "pode" é de propósito, nos dois idiomas. O EF Core e o SqlClient cortam, e o Npgsql sem o EF Core mostra o comando inteiro.
- **Por que não avisar só com 4000 caracteres:** quem mudou o limite para 500 teria um comando cortado e nenhum aviso. Um aviso que às vezes falta engana mais
  do que um que está sempre lá.
- **Por que o Npgsql direto não corta:** o texto dele não passa pelo limite, pela leitura do código. É o item 111 do roadmap, e não se conserta aqui. Por isso a tela
  aguenta mais de 4000 caracteres.

**Ponto de parada:** se a Executora ou a auditoria achar que a linha não basta e quiser um campo que diga "cortado", para e relata.

### O dado sensível, no README

O README promete que o valor de um parâmetro nunca é capturado, e isso continua verdade. Mas **o valor escrito dentro do próprio comando aparece.** Dois
casos comuns: um SQL montado juntando texto, e uma consulta do EF Core que usa uma `const` ou um `static readonly`, que ele escreve direto no comando
(ADR-0018).

Agora que o texto vai para a tela, os dois READMEs dizem isso em dois lugares: ao lado do `CaptureSqlText`, na configuração, e na lista do que nunca é
capturado. Dizem também que **quem abre o painel lê esses comandos.**

- **A frase da 81.0.** Ela lista onde o `sql` aparece: o REST, o SSE, o MCP e os storages. Esta tarefa acrescenta o painel. Por isso vem depois da 81.0.
- `CHANGELOG.md`, em `### Added`, com o mesmo aviso.
- As frases da tela, nos dois idiomas (D-406). O comando não se traduz.

### Os testes e a prova

- Testes do painel para: com a tag, sem a tag, com a tag vazia; um passo que não é `Database` com uma tag `sql`; o comando com HTML; a cópia que funciona, a que
  falha e a que não existe no navegador; a trace importada; e o passo que abre sem a mediana, que mostra o comando do mesmo jeito.
- **Num navegador, com um banco real,** e o `CaptureSqlText` ligado: um passo do EF Core, um do SqlClient direto e um do Npgsql direto.
- **O detector do `design-quality.md`,** nos dois temas, a `1440x900` e a `390x844`, com um comando curto e um de 4000 caracteres. Na mesma rodada, passa também na
  tela do passo que não pôde ser aberto. Ela não existe na demo, e por isso a 82.2 não a varreu.
- **Um passo que falhou, com o comando e o erro juntos:** um `SaveChangesAsync` com chave duplicada. Com a 82.7, a faixa "Origem do erro" leva ao comando, e é nele
  que o texto do SQL mais ajuda.
- Com o `CaptureSqlText` desligado, a tela fica igual à de hoje.

**Consumidores:** o painel e a tradução; o README, com os dois idiomas; a demo, na 84.2. O REST, o SSE, o MCP, os storages, a API pública e o board da Miro não
mudam.

**Pronto quando:** o comando aparece nos três casos com banco real, nos dois temas e em 390 px, sem rolagem horizontal; nenhum HTML do comando é
interpretado; a linha do tamanho está sempre lá; e o README avisa do valor escrito no comando, nos dois idiomas.

## Tarefa 84.2: a demo com uma requisição que falhou (itens 100 e 110)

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

### O clique num passo, que hoje abre vazio (item 110)

**Reproduzido na demo publicada, em 28/12/2026:** clicar em qualquer passo abre os detalhes vazios, com um erro no console. O painel pede o passo pela rota
`api/traces/{id}/spans/{spanId}`, que o gravador nunca gravou. O interceptador cai na reserva de `api/traces` e responde com uma trace inteira, de outra
requisição. **A 82.2 não conserta isso:** a resposta da demo é 200, então o painel não a vê como erro.

Sem consertar isso, a demo não mostra a mensagem do passo que falhou nem o SQL. Por isso entra aqui.

1. **O conserto:** o interceptador responde essa rota a partir da trace gravada, com o `buildLocalSpanDetail`, que o painel já usa no arquivo importado.
   Gravar um arquivo por passo daria centenas de fixtures. A mediana aparece como "—", como no arquivo importado.
2. **A reserva de `api/traces` deixa de valer para a rota de um passo.** Um passo que não existe responde 404, e o painel mostra a frase que a 82.2 tem para o 404.
3. **O `verify-built-demo.mjs` clica em um passo de cada rota** e exige o nome do passo nos detalhes e nenhum erro no console. Ele abre todas as traces
   hoje e não clica em nada, e por isso o defeito passou. As duas mensagens da 82.2, a do passo que não pôde ser aberto e a do passo que não existe mais, contam como falha.
4. **Visto falhando antes,** com a demo de hoje. Ganha a linha no `guards.json`.

### O SQL na demo

- **Quem liga o `CaptureSqlText` é a receita do gravador, e não o sample.** O comando do `scripts/README.md` que sobe o sample ganha a variável
  `NetApiFlow__CaptureSqlText=true`. O `appsettings.json` e o `Program.cs` não mudam, para o sample não ensinar a ligar.
- **O gravador para com erro** se nenhum passo `Database` gravado tiver a tag `sql`. Assim, quem esquecer a variável descobre na hora.
- **O que vai para o site:** só os nomes de tabela e de coluna do sample, e os marcadores de parâmetro. Um teste nas fixtures falha se algum `sql` tiver
  aspas simples, que é como um texto escrito no comando aparece. A Executora também lê os comandos distintos, que são poucos, e os lista na PR.

### O teste que guarda

No `demo-fixture-coverage.spec.ts`, em cima das fixtures gravadas:

- a primeira página do Histórico tem pelo menos uma trace `Error`;
- essa trace tem **um passo só** marcado como a origem do erro, com o tipo e a mensagem;
- o passo é o do serviço, e o do repositório terminou com sucesso;
- o `errorCount` das métricas é maior que zero.

**Visto falhando antes,** com as fixtures de hoje. A linha entra no `guards.json` (D-266).

**A 82.7 não muda o que se grava aqui.** No sample, o serviço lança a exceção e ninguém a embrulha nem a guarda, então a origem já era uma só, a do serviço. O que
a 82.7 muda é a regra da faixa na tela, e ela aponta o mesmo passo. As 10 traces canceladas de hoje também não mudam com a 82.1: nelas, o passo de cima já é
`Cancelled`. A gravação espera a Fase 82 fechar de qualquer forma.

### O que conferir com os olhos, na demo construída

- **O passo do banco:** o clique mostra o comando, com o botão de copiar.
- **O Fluxo:** abrir a trace pelo Histórico. A etapa que falhou, a mensagem e o banner da origem do erro aparecem.
- **A primeira tela.** Comparar, antes e depois, o que o Fluxo mostra ao abrir a demo sem escolher uma trace. O gravador ainda manda os oito pedidos do
  Runner depois dos cenários, então o erro não deve ser a trace mais nova. Se mesmo assim ele virar a primeira coisa que o visitante vê, a
  Executora relata com um print, e a auditoria leva ao dono.
- **O Insights:** a tabela de rotas com mais erros deixa de estar vazia.
- **Os cartões e o Runner:** os números batem com a lista, e o Runner continua mandando o pedido 1, com sucesso.
- **A mensagem não tem nada que não possa ir para o site.** A esperada é "Order 2 is not Pending (current status: Shipped).".
- **O filtro por status não funciona na demo,** e não se conserta aqui. É o item 108 do roadmap, reproduzido na demo publicada: filtrar por "Erro" devolve
  a lista inteira.

Os textos do site que citam os números da demo mudam com o release, e não aqui.

**Consumidores:** a demo, com o `npm run build:demo` e o `verify-built-demo.mjs`; o site, que recebe as fixtures no release; o `scripts/README.md`,
que descreve os cenários. O `CHANGELOG.md` não muda, porque nada do pacote muda.

**Pronto quando:** a demo construída mostra o erro na primeira página do Histórico, o clique num passo abre os detalhes dele, o passo do
banco mostra o comando, todas as traces dela abrem sem erro de rede, com o número dito, e
o teste novo está verde.

## O critério que vale para a fase inteira

- O gate do front limpo: `lint`, `format:check`, `test:ci` e `build`.
- **Nenhuma linha nova ou removida no `PublicAPI`,** e nenhuma rota nova.
- Cada PR com a seção "Consumidores do contrato" e a contagem de avisos do detector, antes e depois.
- Textos públicos sem número de decisão, fase ou item.
- **O custo:** nenhuma das três tarefas toca o caminho da requisição.
- **O tamanho do painel.** A 84.0 e a 84.1 dizem no corpo da PR o tamanho do pacote inicial (`Initial total` do `npm run build`), antes e depois. Ele já passa do
  aviso de 600 kB desde a `0.8.0`, e está em 606,57 kB depois da #738. Passar de 650 kB é ponto de parada: a Executora relata, e a auditoria decide.

## O fechamento

É da auditoria: os dois botões e o texto do SQL com o pacote real num banco real, com um usuário que escreve e um que só lê, um arquivo
exportado pela `0.8.0` aberto no painel, e a demo construída num navegador.

## Versionamento e fluxo

- `0.9.0`, a partir do `develop`. Uma PR por tarefa. **A 84.2 é a última da fase,** depois de tudo que muda a tela ou as respostas gravadas, para a demo
  ser regravada uma vez só.
- A Executora abre a PR e para. O merge é da auditoria (D-198), e termina com a limpeza do ambiente.

## Fora de escopo

- Apagar um marco de deploy, ou dar outra hora a ele.
- Apagar só as traces filtradas.
- Um marco de deploy na demo.
- Os filtros do Histórico na demo, o item 108.
- As outras tags de um passo na tela. Só o `sql` entra.
- Colorir o comando ou reformatá-lo.
- O corte do texto do Npgsql, o item 111.
- O botão de copiar o id da trace, que falha calado sem HTTPS.
- A comparação entre deploys, que saiu da versão (D-432).
- A atualização do site, que é passo do release.

## Relatório final

As três PRs com o squash, o que a medição da limpeza mostrou, os números novos da demo, os comandos SQL que vão para o site, as guardas novas com o vermelho, e
o que ficou de fora, e por quê.
