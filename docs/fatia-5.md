# Fatia 5: preparação

Situação: **implementada e testada em 2026-12-12, commitada e enviada no mesmo dia**. O CI falhou no `dotnet restore`, por vulnerabilidades apontadas nos pacotes de Identity 11.0.0, sem relação com o código da fatia; **com a 11.0.1, passou**. Plano e as dez decisões em 2026-12-11 (o autor seguiu as dez recomendações). Falta a avaliação do autor com os livros reais (roteiro no fim). O passo a passo de quem fez o quê está em [diario.md](diario.md).

## Entregue

Quatro etapas verticais, na ordem do plano.

### 1. Elementos da história

- Tabela `elementos_da_historia` (migration `ElementosDaHistoria`): tipo de uma lista fixa e genérica (PNJ, criatura, local, facção, trama, outro), nome, descrição e situação, planejado ou ocorrido (decisão 2, regra 8). Versão pelo `xmin`; até 200 por campanha.
- Rotas em `/api/campanhas/{id}/elementos`, sempre dentro da campanha do mestre. Ordem por tipo e nome comparada em pt-BR no C#, igual no notebook e no CI.
- Seção "Elementos da história" na página da campanha, agrupada por tipo, com edição no lugar. A situação só aparece na edição: todo elemento nasce planejado.

### 2. Conversa de preparação

- Tabelas `conversas`, `mensagens` e `fontes_das_mensagens` (migration `Preparacao`). A fonte copia título do livro e página; excluído o livro, a citação fica sem o texto (regra 12). Até 100 conversas por campanha e 200 mensagens por conversa.
- Envio por SSE, como a consulta: pedido do mestre, fontes, regras da casa, avisos, texto e fim. A resposta é guardada como completa, falha ou interrompida; parar no meio guarda o que chegou, e parar antes do texto não guarda nada.
- **Contexto de cada mensagem** (decisão 3), com teto em caracteres para cada parte (`PreparacaoOpcoes`): instrução própria de criação (decisão 6); regras da casa; nome e sistema da campanha; o fim da ambientação (1.200) e da história troncal (2.000), cortadas pelo começo; os elementos alterados mais recentemente (1.500); os nomes dos personagens, sem os jogadores; 4 trechos buscados só com a mensagem atual (decisão 5); e as últimas 6 mensagens (3.000), sem as marcas `[n]` antigas. O que fica de fora vira aviso na tela. Anotações e fichas nunca entram.
- A resposta separa "Dos livros", "Da campanha" e "Sugestão" (regra 6); só a primeira parte cita trechos. Sem nenhuma citação, a tela não marca as páginas como "Não citada" e pede para conferir nelas.
- O cliente do Ollama registra no log os tokens do prompt e da resposta, só números, e avisa quando o contexto enche.
- Telas: "Preparar com a IA" na campanha, lista de conversas e conversa com envio, "Parar", renomear e excluir. A conversa nova ganha o começo do primeiro pedido como título.

### 3. Propostas

- [ADR 0015](adr/0015-propostas-em-json.md): propostas sob pedido, numa segunda chamada à IA, sem fluxo, com o esquema JSON no campo `format` do Ollama (decisão 7).
- Só dois tipos: novo elemento (sempre planejado) ou um parágrafo acrescentado ao fim da ambientação ou da história troncal. A IA não altera nem apaga nada e nunca toca nas anotações (regra 9).
- **Conferência na API** (`InstrucoesDePropostas.Ler`): tipo conhecido, texto de 20 a 2.000 caracteres, nome que não existe na campanha nem entre as pendentes, um acréscimo por campo e no máximo 5 por pedido. JSON inválido vira zero propostas.
- Tabela `propostas` (migration `Propostas`): *SET NULL* com a conversa e com o elemento criado, para o registro da decisão ficar. Até 50 pendentes por campanha.
- Aprovar (decisão 8): a mudança e a proposta vão no mesmo `SaveChanges`, uma transação. Passar do limite do campo dá 409 sem mudar nada; a versão da proposta impede aprovar duas vezes. A recusada fica registrada.
- Telas: "Gerar propostas" na conversa, depois de uma resposta da IA; seção "Propostas pendentes" na conversa e na campanha (decisão 10), com aprovar, editar antes (tipo, nome e texto) e recusar. Na campanha, um elemento aprovado aparece na hora, e um acréscimo recarrega a campanha, a menos que o formulário tenha alterações não salvas.

### 4. Avaliação e ajustes

- A instrução de criação foi reescrita: os rótulos ficam sozinhos na linha, e a descrição de cada parte vem à parte. Antes, a IA copiava a descrição ("Dos livros: fatos dos trechos que ajudam no pedido…").
- O esquema das propostas passou a exigir texto de pelo menos 20 caracteres (o Ollama transforma o esquema numa gramática), e as regras ganharam "não invente nomes" e "não misture opções diferentes".

## Testes

| Conjunto | Quantidade | Novos nesta fatia |
|---|---|---|
| Unitários .NET | 100 | 32 (montagem da conversa e das propostas, leitura das propostas, acréscimo na campanha) |
| Integração .NET (Testcontainers + PostgreSQL com pgvector + IA falsa) | 140 | 44 (elementos 15, conversas 16, propostas 13) |
| Angular (Vitest) | 159 | 43 |

- **Isolamento:** elemento, conversa e proposta de outro mestre respondem 404; um id de outra campanha do mesmo mestre também não serve.
- **Testes de mutação:** filtro por campanha ao alterar elemento e conferência do mestre ao listar; conferência do mestre e da campanha na conversa e "guardar a interrompida"; filtro por campanha ao aprovar e conferência do mestre ao listar propostas. Cada um derrubou ao menos um teste. Tirar a conferência de "proposta já decidida" não derruba nenhum, porque a versão já recusa a segunda decisão: fica como defesa extra.
- **Front:** texto da IA e do mestre aparece como texto, nunca como HTML; parar no meio mostra a resposta interrompida; erro da aprovação aparece na própria proposta.

## Medição com a IA real (2026-12-11 e 2026-12-12)

qwen3.5:4b, contexto de 6.144, tudo no notebook. Contas descartáveis e material de demonstração com texto próprio; os livros reais não foram usados.

**Conversa, pior caso** (ambientação de 3.035 caracteres, história de 6.100, 20 elementos, 11 regras da casa, histórico cheio): prompt de 2.652 a 3.305 tokens e resposta de até 612; o maior total foi 3.682, **60% do contexto**. Não foi preciso decidir o contexto de 8.192 (decisão 4).

| | Tempo |
|---|---|
| Até as fontes | 9 a 12 s |
| Até a primeira palavra | 14 a 25 s |
| Resposta completa | 21 a 36 s |
| Pedido de propostas | 4 a 15 s (cerca de 1.000 tokens no prompt e até 420 na resposta) |

**Casos a e b** (discovery), com um PDF de demonstração de três páginas: um termo inventado para lugar de poder ("nascente"), um reino espiritual e três criaturas.

- **a. Ambientar numa cidade brasileira real, em 2026, e criar as nascentes e a história troncal**, numa campanha vazia. Resposta nas três partes, sem eco da instrução; os 6 tópicos de "Dos livros" com o número do trecho certo. Usou o termo do livro. **Errou a geografia:** pôs um rio e um bairro de outra cidade ao lado de um parque da cidade escolhida. As propostas: antes do ajuste, 2 de 3 pedidos vieram vazios (itens sem texto); depois, os 3 pedidos trouxeram propostas usáveis, mas só um deles trouxe locais, e os outros dois só acréscimos. Aprovados um local e um parágrafo da história troncal; o local com o rio de outra cidade foi recusado.
- **b. Sugerir desafios e criaturas conforme o ponto da história e o grupo**, na mesma campanha, em conversa nova. Os 5 tópicos de "Dos livros" com o trecho certo; "Da campanha" usou a história e o local aprovados no caso a, e disse que o local era planejado. As três ideias usaram as criaturas do livro. **Não mencionou os personagens do grupo.** Propostas: três criaturas e um acréscimo à ambientação.

## Problemas encontrados e corrigidos

1. **Eco da instrução:** a IA copiava a descrição de cada parte e repetia a lista de elementos. Rótulos e descrições separados (etapa 4).
2. **Propostas vazias:** sem tamanho mínimo, a IA devolvia itens sem texto, e a conferência descartava tudo. `minLength` no esquema e um acréscimo por campo.
3. **Citações quase ausentes** na primeira medição da conversa ("fato 1", "fato 2"). Depois da reescrita da instrução, os casos a e b citaram todos os fatos dos livros.
4. **Enum anulável no OpenAPI:** `TipoDoElemento?` pôs `null` no enum compartilhado, e o cliente gerado aceitava `null` também nos elementos. Um transformador de esquema tira o `null` das listas.
5. **Ordem das propostas:** as de um mesmo pedido nasciam no mesmo milissegundo, e o UUID v7 só ordena até o milissegundo.
6. **`ng serve` preso** num erro de compilação já corrigido; foi preciso reiniciar. O `ng build` continua na conferência.
7. **Teste da Biblioteca dependente de tempo**, que passou a falhar com a suíte maior.
8. **Layout:** botão sobre a introdução e data longe do título na lista de conversas.
9. **Termo de um RPG** num comentário de código, trocado por um genérico.

## Riscos e limites aceitos

- **Fatos do mundo real:** o modelo de 4B erra geografia com segurança (caso a). A campanha só muda com a aprovação do mestre, mas uma ideia errada pode passar se ele não conferir.
- **Propostas desiguais:** às vezes só acréscimos, às vezes só elementos, e a IA ainda pode juntar opções diferentes numa só proposta. Pedir de novo ajuda; recusar é barato.
- **O grupo pesa pouco:** os personagens entram só pelo nome, e no caso b não apareceram na resposta.
- **Primeira palavra entre 14 e 25 s**, acima da consulta. A tela mostra fontes e avisos antes, mas a espera é longa.
- **Recusada pode voltar:** só nomes existentes e pendentes entram no filtro das propostas.
- **Limites conferidos sem trava**, como na fatia 4: dois envios simultâneos podem passar um limite.

## Avaliação do autor com os livros reais (pendente)

A medição acima usou só material de demonstração. Roteiro para o autor repetir com os livros reais, na própria conta, registrando no diário só números e observações, sem trechos dos livros:

1. Criar uma campanha vazia com os livros do sistema e abrir "Preparar com a IA".
2. **Caso a:** pedir a ambientação da cidade e do ano escolhidos, com os lugares de poder do livro e uma história troncal. Conferir: três partes; cada tópico de "Dos livros" com número, e a página aberta confirma o fato; o termo do livro usado e explicado; fatos da cidade corretos.
3. Gerar propostas; aprovar, editar ou recusar. Anotar quantas vieram, quantas foram aprovadas sem edição, com edição e recusadas, e por quê.
4. **Caso b:** criar dois personagens e, numa conversa nova, pedir desafios e criaturas do reino espiritual do livro conforme a história e o grupo. Conferir as mesmas coisas do passo 2, e se a resposta usou o que foi aprovado e o grupo.
5. Anotar os tempos (primeira palavra, resposta completa e propostas) e se a máquina estava com outros programas abertos.

## Pendente

- ~~Atualizar o runtime do .NET no notebook e o SDK do `global.json`~~: feito em 2026-12-12 (SDK 11.0.101, runtime 11.0.1 e pacotes da Microsoft em 11.0.1).
- A avaliação do autor acima.
- Personagens com mais que o nome no contexto (por exemplo, uma linha da história), se o caso b do autor confirmar que o grupo pesa pouco.
- Levar os nomes das recusadas ao filtro das propostas, se elas voltarem na prática.
- Numerar as regras da casa como [R1] (pendente da fatia 4) e carregar os modelos antes do jogo (fatia 0).
- Contas descartáveis no banco local: `propostas-teste@exemplo.com`, com o PDF de demonstração "Nascentes e Névoa Funda" e as campanhas "Vale da Névoa (teste)" e "Avaliação dos casos a e b". A conta `campanha-teste@exemplo.com` da fatia 4 ganhou elementos e conversas fictícios.
