# Fatia 2: biblioteca

Situação: **concluída e enviada em 2026-12-05**. O passo a passo de quem fez o quê está em [diario.md](diario.md).

## Entregue

- Funcionalidade `src/Api/Features/Biblioteca` (ADR 0001), com duas tabelas:
  - `livros`: dono, título, sistema, edição, idioma, nome original, tamanho, situação, erro, tentativas, total de páginas e páginas sem texto.
  - `paginas`: livro, página do PDF (chave), página impressa (opcional), texto e se tem texto.
- O "Trecho" do domínio, com divisão e vetores, fica para a fatia 3.
- **Armazenamento** atrás de `IArmazenamentoDeArquivos`, com a implementação em disco (ADR 0009):
  - Pasta configurável (`Biblioteca:PastaArquivos`). O padrão é `%LOCALAPPDATA%\AssistenteMestre\arquivos`, fora do repositório.
  - O arquivo é salvo como `mestre/livro.pdf`, só com GUIDs. O nome original fica só no banco, para exibição.
  - A gravação vai para um `.parcial` e é renomeada no fim, para que quem lê nunca veja meio PDF. A leitura usa `FileShare.Delete`, para que um livro possa ser excluído durante o processamento.
  - Chaves que sairiam da pasta (com `..`) são recusadas.
- **Processamento em segundo plano** na própria API (`ProcessadorDeLivros`, um `BackgroundService`):
  - A fila é a própria tabela. O livro é reservado com `UPDATE … WHERE id = (SELECT … FOR UPDATE SKIP LOCKED) RETURNING id`.
  - Ao iniciar, um livro que ficou "processando" volta para a fila.
  - Um contador de tentativas (máximo de 3) impede que um PDF que derruba o processo seja retomado para sempre. Parar a API não gasta tentativa.
  - O envio acorda o processador na hora (`SinalDeProcessamento`). O intervalo de 30 s é só uma rede de segurança.
  - Os logs têm só ids e contagens, nunca título, nome de arquivo ou texto.
- **Extração** com o PdfPig 0.1.16 (`ContentOrderTextExtractor`):
  - Uma página "tem texto" com pelo menos 20 letras. Com metade das páginas ou mais sem texto, o livro "parece escaneado".
  - O caractere `\0` e outros caracteres de controle são removidos (o PostgreSQL recusa `\0` em texto).
  - PDF protegido, corrompido, sem páginas ou com mais de 3.000 páginas termina como "Falhou", com mensagem legível.
- **API** (`/api/livros`, sempre com login): enviar (multipart), listar, detalhar (com os números das páginas sem texto), ler uma página e excluir.
  - **Toda consulta filtra pelo mestre.** O livro de outro mestre responde 404, não 403, para não revelar que existe.
  - O envio confere a assinatura `%PDF-` (a extensão e o tipo vêm do cliente e não provam nada), o limite de 200 MB e o de 10 livros por conta.
  - O arquivo é salvo antes da linha no banco. Se o banco falhar, o arquivo é apagado.
  - O CSRF continua no filtro do grupo `/api`. A validação antiforgery embutida do `IFormFile` foi desligada nesse endpoint, porque seria duplicada.
- **Contrato:** enums como texto (`"Concluido"`) e `JsonNumberHandling.Strict`. Sem isso, o OpenAPI do .NET dizia `number | string` para todo número, por causa do padrão da web que aceita `"12"`.
- **Angular:**
  - `AreaLogada`: o cabeçalho virou o layout das rotas logadas e substituiu o `Inicio`.
  - Tela de biblioteca: envio com Signal Forms, título sugerido pelo nome do arquivo, situação de cada livro e avisos. A lista é consultada de novo a cada 2 s enquanto houver livro na fila.
  - Leitor por página: `resource()`, estável desde o Angular 22.0, com a página na URL (`?pagina=N`).
  - O texto do livro é exibido por interpolação, então nada vira HTML (conferido com uma tag `<b>` dentro de um PDF).

## Testes

| Conjunto | Quantidade | Novos nesta fatia |
|---|---|---|
| Unitários .NET | 34 | 20 (extrator, regras do `Livro`, armazenamento em disco) |
| Integração .NET (Testcontainers + PostgreSQL real + processador rodando) | 32 | 14 |
| Angular (Vitest) | 47 | 18 (situação, biblioteca, leitor) |

- **Isolamento:** outro mestre não lista, não lê, não abre página e não exclui. Um teste de mutação confirmou que, sem o filtro por mestre, o teste falha.
- **Robustez:**
  - Envio sem token CSRF, com um mestre **logado**, é recusado.
  - Um arquivo que não é PDF é recusado no envio. Um PDF corrompido termina como "Falhou".
  - Os limites de tamanho e de quantidade são aplicados.
  - A exclusão apaga as páginas e o arquivo.
  - Um livro "processando" é retomado por um segundo host (simula o reinício), e um livro com tentativas esgotadas falha.
- **PDFs dos testes:** gerados em memória pelo próprio PdfPig (`tests/Comum/PdfDeTeste.cs`). Nenhum PDF é versionado.

## Livros reais (medido em 2026-12-05, só números)

Os 4 PDFs locais foram enviados pela API com nomes genéricos. Nenhum texto foi exibido.

| Livro | Páginas | Sem texto | Tamanho | Processamento |
|---|---|---|---|---|
| 1 | 247 | 4 | 16,3 MB | 2,6 s |
| 2 | 169 | 6 | 19,5 MB | 3,0 s |
| 3 | 313 | 16 | 82,1 MB | 3,6 s |
| 4 | 148 | 8 | 11,1 MB | 3,5 s |

- **Acentos:** de 13,8 mil a 40,9 mil letras acentuadas corretas por livro, e nenhum caractere de substituição (`�`).
- **Glifos suspeitos** (`œ`, `‹`, `ƒ`…): de 0 a 155 por livro, no máximo ~0,6% dos acentos. Parecem ser os títulos em fonte decorativa já vistos na fatia 0 ("œ" no lugar de "ú"). Uma parte pode ser símbolos legítimos.
- **Palavras grudadas** (mais de 25 letras seguidas): no máximo 1 por livro, entre ~100 e ~250 mil palavras.
- **Memória:** a API teve pico de 531 MB processando o livro de 82 MB e voltou a 304 MB.
- **Ainda não conferido:** a ordem de leitura em páginas com colunas e tabelas (risco 3 do discovery). Isso exige olhar as páginas, o que cabe ao autor no leitor.

## Problemas encontrados e corrigidos

1. **O PdfPig não lê os *page labels*,** e nenhum dos 4 livros os tem. Decisão do autor: a coluna da página impressa existe (ADR 0014), mas fica vazia até um livro justificar a detecção.
2. **A Helvetica padrão do escritor do PdfPig não tem acentos.** Os PDFs dos testes usam só ASCII, e os acentos são medidos nos livros reais.
3. **O contrato dizia `number | string`.** Corrigido com `JsonNumberHandling.Strict`. O envio também aparecia como `x-www-form-urlencoded` e passou a aceitar só `multipart/form-data`.
4. **O erro do arquivo ficava escondido.** Com o título vazio, o Signal Form não chamava a `action`, e o "escolha um arquivo" nunca aparecia. Agora o arquivo é conferido no `submit`.
5. **Os campos ultrapassavam o painel.** Num *grid*, o `input type=file` estica a coluna. Resolvido com `minmax(0, 1fr)` e `min-width: 0`.
6. **O primeiro teste de CSRF não provava nada.** Ele usava um cliente sem sessão, que receberia 401 de qualquer forma. Foi reescrito com um mestre logado sem o cabeçalho.
7. **Os *fake timers* do Vitest travavam o agendador do Angular.** O intervalo de atualização virou um `InjectionToken`, e o teste usa 10 ms com espera real.

## Riscos e limites aceitos

- O limite de 10 livros é conferido com uma contagem simples: dois envios simultâneos podem passar dele por um livro. Isso é aceitável com 1 ou 2 usuários e não é uma barreira de segurança.
- A exclusão do arquivo é de melhor esforço. Se o disco falhar, o arquivo sobra e é registrado no log.
- Excluir a **conta** apaga os livros no banco (*cascade*), mas não os arquivos. A exclusão de conta é da fatia 4 e precisa tratar isso.
- O backup (ADR 0009) precisa incluir a pasta `%LOCALAPPDATA%\AssistenteMestre\arquivos`.

## Pendente

- O autor conferir no leitor algumas páginas com colunas e tabelas dos livros reais.
- Medir a memória com a IDE aberta (pendência da fatia 1).
