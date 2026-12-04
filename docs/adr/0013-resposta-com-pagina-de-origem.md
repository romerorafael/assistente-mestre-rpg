# 0013. Resposta sempre junto da página de origem

- Status: Aceita
- Data: 2026-12-04

## Contexto
Na fatia 0, a IA local tirou conclusões erradas com citações verdadeiras (um número de regra trocado, um poder inventado). O OCR também tem erros, então nem o texto extraído é totalmente confiável.

## Opções consideradas
- Só a resposta com a citação: simples / o mestre precisa procurar a página para conferir
- Resposta com o trecho extraído: confere a IA / não revela erros de OCR
- Resposta com a página original ao lado: confere a IA e o OCR / mais tela e acesso ao PDF

## Decisão
Toda resposta baseada em livros é mostrada junto da página de onde veio. Livro e página vêm do banco, nunca do texto da IA, e o trecho usado também aparece. A resposta da IA é apresentada como interpretação. Sem fonte, a resposta diz que não encontrou ou, em criação, é marcada como sugestão.

## Consequências
O mestre confere em segundos, e o erro da IA deixa de ser silencioso; isso reduz o dano, mas não o erro. Exige guardar a página de cada trecho, abrir o PDF na página certa, com acesso só do dono, e conferir a correspondência entre página do arquivo e página impressa. A forma exata de exibir (página inteira, recorte ou destaque) fica para a fatia 3.
