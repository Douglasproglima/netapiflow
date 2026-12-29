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
- **133 e 134 reproduzidos** na `0.8.0` publicada: a página abre com 200, e o script dela dá 404.
