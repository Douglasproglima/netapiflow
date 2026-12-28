# ADR-0032: um resumo por rota e por hora, para comparar antes e depois de um deploy

## Status
Proposto (28/12/2026)

Não é da `0.9.0` e não abre fase. O dono escolheu planejar este caminho na D-432.

## Discussion
Nasce só se o ADR for aceito.

## Contexto

A pergunta é: **"a rota `GET /orders/{id}` ficou mais lenta depois do `v1.4.2`?"** A Fase 83 mostrou que as traces não a respondem
(`fase-83-desenho-regressao-entre-deploys.md`):

- **A retenção apaga o "antes".** O padrão guarda 1000 traces. A auditoria mediu no SQL Server: com 200 traces antes do marco e 1000 depois, a
  limpeza apagou as 200.
- **A amostragem distorce a conta.** Ela guarda todas as lentas e só uma parte das rápidas.
- **O custo da leitura cresce com o tráfego.** Os dois bancos leem cada linha da janela para a memória do app.

O item 109 do roadmap propõe guardar um resumo: por rota e por hora, a contagem, os erros e um histograma das durações. Este ADR decide a forma dele. A
regra que chama uma rota de "mais lenta" é da Fase 83, e a tela é de uma fase futura.

**Como o código é hoje,** lido no `develop` em `4750118`:

- O `FlowRecorder.CompleteTrace` fecha a trace dentro do middleware, na thread da requisição, e dispara o `TraceReadyForPersistence`.
- Quem ouve é o `PersistenceWriter`. Ele faz o sorteio da amostragem primeiro, e depois põe a trace numa fila limitada.
- A requisição que passa do `MaxActiveTraces`, a de uma rota excluída e a do app com o rastreio desligado não chegam a esse ponto.
- Os marcos de deploy têm interface própria, o `IDeployAnnotationStore`, com tabela e criação de esquema separadas das traces.

## Decisão

**Cada processo soma as próprias requisições em memória, antes do sorteio, e grava de tempos em tempos linhas que são só dele. Quem lê soma as linhas.** Cada linha diz de que processo é,
e é isso que separa a versão antiga da nova.
O recurso só existe quando o storage registrado sabe guardar o resumo. Os detalhes estão nas respostas abaixo.

### 1. Onde a conta acontece, e quanto custa

**Num ouvinte próprio do `TraceReadyForPersistence`,** separado do `PersistenceWriter`. Ali a duração e o status já existem, e o sorteio ainda não
aconteceu. A fila cheia também não tira ninguém da conta.

O trabalho por requisição é achar o acumulador da rota, calcular a faixa da duração e somar em poucos contadores, com `Interlocked`. Nada de banco,
de espera ou de trava nesse caminho. O ouvinte engole e registra a própria falha: sem isso, uma exceção dele impediria a gravação da trace.

A gravação é de um `BackgroundService`, a cada 60 segundos.

**O custo depende de medição.** O que se espera é zero alocação depois da primeira requisição de cada rota na janela. A régua é a da D-396: a medida curta, contra a
versão publicada, nos dois TFMs. Uma alocação por requisição é ponto de parada.

**O que a conta não vê** é o que nunca vira trace, listado no contexto. A tela não pode dizer "todas as requisições". O texto é "todas as requisições rastreadas".

### 2. Várias instâncias: ninguém divide uma linha

**Cada linha tem um id aleatório e um dono só.** O processo cria o id quando abre uma rota numa janela. Duas instâncias que atendem a mesma rota na mesma
janela gravam duas linhas.

**A linha guarda o total acumulado, e não a diferença.** Gravar de novo troca a linha pelo total mais novo. Isso resolve o caso difícil: o banco confirma a
gravação, a resposta se perde na rede, e o app tenta outra vez. Com o total, repetir não muda nada. Com `contagem = contagem + diferença`, a tentativa contaria duas
vezes.

Nos dois bancos, isso é um "atualiza pelo id, e insere se não existe". Não há disputa pela linha, porque só um processo escreve nela.

**O retrato durante a soma.** A gravação lê os contadores enquanto as requisições somam. Por isso **a contagem é a soma das faixas lidas,** e não um
contador à parte: contagem e histograma nunca discordam. A requisição soma a faixa antes do erro, e a gravação lê os erros antes das faixas, então os erros
nunca passam da contagem. A soma das durações e o máximo podem ficar algumas requisições atrás. A gravação seguinte acerta.

**O preço** é uma linha por rota, por janela e por processo, e a soma na leitura. Um processo que reinicia no meio da janela abre linhas novas.

**A requisição que termina tarde.** A janela é a do início da requisição, como nas outras consultas. Se ela termina depois que a janela saiu da memória, o
processo abre outra linha, com outro id. Nunca escreve por cima da antiga.

### 3. O histograma

**Faixas exponenciais, na escala 3 do OpenTelemetry:** cada faixa é 9% mais larga que a anterior (`2^(1/8)`). De 100 µs a 100 s são 160 faixas, mais uma para o que fica
abaixo e uma para o que fica acima.

| Escala | Faixas de 100 µs a 100 s | Erro máximo, na mediana e no p95 | Erro médio, simulado |
|---|---|---|---|
| 2 | 81 | 9,1% | 4,4% |
| **3** | **160** | **4,4%** | **2,2%** |
| 4 | 320 | 2,2% | 1,1% |

- **O erro é da faixa,** e não da quantidade de execuções. Ele é a distância entre o valor exato e o meio da faixa, e vale igual para a mediana e para o p95.
- **Numa comparação, os dois lados erram.** Uma rota igual dos dois lados pode parecer até 9% mais lenta. A regra da Fase 83 só acusa a partir de 25%, então isso
  sozinho não acusa ninguém. Mas uma piora real de 25% pode aparecer como 15% ou como 36%. Quem quiser um limite menor precisa da escala 4.
- **Fora das faixas, o erro não tem limite.** Uma requisição de 5 minutos conta como "100 s ou mais". O resumo guarda também o máximo e a soma, para o topo e para a média.
- **O histograma conta todos os status,** como o `RouteStat` de hoje. Os erros e as canceladas têm contagem própria.

**Se as faixas mudarem numa versão futura,** a linha guarda a escala. As faixas de uma escala cabem inteiras nas da escala menor, de duas em duas, e a conversão não
acrescenta erro além do da escala menor. A leitura converte os dois lados para a menor. É o motivo de usar esta forma, e não uma lista de limites escolhida à mão.

### 4. O processo separa as versões, e a janela fica em uma hora

A primeira versão deste texto propunha janelas de 15 minutos. **Recomendo a ideia da auditoria no lugar delas: a linha diz de que processo é.** Um deploy troca os
processos, e cada linha já tem um dono só. As duas versões ficam em linhas diferentes, mesmo dentro da mesma hora.

**O que a linha guarda a mais:** o id do processo, sorteado na partida, a hora em que ele começou e a hora da última requisição somada na linha.

**Como a leitura separa.** Um processo pertence ao último marco antes da última requisição dele. Todas as linhas dele vão junto, também as de antes do marco.

1. **O "depois"** de um marco são os processos que pertencem a ele.
2. **O "antes"** são os que pertencem ao marco anterior. Se não há marco anterior, são os que pararam antes deste.
3. **A regra desiste do processo e usa a janela** em dois casos: um dos lados ficou sem processo, ou um processo do "depois" começou mais de uma hora antes do marco.
   Nos dois, o deploy não trocou os processos, ou o marco foi feito cedo ou tarde demais.

Ela olha a última requisição, e não a hora de partida, porque o processo novo começa **antes** do marco. O README manda marcar quando o deploy termina.

Para um deploy com a troca começando às 10:05 e o marco às 10:20:

| | Processo, com janela de 1 hora | Janela de 15 minutos, com folga |
|---|---|---|
| Quando o "depois" começa | Na primeira requisição da versão nova | 10:30 |
| O "antes" tem a versão nova misturada | Não | Sim, das 10:05 às 10:15. Precisa de folga, e a folga certa depende de quanto dura o deploy |
| Outro deploy às 10:50 | Compara as três versões. O processo da primeira parou antes das 10:20, e o da segunda, antes das 10:50 | Compara, com 15 minutos da segunda versão |
| O processo reinicia sem deploy (reciclagem do IIS, escala automática) | Não atrapalha. Quem parou antes do marco é do "antes", e quem nasceu depois é do "depois" | Não atrapalha |
| Uma configuração muda, e nada reinicia | Cai na regra da janela: o "antes" até 10:00 e o "depois" a partir de 11:00 | O "depois" a partir de 10:30 |
| O marco feito no começo do deploy | Cai na regra da janela | O "depois" mistura as versões até a troca terminar |
| O marco feito horas depois | Não compara certo | Não compara certo |
| Linhas | Uma por rota, hora e processo | Até quatro vezes mais |

O processo ganha no caso comum, que é o deploy gradual, e a janela ganha só quando nada reinicia. Por isso a janela de uma hora fica como reserva.

**O que continua errado com o processo, e a tela precisa saber:**

- **O começo da versão nova entra na conta.** As primeiras requisições de um processo são mais lentas, e estão na mesma linha das outras. A regra de comparar espera o
  processo novo ter um tempo mínimo de vida, e a hora de partida permite isso. O tempo fica para a fase.
- **Um processo da versão nova que morreu antes do marco** conta no "antes". É raro, e puxa os dois lados para perto: esconde uma piora, e não inventa uma.
- **Uma mudança só de configuração junto de um reinício por outro motivo** engana a regra, quando nenhum processo tem mais de uma hora.
- **A reserva por janela ainda pode misturar.** Ela tira da conta só a hora do marco. Se a troca começa às 09:50 e o marco é às 10:20, o "antes" termina às 10:00 e já tem dez
  minutos da versão nova. A tela diz quando a comparação foi feita pela janela.

**As três colunas valem mesmo se a regra mudar.** Elas custam pouco, e não dá para preenchê-las depois nas linhas antigas. As janelas são em UTC, e a linha guarda o
tamanho da dela.

**O número da versão do app não serve no lugar do processo.** Muita gente publica sem mudá-lo, e a linha diria que nada mudou.

### 5. O app que cai

**Perde o que não foi gravado, até 60 segundos de contagem daquele processo.** As outras instâncias não perdem nada, e o que já está no banco fica.

- **Num desligamento normal,** o serviço grava uma última vez. **Depende de prova:** um teste de host precisa mostrar que a última gravação acontece depois da
  última requisição, e dentro do prazo de desligamento.
- **Com o banco fora do ar,** o total continua em memória e vai na gravação seguinte. As janelas pendentes têm teto, e o que passa dele é descartado e contado
  numa métrica. O teto fica para a fase.
- **A tela diz de quando são os dados,** com a hora da última gravação.

### 6. Sem banco, e com storage de terceiro

**O recurso fica desligado, e o app não paga nada por ele.** Um deploy reinicia o processo, então um resumo só em memória nunca teria o "antes".

- **A forma é uma interface nova e opcional,** ao lado do `ITraceStore`, como a dos marcos. Ela grava as linhas, lê um intervalo e apaga as antigas. O PostgreSQL e o
  SQL Server a implementam.
- **O núcleo não registra uma versão em memória.** Sem implementação registrada, o ouvinte nem é ligado.
- **Um storage de terceiro continua compilando e carregando,** porque o `ITraceStore` não ganha membro. Quem o escreve implementa a interface nova se quiser. É a mesma
  proteção da D-246, sem precisar de implementação padrão.
- **A tela diz o motivo,** com o nome da causa: "o resumo por rota precisa de um storage que o guarde".

A interface e o tipo da linha são API pública nova, no núcleo. Os nomes ficam para a fase, com a folha da API.

### 7. A tabela nova

- **Com o `AutoCreateSchema` ligado,** o pacote a cria no primeiro uso, num comando separado do das traces. Se a criação falhar, as traces continuam sendo gravadas.
- **Com ele desligado,** o `schema.sql` ganha a tabela, e a partida avisa no log o que falta, como hoje. Quem atualiza roda o script de novo, e ele já é seguro para isso.
- **Quando ela falta,** só a parte do resumo avisa. O Histórico, o Fluxo e o Insights continuam. A mensagem de hoje não serve, porque diz que o storage não tem
  tabela nenhuma. A nova cita a tabela e o script.
- O CHANGELOG diz isso no começo. **Quem cria as tabelas à mão precisa agir.**

### 8. O tamanho e a retenção

**Retenção própria, em dias. Proponho 30.** Ela roda no mesmo serviço da limpeza de hoje e não olha o `MaxTraces` nem o `MaxAge`.

O máximo de linhas por dia é rotas × 24 horas × processos. Rota sem tráfego na hora não gera linha. Cada processo que nasce no meio da hora soma linhas, então um
app que reinicia sem parar passa desse número.

| API | Linhas por dia, no máximo | Em 30 dias |
|---|---|---|
| 20 rotas, 1 processo | 480 | 14.400 |
| 100 rotas, 4 processos | 9.600 | 288.000 |

- **O tamanho de cada linha depende de medição.** Gravar só as faixas ocupadas é o que se espera. Na simulação, uma linha com 300 execuções ocupou de 20 a 55 das 162.
- **A soma na leitura é na memória do app,** e não no banco. As faixas ficam compactadas numa coluna, e somá-las em SQL pediria um código para cada banco. Mas o app lê
  linha a linha e soma num acumulador por rota e por lado: a memória é a das rotas, e não a das linhas.
- **É diferente do que derrubou as traces.** Lá, as linhas crescem com o tráfego: com 10 requisições por segundo, um dia de cada lado são 1.728.000 linhas. Aqui, são
  no máximo 19.200 na segunda API, com qualquer tráfego. Uma hora de cada lado são cerca de 1.600. O tempo dessa leitura **depende de medição.**
- **Em memória,** uma rota com as 162 faixas em `int` ocupa 648 bytes, mais o objeto. Cem rotas são cerca de 65 KB por hora guardada.
- **O número de rotas por janela tem teto.** A rota é sempre o template, mas o método HTTP vem do cliente, e alguém pode inventar um método por requisição.

### 9. O botão de limpar da 84.0

**Ele não apaga o resumo,** como já não apaga os marcos. A confirmação da 84.0 diz o que apaga, e quando o resumo existir ela ganha a frase "o resumo por rota fica".

O motivo é técnico. Se ele apagasse, as outras instâncias gravariam de novo o total da janela em curso, e o que foi apagado voltaria em até um minuto. O resumo
também não tem dado sensível: só o método, o template da rota, contagens e durações.

**O efeito ruim, dito:** quem limpa depois de um teste de carga continua com o teste dentro do resumo até a retenção levar.

## Alternativas

| Alternativa | Por que perde |
|---|---|
| **Não fazer** | É a mais barata, e continua valendo se ninguém pedir. O marco no Histórico fica, e a pergunta fica sem resposta. **Quem já exporta métricas tem a resposta fora daqui:** o ASP.NET Core publica o `http.server.request.duration` por rota desde o .NET 8. O resumo só serve a quem não tem esse backend, que é quem o NetApiFlow atende |
| **Comparar as traces** (a opção A da Fase 83) | Pequena, sem tabela nova. Só responde a quem aumentou a retenção e não usa amostragem |
| **Aumentar a retenção padrão** | Não resolve a amostragem. Muda o tamanho do banco de todo mundo, para um recurso que nem todos usam |
| **Uma linha por rota e janela, somada pelas instâncias** | Menos linhas. A soma é atômica no banco, mas uma tentativa repetida conta duas vezes, e todas as instâncias disputam as mesmas linhas a cada minuto |
| **Calcular o resumo no banco, a partir das traces** | Zero custo por requisição. A conta vem depois do sorteio e corre contra a retenção, que são os dois problemas de partida |
| **Janelas de 15 minutos, sem olhar o processo** | A comparação está no item 4. Mistura as versões num deploy gradual e custa até quatro vezes mais linhas |
| **Guardar cada duração** | Exato. O volume cresce com o tráfego, e a leitura volta a ser cara |
| **t-digest ou parecido** | Erra menos nas pontas. O resultado da soma depende da ordem, o que complica o teste, e o código próprio é maior. O núcleo não aceita dependência |

## O que depende de medição

Nenhum destes números existe hoje. A fase começa por eles, antes da tela.

| O que medir | Para o quê |
|---|---|
| O tempo e a alocação por requisição, nos dois TFMs, com e sem o recurso | Ponto de parada: qualquer alocação por requisição. O limite de tempo é da auditoria |
| Várias instâncias gravando, uma delas morta à força, nos dois bancos | A soma no banco é igual à contagem de quem mandou as requisições, menos o que não foi gravado |
| Uma requisição terminando enquanto a janela sai da memória | Nenhuma contagem perdida nem repetida |
| O tamanho da linha e o tempo da leitura de um dia de cada lado, na API de 100 rotas e 4 processos | Dizer se a retenção de 30 dias se sustenta, e se a soma pode ficar no app |
| Um deploy gradual de verdade, com duas versões convivendo, mais um reinício sem deploy e uma troca só de configuração | A regra que separa os processos. A tabela do item 4 é raciocínio, conferido só num script |
| O erro do histograma com durações reais | O erro máximo é conta. O médio saiu de durações inventadas |
| A última gravação no desligamento | Prova o item 5 |

## O que o dono decide

1. **Fazer ou não.** Aceitar este ADR não abre a fase.
2. **A retenção:** 30 dias, ou outro número.

## Consequências

- Comparar um deploy passa a funcionar com a retenção padrão e com a amostragem ligada, para quem usa banco. O Insights pode usar o mesmo resumo para janelas
  longas, que é parte do item 107.
- Quem usa banco ganha uma tabela, uma gravação por minuto e por rota ativa, e um trabalho pequeno por requisição.
- O núcleo ganha uma interface pública e a obrigação de mantê-la (ADR-0029).
- O resumo não separa tenant nem passo. Incluir um deles multiplica as linhas, e pede decisão nova. O processo está na linha, e a tela não o mostra.
- Não reabrir sem dado novo: a linha com um dono só e o total no lugar da diferença. É o que faz a conta fechar.

## De onde vêm os números

- **Lido no código,** em `4750118`: o ponto de `CompleteTrace`, a ordem do sorteio, a leitura do `RouteStat`, os marcos e a criação do esquema.
- **Conta:** o erro máximo das faixas, as linhas por dia e os bytes em memória.
- **Simulado** num script descartável em 28/12/2026: durações lognormais com três dispersões, 30, 100 e 1000 execuções, 1500 repetições por caso e semente fixa. As
  faixas ocupadas saíram de 300 repetições. A conversão da escala 3 para a 2 deu a mesma faixa em 200 mil valores.
- **Conferido num script,** com horários inventados: a regra do processo em sete cenários, com deploy gradual, dois deploys próximos, reciclagem, troca só de
  configuração, e marco cedo ou tarde. Não prova nada sobre um app real.
- **Documentação pública:** a escala e a conversão entre escalas, no
  [modelo de dados de métricas do OpenTelemetry](https://opentelemetry.io/docs/specs/otel/metrics/data-model/); a métrica por rota, nas
  [métricas do ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/log-mon/metrics/built-in?view=aspnetcore-10.0).
- **Não rodei** o produto para este texto.
