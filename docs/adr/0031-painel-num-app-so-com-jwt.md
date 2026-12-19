# ADR-0031: como o painel abre no navegador num app que só tem JWT

## Status
Proposto (19/12/2026), para o dono escolher a opção e aceitar.

## Discussion
Criada no aceite, como manda o `planning.md`.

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

## Recomendação da Planejadora

**A opção 3,** com estas condições:

- A troca é desligada por padrão. Quem não ligar fica com o comportamento de hoje.
- O cookie vale só para o caminho do painel e dura pouco, por exemplo 30 minutos, sem renovação automática. O valor exato sai
  da Fase 80.
- A rota de troca só aceita `POST`, passa pelo `RequestOriginGuard` e devolve o cookie só se o `JwtBearer` do app aceitar o
  token e a política do painel admitir o usuário.
- O cookie leva as claims do usuário, e a política do painel continua decidindo cada requisição. Com o `IFlowAccessFilter`
  registrado, o filtro continua decidindo sozinho e vê o usuário do cookie no `HttpContext.User` (ADR-0015).
- O token colado nunca é guardado: ele vive só na memória da página até o `POST`.
- O README diz o requisito do Data Protection para várias instâncias.

É a única opção que abre o painel no navegador de um app só de JWT sem deixar o token ao alcance de script nem em log. As
opções 1 e 2 caem na proibição do plano. A 4 é o caminho de quem já tem proxy e entra no README junto, mas não entrega o item.

**Se o dono preferir não ter sessão no painel,** a alternativa é a opção 4. Nesse caso, o item 23 fecha como documentado, sem
código.

**Em qualquer escolha,** a frase do README que manda usar o `.RequireAuthorization("YourPolicy")` fora de `Development` passa a
dizer que, num app só de JWT, isso protege a API do painel mas não deixa o navegador abri-lo. A Fase 80 não deixa a frase
como está.

## Decisão

Espera o dono. Depois da escolha, esta seção diz a opção e as linhas do `PublicAPI` previstas, e a Fase 80 recebe o desenho.

## Consequências

Com a opção 3, quem tem uma API só de JWT abre o painel colando o próprio token uma vez por sessão curta. O pacote do painel
passa a ter um esquema de autenticação próprio, que precisa de testes de CSRF, de expiração e de troca de instância.

Com a opção 4, o pacote não muda, e quem não tem proxy continua sem abrir o painel no navegador fora de `Development`.
