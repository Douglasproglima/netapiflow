# Fase 83: o desenho da regressão entre deploys (item 10, D-430, terceira fase da `0.9.0`)

**Estado (28/12/2026):** **fechada, só com o desenho.** A auditoria aprovou, e o dono escolheu a opção B (D-432). A comparação sai da `0.9.0`. Nenhum código de produto.

A pergunta que a novidade responderia: **"a rota `GET /orders/{id}` ficou mais lenta depois do `v1.4.2`?"**

## A resposta curta

**Dá para fazer sem membro novo no `ITraceStore`. Mesmo assim, recomendo não fazer na `0.9.0`.**

- **A retenção padrão apaga o "antes".** São 1000 traces no total, também no PostgreSQL e no SQL Server. Com 1 requisição por segundo, 1000 traces
  são cerca de 17 minutos.
- **A amostragem impede a resposta.** Quem tem muito tráfego é quem a liga, e ela distorce os números que seriam comparados.
- **Sem banco, não há "antes".** Reiniciar o app apaga as traces e os marcos.

Com a configuração padrão, a tela diria "não dá para comparar" quase sempre. Quem mais precisa da resposta, o app em produção com tráfego, é quem
menos a teria.

O caminho que resolve os três é guardar um resumo por rota e por hora, e não comparar traces. Ele pede uma tabela nova e um ADR, então não
cabe na `0.9.0`.

## O que o dono decidiu

**A opção B, em 28/12/2026.** O resumo por rota e por hora é o item 109 do roadmap, e pede ADR antes de qualquer fase.

| Opção | O que o usuário ganha | O que custa |
|---|---|---|
| **A. Fazer agora, com as traces** | A resposta, só para quem tem banco, aumentou a retenção e não usa amostragem. Os outros leem por que não dá | Pequeno a médio: uma rota REST e um cartão na tela Insights. Sem API pública nova |
| **B. Não fazer agora, e planejar o resumo por hora** (recomendada) | Nada na `0.9.0`. Numa versão seguinte, a resposta com a retenção padrão e com amostragem | Um ADR, uma tabela nova nos dois bancos e membro novo no storage. É grande |
| **C. Tirar do roadmap** | Nada. O marco no Histórico continua | Zero |

Se for B ou C, a Fase 84 fica com os botões (98) e a demo com erro (100), e a versão sai mais cedo.

O resto deste arquivo é o desenho da opção A, pronto para virar tarefa, e o esboço da B.

## O que o `ITraceStore` já responde

Lido no `develop` em `eaf35b6`:

- **`GetRouteStatsAsync(from, to)`** dá, por método e rota, a contagem, os erros, a mediana, a média, o p95 e o máximo. Duas chamadas, uma para
  cada lado do marco, bastam.
- **`IDeployAnnotationStore.QueryAsync(from, until)`** dá os marcos, e com eles os vizinhos.
- **O que ele não responde:** as durações uma a uma, a taxa de amostragem da época, e qualquer coisa que a retenção já apagou.
- **O custo.** Os dois bancos leem todas as linhas da janela para a memória do app e calculam lá. Uma hora com 10 requisições por segundo são 36
  mil linhas de cada lado. Um dia são 864 mil. Por isso a janela curta é o padrão.

## As seis perguntas

### 1. Qual janela se compara

**Uma hora de cada lado do marco, com 5 minutos de folga.** O usuário pode trocar para 24 horas.

Para um marco às 10:00, o antes vai de 08:55 a 09:55, e o depois, de 10:05 a 11:05.

- **A folga** existe porque o README manda marcar depois que o deploy termina. Perto do marco, as duas versões podem estar atendendo juntas, e as
  primeiras requisições de um processo novo são mais lentas.
- **O depois ainda incompleto** é usado como está, até agora. A tela diz o horário e a contagem dos dois lados, sempre.
- **Dois deploys próximos:** nenhum lado atravessa outro marco. Com o `v1.4.2` às 10:00 e o `v1.4.3` às 10:20, o antes do `v1.4.3` vai de 10:05 a
  10:15. São 10 minutos, e só as rotas com execuções bastantes entram. Com 10 minutos ou menos entre os marcos, a folga come tudo, e a tela diz
  "o deploy anterior foi perto demais".
- **O limite:** uma hora de cada lado compara horários diferentes do dia. Se o tráfego muda, a rota pode ficar mais lenta sem culpa do deploy. A
  tela diz "depois do `v1.4.2`", e nunca "por causa do `v1.4.2`".

### 2. Quantas execuções são o mínimo

**30 de cada lado.** Abaixo disso, a rota não é comparada, e a linha diz o motivo com os números: "12 execuções antes e 340 depois. São
precisas 30 de cada lado."

O detalhe do passo lento, da `0.8.0`, usa 10. Lá ele olha uma trace. Aqui a tela acusa um deploy, e o erro custa mais.

### 3. O que é "mais lenta"

**Só a mediana acusa.** O p95 aparece ao lado, sem acusar. As três condições valem juntas:

1. a mediana subiu 25% ou mais;
2. a mediana subiu 5 ms ou mais;
3. a subida é maior do que a oscilação da própria rota.

A terceira usa o que o `RouteStat` já tem: a distância entre o p95 e a mediana diz quanto a rota oscila, e a contagem diz quanto confiar. A
conta é `ln(depois / antes) > 3 × √(e₁² + e₂²)`, em que `e = 1,2533 × ln(p95 / mediana) / 1,645 / √execuções` para cada lado.

| Rota | Antes (execuções, mediana, p95) | Depois | Resultado |
|---|---|---|---|
| Lenta de verdade | 340, 100 ms, 180 ms | 290, 142 ms, 250 ms | **Mais lenta, 42%.** O limite da oscilação era 11% |
| Rápida demais para importar | 900, 2 ms, 4 ms | 850, 3 ms, 6 ms | Não acusa. Subiu 50%, mas só 1 ms |
| Poucas execuções e muita oscilação | 40, 100 ms, 400 ms | 35, 140 ms, 560 ms | Não acusa. Subiu 40%, e o limite da oscilação era 108% |
| Mudança pequena | 500, 100 ms, 180 ms | 480, 118 ms, 210 ms | Não acusa. Subiu 18% |

**Por que não o p95.** Simulei a mesma rota dos dois lados, sem mudança nenhuma, com 100 execuções e oscilação média. O p95, com as duas
primeiras condições, acusou cerca de 10% das vezes. A mediana, cerca de 2%.

**Por que a terceira condição.** Com 2% por rota, uma API de 20 rotas teria um alarme falso em cerca de um deploy a cada três. A tabela tem o que a
simulação deu, em duas mil repetições por caso:

| Rota simulada, execuções por lado | Alarme falso sem a 3ª | Alarme falso com a 3ª | Acerta uma piora de 40%, com a 3ª | Acerta o dobro, com a 3ª |
|---|---|---|---|---|
| Estável, 30 | 1,1% | 0,1% | 65% | 100% |
| Estável, 100 | 0,0% | 0,0% | 98% | 100% |
| Oscilação média, 30 | 13,8% | 0,3% | 11% | 66% |
| Oscilação média, 100 | 1,6% | 0,3% | 57% | 100% |
| Oscila muito, 100 | 10,8% | 0,5% | 16% | 83% |
| Dois tempos típicos, meio a meio, 100 | 22,1% | 13,3% | 15% | 43% |

**O que a tabela mostra de ruim, e que precisa estar dito:**

- A regra prefere calar a acusar errado. Com poucas execuções, ela deixa passar uma piora de 40%.
- **Uma rota com dois tempos típicos engana a regra.** É o caso do cache que acerta metade das vezes. Ela ainda acusa errado em 13% das vezes.
- **Com o cache acertando 80% das vezes, a mediana é a do cache.** Uma piora de 40% no caminho lento não apareceu em nenhuma repetição.
- A simulação sorteia execuções independentes. Tráfego real vem em ondas, então o alarme falso real deve ser maior. Não foi medido.

### 4. A amostragem

**Com a amostragem ligada, a tela não acusa.** Mostra os números dos dois lados e o motivo.

Ela guarda todas as traces acima do `SlowThreshold` e uma parte das rápidas. A mediana guardada deixa de ser a mediana real. Na simulação, com
o limite de 250 ms e 10% das rápidas:

| Rota | Piora real | Piora que as traces guardadas mostram |
|---|---|---|
| Mediana de 40 ms | 1,40 vez | 1,44 vez |
| Mediana de 100 ms | 1,39 vez | 1,71 vez |
| Mediana de 200 ms | 1,40 vez | 1,16 vez |

**Se a taxa muda no meio da janela,** os dois lados deixam de ser comparáveis. Ligar a amostragem junto com o deploy faz uma rota de 100 ms, sem
mudança nenhuma, parecer 59% mais lenta. E a taxa da época não é gravada em lugar nenhum. O painel só sabe a de agora:

- **Ligada agora:** não acusa. Cobre quem ligou no deploy e quem mudou a taxa.
- **Desligada agora e ligada antes:** o painel não sabe. O erro vai para o lado seguro: a rota parece mais rápida do que era, e uma piora pode ficar
  escondida. Nunca acusa errado por isso. O README diz.

### 5. A rota que só existe de um lado

- **Só depois:** "nova depois do deploy", sem comparação.
- **Só antes:** "sem execuções depois do deploy". Pode ser uma rota removida ou só sem tráfego, e a tela não escolhe entre as duas.
- **Uma rota renomeada** aparece como uma de cada. O painel não tenta juntar.

Nenhuma das duas conta como mais lenta.

### 6. O app sem banco, e a retenção

**Se não há nenhuma trace antes do marco,** a tela diz: "Não há execuções guardadas antes deste deploy", e as duas causas: as traces ficam só em
memória, ou a retenção já as apagou. O painel não precisa saber qual storage é.

**A retenção é o caso comum, e não a exceção.** Com os padrões, `MaxTraces` de 1000 e `MaxAge` de 24 horas:

**A auditoria mediu num banco real,** em 28/12/2026: um app `net10.0` novo, os pacotes `0.8.0` do nuget.org, o SQL Server LocalDB e a configuração
padrão. Com 200 traces antes do marco e 1000 depois, a limpeza com os valores padrão apagou as 200. A hora anterior ao marco foi de 200
execuções para 0.

A limpeza passa a cada 5 minutos, então o tempo real é um pouco maior que o da tabela.

| Tráfego | Quanto tempo cabe em 1000 traces | O que o usuário vê |
|---|---|---|
| 0,1 por segundo | Quase 3 horas | Compara, se olhar logo, e só as rotas com 30 de cada lado |
| 1 por segundo | Cerca de 17 minutos | Quase nada: o antes some enquanto o depois cresce |
| 10 por segundo | Menos de 2 minutos | Nada |

Para comparar uma hora de cada lado, olhando até um dia depois, com 1 requisição por segundo, o usuário precisa de um `MaxTraces` perto de 100 mil e de um `MaxAge`
maior que 25 horas. O README teria de dizer isso logo no começo da seção.

A tela Insights de hoje tem o mesmo problema: abre em 7 dias, com uma retenção de 24 horas e 1000 traces. Virou o item 107 do roadmap.

## Se o dono escolher a A: o que seria construído

- **`GET /flow/api/deploys/{id}/regressions?window=1h|24h`.** Devolve os dois intervalos usados, o motivo de não comparar, se houver, e as rotas:
  contagem, erros, mediana e p95 dos dois lados, e o resultado de cada uma. A regra mora no servidor, para o painel e os testes usarem a mesma.
- **Um cartão na tela Insights,** "Depois do deploy", com a escolha do marco. A linha do marco no Histórico leva a ele. Primeiro as mais lentas,
  depois as outras. Os erros dos dois lados aparecem na linha, porque uma rota que passou a falhar rápido parece mais veloz.
- **A tela nunca diz "mais rápida".** O desenho responde a uma pergunta só.
- **Os números são constantes do painel,** e não opções. É a regra da D-387.
- **Fora:** alerta, e-mail, comparação por passo, por tenant ou por instância, e a ferramenta do MCP.

Casos de teste, no mínimo: as quatro linhas da tabela da pergunta 3; 29 e 30 execuções; os dois marcos próximos, com 20 e com 10 minutos; a trace no
instante exato do limite, que não pode contar dos dois lados; a amostragem ligada; a rota de um lado só; nenhuma trace antes; e o banco sem as
tabelas, com o 503 de hoje.

**Consumidores:** o painel, com as frases nos dois idiomas (D-406); a demo, que precisa de um marco com traces dos dois lados; o README, com a seção
e os limites; a matriz de autorização, porque é rota nova de leitura; e o site. A API pública não muda. O board da Miro não muda.

**Pontos de parada:** a consulta de uma hora com 36 mil linhas de cada lado passar de 2 segundos num banco real, ou o desenho pedir membro novo no
storage.

## O esboço da B: o resumo por hora

Em vez de comparar traces, o app guarda, por hora e por rota, a contagem, os erros e um histograma das durações. O deploy compara as horas.

- **Resolve a retenção:** o resumo tem a sua, em dias, e ocupa uma linha por rota e por hora. São 480 linhas por dia numa API de 20 rotas.
- **Resolve a amostragem:** a conta é feita antes do sorteio, com todas as requisições.
- **Resolve o custo da leitura:** 24 horas são 24 linhas por rota.
- **Melhora a regra:** com o histograma, dá para ver a rota de dois tempos típicos.
- **O preço:** trabalho a mais por requisição terminada, que precisa de medição; uma tabela nova nos dois bancos; membro novo no storage, com
  padrão para os de terceiros (D-246); o que fazer com várias instâncias; e um ADR.

Não desenhei além disso. Se o dono escolher a B, o ADR vem antes de qualquer fase.

## De onde vêm os números

- **Lido no código,** em `eaf35b6`: os membros do storage, a leitura das linhas para a memória, a retenção e a regra da amostragem.
- **Medido pela auditoria:** a retenção apagando o antes, no SQL Server. Ela chamou a limpeza do storage direto. A passada automática de 5
  minutos e o PostgreSQL foram só lidos no código. Ela também refez a conta da oscilação em duas linhas da tabela e chegou aos mesmos números.
- **Simulado** num script descartável em 28/12/2026, com durações lognormais, uma semente fixa e de duas a três mil repetições por caso. As
  durações são inventadas, e não de um app real.
- **Não medido:** o tempo da consulta num banco, o alarme falso com tráfego real e quantos usuários mudam a retenção.

**Pronto quando:** a auditoria leu, e o dono escolheu entre A, B e C. Cumprido em 28/12/2026, na D-432.
