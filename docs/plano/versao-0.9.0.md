# A `0.9.0`: as promessas, dez acertos e o painel

**Estado (29/12/2026):** as quatro fases estão fechadas (D-456), e a PR do release é a #776. O que segue é o plano como foi aprovado, com o que mudou dito logo abaixo. O estado de cada fase está no `README.md`, e o do release, no `release-0.9.0.md`.

**Plano aprovado pelo dono em 28/12/2026 (D-430), relatado pela auditoria.** Nasceu como proposta da Planejadora no mesmo dia, e a
auditoria a leu e a levou a ele. O escopo está congelado desde então. O molde é o `versao-0.8.0.md`. Este arquivo absorveu o
levantamento do que a `0.8.0` prometeu.

**A versão em uma frase:** cumprir as três mudanças prometidas, fechar um lote de dez acertos e pôr no painel o que a API já
fazia: limpar as traces, marcar um deploy e mostrar o texto do SQL.

**Mudou em 28/12/2026, por decisão do dono (D-432), relatada pela auditoria.** Depois do desenho da Fase 83, a regressão entre deploys (item
10) saiu da versão, e o texto do SQL na tela (item 106) entrou. As seções abaixo sobre o item 10 ficam como registro da proposta.

**Mudou de novo no mesmo dia, por decisão do dono (D-438), relatada pela auditoria.** A origem do erro que aponta o passo errado (itens 112, 113 e
114) entrou, como Tarefa 82.7. O item 115, o 5xx sem exceção num controller, entrou na mesma tarefa, também por decisão dele (D-442).

## O que o dono decidiu (28/12/2026)

A auditoria levou as cinco perguntas com as recomendações abaixo, e o dono aprovou o escopo inteiro de uma vez. Ele não comentou
nenhuma pergunta em separado, então cada recomendação vale como está escrita.

| # | Pergunta | Recomendação, aprovada |
|---|---|---|
| 1 | O lote dos dez acertos (94, 96, 97, 99, 100, 101, 102, 103, 104 e 105) entra inteiro? | **Sim.** Quase todos são pequenos. O 102 e o 105 andam juntos, e dá para tirar qualquer um dos outros sozinho |
| 2 | A novidade da versão é a regressão entre deploys (item 10)? | **Sim, com o desenho antes do código.** Sem ela, a `0.9.0` só tira coisas e conserta coisas. O limite: ela só serve a quem guarda as traces num banco. Se o desenho mostrar que não compensa, a versão sai sem ela |
| 3 | O painel ganha os dois botões, limpar as traces e marcar um deploy (item 98)? | **Sim, os dois.** O de marcar deploy é a porta de entrada do item 10. O de limpar apaga dado, então pede confirmação e some para quem só lê |
| 4 | O painel ao vivo com várias instâncias (item 7) continua de fora? | **Sim, até alguém pedir.** É o item mais caro da lista, e ninguém relatou precisar dele. Volta se aparecer demanda real |
| 5 | A `1.0` continua sem critério (item 22)? | **Sim, por enquanto.** A `0.9.0` só não anuncia nenhuma remoção nova: ela sai sem nada pendente de sair, e a conversa sobre a `1.0` pode voltar depois |

A aprovação do item 10 não prende a versão: há um ponto de corte depois do desenho, na seção das fases.

## O obrigatório: o que a `0.8.0` prometeu

As três promessas estão no `CHANGELOG.md` e na página de Release da `0.8.0`. Quem lê a versão publicada conta com elas.

| O que muda | O que o usuário percebe | Onde está prometido |
|---|---|---|
| `NetApiFlowOptions.IncludePatterns` e `ExcludePatterns` saem. Ficam `IncludedPaths` e `ExcludedPaths` | Quem lê os nomes antigos no código para de compilar, e troca o nome. Já recebe o aviso desde a `0.8.0` | O `[Obsolete]` dos dois, `CHANGELOG.md` e página de Release |
| O export OTLP para de mandar o atributo `sql`. Fica o `db.query.text`, com o mesmo texto | Uma busca ou um alerta por `sql` no Datadog, no Jaeger ou em outro backend para de achar resultado. O painel, o REST, o SSE, o MCP e os storages continuam com `sql` | `CHANGELOG.md`, página de Release, os dois READMEs e o guia do Datadog |
| O `netapiflow.persistence.failures` conta só a trace que falhou ao gravar. A fila cheia fica só no `netapiflow.persistence.dropped` | Um alerta no `failures` deixa de disparar com a fila cheia. Quem quer esse aviso troca para o `dropped` | `CHANGELOG.md`, página de Release e os dois READMEs |

O compilador só avisa da primeira. As outras duas quebram em silêncio, então abrem a lista "check these first" da página de
Release.

### O que muda junto

- **O teste dos `[Obsolete]`.** Os dois são os únicos do `src`. Sem eles, o `ShouldNotBeEmpty()` do `ObsoleteMessageTests` falha. A
  proposta é trocá-lo por um teste do regex contra um texto fixo, com as formas que a 77.4 provou. A linha
  `77-4-obsolete-names-replacement-and-version` do `guards.json` muda no mesmo commit (D-266).
- **Os testes dos nomes antigos.** O `PathOptionNamesTests` compara os nomes antigos com os novos, e essa parte sai.
- **Os testes das outras duas promessas.** O `SqlStatementExportTests` afirma hoje que o export leva os dois atributos. O
  `FlowMetricsMeterFactoryTests` afirma que a fila cheia soma nos dois contadores. Os dois passam a afirmar o contrário.
- **A API pública.** Duas linhas `*REMOVED*` no `PublicAPI.Unshipped.txt` do núcleo, e a supressão da validação de pacote contra a
  `0.8.0`, que sai depois da publicação (D-402).
- **A comparação com a `0.8.0`.** Se um cenário vir a diferença, ela entra no `expected-differences.json`, com a frase no
  `CHANGELOG.md`.
- **Os textos que dizem "0.9.0".** Nos dois READMEs e no guia do Datadog, a frase passa ao presente na PR que muda o código.
- **O `sql` não é só apagar uma linha.** O `FlowSpan` recebe o `sql` por uma cópia das tags da `Activity`, e o painel depende dela.
  A `Activity` passa a ter só o `db.query.text`, e a cópia o grava como `sql`. Ela não pode mexer numa tag `sql` nem numa
  `db.query.text` que o próprio usuário gravou num passo dele. É a parte com mais risco das três, e pede teste dos dois casos, no
  SqlClient e no EF Core.
- **O `persistence.failures` perde uma parte só.** Hoje ele soma em três lugares: a gravação que falha, a trace descartada nos 30
  segundos de espera depois de três falhas (`DiscardWhileWaiting`) e a fila cheia (`Enqueue`). **Só a fila cheia sai.** A trace
  descartada na espera continua contando, porque se perdeu por falha do storage. Um teste afirma isso.
- **As chaves de configuração não mudam.** O teste `Configure_WithThePatternProjectionInConfiguration_IgnoresIt` prova que
  `NetApiFlow:IncludePatterns` já não chega às opções hoje. Tirar as propriedades não cala nenhuma configuração.

## Os candidatos

O texto curto de cada item está aqui porque a tabela do roadmap é renumerada. "Mecânico" quer dizer que a Executora faz sem
decisão nova (D-142). O tamanho é relativo, e não é prazo.

### O lote dos dez acertos

| Item | O que o usuário ganha | Tamanho | Decisão antes? | Recomendação |
|---|---|---|---|---|
| 97 | **As variáveis OTLP do backend funcionam.** Quem segue a página do Datadog e define `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` hoje fica sem dado e sem aviso. O README já alerta, e agora elas passariam a valer | Pequeno a médio | Regra curta no plano: a variável do sinal vence a geral, como no OpenTelemetry, e o `ConfigureOtlpExporter` do usuário vence as duas. Sem ADR | **Entra.** Muda o que o app faz para quem tem as duas definidas, e vai em `### Changed` |
| 100 | **A demo mostra um erro.** Ela é a vitrine e hoje tem zero traces de erro, então não mostra onde a falha nasceu | Pequeno | Mecânico. O sample já tem o caso: `/api/orders/2/confirm` falha, porque o pedido 2 não está pendente. Falta pôr a rota no gerador e regravar | **Entra**, por último, para regravar a demo uma vez só |
| 94 | **Um cliente que desiste não vira falha.** Com o EF Core, o passo do banco sai `Cancelled`, e o `Endpoint` da mesma requisição sai `Error` | Pequeno a médio | Medir na `0.8.0` publicada antes. Para e relata se o conserto mexer na API | **Entra.** É o mesmo tipo de engano que a `0.8.0` consertou no SqlClient |
| 96 | **Certeza sobre o painel ao vivo.** Um teste do stream falhou uma vez no CI, com um evento a menos de uma trace e um a mais da outra | Incerto, começa por uma investigação | Mecânico até achar a causa. Se for defeito do stream, o plano se ajusta | **Entra.** Ver a nota abaixo |
| 101 | **Um cliente do MCP recebe uma resposta que entende.** Um `GET` em `/flow/mcp` devolve o HTML do painel com 200, já no quick start | Pequeno | A resposta é 405, que a especificação do MCP pede. O 404 de quem não tem acesso não muda | **Entra.** Reproduzido na `0.8.0` publicada |
| 99 | **O painel abre atrás de um proxy com prefixo.** O README passa a citar o `X-Forwarded-Prefix`, e não só o `X-Forwarded-Host` | Pequeno, só texto | Mecânico | **Entra** |
| 103 | **O README diz quando o log de recuperação aparece.** Ele sai só depois de três falhas seguidas, e o texto pode ser lido como "sempre" | Pequeno | Proponho mudar só o texto. Uma linha a cada recuperação encheria o log de quem tem um banco instável | **Entra.** Reproduzido na `0.8.0` publicada |
| 102 | **O passo de uma trace em memória abre mesmo sem o banco.** Hoje, sem as tabelas, clicar num passo dá 503, até numa trace em andamento. O README diz que a visão ao vivo continua | Pequeno a médio, com código | Regra curta no plano: o passo que está em memória abre sem a mediana quando o storage falha. Medir também o banco fora do ar | **Entra.** Reproduzido na `0.8.0` publicada |
| 105 | **O painel volta a abrir passos depois de um erro.** Hoje, um erro ao abrir um passo faz os cliques seguintes não fazerem nada, sem aviso, até recarregar a página | Pequeno | Mecânico. A mensagem de erro sai nos dois idiomas (D-406) | **Entra,** junto do 102. Reproduzido na `0.8.0` publicada |
| 104 | Nada no pacote. O script que confere a demo passa a aceitar a do site, que hoje pede um servidor improvisado no release | Pequeno | Mecânico | **Entra.** Serve já no release da `0.9.0` |

**O que a auditoria mediu em 28/12/2026,** num app `net10.0` novo com os pacotes `0.8.0` do nuget.org. O storage era simulado, um
`ITraceStore` que falha sob comando, e não um banco real:

- **O 102 existe, e pede código.** Sem as tabelas, o detalhe da trace dá 200, e o detalhe do passo dá 503, com a trace em andamento
  e também com ela terminada e ainda em memória. O `GetSpanDetail` acha o passo em memória, mas depois sempre chama o
  `GetComponentStatsAsync` do storage para a mediana. O banco fora do ar passa pela mesma chamada e não foi medido. O README
  também muda: "The live view keeps working" é falso para o passo, e "a finished trace" só dá 503 depois de sair da memória.
- **O 105 é novo, e apareceu no mesmo teste.** Com o storage funcionando, dois cliques abrem dois passos. Sem as tabelas, um clique
  dá 503 e a tela não avisa. O storage volta, e os cliques seguintes não fazem requisição nenhuma. No
  `flow-page.component.ts`, o `switchMap` do `api.getSpan` não trata erro, e o primeiro encerra a assinatura. O painel já tem o
  `catchAsResult` para isso. A tarefa procura o mesmo padrão no resto do painel. Não é hotfix: não é regressão nova, nem
  severidade alta (D-205).
- **O 101 acontece sem a troca do cookie.** Em `Development`, com o painel e o MCP do quick start, o `GET` dá 200 `text/html`, também
  com `Accept: text/event-stream`. O `POST` responde certo. A causa provável é a rota `GET` do painel que pega tudo abaixo de `/flow/`,
  porque o SDK do MCP não abre o `GET` no modo sem sessão, que é o padrão.
- **O 103 é como o roadmap dizia.** Com uma e com duas falhas, nenhuma linha de recuperação. Com três, uma linha.

**O 405 do item 101 vem da especificação do MCP.** A revisão `2025-11-25`, seção
[Listening for Messages from the Server](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports), obriga o servidor a
responder ao `GET` com `text/event-stream` ou com 405. A revisão `2026-07-28` tirou o `GET` do transporte e recomenda o 405 ao
cliente antigo que ainda o mandar
([Earlier Streamable HTTP Revisions](https://modelcontextprotocol.io/specification/2026-07-28/basic/transports/streamable-http)).

**O 96 perde uma das hipóteses, pela leitura do código.** O roadmap supunha um evento repetido pelo replay da reconexão. O replay só
roda quando o cliente manda o último id recebido, e esse teste não manda.

### A novidade: a regressão entre deploys (item 10). Saiu da versão (D-432)

**O desenho mostrou que não compensa agora.** A retenção padrão apaga o "antes", e a amostragem distorce a conta. O caminho é o item 109, um resumo por
rota e por hora. O texto a seguir é o da proposta.

- **O que o usuário ganha.** Ele marca o deploy, e o painel responde "a rota `GET /orders/{id}` ficou 40% mais lenta depois do `v1.4.2`".
  Hoje ele vê o marco no Histórico e compara os números na mão.
- **O limite, que precisa ficar claro.** Reiniciar o app apaga o que está em memória, e um deploy reinicia o app. Sem o storage de PostgreSQL ou de SQL Server, não existe "antes" para comparar. A tela precisa dizer isso, em vez de mostrar uma comparação vazia.
- **O tamanho.** Médio a grande. As peças existem: o marco do deploy e as estatísticas por rota numa janela de tempo, com a contagem,
  a mediana e o p95. Falta a comparação, a regra e a tela.
- **A decisão antes do código.** O desenho responde qual janela comparar, quantas execuções são o mínimo, a partir de quanto é "mais lenta" e o que
  fazer com a amostragem, que guarda mais traces lentas do que rápidas. Não prevejo ADR. Se o desenho pedir membro novo no `ITraceStore`, para e volta à auditoria.
- **Recomendação: entra.**

### Os botões do painel (item 98)

- **O que o usuário ganha.** Limpar as traces e marcar um deploy pela tela, sem `curl`. A API tem as duas rotas desde a `0.1.0`.
- **O tamanho.** Pequeno a médio. O `writeAllowed` da `0.8.0` já diz quem pode escrever, e o painel já tem as duas chamadas no
  código. Faltam a tela, a confirmação e as frases nos dois idiomas. Na demo, que não tem servidor, os botões não aparecem.
- **A decisão antes.** Só a do dono, porque é tela nova e uma delas apaga dado. Sem ADR.
- **Recomendação: entram os dois**, na Fase 84.

### O texto do SQL na tela (item 106). Entrou depois (D-432)

- **O que o usuário ganha.** Quem liga o `CaptureSqlText` vê o comando nos detalhes do passo. Hoje o texto só chega pela API.
- **O tamanho.** Pequeno a médio, só no painel. Sem campo novo na API.
- **Por que entra com o escopo congelado.** É decisão explícita do dono.

### O que fica de fora

| Item | O que é | Por que fica de fora |
|---|---|---|
| 7 | O painel ao vivo com várias instâncias atrás de um balanceador. Hoje cada réplica mostra só as próprias requisições em andamento | Grande, com ADR antes: a visão ao vivo passaria a ler do banco, e cada trace levaria o id da instância. Ninguém pediu. O README já diz o limite |
| 22 | O caminho para a `1.0` | Não é tarefa, é critério do dono. Ele disse em 02/12/2026 que não há um (`versao-0.8.0.md`, pergunta 5). **A `0.9.0` não é candidata à `1.0`** |
| 93 | Em `Development`, a trace que o cliente aborta depois de a resposta começar termina `Success` | Só em `Development`, raro, e não medido numa versão publicada |
| 2, 4, 5, 6, 13, 14 e 15 | Os mesmos que a `0.8.0` deixou de fora | Nada mudou neles, e cada um pede uma decisão própria antes |
| 58 | Tirar o `InternalsVisibleTo` do painel | Decisão do dono na `0.8.0` (ADR-0030) |
| 1, 20 e 21 | A divulgação e os textos de posicionamento | São do dono (D-329) |

O item 32, os nomes inconsistentes da API, não é candidato. A `0.8.0` o entregou (D-381), e o que resta dele é a remoção prometida.

## As fases, em ordem

| Fase | O que faz | Por que nesta ordem |
|---|---|---|
| 81 | **As promessas:** as duas propriedades, o `sql` do OTLP e o `persistence.failures` | É o obrigatório. Feito primeiro, a versão pode sair mesmo se o resto for cortado |
| 82 | **O lote:** 96, 94, 102, 105, 97, 101, 103, 99 e 104, mais o 112, o 113 e o 114 (D-438) e o 115 (D-442) | Começa pelo 96, que pode revelar um defeito maior |
| 83 | **O desenho da regressão entre deploys (10),** sem código de produto, lido pela auditoria | O critério de "ficou mais lenta" se decide antes da tela |
| 84 | **O painel:** os botões (98), o texto do SQL (106), a legenda do gráfico que cobre o primeiro passo (121, D-450) e a demo com erro (100), com o clique num passo que hoje abre vazio nela (110, D-433) | Uma fase só mexe nas telas, e a demo se regrava uma vez, no fim |

Cada fase fecha com a auditoria e o pacote real antes de a seguinte abrir.

**O ponto de corte, já usado (D-432).** O item 10 saiu, e o 98 e o 100 ficaram na Fase 84. O texto era: se o desenho da 83 mostrar que o item 10 não compensa, ele sai, e a `0.9.0` pode ser publicada só com a 81 e a
82. Nesse caso, o dono decide se os botões (98) e a demo com erro (100) entram antes ou ficam para a versão seguinte.

## O release

- **O inventário completo é portão do release** (D-318, item 3), porque a `0.9.0` remove API pública. O roteiro é o da D-409: as quatro
  matrizes, a API por pacote, o README frase a frase nos dois idiomas, as telas clicando tudo e as superfícies fora da tela.
- **O inventário leva também o que a `0.8.0` não cobriu,** pela lista da passagem da auditoria: a troca do cookie junto de um
  `IFlowAccessFilter`, o `SampleApi.Controllers` rodando e um storage de terceiro compilado contra uma versão anterior.
- **O `net8.0` continua alvo.** Ele sai na primeira versão publicada em 10/05/2027 ou depois (ADR-0025).
- **O alerta do `domutils`** fecha quando a `0.9.0` chegar à `main` (D-429). Ele é só de build, e não apressa a versão.
- **A conta de teste do Datadog acaba em 02/01/2027.** A saída do `sql` se prova com um receptor OTLP no teste, sem precisar dela.

## O congelamento

Vale a regra da `0.7.0` e da `0.8.0`, desde o ok do dono em 28/12/2026 (D-430): só entra segurança, regressão de uma PR da própria `0.9.0` e o que o
dono decidir de forma explícita. Achado novo vai para o roadmap.

## O que conferi e o que não conferi

- **Conferi no `develop` em `c9696f6`:** os dois `[Obsolete]` são os únicos do `src`; "0.9.0" no `src`, nos READMEs, no `CHANGELOG.md` e em
  `docs/`, fora do `docs/plano/`, só aparece nas promessas desta página; e a página de Release repete as três.
- **Só li o código, sem rodar:** o que esta página diz sobre os itens 10, 96, 98 e 100, e as causas do 101, do 102 e do 105.
- **Quem mediu os itens 101, 102, 103 e 105 foi a auditoria,** na `0.8.0` publicada. Eu não repeti.
- **O 94 e o 96 continuam sem reprodução numa versão publicada.** A Executora mediu o 94 no `develop`, e o 96 só falhou no CI.
