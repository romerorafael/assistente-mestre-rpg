# 0014. Página do PDF como referência, com a página impressa guardada

- Status: Aceita
- Data: 2026-12-05

## Contexto
A ADR 0013 exige que livro e página venham do banco. Na fatia 0, a página impressa nem sempre correspondeu à página do arquivo (a p. 141 impressa era a imagem 140), e em muitas páginas não foi possível detectar o número impresso.

## Opções consideradas
- Só a página do PDF: sempre existe / não bate com a numeração do livro físico
- Só a página impressa: é a que o mestre conhece / nem sempre detectável, sujeita a erro de OCR
- As duas: referência confiável e conferência / um campo a mais e uma detecção que pode falhar

## Decisão
Guardar as duas. A página do PDF é sempre preenchida e é a referência exibida ao usuário e usada nas citações. A página impressa é opcional, fica vazia quando não for detectada e serve para conferência.

## Consequências
A citação sempre leva à página certa do arquivo, mesmo sem numeração impressa. A página impressa abre espaço para buscas pelo número do livro físico, mas, como pode faltar ou estar errada, nunca substitui a do PDF.
