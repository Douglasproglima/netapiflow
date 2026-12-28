# Fase 84: o painel (D-430, quarta fase da `0.9.0`)

**Estado (28/12/2026):** rascunho parcial, à espera da leitura da auditoria. Tem só as duas tarefas que não dependem de uma resposta do dono.
Começa depois da Fase 82.

| Tarefa | Item | O que faz | Classe (D-142) |
|---|---|---|---|
| 84.0 | 98 | Os botões de limpar as traces e de marcar um deploy | Mecânica, com um ponto de parada |
| 84.1 | 100 | A demo mostra uma requisição que falhou | Mecânica. É sempre a última da fase |

O que este plano diz do código vem de leitura do `develop` em `eaf35b6`, sem rodar.

## Tarefa 84.0: os dois botões (item 98)

As rotas existem desde a `0.1.0`: `DELETE /flow/api/traces` e `POST /flow/api/deploys`. O `ApiService` do painel já tem as duas chamadas, e nenhuma
tela as usa. Os dois botões ficam no **Histórico**, que é onde as traces e os marcos aparecem.

### Quem vê os botões

- **Só quem pode escrever.** Os dois aparecem quando o `GET /config` responde `writeAllowed: true`.
- **Na dúvida, somem.** O painel tem uma configuração de reserva para quando o `GET /config` falha, e ela diz `writeAllowed: true`. Com botão na
  tela, isso passa a oferecer o que talvez não possa. A reserva passa a dizer `false`, e um campo ausente vale o mesmo.
- **Na demo, não aparecem.** Não há servidor para apagar nada.
- **Esconder não é a proteção.** Quem protege é o servidor, com o 403 de hoje. Se a permissão mudar com a tela aberta, o clique mostra a recusa.

### Limpar as traces

1. O botão abre uma confirmação. Nada é apagado antes dela.
2. **O texto diz o tamanho do estrago:** apaga todas as traces, para todo mundo que usa este painel, também as do banco, e não dá para desfazer.
3. **Diz que os filtros não valem.** O Histórico tem filtros, e quem filtrou uma rota pode achar que vai apagar só ela.
4. **Diz que os marcos de deploy ficam.** A rota não os apaga.
5. O foco começa em "Cancelar". O Esc e o clique fora cancelam.
6. Durante o pedido, o botão de confirmar fica desabilitado. Dois cliques não geram dois pedidos.
7. Depois, a lista fica vazia e volta para a primeira página, e o resultado é anunciado para leitor de tela.

**A medir e relatar:** o que acontece com uma requisição em andamento durante a limpeza. A rota também esvazia as traces em memória. Pela leitura,
essa requisição some do painel e não é gravada. Se for assim, a confirmação diz.

**Fora:** apagar só o que está filtrado, e avisar as outras abas abertas. Elas mostram a lista antiga até recarregar.

### Marcar um deploy

1. O botão abre um diálogo com um campo, o nome do deploy, como `v1.4.2`. Vazio ou só com espaços, não envia.
2. **O texto diz que a hora é a de agora, a do servidor.** Não dá para marcar um deploy antigo.
3. **Diz que o marco não se edita nem se apaga,** como hoje.
4. O Enter envia. Dois envios seguidos não criam dois marcos.
5. Depois, uma mensagem confirma o nome e a hora, porque **o marco nem sempre aparece na tela.** O Histórico só mostra marcos quando a lista tem
   traces e está ordenada pela data. Quando ele puder aparecer, a lista se atualiza.

### Os erros, nos dois diálogos

O diálogo fica aberto e mostra a mensagem, sem perder o que foi digitado:

- **403:** este usuário só pode ler;
- **503 das tabelas que faltam:** a frase que o painel já tem;
- **sessão vencida:** o caminho de hoje da troca do token;
- **outro erro ou sem rede:** não foi possível, e nada garante que a ação não aconteceu, então a lista se atualiza.
