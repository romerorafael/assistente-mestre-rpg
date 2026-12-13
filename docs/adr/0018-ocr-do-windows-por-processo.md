# 0018. OCR do Windows num processo auxiliar

- Status: Aceita
- Data: 2026-12-13

## Contexto
A fatia 2 detecta páginas sem texto e as deixa fora da consulta; a fatia 8 precisa lê-las. O livro escaneado de teste tem uma imagem de cerca de 790 x 1.096 pixels por página (cerca de 100 dpi). A medição de 2026-12-13 (diário, fatia 8) mostrou que o OCR do Windows, com a imagem extraída do PDF e ampliada 2x, supera a camada de OCR que veio no livro nas 9 páginas medidas, acerta de 94,6% a 99,8% das palavras em páginas de livros digitais renderizadas como imagem e leva de 0,4 a 1,1 s por página. O Tesseract não foi medido: exigiria instalar um programa e os dados de cada idioma.

A API do OCR do Windows (`Windows.Media.Ocr`) só existe em projetos compilados para Windows. A API do projeto compila para qualquer sistema, e o CI roda em Linux, com o PostgreSQL num contêiner Linux.

## Opções consideradas
- Compilar a API para Windows: chamada direta / o CI passaria a rodar em Windows, onde o contêiner Linux do banco não sobe
- Biblioteca só para Windows referenciada pela API: chamada direta / um projeto comum não referencia um projeto só de Windows sem complicar a compilação da API
- Programa auxiliar chamado como processo: a API continua comum e o CI não muda; uma falha do OCR não derruba a API / custo de iniciar um processo por página
- Tesseract por processo: roda em qualquer sistema / instalação à parte e qualidade não medida

## Decisão
Um programa auxiliar (`src/Ocr.Windows`) recebe a imagem de uma página pela entrada padrão e devolve o texto pela saída padrão, com códigos de saída próprios para idioma sem pacote e imagem inválida. A API o chama atrás de uma interface (`ILeitorDeImagem`), com tempo limite, e os testes usam uma implementação falsa. A imagem é a maior da página, extraída pelo PdfPig e ampliada 2x pelo auxiliar com interpolação de alta qualidade. O idioma vem do livro.

## Consequências
O OCR fica preso ao Windows, como a execução já está (ADR 0011); trocar pelo Tesseract mexe só no auxiliar e na sua implementação da interface. Sem o auxiliar, ou sem o pacote de OCR do idioma do livro instalado no Windows, as páginas continuam sem texto e o mestre vê o motivo. Páginas sem uma imagem grande, ou com imagem num formato que o PdfPig não decodifica, também ficam sem texto, com aviso. O texto lido por OCR tem erros: a página guarda a origem do texto, e a tela pede para conferir no PDF (ADR 0013).
