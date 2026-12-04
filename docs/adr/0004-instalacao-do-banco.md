# 0004. Instalação do PostgreSQL com pgvector

- Status: Aceita
- Data: 2026-12-03

## Contexto
A escolha do PostgreSQL alterou a proposta de instalar o banco no Windows. A busca por significado deve usar a extensão pgvector, e o usuário ainda não tem confiança com Docker.

## Opções consideradas
- Docker Compose só para o banco: pgvector pronto, reproduzível / mais RAM e aprendizado
- Instalação no Windows: sem Docker / pgvector não vem no instalador e normalmente exige compilação
- Sem pgvector, comparando vetores na aplicação: instalação simples e leve / um pouco mais de código (cerca de 10 mil vetores de 768 números ocupam uns 30 MB, estimativa)

## Decisão
Docker Compose só para o banco, com memória limitada, pelo valor de aprendizado e portfólio. Se a memória não bastar na fatia 0, usar PostgreSQL no Windows e comparar vetores na aplicação.

## Consequências
Facilita repetir o ambiente e testar integração. Exige instalar WSL e Docker. Na verificação de 2026-12-03, com programas abertos, havia 5,2 GB de RAM livres; o consumo será medido na fatia 0.
