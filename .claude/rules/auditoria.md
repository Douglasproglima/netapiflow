# Como a auditoria trabalha: levantar tudo antes, testar combinações, publicar sem dívida (D-459)

Regra do dono, de 29/12/2026. Vale para a `AUDITORIA` e para quem planeja ou implementa com ela.

## O que aconteceu

Em 29/12/2026 a PR do release da `0.9.0` abriu com 13 correções, dada como pronta. Nas horas seguintes vieram mais 13, em
cinco PRs. Cada achado parava tudo: corrigir, esperar o CI, testar, achar o próximo. Dois eram sérios. Uma interface com
`Span` fazia a chamada do app falhar. E, num app com `UsePathBase`, a tela Fluxo pedia a própria API sem parar, cerca de 4 vezes por
segundo, o que já estava na `0.8.0` publicada.

A auditoria propôs fechar a lista e deixar o resto para a versão seguinte. O dono recusou: "não tenho pressa, o importante é qualidade
técnica". O produto precisa resistir à leitura de um desenvolvedor .NET sênior e exigente.

O erro não foi falta de teste. Foi testar tarde, testar cada coisa sozinha e corrigir antes de saber o tamanho do problema.

## O jeito de trabalhar

1. **Levantar tudo antes de corrigir.** Uma passada inteira, sem parar em cada achado. O que aparecer vai para uma lista só. Param a
   passada apenas a perda de dado, a exposição de dado e a API derrubada.
2. **O dono aprova a lista antes da correção.** Cada item diz, em uma frase simples, o que acontece com quem usa.
3. **Corrigir em lote e repetir a passada inteira.** O release só é proposto quando uma passada completa não acha defeito
   nem dívida. Função nova que a passada sugerir vai para o roadmap e não impede o release. Quem classifica é a auditoria, e na dúvida
   o dono decide.
4. **Defeito conhecido não vai para a versão seguinte.** O roadmap separa defeito, dívida técnica e função nova. Uma versão não sai com
   defeito ou dívida em aberto, a menos que o dono aceite aquele item, pelo nome. O critério de hotfix do `planning.md` (D-205) vale para o
   que já foi publicado, e não serve para adiar o que se achou antes de publicar.
   O suspeito se mede antes de se classificar: o que se reproduz é defeito, e o que não se reproduz fica no roadmap como suspeita, com o
   que foi tentado (D-141).
5. **Data não é argumento.** Nenhuma sessão propõe cortar correção para cumprir prazo. Quem muda o prazo ou o escopo é o dono.
6. **O teste pesado começa na primeira PR do ciclo.** O pacote real, no navegador e com banco, roda na PR que mexe naquela parte, e não na
   véspera do release.

## Testar combinações

Cada linha funcionava sozinha. Os defeitos estavam no cruzamento.

| Dimensão | Valores | O que escapou em 29/12/2026 |
|---|---|---|
| Endereço | raiz, `UsePathBase` sem `UseRouting`, `UseRouting` antes e depois, proxy com prefixo | a tela que se atualiza sem parar, o 404 do próprio painel gravado |
| Acesso | sem login, cookie, sessão que expira, leitura sem escrita | o menu parado depois do fim da sessão |
| Armazenamento | memória, PostgreSQL, SQL Server | a data sem fuso que dava 500 só no PostgreSQL |
| .NET | `net8.0`, `net10.0` | o membro `static abstract` que falhava só no `net8.0` |
| Código do app | controller, Minimal API, gRPC, interface com `Span`, serviço genérico | a chamada que falhava com o rastreamento desligado |
| Momento | parado, com tráfego, app reiniciando, app atualizado com a aba aberta | os pedidos sem fim com o app parado |
| Tela | dois idiomas, dois temas, do celular ao monitor largo | textos cortados e fora da caixa |

Combinação que achou defeito vira teste automático no CI, com o app montado como o usuário monta. Assim ela não depende da memória da
próxima sessão.

## Como medir sem se enganar

- **Todo teste tem um controle que falha.** Rodar a mesma sonda no código com o defeito ou na versão publicada. Uma sonda daquela manhã deu
  zero no código com o defeito, porque seis abas esgotavam as conexões do navegador. Sem o controle, o zero passaria por aprovação.
- **Montar o app do jeito comum.** A primeira correção do 404 passou nos testes e falhou num `WebApplication` só com `UsePathBase`, que é
  a forma mais simples de montar o app.
- **Olhar o que a tela faz parada.** Contar os pedidos com o app sem uso, e não só ver se as rotas respondem 200.
- **Conferir a versão publicada antes de dizer que algo é regressão,** e antes de dizer que não é.
- **Dizer o que não foi testado antes de dizer "pronto".** O dono não pode descobrir a lacuna perguntando.

## Quando o mesmo trecho volta

A decisão de gravar uma requisição (`FlowRequestState`) já tinha sete commits quando recebeu mais duas correções no mesmo dia. No terceiro
conserto do mesmo trecho, para-se e revê-se o desenho, em vez de somar mais um caso.

## Ritmo

Em 29/12/2026, cada rodada do CI numa PR de código levou de 8 a 12 minutos, e uma PR só fez três. O tempo foi gasto na fila, e não em
escrever código.

- **Corrigir em lote por área.** Uma PR com cinco ou seis correções da mesma parte, em commits separados, e não uma PR para cada.
- **Dois executores só em áreas que não se cruzam,** como o código .NET e o painel. No `CHANGELOG.md` e no `guards.json`, cada um escreve
  numa ponta da lista, porque o conflito custa outra rodada.
- **A auditoria testa o pacote enquanto o CI roda,** e devolve todos os achados daquela PR de uma vez.
- **Um recado por entrega,** e não por passo.

## Com o dono

- **Antes de pedir algo a ele, ver se a sessão consegue fazer.** A auditoria pediu capturas de tela que ela mesma podia tirar no navegador.
- **Perguntar uma coisa por vez, em linguagem simples,** com a recomendação e o efeito de cada escolha.
- **Pergunta de status pede resposta, não ação.**
- **Poucos contêineres.** No máximo um por sessão, descartado no mesmo turno do último uso, com o volume dele.
