# 0008. API REST com OpenAPI e streaming por SSE

- Status: Aceita
- Data: 2026-12-03

## Contexto
O Angular consome a API, e as respostas da IA podem levar até 1 minuto.

## Opções consideradas
- REST + OpenAPI: simples, cliente gerado / regenerar a cada mudança
- GraphQL: flexível / excesso aqui

## Decisão
REST com OpenAPI, e SSE para a resposta da IA.

## Consequências
Contrato explícito e resposta visível enquanto é gerada. O streaming exige tratar cancelamento e falhas.
