# Avaliação do autor com o material real (fatias 5 a 8)

Roteiro único que substitui os quatro roteiros pendentes ([fatia 5](fatia-5.md), [6](fatia-6.md), [7](fatia-7.md) e [8](fatia-8.md)). Ele segue um ciclo da campanha real: encerrar a última sessão, preparar a próxima, simular a Mesa e consultar os livros. Os quatro documentos continuam com o detalhe de cada fatia.

**Regra de registro:** anote só números e observações. Não copie trechos de livros, de fichas nem da campanha para cá, para o diário ou para a conversa com o Claude. Este arquivo é versionado: preencha a cópia local ([avaliacao-local.md](#como-registrar)) e traga ao diário só o resumo.

## Antes de começar

1. Docker, API e front-end no ar; os modelos do Ollama carregados (uma pergunta qualquer na Consulta já basta).
2. Feche o que não for usar e anote o que ficou aberto (navegador com quantas abas, IDE). Os tempos dependem disso.
3. Tempo previsto: de 2 a 3 horas. Dá para parar entre as partes.

## Parte 1: encerrar a última sessão jogada (fatia 7)

1. Escolha uma sessão já jogada, escreva o resumo e encerre. Confira os lembretes da Mesa na página.
2. "Gerar propostas": anote o tempo.
3. Para cada proposta: certa, elemento errado, fato inventado. Anote também o que faltou propor.
4. Aprove as certas e confira na campanha a situação e o fim da descrição de cada elemento.
5. Gere de novo e veja se alguma aprovada volta.
6. Crie a ficha de um PNJ ou criatura importante e confira que nada dela aparece nas propostas.

## Parte 2: preparar a próxima sessão (fatias 5 e 7)

1. **Continuidade:** numa conversa nova, peça ideias para a próxima sessão. Ela parte do que foi jogado?
2. **Caso b:** peça desafios e criaturas do reino espiritual do livro conforme o ponto da história e o grupo. Ela usa o que foi aprovado e os personagens?
3. Em cada resposta: os tópicos de "Dos livros" têm número, e a página aberta confirma o fato? O termo do livro aparece e é explicado?
4. Gere propostas da conversa: quantas vieram, quantas foram aprovadas sem edição, com edição e recusadas, e por quê.
5. **Caso a** (numa campanha vazia, com os livros do sistema): peça a ambientação de uma cidade e ano reais, com os lugares de poder do livro e uma história troncal. Confira as três partes, as páginas e os fatos da cidade.

## Parte 3: Mesa (fatias 6 e 7)

1. Crie a próxima sessão com um plano de 2 ou 3 frases e todos presentes. "Abrir a mesa": anote o tempo.
2. **Continuidade:** as opções partem do que foi jogado na sessão anterior?
3. **Caso c:** conte que o grupo foi a um lugar diferente do plano e peça opções. Elas cabem no lugar novo, usam os presentes e aproveitam o plano (PNJ, objeto, segredo)? Detalhe uma: dá para usar sem reescrever?
4. **Caso d:** tire um personagem importante da sessão e peça uma missão paralela. O ausente fica de fora? A missão estraga o que foi planejado para ele?
5. Anote o que a IA inventou que contradiz a campanha.

## Parte 4: arquivos difíceis e consulta (fatia 8)

1. **Fichas:** para cada formato que os jogadores usam (DOCX, PDF com e sem formulário), "Ler a ficha de um arquivo". O que se perdeu ou ficou fora de ordem, e quanto você corrigiu à mão?
2. **Livro escaneado sem camada de texto**, se houver: envie e anote o tempo, as páginas lidas e o aviso.
3. **Conferência do OCR:** abra 5 páginas lidas por OCR (texto corrido, tabela, ficha de criatura, página com ilustração) e compare com o PDF. Anote os erros que mudariam uma regra: números, nomes, linhas de tabela.
4. **Consulta:** 3 perguntas com resposta em páginas do OCR. O aviso "Página lida por OCR" aparece? A resposta herdou erro do OCR?
5. **Livro antigo** com páginas sem texto: "Ler por OCR" e confira.

## Como registrar

Copie a tabela abaixo para `docs/avaliacao-local.md` (fora do Git, pelo `.gitignore`) e preencha lá.

| Item | Número ou sim/não | Observação (sem trechos) |
|---|---|---|
| Máquina: programas abertos | | |
| 1.2 Tempo das propostas do resumo | | |
| 1.3 Propostas: certas / elemento errado / inventadas | | |
| 1.3 O que faltou propor | | |
| 1.5 Aprovada voltou? | | |
| 1.6 Ficha vazou nas propostas? | | |
| 2.1 Preparação parte do jogado? | | |
| 2.2 Caso b usa aprovados e grupo? | | |
| 2.3 Citações conferidas: certas / total | | |
| 2.4 Propostas: sem edição / com edição / recusadas | | |
| 2.5 Caso a: três partes, páginas, fatos da cidade | | |
| 2: Tempos (primeira palavra / resposta / propostas) | | |
| 3.1 Tempo de "Abrir a mesa" | | |
| 3.2 Mesa parte do jogado? | | |
| 3.3 Caso c: cabe no lugar / usa presentes / usa plano | | |
| 3.3 Detalhe usável sem reescrever? | | |
| 3.4 Caso d: ausente fora / plano preservado | | |
| 3: Tempos (opções / detalhe); opções usadas / descartadas | | |
| 3.5 Contradições com a campanha | | |
| 4.1 Fichas: formato, perdas, correção manual | | |
| 4.2 Escaneado: tempo, páginas, aviso | | |
| 4.3 OCR: erros que mudam regra, por tipo de página | | |
| 4.4 Aviso de OCR na fonte / erro herdado | | |
| Impressão geral: usaria numa sessão de verdade? O que mais atrapalhou? | | |

## O que cada resultado decide

| Se a avaliação mostrar | Próximo passo (já registrado nas fatias) |
|---|---|
| O grupo pesa pouco nas respostas (2.2, 3.3) | Personagens com mais que o nome no contexto |
| O plano pesa pouco no caso c (3.3) | Reforçar a instrução ou destacar os elementos do plano |
| Propostas com elemento errado (1.3) | Exigir que "ocorreu" apareça no resumo, ou mostrar o trecho do resumo que justifica |
| Aprovadas voltando (1.5) ou recusadas voltando (2.4) | Mandar à IA as já aprovadas/recusadas |
| Citações erradas ou regras da casa ignoradas | Numerar as regras da casa como [R1]; revisar "Dos livros" |
| Tempos acima de 15 s para começar | Carregar os modelos antes do jogo; rever o tamanho do contexto |
| Páginas importantes sem texto (4.2, 4.3) | PDFium antes do OCR, com nova ADR |
| Erros do OCR em tabelas (4.3) | Comparar com o Tesseract |
| Fichas muito bagunçadas (4.1) | Rever a extração antes de pensar em IA na ficha (decisões 8 e 9) |
| O modelo fraco para cocriar, no geral | Risco 1 do discovery: reavaliar o modelo (fatia 0), sem sair do custo zero |
