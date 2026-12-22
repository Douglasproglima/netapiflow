# A `0.8.0`: a versão da API

**Plano decidido pelo dono em 02/12/2026 (D-353).** Nasceu como proposta da Planejadora em 30/11/2026, que a auditoria
aprovou como proposta no mesmo dia, e a auditoria levou as cinco perguntas ao dono. O molde é o `versao-0.7.0.md`. A `0.8.0`
é a "versão da API" que o D-320 deixou para depois da `0.7.0`: o grupo B inteiro, com a migração toda de uma vez e a política
de depreciação do ADR-0029. **A `0.7.0` saiu em 03/12/2026, e a `0.8.0` está aberta (D-365).** O arquivo da Fase 77 está
em rascunho na #605. A numeração das fases é uma, e a dos itens do roadmap é outra: o item 77 do roadmap não é a Fase 77.

## O que o dono decidiu (02/12/2026)

As respostas vieram pela auditoria, nas palavras do dono. As da pergunta 4 vieram de uma pergunta de confirmação da auditoria.

| Pergunta | Resposta do dono | O que muda no plano |
|---|---|---|
| 1. O tamanho | "toda reorganização em uma versão" | O grupo B inteiro entra na `0.8.0`, com a migração de uma vez |
| 2. Os três `[Obsolete]` da `0.6.0` | "remover na 0.8.0 nomes obsoletos" | Saem na `0.8.0`, na Fase 79, com o `### Removed` dizendo para onde ir. Até lá terão passado por duas minors publicadas com o aviso, a `0.6.0` e a `0.7.0` |
| 3. O 75, o 77 e o 11 | "os 3 itens podem entrar juntos" | Os três entram na Fase 77 |
| 4. O 76 e o 23 | "Entram na 0.8.0" | O desenho de cada um sai na Fase 78, e o código, na Fase 80 |
| 5. O critério da `1.0` | "não temos critério para chegar na versão 1.0 pois o projeto pode está opensource se sujeito a várias issues e novidades desde a versão 0.6.0" | Por enquanto, não há critério da `1.0`, e a `0.9.0` não é candidata a ela. O ADR-0029 não muda, porque diz que o critério é do dono, e o dono ainda não fixou um |
| Depois: o feedback de um usuário de Datadog (03/12/2026) | Aprovou dois itens e recusou um, à proposta da auditoria | O item 89, explicar o trace lento: o desenho na Fase 78 (a Tarefa 78.6) e o código na Fase 80. O item 90, um guia do NetApiFlow com o Datadog via OTLP, testado de ponta a ponta, na Fase 80, depois do 42 da Fase 79. O depoimento no site fica de fora, por enquanto (D-369) |
| Depois: os itens 91 e 92 (03/12/2026) | "Sim, o 91 entra como 77.8 na Fase 77." e "Sim, o 92 entra na 0.8.0, como tarefa da Fase 77 depois da 77.8, com o ponto de parada se mexer na API." | O 91, a trace cancelada que grava HTTP 200 em `Production` sem tratador, é a 77.8. O 92, o passo `Endpoint` que some quando o cliente aborta e uma `SqlException` sobe, é a 77.9, e para se o conserto mexer na API (D-372) |
| Depois: os itens 80 e 88 (03/12/2026) | "Sim", à proposta da auditoria depois da demo publicada da `0.7.0` | O 80 entra na Fase 77, logo depois do 83, porque é a mesma família e não muda a API. O 88 pede membro público novo: o desenho sai na Fase 78, e o código, na Fase 80 (D-366) |
| Depois: o item 83 (03/12/2026) | "O que agrega valor entra na 0.7.0", à proposta da auditoria depois da conferência das docs | O 83 é o primeiro item da `0.8.0`, na Fase 77: é código, não é regressão, e a doc da `0.7.0` já diz a verdade. Os itens 84, 85 e 87, de texto, entram na `0.7.0` (D-364) |
| Depois: o item 82 (02/12/2026) | "Aprovado, concordo", à proposta da auditoria e da Planejadora na #605 | O job `visual-quality` do CI passa a provar o portão de contraste e texto pequeno, na Fase 77 (D-362) |

## De onde a `0.8.0` parte

- **A `0.7.0` publicada em 03/12/2026, sem quebra de API** (D-320, D-365). Os nove `PublicAPI.Unshipped.txt` estavam vazios
  na tag. A base do `comparison` virou a `0.7.0` no passo 20 do release dela (#617).
- **O ADR-0029, aceito (D-327).** Remover um membro ou mudar o significado dele leva duas minors:
  - na N, `[Obsolete]` com o substituto e a versão em que o membro sai, encaminhando com o mesmo comportamento, e
    `### Deprecated` no `CHANGELOG`;
  - na N+1, a remoção, em `### Removed`.

  Um contrato de borda emite os dois nomes por uma minor, quando dá: uma rota REST, um evento SSE, uma tool do MCP, um
  atributo do OTLP, o `schema.sql` ou uma chave `NetApiFlow:`. Uma interface que terceiros implementam só ganha membro com
  implementação padrão.
- **Os três `[Obsolete]` da `0.6.0` saem na `0.8.0`** (decisão do dono). São a classe `NetApiFlow`, hoje `Flow`, o
  `UseNetApiFlowDashboard` e o `UseNetApiFlowMcp`. O ADR-0029 diz que podem sair a partir da versão da API.
- **O D-318, item 3, vale.** A `0.8.0` muda a API pública. Por isso, além das matrizes e do núcleo fixo, são portão do
  release o inventário completo, o README frase a frase e o mapa inteiro do CI.
- **O `net8.0` sai na primeira versão publicada em 10/05/2027 ou depois** (ADR-0025, e o README diz isso). Se a `0.8.0` sair
  antes, ela ainda leva o `net8.0`.

## O que entra: o grupo B e o que ele arrasta

O texto curto de cada item está aqui porque a tabela do roadmap é renumerada.

| Item | O que é | Como entra, pelo ADR-0029 |
|---|---|---|
| 74 | Fixar o `EventId` e o `EventName` de cada `LoggerMessage` do `src` com o valor de hoje, e um teste que falha se um nascer sem `EventId` | **Primeiro de tudo.** Os renomes do item 32 mudariam o `EventName` e o `EventId` de cada log, como a #541 mostrou (D-326). Fixar antes torna os renomes seguros para quem filtra log |
| 32 | Namespaces espalhados e nomes inconsistentes na API pública (`IncludePatterns` e `IncludePaths`, `Retention*`, `DateTime` e `DateTimeOffset`) | O nome novo entra ao lado, o antigo fica com `[Obsolete]` encaminhando, e sai na `0.9.0`. Trocar o tipo de uma propriedade (`DateTime` para `DateTimeOffset`) não se faz no mesmo nome: pede um membro novo, e o desenho diz qual |
| 42 | O atributo `sql` do OTLP virar `db.query.text` | Contrato de borda: a `0.8.0` emite os dois nomes, e a `0.9.0` tira o `sql` |
| 33 | O `Meter` estático virar `IMeterFactory` | O nome do `Meter` (`NetApiFlow`) é contrato e não muda. Com dois hosts no mesmo processo, cada um passa a ter o seu, e a PR prova que um ouvinte por nome continua vendo as medições |
| 34 | Os limites fixos (500 traces, 300 spans, fila de 1000 e os outros) virarem `LimitsOptions` | Acréscimo, com os valores de hoje como padrão. Nada sai |
| 36 | Sobrecargas dos storages com `NpgsqlDataSource` e `IOptions` | Acréscimo |
| 37 | `Problem` com `detail` nas respostas de erro do REST | Contrato de borda, acréscimo de campo. Vai em `### Changed`, e no `expected-differences.json` se o `comparison` observar |
| 38 | Schema e `enum` nas tools do MCP | Contrato de borda. O nome das tools não muda. Um `enum` pode recusar um valor que hoje passa, e o desenho diz o que um cliente antigo recebe |
| 41 | Papel só leitura para `DELETE /flow/api/traces` e `POST /flow/api/deploys`, que hoje usam a política da leitura | Acréscimo de opção, com o padrão de hoje. A matriz de autorização é refeita inteira |
| 31 | Unificar o `DashboardAccessGate` e o `McpAccessGate` | Interno, sem mudança de comportamento. Vai junto do 41, porque os dois mexem na autorização |
| 57 | Tirar os dois `InternalsVisibleTo` do núcleo para os storages | Pede superfície pública nova para o que os storages usam. O desenho diz qual, e ela segue a regra de que uma interface só ganha membro com implementação padrão |
| 58 | Tirar o `InternalsVisibleTo` do painel, com uma interface pública pequena e só de leitura sobre as traces vivas | Superfície pública nova, que terceiros vão poder consumir. Provavelmente pede ADR |
| 59 | Os satélites conferirem a versão do núcleo na partida e avisarem quando diferir | Acréscimo de comportamento (um aviso de log), com `EventId` fixo desde o nascimento (item 74) |
| Sem item | A remoção dos três `[Obsolete]` da `0.6.0` | Decisão do dono: saem na `0.8.0`, em `### Removed`, com o substituto de cada um |

**Fora do grupo B, por decisão do dono:**

| Item | O que é | Como entra |
|---|---|---|
| 75 | A frase do README que diz que "NuGet warns" sobre o `OpenTelemetry.Instrumentation.AspNetCore` 1.21.0 no `net8.0`, quando quem avisa é o build | Só a precisão da frase, nos dois idiomas. Na Fase 77 |
| 77 | O `detect-changes` do `ci.yml` com dois argumentos, que compara a ponta do `develop` e não a merge-base | O diff a partir da merge-base. Na Fase 77 |
| 11 | Testes sensíveis a timing sob carga de CI, seis ocorrências | Investigados juntos, de uma vez. Na Fase 77 |
| 76 | Decidir se o `schema.sql` dos storages vai no `.nupkg`. Hoje não vai, e o README manda pegá-lo no repositório, na tag da versão | O formato do `schema.sql` é contrato (`contratos-e-consumidores.md`). A Fase 78 decide como ele chega a quem instala, e a Fase 80 faz. Se ele entrar no pacote, o banco do `real-package` passa a usar o `schema.sql` do próprio pacote, que é o que a 72.1(a) supôs |
| 23 | O painel numa API só com JWT. A navegação até `/flow` não leva o bearer, e hoje o caminho é um `IFlowAccessFilter` próprio com `AllowAnonymous()` | Uma forma nova de autenticar o painel, que pede ADR na Fase 78, dizendo como ela convive com o `IFlowAccessFilter` do ADR-0015. O código entra na Fase 80, junto do 41 e do 31 |
| 89 | Explicar o trace lento: o painel não diz qual etapa fugiu da própria mediana | O painel aponta a etapa, com a mediana dela. O desenho na Fase 78 (78.6), com o critério de "fugiu" e a regra sem histórico, e o código na Fase 80 (D-369) |
| 90 | Um guia do NetApiFlow com o Datadog via OTLP | Testado de ponta a ponta. Na Fase 80, depois do 42, para mostrar os atributos novos (D-369) |
| 80 | Em `Development`, a trace que o cliente aborta fica `Success` com HTTP 499, porque a página de exceção engole a exceção antes do `NetApiFlowMiddleware` | A trace sai `Cancelled`, como os passos. Na Fase 77, logo depois do 83 (D-366) |
| 88 | O cartão "Bem-sucedidas" faz o total menos os erros e conta a trace `Cancelled` como sucesso | Uma contagem de canceladas no `/metrics`. O `TraceStats` é público e um storage de terceiro o monta, então o desenho sai na Fase 78, e o código, na Fase 80 (D-366) |
| 83 | Com o SqlClient direto, o passo que o cliente cancela fica `Error`, porque o driver avisa com `SqlException` | O comando que falha quando o cliente abortou a requisição sai `Cancelled`, como na 73.6. O primeiro item da `0.8.0`, na Fase 77 (D-364) |
| 82 | O job `visual-quality` do CI sempre termina verde: roda o detector com `\|\| true`, sem trocar de tema e contra uma URL que redireciona | O job emula os dois temas e os dois tamanhos por CDP, contra a demo construída, com a sonda de cada execução, e falha só em `low-contrast` e `undersized-ui-text`. Na Fase 77 (D-362) |

**Fica de fora, por precisar de decisão de produto ou de arquitetura antes:**
- os itens 2, 4, 5, 6, 7, 10, 13 e 14;
- o 15, a limpeza da regra de ouro, que pede um levantamento;
- o 62, em espera, sem reprodução.

Os itens 1, 20 e 21 continuam com o dono (D-329).

**Da conferência de coerência das docs antes da tag da `0.7.0` (D-363 e D-364):** o dono decidiu que "o que agrega valor
entra na 0.7.0". O 86 entrou pela #610, e o 84, o 85 e o 87, de texto, entram pela #612. O 83 fica, na tabela de cima.

**Da demo publicada da `0.7.0` (D-365 e D-366):** a auditoria propôs dois itens, e o dono disse "Sim". O 80, a trace que o
cliente aborta e fica `Success` em `Development`, entra na Fase 77. O 88, o cartão "Bem-sucedidas" que conta a trace
`Cancelled` como sucesso, tem o desenho na Fase 78 e o código na Fase 80. Os dois estão na tabela de cima.

## As fases, em ordem

| Fase | O que faz | Por que nesta ordem |
|---|---|---|
| 77 | **A rede antes da migração.** O item 74 (o `EventId` fixo), o 77 (o `detect-changes`), o 75 (a frase do README) e o 11, e o 82 (o `visual-quality` que prova o detector, D-362). O 83 (o cancelamento do SqlClient direto, D-364) é o primeiro item, e o 80 (a trace que o cliente aborta em `Development`, D-366) vem logo depois. No fim da fila entram o 91 (o HTTP 499 da trace cancelada, a 77.8) e o 92 (o passo `Endpoint` que some, a 77.9), por decisão do dono (D-372). O 79 (o `RequestDelegate` sem o passo `Endpoint`) entra na 77.9 junto com o 92, porque a causa é a mesma, também por decisão do dono (D-376). Mais um teste de guarda do ADR-0029, pedido da auditoria: todo `[Obsolete]` do `src` diz na mensagem a versão em que o membro sai. O teste nasce com as mensagens dos três `[Obsolete]` da `0.6.0` dizendo `0.8.0`, e a Fase 79 os remove | O 74 tem de vir antes de qualquer renome. Com a guarda do `[Obsolete]`, cada depreciação da Fase 79 nasce conferida. O resto é barato e protege o que vem |
| 78 | **O desenho da API, sem código de produto.** A lista dos renomes do 32, com o nome novo de cada um. A superfície do 57 e do 58. O formato do `LimitsOptions` (34). O modelo do papel só leitura (41). O que um cliente do MCP recebe com o `enum` (38). A contagem de canceladas no `TraceStats` e no `/metrics` (88). Como o `schema.sql` chega a quem instala (76). Sai no `contratos.md`. Dois desenhos vêm com ADR: o do 57 e do 58, a superfície nova no lugar do `InternalsVisibleTo`, e o do 23, o painel numa API só com JWT. **O desenho passa pela leitura da auditoria antes de qualquer código da 79 e da 80**, e cada linha nova no `PublicAPI` dispara o inventário do D-318, item 3. A Fase 78 desenha também o 89 | A `0.8.0` é a única migração de uma vez. Desenhar antes evita que uma fase renomeie e a seguinte renomeie de novo |
| 79 | **Os nomes e as depreciações.** O 32, o 42 (os dois atributos), o 33 e a remoção dos três `[Obsolete]` da `0.6.0`. A Fase 78 trouxe para cá os três contadores do 34 e o anúncio de que o `netapiflow.persistence.failures` deixa de contar a fila cheia na `0.9.0`, porque é uma depreciação (D-384) | Tudo o que entra em `### Deprecated` e `### Removed` fica numa fase, e o `CHANGELOG` conta a migração num lugar só |
| 80 | **As superfícies novas e a autorização.** O 34, o 36, o 37, o 38, o 59, o 57, o 76, o 88 e o 89, mais o 41, o 31 e o 23 juntos. Por último, o guia do Datadog (90). O 58 saiu da `0.8.0` por decisão do dono (ADR-0030) | Os acréscimos vêm depois dos renomes, para nascerem já com os nomes novos. O 41, o 31 e o 23 refazem a matriz de autorização uma vez só |

Cada fase fecha com a auditoria e o pacote real antes de a seguinte abrir, como na `0.7.0`. Antes do release, o D-318
inteiro, com o item 3.

## Como a `0.8.0` não vira outra `0.6.0`

O mesmo congelamento da `0.7.0` vale desde a abertura. Só entra segurança, regressão de uma PR da própria `0.8.0` e o que o
dono decidir de forma explícita. Achado novo vai para o roadmap. Cada fase fecha com a leitura da auditoria antes de a
próxima abrir.

## O que falta

A `0.7.0` saiu em 03/12/2026 (D-365). O arquivo da Fase 77 está pronto, lido pela auditoria (D-366). Depois, a
Planejadora escreve os das Fases 78 a 80, a começar pela 78, e o `README.md` do plano ganha a linha de cada fase quando o
arquivo dela existir. O da Fase 78 já existe (D-367).

O dono pôs o item 91 (a 77.8) e o item 92 (a 77.9) na Fase 77, em 03/12/2026 (D-372).

A Fase 77 fechou em 19/12/2026, com a auditoria e o pacote real `0.8.0-audit.4`, e a Fase 78 abriu (D-377).
