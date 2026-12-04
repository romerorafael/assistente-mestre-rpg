# 0010. Testes unitários, de integração e avaliação da IA

- Status: Aceita
- Data: 2026-12-03

## Contexto
O código é determinístico, mas as respostas da IA variam.

## Opções consideradas
- Só unitários: rápidos / não provam o fluxo
- Unitários + integração: equilíbrio / mais preparo
- Muitos E2E: realistas / lentos

## Decisão
Unitários e integração, mais um conjunto fixo de perguntas (casos a-f de docs/discovery.md) para avaliar a IA.

## Consequências
Dá confiança nas fatias. A avaliação da IA exige julgamento humano e fica fora da integração contínua.
