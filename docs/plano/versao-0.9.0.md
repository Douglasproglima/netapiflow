# A `0.9.0`: proposta para o dono

**Estado (28/12/2026): proposta, e não plano.** A auditoria a pediu e a leva ao dono. Nenhuma fase é escrita antes do ok
dele. O molde é o `versao-0.8.0.md`. Este arquivo absorve o levantamento do que a `0.8.0` prometeu, que estava na #695.

**A proposta em uma frase:** cumprir as três mudanças prometidas, fechar um lote de nove acertos pequenos e entregar uma
novidade, a resposta para "o deploy deixou esta rota mais lenta?".

## As perguntas para o dono

| # | Pergunta | Recomendação da Planejadora |
|---|---|---|
| 1 | O lote dos nove acertos pequenos (94, 96, 97, 99, 100, 101, 102, 103 e 104) entra inteiro? | **Sim.** São pequenos e independentes. Dá para tirar qualquer um sem mexer nos outros |
| 2 | A novidade da versão é a regressão entre deploys (item 10)? | **Sim, com o desenho antes do código.** Sem ela, a `0.9.0` só tira coisas e conserta coisas. O limite: ela só serve a quem guarda as traces num banco |
| 3 | O painel ganha os dois botões, limpar as traces e marcar um deploy (item 98)? | **Sim, os dois.** O de marcar deploy é a porta de entrada do item 10. O de limpar apaga dado, então pede confirmação e some para quem só lê |
| 4 | O painel ao vivo com várias instâncias (item 7) continua de fora? | **Sim, até alguém pedir.** É o item mais caro da lista, e ninguém relatou precisar dele. Se você conhece alguém que precisa, a resposta muda |
| 5 | A `1.0` continua sem critério (item 22)? | **Sim, por enquanto.** Proponho só que a `0.9.0` não anuncie nenhuma remoção nova. Ela sai sem nada pendente de sair, e a conversa sobre a `1.0` pode voltar depois, se você quiser |

Se a resposta da 2 for não, saem o item 10 e a fase de desenho, e a versão fica com as promessas, o lote e, se você quiser, os
botões.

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
- **As chaves de configuração não mudam.** O teste `Configure_WithThePatternProjectionInConfiguration_IgnoresIt` prova que
  `NetApiFlow:IncludePatterns` já não chega às opções hoje. Tirar as propriedades não cala nenhuma configuração.

## Os candidatos

O texto curto de cada item está aqui porque a tabela do roadmap é renumerada. "Mecânico" quer dizer que a Executora faz sem
decisão nova (D-142). O tamanho é relativo, e não é prazo.

### O lote dos nove acertos

| Item | O que o usuário ganha | Tamanho | Decisão antes? | Recomendação |
|---|---|---|---|---|
| 97 | **As variáveis OTLP do backend funcionam.** Quem segue a página do Datadog e define `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` hoje fica sem dado e sem aviso. O README já alerta, e agora elas passariam a valer | Pequeno a médio | Regra curta no plano: a variável do sinal vence a geral, como no OpenTelemetry, e o `ConfigureOtlpExporter` do usuário vence as duas. Sem ADR | **Entra.** Muda o que o app faz para quem tem as duas definidas, e vai em `### Changed` |
| 100 | **A demo mostra um erro.** Ela é a vitrine e hoje tem zero traces de erro, então não mostra onde a falha nasceu | Pequeno | Mecânico. O sample já tem o caso: `/api/orders/2/confirm` falha, porque o pedido 2 não está pendente. Falta pôr a rota no gerador e regravar | **Entra**, por último, para regravar a demo uma vez só |
| 94 | **Um cliente que desiste não vira falha.** Com o EF Core, o passo do banco sai `Cancelled`, e o `Endpoint` da mesma requisição sai `Error` | Pequeno a médio | Medir na `0.8.0` publicada antes. Para e relata se o conserto mexer na API | **Entra.** É o mesmo tipo de engano que a `0.8.0` consertou no SqlClient |
| 96 | **Certeza sobre o painel ao vivo.** Um teste do stream falhou uma vez no CI, com um evento a menos de uma trace e um a mais da outra | Incerto, começa por uma investigação | Mecânico até achar a causa. Se for defeito do stream, o plano se ajusta | **Entra.** Ver a nota abaixo |
| 101 | **Um cliente do MCP recebe uma resposta que entende.** Um `GET` em `/flow/mcp` devolve o HTML do painel com 200 | Pequeno | Escolher a resposta. Proponho 405, a resposta HTTP para um método que a rota não atende. O 404 de quem não tem acesso não muda | **Entra** |
| 99 | **O painel abre atrás de um proxy com prefixo.** O README passa a citar o `X-Forwarded-Prefix`, e não só o `X-Forwarded-Host` | Pequeno, só texto | Mecânico | **Entra** |
| 103 | **O README diz quando o log de recuperação aparece.** Ele sai só depois de três falhas seguidas, e o texto pode ser lido como "sempre" | Pequeno | Proponho mudar só o texto. Uma linha a cada recuperação encheria o log de quem tem um banco instável | **Entra**, se reproduzido |
| 102 | **O README diz a verdade sobre o painel sem as tabelas.** A dúvida é se o detalhe de um passo de uma trace ao vivo dá 503 | Pequeno | Reproduzir primeiro | **Entra só a verificação.** Ver a nota abaixo |
| 104 | Nada no pacote. O script que confere a demo passa a aceitar a do site, que hoje pede um servidor improvisado no release | Pequeno | Mecânico | **Entra.** Serve já no release da `0.9.0` |

**O 102 e o 103 vieram de leitura de código, e ninguém os reproduziu.** O primeiro passo de cada um é reproduzir.

O que li no código em 28/12/2026, sem rodar nada, e que muda o tamanho de três itens:

- **O 102 pode não existir.** O detalhe da trace e o do passo procuram primeiro em memória, entre as ativas e as concluídas
  recentes, que são 500 por padrão. Só vão ao banco se não acharem. Por essa leitura, a trace ao vivo abre sem as tabelas, e o
  503 fica para a trace que já saiu da memória. O README fala em "a finished trace", o que combina. Se a reprodução confirmar, o item fecha sem código.
- **O 101 parece ser do roteamento.** O painel tem uma rota `GET` que pega tudo abaixo de `/flow/`. A documentação do SDK do
  MCP `2.3.1` diz que o `GET` não existe no modo sem sessão, que é o padrão, e então o painel responde no lugar dele. Se for isso, acontece também sem a troca do cookie, com quem tem
  acesso ao painel.
- **O 96 perde uma das hipóteses.** O roadmap supunha um evento repetido pelo replay da reconexão. O replay só roda quando o
  cliente manda o último id recebido, e esse teste não manda.

### A novidade: a regressão entre deploys (item 10)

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
- **Recomendação: entram os dois**, na mesma fase do item 10.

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

## As fases propostas, em ordem

| Fase | O que faz | Por que nesta ordem |
|---|---|---|
| 81 | **As promessas:** as duas propriedades, o `sql` do OTLP e o `persistence.failures` | É o obrigatório. Feito primeiro, a versão pode sair mesmo se o resto for cortado |
| 82 | **O lote:** 96, 94, 97, 101, 102, 103, 99 e 104 | Começa pelo 96, que pode revelar um defeito maior |
| 83 | **O desenho da regressão entre deploys (10),** sem código de produto, lido pela auditoria | O critério de "ficou mais lenta" se decide antes da tela |
| 84 | **O painel:** os botões (98), a regressão (10) e a demo com erro (100) | Uma fase só mexe nas telas, e a demo se regrava uma vez, no fim |

Cada fase fecha com a auditoria e o pacote real antes de a seguinte abrir.

## O release

- **O inventário completo é portão do release** (D-318, item 3), porque a `0.9.0` remove API pública. O roteiro é o da D-409: as quatro
  matrizes, a API por pacote, o README frase a frase nos dois idiomas, as telas clicando tudo e as superfícies fora da tela.
- **O inventário leva também o que a `0.8.0` não cobriu,** pela lista da passagem da auditoria: a troca do cookie junto de um
  `IFlowAccessFilter`, o `SampleApi.Controllers` rodando e um storage de terceiro compilado contra uma versão anterior.
- **O `net8.0` continua alvo.** Ele sai na primeira versão publicada em 10/05/2027 ou depois (ADR-0025).
- **O alerta do `domutils`** fecha quando a `0.9.0` chegar à `main` (D-429). Ele é só de build, e não apressa a versão.
- **A conta de teste do Datadog acaba em 02/01/2027.** A saída do `sql` se prova com um receptor OTLP no teste, sem precisar dela.

## O congelamento

Vale a regra da `0.7.0` e da `0.8.0`, desde o ok do dono: só entra segurança, regressão de uma PR da própria `0.9.0` e o que o
dono decidir de forma explícita. Achado novo vai para o roadmap.

## O que conferi e o que não conferi

- **Conferi no `develop` em `c9696f6`:** os dois `[Obsolete]` são os únicos do `src`; "0.9.0" no `src`, nos READMEs, no `CHANGELOG.md` e em
  `docs/`, fora do `docs/plano/`, só aparece nas promessas desta página; e a página de Release repete as três.
- **Só li o código, sem rodar:** tudo o que esta página diz sobre os itens 10, 96, 98, 100, 101, 102 e 103.
- **Não reproduzi nenhum item.** O 94 foi medido pela Executora no `develop`, e nunca numa versão publicada.
