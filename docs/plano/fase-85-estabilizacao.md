# Fase 85: estabilização da `0.9.0`

**Proposta. O dono ainda não aprovou a lista.** Ele decidiu em 29/12/2026 que a `0.9.0` não tem data e só sai sem defeito nem dívida
técnica conhecida. A auditoria junta esta lista com a da passada dela, leva ao dono, e a Executora só começa depois do ok dele.

## A triagem dos 138 itens do roadmap

Conferida contra o `develop` em `b2a8378`, em 29/12/2026. Situação de cada item:

| Situação | Quantos | Itens |
|---|---|---|
| Entregue ou fechado | 91 | Todos os que não aparecem nas linhas de baixo |
| Em andamento, na #783 | 2 | 137 e 138 |
| Defeito aberto | 17 | 26, 93, 107, 108, 111, 116, 117, 118, 120, 123, 124, 126, 128, 132, 133, 134, 135 |
| Dívida técnica ou aviso que falta | 11 | 17, 18, 19, 24, 25, 27, 28, 29, 129, 130, 131 |
| Função nova ou ideia | 11 | 2, 4, 5, 6, 7, 10, 13, 14, 30, 58, 109 |
| Texto ou decisão de produto | 4 | 1, 20, 21, 22 |
| Sem trabalho a fazer | 2 | 62 (nunca reproduzido) e 69 (nota) |

**Como cada entrega foi conferida:** as PRs citadas na linha de cada item estão mergeadas. O código de cada uma não foi relido.

**O que a triagem corrigiu no registro:**

- **15 está entregue.** Nenhuma citação de fase ou decisão sobrou no código, e o CI falha se uma voltar (`scripts/check-citations.mjs`).
- **17, metade entregue.** O teste do limite pela altura existe. Restam os dois avisos visuais.
- **19, metade entregue.** O EF Core 10 roda no CI com o PostgreSQL. Falta com o SQL Server.
- **93 é mais largo.** Medido na `0.8.0` publicada, em `net10.0`: acontece também em `Production` com o `UseExceptionHandler`.
- **27 cresceu.** O laço de espera está repetido em mais de dez arquivos de teste, e não em três.
- **Três itens novos,** de 29/12/2026, que entram no roadmap com os números 139, 140 e 141. Os três são dívida e estão nos lotes A e C.
- **133 e 134 reproduzidos** na `0.8.0` publicada: a página abre com 200, e o script dela dá 404.

## Como a fase anda

Cada lote é uma PR, com um commit por item. Dois DEVs trabalham ao mesmo tempo, porque as partes não se cruzam.

| Lote | Quem | Itens | Começa quando |
|---|---|---|---|
| D, testes automáticos e CI | `DEV2-0.9.0` | matriz, CI mais curto, 18, 19 | Já. Não muda o que o usuário vê |
| A, gravação e storage | `DEV-0.9.0` | 132, 126, 123, 117, 93, 111, 139 | O dono aprovar a lista e a #783 entrar |
| C, painel e demo | `DEV2-0.9.0` | 107, 128, 108, 131, 17, 129, 140, 141 | O dono aprovar a lista |
| B, rotas e registro | `DEV-0.9.0` | 133, 134, 26, 124, 29, 25, 130, 28, 27 | O lote A entrar |
| E, mudança de comportamento | `DEV-0.9.0` | 135, 118, 116, 120 | O dono escolher, e o lote A entrar, porque os dois mexem no middleware |

**Os arquivos que todos os lotes tocam** são o `CHANGELOG.md` e o `guards.json`. O segundo lote a entrar traz o `develop` e une o `guards.json` por `id`.

**O que vale para todo item, sem repetir em cada um:**

1. O teste é visto falhando antes do conserto, e a linha dele entra no `guards.json` (D-266).
2. O corpo da PR traz os consumidores do contrato (D-251).
3. O item que muda o que o usuário vê ganha uma linha no `CHANGELOG.md`. O README muda junto quando hoje avisa do limite.
4. A auditoria testa o lote com o pacote real antes do merge, e não na véspera do release.
5. Se um item se mostrar maior do que o plano diz, ele sai do lote e volta para a Planejadora. O lote não espera por ele.

## Lote D: testes automáticos e CI

### D.1. O CI mais curto

Medido no run 52531957308: o job do Ubuntu leva 702 s e o do Windows, 527 s. Tudo roda em série dentro de cada um.

| Passo no Ubuntu | Segundos |
|---|---|
| Testes | 250 |
| Os mesmos testes no .NET 11 | 189 |
| Conferência do formato | 78 |
| Build | 69 |
| Duas publicações AOT | 56 |

1. A rodada no .NET 11 e as publicações AOT saem para um job próprio, em paralelo, só no Ubuntu.
2. A conferência do formato roda só no Ubuntu. Hoje ela roda nos dois, e gasta 80 s no Windows.
3. Nenhum teste sai. O número de testes de cada projeto, antes e depois, vai no corpo da PR.

O job novo precisa virar verificação obrigatória. Isso é da auditoria, e até lá a PR diz que ele ainda não trava o merge.

**Pronto quando:** o CI de uma PR de código termina em menos de 9 minutos, com os mesmos testes. É uma estimativa: 702 menos 245 no Ubuntu, e 527 menos 80 no Windows.

### D.2. A matriz de combinações

Um job novo, `matrix`, dentro do `real-package.yml`, em paralelo com os outros. Oito apps `WebApplication` com o pacote real, abertos num navegador:

| | Endereço | Acesso | Dados | .NET |
|---|---|---|---|---|
| 1 | raiz | sem login | memória | 10 |
| 2 | só `UsePathBase` | cookie | PostgreSQL | 10 |
| 3 | só `UsePathBase` | sem login | memória | 8 |
| 4 | `UseRouting` antes do `UsePathBase` | cookie | SQL Server | 8 |
| 5 | `UsePathBase` antes do `UseRouting` | leitura sem escrita | PostgreSQL | 8 |
| 6 | proxy que corta o prefixo | cookie | SQL Server | 10 |
| 7 | `MapGroup` | sem login | memória | 10 |
| 8 | raiz, `Production`, JWT | leitura sem escrita | SQL Server | 8 |

**O app** é um só, em `tests/real-package/matrix-app/`, com a linha escolhida por variável de ambiente. Tem um controller, uma Minimal API e um serviço rastreado. O `Program.cs` segue a ordem do README, e o que muda entre as linhas fica à vista nele.

**O script** é o `scripts/verify-matrix.mjs`. Usa o `app-harness.mjs` e o `browser-session.mjs`, que já existem. O proxy da linha 6 são poucas linhas de `node:http`: corta o prefixo, manda o `X-Forwarded-Prefix` e deixa o stream SSE passar.

**Em cada linha, o script confere:**

1. **As sete telas abrem** (Fluxo, Histórico, comparação, Componentes, Insights, Arquitetura e Runner), sem erro no console e sem resposta 4xx ou 5xx inesperada.
2. **O painel parado não pede nada.** Com a tela carregada e o app sem uso, zero pedidos novos em 10 s, em cada tela. O stream SSE aberto não conta. Uma aba por vez, porque várias esgotam as conexões do navegador e dão um zero falso.
3. **As rotas do painel não são gravadas,** e um 404 comum do app é.
4. **As datas sem fuso** no `from` e no `to` respondem 200.
5. **A sessão que acaba leva ao login,** nas linhas com cookie. O app tem uma rota que encerra a sessão, para o teste não esperar relógio.
6. **Quem só lê** não vê os botões de escrita e recebe a recusa na API, nas linhas 5 e 8.
7. **O app reinicia com a aba aberta,** e o clique seguinte no menu abre a tela.

**O tempo.** Quatro apps por vez, com alvo de até 6 minutos no job. Ele roda ao lado do `build-test`, então não alonga o CI. A espera de 10 s da conferência 2 não diminui: é ela que acha o laço.

**O controle.** A mesma matriz roda uma vez contra a `0.8.0` publicada, e o resultado vai no corpo da PR. As linhas 2, 3, 4 e 7 têm de falhar. Se passarem, o teste não presta.

**A ordem.** A linha 7 falha até o item 133 entrar. Ela nasce no script com a marca "falha conhecida: item 133", que **quebra o CI se a linha passar**. O lote B tira a marca. As outras precisam da #783 no `develop`.

**O que a matriz não cobre,** para ninguém supor: os dois idiomas, os dois temas e o celular, que ficam no `visual-quality` e na passada da auditoria; o MCP, que o job do pacote real já testa; e o gRPC, que entra com o item 135.

**Pronto quando:** as linhas passam no `develop`, as quatro do controle falham na `0.8.0`, e o job está no tempo.

### D.3. Os pisos nunca medidos (item 18)

Um por vez, no jeito do D-181: compilar contra a candidata, rodar a suíte daquele pacote e rodar `dotnet list package --vulnerable --include-transitive`. Os que faltam: `OpenTelemetry.Extensions.Hosting` e o exportador OTLP `1.20.1`,
`ModelContextProtocol.AspNetCore` `2.3.1`, `Npgsql` `8.0.5`, `MediatR` `12.5.0` e `Microsoft.Extensions.FileProviders.Embedded` nos dois .NET.

Se um piso menor funciona e não tem vulnerabilidade, o piso desce. Se não, a tabela da PR diz a versão tentada e o erro. **Baixar um piso não quebra ninguém. Subir não é permitido aqui.**

**Pronto quando:** cada piso tem uma linha na tabela, com a versão medida logo abaixo e o motivo de ela não servir.

### D.4. O EF Core 10 com o SQL Server (item 19)

O PostgreSQL já roda com o EF Core 10 no CI. Falta o par com o SQL Server, em `net10.0`, com os testes de comando, de origem do erro e de cancelamento que já existem, ligados por link, como o `NetApiFlow.Npgsql10.IntegrationTests` faz.
O projeto novo leva a linha própria no `Directory.Packages.props`, sem `VersionOverride`.

**Pronto quando:** os mesmos testes passam no EF Core 9 e no 10.

## Lote A: gravação e storage

**132, as requisições perdidas no desligamento.** No `PersistenceWriter`, o `stoppingToken` interrompe a leitura da fila e a gravação em curso. O conserto:

1. No `StopAsync`, a fila fecha para escrita, e o que está nela é gravado por até 5 s, ou menos, se o host mandar parar antes. O prazo é uma constante, sem opção nova.
2. A gravação em curso usa esse prazo, e não o `stoppingToken`.
3. O que sobrar conta no `netapiflow.persistence.dropped` e sai numa linha de log, com o número.
4. Com o banco fora do ar, não espera: conta, registra e sai.

O teste é com um storage lento: param dez requisições na fila, e as dez são gravadas. Outro prova que um storage travado não segura o desligamento além do prazo. **A ordem de parada se mede antes.** No `WebApplication`, o servidor HTTP deve parar
primeiro. No `Host.CreateDefaultBuilder` e com o `ServicesStopConcurrently`, ele pode parar depois. A requisição que chega com a fila já fechada conta no `netapiflow.persistence.dropped` e entra no número do log. Ela não some calada.

**126, o comando que não fecha.** Primeiro medir, depois consertar. O DEV registra a hora do aviso `WriteCommandAfter` e a hora em que o `await` volta ao app, com o driver `6.1.8` e o mais novo. O que vale no fim:

1. Uma requisição terminada nunca tem um passo do SqlClient `Running`. O que ainda estiver aberto fecha no fim dela.
2. A duração não engole código do app, se o driver der uma hora melhor. Se não der, o README diz isso, e o ponto volta para o dono aceitar.

**123, o histórico que volta depois da limpeza.** O `DELETE` descarta o que está na fila da própria instância e espera a gravação em curso, antes de apagar. O teste usa um storage lento. A confirmação do botão e o README deixam de avisar disso e passam a
falar só de outras instâncias.

**117, a gravação que o SQL Server recusa.** A `SaveAsync` do SQL Server repete a gravação uma vez, em outra transação, quando o erro é o 4891 ou o 1205. A transação que falhou não deixou nada gravado, então repetir não duplica. A prova é a carga da auditoria: 4 gravadores numa
tabela nova, sem nenhuma perda.

**93, o cliente que desiste no meio da resposta.** Medido na `0.8.0`, com uma resposta que já começou:

| Montagem | Trace |
|---|---|
| `Development`, com a página de erro | `Success` 200 |
| `Production`, com `UseExceptionHandler` | `Success` 200 |
| `Production`, sem tratador | `Cancelled` 200 |

O ASP.NET engole a exceção, e o 499 só é escrito quando a resposta não começou. O caminho sugerido: se o cliente desistiu e o passo da rota terminou `Cancelled`, a trace é `Cancelled`. O HTTP continua 200, que foi o enviado. O controle: um cliente que desconecta depois de a rota
terminar bem continua `Success`.

**Sem o passo da rota,** com o `CaptureMinimalApiEndpoints = false`, vale a mesma regra com qualquer passo da raiz da trace: se um deles terminou `Cancelled` e o cliente desistiu, a trace é `Cancelled`. Se a trace não tem passo nenhum, nada distingue a desistência de uma
resposta completa, e ela continua `Success`. O README diz isso na linha da opção.

**139, o descarte que finge um sucesso.** Num app com `UsePathBase`, uma rota excluída do rastreamento é publicada como `(unmatched)` e descartada em seguida, e o descarte manda um `TraceCompleted` com `Success`. A tela de Fluxo recarrega tudo a cada chamada dessas,
como a de um health check. A auditoria mediu em 29/12/2026, sob `/loja`, com
uma chamada por vez: seis pedidos na tela de Fluxo, o mesmo que uma requisição gravada de verdade, e quatro deles leem o storage (`/metrics`, `/metrics/components` e dois `/traces`). As outras telas fazem um, o `/traces/live`. Na raiz, zero. O `contratos.md` descreve esse evento como de propósito, então o contrato muda junto:

1. O `FlowEventType` ganha `TraceDiscarded = 6`, no fim, e o descarte passa a usá-lo. É API pública nova.
2. O painel tira a linha da lista ao vivo e não recarrega nada.
3. **O `TraceStarted` também faz a tela recarregar.** Trocar só o evento do fim não basta: a exigência é que um descarte não leve nenhum pedido ao storage. O `/traces/live` pode ficar, porque só lê a memória.

**111, o SQL do Npgsql sem limite.** O `BuildCapturedSqlTags` passa pelo mesmo corte do `MaxTagValueLength` dos outros dois caminhos.

## Lote B: rotas e registro

**133, o painel dentro de um `MapGroup`.** O caminho base passa a ser o da rota de verdade, com o prefixo do grupo, e não o texto recebido. Uma convenção do endpoint enxerga o caminho completo. O mesmo valor vale para o `<base href>`, o caminho do cookie, o
`DashboardBasePath` e a exclusão das rotas do painel. Sem este último, o painel gravaria os próprios pedidos. O prefixo só se conhece depois do `MapNetApiFlowDashboard`, quando o grupo monta os endpoints, e o valor
tem de estar certo antes da primeira requisição gravada. O teste faz do painel a primeira requisição do app e confere que ela não foi gravada. A linha 7 da matriz confere o resto.

**134, o caminho sem barra.** `"flow"`, `"/flow"` e `"/flow/"` dão no mesmo. O valor é acertado na entrada do `MapNetApiFlowDashboard`. O mesmo vale para o MCP, se ele tiver o defeito.

**26, a rota do OpenAPI na lista.** A Arquitetura e o Runner não mostram a rota que serve o `OpenApiDocumentPath`, também quando ela é um modelo, como `/openapi/{documentName}.json`.

**124, os botões de quem só lê.** Falta a escolha do dono, na seção abaixo.

**29, o MediatR sem registro.** Na partida, com o rastreamento ligado, o núcleo procura nos serviços registrados o tipo de nome `MediatR.IMediator`. Se achar, e o `AddNetApiFlowMediatR()` não tiver sido chamado, sai uma linha de log `Information` que diz a chamada que falta. O núcleo não ganha
referência ao MediatR.

**25, o painel sem o Angular construído.** A exceção diz a pasta e os dois comandos (`npm ci` e `npm run build`).

**130, 28 e 27, os testes.** O nome do teste do OpenTelemetry diz o que ele prova. O teste de alocação mede várias rodadas e compara as medianas. O laço de espera vira um só por projeto de teste, sem mudar nenhum prazo.

## Lote C: painel e demo

**107, o período que a tela não cobre.** Insights diz de quando é a execução mais antiga que entrou na conta, quando ela é mais nova que o período escolhido. A frase "sem execução" fala desse intervalo real. Vale também para as outras telas que somam por período, se tiverem o mesmo texto.

**128, o botão de copiar.** Os dois botões usam o aviso que o botão do comando SQL já tem, nos dois idiomas. O código de copiar passa a ser um só.

**108, os filtros da demo.** O interceptador aplica o status, a rota, o período e a página sobre a lista gravada. O teste confere que "Erro" só devolve erros e que o total bate.

**131, o logo.** O logo do menu passa a ter 40 px, o mínimo da regra da marca, se couber sem apertar o menu. Não se muda a regra para servir ao código (D-76).

**17, os dois avisos visuais.** `tiny-text` no Runner e `flat-type-hierarchy` em Insights. Se o código diverge do guia, o código muda. Se segue o guia, a PR mostra a linha do guia, e o aviso fica registrado como aceito.

**129, o código da demo no pacote.** O build do painel troca o interceptador por um arquivo vazio, como já faz com o `environment`. A PR diz os bytes de antes e de depois.

**140, a largura do nó do grafo.** Hoje ela é uma conta pelo número de letras, repetida no `graph-builder.ts` e no `architecture-graph-builder.ts`, com a mesma largura média para toda letra. Foi ali que a #781 errou duas vezes. O texto passa a ser medido de verdade (`measureText` do canvas, com a fonte do nó), num
lugar só, usado pelas duas telas. A fonte precisa estar carregada antes da medida. O teste usa os textos que já escaparam da caixa, em português e em inglês.

**141, o pedido em dobro.** Na tela de Fluxo, cada evento faz sair dois `/traces/live` iguais, com 1 ms de diferença, um do `app.ts` e outro do `flow-page.component.ts`. Os dois passam a usar uma fonte só, compartilhada. O teste conta um pedido por evento.

## Lote E e item 124: uma escolha pronta para o dono

A Planejadora recomenda a opção da tabela em cada um. **Nada disto começa sem o ok dele.**

| Item | Hoje | Recomendação | O que muda para quem já usa |
|---|---|---|---|
| 135 | O gRPC que falhou aparece como sucesso | Seguir a convenção do OpenTelemetry | Chamadas gRPC com falha passam a contar como erro |
| 118 | O mesmo cancelamento pelo app dá `Timeout` ou `Error` | `Timeout` sempre | Alguns `Error` viram `Timeout`. A taxa de erro não muda, porque os dois contam |
| 116 | A falha que o app tratou pinta a rota de vermelho | Só fica vermelho o passo que falhou | Menos passos em vermelho, e a contagem de erro por componente cai |
| 120 | O erro na leitura não marca o comando | Marcar quando dá para ter certeza | Mais comandos apontados como origem. Na dúvida, fica como hoje |
| 124 | Quem só lê vê botões que recusam | O filtro ganha uma pergunta sobre escrita | Nada, para quem não mudar o filtro |

**135, os detalhes.** A convenção, lida em 29/12/2026 no [documento de gRPC](https://github.com/open-telemetry/semantic-conventions/blob/main/docs/rpc/grpc.md), diz que no servidor são erro `UNKNOWN`, `DEADLINE_EXCEEDED`, `UNIMPLEMENTED`, `INTERNAL`, `UNAVAILABLE` e `DATA_LOSS`.

- Aqui, `DEADLINE_EXCEEDED` é `Timeout`, `CANCELLED` é `Cancelled` e os outros cinco são `Error`. O resto continua `Success`, como um 404 de HTTP.
- O código vem do trailer `grpc-status`, ou do cabeçalho, quando a resposta não tem corpo. O núcleo lê isso pelo ASP.NET, sem pacote novo.
- A mensagem do `grpc-message` **não** é gravada, porque pode trazer dado do usuário. O código vai numa tag da trace, para a tela explicar um erro com HTTP 200.
- O passo da rota acompanha o status, como no 5xx sem exceção.
- A matriz ganha uma chamada gRPC que falha, nos dois .NET.

**118, os detalhes.** O ADR-0020 já diz que o cancelamento sem o cliente desistir é `Timeout`. Falta cumprir isso no SQL Server, que avisa com uma `SqlException`, e quando um tratador engole a exceção e responde 5xx. O `CommandTimeout` do driver é outro erro e continua `Error`. **Medir antes:** o número de
erro que o driver usa no cancelamento também pode sair em outra falha grave.

**116, os detalhes.** Hoje o erro de um passo sobe para todos os de cima, mesmo quando o app o tratou. A exceção que o app não trata já marca cada passo por onde passa, então uma falha de verdade continua vermelha de ponta a ponta. O cancelamento segue a mesma regra. É mudança de
comportamento desde a Fase 1: o README, o `contratos.md`, os testes que fixam a regra antiga e a demo mudam juntos, e o CHANGELOG diz em `### Changed`.

**120, os detalhes.** Quando uma `DbException` chega a um passo e nenhum passo abaixo a explica, o último comando do driver direto, dentro dele, é marcado como a origem. Se houver mais de um comando possível, nada é marcado, porque apontar o comando errado é pior. O `SqlClient` traz o id da conexão na
exceção, e ele só ajuda se der para ler sem reflexão. A conversão que falha no código do app não é `DbException` e continua como hoje. O README diz o que sobra, e **o dono aceita essa sobra pelo nome.**

**124, os detalhes.** O `IFlowAccessFilter` ganha um método novo, `AuthorizeWriteAsync`, com implementação padrão que responde `true`. Os filtros que já existem continuam compilando e funcionando (D-246). As duas rotas de escrita e o `writeAllowed` perguntam a ele. É API pública nova, e a linha entra
no `PublicAPI.Unshipped.txt`.

## O que fica de fora, se o dono aceitar

- **24, o aviso do Serilog sem `writeToProviders`.** Não há como distinguir a montagem sem escrever um log de sonda no console de todo app. O README explica a linha que falta.
- **A sobra do 120,** descrita acima.
- **A sobra do 93:** sem nenhum passo na trace, a desistência no meio da resposta continua como `Success`.
- **A duração do 126,** só se o driver não der uma hora melhor. A medição do DEV decide.
- **As 11 funções novas.** Nenhuma é defeito.

## Pronto quando

1. Os cinco lotes estão no `develop`, com o CI verde e a matriz sem nenhuma marca de falha conhecida.
2. Cada item da lista aprovada está entregue ou aceito pelo dono, pelo nome.
3. A auditoria fez uma passada completa depois do último lote e não achou defeito.
