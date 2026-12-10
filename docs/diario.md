# Diário de construção

Registro de como o projeto está sendo construído: o que foi feito, por quê e quem fez cada parte. O projeto é desenvolvido pelo autor com a ajuda do Claude (Claude Code), assistente de IA da Anthropic.

## Papéis

| Quem | Papel |
|---|---|
| **Autor** | Define o problema, o escopo e as prioridades. Toma as decisões, questiona as propostas, testa com material real e aprova cada commit. |
| **Claude** | Propõe opções com prós e contras, aponta riscos, implementa, escreve testes e documentação e explica cada passo. Não decide sozinho o que muda o produto. |

Legenda das tabelas:

- **Autor:** pedido ou decisão do autor.
- **Claude:** proposta ou trabalho do Claude, aceito pelo autor.
- **Conjunto:** surgiu da conversa; normalmente o autor questionou e os dois chegaram à solução.

Regras combinadas (ver [CLAUDE.md](../CLAUDE.md)): uma fatia por vez, explicar o porquê de cada passo, ser crítico, nunca contradizer uma ADR sem propor outra e só fazer commit quando o autor pedir.

---

## Discovery e fatia 0 (3 e 4 de dezembro de 2026)

> Reconstruído a partir de [discovery.md](discovery.md), das [ADRs](adr/) e de [fatia-0.md](fatia-0.md). A conversa dessas sessões não está disponível, então só aparece aqui o que os registros atribuem a alguém.

| Passo | Quem | Pensamento |
|---|---|---|
| Problema e público: regras espalhadas em vários livros e criação de NPCs e histórias que trava o ritmo da sessão | Autor | O autor é o primeiro usuário e é mestre iniciante. O projeto também serve de portfólio. |
| A prioridade passa de "consultar regras" para "cocriar a história" | Conjunto | Os exemplos reais de uso que o autor trouxe eram criativos (casos a a f do discovery). |
| PostgreSQL em vez de SQL Server (ADR 0003) | Autor | Totalmente gratuito; a licença do SQL Server não estava clara. |
| Banco no Docker, pelo aprendizado, mesmo com mais RAM (ADR 0004) | Conjunto | O autor ainda não tinha confiança com Docker e quis aprender; ficou um plano B registrado. |
| IA local e risco de cocriação fraca aceito para manter custo zero (ADR 0006) | Autor | Custo zero e livros privados pesaram mais que a qualidade de uma API paga. |
| Testes da IA com livros reais, OCR do livro escaneado e perguntas próprias | Conjunto | O autor forneceu os livros, o OCR e as perguntas; o Claude montou e mediu os testes. |
| Modelo padrão `qwen3.5:4b`, com o 8B opcional | Autor | Decidido depois do teste com livros reais: o 8B esgotava a memória. |
| Resposta sempre junto da página de origem (ADR 0013) | Conjunto | Os testes mostraram a IA concluindo errado com citações verdadeiras: é redução de danos, não solução. |

---

## Fatia 1: base e login (4 de dezembro de 2026)

Resultado técnico completo em [fatia-1.md](fatia-1.md).

### 1. Entender a fatia e montar o plano

| Passo | Quem | Pensamento |
|---|---|---|
| Pedido para explicar a fatia 1 e o plano | Autor | |
| Plano em 10 passos, com riscos | Claude | A fatia não entrega nada de RPG: é a "esteira" (banco, login, testes, CI) que todas as outras usam. Feita agora, é barata. |
| Avisos: o `MapIdentityApi` cria um cadastro aberto, que contradiz o convite; Testcontainers deixa os testes mais lentos | Claude | Apontar o atalho que parece bom e não serve. |

### 2. Como controlar o login

| Passo | Quem | Pensamento |
|---|---|---|
| Pergunta: e-mail e senha mais SSO, como o Firebase? | Autor | |
| Análise: o Firebase contradiz a ADR 0007, exige internet na mesa e cria duas fontes de verdade. A alternativa é o login externo do próprio Identity | Claude | Comparação com as ADRs 0007 e 0011, não com preferências gerais. |
| **SSO depois do MVP, pelo Identity, sem Firebase** | Autor | Mantém a fatia pequena; está registrado na lista "Depois" do discovery. |
| **Convites pela linha de comando** (entre duas opções propostas) | Autor | Não há tela de administração no MVP, e a linha de comando serve também para os convites seguintes. |
| Pergunta: vamos usar mensageria? Resposta: não, pela ADR 0009 | Autor e Claude | O processamento em segundo plano fica na própria API. |

### 3. Implementação, passo a passo

Feita pelo Claude e explicada a cada passo; as escolhas técnicas abaixo foram propostas pelo Claude dentro das ADRs.

| Passo | Escolha e porquê |
|---|---|
| Estrutura | `Directory.Packages.props` para que as versões não divirjam entre projetos; `global.json` para que o CI use o mesmo SDK. |
| Banco | Porta só em `127.0.0.1` (o notebook vai para a mesa, numa rede Wi-Fi) e senha no `.env`, fora do Git. |
| Identity | Sem tabelas de papéis; chave `Guid`; `snake_case` para o SQL manual da busca híbrida (fatia 3); senha longa em vez de símbolos (NIST). |
| Convite | Só o hash do token no banco. O uso é marcado por um `UPDATE` condicional, porque ler, conferir e salvar deixaria dois cadastros simultâneos passarem. |
| CSRF | Padrão `XSRF-TOKEN`, que o Angular já entende; o token é ligado ao usuário e renovado depois de entrar ou sair. |
| Testes | Unitários para as regras e integração com um PostgreSQL real descartável, porque é ali que estão os riscos (cookie, transação, CSRF). |
| Front-end | Cliente gerado pelo OpenAPI (ADR 0008), proxy no desenvolvimento e a API servindo o build no uso real. |
| CI | Falha se o contrato ou o cliente gerado estiverem desatualizados. |

### 4. Problemas que os testes revelaram

Todos foram encontrados pelo Claude ao testar e corrigidos antes do commit. O registro serve de aprendizado:

1. **A ordem dos middlewares importa.** Por causa dela, o token CSRF não era entregue nas respostas 401 e os arquivos `.js` voltavam como `index.html`. O segundo ganhou um teste que falha sem a correção.
2. **O build dependia do banco**, porque a geração do OpenAPI executava as migrations. Teria quebrado no CI.
3. **O .NET 11 gera OpenAPI 3.2**, e o gerador do Angular só lê até a 3.1. É o risco de versões novas previsto na ADR 0002.
4. **A configuração era lida cedo demais**, e os testes teriam rodado contra o banco de desenvolvimento.

### 5. Signal Forms

| Passo | Quem | Pensamento |
|---|---|---|
| Pergunta: por que não usar signals? | Autor | |
| Signals já eram usados no estado; só os formulários usavam Reactive Forms. O motivo dado ("Signal Forms ainda são recentes") estava **errado**: a versão instalada marca a API como estável desde o Angular 22.0 | Claude | Conferido no código do pacote; a suposição foi corrigida, não defendida. |
| **Trocar para Signal Forms** | Autor | Consistência com o resto e o padrão definido antes dos formulários grandes da fatia 4. |
| Erros da API presos ao campo e erros gerais fora do formulário, para não bloquear uma nova tentativa | Claude | Comportamento conferido na implementação do Angular e protegido por um teste de mutação. |

### 6. Registro honesto

- Ao tentar validar o YAML do CI, o comando `python` instalou o Python 3.15.2 no notebook sem que isso fosse pedido. O autor foi avisado.
- A memória livre ficou em 1,28 GB com a pilha da fatia 1 aberta, sem IDE e sem modelo de IA carregado. É um risco para as próximas fatias.

### 7. Fechamento

| Passo | Quem |
|---|---|
| Pedido de commit e de criar este diário | Autor |
| Commit da fatia 1 | Claude, a pedido do autor |
| Push para o GitHub | Claude, a pedido do autor |
| Conferência do CI na aba Actions (aprovado na primeira execução) | Autor |

Pendente: medir a memória com a IDE aberta.

### 8. Identidade visual

| Passo | Quem | Pensamento |
|---|---|---|
| **Refatorar o front com a skill frontend-design para fechar a fatia 1** | Autor | |
| Crítica do estilo anterior: creme com vinho e sombra cinza padrão, a combinação que a skill aponta como visual genérico | Claude | Partir do que existia, não de uma tela em branco. |
| Restrições do projeto aplicadas ao design: fontes servidas localmente, sem CDN (ADR 0011), e nada de pergaminho ou fantasia medieval, porque o código não pode ser de um RPG específico | Claude | O design também precisa respeitar as ADRs e as regras. |
| Direção proposta: papel mineral e tinta azul-ardósia, destaque verdete, Literata nos títulos e Atkinson Hyperlegible na interface, e modo escuro automático para a mesa à noite | Claude | Cada escolha tem relação com o uso real: livros consultados com pouca luz. |
| Um único elemento marcante: a fita marcadora de página, no cartão de entrada e na marca do cabeçalho, com uma só animação (desativada com "reduzir movimento") | Claude | É o objeto que marca uma regra no livro durante o jogo; o resto fica contido. |
| Moldura comum às telas de conta (`MolduraDeConta`), para não duplicar a apresentação | Claude | |
| Conferência no navegador: desktop e celular, claro e escuro, fluxo completo com um convite de teste (`design-teste@exemplo.com`, criado no banco local) | Claude | |

Registro honesto:

- A primeira tentativa de abrir a API direto por HTTP deu erro 500, porque o antiforgery exige HTTPS. Isso é o comportamento esperado. O teste foi refeito pelo `ng serve` com proxy, como na fatia 1.
- Esse erro revelou um defeito anterior a esta etapa: quando `/api/contas/eu` falha com algo diferente de 401, a guarda de rota relança o erro e a tela fica em branco, sem mensagem.
- Nas capturas do navegador do app, a fita apareceu duas vezes "no meio da descida". O DOM mostrou que a animação tinha terminado: era só o momento da captura, não um defeito.
- Erro do Claude: um `python -` sobrou por engano no fim do comando que gravou esta seção. Ele ficou esperando entrada e foi encerrado. O texto já tinha sido gravado e nenhum arquivo foi afetado.

### 9. Tela em branco quando a API falha

| Passo | Quem | Pensamento |
|---|---|---|
| Defeito encontrado na etapa visual: um erro diferente de 401 em `/api/contas/eu` cancelava a navegação e deixava a tela em branco | Claude | |
| **Corrigir agora** | Autor | |
| As guardas desviam para `/indisponivel`, com a URL pedida em `?voltar=` | Claude | Se a API estiver fora quando o convidado abrir o link, a URL guardada evita perder o convite, que não pode ser exibido de novo. |
| "Tentar de novo" navega dentro do app, sem recarregar; só aceita caminhos internos (`/…`, nunca `//…`) | Claude | A sessão continua "não consultada" após a falha, então a guarda pergunta à API outra vez. O filtro evita um redirecionamento aberto. |
| Sete testes novos (29 no total). Teste de mutação: com a guarda antiga, os dois testes das guardas falham | Claude | Um teste só prova a correção se falhar sem ela. |
| Conferência no navegador: API desligada, link de convite, API ligada, "Tentar de novo" → volta ao cadastro com o convite | Claude | |

Registro honesto: por hábito, rodei mais um `python3 --version` sem necessidade. Ele só mostrou a versão já instalada (3.15.2).

---

## Auditoria de privacidade (4 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Verificar se algum dado privado está sendo compartilhado e tornar isso prioridade alta** | Autor | |
| Varredura de todo o histórico do Git: arquivos que já existiram, padrões de senha e token, e-mails, nomes, caminhos da máquina, livros | Claude | O que já foi enviado ao GitHub continua no histórico, mesmo que tenha sido apagado depois. |
| Resultado: nenhum segredo, livro ou trecho de livro versionado; as senhas locais só existem em arquivos ignorados | Claude | Conferido comparando os valores com o histórico, sem exibi-los. |
| Achado: os dois commits iniciais tinham o e-mail pessoal como autor; os demais usavam o e-mail `noreply` do GitHub | Claude | Reescrever o histórico é decisão do autor. |
| **Reescrever o histórico** | Autor | |
| `git filter-branch` trocou só os e-mails pessoais pelo `noreply`; conferido que conteúdo, datas e mensagens ficaram idênticos. Todos os hashes mudaram, e o envio exige `push --force` | Claude | Antes, um branch local de backup. Cópias, forks e caches que já existiam podem guardar o e-mail antigo. |
| **Enviar com force push** | Autor | |
| `git push --force-with-lease` preso ao hash que estava no GitHub; conferido no remoto que só há o e-mail `noreply`. O commit da identidade visual foi junto | Claude, a pedido do autor | O "lease" impede de apagar algo enviado por outra máquina sem ter sido visto. |
| Commit das regras de privacidade | Claude, a pedido do autor | |
| Regras de privacidade no CLAUDE.md, bloqueio de leitura de `.env` e `appsettings.Local.json` no `.claude/settings.json` e memória do Claude | Claude | Transformar o pedido em regra que vale para as próximas sessões. |

Registro honesto:

- Erro do Claude: durante a auditoria, ele exibiu o conteúdo de `appsettings.Local.json`, com a senha local do banco. O arquivo não é versionado e não saiu da máquina pelo Git, mas a senha passou pelo contexto da conversa. Por isso surgiram a regra e o bloqueio de leitura. Recomendação: trocar a senha local.
- O bloqueio vale para a ferramenta de leitura do Claude. Comandos de terminal ainda conseguem ler esses arquivos, e é a regra do CLAUDE.md que cobre esse caso.

---

## Perguntas e decisões antes da fatia 2 (4 e 5 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Vamos trabalhar com mensageria?** | Autor | |
| Não: a ADR 0009 já descartou fila externa. O processamento roda em segundo plano na API, e o estado fica numa tabela no PostgreSQL para ser retomado após um reinício | Claude | Um broker seria mais uma peça para um único usuário. Se a API sofrer, o próximo passo é um *worker* separado lendo a mesma tabela, não um broker. |
| **Rodar o Ollama em servidor externo numa etapa futura?** | Autor | |
| Tecnicamente simples (interface da ADR 0006), mas contraria as ADRs 0006 e 0011 (custo zero e privacidade). Um PC próprio na rede de casa não fere as premissas. Nuvem exigiria uma ADR nova | Claude | Ficou sem decisão: primeiro medir se o gargalo é o hardware ou a qualidade do modelo. |
| **Por que `src/` em vez das pastas `backend` e `frontend`?** | Autor | |
| Mantida a estrutura `src/` + `tests/`; o autor apagou as pastas vazias | Autor | |
| Subir API e front para ver no navegador; a pergunta de análise de uso do Angular foi recusada com `NG_CLI_ANALYTICS=false` | Claude, a pedido do autor | Privacidade: não enviar dados de uso a terceiros. |
| O livro básico agora é digital, mas o sistema precisa aceitar PDFs de imagem de outros mestres | Autor | O livro de teste é só um exemplo. |
| A fatia 2 detecta páginas sem texto, avisa o mestre e as deixa fora da consulta; o OCR fica na fatia 8. Discovery atualizado | Conjunto | O autor trouxe o requisito; o Claude propôs detectar agora e ler depois, para não juntar dois problemas difíceis numa fatia. |
| **Guardar a página do PDF e a impressa, exibindo a do PDF** (ADR 0014) | Autor | A do PDF sempre existe; a impressa pode faltar ou estar errada. |
| **Processamento em segundo plano na API**, como na ADR 0009 | Autor | |
| **O armazenamento em disco funciona quando o sistema for publicado?** | Autor | |
| Em parte: serve num servidor único com volume persistente, não em hospedagem com disco efêmero ou várias instâncias. Propostas: uma interface pequena de armazenamento com a implementação em disco, arquivo salvo com nome gerado (GUID) e o nome original só no banco, pasta por mestre, `FOR UPDATE SKIP LOCKED` na tabela de status e limites de upload | Claude | Deixar a porta aberta sem antecipar código. Os detalhes entram no plano da fatia 2. |

Registro honesto:

- O pedido de usar as pastas `backend` e `frontend` não estava registrado em nenhum documento e não foi seguido na fatia 1. Não foi possível saber se ele se perdeu entre as sessões ou foi ignorado.
- O "não" do autor durante a subida dos servidores ficou sem contexto; o Claude parou e perguntou em vez de adivinhar.

---

## Fatia 2: biblioteca (5 de dezembro de 2026)

### 1. Plano e decisões

| Passo | Quem | Pensamento |
|---|---|---|
| **Continuar para a fatia 2** | Autor | |
| Plano: tabelas `livros` e `paginas` (o "Trecho" com vetores fica para a fatia 3), armazenamento atrás de uma interface, fila na própria tabela com `FOR UPDATE SKIP LOCKED`, detecção de páginas sem texto, isolamento por mestre testado, *polling* na tela e PDFs de teste gerados no próprio teste | Claude | Nada de código antecipado da fatia 3; nenhum PDF no Git. |
| Recomendações: PdfPig 0.1.16 (.NET puro, Apache 2.0) em vez de Docnet.Core (PDFium nativo, parado); página impressa só pelos *page labels* do PDF; limite de 200 MB por arquivo e 10 livros por conta; abrir o PDF na página fica para a fatia 3; exclusão de conta fica para a fatia 4, e a de livro entra agora | Claude | Adivinhar a página impressa pelo texto errou na fatia 0. |
| **Seguir com as recomendações** | Autor | |

### 2. Página impressa

| Passo | Quem | Pensamento |
|---|---|---|
| O PdfPig não lê os *page labels*. Contagem de `/PageLabels` nos 4 PDFs locais, primeiro com `grep` e depois pelo catálogo, com o próprio PdfPig, sem ler texto: nenhum livro tem | Claude | O `grep` não enxerga catálogos comprimidos; a segunda conferência cobre esse caso. |
| **Coluna vazia por ora**; a detecção entra quando um livro a justificar | Autor | Escrever um leitor de rótulos que, nos livros de teste, nunca preencheria nada seria código antecipado. |

### 3. Construção

| Passo | Quem | Pensamento |
|---|---|---|
| Entidades, armazenamento em disco atrás de interface, migration `Biblioteca` | Claude | Nome do arquivo derivado de GUIDs: um nome enviado nunca vira caminho. |
| Processador em segundo plano com fila na tabela (`FOR UPDATE SKIP LOCKED`), retomada ao iniciar, limite de 3 tentativas e sinal para acordar no envio | Claude | Uma exceção não tratada num `BackgroundService` derruba a API inteira, por isso o laço captura tudo. |
| Endpoints com filtro por mestre em toda consulta, assinatura `%PDF-`, limites de tamanho e de quantidade | Claude | Livro de outro mestre responde 404, não 403. |
| Contrato: enums como texto e `JsonNumberHandling.Strict` | Claude | Sem isso, todo número virava `number \| string` no cliente gerado. |
| Angular: `AreaLogada`, biblioteca com Signal Forms e *polling*, leitor com `resource()` | Claude | `resource()` conferido como estável (`@publicApi 22.0`) antes de usar. |
| Testes: 20 unitários, 14 de integração e 18 no Angular; PDFs gerados em memória | Claude | |
| Teste de mutação: sem o filtro por mestre, o teste de isolamento falha | Claude | |

### 4. Conferência

| Passo | Quem | Pensamento |
|---|---|---|
| No navegador: cadastro de uma conta de teste (`biblioteca-teste@exemplo.com`, criada no banco local), envio de um PDF próprio, leitor, página sem texto, tag HTML exibida como texto, exclusão, celular e tema escuro | Claude | |
| Os 4 livros reais enviados pela API com nomes genéricos; medidos só números (páginas, tempo, acentos, glifos suspeitos, palavras grudadas, memória) | Claude | Nenhum texto de livro entrou na conversa. Os números estão em [fatia-2.md](fatia-2.md). |

Registro honesto:

- Erro do Claude: três vezes o *heredoc* do Git Bash perdeu uma barra invertida (`'\\'` virou `'\'` e `\a` virou um caractere de controle no README). A compilação pegou duas vezes, e uma varredura de caracteres de controle confirmou que nenhum ficou. Arquivos com barra invertida passaram a ser escritos pela ferramenta de edição.
- Erro do Claude: o primeiro teste de CSRF usava um cliente sem sessão, que receberia 401 de qualquer jeito. Ele passava sem provar nada e foi reescrito com um mestre logado.
- Erro do Claude: com o título vazio, o erro "escolha um arquivo" nunca aparecia. Um teste mostrou o defeito, que foi corrigido.
- Erro do Claude: os campos ultrapassavam o painel. A captura de tela mostrou o defeito, que foi corrigido.
- Erro do Claude: foram criados dois convites de teste em vez de um; o que sobrou expira em 7 dias.
- O curl do Windows não lê caminhos `/c/...` do Git Bash, por isso o envio dos livros reais foi refeito com `cygpath`.

### 5. Envio

| Passo | Quem | Pensamento |
|---|---|---|
| **Commit e push** | Autor | |
| Diff conferido (segredos, e-mail ou nome pessoal, caminhos da máquina, nomes e trechos de livros), commit e push | Claude, a pedido do autor | |

---

## Fatia 3: consulta com citação (5 de dezembro de 2026)

### 1. Plano e decisões

| Passo | Quem | Pensamento |
|---|---|---|
| **Vamos fazer a fatia 3** | Autor | |
| Plano em quatro etapas: trechos com vetores e indexação em segundo plano; busca híbrida com fusão RRF e desempate fixo, medida antes de haver IA; resposta por SSE com a "instrução com fatos" e citações `[n]` traduzidas pelo servidor para livro e página do banco; tela de consulta. Implementações falsas da IA no CI | Claude | A fatia 0 mostrou que o maior problema é a busca, então ela é medida isolada. Um trecho nunca atravessa páginas, para que a citação seja exata. |
| Fora da fatia: escolha de livros por campanha (4), histórico de conversa (5), reescrita da pergunta (só se a medição pedir) e OCR (8) | Claude | Sem código antecipado. |
| **Forma de exibir a origem (ADR 0013): trecho do banco sob cada fonte e o PDF original aberto na página pelo visualizador do navegador, por um endpoint só do dono** | Autor | Recomendação do Claude: confere a IA e a extração sem biblioteca nova. Alternativas: pdf.js ao lado (pesado) ou só o leitor de texto (não revela erro de extração). |
| **Não guardar perguntas e respostas** | Autor | Recomendação do Claude: a conversa com histórico pertence à campanha (fatia 5), e guardar agora seria mais dado sensível. |
| **Interface própria com HttpClient para o Ollama**, sem Microsoft.Extensions.AI | Autor | Recomendação do Claude: sem dependência nova e com controle de `num_gpu`, `keep_alive` e `think`. |
| **O autor escreve um gabarito local, fora do Git** (pergunta, livro e página esperada), e o Claude mede só números | Autor | Recomendação do Claude: mede a busca sem levar texto de livro à conversa. |
| Uma API e um `ng serve` da sessão anterior travavam o build. **Pode encerrar os dois** | Autor | O Claude perguntou antes de encerrar processos que não tinha iniciado nesta sessão. |

### 2. Construção

| Passo | Quem | Pensamento |
|---|---|---|
| `Pgvector.EntityFrameworkCore` 0.3.0 conferido antes de usar: declara `Npgsql.EntityFrameworkCore.PostgreSQL >= 9.0.1`, e os testes provaram que funciona com o 11 | Claude | Risco previsto na ADR 0002. A alternativa era SQL puro para a coluna de vetor. |
| Trechos com vetor sem dimensão fixa, chave (livro, página, ordem) como desempate, palavras calculadas pelo banco com o dicionário do idioma | Claude | Sem dimensão fixa, trocar o modelo não muda a tabela. |
| Indexador com a fila no banco (livro sem trechos do modelo atual, trecho sem vetor), espera com a IA desligada e reindexação ao trocar o modelo | Claude | Assim a indexação de 4 a 5 min sobrevive a reinícios sem refazer nada. |
| Interfaces `IGeradorDeVetores` e `IModeloDeLinguagem` com `ClienteOllama` (HttpClient) | Claude, pela decisão do autor | |
| Busca híbrida numa consulta SQL, com fusão RRF e desempate fixo; pergunta como consulta "OU" | Claude | Com "E", perguntas em linguagem comum quase nunca casariam. |
| Teste de mutação: sem o filtro por mestre, o teste de isolamento da busca falha | Claude | |
| Resposta por SSE: fontes antes da IA, citações traduzidas pelo servidor, sem chamar a IA quando não há trechos | Claude | ADR 0013: livro e página vêm do banco. |
| Endpoint do PDF original (só do dono, `inline`, `no-store`, `Range`) | Claude, pela decisão do autor | |
| Comando `avaliacao busca`, que mede o gabarito e mostra só números | Claude | Permite registrar o resultado sem levar texto de livro à conversa. |
| Angular: tela de consulta com leitor SSE próprio, citações como botões, fontes ao lado, "Parar"; preparo para consulta na biblioteca; PDF original no leitor | Claude | `EventSource` só faz GET, sem corpo e sem cabeçalho CSRF. |

### 3. Conferência

| Passo | Quem | Pensamento |
|---|---|---|
| Indexação dos 4 livros reais acompanhada só por contagens: 3.346 trechos em cerca de 3,5 min | Claude | |
| O painel do navegador ainda tinha a sessão da conta de teste da fatia 2, com os livros reais. O Claude saiu dela e criou `consulta-teste@exemplo.com` por convite, com um PDF de demonstração de texto próprio | Claude | Perguntar sobre os livros reais na tela traria texto deles para a conversa. Os livros reais ficam para a medição por números. |
| Perguntas com o Ollama real: fiéis ao PDF, primeiro texto em 13,9 s, fim em 16 a 18 s | Claude | Números em [fatia-3.md](fatia-3.md). |
| As primeiras respostas vieram com Markdown e citando trechos para dizer que algo não aparece; as instruções foram ajustadas. O Markdown sumiu; a citação de ausência continuou na pergunta sem resposta | Claude | Com um modelo de 4B, a instrução reduz o problema, mas não garante. O trecho continua à vista. |
| Celular, tema escuro, "Parar", PDF pelo proxy e console conferidos | Claude | |

Registro honesto:

- Erro do Claude: repetiu o erro do *heredoc* registrado na fatia 2. Uma barra invertida passou pelo shell e pelo Python e virou quebra de linha num teste do Angular. A compilação pegou, e uma varredura de caracteres de controle não achou outros casos.
- Erro do Claude: os apelidos da consulta SQL da busca seguiam o nome das propriedades (`"LivroId"`), mas o EF aplica o `snake_case` também ao resultado. Os testes pegaram na primeira execução.
- Erro do Claude: o primeiro teste do aviso de "livro em preparo" dependia de tempo e poderia falhar ao acaso. Foi reescrito antes de falhar, com um bloqueio determinístico.
- Erro do Claude: a tela aceitava pergunta só com espaços; um teste mostrou o defeito.
- Erro do Claude: o link do convite de teste apareceu na saída de um comando porque o filtro não reconheceu o formato. O convite era local e foi usado logo em seguida.
- O `curl` do Git Bash mandou "demonstração" com a codificação errada, e o livro de demonstração foi reenviado sem acento. Não é defeito da tela, que foi conferida com acentos na fatia 2.
- O painel não confia no certificado HTTPS de desenvolvimento, por isso a conferência usou o `ng serve` com proxy.

### 4. Commit

| Passo | Quem | Pensamento |
|---|---|---|
| **Commit das alterações** | Autor | |
| Diff conferido (segredos, e-mail ou nome pessoal, caminhos da máquina, nomes e trechos de livros) e commit, sem push; a medição com o gabarito fica para depois | Claude, a pedido do autor | |
| **Push** | Autor | |
| Push do commit da fatia 3 para o GitHub | Claude, a pedido do autor | Os documentos que diziam "sem push" foram corrigidos em seguida, a pedido do autor. |

### 5. Medição com o gabarito

| Passo | Quem | Pensamento |
|---|---|---|
| **Pergunta sobre o formato do gabarito** | Autor | |
| Formato, critérios das perguntas e como achar a página do PDF | Claude | |
| **Gabarito com 10 perguntas, respostas e páginas** | Autor | Escrito pelo autor, guardado fora do repositório. |
| Título real trocado pelo título da conta de teste no arquivo local; medição com 3 repetições: 7 de 10, MRR 0,62, nenhuma instável | Claude | Só números foram registrados. |
| Investigação dos 3 erros só com números de página (busca por termo no banco, sem exibir texto) | Claude | Em duas perguntas o termo aparece em outra página; com ela, ambas vão à posição 1 (9 de 10, MRR 0,82). A terceira é um erro real: termo presente em 88 páginas. A confirmação das páginas fica com o autor. |
| **Confirmação: as respostas das perguntas 6 e 8 estão nas páginas apontadas pela investigação** | Autor | |
| Gabarito local corrigido e nova medição: 9 de 10, MRR 0,82, nenhuma instável | Claude | A pergunta 10 continua fora dos 20 primeiros. |
| Duas saídas para a pergunta 10: aceitar o limite ou reformular a pergunta com a IA antes da busca | Claude | A reformulação custaria segundos numa resposta já perto do limite de 15 s. |
| **Testar a reformulação** | Autor | |
| Experimento com duas formas (termos e sinônimos; parágrafo hipotético), a reescrita somada à pergunta original na fusão RRF | Claude | Termos: 9 de 10, MRR 0,86, pergunta 10 na posição 17. Hipotético: 9 de 10, MRR 0,61, posição 19. As duas somam ~13 a 16 s por consulta. |
| Experimento descartado e código desfeito | Claude | Não resolve a pergunta 10 e passa do limite de tempo. Ficam só os números na documentação. |
