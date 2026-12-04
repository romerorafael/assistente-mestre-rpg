# 0001. Monólito organizado por fatias verticais

- Status: Aceita
- Data: 2026-12-03

## Contexto
Uma pessoa desenvolve, e o plano entrega funcionalidades completas, uma por vez.

## Opções consideradas
- Camadas: familiar / espalha cada funcionalidade
- Monólito por fatias: segue o plano / exige disciplina
- Microsserviços: escala independente / complexidade desnecessária

## Decisão
Monólito por fatias verticais.

## Consequências
Cada funcionalidade fica localizada e fácil de testar. Há risco de duplicação entre fatias.
