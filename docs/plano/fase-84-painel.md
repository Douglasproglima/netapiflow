# Fase 84: o painel (D-430, quarta fase da `0.9.0`)

**Estado (29/12/2026): fechada** (D-456). Abriu em 28/12/2026 (D-449). A auditoria leu e aprovou as três primeiras tarefas (D-433). A 84.3 entrou depois, por decisão do dono, e a auditoria também a aprovou (D-450). A 84.0 (#761), a 84.4 (#763) e a 84.5 (#764) estão entregues (D-452), a 84.1 (#766) também (D-453), e a 84.3 (#767) também (D-454). A 84.2 (#771) e a 84.6 (#772), que entrou em 28/12/2026 por decisão do dono (D-455), fecharam a fase (D-456). **Depois do fechamento, em 29/12/2026, o dono pôs mais duas tarefas na `0.9.0`: a 84.7 e a 84.8,** dos itens 136 e 137. A 84.9, do item 138, entrou no mesmo dia por decisão da auditoria, porque a condição do dono para o release é não haver achado em aberto (D-457). **As três estão no `develop`:** a 84.7 na #784 (`b2a8378`), e a 84.8 e a 84.9 na #783 (`7ee7cc5`). A auditoria provou as três com o pacote real.

| Tarefa | Item | O que faz | Classe (D-142) |
|---|---|---|---|
| 84.0 | 98 | Os botões de limpar as traces e de marcar um deploy | Mecânica. **Entregue** (#761, D-452). O ponto de parada não foi atingido |
| 84.1 | 106 | O texto do SQL nos detalhes do passo | Mecânica. **Entregue** (#766, D-453). O ponto de parada não foi atingido |
| 84.3 | 121 | A legenda do gráfico não cobre mais o primeiro passo | Mecânica. **Entregue** (#767, D-454). O ponto de parada não foi atingido |
| 84.4 | 122 | Um teste da 82.8 deixa de cancelar por tempo fixo | Mecânica, só teste. **Entregue** (#763, D-452) |
| 84.5 | 125 | A varredura de segredos roda em toda PR | Mecânica, só o CI. **Entregue** (#764, D-452) |
| 84.6 | 127 | A linha de uma execução em andamento ganha estilo | Mecânica, só estilo. **Entregue** (#772, D-456) |
| 84.2 | 100 e 110 | A demo mostra uma requisição que falhou, e o clique num passo funciona nela | Mecânica. **Entregue** (#771, D-456) |

O que este plano diz do código vem de leitura do `develop` em `eaf35b6`, sem rodar, salvo onde o texto diz outra coisa.

**Relido em 28/12/2026 contra a 82.2 (#738, em `e7094e5`) e contra o plano da 82.7.** Nenhuma das três muda de desenho. O que muda está marcado em cada uma. As
linhas exatas se conferem de novo quando a Fase 82 fechar.

**Relido de novo em 28/12/2026, contra o `develop` em `e1a0304`, já com a #738 e a #748.** O desenho continua o mesmo. A 84.1 ganhou um limite, três avisos no README, um acerto de
tradução e a lista de conferência. A 84.0 e a 84.2 não mudam: a frase do passo que não existe mais está no painel, e numa trace com uma origem só a faixa
aponta para ela, como antes.

**Conferido em 28/12/2026 contra o `develop` em `87d8824`, para a fase começar sem espera.** Continuam certos: as duas chamadas do `ApiService`, a reserva do `writeAllowed`, a frase do README sobre
os marcos, o "Span details" e o interceptador só na demo. Mudaram três coisas: a 84.1 conta com a Tarefa 82.8, que
marca o comando também quando o banco só manda o erro na leitura; o tamanho do painel entrou no "Pronto quando" das três, e depois no da 84.3; e cada tarefa diz todos os consumidores.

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
as rotas não mudam. A API pública, o MCP, os samples e o board da Miro não são afetados. O app do usuário também não: nenhuma rota nova no documento OpenAPI dele. O site só
recebe o painel novo com a demo, no release.

**Ponto de parada:** se a tela pedir rota nova ou mudança em alguma das duas rotas, para e relata.

**Pronto quando:** os dois botões funcionam num navegador contra um app vivo, com PostgreSQL ou SQL Server; quem só lê não os vê; nada é apagado sem
a confirmação; o README está certo nos dois idiomas; o detector não tem achado bloqueante com os diálogos abertos; e a PR diz o tamanho do pacote inicial, antes e depois, sem passar
de 650 kB.

## Tarefa 84.1: o texto do SQL nos detalhes do passo (item 106)

Com o `CaptureSqlText` ligado, o texto do comando já chega ao painel na tag `sql` do passo, e nenhuma tela o mostra.

**Junto, um acerto de texto (D-452).** O README em português diz "o trace", no masculino, e as frases novas da tela dizem "a trace". A tela passa ao masculino em português, em todas as frases, na mesma PR. Os títulos dos
botões que o README cita não mudam.

**E uma frase do README, nos dois idiomas.** "Tagging a step" termina com "The dashboard UI does not display them in this version". Com o SQL na tela, isso deixa de ser verdade para a tag `sql` de um passo de banco. A frase passa a
dizer que o painel mostra o texto do SQL e não mostra as outras tags. Sem isso, a tarefa não está pronta.

### Onde e quando aparece

- **Nos detalhes do passo,** quando ele é do tipo `Database` e tem a tag `sql` com algum texto. Vale para qualquer passo assim, também um que o usuário
  gravou com o `Flow.Step`.
- **Sem a tag, a seção não aparece,** e a tela não fala da opção. Quem explica como ligar o `CaptureSqlText` é só o README.
- **A posição:** depois do erro e do aviso de N+1, e antes das listas de passos.
- **O painel de detalhes tem três estados desde a 82.2:** o passo, o passo que não pôde ser aberto e o resumo da trace. O comando entra só no primeiro.
- **Com o banco fora do ar, o comando aparece mesmo assim,** se a trace está em memória. O texto vem do passo, e só a mediana depende do storage.
- **Vale para a trace em andamento, a do Histórico e a de um arquivo importado.** Na trace em andamento, só para o passo que já terminou: pela leitura do código, as
  tags entram no passo quando ele acaba. Um comando que ainda roda abre sem o texto, e um clique novo, depois do fim, o mostra. É um limite aceito, porque mudar isso
  mexeria no núcleo. O arquivo exportado pela `0.8.0` já traz a tag `sql`, então também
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

**Mais três avisos, achados na releitura de 28/12/2026.** Os dois primeiros ficam ao lado do `CaptureSqlText`. O terceiro sai antes, na 82.5:

- **O texto do comando não passa pelo filtro das mensagens de erro.** O filtro que apaga senha, token e e-mail só vale para mensagem. Um e-mail escrito no comando aparece inteiro.
- **Desligar a opção não apaga o que já foi gravado.** As traces antigas continuam mostrando o comando, até a retenção as apagar ou alguém limpar.
- **Um valor pode voltar na mensagem do banco, mesmo com a opção desligada.** Medido pela auditoria em 28/12/2026, na `0.8.0` publicada e no `develop`. No SQL Server, a chave duplicada
  grava `The duplicate key value is (Fulano Segredo)`. O filtro apaga um e-mail, e não um nome. No PostgreSQL, a chave duplicada não traz o valor, e a conversão traz:
  `invalid input syntax for type integer: "Fulano Segredo"`. A frase entra na 82.5, junto do trecho "A value of the request can come back inside an exception message".

- **A frase da 81.0.** Ela lista onde o `sql` aparece: o REST, o SSE, o MCP e os storages. Esta tarefa acrescenta o painel. Por isso vem depois da 81.0.
- `CHANGELOG.md`, em `### Added`, com o mesmo aviso.
- As frases da tela, nos dois idiomas (D-406). O comando não se traduz.
- **O nome do painel de detalhes para leitor de tela** é "Span details", fixo em inglês, no passo aberto e no passo que não pôde ser aberto. Passa a ser traduzido, como o do resumo já
  é, porque o bloco do comando ganha nome dentro dele.

### Os testes e a prova

- Testes do painel para: com a tag, sem a tag, com a tag vazia; um passo que não é `Database` com uma tag `sql`; o comando com HTML; a cópia que funciona, a que
  falha e a que não existe no navegador; a trace importada; e o passo que abre sem a mediana, que mostra o comando do mesmo jeito.
- **Num navegador, com um banco real,** e o `CaptureSqlText` ligado: um passo do EF Core, um do SqlClient direto e um do Npgsql direto.
- **O detector do `design-quality.md`,** nos dois temas, a `1440x900` e a `390x844`, com um comando curto e um de 4000 caracteres. Na mesma rodada, passa também na
  tela do passo que não pôde ser aberto. Ela não existe na demo, e por isso a 82.2 não a varreu.
- **Um passo que falhou, com o comando e o erro juntos:** um `SaveChangesAsync` com um valor repetido, com a chave definida pelo app e com a chave `IDENTITY`. Com a 82.7 e a 82.8, a faixa "Origem do erro" leva ao comando, e é nele
  que o texto do SQL mais ajuda.
- Com o `CaptureSqlText` desligado, a tela fica igual à de hoje.

**Consumidores:** o painel e a tradução; o README, com os dois idiomas; a demo, na 84.2. O REST, o SSE, o MCP, os storages, a API pública, os samples, o app do
usuário e o board da Miro não mudam. O site recebe a mudança com a demo, no release.

### A lista de conferência da auditoria

Preparada pela Planejadora em 28/12/2026. **O esperado sai do plano e da leitura do código, e não de uma execução.** Serve ao DEV, que cobre com teste o que puder, e à auditoria, com o
pacote real.

**O app.** `net10.0`, com o painel e o `CaptureSqlText` ligado, salvo onde a linha diz outra coisa. Uma tabela `Customers` com `Id`, `Email` único e `Name`, no SQL Server e no PostgreSQL. **Os
valores são inventados e únicos,** como `segredo-d1@exemplo.test`, para uma busca pelo texto valer como prova.

**Como ler.** O passo aberto no Fluxo. Para "não aparece", procurar o valor em três lugares: no texto da página inteira, no `GET /flow/api/traces/{id}` e na linha gravada no banco.

**Primeiro, o dado sensível:**

| # | O que se provoca | O que a tela mostra | O que não pode aparecer |
|---|---|---|---|
| D1 | Uma busca por e-mail com o valor numa variável: `Where(c => c.Email == email)` no EF Core, e um comando com `@email` no SqlClient e no Npgsql direto | O comando com o marcador do parâmetro | O e-mail, em nenhum dos três lugares |
| D2 | A D1 no EF Core com o `EnableSensitiveDataLogging()` ligado no app | Igual à D1 | O e-mail |
| D3 | Um `INSERT` e um `UPDATE` pelo `SaveChangesAsync`, com e-mail e nome | O comando com os marcadores | O e-mail e o nome |
| D4 | **O valor escrito no comando:** um SQL montado juntando texto, com o e-mail dentro; uma consulta do EF Core com o e-mail numa `const`; e um `TagWith("pedido de segredo-d4@exemplo.test")` | O comando inteiro, **com o valor**. É o que o README avisa, e o filtro de mensagem não o tira | Nada. Se o README não disser que este valor aparece, a tarefa não passa |
| D5 | O `CaptureSqlText` desligado, com as requisições da D1, da D3 e da D4 | Nenhuma seção de comando, e nenhuma menção à opção | O comando, a tag `sql` na resposta, e os valores |
| D6 | Com o `CaptureSqlText` ligado e desligado, nos dois bancos: um valor repetido, primeiro um e-mail e depois um nome, com a chave primária de texto definida pelo app e com a chave `IDENTITY` e o `UNIQUE` em outra coluna. E um nome mandado para uma coluna de número | A mensagem do banco no passo. **Medido com a chave definida pelo app:** no SQL Server, a mensagem traz o nome, e o e-mail sai como `[redacted-email]`. No PostgreSQL, só a conversão traz o nome. **Com a `IDENTITY`, no SQL Server, o esperado é o mesmo, depois da 82.8.** Antes dela, só a mensagem genérica do EF Core era gravada | O e-mail. O nome aparece, e o README avisa (82.5) |
| D7 | Uma trace gravada com a opção ligada, e o app reiniciado com ela desligada | A trace antiga mostra o comando. Uma nova, não | O comando na trace nova |
| D8 | O painel sem acesso: em `Production` sem política, com uma política que o usuário não passa, e antes de trocar o token pelo cookie | A resposta de hoje: 404, a da política, ou a tela do token | Qualquer comando, na tela ou no corpo da resposta |
| D9 | Um usuário que só lê, com a `DashboardWritePolicy` | O comando. Quem lê o painel lê os comandos, e o README diz | Nada |
| D10 | Com um comando aberto e depois de copiar, olhar o endereço da página, o título da aba, o console, o `localStorage` e o `sessionStorage` | Nada diferente de hoje | O comando, ou um pedaço dele |
| D11 | Um passo do próprio usuário, do tipo `Database`, com a tag `sql`, e o `CaptureSqlText` desligado | O texto que o usuário gravou, porque ele é dele | Nada |

**Depois, a tela:**

| # | O que se provoca | O que a tela mostra | O que não pode acontecer |
|---|---|---|---|
| T1 | Um comando com `<img src=x onerror=alert(1)>`, `<script>` e `{{ 7 * 7 }}` num comentário SQL | Os três como texto, letra por letra | Um elemento novo na página, um pedido de rede para `x`, um alerta ou o `49` |
| T2 | Um comando de várias linhas e um com uma palavra de 300 letras, a `1440x900` e a `390x844`, nos dois temas | As quebras de linha, a fonte de largura fixa, e a palavra quebrada | Rolagem horizontal na página ou no bloco |
| T3 | Um comando de mais de 4000 caracteres pelo EF Core, pelo SqlClient e pelo Npgsql direto | 4000 caracteres nos dois primeiros, e o comando inteiro no Npgsql. A linha do tamanho em todos, com o número certo | O resto do painel empurrado para fora |
| T4 | O `Limits.MaxTagValueLength` em 100 e um comando maior | 100 caracteres, com a mesma linha embaixo | Uma frase que afirme que o comando está inteiro, ou que está cortado |
| T5 | Copiar em `localhost`, copiar em HTTP por outro nome ou IP, e copiar com a permissão negada | No primeiro, o aviso de copiado, e o texto colado igual ao guardado, com as quebras. Nos outros, o aviso de que não deu | Silêncio, ou "copiado" sem ter copiado |
| T6 | Copiar num passo e abrir outro, também com banco | O segundo passo sem o aviso de copiado | O aviso do passo anterior |
| T7 | Com o banco travado, abrir um passo e clicar em outro, da mesma trace em memória | Por até 2 segundos, o passo anterior inteiro. Depois, o novo com o comando e a mediana em "—" | O título de um passo com o comando do outro |
| T8 | Um passo que não abriu, com o storage falhando e a trace fora da memória, e um que não existe mais | As duas mensagens da 82.2 | A seção do comando, ou o comando do passo aberto antes |
| T9 | Um comando que demora 10 segundos, aberto enquanto roda e clicado de novo depois | Sem o comando no começo, e com ele depois | Uma seção vazia, ou um erro no console |
| T10 | A chave duplicada, aberta pelo clique na faixa "Origem do erro", nos dois bancos, com a chave primária definida pelo app e com a chave `IDENTITY` e o `UNIQUE` em outra coluna | O erro e, abaixo dele, o comando, nos quatro casos. O da `IDENTITY` no SQL Server depende da 82.8 | A faixa levando a outro passo |
| T11 | Uma trace exportada pela `0.8.0` com a opção ligada, importada no painel novo. Depois, uma exportada pelo novo | O comando nas duas | Um pedido ao servidor por causa do clique |
| T12 | Só pelo teclado e com leitor de tela: chegar ao bloco, rolar, copiar e voltar | O foco visível, o bloco e o painel com nome no idioma da tela, e o aviso de copiado lido | Foco preso no bloco, ou nome em inglês na tela em português |

**Os controles. Nenhum pode mudar:**

| # | O que se provoca | O que continua igual |
|---|---|---|
| C1 | Um passo que não é `Database`, com uma tag `sql` do usuário | Nenhuma seção de comando |
| C2 | Um passo `Database` sem a tag, e um com a tag vazia ou só com espaços | Nenhuma seção de comando |
| C3 | Os mesmos passos, lidos pela API REST, pelo SSE, pelo MCP e pelo arquivo exportado | As respostas da versão antes da tarefa, com a tag `sql` onde já estava |
| C4 | O export OTLP da D1 | Só o `db.query.text`, como depois da 81.0 |
| C5 | A demo antes da 84.2 | Nenhuma seção de comando, porque as fixtures não têm a tag |

**Pronto quando:** o comando aparece nos três casos com banco real, nos dois temas e em 390 px, sem rolagem horizontal; nenhum HTML do comando é
interpretado; a linha do tamanho está sempre lá; o README avisa do valor escrito no comando, nos dois idiomas; e a PR diz o tamanho do pacote inicial, antes e depois,
sem passar de 650 kB.

## Tarefa 84.3: a legenda do gráfico não cobre mais o primeiro passo (item 121)

**Por decisão do dono,** relatada pela auditoria em 28/12/2026 (D-450). Na ordem, entra antes da 84.2, porque a demo mostra a mesma tela.

### A causa

A legenda é uma coluna de sete linhas, com 182 px de altura, presa no canto de baixo do gráfico. O ajuste automático reserva uma margem para ela, mas nunca mais do que metade da altura do
gráfico (`MAX_RESERVED_FRACTION`, em `flow-graph-viewbox.ts`). A versão só com ícones, de 29 px, entra abaixo de 280 px de altura (`isLegendCompact`). Entre 280 px e cerca de 390 px, a
coluna inteira continua na tela e já não cabe na metade. A margem fica curta, e a coluna cobre o primeiro passo.

**O que decide é a altura do gráfico,** e não o painel de detalhes nem o número de passos. A faixa de erro ou de lentidão, a barra de replay e a janela baixa tiram altura dele.

### O que foi medido

Pela Planejadora, em 28/12/2026, na demo publicada da `0.8.0`, num navegador, com a largura lida igual à pedida. O código do gráfico é o mesmo no `develop`. A trace tem três passos: controller,
serviço e `HttpClient`. A de erro e as de 12 e de 40 passos são a mesma trace, alterada na resposta. A demo tem uma faixa de aviso no alto que tira altura, então o painel instalado cai no
defeito em outros tamanhos de janela.

| Janela | Altura do gráfico | Hoje, quanto do primeiro passo fica coberto | Com a legenda em linha |
|---|---|---|---|
| `1440x900`, três passos | 313 px | 40% em inglês, 43% em português | Nada |
| `1440x900`, 12 passos em fila | 313 px | Os dois primeiros, 91% e 64% | Nada |
| `1600x900`, três passos | 313 px | 50% e 54% | Nada |
| `820x1180`, com a faixa de erro | 386 px | 51% e 56% | Nada |
| `1440x900`, com a faixa de erro | 261 px | Nada, mas a legenda já é só de ícones | Nada, com os nomes |
| `1280x800` e `1366x768` | 199 a 237 px | Nada, mas a legenda já é só de ícones | Nada, com os nomes |
| `1920x1080` | 441 a 492 px | Nada | Nada |
| `1024x768`, lida como 1025 | 199 a 237 px | Nada, só ícones | Nada, com os nomes em mais de uma linha |
| `390x844` | 335 a 397 px | Nada. Ali ela já é em linha | Igual a hoje |

Com a legenda em linha, nada ficou coberto também no replay, com o gráfico em 199 px, que é o menor que apareceu. Ela não encostou nos botões de zoom, não criou rolagem horizontal, e os passos das traces de 3 e de
12 ficaram do mesmo tamanho. Arrastar e dar zoom continuaram funcionando.

**No painel instalado,** medido pela auditoria no mesmo dia, no `0.9.0-audit.14`: `1440x900`, com a largura lida igual, o navegador em 100%, em português, no tema claro, com a trace de três passos, a faixa de
erro e um passo aberto. O gráfico fica com cerca de 297 px de altura, medidos na captura, e a legenda de 117 por 182 px cobre cerca de 30% do primeiro passo. Na demo, a mesma janela com a faixa
não cobria nada, porque o gráfico caía abaixo de 280 px.

**O que não foi medido:** a legenda em linha no painel instalado. É a lista de conferência.

### O conserto

**A legenda fica em linha em toda largura,** como já é no celular, sempre com os nomes, no mesmo canto. São 38 px de altura no computador.

1. O estilo da legenda passa a ter um formato só: em linha, quebrando quando falta largura. A partir de 768 px, ela deixa livre o espaço dos botões de zoom, que ficam no mesmo rodapé. Abaixo de
   768 px, nada muda.
2. **A versão só com ícones sai:** o `isLegendCompact`, o `legendCompact`, a constante de 280 px, a classe `--compact` e o ramo do `sr-only`. Ela existia porque a coluna não cabia.
3. O cálculo da margem não muda, nem o limite da metade.

**Os outros três caminhos, e por que não:**

| O caminho | Por que não |
|---|---|
| Aumentar os 280 px para uns 400 | É a menor mudança. Mas a legenda perde os nomes nas janelas mais comuns, e sobra um número mágico, que quebra de novo quando entrar outro estado |
| Reservar a margem do lado esquerdo | Encolhe todos os passos, em toda trace, por causa de um canto |
| Tirar a legenda de cima do gráfico, para uma faixa própria | Nunca cobriria nada, nem ao arrastar. Mas tira altura do gráfico sempre, também quando sobra espaço |

**O que continua como hoje:** quem arrasta ou aproxima o gráfico pode levar um passo para baixo da legenda. Ela é opaca e não segura o clique do mouse. O botão de ajustar à tela desfaz.

**Muitos passos:** com 40 em paralelo, cada um fica com 12 a 33 px de largura no computador, com a legenda de hoje ou com a nova. Só se lê com zoom. Não é desta tarefa.

### Os testes

- **O que guarda o defeito precisa de um navegador,** porque o ambiente dos testes de unidade não calcula tamanho. Um cenário novo no `verify-built-demo.mjs`, que já roda no `built-demo`: abre uma trace de três
  passos em `1440x900`, `1600x900` e `390x844`, confere que a largura lida é a pedida, e falha se o retângulo da legenda ou o dos botões de zoom cruzar o de algum passo, ou se os dois se cruzarem.
- **Visto falhando antes,** no `develop`, em `1440x900`. A linha entra no `guards.json` como `ci-scenario` (D-266).
- **Quatro testes de hoje mudam ou saem com o código:** os três do `isLegendCompact`, que deixa de existir, e o do componente que confere a classe `--compact`. A PR os cita. Os do
  `computeGraphViewBox` ficam como estão, e passam sem mudança.

**Ponto de parada:** se a legenda em linha não couber em algum tamanho da lista de conferência sem encolher os passos, para e relata, antes de tentar outro caminho.

### A lista de conferência da auditoria

No painel instalado, num host vivo, com o navegador em 100% de zoom. **A largura lida (`innerWidth`) tem de ser a pedida:** a primeira medição da Planejadora saiu com o navegador em 90%, e estava errada.

| # | O caso | O certo |
|---|---|---|
| G1 | Rota, serviço e banco, em `1440x900`, sem falha, com e sem um passo aberto | Nenhum passo coberto. A legenda com os sete nomes |
| G2 | A mesma, com falha, e com a faixa "Origem do erro" | Igual |
| G3 | A G1 e a G2 em `390x844` | Igual. Nenhuma rolagem horizontal nova |
| G4 | A G2 nos dois idiomas e nos dois temas | Igual. O português é o mais largo |
| G5 | A G2 no replay, em `1440x900` e em `390x844` | Igual, com o gráfico no menor tamanho |
| G6 | A G1 em `1280x800`, `1600x900` e `820x1180` | Igual |
| G7 | Uma trace com 12 passos em fila e uma com 40 em paralelo | Nenhum passo coberto ao abrir. A legenda legível |
| G8 | Arrastar, dar zoom com a roda e com os botões, e ajustar à tela | Funcionam como na `0.8.0`. O ajuste volta à G1 |
| G9 | A tela de Arquitetura, que usa o mesmo gráfico sem a legenda | Igual à `0.8.0` |

**Consumidores:** o painel e a demo. O README diz que a legenda fica no canto de baixo à esquerda, com os sete estados, e continua certo: conferir nos dois idiomas. O `flow-demo.gif` mostra a legenda
antiga e não se refaz aqui. A tradução não ganha texto. O `CHANGELOG.md` ganha uma linha em `### Fixed`. O MCP, o REST, o SSE, os storages, a API pública, os samples, o app do usuário e o board da Miro não são afetados.

**Pronto quando:** a G1 à G9 dão o certo; o cenário novo foi visto falhando no `develop` e passa; a versão só com ícones não existe mais no código; o detector do `design-quality.md` roda no Fluxo e na
Arquitetura, nos dois temas e nos dois tamanhos, antes e depois, sem achado que bloqueia; o gate do front está limpo; e a PR diz o tamanho do pacote inicial do painel, antes e depois.

## Tarefa 84.4: o teste que cancela por tempo fixo (item 122)

Não é do painel. Está aqui porque a Fase 82 fechou, e esta é a fase aberta. Vai numa PR própria, logo depois de abrir a da 84.0, e não segura nenhuma outra tarefa.

**O teste:** o `O4_WhenTheClientAbortsWhileReading_TheCommandKeepsTheStatusItHad`, no `ErrorWhileReadingTests.cs` do `NetApiFlow.SqlClient.IntegrationTests`.

**A causa,** achada pela auditoria: ele avisa que começou antes de chamar o banco, espera 500 ms fixos e cancela. A frio, o EF Core e a conexão levam mais do que isso, e o cancelamento chega antes de o comando
existir. A mensagem é "should have single item but had 0 items". Com 5 s de espera, passou em duas de duas.

**O conserto:** cancelar por um sinal, e não por um tempo. A proposta da auditoria é o `ReaderExecutedAsync` de um interceptor, que o `StartAsync` do teste já aceita.

**Confirmar antes que o sinal chega na hora certa.** O comando do teste é um `SELECT` curto, um `WAITFOR DELAY` de 10 segundos e outro `SELECT`. O SQL Server pode segurar a primeira linha até o fim da espera, e aí o leitor
só abre depois dos 10 segundos, quando não há mais leitura para cancelar. Isso é suspeita da Planejadora, sem medir. Se for assim, há duas saídas:

- fazer o servidor mandar a primeira linha na hora, com um `RAISERROR ... WITH NOWAIT` depois do primeiro `SELECT`, e manter o sinal do leitor;
- esperar até o servidor estar no `WAITFOR`, como o `WaitUntilTheServerRunsTheWaitAsync` já faz no `EndpointStepWhenTheClientAbortsIntegrationTests.cs`. Nesse caso o cancelamento pode cair na execução, e não na
  leitura, e o nome do teste precisa dizer o que ele prova.

A primeira é a preferida, porque o caso que se quer é o da leitura.

**Consumidores:** nenhum. Só muda um teste. O `CHANGELOG.md` não muda, e o `guards.json` também não, porque o teste não guarda nenhuma linha dele.

**Pronto quando:** não há `Task.Delay` antes do cancelamento; a PR diz se o leitor estava aberto quando o cancelamento chegou, com o tempo medido; o teste passa a frio, sozinho, em cinco rodadas seguidas, nos dois
TFMs; e o status esperado do comando não mudou.

## Tarefa 84.5: a varredura de segredos roda sempre (item 125)

Também não é do painel. Vai numa PR própria, depois da 84.4.

No `ci.yml`, o job `secret-scan` só roda quando a mudança não é só de documentação. A condição sai. O comentário do `detect-changes` no mesmo arquivo, que cita o `secret-scan` entre os jobs pulados, muda junto.

**Consumidores:** nenhum. Só muda o CI. O `CHANGELOG.md` não muda.

**Pronto quando:** o `secret-scan` roda e passa na própria PR; na primeira PR só de documentação depois do merge, ele aparece como executado, e o `build-test` continua pulando o que já pulava; e o nome do job não muda, porque é um
check obrigatório.

## Tarefa 84.6: a linha de uma execução em andamento ganha estilo (item 127)

**Por decisão do dono,** em 28/12/2026 (D-455). PR própria. O plano a punha antes da 84.2, e ela entrou depois.

**A causa.** Com nenhum trace aberto e uma requisição rodando, a tela de Fluxo lista as execuções em andamento. Cada linha é um botão com a classe `flow-workspace__live-item`, do `flow-page.component.scss`, que só define `display`, `gap`, `width` e
`text-align`. Sem fundo, borda, fonte nem cor, o navegador usa os dele: fundo cinza, borda preta e Arial. É assim desde a `0.1.0`.

**O conserto, só no estilo e na marcação dessa linha:**

1. A linha segue a de "Execuções recentes", que já existe na mesma tela (`.recent-executions__item`): sem borda, fundo transparente, canto arredondado, o fundo `--naf-surface-2` ao passar o mouse, e o cursor de clique.
2. A fonte é a do painel, com a cor do tema. A rota usa a fonte mono, como na outra lista.
3. "Em execução" usa a cor que o guia dá a esse estado, `--naf-flow-text` (`docs/design/flow-workspace/guide.md`).
4. Uma rota longa quebra de linha em `390x844`, sem rolagem lateral.
5. O foco do teclado continua visível.

Nenhum valor novo de cor ou de tamanho: só os tokens que já existem. Nenhum texto muda, e o clique continua abrindo o trace. Não juntar as duas listas num componente só, porque elas mostram dados diferentes.

**Os testes.** Nenhum teste novo de unidade: ele não vê estilo, e o dano é só de aparência. A prova é num navegador, com uma rota que demora: antes e depois, nos dois temas, a `1440x900` e a `390x844`, com uma rota curta e uma longa. O detector do
`design-quality.md` roda nesse estado. Sem linha no `guards.json`, e a PR diz por quê (D-266).

**Consumidores:** o painel. A demo é construída com o mesmo estilo, e o `built-demo` tem de continuar verde. O `CHANGELOG.md` ganha uma linha em `### Fixed`. O README, a tradução, o MCP, o REST, o SSE, os storages, a API pública, os samples, o app do usuário e o
board da Miro não são afetados.

**Pronto quando:** a linha tem a aparência da lista de "Execuções recentes" nos dois temas e nos dois tamanhos; o clique e o Enter abrem o trace; o foco é visível; o detector não traz achado que bloqueia; o gate do front está limpo; e a PR diz o tamanho do
pacote inicial, antes e depois.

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
que descreve os cenários. O `CHANGELOG.md` não muda, porque nada do pacote muda. O comportamento do painel instalado não muda, porque o interceptador só é ligado na demo. **O tamanho muda:** o código dele vai no pacote dos dois, e o pacote inicial do painel foi de 611,26 para 612,08 kB. Este plano dizia que o painel instalado não mudava em nada, e estava errado (item 129). Os samples também não: a variável
é da receita do gravador. O README, o MCP, a API pública, o app do usuário e o board da Miro não são afetados.

**Pronto quando:** a demo construída mostra o erro na primeira página do Histórico, o clique num passo abre os detalhes dele, o passo do
banco mostra o comando, todas as traces dela abrem sem erro de rede, com o número dito, o teste novo está verde, e a PR diz o tamanho do pacote inicial do painel e o da demo, antes e depois.

## Tarefa 84.7: o menu não para quando a sessão acaba (item 136)

**Por decisão do dono,** em 29/12/2026. PR própria, depois da 84.8, que entra na PR das datas.

**A causa.** As sete telas são carregadas por `loadComponent`, no `app.routes.ts`. Depois do logout com login por cookie, o pedido do arquivo da tela volta com a página de login. O `import` falha, a navegação é
cancelada, e nada trata o erro. O clique não faz nada.

**O conserto.** Um tratador de erro de navegação no `provideRouter` (`withNavigationErrorHandler`, no `app.config.ts`):

1. Se a navegação que falhou **não é a primeira da página**, o painel faz um carregamento completo do endereço de destino, com a query (`?trace=`) e com o caminho base (`/loja/flow/history`, e não `/history`).
   É o servidor que decide o que vem: a página de login, com o endereço de volta, ou a tela pedida.
2. Se é **a primeira navegação** depois de um carregamento, não recarrega. É isso que impede o laço, sem guardar nada no navegador.
3. **Antes de sair da página, confere o que o servidor responde,** com um pedido ao mesmo endereço que não segue o redirecionamento. Um redirecionamento, um 2xx, um 401 ou um 403 seguem com o carregamento
   completo. Sem resposta, ou com um 404 ou um 5xx, a página fica como está, e o aviso de conexão do topo já diz o que houve. Atrás de um proxy ou do IIS, o app reiniciando devolve 502 ou 503. Sem isso, um clique durante o reinício do app trocaria os traces na tela pela página de erro do navegador.
4. Não olhar o texto do erro, porque cada navegador escreve o seu. O painel não tem guarda nem resolver de rota, então um erro de navegação é sempre a tela que não carregou.

**O cache da página.** Depois de uma atualização do app, o carregamento completo tem de trazer a página nova, e não a do cache, que pede os arquivos antigos. A auditoria mediu em 29/12/2026, com o
`0.9.0-audit.22`: o `GET /flow/` responde sem `Cache-Control`, `ETag` nem `Last-Modified`, e sem eles o navegador não tem com que considerar a página válida e a busca de novo. A prova final é a do app atualizado com a
aba aberta. Se vier a página velha, ela passa a mandar `Cache-Control: no-cache`, e a PR diz isso.

**Um limite aceito, na demo do site.** O GitHub Pages responde 404 num endereço interno da demo e só depois o `404.html` redireciona. Pela regra do ponto 3, se o site for atualizado com a demo aberta, o menu continua
parado até a pessoa recarregar.

**Os testes.** Quatro, no Vitest: a segunda navegação que falha carrega o destino inteiro, com o caminho base e a query; a primeira que falha não carrega nada; o servidor que não responde deixa a página como está; e
o que responde 404 ou 5xx também.
O primeiro é visto falhando antes do conserto e ganha a linha no `guards.json` (D-266).

**A prova da auditoria, no navegador, com o pacote real:** o logout em outra aba e um clique no menu, com e sem o `PathBase`; o app parado, um clique, e o app de volta; e **o app atualizado com a aba aberta,** que
ninguém mediu ainda.

**Consumidores:** o painel e a demo, que usa o mesmo código, com o `built-demo` verde. O `CHANGELOG.md` ganha uma linha em `### Fixed`. O README, a tradução, o MCP, a API REST, o SSE, os storages, a API pública, os
samples e o board da Miro não são afetados. O app do usuário só recebe um pedido a mais quando a navegação falha.

**Pronto quando:** depois do logout, o clique no menu leva ao login; com o app parado, a tela não se perde; nenhum caso entra em laço; o gate do front está limpo; e a PR diz o tamanho do pacote inicial, antes e
depois. O limite continua em 650 kB.

## Tarefa 84.8: abrir o painel não grava o próprio 404 (item 137)

**Por decisão do dono,** em 29/12/2026.

**A causa.** O painel pede o documento OpenAPI do app. Com `UsePathBase("/loja")` e sem o documento, nenhum endpoint responde. Nesse caso a decisão sai do caminho inteiro, `/loja/openapi/v1.json`, que não é igual
ao `OpenApiDocumentPath`. O trace `(unmatched)` 404 é gravado.

**O conserto.** No momento em que o roteamento falha (`OpenWhenRoutingFailed`, no `FlowRequestState`), o caminho já está relativo ao `PathBase`. Se ele é o `OpenApiDocumentPath`, a requisição não é rastreada.

**O que este desenho não viu, e a auditoria achou no pacote real, em 29/12/2026.** Num `WebApplication` com só `app.UsePathBase(...)`, sem `UseRouting` explícito, o roteamento roda duas vezes. Na primeira, o caminho
ainda é o inteiro, e o trace já é aberto. Só na segunda o caminho está relativo. O conserto tem de valer nos dois casos: na segunda falha, o trace que já foi aberto é descartado. O teste ganha esse app, além do que chama
o `UseRouting` depois do `UsePathBase`.

1. **Só o `OpenApiDocumentPath` ganha isso.** O `ExcludePaths` e o `IncludePaths` continuam comparando o caminho inteiro num 404, como o README diz. Mudar os dois mudaria a configuração de quem já escreveu o
   prefixo.
2. A resposta também não leva o `X-NetApiFlow-TraceId`, porque não há trace.
3. A conta só roda quando o roteamento falha. A requisição que acha o endpoint não ganha trabalho novo, então não há medição de custo (D-396).
4. **O limite, que fica:** uma requisição que nunca chega ao roteamento continua decidida pelo caminho inteiro.

**Os textos, na mesma PR:** a seção "Paths under `UsePathBase`" dos dois READMEs e o comentário XML do `OpenApiDocumentPath` passam a dizer que esse caminho fica fora também quando nada responde nele.

**Os testes.** Um de integração, com o `PathBase` e sem o documento: o pedido dá 404, não vira trace e não leva o cabeçalho. O controle, no mesmo teste, é outro caminho que dá 404 e que **vira** trace, para o zero
querer dizer alguma coisa. Visto falhando antes, com a linha no `guards.json`. Os testes que já existem do `ExcludePaths` sob `PathBase` continuam como estão.

**Consumidores:** o README nos dois idiomas, o painel, que perde o ruído no Histórico e nas contagens, e o `CHANGELOG.md`, com uma linha em `### Fixed`. O `comparison` não muda, porque nenhum cenário dele cai nesse caso. O MCP, os
storages, a API pública, a demo, os samples e o board da Miro não são afetados: nenhum membro, rota ou diagrama muda.

**Pronto quando:** abrir o painel num app com `PathBase` e sem OpenAPI não grava nada, nos dois .NET; outro 404 continua gravado; e os textos dizem a regra nova.

## Tarefa 84.9: a tela de Fluxo para de se atualizar sozinha (item 138)

Por decisão da auditoria, em 29/12/2026. Entra na #783, junto da 84.8, em commit separado.

**O defeito.** Num `WebApplication` com `app.UsePathBase(...)`, a tela de Fluxo pede dados sem parar, com o app parado. A auditoria contou os pedidos a `/flow/api/*` de uma aba, em faixas de 5 segundos:

| Onde | Pedidos em cada faixa |
|---|---|
| Sob `/loja`, no pacote da `0.9.0` | 14, 24, 18, 18, 24 |
| Sob `/loja`, na `0.8.0` publicada | 14, 18, 24, 18, 18 |
| Na raiz | 8, 0, 0, 0, 0 |

São cerca de 4 por segundo em cada aba, para sempre, e com storage os pedidos vão ao banco do usuário. Não é regressão.

**A causa.** O roteamento roda duas vezes, como na 84.8. Na primeira falha, o pedido do próprio painel é publicado como `(unmatched)`. Quando o endpoint casa, o trace é descartado, e o descarte avisa com `TraceCompleted`
(`FlowRecorder.DiscardPublished`). A tela responde a esse evento com novos pedidos, e cada um deles faz o mesmo.

**O conserto.** Na falha de roteamento, a requisição não é publicada quando o caminho contém o `DashboardBasePath` como segmentos inteiros, ou termina com o `OpenApiDocumentPath`. A decisão fica para quando o endpoint casar
ou a requisição terminar.

1. **Nada se perde do que é gravado.** Uma rota do app que tenha o mesmo segmento, como `/loja/work/flow/1`, continua rastreada. Ela só deixa de aparecer na tela antes de o endpoint casar.
2. A comparação é por segmento inteiro: `/loja/flowers` não conta como `/flow`.

**O que fica, e o README passa a dizer.** Uma rota do app excluída com `WithoutNetApiFlowTracking()` ou com `ExcludePaths`, num app assim, ainda aparece como `(unmatched)` por um instante e não é gravada. Pelo código, o descarte dela também
manda o `TraceCompleted`, então a tela aberta se atualiza a cada chamada dessas. Não vira laço, porque não é o painel que a chama. A linha do README só se escreve depois que a auditoria confirmar no navegador.

**Os testes.** Um de integração, num `WebApplication` com só `UsePathBase`: um pedido ao painel não manda nenhum evento de trace. O controle, no mesmo teste, é uma rota comum do app, que manda. Outro prova que uma rota do app com o segmento
`/flow` no meio continua gravada. O primeiro é visto falhando antes do conserto e ganha a linha no `guards.json` (D-266).

**A prova da auditoria:** a mesma contagem por faixas de 5 segundos, sob `/loja` e na raiz, nos dois .NET.

**Consumidores:** o painel, o SSE, que deixa de levar esses eventos, o README nos dois idiomas e o `CHANGELOG.md`, com uma linha em `### Fixed`. O MCP, a API REST, os storages, a API pública, a demo, os samples e o board da Miro não são afetados: nenhum
membro, rota ou diagrama muda.

**Pronto quando:** com o app parado, a tela de Fluxo sob `PathBase` para de pedir dados, como na raiz, e as rotas do app continuam gravadas.

## O critério que vale para a fase inteira

- O gate do front limpo: `lint`, `format:check`, `test:ci` e `build`.
- **Nenhuma linha nova ou removida no `PublicAPI`,** e nenhuma rota nova.
- Cada PR com a seção "Consumidores do contrato" e a contagem de avisos do detector, antes e depois.
- Textos públicos sem número de decisão, fase ou item.
- **O custo:** nenhuma das tarefas toca o caminho da requisição.
- **O tamanho do painel.** As cinco tarefas do painel dizem no corpo da PR o tamanho do pacote inicial (`Initial total` do `npm run build`), antes e depois. Ele já passa do
  aviso de 600 kB desde a `0.8.0`. **O ponto de partida é 606,57 kB,** no painel e na demo, lido no CI da #753 (run 52372397060). Passar de 650 kB é ponto de parada: a Executora relata, e a
  auditoria decide.

## O fechamento

É da auditoria: os dois botões e o texto do SQL com o pacote real num banco real, com um usuário que escreve e um que só lê, um arquivo
exportado pela `0.8.0` aberto no painel, a legenda do gráfico nos tamanhos da 84.3, e a demo construída num navegador.

**Fechada pela auditoria (D-456).** O que cobre cada ponto, com os dados no `release-0.9.0.md`:

| Ponto | Onde foi provado |
|---|---|
| Os dois botões, com quem escreve e com quem só lê | A conferência da 84.0, com o PostgreSQL 17 |
| O comando SQL num banco real, e o arquivo exportado pela `0.8.0` | A lista da 84.1, com o PostgreSQL 17 e o LocalDB |
| A legenda do gráfico | A lista da 84.3, da G1 à G9 |
| A demo construída, num navegador | A lista da 84.2, no `96b81ac`, e os 149 passos de novo com a 84.6 |
| A linha de uma execução em andamento | A conferência da 84.6, com o `0.9.0-audit.19` |

O pacote inicial do painel foi de 606,57 kB, no começo da fase, para 612,08 kB. O ponto de parada, 650 kB, não foi atingido. O `docs/architecture.md` não mudou desde o `8d6a87d`, e a auditoria conferiu o board da Miro sem login, nos dois idiomas.

## Versionamento e fluxo

- `0.9.0`, a partir do `develop`. Uma PR por tarefa, na ordem 84.0, 84.1, 84.3, 84.6 e 84.2. A 84.4 é só de teste e entra logo depois de abrir a 84.0. A 84.5 é só do CI e vem depois da 84.4. **A 84.2 seria a última da fase,** depois de tudo que muda a tela ou as respostas gravadas, para a demo
  ser regravada uma vez só. Na prática, a 84.6 entrou depois dela. A demo não precisou ser regravada, porque a 84.6 só muda estilo, e a auditoria refez os cliques nela.
- A Executora abre a PR e para. O merge é da auditoria (D-198), e termina com a limpeza do ambiente.

## Fora de escopo

- Apagar um marco de deploy, ou dar outra hora a ele.
- Apagar só as traces filtradas.
- Um marco de deploy na demo.
- Os filtros do Histórico na demo, o item 108.
- As outras tags de um passo na tela. Só o `sql` entra.
- Colorir o comando ou reformatá-lo.
- O corte do texto do Npgsql, o item 111.
- Os dois botões de copiar o id do trace, que falham calados, o item 128.
- A comparação entre deploys, que saiu da versão (D-432).
- A atualização do site, que é passo do release.

## Relatório final

As sete PRs com o squash, o que a medição da limpeza mostrou, os números novos da demo, os comandos SQL que vão para o site, as guardas novas com o vermelho, e
o que ficou de fora, e por quê.
