# 0009. PDFs em disco e processamento na própria API

- Status: Aceita
- Data: 2026-12-03

## Contexto
Poucos livros, mas grandes, com processamento demorado.

## Opções consideradas
- Disco: simples / backup separado
- Banco: backup único / cresce muito
- Fila externa: robusta / excesso aqui

## Decisão
Disco, fora do Git, com processamento em segundo plano na própria API.

## Consequências
Poucas peças. O processamento precisa ser retomado após reinício, e o backup inclui a pasta de arquivos.
