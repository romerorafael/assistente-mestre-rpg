# 0015. Propostas geradas sob pedido, com saída em JSON

- Status: Aceita
- Data: 2026-12-12

## Contexto
A ADR 0012 manda toda mudança da IA virar proposta. Na fatia 5, a conversa de preparação produz ideias em texto livre, e o mestre precisa transformar as boas em elementos da história ou em texto da campanha sem copiar à mão. O modelo local é pequeno (4B), erra o formato com facilidade e já ocupa até 60% do contexto na conversa. Tirar propostas do próprio texto da conversa exigiria que ele escrevesse resposta e estrutura ao mesmo tempo.

## Opções consideradas
- Propostas no meio da resposta, com marcas no texto: uma chamada só / o modelo pequeno esquece as marcas e o texto fica poluído
- Propostas automáticas depois de cada resposta: o mestre não pede / dobra o tempo de toda mensagem e enche a lista de propostas que ninguém quis
- Propostas sob pedido, numa segunda chamada com saída em JSON pelo esquema do Ollama (`format`): estrutura garantida pelo Ollama / uma espera a mais quando o mestre pede

## Decisão
O mestre pede as propostas com um botão na conversa. A API faz uma segunda chamada, sem fluxo, com o esquema JSON no campo `format` do Ollama, a partir das últimas mensagens da conversa e dos nomes dos elementos que já existem. Cada proposta é de um destes tipos: novo elemento da história (sempre planejado, regra 8) ou acréscimo ao fim da ambientação ou da história troncal. A IA não altera nem apaga elementos ou texto que já existem, e nunca toca nas anotações (regra 9).

A API confere cada item: tipo conhecido, texto dentro dos limites, nome que ainda não existe na campanha. O que não passa é descartado. O mestre aprova (podendo editar antes) ou recusa cada proposta; aprovar aplica a mudança numa transação, e a recusada fica registrada.

## Consequências
Acrescentar ao fim não apaga o que o mestre escreveu e não conflita com edições dele; em troca, o texto da campanha pode crescer com partes repetidas, e reorganizar continua sendo trabalho do mestre. O esquema garante o formato, não a qualidade: a IA ainda pode propor algo incoerente, e por isso nada entra sem aprovação. Alterar elementos existentes e propostas sobre fichas ficam para fatias futuras (7 e 8), com nova ADR se mudarem esta.
