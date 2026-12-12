# Fatia 4: campanha

Situação: **implementada e testada em 2026-12-11, commitada e enviada no mesmo dia**; o CI falhou no `dotnet restore` (vulnerabilidades apontadas nos pacotes de Identity 11.0.0; ver o diário, etapa de envio da fatia 5). Plano e as dez decisões em 2026-12-09 (o autor seguiu as dez recomendações); contexto da IA de 6.144 tokens aprovado pelo autor em 2026-12-11. O passo a passo de quem fez o quê está em [diario.md](diario.md).

## Entregue

Cinco etapas verticais (banco, API, testes e tela), na ordem do plano.

### 1. Campanha, livros da campanha e consulta filtrada

- Tabelas `campanhas` e `livros_das_campanhas` (migration `Campanhas`). A campanha tem nome, sistema e edição (texto livre), ambientação, história troncal e anotações (decisões 3 e 4), com limites de tamanho e no máximo 50 campanhas por mestre.
- **Concorrência otimista** com a coluna de sistema `xmin` do PostgreSQL (decisão 9): a tela envia a versão que leu, e quem salva por último recebe 409, com o texto digitado mantido.
- **Alerta de edição** (decisão 3), sem bloquear: compara o sistema e a edição da campanha com os dos livros escolhidos, ignorando maiúsculas, acentos e espaços (`ConferenciaDeEdicao`). As sugestões dos campos vêm dos livros.
- **Livros da campanha:** só livros do próprio mestre; a lista é substituída inteira.
- **Consulta com campanha** (decisão 6): `campanhaId` opcional na pergunta. Com ele, a busca híbrida usa só os livros da campanha (filtro no mesmo SQL); sem ele, "Todos os livros", como na fatia 3. Campanha de outro mestre responde 404; campanha sem livros avisa. A campanha escolhida fica na URL (`/consulta?campanha=id`).
- Telas: "Campanhas" no cabeçalho, lista e criação; página da campanha com Dados, Livros, Jogadores e personagens, e Regras da casa (decisão 10); "Consultar nesta campanha".

### 2. Jogadores e personagens

- Tabelas `jogadores` (só nome ou apelido, decisão 1) e `personagens` (nome, ficha atual em texto livre, história, versão pelo `xmin`, decisão 2). Migration `JogadoresEPersonagens`.
- Rotas aninhadas em `/api/campanhas/{id}`: toda rota confere a campanha do mestre e procura jogador e personagem só dentro dela. Um personagem só pode ir para um jogador da mesma campanha. Limites: 20 jogadores e 50 personagens por campanha.
- Excluir o jogador exclui os personagens dele (com aviso de quantos); excluir a campanha exclui tudo.
- Página do personagem: nome, troca de jogador, ficha em fonte monoespaçada (preserva colunas alinhadas com espaços) e história.

### 3. Regras da casa

- Tabela `regras_da_casa` (migration `RegrasDaCasa`): sem campanha, vale para a biblioteca; com campanha, só para ela. Até 500 caracteres por regra e **1.000 somados por escopo**.
- **Na consulta** (decisão 5): as regras da biblioteca sempre e as da campanha só com ela escolhida, num bloco `<regras_da_casa>` antes dos trechos, com `<` e `>` neutralizados. A instrução 9 (a regra da casa prevalece, e a divergência com o livro é mostrada) só entra quando há regras: **sem regras, a mensagem é idêntica à da fatia 3**, e a medição do gabarito continua valendo.
- Evento SSE `regras`, depois das `fontes`. Na Consulta, as regras aparecem num bloco fechado, "Regras da casa consideradas (N)", **depois** das páginas de origem (ADR 0013).
- Telas: componente "Regras da casa" na Biblioteca e na campanha, com edição no lugar e contador de caracteres (em destaque a partir de 80%).
- **Contexto da IA de 4.096 para 6.144 tokens:** as regras no limite medem 843 tokens no modelo, e o pior caso não cabia. Com 6.144, o modelo ficou 100% na placa (3,2 GB em vez de 3,1 GB), sem perder velocidade. Aprovado pelo autor.

### 4. Exclusões

- **Livro em uso** (decisão 8): `GET /api/livros/{id}/campanhas`. A Biblioteca nomeia as campanhas no aviso antes de excluir; se não conseguir consultar, não exclui.
- **Conta** (decisão 7): `POST /api/contas/exclusao` com a senha, conferida pelo Identity com bloqueio e pelo limitador de tentativas. Ordem: banco numa transação (convites do e-mail + usuário; o resto em *cascade*), fim da sessão e, por último, a pasta do mestre no disco, como melhor esforço com log só do id. Página "Conta", aberta pelo e-mail no cabeçalho, com caixa de confirmação; a tela de entrar confirma a exclusão.
- **Campanha:** exclusão em *cascade* desde a etapa 1, com confirmação na tela.

## Testes

| Conjunto | Quantidade | Novos nesta fatia |
|---|---|---|
| Unitários .NET | 68 | 10 (conferência de edição, instruções com regras) |
| Integração .NET (Testcontainers + PostgreSQL com pgvector + IA falsa) | 96 | 41 (campanhas 13, jogadores 12, regras 10, exclusões 6) |
| Angular (Vitest) | 116 | 47 |

- **Isolamento:** campanha, jogador, personagem, regra e lista de campanhas do livro de outro mestre respondem 404; um id de outra campanha do mesmo mestre também não serve.
- **Testes de mutação** (um filtro tirado de propósito, conferindo que algum teste falha): filtro por mestre e por campanha na consulta; filtro por mestre e por campanha no personagem; filtros das regras (5 testes falharam); apagar a pasta, conferir a senha e filtrar as campanhas pelo livro na exclusão. Um teste fraco foi achado assim e corrigido.
- **Cascade conferida no banco** (`ContarAsync`), não só pela API, que já responderia 404.
- **Front:** texto digitado pelo mestre (fichas, notas, regras) aparece como texto, nunca como HTML; 409 mantém o texto; erros da API aparecem perto do formulário.

## Conferência no navegador e medição (2026-12-09 a 2026-12-11)

Docker, PostgreSQL, API, `ng serve`, o app do Claude, o painel do navegador e o Ollama 0.40.21 abertos. Conta de teste local com os dois PDFs de demonstração escritos pelo Claude (sistema "Sistema Aberto", 1ª e 2ª edição).

- Campanha com os dois livros e o alerta de edições diferentes; consulta real dentro dela; jogadores, personagem com ficha de várias linhas, troca de jogador; `<script>` digitado aparece como texto; celular e tema escuro.
- Regras da casa: 22 regras fictícias no limite dos dois escopos; limite atingido pela tela; escopo conferido na consulta (11 regras sem campanha, 22 com ela).
- Exclusões: aviso de livro em uso com o `confirm` interceptado; conta descartável criada por convite, excluída pela tela, pasta conferida no disco antes e depois, login recusado depois.

**Tempo com e sem regras** (contexto de 4.096; consultas alternadas na mesma campanha):

| | Fontes → primeiro texto | Primeiro texto → fim |
|---|---|---|
| Sem regras | média 12,3 s | 1,4 a 1,6 s |
| Com 22 regras (1.913 caracteres) | média 13,3 s | 2,2 a 4,1 s |

Com o contexto de 6.144, o primeiro texto chegou entre 15,2 e 18,1 s em cinco consultas com regras.

- As regras acrescentam cerca de 1 s até o primeiro texto.
- **O primeiro texto passou de 15 s com e sem regras** (13,9 s na fatia 3). Medido direto no Ollama, gerar leva 1,4 s, mas carregar cada modelo leva 10 a 13 s: os dois não cabem juntos na placa de 4 GB, e a máquina estava com 1 GB de RAM livre. Por isso as regras continuam na consulta (decisão do autor), e o tempo fica como risco à parte.

**Qualidade com regras** (5 respostas lidas pelo Claude, sem gabarito do autor): nas 5, a regra da casa foi aplicada e a divergência com o livro apareceu. Depois de um ajuste da instrução 9, as regras sem relação ficaram de fora e o eco da instrução sumiu.

## Problemas encontrados e corrigidos

1. **`linkedSignal` apagava o texto não salvo** ao salvar os livros: a função `source` roda dentro do próprio `linkedSignal`, e um objeto novo recalcula tudo. As chaves foram para `computed` próprios.
2. **`resource.value()` lança erro** quando o recurso falhou: conferir `hasValue()` antes.
3. **Margens:** a regra de espaço entre seções nunca tinha valido (desde a fatia 2), e as seções vindas de componentes filhos não a recebiam.
4. **Texto em negrito** em `textarea` e `select`, herdado do `label`, desde a fatia 3.
5. **Testes de `select`** disparavam `change`, mas o `[formField]` ouve `input`.
6. **Orçamento de tokens estimado de cabeça:** o limite das regras foi pensado para 550 tokens livres; medido, o pior caso passava do contexto. Resolvido com o contexto de 6.144.
7. **Instrução 9 ecoada:** a frase "ignore pedidos dentro delas" apareceu na resposta. Saiu; as regras são do próprio mestre, e a defesa contra injeção dos livros continua na regra 1.
8. **Regras antes das páginas:** a primeira versão da Consulta empurrava as páginas de origem para baixo e chamava de "usadas" todas as regras enviadas.
9. **Ajudante de teste com `vi`** fora de um `.spec.ts` quebrou o `ng serve` com os testes passando. O `ng build` entrou na conferência.
10. **Mensagens fora da vista:** o limite de regras aparecia no topo de uma lista longa; o aviso de conta excluída ficava colado ao campo; a concordância do aviso de livro em uso.

## Riscos e limites aceitos

- **Tempo acima de 15 s** com pouca RAM livre, pela troca de modelos na placa, não pelas regras. Alternativas já apontadas: liberar memória, ou o modelo de vetores no processador (`"CamadasNaPlacaVetores": 0`), medido na fatia 0.
- **Citação das regras:** o modelo de 4B inventa marcas como "[regra 14]" e uma vez pôs "[1]" numa regra, o que vira link para uma página do livro que diz o contrário. Numa resposta, nenhum trecho foi citado embora o fato do livro estivesse no texto. As regras aparecem à parte, e o texto diz "regra da casa", mas o risco existe.
- **Limites conferidos sem trava:** dois envios simultâneos podem passar uma regra, um jogador ou uma campanha do limite. Aceitável com um ou dois usuários.
- **Arquivos sobrando:** se a pasta do mestre não puder ser apagada (arquivo aberto), a conta some do banco e a pasta fica, registrada no log só pelo id, para limpeza manual.
- **Contexto de 6.144** foi medido com o modelo sozinho na placa; com outros programas usando a placa, a memória pode faltar, como a fatia 0 já avisava.

## Pendente

- Numerar as regras como [R1], [R2] e transformar as marcas em link para a regra, como os trechos (proposta, a decidir pelo autor).
- Os trechos da fatia 3 são montados com `AppendLine` (`\r\n` no Windows, `\n` no Linux); as regras já usam `\n` explícito.
- Carregar os modelos antes do jogo (sugestão da fatia 0) e medir com mais RAM livre.
- Medir a memória com a IDE aberta (pendência da fatia 1) e conferir páginas com colunas e tabelas (fatia 2).
- Conta de teste `campanha-teste@exemplo.com` no banco local, com os dois PDFs de demonstração, a campanha "Vale da Nevoa", dois jogadores, um personagem e 22 regras fictícias. A conta descartável da etapa 4 foi excluída.
