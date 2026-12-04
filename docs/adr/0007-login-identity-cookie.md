# 0007. Login com ASP.NET Core Identity e cookie

- Status: Aceita
- Data: 2026-12-03

## Contexto
Há contas com dados isolados e um único cliente web.

## Opções consideradas
- Identity com cookie: integrado e seguro para web / menos portátil
- JWT próprio: conhecido / fácil de errar
- Provedor externo: completo / dependência

## Decisão
ASP.NET Core Identity com cookie e cadastro por convite, desde o início.

## Consequências
Evita retrabalho. É preciso tratar proteção contra CSRF.
