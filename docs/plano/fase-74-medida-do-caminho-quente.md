# Fase 74: a medida e o caminho quente (D-320, grupo C da `0.7.0`)

**Estado (02/12/2026):** entregue e fechada (D-354). A 74.0 (item 9) entrou pela #576 (`0c9dc8a`), com o
`docs/benchmarks/0.7.0.md` e a seção de custo do README nos dois idiomas. O item 35 entrou pela #581 (`a3333e2`), na 74.2:
um passo gravado não copia mais a lista de spans da trace. A #583 (`1e98032`) pôs no README e no relatório o custo de um
passo dentro de uma requisição. A #585 (`844c679`) fechou a 74.1 (item 65) como não reproduzida e o item 43 como medido, sem
ganho. Os dois achados da 74.0 eram a ordem das rodadas e a carga da máquina, e um controle provou isso (D-352). A
auditoria fechou a fase com o pacote real `0.7.0-audit.13`, e a Fase 75 abre.

O README publica um custo por requisição, e a `0.6.0` mediu duas coisas que ele não explica. Uma: ninguém mediu esse custo
com várias requisições ao mesmo tempo, que é onde o `ConcurrentDictionary` e o `Channel` do `FlowRecorder` apareceriam.
Outra: o `Flow.Step` com `Enabled = true`, dentro de uma requisição, ficou mais caro no `net8.0` que na `0.5.3`, e a causa
não foi procurada (D-313). Esta fase mede as duas, acha a causa, e só mexe no caminho quente se achar algo que valha a pena.

**O harness não gravava passo nenhum** (D-340). O `tests/NetApiFlow.Benchmarks/BenchmarkHost.cs` chama `ClearProviders()`,
e sem provedor de log e sem outro ouvinte o ASP.NET Core não cria a `Activity` da requisição, que é por onde o NetApiFlow
acha a trace de um passo. Então o "Nested, 4 steps" e o "StepsInsideARequest" mediram requisições sem gravar passo, e a
frase de custo do README da `0.6.0` ("about 16 to 23 μs to the endpoint with four nested steps") e a do site não incluem o
custo de gravar os passos. A auditoria pediu à Executora uma PR só de teste que conserta o harness, com uma checagem de que a
requisição `/nested` gravou os passos, antes da 73.6. Esta fase mede de novo com o harness consertado e reescreve a frase do
README e a do site (D-334).

**A régua da medida nova (D-342):**

- **A linha principal mede o caso típico**, com a `Activity` do servidor, que é o de um app de produção com o log ligado. Para
  não pagar o I/O do console, que foi o motivo do `ClearProviders()` (linha 19 do `docs/benchmarks/0.6.0.md`), o harness usa
  um provedor de log que diz `Enabled` no `Critical` e não escreve nada. O logger ligado faz o ASP.NET Core criar a
  `Activity`, sem custo de escrita.
- **O caminho da 73.7**, sem a `Activity` do servidor (um app com o log calado), vira uma linha à parte. A 73.7 entrou
  pela #571 (`fe0eca2`), e esse caminho agora grava passos, então a 74.0 mede **as duas linhas** (pedido da auditoria,
  01/12/2026). O que a #571 já mostrou, só no caso típico, no harness da #566: a alocação por requisição ficou igual antes
  e depois (`net10.0` `Simple` 11,08 KB e `Nested` 17,78 KB; `net8.0` de 11,58 a 11,61 KB e de 19,22 a 19,23 KB). A
  auditoria trocou a medição de tempo dessa PR por essa checagem, porque o tempo oscilou até 6x de uma rodada a outra na
  máquina. O caminho sem a `Activity` ninguém mediu ainda.
- **A PR do harness**, que vem antes da 73.7, prova os passos pelo caso típico. A checagem confere o `Simple` com 1 passo (o
  `Endpoint` automático do Minimal API, que o `CaptureMinimalApiEndpoints` grava por padrão) e o `Nested` com 5 (os quatro
  `Flow.Step` e o `Endpoint`). O `Simple` não é "sem passo": ele também deixou de gravar a etapa automática na `0.6.0`.

**O que a 74.0 reescreve**, levantado pela Planejadora no `develop` `2229ed7` e no site `1306c3c` (D-342). Cada linha diz se o
número depende de os passos serem gravados.

| Onde | O quê | Depende |
|---|---|---|
| `README.md` 1186-1190 e `README.pt-BR.md` 1205-1209 | O método: `Simple` "no steps marked" e `Nested` com quatro `Flow.Step` | Sim, os dois cenários |
| `README.md` 1194-1196 e `README.pt-BR.md` 1213-1215 | A tabela. A linha Enabled (18.7, 19.6, 29.9 e 23.1 μs) | Sim. As linhas Absent e Disabled, não |
| `README.md` 1198-1201 e `README.pt-BR.md` 1217-1220 | "the enabled `Simple` request took between 15.7 and 23.5 μs on .NET 10" | Sim |
| `README.md` 1203-1204 e `README.pt-BR.md` 1222-1224 | "about 13 to 14 μs to an endpoint with no steps marked, and about 16 to 23 μs to the endpoint with four nested steps" | Sim |
| `README.md` 1204-1205 e `README.pt-BR.md` 1224-1225 | `Enabled = false`, de 0.4 a 1.7 μs | Não |
| `README.md` 1206-1207 e `README.pt-BR.md` 1225-1226 | "With 16 requests in flight ... about 4 to 5 μs per request" | Sim |
| `README.md` 1211-1212 e `README.pt-BR.md` 1230-1231 | O passo com `Enabled = false`: 0.5 ns e nenhuma alocação, contra 68 a 84 ns e 232 bytes na `0.5.3` | Não |
| `README.md` 1213-1215 e `README.pt-BR.md` 1232-1234 | O passo com `Enabled = true` dentro de uma requisição: +41 ns contra a `0.5.3` no .NET 8, ruído no .NET 10 | Sim, e do lado da `0.5.3` não se sabe (a 74.1) |
| `README.md` 1216 e `README.pt-BR.md` 1235 | "The memory allocated per step is the same" | Sim |
| `docs/benchmarks/0.6.0.md` 19 | "Logging providers are cleared": a causa, no próprio método | A frase muda |
| `docs/benchmarks/0.6.0.md` 23 e 26 | A definição dos cenários e do `Flow.Step` "inside a request that is being traced" | Sim |
| `docs/benchmarks/0.6.0.md` 33-37 e 43-47 | As tabelas por TFM. A linha Enabled, com a alocação (8.13 e 9.91 KB; 7.85 e 9.62 KB) | Sim. Absent e Disabled, não |
| `docs/benchmarks/0.6.0.md` 39 e 49 | "adds 12.8 μs to `Simple` and 22.6 μs to `Nested`" e "14.2 μs ... 15.7 μs" | Sim. Os números do `Enabled = false`, não |
| `docs/benchmarks/0.6.0.md` 51 | "The old README said ... 32 μs ... was wrong" | Não se sabe: a 74.1 diz se a medida antiga tinha o `ClearProviders()` |
| `docs/benchmarks/0.6.0.md` 57-64 e 66-73 | As tabelas do `Flow.Step`. "Enabled = true, inside a request" (+46.8 ns e +15.1 ns; 350 e 353 B) | Sim. "Outside any request" e as de `Enabled = false`, não |
| `docs/benchmarks/0.6.0.md` 77-81 | As conclusões: 79 (+41 ns), 80 (+9 ns) e 81 (alocação por passo) | Sim. A 77 e a 78, não |
| `docs/benchmarks/0.6.0.md` 85-90 | "What this does not show" | Ganha a ressalva |
| `docs/benchmarks/0.6.0.md` 106 em diante | O apêndice das rodadas "Enabled = true, inside a request" | Sim |
| Site, `index.html` 81 e `en/index.html` 82 | "13 a 14 microssegundos ... 16 a 23 com quatro etapas aninhadas" | Sim. O "0,4 a 1,7" do `Enabled = false`, não |

Os nove README de pacote, o `CHANGELOG.md` e a página do Release `v0.6.0` não têm número de custo. O `docs/benchmarks/0.6.0.md`
fica como histórico, e o arquivo novo da 74.0 diz o que mudou na régua. Um dado para a 74.1: dentro da requisição o passo aloca
350 B, e fora 320 B, e se o de dentro não gravava, os dois mediram quase o mesmo caminho. **Um indício para a 74.0**
(D-344): nas execuções secas da #566, com os passos gravados, a linha Enabled aloca cerca de 12 KB no `Simple` e 20 KB no
`Nested`, contra cerca de 7,9 KB e 9,6 KB do host antigo. Execução seca não é medida, e o número de verdade é o da 74.0.

**Esta fase é de medida primeiro.** Nenhuma otimização entra sem o número que a justifique (KISS e YAGNI, `CLAUDE.md`).

A `0.7.0` **não quebra a API pública** (D-320). Nenhuma tarefa daqui acrescenta ou remove uma linha do `PublicAPI`.

## Os achados e o que a Planejadora conferiu

| # | Item do roadmap | Conferi |
|---|---|---|
| 9 | Benchmark sob concorrência. Os arquivos de `tests/NetApiFlow.Benchmarks` medem uma requisição por vez: sem `ThreadingDiagnoser`, sem paralelismo, sem contenção. É a única afirmação numérica do README que nunca foi medida na condição em que vai ser usada | Confirmei por inspeção em 18/11/2026 (o item). A lista de arquivos de hoje: `EnabledOverheadBenchmarks`, `DisabledOverheadBenchmarks`, `AbsentOverheadBenchmarks` e as variantes de `PathBase`, rota excluída e sem etapa de endpoint |
| 65 | O `Flow.Step` com `Enabled = true`, dentro de uma requisição, custa mais que na `0.5.3`. Em 8 rodadas pareadas: no `net8.0` mais alto em 8 de 8 (mediana +41 ns, cerca de 15%, o menor +12 ns, uns 10 µs numa requisição de 250 passos), no `net10.0` dentro do ruído (+9 ns, mais alto em 4 de 8). A alocação é igual (350 B contra 353 B, 349 B contra 352 B). Com `Enabled = false`, muito mais barato | Li a D-313 e `docs/benchmarks/0.6.0.md`. **Não repeti as medidas.** A causa não foi procurada, e o argumento de que os dois `Volatile.Read` da 60.9b não são a causa é raciocínio, não medida |
| 43 | No `net8.0`, o `HttpClientActivityTagBackfill` usa reflexão (`GetProperty(...).GetValue(...)`) a cada evento de `HttpClient`, que é caminho quente | Achado da Executora na Fase 62 (D-239). Arquivo: `src/NetApiFlow/Instrumentation/HttpClientActivityTagBackfill.cs` |
| 35 | As alocações do caminho quente, exceto compilar os padrões de rota uma vez (que entrou na Fase 53) | Li o item (D-236) |

## Ponto de parada

- **Medida honesta primeiro.** Toda medida diz a máquina, a carga dela, o runtime, as rodadas e o commit do harness, como
  `docs/benchmarks/0.6.0.md`. Uma máquina com carga (a da `0.6.0` oscilou de 18% a 96%) só dá ordem de grandeza, e o
  relatório diz isso.
- **A segurança não se troca por velocidade.** Se a causa do item 65 for um `try/catch` da Fase 65 ou a resolução da trace
  da Fase 55, que existem para "nunca derrubar a API" e "uma trace por requisição", o custo fica e o relatório o **documenta**
  com o número. A Executora não remove uma proteção para ganhar nanossegundo.
- **O núcleo é AOT-limpo** (Fase 42). Qualquer solução do item 43 passa a `AotCoreVerificationNet8` **sem nenhum aviso `IL`**.
  Se a única saída exigir reflexão não anotada, o item fica como está e o relatório diz por quê.
- **Sem otimização sem número.** Os itens 43 e 35 só entram se a 74.1 ou a 74.2 mostrar o ponto quente com a alocação ou o
  tempo medidos. Um ganho dentro do ruído não entra.
- O `Fase59DesempenhoVerification` fixa o `NetApiFlow` `0.5.3` de propósito (`dependencies.md`). A Executora não sobe essa
  linha.

## Tarefa 74.0: o benchmark sob concorrência (item 9)

**Entregue pela #576** (`0c9dc8a`, D-352).

1. Cenários novos em `tests/NetApiFlow.Benchmarks`, com **requisições em paralelo** contra o mesmo host.
   `ThreadingDiagnoser` ligado (contenção de lock e itens na fila do thread pool) e o `MemoryDiagnoser`. **A matriz,
   reduzida pela auditoria (D-349):**
   - Quatro classes: sem o NetApiFlow (`Absent`), com `Enabled = false` (`Disabled`), com `Enabled = true` (`Enabled`) e com
     `Enabled = true` e o log calado, sem a `Activity` do servidor, que a 73.7 passou a gravar (D-342).
   - Em cada classe rodam o `Nested` e o `NoMatchingEndpoint`, em concorrência 1 e 16, que são as linhas da tabela do README
     e os "16 in flight". O `NoMatchingEndpoint` é a requisição sem endpoint casado, que mede o custo de publicar na falha
     do roteamento (73.3, D-334). No harness da #576, ele é um método da classe base, ao lado do `Nested`.
   - O `Enabled` também roda o `Nested` em 4 e 64, para o item 9.
   - O `Simple` roda nas quatro classes, só em concorrência 1 (D-350). É a frase "an endpoint with no steps marked", a
     primeira que alguém lê sobre custo, no README e no site.
   - Ficam fora a classe com o ouvinte de métricas do usuário e a combinada, com o ouvinte e o log calado. A alocação delas
     já foi conferida na 73.3 e na 73.7, e nenhuma frase pública as usa.
   - Os dois TFMs, em rodadas alternadas, com o job `short`, a mediana, o ruído declarado e a alocação. A estimativa é de
     cerca de uma hora, com parada aos 90 minutos.
2. O que se mede: o custo por requisição e a vazão com N em paralelo, a contenção do `FlowRecorder`
   (`ConcurrentDictionary` e `Channel`) e se a fila de gravação (1000) enche e descarta a partir de que carga.
3. **O mesmo roteiro contra o pacote publicado `0.6.0`** (e contra a `0.5.3` quando a comparação ajudar), para a Planejadora
   e a auditoria verem se a concorrência piorou algo, e não só o número isolado. A linha com uma requisição só confere o
   ponto final da D-331 (a branch da 73.3 no `EnabledOverheadBenchmarks`). Se não bater em ordem de grandeza, a máquina mudou,
   e o relatório diz isso. Essa linha é conferência, e não uma afirmação nova.
4. O resultado vai para `docs/benchmarks/` num arquivo novo, com a máquina, a carga, os runtimes, o commit e o método.
5. **O README, nos dois idiomas:** a frase do custo ganha, em ordem de grandeza, o que a concorrência mostrou, ou diz com
   clareza o que **não** foi medido. Uma afirmação numérica sem a condição dela não fica.

**Quem escreve o quê.** O `docs/benchmarks/0.7.0.md` é da Executora, no passo 4. As tabelas, a máquina, a carga, os runtimes,
o commit, o método e as rodadas saem do que ela mediu. A seção do README nos dois idiomas também é dela, no passo 5, a partir
do rascunho abaixo. O `docs/benchmarks/0.6.0.md` fica como histórico. A frase do site muda no passo 18 do `release-0.7.0.md`,
numa PR no `netapiflow-site` que a Executora escreve, como na Fase 76, e a auditoria mergeia (D-350).

### Rascunho do texto novo de custo (pedido da auditoria, 02/12/2026)

**Usado na #576** (`0c9dc8a`). A Executora trocou os marcadores no próprio README, e o texto final está lá. O rascunho
abaixo fica como estava, como histórico. A #576 mudou três coisas: a coluna "No matching endpoint" saiu da tabela de uma
requisição por vez, porque essas células do .NET 10 tinham ruído demais; a frase do `Disabled` dá a faixa medida; e a linha
do `Flow.Step` com `Enabled = true` ficou como não medida, até a #583 medi-la com os passos gravados.

A Planejadora não escreve o README nem o site. O texto abaixo é o ponto de partida, e quem entrega a tabela troca os
marcadores: `[μs]` é um tempo por requisição, `[KB]` uma alocação por requisição, `[descartes]` o contador
`persistence.failures` de uma rodada, e `[n]` e `[x]` vêm do método. Uma frase cujo número não vier da medida sai do texto, não
fica com um número estimado. O rascunho segue a matriz da D-349 e da D-350: o `Simple` está só na tabela de uma requisição por vez.

**README, em inglês**, no lugar da seção "Performance and overhead" inteira:

> ## Performance and overhead
>
> **The numbers published with 0.6.0 were too low.** The benchmark host cleared the logging providers, so ASP.NET Core
> created no request `Activity` and NetApiFlow recorded no step: the enabled rows measured a request without its steps. The
> host now keeps a logging provider that writes nothing, so every step is recorded, as in an app with logging on.
>
> Measured with `tests/NetApiFlow.Benchmarks` (BenchmarkDotNet) on 0.7.0, against a minimal ASP.NET Core pipeline with
> NetApiFlow **absent** (package not installed), **disabled** (`Enabled = false`) and **enabled** (default options). There are
> three endpoints. `Simple` has no steps marked. `Nested` has four nested `Flow.Step` calls, mirroring a
> Controller→Service→Repository→Database chain.
> `No matching endpoint` is a request that no route matches, which NetApiFlow lists as soon as routing fails. Enabled is
> measured two ways: a typical app, with logging on or OpenTelemetry, and an app with silent logs (`ClearProviders()` and no
> OpenTelemetry), where no request `Activity` exists.
>
> One request at a time:
>
> | Scenario | Simple, .NET 8 | Simple, .NET 10 | Nested, 4 steps, .NET 8 | Nested, 4 steps, .NET 10 | No matching endpoint, .NET 8 | No matching endpoint, .NET 10 |
> |---|---|---|---|---|---|---|
> | Absent (package not installed) | [μs] | [μs] | [μs] | [μs] | [μs] | [μs] |
> | Disabled (`Enabled = false`) | [μs] | [μs] | [μs] | [μs] | [μs] | [μs] |
> | Enabled, typical app | [μs] | [μs] | [μs] | [μs] | [μs] | [μs] |
> | Enabled, silent logs | [μs] | [μs] | [μs] | [μs] | [μs] | [μs] |
>
> 16 requests in flight, time per request, without `Simple`:
>
> | Scenario | Nested, 4 steps, .NET 8 | Nested, 4 steps, .NET 10 | No matching endpoint, .NET 8 | No matching endpoint, .NET 10 |
> |---|---|---|---|---|
> | Absent (package not installed) | [μs] | [μs] | [μs] | [μs] |
> | Disabled (`Enabled = false`) | [μs] | [μs] | [μs] | [μs] |
> | Enabled, typical app | [μs] | [μs] | [μs] | [μs] |
> | Enabled, silent logs | [μs] | [μs] | [μs] | [μs] |
>
> Median of [n] rounds per side, in alternating order, with the BenchmarkDotNet short job, on [machine] running [OS], with
> .NET [8 runtime] and .NET [10 runtime]. The machine was shared with other programs, and two rounds of the same side differed
> by up to [x]. Read the numbers as an order of magnitude. An enabled `Nested` request allocates [KB] on .NET 8 and [KB] on
> .NET 10.
>
> Tracing a request with default options adds about [μs] to an endpoint with no steps marked, about [μs] to the endpoint
> with four nested steps, and about [μs] to a request that no route matches. With silent logs it adds about [μs] to the
> nested endpoint. Turning tracing off (`Enabled = false`)
> keeps almost all of that away ([μs] to [μs]) without removing the package.
>
> With more requests in flight, the enabled `Nested` request takes about [μs] per request with 4, [μs] with 16 and [μs] with
> 64, on .NET 10. **With 16 and 64 requests in flight, the persistence queue dropped traces:** [descartes] and [descartes] in
> one run (the `persistence.failures` counter). A dropped trace is not written, so those rows leave out the cost of writing
> it. 0.6.0 drops traces the same way when the queue of 1000 traces is full.
>
> `Flow.Step` itself, compared with the published 0.5.3 on the same machine:
>
> - With `Enabled = false` a step costs about 0.5 ns and allocates nothing outside a traced request, against 68 to 84 ns and
>   232 bytes in 0.5.3.
> - With `Enabled = true`, inside a traced request: [o resultado da 74.1].
>
> Method: each scenario runs as its own process, so the process-wide `ActivitySource` listener of one scenario can't bias
> another. The full report has every table with its ranges, the hardware, the machine load and the commands to repeat the
> measurement: [docs/benchmarks/0.7.0.md](docs/benchmarks/0.7.0.md). The 0.6.0 report stays at
> [docs/benchmarks/0.6.0.md](docs/benchmarks/0.6.0.md), and its enabled rows have no steps recorded.

**README, em português**, no lugar da seção "Desempenho e overhead" inteira, com o mesmo conteúdo:

> ## Desempenho e overhead
>
> **Os números publicados com a 0.6.0 estavam baixos demais.** O host do benchmark limpava os provedores de log, então o
> ASP.NET Core não criava a `Activity` da requisição, e o NetApiFlow não gravava nenhuma etapa: as linhas ligadas mediram uma
> requisição sem as etapas dela. Agora o host mantém um provedor de log que não escreve nada, e toda etapa é gravada, como num
> app com o log ligado.
>
> Medido com `tests/NetApiFlow.Benchmarks` (BenchmarkDotNet) na 0.7.0, contra um pipeline mínimo do ASP.NET Core com o
> NetApiFlow **ausente** (pacote não instalado), **desligado** (`Enabled = false`) e **ligado** (opções padrão). São três
> endpoints. O `Simple` não tem nenhuma etapa marcada. O `Nested` tem quatro chamadas aninhadas de `Flow.Step`, espelhando
> uma cadeia Controller→Service→Repository→Database. O `Sem endpoint casado` é uma requisição que nenhuma rota casa, e que o NetApiFlow
> lista assim que o roteamento falha. O ligado é medido de dois jeitos: um app típico, com o log ligado ou com OpenTelemetry, e
> um app com o log calado (`ClearProviders()` e sem OpenTelemetry), em que não existe a `Activity` da requisição.
>
> Uma requisição por vez:
>
> | Cenário | Simple, .NET 8 | Simple, .NET 10 | Nested, 4 etapas, .NET 8 | Nested, 4 etapas, .NET 10 | Sem endpoint casado, .NET 8 | Sem endpoint casado, .NET 10 |
> |---|---|---|---|---|---|---|
> | Ausente (pacote não instalado) | [μs] | [μs] | [μs] | [μs] | [μs] | [μs] |
> | Desligado (`Enabled = false`) | [μs] | [μs] | [μs] | [μs] | [μs] | [μs] |
> | Ligado, app típico | [μs] | [μs] | [μs] | [μs] | [μs] | [μs] |
> | Ligado, log calado | [μs] | [μs] | [μs] | [μs] | [μs] | [μs] |
>
> 16 requisições ao mesmo tempo, tempo por requisição, sem o `Simple`:
>
> | Cenário | Nested, 4 etapas, .NET 8 | Nested, 4 etapas, .NET 10 | Sem endpoint casado, .NET 8 | Sem endpoint casado, .NET 10 |
> |---|---|---|---|---|
> | Ausente (pacote não instalado) | [μs] | [μs] | [μs] | [μs] |
> | Desligado (`Enabled = false`) | [μs] | [μs] | [μs] | [μs] |
> | Ligado, app típico | [μs] | [μs] | [μs] | [μs] |
> | Ligado, log calado | [μs] | [μs] | [μs] | [μs] |
>
> Mediana de [n] rodadas por lado, em ordem alternada, com o job curto do BenchmarkDotNet, num [máquina] com [sistema], com o
> .NET [runtime 8] e o .NET [runtime 10]. A máquina estava dividida com outros programas, e duas rodadas do mesmo lado
> diferiram até [x]. Leia os números como ordem de grandeza. Uma requisição `Nested` ligada aloca [KB] no .NET 8 e [KB] no
> .NET 10.
>
> Rastrear uma requisição com opções padrão soma cerca de [μs] num endpoint sem nenhuma etapa marcada, cerca de [μs] no
> endpoint com quatro etapas aninhadas, e cerca de [μs] numa requisição que nenhuma rota casa. Com o log calado, soma cerca
> de [μs] no endpoint aninhado. Desligar o rastreamento
> (`Enabled = false`) mantém quase tudo isso longe ([μs] a [μs]) sem precisar remover o pacote.
>
> Com mais requisições ao mesmo tempo, a requisição `Nested` ligada leva cerca de [μs] por requisição com 4, [μs] com 16 e
> [μs] com 64, no .NET 10. **Com 16 e 64 requisições ao mesmo tempo, a fila de gravação descartou traces:** [descartes] e
> [descartes] numa rodada (o contador `persistence.failures`). Uma trace descartada não é gravada, então essas linhas não
> incluem o custo de gravá-la. A 0.6.0 descarta do mesmo jeito quando a fila de 1000 traces enche.
>
> O `Flow.Step` em si, comparado com a 0.5.3 publicada, na mesma máquina:
>
> - Com `Enabled = false` um passo custa cerca de 0,5 ns e não aloca nada fora de uma requisição rastreada, contra 68 a 84 ns
>   e 232 bytes na 0.5.3.
> - Com `Enabled = true`, dentro de uma requisição rastreada: [o resultado da 74.1].
>
> Método: cada cenário roda no seu próprio processo, para o listener de `ActivitySource` de um cenário, que é por processo,
> não contaminar o outro. O relatório completo (em inglês) tem todas as tabelas com as faixas, o hardware, a carga da máquina e
> os comandos para repetir a medição: [docs/benchmarks/0.7.0.md](docs/benchmarks/0.7.0.md). O relatório da 0.6.0 continua em
> [docs/benchmarks/0.6.0.md](docs/benchmarks/0.6.0.md), e as linhas ligadas dele não têm etapas gravadas.

**Site, `index.html` (português), o parágrafo do "Overhead medido":**

> Coleta assíncrona e desligável por ambiente. Medido na 0.7.0 com BenchmarkDotNet, no .NET 8 e no .NET 10, num notebook que
> também rodava outros programas, então leia como ordem de grandeza. O rastreamento soma cerca de [μs] microssegundos a uma
> requisição sem nenhuma etapa marcada, cerca de [μs] com quatro etapas aninhadas, todas gravadas, e cerca de [μs] a uma
> requisição que nenhuma rota casa. Com
> Enabled = false soma de [μs] a [μs]. Os números da 0.6.0 eram menores porque o benchmark dela não gravava as etapas. O
> benchmark publicado, não estimado.

**Site, `en/index.html` (inglês):**

> Asynchronous collection, toggleable per environment. Measured on 0.7.0 with BenchmarkDotNet, on .NET 8 and .NET 10, on one
> laptop that was also running other programs, so read it as an order of magnitude. Tracing adds about [μs] microseconds to a
> request with no steps marked, about [μs] with four nested steps, all of them recorded, and about [μs] to a request that
> no route matches. With
> Enabled = false it adds [μs] to [μs]. The 0.6.0 numbers were lower because its benchmark did not record the steps. The
> benchmark and its method are published.

Os links do site ficam como estão. A linha do custo no "check these first" do `release-0.7.0.md` (passo 17) já diz o motivo e
"Use the new numbers", e só deixa de ser provisória quando a tabela entrar.

## Tarefa 74.1: a causa do custo do `Flow.Step` (item 65)

**Fechada pela #585** (`844c679`, D-354): não reproduzido, e agora mais barato que a `0.5.3`. Com os passos gravados nos dois
lados, o passo dentro de uma requisição de 250 passos é de 35 a 40% mais rápido e aloca de 55 a 60% menos que na `0.5.3`. Os
+41 ns da D-313 foram medidos com o lado da `0.6.0` sem gravar os passos, então compararam trabalhos diferentes. A bisseção
não rodou.

A medição pede isolar **uma mudança por vez**. As mudanças do caminho quente desde a `0.5.3` são as Fases 53, 55, 57 e 65 e a
60.9b, e a Fase 73 (D-334). Na 73, a #551 mexe no fim da requisição, a #554 resolve o estado da requisição por comando SQL e
por passo de autorização, a 73.3 liga o ouvinte da métrica do roteamento e a 73.6 mexe no `CompleteFlowSpan`. Este último roda
no fechamento de todo `Flow.Step`, que é o caminho exato que o item 65 mede. A bisseção pode parar na Fase 73.

1. **Antes de reproduzir, saber o que cada lado grava** (D-340). A 74.1 também diz se a medida antiga que a linha 51 do
   `docs/benchmarks/0.6.0.md` corrigiu (o "32 μs") tinha o `ClearProviders()` (D-342). **O que a #566 já mostrou** (D-344):
   com o host consertado, a `0.5.3` grava os 250 passos do `/steps`, sem o `Endpoint` automático, que ela não tem. Com o host
   antigo, ainda não se sabe. O `Fase59DesempenhoVerification` compila o mesmo
   `BenchmarkHost.cs`, com o `ClearProviders()`, contra a `0.5.3` publicada. Do lado da `0.6.0`, o `Flow.Step` medido não
   gravava passo. Do lado da `0.5.3`, ninguém sabe: antes do `FlowTraceResolver` (D-269) a trace podia ser achada por outro
   caminho. Se um lado grava e o outro não, o +41 ns compara coisas diferentes. A Executora confere os dois lados, com o
   harness consertado e com o antigo, e diz.
2. Reproduzir os números da D-313 (`net8.0`, 8 rodadas pareadas contra a `0.5.3`) no mesmo harness
   (`Fase59DesempenhoVerification`), já consertado, para saber se o +41 ns aparece de novo na máquina de hoje.
3. Se aparecer: **bisseção** pelos commits do `develop`, ou por referência de projeto em cada fase, medindo só o
   `Flow.Step` com `Enabled = true` dentro de uma requisição. A saída é uma tabela: o commit ou a fase, a mediana, o desvio.
4. A causa: o arquivo e a linha, e se é custo de uma proteção (então fica e se documenta) ou acidental (então se corrige).
5. Se for acidental e a correção for pequena, ela entra aqui, com a medida antes e depois, **nos dois TFMs**, e o `net10.0`
   não pode piorar.
6. Se **não** reaparecer, o relatório diz isso e o item 65 fecha como "não reproduzido na máquina de hoje", com as rodadas.

## Tarefa 74.2: reflexão no `net8.0` e alocações (itens 43 e 35), só com número

- **43.** Primeiro mede: o custo por evento de `HttpClient` da reflexão no `net8.0`, com a alocação. Se o custo for
  mensurável, trocar por uma leitura que não reflita a cada evento (um acessor guardado por tipo, por exemplo), dentro da
  regra do AOT. Se for ruído, o item fecha com a medida.
  **Fechado pela #585** (`844c679`, D-354): medido, sem ganho. A leitura por reflexão custa 24,4 ns e não aloca, cerca de
  50 ns por chamada de saída, e nenhum código mudou.
- **35.** Um perfil de alocação do caminho quente de uma requisição com `Enabled = true`. Cada alocação que sobra por
  requisição e que se evita sem deixar o código mais difícil de ler entra, com o antes e o depois. As outras ficam no relatório.
  **Entregue pela #581** (`a3333e2`, D-352): o passo é achado do fim da lista de spans, sem copiá-la. O que ainda aloca,
  cerca de 1,4 a 1,6 KB por passo, não foi medido por origem.

## Fora de escopo

- O grupo B (a API pública).
- Mudar o desenho do `FlowRecorder`, do `Channel` ou das stores, a menos que a 74.0 mostre contenção real e a Planejadora
  responda antes. Nesse caso a Executora **para** e relata.
- Medir storages em banco (PostgreSQL e SQL Server) sob carga: não é o custo do que o README promete.

## Critério que vale para a fase inteira

- `dotnet build`, `dotnet test`, `dotnet format` limpos nos dois TFMs, e o AOT sem aviso `IL`.
- Toda mudança de código do caminho quente com a medida antes e depois, contra o pacote publicado, nos dois TFMs.
- Cada mudança de comportamento do README com a medida que a sustenta.
- Nenhuma linha nova ou removida no `PublicAPI`.
- `CHANGELOG.md`, em inglês, só se algo visível a quem atualiza mudar (`### Changed`, ou `### Fixed` para o custo
  acidental).

## Versionamento e fluxo

- `0.7.0`. Branch `bugfix/74-caminho-quente` a partir de `develop` atualizado, depois da Fase 73 fechada. A 74.0 (só medida
  e README) pode sair numa PR própria, antes da 74.1. Commits pequenos, em inglês, uma linha, sem linha de coautor. Abrir a
  PR e parar.
- A auditoria fecha a fase com o pacote real e o núcleo fixo do D-318 antes de a Fase 75 abrir.

## Relatório final

As tabelas de medida, com a máquina e a carga. A causa do item 65, ou "não reproduzido". O que mudou no README. Cada
otimização com o antes e o depois, e as que foram descartadas por ficarem dentro do ruído.
