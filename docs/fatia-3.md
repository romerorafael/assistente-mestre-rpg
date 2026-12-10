# Fatia 3: consulta com citação

Situação: **implementada e testada em 2026-12-05, commitada e enviada em 2026-12-09**. Busca medida com o gabarito do autor em 2026-12-09: 9 de 10, MRR 0,82; a reformulação da pergunta pela IA foi testada e descartada. O passo a passo de quem fez o quê está em [diario.md](diario.md).

## Entregue

- **Trechos** (o "Trecho" do domínio), na funcionalidade Biblioteca:
  - Tabela `trechos`: livro, página do PDF, ordem, texto, dicionário, palavras (`tsvector`) e vetor (`vector`, sem dimensão fixa). A extensão pgvector foi ativada nesta migration.
  - Divisão em trechos de até 220 palavras, com 30 de sobreposição. Uma sobra de menos de 60 palavras entra no trecho anterior. **Um trecho nunca atravessa páginas**, para que a citação seja exata.
  - As páginas sem texto (fatia 2) ficam de fora.
- **Indexação em segundo plano** (`IndexadorDeTrechos`), ao lado do processador da fatia 2:
  - A fila é o próprio banco: o livro concluído sem trechos do modelo atual, e o trecho sem vetor. Um reinício ou uma queda do Ollama continua de onde parou.
  - IA desligada não é erro do livro: ele espera e tenta de novo a cada intervalo. Uma falha inesperada marca `ErroDaIndexacao` e tira o livro da fila.
  - O livro guarda o modelo que gerou os vetores. Trocar `Ia:ModeloDeVetores` faz todos serem indexados de novo, porque vetores de modelos diferentes não se comparam.
  - O processador acorda o indexador ao terminar um livro (`SinalDeIndexacao`; a classe base `Sinal` foi extraída do sinal da fatia 2).
- **IA local atrás de interfaces** (ADR 0006): `IGeradorDeVetores` e `IModeloDeLinguagem`, implementadas por `ClienteOllama` com `HttpClient`, sem pacote extra (decisão do autor). Leva `num_gpu`, `num_ctx`, `num_predict`, `keep_alive` e `think: false`. Falhas de rede e HTTP viram `IaIndisponivelException`, com mensagem legível e sem o corpo do erro, que poderia repetir texto do livro.
- **Busca híbrida** (ADR 0005), em `BuscaHibrida`, uma única consulta SQL:
  - Uma lista por significado (distância de cosseno, comparação exata, sem índice) e outra por palavras (`ts_rank` com o dicionário do idioma de cada livro). A pergunta vira uma consulta "OU": com "E", uma pergunta em linguagem comum quase nunca teria todas as palavras num trecho.
  - Fusão por **RRF**: cada lista dá `1/(60 + posição)`, e as notas se somam. Assim não é preciso comparar escalas diferentes, e a fatia 0 mostrou que um corte fixo de similaridade não funciona.
  - **Desempate fixo** por livro, página e ordem: a mesma pergunta traz sempre os mesmos trechos.
  - Sempre filtrada pelo mestre. Só entram livros concluídos com o modelo atual, e um livro parcialmente indexado já entra com os trechos prontos.
- **Resposta por SSE** (ADR 0008), em `POST /api/consulta/resposta`:
  - Eventos na ordem: `fontes` (antes da IA começar), `aviso` (livros ainda em preparo), `texto` (vários) e, por último, `fim` (números citados) ou `erro`.
  - A busca vem antes do fluxo. Com o Ollama desligado, a resposta é um 503 comum.
  - Sem trechos, a IA nem é chamada, e a resposta diz que não encontrou.
  - Instrução "com fatos" (fatia 0): tópicos com o número do trecho, "Conclusão:", sem Markdown, sem citar livro ou página, e sem citar trechos para dizer que algo não aparece.
  - Os trechos vão entre `<trecho numero="n">`, marcados como dados. Os sinais `<` e `>` do texto do livro viram `‹ ›`, para que um PDF não feche a marca e escreva fora da área de dados.
  - `LeitorDeCitacoes` acha `[2]`, `[1, 3]`, `[1][4]`. Números sem trecho correspondente são descartados: **livro e página vêm do banco** (ADR 0013).
  - Nada é guardado (decisão do autor): o histórico é da conversa da campanha (fatia 5).
- **PDF original** em `GET /api/livros/{id}/arquivo`: só do dono (404 para os outros), `inline`, `Cache-Control: private, no-store` e leitura por partes (`Range`).
- **Busca sem IA** em `POST /api/consulta/trechos`, para medir e conferir os trechos.
- **Comando de avaliação:** `avaliacao busca gabarito.json --email ...` mede a posição da página certa com repetições. Só números saem: nem pergunta, nem título, nem texto.
- **Angular:**
  - Tela de **Consulta**, com navegação no cabeçalho. As páginas de origem chegam primeiro e ficam ao lado da resposta (lado a lado a partir de 64rem, empilhadas no celular).
  - Cada fonte mostra livro, página do PDF (e a impressa, quando houver), o trecho, "Abrir a página no PDF" (visualizador do navegador em `#page=N`, decisão do autor para a ADR 0013) e "Texto extraído" (o leitor da fatia 2). A fita verde marca as fontes citadas.
  - Os números `[n]` da resposta viram botões que levam à fonte. Um número sem fonte continua como texto.
  - "Parar" interrompe a resposta, e sair da tela também.
  - O SSE é lido com `fetch` e um leitor próprio (`lerEventosSse`), porque o `EventSource` só faz GET, sem corpo e sem o cabeçalho CSRF.
  - Biblioteca: "Na fila para a consulta" e "Preparando para a consulta: X de Y trechos", com atualização automática até ficar pronto.
  - Leitor: link para o PDF original na mesma página, para conferir a extração.

## Testes

| Conjunto | Quantidade | Novos nesta fatia |
|---|---|---|
| Unitários .NET | 58 | 24 (divisão, dicionário, citações, instruções, avaliação) |
| Integração .NET (Testcontainers + PostgreSQL com pgvector + IA falsa) | 55 | 23 |
| Angular (Vitest) | 69 | 22 (leitor SSE, citações, acesso à consulta, tela, situação, leitor) |

- **IA falsa no CI:** o gerador de vetores soma palavras em posições por hash fixo (FNV-1a), então textos com palavras em comum ficam próximos, sempre do mesmo jeito. O modelo de resposta segue um roteiro. Os dois simulam a IA desligada ou caindo no meio.
- **Isolamento:** a busca de outro mestre nunca traz o trecho. Um teste de mutação confirmou que, sem o filtro por mestre, o teste falha.
- **Busca:** página certa em primeiro, dicionário do idioma (`rituals` acha `ritual` só pela busca textual), limite de 6 com desempate por página, mesma ordem em duas buscas, 503 com a IA desligada, pergunta vazia ou longa demais recusada.
- **Indexação:** só páginas com texto, espera com a IA desligada e continua depois, troca de modelo reindexa, exclusão apaga os trechos.
- **Resposta:** ordem dos eventos, citação inexistente descartada, trecho enviado como dado, sem trechos sem chamar a IA, aviso de livro em preparo, erro no meio do fluxo, 503 antes do fluxo, CSRF exigido.
- **PDF:** dono abre, outro mestre recebe 404, leitura por partes devolve 206.
- **Front:** o texto do livro e o da IA aparecem como texto, nunca como HTML. Um acento cortado entre dois pedaços da rede não quebra.

## Conferência com a IA real (2026-12-05)

Docker, PostgreSQL, API, `ng serve`, o app do Claude, o painel do navegador e o Ollama 0.40.21 abertos, sem IDE.

**Indexação dos 4 livros reais** (só números): 3.346 trechos em cerca de 3,5 min, cerca de 23 trechos por segundo depois que o `bge-m3` carregou. Nenhum texto foi exibido.

**Perguntas na tela**, com um PDF de demonstração escrito pelo Claude (texto próprio, três páginas), numa conta de teste:

| Medida | Resultado |
|---|---|
| Primeira pergunta, modelos frios | 29,9 s no total |
| Fontes na tela, modelos carregados | 5,4 s |
| Primeiro texto da IA | 13,9 s (o limite do discovery é 15 s) |
| Fim da resposta | 16 a 18 s |
| RAM livre com tudo aberto | 1,66 GB de 15,7 GB; o `qwen3.5:4b` ficou 100% na placa |
| Busca no banco (comando de avaliação) | 36 ms de mediana, com o vetor da pergunta |

- As três perguntas com resposta no PDF foram respondidas com fidelidade, e uma juntou corretamente regras de duas páginas.
- A pergunta sem resposta ("cavalgar dragões") disse que não encontrou, sem inventar, mas citou os três trechos para a ausência.
- Os 5,4 s até as fontes são a troca de modelos na placa: os dois não cabem juntos (fatia 0). `"CamadasNaPlacaVetores": 0` põe os vetores no processador. A fatia 0 mediu 2 a 5 s por pergunta assim, com mais RAM.

## Medição da busca com o gabarito (2026-12-09)

O autor escreveu 10 perguntas sobre um dos livros reais, fora do Git. Só os números abaixo foram registrados. Comando com 3 repetições, acerto = página certa entre os 6 trechos enviados à IA.

| Medida | Primeira rodada | Gabarito corrigido |
|---|---|---|
| Acertos | 7 de 10 | **9 de 10** (8 na posição 1, 1 na posição 5) |
| MRR | 0,62 | **0,82** |
| Resultados instáveis entre repetições | 0 | 0 |
| Busca no banco (mediana) | 96 ms | 130 ms |

A investigação dos erros da primeira rodada usou só números de página, sem ler o texto:

- **Perguntas 6 e 8:** o termo central da pergunta não aparecia na página indicada, e sim em outra. O autor confirmou que a resposta está nessa outra página e corrigiu o gabarito; com ela, as duas ficam na posição 1. Eram erros do gabarito, não da busca.
- **Pergunta 10:** erro real. O termo principal aparece em 88 páginas do livro, e a pergunta não tem outra palavra que distinga a página certa. Nem a lista por palavras nem a por significado a trazem.

### Experimento: reformular a pergunta com a IA antes da busca

A IA reescrevia a pergunta, e a reescrita entrava como mais duas listas na fusão RRF, ao lado da pergunta original. Duas formas, com o mesmo gabarito e 2 repetições:

| Forma | Acertos | MRR | Pergunta 10 | Tempo a mais por consulta |
|---|---|---|---|---|
| Sem reformular | 9 de 10 | 0,82 | fora dos 20 | — |
| Termos e sinônimos | 9 de 10 | 0,86 | posição 17 | ~8,7 s da IA + ~5 s da troca de modelos na placa |
| Parágrafo hipotético (HyDE) | 9 de 10 | 0,61 | posição 19 | ~10,3 s da IA + ~5,7 s da troca |

Nenhuma resolveu a pergunta 10, e as duas levariam o primeiro texto de ~14 s para perto de 27 s, acima do limite de 15 s do discovery. **Descartado:** o código do experimento foi desfeito. Para perguntas de termo muito comum, o mestre precisa ser mais específico.

## Problemas encontrados e corrigidos

1. **Colunas do `SqlQuery`.** O EF aplica o `snake_case` também ao tipo do resultado, então os apelidos `"LivroId"` não eram achados. Agora as colunas são `livro_id`, `pagina_impressa` etc.
2. **Teste do aviso com corrida.** Ao religar a IA falsa, o indexador podia terminar antes da pergunta. O falso passou a falhar só para textos com uma marca, o que segura um livro na indexação sem afetar a busca.
3. **`TextDecoderStream` no TypeScript 6.** O tipo não encaixa no `pipeThrough`. Foi trocado por `TextDecoder` com `stream: true`, com um teste de acento cortado entre pedaços.
4. **Pergunta só com espaços** passava pelo `required` do Signal Form. Recebeu um `pattern(/\S/)`.
5. **Markdown cru e citação de ausência** nas primeiras respostas reais. As instruções foram ajustadas (texto simples, hífen nos tópicos, citar só o que afirma o fato). O Markdown sumiu, mas a pergunta sem resposta ainda cita trechos.
6. **Botão de citação com 44 px** (regra global dos botões) esticava a linha. Dentro do texto, ele volta à altura da linha, exceção prevista no WCAG 2.5.8.
7. **Log do `HttpClient`** registrava cada chamada ao Ollama. Ficou em `Warning`.

## Riscos e limites aceitos

- **Citações do modelo:** "Citada" quer dizer que a IA citou, não que a citação foi conferida. O modelo de 4B às vezes cita trechos para dizer que algo não aparece. O trecho está sempre à vista (ADR 0013).
- **Injeção por texto de livro:** a neutralização de `<` e `>` e a instrução reduzem o risco, mas não o eliminam. Por isso a resposta é sempre apresentada como interpretação.
- **Tempo:** o primeiro texto chegou em 13,9 s, perto do limite de 15 s. Frio, a primeira resposta passa de 15 s. A fatia 0 sugeriu carregar o modelo antes do jogo, o que ainda não foi feito.
- **Fila de indexação única:** um livro pequeno espera os grandes, inclusive de outra conta. Aceitável com 1 ou 2 usuários.
- **Cancelamento:** "Parar" aborta o `fetch`, e a API cancela a chamada ao Ollama. Não foi conferido diretamente que o Ollama interrompe a geração.
- **Tipos dos eventos SSE** no Angular são mantidos à mão, porque o OpenAPI descreve o fluxo como `object`. Os testes dos dois lados cobrem o formato.
- A consulta usa todos os livros prontos do mestre. A escolha por campanha é da fatia 4.

## Pendente

- Conferir no leitor páginas com colunas e tabelas (pendência da fatia 2), agora também abrindo o PDF original ao lado.
- Medir a memória com a IDE aberta (pendência da fatia 1).
- Conta de teste `consulta-teste@exemplo.com` e o PDF de demonstração criados no banco local. Um convite de teste sobrou da fatia 2.
