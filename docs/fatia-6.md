# Fatia 6: Mesa

Situação: **implementada e testada em 2026-12-12; as etapas 1 e 2 foram commitadas no mesmo dia**. O autor aprovou as oito decisões do plano. Falta a avaliação do autor com a campanha real (roteiro no fim). O passo a passo de quem fez o quê está em [diario.md](diario.md).

## Entregue

Três etapas, na ordem do plano.

### 1. Sessões

- Tabelas `sessoes` e `presencas_nas_sessoes` (migration `Sessoes`): data, plano da sessão em texto livre (até 1.500 caracteres) e personagens presentes (decisões 2 e 3). Quem falta são os outros personagens da campanha. Versão pelo `xmin`; até 300 sessões por campanha e 50 personagens por sessão.
- Rotas em `/api/campanhas/{id}/sessoes`, sempre dentro da campanha do mestre. Personagem de outra campanha é recusado com 400. A troca das presenças vai no mesmo `SaveChanges` que a sessão.
- Seção "Sessões" na página da campanha, da mais recente para a mais antiga, com quem está e quem falta, o plano, edição no lugar e o botão "Abrir a Mesa". A data de hoje usa o fuso do navegador.

### 2. Mesa

- [ADR 0016](adr/0016-mesa-opcoes-sem-busca.md): opções em JSON, sem fluxo; detalhe em fluxo; sem busca nos livros; "Abrir a mesa" com `keep_alive` longo; a Mesa nunca altera a campanha.
- A conversa da Mesa usa as tabelas da preparação, com as colunas `modo` e `sessao_id` (migration `Mesa`, decisão 4). Há uma por sessão, criada no primeiro pedido, e ela some junto com a sessão. As mensagens ganharam `opcoes` (`jsonb`) e o par `detalhe_de` e `opcao_detalhada`, que liga cada detalhe à opção de onde veio. As rotas da preparação filtram pelo modo.
- **Pedido** (`POST .../mesa/pedidos`, decisão 5): a IA responde com 2 ou 3 opções (título e resumo), presas pelo esquema JSON no campo `format` do Ollama. A API descarta títulos repetidos e textos curtos ou longos demais. Sem nenhuma opção válida, devolve 502 e não guarda nada, para a Mesa não ficar com um pedido sem saída.
- **Detalhe** (`POST .../mesa/opcoes/{id}/{indice}/detalhe`): em fluxo (SSE), guardado como completo, interrompido ou falho, como na preparação.
- **Abrir a mesa** (`POST .../mesa/aquecer`, decisão 7): carrega o modelo de texto com o mesmo `num_ctx` dos pedidos e o mantém na memória por 2 h. Cada pedido e cada detalhe renovam esse prazo.
- **Contexto próprio e enxuto** (decisão 8, `MesaOpcoes`): instrução da Mesa; regras da casa; nome e sistema da campanha; o fim da ambientação (600 caracteres) e da história troncal (1.000); os elementos mais recentes (1.500, até 140 por elemento); a sessão (data, presentes, ausentes e plano); e os últimos 6 passos da Mesa (2.500). Não entram trechos dos livros (decisão 6), anotações nem fichas. Tudo entra neutralizado, como dado.
- Tela em `/campanhas/:id/sessoes/:sessaoId/mesa` com:
  - data, presentes, ausentes e o plano recolhido;
  - o botão "Abrir a mesa";
  - os pedidos, com as opções como botões e o detalhe embaixo da opção escolhida;
  - "Parar" e os segundos de espera;
  - o link "Consulte nos livros" para dúvidas de regra, que precisam da página de origem.

### 3. Avaliação

Medição com a IA real, documentação e o roteiro para o autor. Nenhum ajuste de instrução foi feito: uma amostra só não justifica mudar o texto, e a avaliação do autor vem primeiro.

## Testes

| Conjunto | Quantidade | Novos nesta fatia |
|---|---|---|
| Unitários .NET | 114 | 14 (montagem do contexto da Mesa e leitura das opções) |
| Integração .NET (Testcontainers + PostgreSQL com pgvector + IA falsa) | 175 | 35 (sessões 16, Mesa 19) |
| Angular (Vitest) | 182 | 23 (sessões 12, Mesa 11) |

- **Isolamento:** sessão de outro mestre e sessão de outra campanha respondem 404, sem chamar a IA. Opções de outra sessão também não servem para o detalhe.
- **Testes de mutação:** tirei, um de cada vez, o filtro por campanha ao alterar a sessão, a conferência do mestre ao listar sessões, o filtro de modo na preparação, o filtro da conversa no detalhe e a conferência do mestre na Mesa. Cada um derrubou um teste.
- **Front:** nomes e textos da IA aparecem como texto, nunca como HTML. Um pedido recusado mantém o que foi digitado, e um erro no meio do detalhe mostra o que chegou, marcado.

## Medição com a IA real (2026-12-12)

qwen3.5:4b, contexto de 6.144, tudo no notebook. Usei a conta descartável da fatia 5, com campanha, personagens, PNJ e plano fictícios.

| Passo | Tempo |
|---|---|
| "Abrir a mesa" com o modelo fora da memória | 12,8 s |
| Opções, com o modelo carregado | 4,0 e 5,2 s |
| Detalhe: primeira palavra | 0,9 e 1,0 s |
| Detalhe completo | 5,7 e 6,3 s |

O prompt teve de 665 a 1.156 tokens, e a resposta até 269. **A meta de 15 s para as opções foi cumprida com folga.** O ganho em relação à preparação, onde a primeira palavra levava de 14 a 25 s, vem de não buscar nos livros (sem trocar de modelo) e do contexto menor.

- **c. O grupo vai ao shopping em vez da igreja do plano.** Vieram 3 opções, com os personagens presentes e as criaturas da campanha. **Nenhuma aproveitou o PNJ e a chave do plano**, que poderiam ser levados para o novo lugar. O detalhe criou um PNJ novo e uma cena coerente.
- **d. O jogador do personagem que abria a cena faltou.** Vieram 2 opções, só com a personagem presente. A IA continuou do que já tinha acontecido no shopping, pelo histórico da Mesa. O detalhe deixou o ausente de fora, mas inventou um PNJ e um fato novo sobre a trama.

## Problemas encontrados e corrigidos

1. **Legenda das presenças** com outro estilo no formulário de nova sessão: a regra de CSS só valia dentro do cartão.
2. **Personagem recém-criado** não aparecia marcado na nova sessão: a lista passou a ser lida de novo ao abrir o formulário.
3. **Data em UTC:** `toISOString()` daria amanhã às 21h no Brasil. A data passou a usar o fuso do navegador, com teste.
4. **Testes** que dependiam de um auxiliar ainda inexistente (`ConsultarAsync`) e de esperas assíncronas que o `whenStable` não cobre.

## Riscos e limites aceitos

- **A IA inventa:** os detalhes criam PNJs e fatos novos que não estão na campanha. Na improvisação isso ajuda, mas pode contradizer o que já foi jogado. Nada entra na campanha (a Mesa não gera propostas), e o mestre decide o que usar.
- **O plano pesa pouco quando o grupo foge dele** (caso c). A instrução pede para aproveitar o plano, mas o modelo de 4B preferiu as criaturas.
- **Sem livros na Mesa:** uma opção pode contrariar uma regra do sistema. A tela manda as dúvidas de regra para a Consulta.
- **Primeiro pedido sem "Abrir a mesa":** soma os cerca de 13 s de carregamento. Com outros programas pesados abertos, o modelo pode sair da memória antes das 2 h.
- **Limites conferidos sem trava**, como nas fatias anteriores: dois pedidos simultâneos podem passar um limite.
- **Digitar no campo de data** não foi conferido no navegador embutido, que não aceita digitação automática nesse campo. Conferi a troca por script.

## Avaliação do autor com a campanha real (pendente)

A medição acima usou só material fictício. Roteiro para o autor repetir na própria conta, registrando no diário só números e observações, sem trechos de livros:

1. Numa campanha com elementos e personagens, criar uma sessão com um plano de duas ou três frases e todos presentes.
2. Abrir a Mesa e clicar em "Abrir a mesa". Anotar o tempo.
3. **Caso c:** contar que o grupo foi a um lugar diferente do plano e pedir opções. Conferir se as opções cabem no lugar novo, se usam os personagens presentes e se aproveitam o que o plano tinha (PNJ, objeto, segredo). Detalhar uma e ver se dá para usar na mesa sem reescrever.
4. **Caso d:** editar a sessão para tirar um personagem importante, voltar à Mesa e pedir uma missão paralela. Conferir se o ausente fica de fora e se a missão não estraga o que foi planejado para ele.
5. Anotar os tempos das opções e dos detalhes, quantas opções foram usadas, quantas foram descartadas e por quê, e o que a IA inventou que contradiz a campanha.

## Pendente

- A avaliação do autor acima.
- Se o caso c do autor confirmar que o plano pesa pouco: reforçar na instrução "leve ao lugar novo o que o plano preparou" ou mostrar os elementos do plano em destaque.
- Resumo da sessão, encerramento e propostas a partir da Mesa (fatia 7); fichas (fatia 8).
- Pendências anteriores que continuam abertas: personagens com mais que o nome no contexto e numeração das regras da casa como [R1].
- Contas descartáveis no banco local: `propostas-teste@exemplo.com` ganhou a sessão de 19/12/2026, o PNJ "Padre Anselmo" e duas rodadas de Mesa na campanha "Avaliação dos casos a e b". O convite para `sessoes-teste@exemplo.com` não foi usado e expira em 19 de dezembro.
