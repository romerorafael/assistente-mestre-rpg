# 0006. IA local com Ollama atrás de uma interface

- Status: Aceita
- Data: 2026-12-03

## Contexto
Custo zero e livros privados, com 4 GB de memória de vídeo e 16 GB de RAM.

## Opções consideradas
- Ollama: fácil e com API / menos ajuste
- LM Studio: visual / menos prático para automatizar
- llama.cpp: mais controle / mais trabalho
- API paga: melhor qualidade / custo recusado

## Decisão
Ollama atrás de uma interface própria. O modelo será escolhido na fatia 0, com os candidatos Qwen3.5 2B, Gemma 3 4B e Qwen3 8B.

## Consequências
Custo zero e privacidade. Risco aceito pelo usuário: cocriação fraca. Trocar de provedor deve afetar só uma parte do código.
