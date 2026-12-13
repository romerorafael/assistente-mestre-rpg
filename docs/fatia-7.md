# Fatia 7: encerramento

Situação: **implementada e testada entre 2026-12-12 e 2026-12-13**. As três etapas foram commitadas e enviadas em 2026-12-13, com o CI aprovado. O autor aprovou as nove decisões do plano. Falta a avaliação do autor com a campanha real (roteiro no fim). O passo a passo de quem fez o quê está em [diario.md](diario.md).

## Entregue

Três etapas, na ordem do plano.

### 1. Resumo da sessão e ficha (sem IA)

- **Resumo da sessão** (decisões 1 e 2): coluna `sessoes.resumo`, até 4.000 caracteres, gravada em rota própria (`PUT .../sessoes/{id}/resumo`) com a versão (`xmin`). Com resumo, a sessão está encerrada; com o resumo apagado, ela é reaberta. Não há coluna de situação, que poderia discordar do resumo.
- **Página "Encerrar a sessão"** (`/campanhas/:id/sessoes/:sessaoId/encerramento`, decisão 3): mostra quem esteve e quem faltou, o plano e, recolhidos, os pedidos feitos na Mesa com os títulos das opções detalhadas. A Mesa aparece só como lembrete, não como fato.
- **Na campanha:**
  - o selo "Encerrada" e o resumo no lugar do plano;
  - os botões "Encerrar" e "Ver o resumo";
  - "Abrir a Mesa" só nas sessões abertas;
  - um aviso quando há sessões passadas sem resumo (risco 6 do discovery).
- **Ficha de PNJ e criatura** (decisões 7 e 8): coluna `elementos_da_historia.ficha`, em texto livre e até 10.000 caracteres, com rota própria. A lista de elementos diz só se há ficha, e a ficha vem quando o mestre a abre. Mudar para um tipo sem ficha, com a ficha preenchida, é recusado (400) em vez de apagá-la. A IA não lê nem altera a ficha.

### 2. Propostas a partir do resumo

- [ADR 0017](adr/0017-propostas-do-encerramento.md): três tipos novos de proposta, só no encerramento:
  - novo elemento já ocorrido;
  - marcar como ocorrido;
  - acréscimo no fim da descrição de um elemento.

  O acréscimo à história troncal continua. Nada é apagado nem reescrito, e a ADR 0015 continua valendo para a preparação.
- **Pedido** (`POST .../sessoes/{id}/propostas`, decisões 5 e 6): só para a sessão encerrada (sem resumo, 409). Uma chamada em JSON pelo `format` do Ollama gera até 8 propostas. O prompt leva:
  - o fim da história troncal (800 caracteres);
  - a lista numerada de elementos, com os citados no resumo primeiro (até 2.500 caracteres, sem ficha nem anotações);
  - quem esteve e quem faltou;
  - o plano e o resumo.

  Tudo vai como dado.
- **A IA aponta o elemento pelo número da lista** ([E1], [E2]…), e a API traduz. A API descarta:
  - número fora da lista;
  - "ocorreu" num elemento que já ocorreu;
  - acréscimo que passaria de 5.000 caracteres;
  - nome repetido e mudança já pendente;
  - mais de um acréscimo à história troncal no mesmo pedido.
- **Na aprovação, a API confere de novo.** Elemento excluído ou acréscimo que deixou de caber dão 409, e a proposta fica pendente.
- **Tela:**
  - na página de encerramento, "Gerar propostas", com os segundos de espera, as descartadas e os avisos;
  - a lista mostra só as propostas desta sessão, com o elemento afetado no rótulo ("Marcar como ocorrido: Padre Anselmo");
  - marcar como ocorrido não tem "Editar".
- A proposta guarda a sessão de origem (`sessao_id`). Se a sessão for excluída, a proposta fica, sem a sessão.

### 3. Resumo no contexto e avaliação

- **Só o resumo da última sessão encerrada entra no contexto** (decisão 9), pelo fim, que é onde o grupo parou:
  - na Preparação, até 1.200 caracteres;
  - na Mesa, até 600 caracteres, e só de uma sessão anterior à da noite, de data até a dela e da mesma campanha.

  O resumo vai num bloco próprio com a data. As instruções dizem que ele é fato, e o mestre é avisado quando ele é cortado.
- A medição com a IA real está abaixo, junto com a documentação e o roteiro para o autor. Nenhuma instrução foi ajustada: os erros vistos vêm de uma amostra pequena, e a avaliação do autor vem primeiro.

## Testes

| Conjunto | Quantidade | Novos nesta fatia |
|---|---|---|
| Unitários .NET | 140 | 26 (montagem e leitura das propostas do encerramento, resumo no contexto) |
| Integração .NET (Testcontainers + PostgreSQL com pgvector + IA falsa) | 207 | 32 (resumo 7, ficha 13, propostas do encerramento 10, resumo na Mesa e na Preparação 2) |
| Angular (Vitest) | 205 | 23 (encerramento, sessões, ficha e propostas) |

- **Isolamento:** sessão e elemento de outro mestre ou de outra campanha respondem 404, e o pedido de propostas não chama a IA. Na Mesa, o resumo de outra campanha, o da própria sessão e o de uma sessão futura não entram.
- **Testes de mutação:** tirei, um de cada vez, as travas abaixo. Cada uma derrubou ao menos um teste.
  - o filtro por campanha no resumo;
  - a trava da troca de tipo com ficha;
  - o filtro da sessão pela campanha nas propostas;
  - a regra de "ocorreu" só em elemento planejado;
  - o corte de data e o filtro de campanha na busca da última sessão.
- **Front:** texto da IA e nomes de elementos aparecem como texto, nunca como HTML.

## Medição com a IA real (2026-12-12 e 2026-12-13)

qwen3.5:4b, contexto de 6.144, tudo no notebook. Usei uma conta descartável nova e uma campanha fictícia com 7 elementos e dois personagens. O resumo contradiz o plano: o grupo foi ao shopping, não à igreja.

| Passo | Tempo | Tokens no prompt | Tokens na resposta |
|---|---|---|---|
| Propostas, com o modelo fora da memória | 17,1 s | 1.010 | 311 |
| Propostas, com o modelo carregado | 8,1 e 9,7 s | 1.024 (só a segunda medida) | até 333 |
| Preparação com resumo curto (cerca de 430 caracteres), resposta completa | 33,9 s | 1.002 | 578 |
| Preparação com resumo no teto (1.200 de 3.249 caracteres) | 22,6 s | 1.186 | 248 |
| Mesa, opções com o resumo | 8,7 e 7,7 s | 849 e 1.112 (a segunda já com o pedido anterior) | até 229 |

**A Mesa ficou mais lenta** que os 4 a 5 s da fatia 6, com o prompt e a resposta de tamanhos parecidos. Não investiguei; vale cronometrar de novo na avaliação do autor, depois de "Abrir a mesa".

**Custo do resumo:** 1.200 caracteres custam cerca de 290 tokens. O pior caso medido na fatia 5 (3.682 tokens, 60% do contexto) iria para perto de **3.970, cerca de 65%**. Não foi preciso decidir o contexto de 8.192.

Qualidade, com o modelo de 4B:

- **Propostas.**
  - Acertos: o guarda, que só existia no resumo, veio como novo elemento já ocorrido; o acréscimo no padre estava certo; e o segundo pedido não repetiu as pendentes.
  - Erros:
    - propôs marcar como ocorrida a igreja, com a justificativa de que ela não foi visitada;
    - inventou detalhes no texto do guarda;
    - não propôs marcar o padre nem o shopping como ocorridos;
    - repetiu um acréscimo já aprovado, mesmo depois de a descrição passar a ir com o começo e o fim.
- **Preparação e Mesa com o resumo.** As duas usaram o que foi jogado: Lia com a chave, o padre ferido, o guarda aliado e os corvos seguindo o grupo. A Preparação escreveu a parte "Dos livros" sem nenhum trecho, contra a instrução. O problema já existia, porque a campanha de teste não tem livros.

## Problemas encontrados e corrigidos

1. **Descrição cortada só no começo.** Na lista do encerramento, a descrição ia com os primeiros 160 caracteres, e os acréscimos aprovados ficam no fim. Passou a ir com o começo e o fim, mas o modelo repetiu o acréscimo assim mesmo (ver riscos).
2. **Testes gerados por script** com um `describe` no lugar errado e quebras de linha dentro de textos; o compilador pegou os dois.
3. **Docker Desktop parado no meio da etapa 2:** reiniciado, e o banco voltou saudável.

## Riscos e limites aceitos

- **A IA erra o sentido das propostas.** Ela pode marcar como ocorrido o que não aconteceu ou inventar detalhes. A API confere o formato e o elemento, não o sentido; a justificativa aparece para o mestre, e nada muda sem a aprovação dele.
- **Acréscimo repetido:** a API não reconhece um texto parecido com outro já aprovado. O mestre recusa.
- **Só a última sessão entra no contexto.** O que foi jogado antes dela só chega à IA pelos elementos e pela história troncal, por isso aprovar as propostas importa.
- **A IA não lê a ficha** (decisão 8). Uma proposta pode contradizer o que está nela.
- **Limites conferidos sem trava**, como nas fatias anteriores: dois pedidos simultâneos podem passar o limite de pendentes.

## Avaliação do autor com a campanha real (pendente)

A medição acima usou só material fictício. Roteiro para o autor repetir na própria conta, registrando no diário só números e observações, sem trechos de livros:

1. Escolher uma sessão já jogada da campanha real, escrever o resumo e encerrar. Conferir os lembretes da Mesa na página.
2. Clicar em "Gerar propostas" e anotar o tempo.
3. Conferir cada proposta e anotar:
   - quantas estão certas;
   - quantas apontam o elemento errado;
   - quantas inventam fatos;
   - o que faltou propor.
4. Aprovar as certas e conferir os elementos na campanha: situação e fim da descrição.
5. Pedir de novo e ver se alguma aprovada volta.
6. Numa conversa de preparação, pedir ideias para a próxima sessão e ver se a resposta parte do que foi jogado. Na Mesa da sessão seguinte, pedir opções e conferir o mesmo.
7. Criar a ficha de um PNJ ou criatura importante e conferir que nada da ficha aparece nas propostas.

## Pendente

- A avaliação do autor acima e as das fatias 5 e 6.
- Se a avaliação confirmar os erros de sentido: reforçar na instrução que "ocorreu" exige que o elemento apareça no resumo, ou mostrar ao lado de cada proposta o trecho do resumo que a justifica.
- Se o acréscimo repetido incomodar: mandar à IA os acréscimos aprovados nesta sessão, ou comparar o texto novo com o fim da descrição.
- Fichas lidas e atualizadas pela IA: fora da fatia 8 (decisão 8 da fatia 8), a decidir depois das avaliações.
- Pendências anteriores que continuam abertas: personagens com mais que o nome no contexto, numeração das regras da casa como [R1] e a parte "Dos livros" sem trechos.
- Dados descartáveis no banco local: a conta `encerramento-teste@exemplo.com`, com a campanha "Encerramento (teste)", duas sessões (11/12 encerrada e 18/12 aberta), duas conversas de medição e as propostas. Na conta `propostas-teste@exemplo.com`, os dados da etapa 1 descritos no diário.
