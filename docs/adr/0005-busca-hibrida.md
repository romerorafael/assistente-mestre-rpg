# 0005. Busca híbrida em etapas

- Status: Aceita
- Data: 2026-12-03

## Contexto
O mestre usa palavras comuns, mas os livros têm nomes próprios exatos.

## Opções consideradas
- Palavras: acha nomes exatos / não entende sinônimos
- Significado (vetores): entende sinônimos / erra nomes
- Híbrida: une as duas / mais trabalho

## Decisão
Híbrida: primeiro vetores no banco, depois palavras. Com o PostgreSQL, a suposição é usar pgvector (ver 0004) e a busca textual nativa.

## Consequências
Cobre linguagem comum e nomes do livro. A comparação exata deve bastar para cerca de 3.000 páginas, o que precisa ser medido.
