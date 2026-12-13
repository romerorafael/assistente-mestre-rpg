# Fatia 8: arquivos difíceis

Situação: **implementada e testada em 2026-12-13**. As etapas 1 e 2 foram commitadas e enviadas no mesmo dia, com o CI aprovado; a etapa 3 mediu o efeito do OCR na busca com o gabarito do autor: 9 de 10, MRR 0,85, contra 0,83 do livro com a camada de OCR antiga. O autor aprovou as nove decisões do plano e escolheu o OCR do Windows. Falta a avaliação do autor com fichas e livros reais (roteiro no fim). O passo a passo de quem fez o quê está em [diario.md](diario.md).

## Entregue

Três etapas, na ordem do plano.

### 1. Ficha do personagem lida de DOCX ou PDF

- **Rota** `POST /api/campanhas/{id}/personagens/{id}/ficha/leitura` (multipart, até 5 MB): confere campanha e personagem do mestre (404), lê o arquivo em memória e devolve o texto. Nada é gravado (decisões 3 e 4). A ficha só muda quando o mestre salva, pela rota que já existia, com a versão.
- **Formato pela assinatura**, não pela extensão:
  - `%PDF-` é PDF;
  - `PK` é DOCX;
  - o formato composto da Microsoft (`.doc` antigo ou DOCX com senha) tem mensagem própria.
- **DOCX** (Open XML SDK): parágrafos, tabulações, quebras, caixas de texto e controles de conteúdo. Tabelas viram colunas alinhadas com espaços. Um teto de 20 milhões de caracteres por parte barra o zip que cresce ao ser aberto.
- **PDF** (PdfPig): até 30 páginas. Nos PDFs de formulário, os campos preenchidos vêm ao fim, em "Campos preenchidos:", com a dica do campo no lugar do nome interno.
- **Texto:** linhas vazias repetidas são juntadas. Um arquivo sem texto legível é recusado. O texto é cortado no teto da ficha (50 mil caracteres), com aviso.
- **Tela do personagem:** "Ler a ficha de um arquivo" põe o texto no campo da ficha. Se já houver ficha, pede confirmação. Avisa que nada foi salvo.

### 2. OCR de livros escaneados

- [ADR 0018](adr/0018-ocr-do-windows-por-processo.md): o OCR do Windows roda num programa auxiliar (`src/Ocr.Windows`). Ele recebe a imagem pela entrada padrão, amplia 2x e devolve o texto. A API o chama atrás de `ILeitorDeImagem`, com 60 s por página.
- **Compilação:** a API só referencia o auxiliar quando compila no Windows, sem usar o assembly. No Windows, `dotnet build` já deixa o OCR pronto; o CI em Linux não vê o auxiliar. O caminho fica em `Biblioteca:Ocr:Executavel`, relativo à API.
- **O que passa pelo OCR** (decisão 6): páginas sem texto com uma imagem que cubra ao menos metade da página. O JPEG vai como está no PDF, e os outros formatos viram PNG. Ilustrações pequenas não passam.
- **Falhas:**
  - sem o auxiliar, ou sem o pacote do idioma do livro no Windows, o OCR para na primeira página e deixa um aviso com o motivo;
  - uma página que falha não para as outras.
- **Origem do texto** (decisão 7):
  - o livro guarda as páginas para o OCR, as lidas (é o progresso durante o processamento) e o aviso;
  - a página guarda se foi lida por OCR (migration `Ocr`);
  - a marca chega às fontes da consulta, da preparação e das conversas guardadas.
- **"Ler por OCR"** (`POST /api/livros/{id}/ocr`): devolve o livro à fila. Serve para livros enviados antes do OCR ou antes de instalar o pacote do idioma.
- **Tela:**
  - na biblioteca, o progresso "Lendo por OCR: x de y páginas", quantas páginas vieram do OCR, o aviso e o botão "Ler por OCR";
  - no leitor e em cada fonte de página lida por OCR, o pedido para conferir no PDF.

### 3. Medição e documentação

Ver as seções abaixo.

## Testes

| Conjunto | Quantidade | Novos nesta fatia |
|---|---|---|
| Unitários .NET | 168 | 28 (leitura da ficha 14, leitura por OCR e extração da imagem 8, livro 2, auxiliar de verdade 4) |
| Integração .NET (Testcontainers + PostgreSQL com pgvector + IA e OCR falsos) | 218 | 11 (ficha 7, OCR 4) |
| Angular (Vitest) | 219 | 14 (ficha 6, situação do livro, botão "Ler por OCR", avisos no leitor e nas fontes 8) |

- **OCR falso:** os testes montam JPEGs mínimos com o texto que o OCR falso deve "ler" num comentário interno. Nenhuma imagem é versionada.
- **Auxiliar de verdade:** 2 testes chamam o `src/Ocr.Windows` (idioma sem pacote com imagem grande e bytes que não são imagem). Fora do Windows, são pulados.
- **Isolamento:** personagem de outra campanha e livro de outro mestre respondem 404.
- **Testes de mutação:** tirei, um de cada vez, as travas abaixo. Cada uma derrubou ao menos um teste.
  - o teto de caracteres do DOCX;
  - o filtro do personagem pela campanha;
  - a parada do OCR no idioma sem pacote;
  - a área mínima da imagem;
  - a condição do botão "Ler por OCR";
  - o tratamento da escrita interrompida no auxiliar.
- **Front:** o texto lido do arquivo e o texto do OCR aparecem como texto, nunca como HTML.
- **CI:** aprovado depois do envio das etapas 1 e 2; a compilação em Linux funciona sem o auxiliar.

## Medição do OCR

### Qualidade do texto (etapa 2, detalhes no diário)

- **Livros digitais com páginas renderizadas como imagem** (o texto do PDF serve de gabarito): ampliadas 2x, de 94,6% a 99,8% das palavras e de 98,8% a 100% dos números certos, com duas colunas na ordem certa.
- **Livro escaneado real** (o único disponível, com uma camada de OCR antiga): a imagem extraída e ampliada 2x teve o melhor indicador de vocabulário (0,84, contra 0,74 da camada antiga), melhor nas 9 páginas medidas.
- **De ponta a ponta no app:** o texto gravado é idêntico, palavra por palavra, ao da medição.

### Efeito na busca, com o gabarito do autor (2026-12-13)

O livro do gabarito da fatia 3 é justamente o escaneado. Montei uma cópia dele só com as imagens escaneadas, sem a camada de texto, e passei os dois pelo app numa conta de teste local, cada um sozinho na conta, com o mesmo título. O comando de avaliação rodou com 3 repetições, e só números saíram.

| Medida | Livro original (camada antiga) | Mesmas imagens, OCR novo |
|---|---|---|
| Acertos | 9 de 10 (8 na posição 1, 1 na 5) | **9 de 10** (8 na posição 1, 1 na 2) |
| MRR | 0,83 | **0,85** |
| Instáveis entre repetições | 0 | 0 |
| Páginas sem texto | 16 de 313 | 22 de 313 |
| Trechos | 1.329 | 1.245 |
| Busca no banco (mediana) | 107 ms | 74 ms |

- A pergunta que erra é a mesma nos dois (a 10, o erro real da fatia 3). A 7 subiu da posição 5 para a 1, e a 9 desceu da 1 para a 2.
- **As 6 páginas a mais sem texto:** na camada antiga, 5 tinham pouco texto (de 1 a 44 palavras). A exceção é uma página com 154 palavras, para a qual o OCR devolveu 11 letras. A causa não foi investigada, para não trazer o livro ao contexto.

### Tempo

| Passo | Livro de 313 páginas |
|---|---|
| Extração e OCR (291 páginas lidas) | 287 s (cerca de 0,9 s por página), em segundo plano |
| Indexação dos trechos, depois do OCR | 57 s |
| Livro original, sem OCR, extração e indexação | 150 s |

### Limites da medição

- Um só livro escaneado, e as 10 perguntas do gabarito caem em 8 páginas dele.
- O livro foi escaneado com boa qualidade (cerca de 100 dpi, em JPEG, sem inclinação). Escaneados tortos, em preto e branco ou com páginas duplas não foram testados.

## Problemas encontrados e corrigidos

1. **Idioma sem pacote virava "falhou".** O auxiliar confere o idioma antes de ler a imagem e sai na hora. A API tratava a escrita interrompida como erro genérico e perdia o código de saída. Os testes com o OCR falso não pegavam isso; o teste de ponta a ponta pegou. Agora vale o código de saída, com um teste que usa o auxiliar de verdade.
2. **Aviso antigo durante "Ler por OCR".** O livro mantinha o aviso e a contagem anteriores até a primeira página nova. Agora os dois são limpos quando o livro volta para a fila.
3. **Tabelas com tabulação** (decisão 1) desalinhavam as colunas na tela. Foram trocadas por espaços.

## Riscos e limites aceitos

- **O OCR erra**, sobretudo em números, tabelas e nomes. A página guarda a origem, e a tela pede para conferir no PDF. A IA recebe o texto do OCR como qualquer outro.
- **Só no Windows**, e só para idiomas com pacote de OCR instalado. Sem o pacote, o mestre vê o aviso e pode usar "Ler por OCR" depois de instalar.
- **Páginas sem imagem grande** (desenhadas com vetores, ou com a página picotada em várias imagens) continuam sem texto. Desenhar a página exigiria o PDFium, um binário nativo.
- **Formatos de imagem** que o PdfPig não decodifica (por exemplo, JBIG2, comum em escaneados em preto e branco) ficam sem texto, com aviso.
- **A ficha do personagem** vem do arquivo como texto, sem estrutura. A IA continua sem ler nem propor mudanças na ficha (decisão 8).

## Avaliação do autor com o material real (pendente)

A medição acima usou os livros reais só com números. Falta o olhar do autor. Roteiro para repetir na própria conta, registrando no diário só números e observações, sem trechos de livros nem de fichas:

1. **Fichas dos jogadores:** para cada formato que os jogadores usam (DOCX e PDF, com e sem formulário), usar "Ler a ficha de um arquivo" num personagem. Anotar o que se perdeu ou ficou fora de ordem (tabelas, caixas, campos) e quanto foi preciso corrigir à mão antes de salvar.
2. **Livro escaneado sem camada de texto**, se houver: enviar e anotar o tempo, quantas páginas foram lidas e o aviso.
3. **Conferência do OCR:** abrir no leitor 5 páginas lidas por OCR, de tipos diferentes (texto corrido, tabela, ficha de criatura, página com ilustração), e comparar com o PDF. Anotar os erros que mudariam uma regra: números, nomes e linhas de tabela.
4. **Consulta:** fazer 3 perguntas cuja resposta esteja em páginas lidas por OCR e ver se o aviso "Página lida por OCR" aparece na fonte e se a resposta herdou algum erro do OCR.
5. **Livro já enviado:** se algum livro antigo tiver páginas sem texto, usar "Ler por OCR" e conferir o resultado.

## Pendente

- A avaliação do autor acima e as das fatias 5, 6 e 7.
- Se a avaliação mostrar páginas importantes sem texto (texto sobre ilustração, páginas picotadas em várias imagens): desenhar a página inteira com o PDFium antes do OCR, com nova ADR.
- Se os erros do OCR em tabelas atrapalharem: comparar com o Tesseract, que não foi medido.
- Fichas lidas e atualizadas pela IA (decisão 8) e foto de ficha (decisão 9): a decidir depois das avaliações.
- Dados descartáveis no banco local: a conta `ocr-teste@exemplo.com`, sem livros (os de teste foram apagados). Na conta `encerramento-teste@exemplo.com`, a ficha fictícia da personagem "Lia Ventania".
