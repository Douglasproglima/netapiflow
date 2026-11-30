# A `0.8.0`: a versão da API (proposta)

**Proposta da Planejadora em 30/11/2026, aprovada como proposta pela auditoria no mesmo dia, com dois acréscimos já feitos. A
auditoria leva as cinco perguntas ao dono. Nada aqui está decidido antes da resposta dele.** O molde é o
`versao-0.7.0.md`. A `0.8.0` é a "versão da API" que o D-320 deixou para depois da `0.7.0`: o grupo B, com a migração toda de
uma vez e a política de depreciação do ADR-0029. Os números de fase (77 a 80) são uma proposta, e a numeração dos itens do
roadmap é outra: o item 77 do roadmap não é a Fase 77.

## De onde a `0.8.0` parte

- **A `0.7.0` publicada, sem quebra de API** (D-320). Os nove `PublicAPI.Unshipped.txt` estão vazios no `develop` de
  30/11/2026, e a base do `comparison` vira a `0.7.0` no passo 20 do release dela.
- **O ADR-0029, aceito (D-327).** Remover um membro ou mudar o significado dele leva duas minors: na N, `[Obsolete]` com o
  substituto e a versão em que sai, encaminhando com o mesmo comportamento, e `### Deprecated` no `CHANGELOG`; na N+1, a
  remoção, em `### Removed`. Contrato de borda (rota REST, evento SSE, tool do MCP, atributo do OTLP, `schema.sql`, chave
  `NetApiFlow:`) emite os dois nomes por uma minor quando dá. Interface que terceiros implementam só ganha membro com
  implementação padrão.
- **Os três `[Obsolete]` da `0.6.0`** (a classe `NetApiFlow`, hoje `Flow`, o `UseNetApiFlowDashboard` e o `UseNetApiFlowMcp`)
  terão passado por duas minors publicadas, a `0.6.0` e a `0.7.0`. O ADR-0029 diz que podem sair a partir da versão da API. As
  mensagens de hoje dizem só "Use ...", sem a versão em que saem, e é a pergunta 2 abaixo.
- **O D-318, item 3, vale.** A `0.8.0` muda a API pública, então o inventário completo, o README frase a frase e o mapa
  inteiro do CI são portão do release, além das matrizes e do núcleo fixo.
- **O `net8.0` sai na primeira versão publicada em 10/05/2027 ou depois** (ADR-0025, e o README diz isso). Se a `0.8.0` sair
  antes, ela ainda leva o `net8.0`.

## O que entra: o grupo B e o que ele arrasta

O texto curto de cada item está aqui porque a tabela do roadmap é renumerada.

| Item | O que é | Como entra, pelo ADR-0029 |
|---|---|---|
| 74 | Fixar o `EventId` e o `EventName` de cada `LoggerMessage` do `src` com o valor de hoje, e um teste que falha se um nascer sem `EventId` | **Primeiro de tudo.** Os renomes do item 32 mudariam o `EventName` e o `EventId` de cada log, como a #541 mostrou (D-326). Fixar antes torna os renomes seguros para quem filtra log |
| 32 | Namespaces espalhados e nomes inconsistentes na API pública (`IncludePatterns` e `IncludePaths`, `Retention*`, `DateTime` e `DateTimeOffset`) | O nome novo ao lado, o antigo com `[Obsolete]` encaminhando, e a remoção na `0.9.0`. Trocar o tipo de uma propriedade (`DateTime` para `DateTimeOffset`) não se faz no mesmo nome: pede um membro novo, e o desenho diz qual |
| 42 | O atributo `sql` do OTLP virar `db.query.text` | Contrato de borda: a `0.8.0` emite os dois nomes, e a `0.9.0` tira o `sql` |
| 33 | O `Meter` estático virar `IMeterFactory` | O nome do `Meter` (`NetApiFlow`) é contrato e não muda. Com dois hosts no mesmo processo, cada um passa a ter o seu, e a PR prova que um ouvinte por nome continua vendo as medições |
| 34 | Os limites fixos (500 traces, 300 spans, fila de 1000 e os outros) virarem `LimitsOptions` | Acréscimo, com os valores de hoje como padrão. Nada sai |
| 36 | Sobrecargas dos storages com `NpgsqlDataSource` e `IOptions` | Acréscimo |
| 37 | `Problem` com `detail` nas respostas de erro do REST | Contrato de borda, acréscimo de campo. Vai em `### Changed` e no `expected-differences.json` se o `comparison` observar |
| 38 | Schema e `enum` nas tools do MCP | Contrato de borda. O nome das tools não muda. Um `enum` pode recusar um valor que hoje passa, e o desenho diz o que um cliente antigo recebe |
| 41 | Papel só leitura para `DELETE /flow/api/traces` e `POST /flow/api/deploys`, que hoje usam a política da leitura | Acréscimo de opção, com o padrão de hoje. A matriz de autorização é refeita inteira |
| 31 | Unificar o `DashboardAccessGate` e o `McpAccessGate` | Interno, sem mudança de comportamento. Vai junto do 41, porque os dois mexem na autorização |
| 57 | Tirar os dois `InternalsVisibleTo` do núcleo para os storages | Pede superfície pública nova para o que os storages usam. O desenho diz qual, e ela segue o "interface só ganha membro com implementação padrão" |
| 58 | Tirar o `InternalsVisibleTo` do painel, com uma interface pública pequena e só de leitura sobre as traces vivas | Superfície pública nova, que terceiros vão poder consumir. Provavelmente pede ADR |
| 59 | Os satélites conferirem a versão do núcleo na partida e avisarem quando diferir | Acréscimo de comportamento (um aviso de log), com `EventId` fixo desde o nascimento (item 74) |
| Sem item | A remoção dos três `[Obsolete]` da `0.6.0` | Depende da pergunta 2 |

**Fora do grupo B, candidatos que a Planejadora propõe trazer, porque ficaram fora da `0.7.0` só pelo congelamento:** o item 75
(a frase do README que diz que "NuGet warns", quando quem avisa é o build), o 77 (o `detect-changes` com dois argumentos) e o
11 (testes sensíveis a timing sob carga de CI). São pequenos e não mexem na API.

**Fica de fora, por precisar de decisão de produto ou de arquitetura antes:** os itens 2, 4, 5, 6, 7, 10, 13, 14 e 23, o 76
(se o `schema.sql` vai no `.nupkg`), o 15 (a limpeza da regra de ouro, que pede um levantamento) e o 62 (em espera, sem
reprodução). Os itens 1, 20 e 21 continuam com o dono (D-329).

## As fases propostas, em ordem

| Fase | O que faz | Por que nesta ordem |
|---|---|---|
| 77 | **A rede antes da migração.** O item 74 (o `EventId` fixo), o 77 (o `detect-changes`), o 75 (a frase do README) e o 11. Mais um teste de guarda do ADR-0029, pedido da auditoria: todo `[Obsolete]` do `src` diz na mensagem a versão em que o membro sai. Hoje os três da `0.6.0` dizem só "Use ...", e o teste nasce com eles corrigidos | O 74 tem de vir antes de qualquer renome. Com a guarda do `[Obsolete]`, cada depreciação da Fase 79 nasce conferida. O resto é barato e protege o que vem |
| 78 | **O desenho da API, sem código de produto.** A lista dos renomes do 32 com o nome novo de cada um, a superfície do 57 e do 58, o formato do `LimitsOptions` (34), o modelo do papel só leitura (41) e o que um cliente do MCP recebe com o `enum` (38). Sai no `contratos.md`. O desenho do 57 e do 58, a superfície nova no lugar do `InternalsVisibleTo`, vem com ADR. **O desenho passa pela leitura da auditoria antes de qualquer código da 79 e da 80**, e cada linha nova no `PublicAPI` dispara o inventário do D-319 | A `0.8.0` é a única migração de uma vez. Desenhar antes evita que uma fase renomeie e a seguinte renomeie de novo |
| 79 | **Os nomes e as depreciações.** O 32, o 42 (os dois atributos), o 33 e os três `[Obsolete]` da `0.6.0`, conforme a pergunta 2 | Tudo o que entra em `### Deprecated` e `### Removed` fica numa fase, e o `CHANGELOG` conta a migração num lugar só |
| 80 | **As superfícies novas e a autorização.** O 34, o 36, o 37, o 38, o 59, o 57 e o 58, mais o 41 e o 31 juntos | Acréscimos depois dos renomes, para nascerem já com os nomes novos. O 41 e o 31 refazem a matriz de autorização uma vez só |

Cada fase fecha com a auditoria e o pacote real antes de a seguinte abrir, como na `0.7.0`. Antes do release, o D-318
inteiro, com o item 3.

## As perguntas ao dono

1. **O tamanho.** Todo o grupo B na `0.8.0`, com a migração de uma vez (a recomendação, pelo ADR-0029), ou dividido em duas
   versões?
2. **Os três `[Obsolete]` da `0.6.0`.** (a) Sair na `0.8.0`, porque terão passado por duas minors publicadas com o aviso, mais
   do que o ciclo que o ADR-0029 pede. (b) Ficar até a `0.9.0`, com a mensagem da `0.8.0` dizendo a versão em que saem, como o
   ADR-0029 pede para as depreciações novas. A recomendação é (a), com o `### Removed` dizendo para onde ir, e a auditoria concorda.
3. **Os candidatos de fora do grupo B** (75, 77 e 11) entram na `0.8.0`?
4. **As decisões de produto em aberto** que tocam a API: o 76 (o `schema.sql` no `.nupkg`) e o 23 (o painel numa API só com
   JWT). Entram agora, para a migração ser uma só, ou ficam para depois?
5. **O critério da `1.0`** (ADR-0029, é do dono). A proposta da Planejadora é pelo menos uma minor depois da versão da API sem
   nenhuma linha removida do `PublicAPI.Shipped.txt`, e o inventário completo do D-318. Decidir agora diz se a `0.9.0` é
   candidata à `1.0`.

## Como a `0.8.0` não vira outra `0.6.0`

O mesmo congelamento da `0.7.0`: vale desde a abertura, e só entra segurança, regressão de uma PR da própria `0.8.0` e o que o
dono decidir de forma explícita. Achado novo vai para o roadmap. Cada fase fecha com a leitura da auditoria antes de a próxima
abrir.

## O que falta

As respostas do dono às cinco perguntas, que a auditoria leva, e a `0.7.0` publicada. Só depois disso a Planejadora escreve
os arquivos das Fases 77 a 80 e registra a decisão.
