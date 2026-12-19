# ADR-0031: como o painel abre no navegador num app que só tem JWT

## Status
Aceito (19/12/2026, D-380)

## Discussion
[#653](https://github.com/Douglasproglima/netapiflow/discussions/653)

## Contexto

Muita API .NET autentica só com JWT: não tem cookie, não tem tela de login, e o cliente manda o token no cabeçalho
`Authorization`. O item 23 do roadmap ("autenticação do dashboard em API só com JWT") diz que, nesse perfil, o painel não
abre no navegador fora de `Development`. O dono pôs o 23 na `0.8.0`, com o desenho na Fase 78 e o código na Fase 80 (D-353).

O motivo é do navegador, e não do NetApiFlow. Quando alguém digita `/flow` na barra de endereço, o navegador navega sem
cabeçalho `Authorization`. O `EventSource`, que o painel usa para o stream ao vivo, também não deixa pôr cabeçalho. E o painel
de hoje não manda credencial nenhuma nas chamadas à própria API.

O README, perto da linha 815, já diz que o navegador não manda o bearer ao navegar para `/flow`. Mas, logo depois, manda usar
fora de `Development` o `.RequireAuthorization("YourPolicy")`, ou o `.AllowAnonymous()` com um `IFlowAccessFilter` (ADR-0015).
Num app só de JWT, nenhum dos dois abre o painel no navegador.

O plano da Fase 78 tratou o 23 como ponto de parada de segurança: a Executora mede e descreve, e não escolhe.

## Evidência

A sonda da Tarefa 78.2 (relatório na PR #645): um app `net10.0` em `Production`, com o NetApiFlow `0.7.1`, só o
`AddJwtBearer`, uma `FallbackPolicy` que pede usuário autenticado e uma política `AdminOnly` por claim. As respostas foram
medidas com `curl`, que mostra o que o servidor responde. A conclusão sobre o navegador vem de o painel não mandar o
cabeçalho.

| Modo | `/flow` sem token | `/flow` com bearer | `/flow?access_token=` |
|---|---|---|---|
| `.RequireAuthorization("AdminOnly")`, como o README manda | 401 | 200 | 401 |
| `.AllowAnonymous()` com um `IFlowAccessFilter` que pede usuário autenticado | 403 | 200 | 403 |
| O primeiro, mais um `OnMessageReceived` do usuário que lê o `access_token` da URL | 401 | 200 | 200 |

O mesmo vale para `/flow/api/traces` e `/flow/api/stream`. Quem tem o token só abre o painel por um cliente que o mande, como
o `curl` ou um proxy que injeta o cabeçalho. O `IFlowAccessFilter` abre o painel quando decide por algo que o navegador manda
sozinho, como o IP de origem ou um cabeçalho que um proxy põe depois de autenticar.

O painel já tem defesas que pesam na escolha. O `RequestOriginGuard` recusa `Host` e `Origin` fora da lista. A política de
CSP do documento só deixa rodar script da própria origem (`script-src 'self'`).

## As opções

| Opção | Como funciona | Risco |
|---|---|---|
| **1. Token guardado no navegador** | A pessoa cola o token numa tela do painel. Ele fica no `sessionStorage` ou no `localStorage` e vai no `Authorization` de cada chamada. O stream precisa de outro caminho, porque o `EventSource` não manda cabeçalho | Qualquer script da página lê o token. A CSP reduz o risco, mas uma dependência comprometida ainda o alcança. O plano da fase proíbe token no armazenamento do navegador |
| **2. Token na URL** | O painel põe `?access_token=` em cada chamada e no `EventSource`, e o app aceita pelo `OnMessageReceived` | O token vai para o log de acesso do servidor e de cada proxy, para o histórico do navegador e para o `Referer`. O plano proíbe |
| **3. Cookie curto, trocado por um POST com o bearer** | A pessoa cola o token uma vez numa tela do painel. O painel o manda num `POST` a uma rota de troca, que o `JwtBearer` do app valida. A rota responde um cookie `HttpOnly`, `Secure` e `SameSite=Strict`, só para o caminho do painel e de vida curta. Depois, o navegador manda o cookie sozinho, também no stream. O token não fica guardado | Passa a existir um esquema de autenticação do painel, com sessão. O `DELETE /traces` e o `POST /deploys` viram alvos de CSRF, cobertos pelo `SameSite=Strict` e pelo `RequestOriginGuard`. O cookie é cifrado pelo Data Protection do ASP.NET Core: um app com várias instâncias sem as chaves compartilhadas recebe 401 ao trocar de instância. É superfície pública nova, com a opção que liga a troca |
| **4. Nenhum código no painel** | O README ensina a pôr na frente um proxy que autentica a pessoa e injeta o cabeçalho, ou um `IFlowAccessFilter` que decide pelo cabeçalho do proxy ou pelo IP | Nenhum risco novo e nenhuma linha pública. Não resolve o app sem proxy, que é o caso do item |

## Decisão

**A opção 3: um cookie curto, trocado uma vez pelo bearer.** Escolha do dono, em 19/12/2026, à pergunta da auditoria, com a
recomendação da Planejadora. As opções 1 e 2 caem na proibição do plano. A opção 4 entra no README de qualquer jeito, para
quem já tem proxy, mas não entrega o item.

As condições:

1. **Desligada por padrão.** Quem não ligar a troca fica com o comportamento de hoje, inclusive o 404 em produção.
2. **O token vai no cabeçalho `Authorization` do `POST` de troca,** nunca no corpo nem na URL. Assim o `JwtBearer` do app o
   valida pelo caminho normal, e o token não cai em log de corpo. A rota só aceita `POST`, passa pelo `RequestOriginGuard` e
   só devolve o cookie se o `JwtBearer` aceitar o token e a política do painel admitir o usuário.
3. **O token colado nunca é guardado.** Ele vive só na memória da página até o `POST`.
4. **O cookie é `HttpOnly`, `Secure` e `SameSite=Strict`, e o `Path` é o do painel.**
5. **O cookie nunca vive mais que o token.** A expiração é a menor entre a duração configurada e o `exp` do JWT trocado, sem
   renovação. Um token que expira em 5 minutos não vira uma sessão de 30.
6. **O cookie só autentica as rotas do painel.** O `Path` limita o navegador, mas não um cliente que mande o cookie à mão. A
   Fase 80 prova, num teste de host, que o cookie mandado a uma rota da API do app que pede autorização recebe 401, e que o
   esquema do app continua sendo o JWT. E prova o caminho contrário: a política do painel aceita o esquema do cookie de forma
   explícita, sem depender do esquema padrão do app.
7. **O cookie leva as claims do usuário, e a política do painel decide cada requisição.** Com o `IFlowAccessFilter`
   registrado, o filtro continua decidindo sozinho e vê o usuário do cookie no `HttpContext.User` (ADR-0015).
8. **Com a troca ligada, a casca do painel responde sem credencial:** o `index.html`, os arquivos estáticos e a rota de troca.
   Sem isso, a tela de colar o token não carrega. A casca não tem dado nenhum, e as rotas de dados, o stream e as rotas que
   escrevem continuam exigindo a política. O efeito é que quem acessa `/flow` vê que o painel existe, o que o 404 de hoje
   esconde em produção. O dono confirmou a opção 3 sabendo disso, numa pergunta direta à Planejadora.
9. **O README diz o requisito do Data Protection:** um app com várias instâncias precisa compartilhar as chaves, senão o
   cookie de uma instância recebe 401 na outra.

**Em qualquer caso, a Fase 80 conserta a frase do README** que manda usar o `.RequireAuthorization("YourPolicy")` fora de
`Development`. Num app só de JWT, isso protege a API do painel, mas o navegador não o abre.

**A superfície, para a Fase 80 confirmar ao codar.** O desenho preferido liga a troca no registro da autenticação, para ela
ser explícita e o esquema ter um nome que a política do usuário cita:

- um método de extensão sobre o `AuthenticationBuilder` do ASP.NET Core, no pacote do painel, que registra o esquema do
  cookie com as condições acima;
- uma classe de opções com a duração máxima;
- uma constante pública com o nome do esquema, para a política do painel o aceitar de forma explícita (condição 6).

São cerca de oito linhas no `PublicAPI.Unshipped.txt` do `NetApiFlow.Dashboard`, e nenhuma no núcleo. A rota de troca é
contrato novo da API REST do painel. Os nomes finais passam pelo crivo de nome da 78.0, e a folha da API do `contratos.md` os
registra. Os consumidores afetados são o painel (a tela de colar o token), o README e a demo estática, que não liga a troca
e não muda de comportamento.

| Opção | Resultado |
|---|---|
| 1. Token guardado no navegador | Descartada: ao alcance de script, e o plano proíbe |
| 2. Token na URL | Descartada: vai para log, histórico e `Referer`, e o plano proíbe |
| **3. Cookie curto, trocado pelo bearer** | **Escolhida pelo dono** |
| 4. Só documentar o proxy | Entra no README, mas não resolve o app sem proxy |

## Consequências

Quem tem uma API só de JWT abre o painel colando o próprio token uma vez, por uma sessão que nunca dura mais que o token. O
pacote do painel passa a ter um esquema de autenticação próprio, e a Fase 80 o cobre com testes de CSRF, de expiração, de
troca de instância e de isolamento do cookie em relação à API do app.

Quem liga a troca expõe a casca do painel sem credencial. A casca não tem dado, mas revela que o painel existe.

Quem não liga a troca não percebe diferença nenhuma.
