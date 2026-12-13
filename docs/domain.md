# Domínio

## Entidades

| Entidade | Atributos essenciais | Relacionamentos |
|---|---|---|
| Mestre | conta, e-mail | possui livros, campanhas e regras da casa |
| Livro | título, sistema, edição, idioma, situação do processamento | tem trechos; usado em campanhas |
| Trecho | texto, página | pertence a um livro |
| Regra da casa | texto | vale para a biblioteca ou só uma campanha |
| Campanha | nome, sistema/edição, ambientação, história troncal, anotações do mestre | usa livros; tem jogadores, personagens, elementos, sessões e conversas |
| Jogador | nome ou apelido | tem personagens |
| Personagem | campos básicos, ficha atual em texto, história (o arquivo enviado só serve para extrair o texto e não é guardado) | pertence a um jogador e a uma campanha |
| Elemento da história | tipo (NPC, criatura, local, facção, trama etc.), descrição, situação (planejado ou ocorrido) | pertence a uma campanha |
| Sessão | data, preparação, presentes, resumo, situação | pertence a uma campanha |
| Conversa | modo (Preparação ou Mesa), mensagens, fontes citadas | pertence a uma campanha |
| Proposta | mudança, situação (pendente, aprovada, recusada) | altera a campanha após aprovação |

## Regras de negócio

1. Cada mestre vê somente os próprios dados.
2. A campanha consulta somente os livros escolhidos para ela.
3. Misturar edições gera alerta, sem bloquear.
4. A IA nunca altera a campanha: cria propostas que o mestre aprova, edita ou recusa.
5. Toda afirmação sobre regra cita livro e página; sem fonte, o assistente avisa.
6. A resposta separa livro, campanha e sugestão.
7. Em regras, a regra da casa prevalece e a divergência é mostrada. Em história, prevalece o que foi jogado, depois o preparado.
8. Preparação não usada não é fato.
9. O assistente lê as anotações do mestre, mas nunca as altera (a leitura é suposição).
10. O texto extraído de uma ficha só vale depois da revisão do mestre. Propostas aprovadas alteram a ficha no sistema, não o arquivo. Novo envio substitui a ficha, com aviso.
11. Só a ficha atual é mantida.
12. Excluir um livro em uso gera aviso; as respostas antigas mantêm a citação, sem o texto do livro.

## Glossário

| Termo | Significado |
|---|---|
| Campanha | Conjunto inteiro: livros, jogadores e história |
| Sessão | Um dia de jogo |
| Preparação | Modo de conversa longa; também o material planejado |
| Mesa | Modo de respostas curtas durante o jogo |
| História troncal | Linha principal da campanha |
| Regra da casa | Regra ou interpretação do mestre |
| Proposta | Mudança sugerida, aguardando decisão |

O glossário cobre só termos do sistema. Termos de cada RPG (por exemplo, o nome de um poder ou de um lugar sagrado) vêm dos livros e da campanha, nunca do código.
