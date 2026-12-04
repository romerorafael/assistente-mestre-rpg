# Fatia 0: teste da IA local

Situação: **encerrada em 2026-12-04**. Data dos primeiros testes: 2026-12-03. Ollama 0.40.20, contexto de 4.096 tokens, sem raciocínio estendido. Trechos inventados, poucas repetições e avaliação feita pelo Claude.

## Resultados

Instruções separadas por tipo de pergunta, com fatos antes da conclusão (2 tentativas nas consultas). Uma frase sobre imunidade favorece o exemplo usado.

| Teste | qwen3.5:4b | qwen3:8b |
|---|---|---|
| Consulta curta | Certa, 13 a 15 s | Certa, 16 a 20 s |
| Texto longo (cerca de 2.000 tokens) | Conclusão errada, 11 a 16 s | Certa, 31 a 44 s |
| Sem resposta no texto | Certa, 3 s | Certa, 1 s |
| Mesa | 13 s, com falhas | 15 s, mais coerente, com omissão |
| Modelo na placa de vídeo | 50% | 39% |
| Menor RAM livre observada | 2,0 GB ao final (programas abertos, bateria anterior) | 1,6 GB (programas fechados) |

As condições de memória diferem, então não são diretamente comparáveis. `qwen3.5:2b` e `gemma3:4b` foram piores nas consultas, testados só com instruções anteriores. O raciocínio estendido no `qwen3.5:4b` acertou a consulta curta, mas levou 135 s.

## Escolha provisória

- Padrão: `qwen3.5:4b` (decisão do usuário após o teste com livros reais).
- Opcional: `qwen3:8b`, só com os programas fechados.
- O modelo é configuração, não código. A escolha final depende do teste com Docker.

## Aprendizados para o projeto

1. Em regras, exibir livro, página e texto direto do banco; a conclusão da IA é interpretação.
2. Enviar poucos trechos por pergunta.
3. Usar instruções separadas para regra, preparação e mesa.
4. Carregar o modelo antes do jogo.

## Pendente

- Livro real: extração do texto e perguntas.
- Busca por significado: modelo e qualidade.
- Memória com Docker e banco ligados.

## Livros reais (verificação inicial, 2026-12-03)

Lidos localmente com o `pdftotext` que já vem com o Git; nenhum texto é versionado.

| Livro | Páginas | Palavras extraídas | Tipo |
|---|---|---|---|
| Livro do jogador | 247 | 173.957 | Com texto |
| Suplemento A | 169 | 102.519 | Com texto |
| Suplemento B | 148 | 91.950 | Com texto |
| Livro básico | 313 | 0 | Escaneado, exige OCR |

- O livro básico é escaneado: pela regra do discovery, sua leitura sobe para a fatia 2.
- Há erros de acentuação em títulos extraídos (por exemplo, "œ" no lugar de "ú").
- Os três PDFs com texto parecem ter proteção interna, mas abriram sem senha. Conferir como a biblioteca .NET lida com isso.
- A edição dos outros três livros não foi confirmada.
- Falta avaliar colunas, tabelas e a qualidade do texto.

### OCR do livro básico (teste inicial)

Confirmado que o PDF só tem imagens (313 JPEGs, nenhuma fonte). O usuário copia texto dele no Edge ou Chrome, provavelmente por OCR do próprio navegador (hipótese).

OCR do Windows (`Windows.Media.Ocr`, pt-BR já instalado, sem download), com as páginas em cerca de 780 x 1094 pixels:

| Página (índice da imagem) | Palavras, tamanho original | Palavras, ampliada 2x | Palavras, ampliada 3x |
|---|---|---|---|
| 30 | 411 | 596 | 596 |
| 90 | 494 | 871 | 872 |
| 140 | 1.020 | 1.317 | 1.315 |
| 200 | 735 | 995 | 992 |

- Ampliar 2x antes do OCR melhora muito; 3x não traz ganho claro.
- Na amostra ampliada, o texto é legível, com erros pontuais (uma letra trocada num nome do cenário, "FIO" por "pelo").
- Palavras contadas não medem acerto. Faltam conferir números, ordem das duas colunas, tabelas e tempo.
- A página 141 impressa corresponde à imagem de índice 140; a correspondência precisa ser conferida no livro todo.
- Ressalva: essa API é do Windows, o que prende o OCR a esse sistema.

### Perguntas com os três livros que têm texto (2026-12-03)

2.266 trechos de até 220 palavras, 4 por pergunta, busca simples por palavras escolhidas manualmente. Uma execução por pergunta. Avaliação feita pelo Claude a partir dos trechos enviados. As páginas citadas são do PDF; a correspondência com a página impressa não foi conferida.

- **qwen3:8b:** interrompido na primeira pergunta. Com programas abertos, a RAM livre partiu de 3,8 GB e chegou a 0,22 GB.
- **qwen3.5:4b:** completou as seis, em 2 a 28 s, com 1,3 GB livres no pior momento e programas abertos.

| Pergunta | Resultado do qwen3.5:4b |
|---|---|
| Criaturas do reino espiritual | Parcial: citou fatos corretos, mas tratou as forças cósmicas do cenário como criaturas |
| Ritual que purifica | Falhou: copiou os trechos até o limite, sem concluir. O trecho remete ao livro básico, p. 159 |
| Poder que cega | Admitiu que os trechos não trazem; a busca só achou defeitos de visão |
| Barreira espiritual | **Errou:** misturou a barreira do reino espiritual com uma camada de fogo ao redor do Sol |
| Sem resposta (cavalo élfico) | Certa |
| Lugares de poder na cidade | Aproveitou os trechos, mas a trama é genérica; citações não conferidas uma a uma |

Conclusões:

1. A busca é o maior problema: os trechos muitas vezes não eram os certos, e o livro básico faz falta.
2. O trecho com fonte precisa aparecer sempre, pois a conclusão errada sobre a barreira espiritual trazia citações verdadeiras.
3. O formato "copiar fatos" precisa de limite de tamanho.
4. A extração perde acentos em títulos ("Transforma‹o", "Cu Aberto").
5. Com isso, o usuário trocou o padrão para o 4B, com o 8B opcional.

### Busca por significado com bge-m3 (2026-12-03)

Mesmos 2.266 trechos e as seis perguntas. A busca usou a própria pergunta, sem palavras escolhidas à mão, então os resultados não são diretamente comparáveis com os anteriores. As instruções também mudaram. Uma execução por pergunta.

- Geração dos vetores: 174 s, uma vez só (1.024 números por trecho).
- Memória: 645 MB, 100% na placa; RAM livre mínima de 3,2 GB na geração e 2,3 GB ao responder com o qwen3.5:4b.
- O modelo de resposta levou 6,8 s para carregar depois do de busca.

| Pergunta | Trechos da híbrida | Resposta do qwen3.5:4b (2 a 21 s) |
|---|---|---|
| Criaturas do reino espiritual | Relacionados | Parcial: cita perigos reais dos trechos, sem filtrar o que serve a iniciantes |
| Ritual que purifica | Relacionados; falta o livro básico | Parcial: diz que não há ritual específico nos trechos, mas errou o nome de um ritual (usou o título da seção) |
| Poder que cega | Uma manobra de combate | Exagerou: o trecho dá dificuldade +1 por sangue nos olhos, não cegueira, e não é um poder |
| Barreira espiritual | Certos, com um trecho sobre o Sol | Muito melhor: definição correta, mas ainda misturou o espírito do Sol na dificuldade e trocou o nome do livro na citação |
| Sem resposta | Irrelevantes, como esperado | Certa |
| Lugares de poder na cidade | Bons (tipos de lugar de poder) | Mais específica e útil, mas inventou uma estação de metrô na cidade |

Conclusões:

1. A busca por significado resolveu o pior erro (barreira espiritual) e melhorou a da cidade; a híbrida foi mais estável que as palavras nessas perguntas.
2. A similaridade não separa bem o "sem resposta" (0,451) da pergunta da cidade (0,458): um corte fixo não basta.
3. A IA ainda erra nomes de fontes; livro e página devem vir do sistema, não do texto da IA.
4. Ambientação real precisa ser marcada como não verificada.

### Camadas na placa (qwen3.5:4b, 32 blocos, 2026-12-03)

Resumo de cerca de 1.330 tokens, contexto de 4.096, 2 execuções por opção, com 5,7 a 5,9 GB de RAM livres antes de carregar.

| num_gpu | Tokens/s | Tempo total na 2ª execução | Memória de vídeo | RAM livre depois |
|---|---|---|---|---|
| automático | 20 a 21 | 10,2 s | 2.525 MiB | 3,3 GB |
| 20 | 25 a 26 | 8,7 s | 1.989 MiB | 2,9 GB |
| 26 | 33 | 6,8 s | 2.401 MiB | 3,4 GB |
| 99 (todas) | 51 | 3,4 s | 3.735 de 4.096 MiB | 4,5 GB |

- Com tudo na placa, ficou cerca de 2,5 vezes mais rápido e usou cerca de 1,0 GB a menos de RAM.
- Sobram cerca de 360 MiB de vídeo: contexto maior ou outros programas na placa podem faltar memória, o que não foi testado.
- O bge-m3 (645 MB) não deve caber junto; o efeito da alternância precisa ser medido.
- Nos testes anteriores, o ajuste automático deixou parte do modelo no processador; não se sabe por quê.

### Alternância entre busca e resposta (qwen3.5:4b com num_gpu=99, 2026-12-03)

Cinco perguntas seguidas por modo, uma execução. Cada uma gera só o vetor da pergunta e uma resposta de até 200 tokens, com trechos já separados; não inclui a comparação dos vetores. Sem Docker nem banco.

| bge-m3 | Total por pergunta | Modelos na memória | RAM livre ao final |
|---|---|---|---|
| Na placa | 12,4 a 17,2 s: os dois se descarregam a cada pergunta | um por vez | 3,9 GB |
| No processador | 12,1 s na primeira, depois 2,6 a 4,9 s | os dois juntos | 2,0 GB, em queda a cada pergunta |

- Busca no processador: 0,1 s por pergunta depois de carregada.
- A RAM livre caiu de 4,0 para 2,0 GB ao longo das cinco perguntas, sem causa confirmada (outros programas podem ter contribuído). Precisa de teste mais longo.
- Para uso na mesa, o processador é o candidato; se a RAM faltar, a alternância na placa ainda cumpre o limite de 1 minuto.

### OCR feito pelo usuário no livro básico (2026-12-03)

- 313 páginas e 237.454 palavras; a página 141 tem as duas colunas na ordem certa para os títulos conferidos, e os números procurados ("45-46", "dificuldade 7", "dificuldade 8") estão presentes.
- 22 páginas têm menos de 30 palavras (capas, artes ou falhas, não conferidas).
- Em 71 páginas, o número impresso isolado é igual ao da página do PDF; nas demais, não foi possível confirmar por esse método.
- Há erros frequentes em palavras ("execurado", "lnbisomens", "o5").

Porcentagem de palavras (4 letras ou mais) que existem no vocabulário dos outros três livros. É só um indicador: nomes exclusivos do livro básico contam como erro.

| Página do PDF | OCR do usuário | OCR do Windows, ampliado 2x |
|---|---|---|
| 31 | 71,9% | 87,6% |
| 91 | 79,1% | 84,6% |
| 141 | 87,8% | 92,0% |
| 201 | 77,2% | 83,5% |
| Livro todo | 77,9% | não medido |

- O OCR do Windows foi melhor nas quatro páginas. Números não foram comparados em conjunto.
- Conferir se o PDF original foi guardado: ele não está mais em `livros/`.

### Seis perguntas com os quatro livros (OCR do usuário, 2026-12-03)

3.710 trechos, vetores em 232 s (RAM livre mínima de 3,9 GB), qwen3.5:4b com num_gpu=99. Uma execução por pergunta, avaliada pelo Claude.

| Pergunta | Trechos da híbrida | Resposta (1,3 a 9,5 s) |
|---|---|---|
| Criaturas do reino espiritual | Iguais aos anteriores, sem o livro básico | Parcial, como antes |
| Ritual que purifica | **Livro básico p. 159, duas vezes** | Melhor: achou o Ritual de Purificação, mas a conclusão hesita sobre objetos corrompidos |
| Poder que cega | Manobra de combate do livro do jogador | **Pior: inventou um poder de cegar**, com a fonte verdadeira de outra coisa |
| Barreira espiritual | Livro básico p. 225 e suplemento B p. 17 | Boa: força de 2 a 9 e fatores que a alteram, com nome de livro trocado em uma citação |
| Sem resposta | Irrelevantes | Certa |
| Lugares de poder na cidade | Só do livro do jogador (tipos de lugar de poder) | Usou tipos de lugar de poder dos livros, mas pôs um marco de outra cidade na cidade escolhida e trocou o nome do livro |

- O livro básico corrigiu o ritual e completou a barreira espiritual, apesar dos erros de OCR.
- A IA pode inventar um nome de poder com citação verdadeira: nomes próprios precisam ser conferidos contra o texto do trecho.

### Docker, PostgreSQL e os dois modelos juntos (2026-12-04)

Docker Desktop 4.101.0 sobre WSL2, limitado a 2 GB (`.wslconfig`), com o app do Claude aberto e sem IDE. Contêiner descartável com PostgreSQL 18.7 e pgvector 0.8.7, teto de 512 MB. `qwen3.5:4b` com `num_gpu=99`. Busca híbrida feita no banco, com comparação exata, sem índice vetorial.

| Medida | Resultado |
|---|---|
| Docker em repouso, com o limite | WSL 1,6 GB e Docker Desktop 0,8 GB; 3,6 GB de RAM livres |
| Gerar 3.710 vetores | 274 s; RAM livre mínima de 1,9 GB |
| Tabela com vetores e índice de texto | 30 MB |
| Memória do banco | 42 a 121 MB |
| Busca híbrida dentro do banco | 18 ms (uma medição); 0,2 a 1,0 s por fora, com o custo do `docker exec` |

Doze perguntas seguidas por modo (as seis, duas vezes), até 250 tokens de resposta:

| bge-m3 | Tempo por pergunta | RAM livre ao fim de cada pergunta |
|---|---|---|
| No processador | 13,0 s na primeira, depois 1,9 a 5,3 s | 0,69 a 2,62 GB (mínimo na 6ª; depois cerca de 1,6 GB) |
| Na placa, alternando | 14,0 a 16,4 s | 3,6 a 3,8 GB |

- Tudo funcionou junto, sem erros nem interrupção, e os dois modos cumprem o limite de 1 minuto.
- A RAM no modo processador chegou a 0,69 GB e se recuperou em seguida; a causa da oscilação não foi identificada. Como a medição é ao fim de cada pergunta, o mínimo real pode ser menor.
- Comparação exata basta para este volume; não é preciso índice vetorial agora.
- Este teste mediu tempo e memória. Os textos das respostas não foram avaliados. A pergunta sem resposta gerou 66 tokens, mais que o esperado para "não encontrei", e precisa ser conferida.
- A segunda rodada repete as perguntas e pode se beneficiar de cache.

## Conclusão provisória

- Docker confirmado (ADR 0004): o plano B não foi necessário nestas condições.
- Busca no processador é mais rápida; na placa é mais segura em memória. A escolha deve ser configurável.
- Não testado: IDE e API .NET abertas ao mesmo tempo, sessão de horas, 8B junto com o Docker.
- A qualidade segue o principal risco: o modelo ainda inventa nomes e conclusões, então o trecho original deve sempre aparecer.

### Conferência das respostas com o banco (2026-12-04)

Seis perguntas, uma execução por instrução, `qwen3.5:4b`, trechos da busca híbrida no PostgreSQL. A busca de palavras mudou (dicionário português do banco), então os trechos diferem dos testes anteriores. Conferência feita pelo Claude, por amostra: só as afirmações mais arriscadas foram comparadas com os trechos.

| Pergunta | Instrução curta | Instrução com fatos |
|---|---|---|
| Criaturas do reino espiritual | Lista do texto, com lugares e termos quebrados pelo OCR como criaturas | Fiel, mas genérica; nada sobre hostilidade a iniciantes |
| Ritual que purifica | **Número errado:** disse dois pontos para testes de cura e detecção; o trecho diz um ponto ao amanhecer | Boa e fiel no essencial, sem esse número |
| Poder que cega | Não encontrou, sem inventar | Não encontrou |
| Barreira espiritual | Boa, mas misturou a dificuldade de conjurar espíritos | Boa, com a mesma mistura e o nome do livro trocado |
| Cavalo élfico | Disse que os trechos não mencionam, mas acrescentou um Pégaso que não foi perguntado | Certa |
| Lugares de poder na cidade | Sugestão genérica | Fiel, mas pouco criativa (instrução de regra) |

- A instrução com fatos foi mais segura nestas perguntas, mas não traz criação.
- Os 66 tokens do cavalo élfico eram comentário extra, sem dado inventado sobre o cavalo.
- A checagem automática de nomes e números não acusou o número errado, porque "dois pontos" escrito por extenso aparece em outro trecho: ela ajuda, mas não garante.
- A pergunta sobre cegar ainda não tem gabarito; não se sabe se algum livro a responde.

## Avaliação da fatia 0

- **Viável:** consulta assistida, com o trecho original à vista, em até 16 s por pergunta e custo zero.
- **Não viável:** confiar na conclusão da IA sem ver o trecho.
- **Incerto:** cocriação, ainda mediana; poucas perguntas, sem repetição.
- **Pendente:** IDE e API abertas junto, sessão longa, gabarito de perguntas feito pelo mestre.

### Oito perguntas enviadas pelo usuário (2026-12-04)

Sem gabarito escrito: avaliação do Claude, comparando por amostra com os trechos. Uma execução, `qwen3.5:4b`, instrução com fatos, 4 trechos da busca no PostgreSQL, 3 a 11 s por pergunta.

| Pergunta | Avaliação | Observação |
|---|---|---|
| Quem são os protagonistas e sua missão | Boa | Fiel à p. 39 do livro do jogador |
| Três raças e diferenças | Parcial | Acertou as três, mas disse não haver diferenças além da origem |
| Cinco papéis do cenário | Boa | Correta, sem citar página; um nome veio com erro do OCR |
| O que representa uma força cósmica | Boa | Juntou trechos de três páginas e misturou a visão do narrador com a do mundo |
| Renome e categorias | Parcial | As três categorias certas; explicou só a mecânica, não o que é Renome |
| Sistema de testes de dados | Falhou | Falou só de sucesso automático; a busca não trouxe a p. 172, usada na pergunta seguinte |
| Dados 2, 4, 6, 7, 9 com dificuldade 6 | Certa | Três sucessos, com a regra da p. 172 |
| Gasto de Força de Vontade | Parcial | Sucesso automático certo; misturou com frenesi e não disse que o ponto é gasto (de 4 para 3) |

- Resultado: 4 boas ou certas, 3 parciais e 1 falha; nenhuma contradisse os trechos conferidos.
- A falha da pergunta 6 foi da busca: a página certa existe no banco, mas não ficou entre os quatro trechos.
- Testar: mais trechos por pergunta, ajuste da divisão e reescrita da pergunta antes da busca.
- A checagem automática de nomes não apontou nada, inclusive no erro de OCR, porque compara com o próprio texto do OCR.

### Quantidade de trechos: 4, 6 e 8 (2026-12-04)

Oito perguntas do usuário, uma execução por opção. Só as respostas 2, 5, 6 e 8 com 6 e 8 trechos foram lidas; as demais foram medidas apenas em tempo e tamanho.

| Trechos | Prompt | Tempo (3,1 a 6,2 s em todas) | Efeito nas perguntas lidas |
|---|---|---|---|
| 4 | cerca de 1.460 a 1.670 tokens | igual | referência |
| 6 | 1.920 a 2.440 | igual | Renome e Força de Vontade melhoraram; dados melhorou em parte; raças piorou |
| 8 | 2.600 a 3.210 | igual | Renome mais completo; raças com afirmação não conferida sobre reprodução, provavelmente inventada |

- Mais trechos não deixou a resposta mais lenta e coube no contexto de 4.096 tokens.
- Na pergunta sobre os testes de dados, a p. 172 não apareceu nem com 8 trechos: aumentar a quantidade não corrige; é preciso melhorar a busca.
- Com 6 e 8 trechos, a resposta sobre raças generalizou indevidamente (por exemplo, "apenas uma das raças possui certa forma").
- **Instabilidade:** a pergunta 1 com 4 trechos respondeu bem na bateria anterior e agora deu uma resposta de 25 tokens, do tamanho de "não encontrei". O quarto trecho mudou (p. 39 antes, p. 118 agora, do livro do jogador): a busca precisa de desempate fixo, e os testes, de repetições.
- RAM livre ao final: 1,3 GB.

Sugestão inicial para a fatia 3: 6 trechos, configurável, com desempate fixo na busca.

## Encerramento (2026-12-04)

Fatia 0 encerrada pelo usuário. Decisão de redução de danos: a resposta aparece junto da página de origem (ADR 0013).

Configuração inicial: `qwen3.5:4b` com `num_gpu=99`, `bge-m3` na placa por padrão (processador opcional), 6 trechos por pergunta, busca híbrida com desempate fixo. Tudo configurável.

Levar para as próximas fatias: OCR melhor e guardando a página (2); divisão por seção, reescrita da pergunta e gabarito com repetições (3); instruções separadas para regra e criação (3 e 5); medir com IDE aberta e em sessão longa (1 e 6).
