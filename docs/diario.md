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

---

## Fatia 4: campanha (9 de dezembro de 2026)

### 1. Plano e decisões

| Passo | Quem | Pensamento |
|---|---|---|
| **Fatia 4: criar o plano para conversar e decidir** | Autor | |
| Plano em cinco etapas: campanha e seus livros com a consulta filtrada; jogadores e personagens; regras da casa; exclusões (livro em uso, campanha e conta); conferência e medição | Claude | Cada etapa é vertical (banco, API, testes e tela). Entram as pendências deixadas para a fatia 4: escolha de livros por campanha (fatia 3) e exclusão de conta com os arquivos do disco (fatias 1 e 2). |
| Fora da fatia: elementos da história, propostas e conversa (5), sessões (5 e 7), envio de ficha em DOCX/PDF (8) e a IA lendo ficha, anotações e história troncal (5) | Claude | Sem código antecipado. |
| **Seguir as dez recomendações do plano** | Autor | As recomendações estão nas linhas abaixo. |
| Jogador pertence à campanha, só com nome ou apelido | Claude | É o que o domínio diz ("Campanha tem jogadores") e é o mais simples. Reaproveitar jogadores entre campanhas traria mais uma tela sem necessidade com um grupo só. |
| Personagem com campos genéricos: nome, jogador, ficha atual em texto livre e história | Claude | Atributos estruturados seriam específicos de um sistema, o que o projeto proíbe. O texto livre é também o formato que a fatia 8 vai extrair. |
| Sistema e edição da campanha em texto livre, sugeridos pelos livros; alerta (sem bloqueio) quando um livro difere, comparando sem maiúsculas, acentos e espaços | Claude | A regra 3 do domínio pede o alerta. A comparação por texto pode errar, mas é só um aviso. |
| Ambientação, história troncal e anotações como três campos de texto livre, editados à mão | Claude | A IA só propõe mudanças a partir da fatia 5 (ADR 0012). Uma lista de anotações seria mais trabalho sem necessidade comprovada. |
| As regras da casa entram na consulta com campanha, num bloco marcado como dado, e aparecem como fonte separada; limite de tamanho e medição do tempo. Se passar de 15 s, recuar para só exibir | Claude | Sem isso a regra 7 do domínio ficaria descumprida até a fatia 5. O risco é o tempo, já perto do limite. |
| A consulta continua sem campanha ("Todos os livros"), com a campanha escolhida na URL | Claude | Mantém o gabarito da fatia 3 e a consulta de regras fora de campanha. |
| Exclusão de conta nesta fatia: pede a senha, apaga o banco primeiro e o disco depois, em melhor esforço | Claude | Adiada duas vezes para cá. Arquivo órfão é menos grave do que uma conta pela metade. |
| Excluir livro em uso: a API informa as campanhas que o usam e a tela avisa antes de confirmar | Claude | Regra 12. A parte das respostas antigas só vale quando houver respostas guardadas (fatia 5). |
| Controle otimista de edição com o `xmin` do PostgreSQL (409 para quem salva por último) | Claude | Duas abas editando as anotações perderiam texto sem aviso. Custa pouco. |
| Telas: "Campanhas" no cabeçalho; página da campanha com Dados, Livros, Jogadores e personagens e Regras da casa; regras da biblioteca na tela Biblioteca | Claude | |

### 2. Etapa 1: campanha, livros e consulta filtrada

| Passo | Quem | Pensamento |
|---|---|---|
| Funcionalidade `Campanhas`: tabela `campanhas` (nome, sistema, edição, ambientação, história troncal, anotações) e `livros_das_campanhas`, migration `Campanhas` | Claude | Excluir a conta, a campanha ou o livro apaga os vínculos em cascata; excluir a campanha mantém os livros. |
| Controle otimista com `uint` + `IsRowVersion()`, que o Npgsql liga à coluna de sistema `xmin`, sem coluna nova. A versão lida pela tela vira o "valor original", e o `UPDATE` sai com `WHERE xmin = …` | Claude | Uma segunda aba com a versão antiga recebe 409, e o texto salvo pela primeira fica intacto (teste de integração). |
| `ConferenciaDeEdicao`: compara sistema e edição sem maiúsculas, acentos e espaços (NFKD, que também torna "ª" em "a") e devolve as grafias originais | Claude | Função pura, com 7 testes unitários. |
| Consulta com `campanhaId` opcional: a busca híbrida filtra pelos livros da campanha (`EXISTS` em `livros_das_campanhas`), e campanha de outro mestre responde 404. Campanha sem livros avisa sem chamar a IA | Claude | O filtro por mestre continua na consulta SQL mesmo com a campanha já conferida: são duas barreiras. |
| Testes de mutação: sem o filtro por mestre na leitura da campanha, e com o filtro por campanha invertido, os testes falham | Claude | |
| Angular: lista e criação de campanhas, página da campanha (dados com sugestões de sistema e edição vindas dos livros, livros com caixas de marcação e alerta), seletor "Onde procurar" na consulta com a campanha na URL | Claude | |
| Conferência no navegador com uma conta de teste nova (`campanha-teste@exemplo.com`) e dois PDFs de demonstração escritos pelo Claude: criar, salvar, alerta de edição, consulta com o Ollama real dentro da campanha, celular | Claude | Os livros reais não foram usados. |
| A margem entre as seções nunca se aplicava, desde a fatia 2: a regra era `.conteudo > section`, mas as seções ficam dentro do componente da rota. Corrigida para `.conteudo > * > section` | Claude | Achado ao ver os dois painéis colados na página da campanha. |

Registro honesto:

- Erro do Claude: pela terceira vez, uma barra invertida escrita por *heredoc* e Python virou quebra de linha num teste do Angular. A compilação pegou, e uma varredura não achou caracteres de controle. A edição foi refeita com a ferramenta de edição.
- Erro do Claude: suposição errada sobre o `linkedSignal`. A função `source` roda dentro dele, então qualquer objeto novo da campanha o recalculava, e salvar os livros apagaria o texto ainda não salvo. Um teste escrito para esse caso falhou; o código do Angular confirmou a causa, e as chaves passaram para `computed` próprios, que comparam o valor.
- Erro do Claude: ler `resource.value()` em estado de erro lança exceção no Angular; as leituras passaram a conferir `hasValue()`.
- Erro do Claude: no teste da campanha inexistente, `instanceof Error` não reconhece o `HttpErrorResponse`, e o serviço falso devolvia o erro como se fosse uma campanha.
- Erro do Claude: a grade de Sistema e Edição tinha três colunas fixas, feitas para a biblioteca. Passou a ter uma coluna por campo.

### 3. Etapa 2: jogadores e personagens

| Passo | Quem | Pensamento |
|---|---|---|
| **Paralelizar as etapas restantes?** | Autor | |
| Recomendação de seguir em sequência: as etapas 2 a 4 mexem no mesmo `AppDbContext`, nas migrations (o *snapshot* entraria em conflito), no cliente gerado e na página da campanha; a etapa 1 ainda não tinha commit, e duas suítes de integração juntas podem esgotar a memória | Claude | A única etapa com pouca sobreposição seria a 4, e mesmo ela precisa conhecer as tabelas novas para excluir a conta. |
| **Seguir em sequência; fazer a etapa 2** | Autor | |
| Tabelas `jogadores` (só nome ou apelido) e `personagens` (nome, ficha em texto livre, história, versão pelo `xmin`), migration `JogadoresEPersonagens` | Claude | O personagem tem dois caminhos de *cascade* a partir da campanha (direto e pelo jogador): o PostgreSQL aceita; o SQL Server recusaria. |
| Endpoints aninhados em `/api/campanhas/{id}`: toda rota confere a campanha do mestre e procura jogador e personagem só dentro dela. Um personagem só pode ir para um jogador da mesma campanha | Claude | Um id válido de outra campanha, até do mesmo mestre, responde 404 ou 400. |
| 12 testes de integração (isolamento, troca de jogador, 409, *cascade* conferido direto no banco, limites, CSRF) e teste de mutação: sem o filtro por mestre e sem o filtro por campanha na leitura do personagem, 2 testes falham | Claude | O ajudante `ContarAsync` conta no banco, porque a API já responde 404 e sozinha não provaria a exclusão. |
| Angular: seção "Jogadores e personagens" na página da campanha e página do personagem; a ficha usa fonte monoespaçada para preservar colunas alinhadas com espaços | Claude | O personagem nasce com o nome e é editado na página dele, como a campanha. |
| Conferência no navegador com jogadores e ficha fictícios: criar, trocar de jogador, recarregar, `<script>` exibido como texto | Claude | |
| O texto digitado em `textarea` e `select` saía em negrito, herdado do `label`, desde a fatia 3 | Claude | Achado na captura da ficha. Corrigido na regra global. |

Registro honesto:

- Erro do Claude: os testes de `select` disparavam só `change`, mas o `[formField]` ouve `input`. No navegador os dois eventos acontecem; os testes passaram a disparar `input`.
- Erro do Claude: a seção de jogadores ficou colada ao painel de livros, porque está um nível mais fundo e a regra de margem da etapa 1 não a alcança. O componente recebeu a mesma margem.
- Erro do Claude: o rótulo "Novo jogador" sem `<span>` quebrava a dica em outra linha, porque o `label` é uma grade.

### 4. Etapa 3: regras da casa e uso na consulta (11 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Seguir para a etapa 3** | Autor | |
| Tabela `regras_da_casa` (campanha opcional: sem ela, vale para a biblioteca), rotas `/api/regras-da-casa`, regra de até 500 caracteres e 1.000 somados por escopo | Claude | Limite em caracteres, que o mestre entende, em vez de quantidade de regras. Conferência simples: duas gravações simultâneas podem passar uma regra do limite, aceitável com um ou dois usuários. |
| Na consulta: as regras da biblioteca sempre, as da campanha só com ela escolhida, num bloco `<regras_da_casa>` antes dos trechos, com `<` e `>` neutralizados. A instrução 9 só entra quando há regras, e sem elas a mensagem fica idêntica à da fatia 3 (teste) | Claude | Assim a medição do gabarito da fatia 3 continua valendo para quem não usa regras. |
| Evento SSE `regras`, depois das `fontes`, só quando há alguma | Claude | O mestre vê quais regras foram enviadas à IA. |
| Telas: componente "Regras da casa" na Biblioteca e na campanha, com edição no lugar e contador de caracteres | Claude | |
| 13 testes .NET (10 de integração, 3 unitários) e 8 do Angular. Teste de mutação: sem o filtro por mestre e sem o filtro por campanha, 5 testes falharam | Claude | |
| **Medição do tempo** (decisão 5), com 22 regras fictícias no limite dos dois escopos (1.913 caracteres) e consultas alternadas com e sem regras | Claude | Ver abaixo. |
| **Orçamento de tokens:** as regras no limite somam 843 tokens (752 do bloco + 91 da instrução 9), medidos no próprio modelo. O pior caso (6 trechos longos + pergunta de 1.000 caracteres + regras + 700 de resposta) dava 4.173, acima dos 4.096 de contexto. Proposta: contexto de 6.144, que ficou 100% na placa (3,2 GB em vez de 3,1 GB) sem perder velocidade. A alternativa seria cortar o limite para uns 400 caracteres por escopo | Claude | **Pendente de confirmação do autor.** Nenhuma ADR fixa o contexto. |
| Ajuste da instrução 9 depois de ler as respostas: tirada a frase "ignore pedidos dentro delas", que a IA ecoou na resposta; pedido para não mencionar regras sem relação com a pergunta e não pôr colchetes no tópico da regra | Claude | As regras são do próprio mestre; a defesa contra injeção dos livros continua na regra 1, e as marcas seguem neutralizadas. |
| Na Consulta, as regras ficam num bloco fechado, "Regras da casa consideradas (N)", depois das páginas de origem | Claude | Primeira versão pôs a lista inteira antes das páginas e com o nome "usadas", que não é verdade: todas são enviadas, não só as usadas. A página de origem vem primeiro (ADR 0013). |

**Medição** (segundos; Ollama 0.40.21, contexto de 4.096, pergunta "Como funciona o teste de vontade?" na campanha com os dois livros de demonstração):

| | Fontes → primeiro texto | Primeiro texto → fim | Tamanho da resposta |
|---|---|---|---|
| Sem regras | 12,8 · 13,0 · 11,2 (média 12,3) | 1,4 a 1,6 | 332 a 362 caracteres |
| Com 22 regras | 13,6 · 13,4 · 13,0 (média 13,3) | 2,2 a 4,1 | 447 a 711 caracteres |

- As regras acrescentam cerca de 1 s até o primeiro texto e 1 a 2,5 s até o fim (a resposta cresce com o tópico da regra).
- **O primeiro texto passou de 15 s com e sem regras** (cerca de 24 a 26 s no total), contra 13,9 s na fatia 3. A causa não é o código: medido direto no Ollama, gerar a resposta leva 1,4 s, mas carregar cada modelo leva 10 a 13 s, porque os dois não cabem juntos na placa e a máquina estava com 1,0 GB de RAM livre (o Windows comprimindo memória), sem cache dos arquivos dos modelos. Na fatia 3 a troca levava uns 5 s.
- Pela regra da decisão 5 (passou de 15 s, só exibir), a conclusão seria tirar as regras da IA; mas quem passa de 15 s é a troca de modelos, e tirar as regras economizaria só 1 s. **Recomendação do Claude:** manter as regras na consulta e tratar o tempo à parte (RAM livre, ou vetores no processador, como a fatia 3 já apontou).

**Qualidade** (5 respostas com regras, lidas pelo Claude, sem gabarito do autor):

- Nas 5, a regra da casa foi aplicada e a divergência com o livro apareceu (três dados contra dois). Regras da campanha relacionadas foram usadas; as sem relação ficaram de fora depois do ajuste.
- **Limitação:** o modelo insiste em "citar" as regras com marcas inventadas ("[casa 1]", "[regra 14]", "[Regra da casa]"); uma vez pôs "[1]" numa regra, o que vira link para a página do livro, que diz o contrário. Numa resposta, nenhum trecho do livro foi citado, embora o fato do livro estivesse no texto. A tela mostra as regras à parte, e o texto diz "regra da casa", mas o risco existe.
- Possível melhoria, não feita: numerar as regras como [R1], [R2] e transformar essas marcas em link para a regra, como já acontece com os trechos.

Registro honesto:

- Erro do Claude: o limite de 1.000 caracteres por escopo veio de uma estimativa de cabeça ("cerca de 550 tokens livres"), sem medir. Medido, o pior caso não cabia no contexto.
- Erro do Claude: o ajudante de teste usava `vi` do Vitest fora de um `.spec.ts` e quebrou o `ng serve`; os testes passavam. Agora o `ng build` entra na conferência.
- Erro do Claude: no script de medição, `{ regras: n, ...medicao }` sobrescreveu a contagem com o horário do evento; a tabela foi montada pela ordem das linhas.
- Erro do Claude: a mensagem de limite atingido aparecia no topo da seção, fora da tela com a lista cheia; foi para perto do formulário. O contador com tom de atenção não tinha estilo e foi corrigido.
- Pendência: os trechos (fatia 3) são montados com `AppendLine`, que usa `\r\n` no Windows e `\n` no Linux. As regras usam `\n` explícito; os trechos não foram mudados para não alterar a instrução já medida.

### 5. Etapa 4: exclusões (11 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Aprovar o contexto de 6.144 tokens, manter as regras da casa na consulta e seguir para a etapa 4** | Autor | Fecha as duas pendências da etapa 3: o critério dos 15 s não tira as regras da IA, porque o atraso vem da troca de modelos. |
| `GET /api/livros/{id}/campanhas`: campanhas que usam o livro. A Biblioteca consulta antes de confirmar a exclusão e nomeia as campanhas no aviso; se a consulta falhar, não pergunta nem exclui | Claude | Decisão 8. Excluir continua permitido: o *cascade* tira o livro das campanhas. |
| `POST /api/contas/exclusao` com a senha: confere pelo Identity com bloqueio (5 erros, como no login) e com o limitador de tentativas; apaga no banco numa transação (convites do e-mail + usuário, o resto em *cascade*), encerra a sessão e por último apaga a pasta do mestre no disco, como melhor esforço com log só do id | Claude | Decisão 7. POST em vez de DELETE com corpo, que alguns clientes descartam. Os convites saem junto porque guardam o e-mail e não servem sem a conta (decisão do Claude). |
| Página "Conta", aberta pelo e-mail no cabeçalho: o que será apagado, senha, caixa "Entendo que não dá para desfazer" e botão vermelho; depois, a tela de entrar confirma a exclusão | Claude | |
| 6 testes de integração (tudo do mestre some do banco e do disco, senha errada, bloqueio, outro mestre intacto, CSRF e anônimo, campanhas do livro) e 10 do Angular | Claude | |
| Teste de mutação: sem apagar a pasta, aceitando qualquer senha e sem filtrar as campanhas pelo livro. As duas primeiras foram pegas; a terceira não, porque nenhuma campanha do teste tinha outro livro. O teste ganhou essa campanha e passou a pegar | Claude | |
| Navegador: aviso do livro em uso com o `confirm` interceptado (nada excluído); conta descartável criada por convite local, com livro, campanha e regra; senha errada recusada; exclusão com a senha certa; pasta conferida no disco antes e depois; login da conta recusado | Claude | |

Registro honesto:

- Erro do Claude: o teste das campanhas do livro não tinha campanha com outro livro, e a mutação no filtro passou. Corrigido.
- Erro do Claude: o filtro de `sed` que deveria esconder o token do convite errou o padrão, e o token apareceu na saída do comando. Era um convite local, de uma conta descartável que já foi excluída. O comando também foi rodado duas vezes sem querer, criando um segundo convite; ele saiu com a exclusão da conta.
- Erro do Claude: o aviso com uma campanha dizia "As consultas delas"; o texto agora concorda com o número.
- Erro do Claude: o `if (false)` da mutação não compilou, porque avisos contam como erro (código inacessível).
- `app-erros-do-campo` passou a aceitar campos booleanos, para a caixa de confirmação.

### 6. Etapa 5: conferência final e documentação (11 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Seguir para a etapa 5** | Autor | |
| Conferência final no navegador com a conta de teste: lista de campanhas, página da campanha com as quatro seções, escopo das regras na consulta (11 sem campanha, 22 com ela), página da conta no celular e no tema escuro | Claude | A medição de tempo foi feita na etapa 3 e repetida com o contexto de 6.144 (primeiro texto entre 15,2 e 18,1 s, com regras e pouca RAM livre). |
| `docs/fatia-4.md` com o entregue, os testes, a medição, os problemas, os riscos e as pendências; "Situação" do CLAUDE.md atualizada | Claude | Nada commitado: commit e push só quando o autor pedir. |
| **Commit e push** | Autor | |
| Conferência do diff antes do commit (e-mail, nomes pessoais, caminhos da máquina, senhas e token de teste, nomes de arquivos de livros): nada encontrado. Commit `feat:` sem linha de coautoria, enviado para `main` | Claude | O Claude não conseguiu ver o CI (o `gh` não está autenticado nesta máquina). |
| **O CI passou** | Autor | Informado pelo autor. |

## Fatia 5: preparação (11 de dezembro de 2026)

### 1. Plano e decisões

| Passo | Quem | Pensamento |
|---|---|---|
| **Começar a fatia 5** | Autor | |
| Plano em quatro etapas: elementos da história (sem IA); conversa de preparação com histórico e contexto da campanha; propostas geradas sob pedido, com aprovação; avaliação com os casos a e b, conferência e documentação | Claude | Cada etapa é vertical. Os elementos vêm primeiro porque são o destino das propostas e já são úteis sem IA. |
| Fora da fatia: sessões e Mesa (6 e 7), propostas sobre fichas (7 e 8), alteração das anotações (nunca, regra 9) e alteração de elementos já existentes pela IA | Claude | Sem código antecipado. |
| Dez decisões propostas, com recomendação do Claude | Claude | **Pendente de decisão do autor.** O ponto mais arriscado é o contexto de 6.144 tokens: a campanha permite até 80 mil caracteres de texto, e a conversa cresce. |
| **Seguir as dez recomendações do plano** | Autor | As dez estão resumidas abaixo. |
| 1. Fora: sessões e Mesa (6 e 7), propostas sobre fichas (7 e 8), anotações alteradas pela IA (nunca) | Claude | |
| 2. Elemento da história: tipo de uma lista fixa e genérica (PNJ, criatura, local, facção, trama, outro), nome, descrição, situação (planejado ou ocorrido) | Claude | Tipos genéricos de RPG, não de um sistema. |
| 3. Contexto de cada mensagem: instrução, regras da casa, nome e sistema da campanha, ambientação e história troncal (cortadas pelo fim, com aviso), elementos em uma linha, personagens com o jogador, 4 trechos e as últimas mensagens. Anotações e fichas ficam fora | Claude | O contexto de 6.144 tokens não comporta a campanha inteira. |
| 4. Orçamento medido no modelo; se não couber em 6.144, testar 8.192 e a memória da placa, com decisão do autor | Claude | Erro de estimativa da fatia 4. |
| 5. Busca só com a mensagem atual | Claude | A reformulação foi descartada na fatia 3. |
| 6. Instrução própria de criação, com "Dos livros", "Da campanha" e "Sugestão" | Claude | Regra 6 do domínio e ADR 0013. |
| 7. Propostas sob pedido, numa segunda chamada com saída JSON: novo elemento ou acréscimo ao fim da ambientação ou da história troncal (ADR 0015) | Claude | Acrescentar não conflita com edições do mestre. |
| 8. Aprovação numa transação, com edição antes; recusadas ficam registradas | Claude | |
| 9. Conversas, mensagens e fontes guardadas; a fonte copia título e página, e o trecho fica nulo quando o livro sai (regra 12); resposta interrompida é salva como tal | Claude | |
| 10. Telas: Preparação na campanha, seções "Elementos da história" e "Propostas pendentes" | Claude | |

### 2. Etapa 1: elementos da história (11 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| Tabela `elementos_da_historia` (migration `ElementosDaHistoria`): tipo e situação como texto, nome até 200 caracteres, descrição até 5.000, versão pelo `xmin`, *cascade* com a campanha. Até 200 elementos por campanha | Claude | Tipo e situação como texto, como a situação do livro: o banco fica legível e reordenar o enum não corrompe dados. |
| Rotas em `/api/campanhas/{id}/elementos` (listar, criar, alterar com 409, excluir), sempre conferindo a campanha do mestre primeiro e procurando o elemento só dentro dela | Claude | Mesmo padrão dos jogadores. `EnumDataType` recusa um número fora da lista (`"tipo": 99`), que o conversor de enum aceitaria. |
| A lista vem ordenada por tipo e nome, comparando em pt-BR no C#, sem diferenciar maiúsculas | Claude | A ordem alfabética do PostgreSQL depende da *collation* do banco; assim fica igual no notebook e no CI. |
| 15 testes de integração. Teste de mutação: sem o filtro por campanha ao alterar e sem a conferência do mestre ao listar, 2 testes falharam | Claude | |
| Seção "Elementos da história" na página da campanha, entre jogadores e regras: agrupada por tipo, sem grupos vazios; edição no lugar com tipo, nome, situação e descrição; o novo elemento nasce planejado e mantém o tipo escolhido para o próximo | Claude | A situação só aparece na edição: o que ainda não foi jogado não é fato (regra 8). |
| 9 testes do Angular, `ng build` sem erros | Claude | |
| Navegador, na conta de teste: quatro elementos fictícios em três tipos, edição para "Ocorrido" persistida depois de recarregar, `<script>` como texto, celular sem rolagem lateral e tema escuro | Claude | |

Registro honesto:

- Uma API e um `ng serve` de uma sessão anterior continuavam abertos e travavam a compilação. O autor autorizou encerrar a API; o `ng serve` antigo ainda ocupa a porta 4200, e o desta sessão subiu na 4201.

### 3. Etapa 2: conversa de preparação (11 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Seguir para a etapa 2** | Autor | |
| Tabelas `conversas`, `mensagens` e `fontes_das_mensagens` (migration `Preparacao`). A fonte copia título do livro, página e posição do trecho; o livro fica nulo quando é excluído (*SET NULL*), e a mensagem continua mostrando de onde veio. Até 100 conversas por campanha e 200 mensagens por conversa | Claude | Decisão 9 e regra 12: a conversa é história da campanha e não pode sumir com o livro. |
| Rotas em `/api/campanhas/{id}/conversas` (listar, criar, abrir, renomear, excluir) e o envio de mensagem por SSE, como a consulta: pedido do mestre, fontes, regras, avisos, texto e fim. A resposta é guardada como completa, falha ou interrompida; sem texto, não é guardada | Claude | Quem fecha a aba no meio não perde o que já chegou. |
| Instrução de criação própria (`InstrucoesDePreparacao`): três partes, "Dos livros", "Da campanha" e "Sugestão"; só a primeira cita trechos. Ambientação e história troncal cortadas pelo começo (fica o mais recente), elementos mais recentes primeiro, personagens só pelo nome, últimas mensagens sem os números de citação antigos, tudo com aviso ao mestre do que ficou de fora | Claude | Decisões 3 e 6. Números de citação antigos apontariam para trechos que não estão mais no contexto. |
| O cliente do Ollama passou a registrar no log os tokens do prompt e da resposta e avisa quando o contexto enche | Claude | A decisão 4 pede medida, não estimativa. O log só tem números, nunca texto. |
| 11 testes de unidade da montagem e 16 de integração das conversas. Teste de mutação: sem a conferência do mestre, sem o filtro da campanha e sem guardar a interrompida, um teste falhou em cada caso | Claude | |
| Telas: botão "Preparar com a IA" na campanha, lista de conversas e conversa com envio, "Parar", renomear e excluir. A conversa nova ganha o começo do primeiro pedido como título | Claude | |
| Medição com a IA real (qwen3.5:4b, contexto de 6.144), no pior caso montado com dados fictícios: ambientação de 3.035 caracteres, história de 6.100, 20 elementos, 11 regras da casa, 3 trechos e histórico cheio. Prompt entre 2.652 e 3.305 tokens; resposta de até 612; o maior total foi 3.682, 60% do contexto. Tempo: 9 a 12 s até as fontes e 23 a 25 s até a primeira palavra; resposta completa entre 28 e 36 s | Claude | Cabe em 6.144 com folga, sem precisar decidir 8.192. A espera até a primeira palavra é longa, mas a tela mostra fontes e avisos antes. |
| Qualidade observada: o modelo raramente pôs os números `[n]` e às vezes pôs regras da casa em "Dos livros". A instrução ganhou um exemplo de tópico com número e a frase de que regras da casa vão em "Da campanha"; depois do ajuste, as regras da casa saíram de "Dos livros", mas os números continuaram faltando ("fato 1", "fato 2"). Sem nenhuma citação, a tela não marca as fontes como "Não citada" e pede para conferir nas páginas | Claude | As páginas continuam vindo do banco (ADR 0013); o que falta é a ligação de cada frase ao trecho. Fica para a avaliação da etapa 4. |
| Navegador: lista e conversa, avisos, páginas de origem, "Parar" no meio (tela e banco com a resposta "interrompida" e as 3 fontes), parada antes do texto (nada guardado), celular sem rolagem lateral | Claude | |
| 206 testes no .NET e 145 no Angular, `ng build` sem erros | Claude | |

Registro honesto (erros do Claude):

- O teste de "sair no meio" usava `PostAsJsonAsync`, que espera a resposta inteira, e travava; passou a ler só os cabeçalhos.
- Importei uma função `mensagemDeErro` que não existia; o `ng serve` ficou preso nesse erro mesmo depois da correção e precisou ser reiniciado.
- Dois testes do Angular falharam por erro meu: um procurava o primeiro botão da campanha, que passou a ser "Preparar com a IA"; outro conferia a tela antes de o cancelamento ser processado.
- Um teste antigo da Biblioteca passou a falhar com a suíte maior: trocava a resposta simulada depois de renderizar e corria contra o intervalo de 10 ms. A sequência agora é definida antes.
- Na lista de conversas, o botão cobria a introdução e a data ficava longe do título; corrigido depois de ver no navegador.
- No primeiro teste de "Parar" no navegador, contei os avisos como texto e parei antes de a IA escrever; o comportamento estava certo, o teste é que estava errado.

### 4. Etapa 3: propostas (12 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Seguir para a etapa 3** | Autor | |
| ADR 0015 (propostas sob pedido, com saída em JSON), escrita a partir da decisão 7, que o autor aceitou | Claude | Formaliza o que já estava decidido: só criar elemento ou acrescentar ao fim da ambientação ou da história troncal, nunca alterar nem apagar. |
| A interface da IA ganhou `GerarJsonAsync`: chamada sem fluxo, com o esquema JSON no campo `format` do Ollama e limite próprio de tokens (1.200) | Claude | O esquema garante o formato; o conteúdo é conferido na API. |
| `InstrucoesDePropostas`: a IA recebe as últimas mensagens da conversa (sem as marcas `[n]`), os nomes dos elementos que já existem e das propostas pendentes, e o fim da ambientação e da história troncal. A resposta é conferida item a item: tipo conhecido, texto até 2.000 caracteres, nome que não existe nem se repete, no máximo 5. JSON inválido vira zero propostas | Claude | Texto da conversa é dado, não instrução: `<` e `>` são neutralizados como na consulta. |
| Tabela `propostas` (migration `Propostas`): *cascade* com a campanha; *SET NULL* com a conversa e com o elemento criado, para o registro da decisão não sumir. Até 50 pendentes por campanha | Claude | Decisão 8: recusadas ficam registradas. |
| Rotas: gerar a partir da conversa, listar pendentes, aprovar (com edição) e recusar. Aprovar cria o elemento sempre como planejado (regra 8) ou acrescenta um parágrafo à campanha, no mesmo `SaveChanges` que marca a proposta; passar do limite do campo dá 409 sem mudar nada. A versão da proposta impede aprovar duas vezes | Claude | |
| 20 testes de unidade (leitura, montagem e acréscimo na campanha) e 13 de integração. Teste de mutação: sem o filtro da campanha ao aprovar e sem a conferência do mestre ao listar, um teste falhou em cada caso | Claude | |
| Telas: botão "Gerar propostas" na conversa (só depois de uma resposta da IA), com o resultado ("4 propostas novas") e a seção "Propostas pendentes" abaixo; a mesma seção na página da campanha, depois dos elementos. Aprovar, editar antes (tipo, nome e texto) ou recusar. Um elemento aprovado aparece na hora; um acréscimo recarrega a campanha, a menos que o formulário dela tenha alterações não salvas, quando só avisa | Claude | Recarregar apagaria o que o mestre digitou. |
| Medição com a IA real, numa conta descartável com uma campanha fictícia: pedido de propostas com 1.001 tokens no prompt e 418 na resposta, em 11 a 15 s. Formato sempre certo, nenhuma descartada; o segundo pedido não repetiu nenhum nome existente ou pendente e trouxe os dois tipos de acréscimo | Claude | Bem abaixo dos 6.144. |
| Qualidade observada: a resposta trazia três opções alternativas, e as propostas misturaram as três (um guardião que também é da facção rival) e inventaram uma facção que não estava na conversa. Na conversa, a IA copiou o texto da instrução ("Dos livros: fatos dos trechos que ajudam no pedido…") e repetiu a lista de elementos | Claude | Ficam para a avaliação da etapa 4. A aprovação do mestre é a barreira, como prevê a ADR 0012. |
| Navegador: aprovar direto, editar o tipo e aprovar, recusar, elementos atualizados na hora, acréscimo no fim da história troncal, celular sem rolagem lateral. 239 testes no .NET e 159 no Angular, `ng build` sem erros | Claude | |

Registro honesto (erros do Claude):

- O campo anulável `TipoDoElemento?` fez o gerador do OpenAPI pôr `null` no enum compartilhado, e o cliente passou a aceitar `null` também nos elementos. Corrigido na origem, com um transformador de esquema que tira o `null` das listas de enum.
- As propostas de um mesmo pedido nasciam no mesmo milissegundo, e o UUID v7 só ordena até o milissegundo: a lista saía em ordem aleatória. Um teste pegou; cada proposta ganha um milissegundo a mais.
- Usei `if (false)` num teste de mutação, que não compila com avisos tratados como erro. Refeito: tirar a conferência de "já decidida" não derruba nenhum teste, porque a versão da proposta já recusa a segunda decisão. A conferência fica como defesa extra.
- Escrevi por engano um hífen invisível (U+00AD) no nome de um teste; removido antes de rodar.
- A senha da conta de teste da fatia 4 não estava registrada; a conferência usou uma conta descartável nova (`propostas-teste@exemplo.com`), criada por convite na linha de comando.

### 5. Etapa 4: avaliação, conferência e documentação (12 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Seguir para a etapa 4** | Autor | |
| A avaliação usou um PDF de demonstração novo, de texto próprio (um termo inventado para lugar de poder, um reino espiritual e três criaturas), numa conta descartável. Os livros reais ficam para o autor, com um roteiro em `docs/fatia-5.md` | Claude | Como nas fatias 3 e 4: levar texto dos livros reais à conversa iria contra a regra de privacidade. |
| Instrução de criação reescrita: rótulos sozinhos na linha e descrições à parte; "sem trechos, não escreva a parte dos livros"; "não copie a lista de elementos" | Claude | Na etapa 3, a IA copiou a descrição da parte dos livros e a lista de elementos. |
| Caso a (cidade real, 2026, nascentes e história troncal, campanha vazia): três partes, todos os fatos dos livros com o trecho certo, termo do livro usado. Errou a geografia (rios de outra cidade ao lado de um rio local) | Claude | Risco anotado; a aprovação do mestre é a barreira. |
| Propostas do caso a: 2 de 3 pedidos vieram vazios, com itens sem texto. Reproduzido direto no Ollama, com o mesmo pedido: com `minLength` de 20 no texto, 4 de 4 pedidos vieram usáveis, mas um repetiu quatro acréscimos à ambientação. Entraram o `minLength` no esquema e um acréscimo por campo na conferência; pela API, 3 de 3 pedidos vieram usáveis | Claude | O Ollama transforma o esquema numa gramática: o tamanho mínimo impede o atalho do texto vazio. |
| As regras das propostas ganharam "não invente nomes" e "não misture opções diferentes" | Claude | Na etapa 3, uma facção inventada e um PNJ com partes de duas opções. |
| Caso b (desafios e criaturas conforme a história e o grupo, depois de aprovar um local e a história do caso a): fatos com o trecho certo, "Da campanha" usou o que foi aprovado e o marcou como planejado; não mencionou os dois personagens. Propostas: três criaturas e um acréscimo | Claude | O caminho a → aprovação → b funciona. O grupo pesar pouco fica como pendência. |
| Conferência do diff inteiro: nada de segredos, e-mails pessoais, caminhos da máquina ou trechos de livros; um comentário de código citava um termo de um RPG e foi trocado por um genérico | Claude | Regra do CLAUDE.md: nada específico de um RPG no código. |
| `docs/fatia-5.md` e a situação no `CLAUDE.md`. 100 testes unitários e 140 de integração no .NET, 159 no Angular, `ng build` sem erros | Claude | |

Registro honesto (erros do Claude):

- Para ver os arquivos novos no diff, usei `git add -N`, que mexe no índice do git sem pedir. Desfeito na hora com `git reset`; o índice estava vazio antes, e nada se perdeu.
- A API aberta pela prévia travou a compilação dos testes duas vezes; foi parada e reaberta.

### 6. Envio (12 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Commit** | Autor | |
| Conferência do diff antes do commit (segredos, e-mail ou nome pessoal, caminhos da máquina, nomes e trechos de livros): nada encontrado. Commit `feat:` `1056723`, sem linha de coautoria | Claude | |
| **Enviar** | Autor | |
| Enviado para `main` | Claude | |
| **O CI falhou**, no `dotnet restore`, antes de compilar: o NuGet passou a apontar vulnerabilidades (uma moderada e uma alta) em `Microsoft.AspNetCore.Identity.EntityFrameworkCore` e `Microsoft.Extensions.Identity.Core` 11.0.0, e o projeto trata alertas como erro | Claude | Visto com o `gh`, depois que ele ganhou login nesta máquina. Não é falha do código da fatia: localmente, os 240 testes do .NET e os 159 do Angular passaram. A correção é subir a versão desses pacotes, ainda não feita. |

Correção do registro da fatia 4: o histórico do CI mostra que as três execuções desde o commit da fatia 4 (`f175306`, `3472afe` e `1056723`) falharam pelo mesmo motivo; a última aprovada foi a da fatia 3, em 10 de dezembro. A linha "O CI passou", informada pelo autor na fatia 4, não corresponde ao que o GitHub mostra; fica como estava, e o `CLAUDE.md` foi corrigido.

### 7. Correção do CI (12 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Corrigir aqui** (subir a versão dos pacotes de Identity) | Autor | |
| Os dois avisos (CVE-2026-136581, moderado, e CVE-2026-133289, alto) são de negação de serviço no ASP.NET Core 11.0.0, corrigidos na 11.0.1. `Microsoft.AspNetCore.Identity.EntityFrameworkCore` subiu para 11.0.1, o que traz junto o `Microsoft.Extensions.Identity.Core` 11.0.1 | Claude | Mudança mínima: só o pacote apontado. Os outros pacotes 11.0.0 não têm aviso. |
| Restore forçado (`--force-evaluate`, como o CI, que parte do zero) sem erros; nenhum pacote vulnerável; 100 testes unitários e 140 de integração passando | Claude | O restore local passava porque reaproveitava o resultado anterior, sem refazer a auditoria; por isso a falha só aparecia no CI. |
| O runtime do ASP.NET Core 11.0.0, instalado no notebook e no CI pelo SDK 11.0.100 do `global.json`, tem as mesmas falhas. Não derruba o build; atualizar o .NET do notebook e, depois, o `global.json` fica como pendência | Claude | Instalar o .NET na máquina é decisão do autor. |
| **Commitar e enviar** | Autor | |
| Commit `fix:` `0f54932`, sem linha de coautoria, enviado para `main` junto com o `446579e`. **O CI passou** nos dois jobs, API (.NET) e Web (Angular): a primeira execução aprovada desde a fatia 3 | Claude | Visto pelo Claude com o `gh`. |

### 8. Atualização do .NET (12 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Atualizar o .NET** (pendência da correção do CI) | Autor | |
| A versão de correção mais recente do .NET 11 é a 11.0.1 (SDK 11.0.101), de 8 de dezembro, com correções de segurança. Instalado no notebook pelo `winget` (`Microsoft.DotNet.SDK.11`), ao lado do 11.0.100; o instalador traz os runtimes 11.0.1 | Claude | Conferido no arquivo oficial de versões do .NET. O 11.0.100 ficou instalado: desinstalar é decisão do autor, e o `global.json` já não o usa. |
| `global.json` passou de 11.0.100 para 11.0.101 | Claude | O CI instala a versão exata do `global.json`; sem essa mudança, continuaria com o SDK e o runtime com falhas. |
| `Microsoft.AspNetCore.OpenApi`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.Extensions.ApiDescription.Server` e `Microsoft.AspNetCore.Mvc.Testing` subiram de 11.0.0 para 11.0.1 | Claude | Não tinham aviso, mas são do mesmo lote de correções da Microsoft. Deixá-los na 11.0.0 misturaria versões de patch sem motivo. Os pacotes do Npgsql e do EFCore.NamingConventions já estão na versão mais recente. |
| Build em Release sem avisos; nenhum pacote vulnerável, contando os transitivos; 100 testes unitários e 140 de integração passando; `openapi.json` inalterado | Claude | |
| O `src/web/angular.json` apareceu modificado (`"analytics": false`, a telemetria do Angular CLI desligada) sem que esta etapa tenha mexido nele | Claude | Provavelmente gravado pelo próprio CLI ao responder à pergunta de telemetria. Apontado ao autor em vez de incluído sem perguntar. |
| **Incluir o angular.json** no commit | Autor | |
| Diff conferido (segredos, e-mail ou nome pessoal, caminhos da máquina, nomes e trechos de livros): nada encontrado. Commit `chore:`, sem linha de coautoria, enviado para `main` | Claude | |

## Fatia 6: Mesa (12 de dezembro de 2026)

### 1. Plano e decisões

| Passo | Quem | Pensamento |
|---|---|---|
| **Começar a fatia 6** | Autor | |
| Plano em três etapas: sessões (sem IA), com data, personagens presentes e plano da noite; Mesa, com 2 ou 3 opções curtas e o detalhe da escolhida; avaliação com os casos c e d, medição do tempo e documentação | Claude | As sessões vêm primeiro porque os casos c (o plano da noite) e d (quem faltou) dependem delas. |
| Fora da fatia: resumo, encerramento e propostas a partir da Mesa (fatia 7), fichas (fatia 8) | Claude | Sem código antecipado. |
| Oito decisões propostas, com recomendação do Claude | Claude | O ponto mais arriscado é o tempo: na preparação, a primeira palavra levou de 14 a 25 s, e boa parte disso é a troca entre o modelo de vetores e o de texto. |
| **Seguir as oito** | Autor | As oito estão resumidas abaixo. |
| 1. Fora: resumo, encerramento e propostas a partir da Mesa (fatia 7), fichas (fatia 8) | Claude | A Mesa não altera a campanha; o que foi jogado entra pelo encerramento. |
| 2. Sessão com data, personagens presentes e plano da sessão em texto livre (até 1.500 caracteres); resumo e situação na fatia 7 | Claude | Ligar a sessão a elementos daria mais telas e regras; o plano da noite cabe melhor em texto. |
| 3. Presença por personagem, alterável durante a sessão | Claude | A IA raciocina sobre personagens; jogador ausente deixa os personagens dele ausentes. |
| 4. Conversa da Mesa nas tabelas `conversas` e `mensagens`, com as colunas `modo` e `sessao_id`; uma conversa de Mesa por sessão | Claude | O domínio já prevê o modo da conversa. As rotas da preparação passam a filtrar pelo modo, com teste. |
| 5. Todo pedido na Mesa vira 2 ou 3 opções curtas em JSON (esquema do Ollama); clicar numa pede o detalhe, em fluxo | Claude | Formato garantido, opções como botões e um único jeito de usar a tela. |
| 6. Mesa sem busca nos livros por padrão; perguntas de regra vão para a Consulta | Claude | Sem busca, não há troca entre o modelo de vetores e o de texto. Sem fonte, a resposta é sugestão (ADR 0013). |
| 7. Botão "Abrir a mesa" carrega o modelo de texto e o mantém na memória durante o jogo | Claude | Pendência da fatia 0: carregar os modelos antes do jogo. |
| 8. Contexto enxuto e próprio da Mesa, com meta de opções em até 15 s, medida; ADR 0016 para as decisões 5 a 7 | Claude | A ADR 0015 trata só de propostas, e tirar os livros da Mesa muda uma premissa. |

### 2. Etapa 1: sessões (12 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| Tabelas `sessoes` e `presencas_nas_sessoes` (migration `Sessoes`): data (`date`), plano até 1.500 caracteres, versão pelo `xmin`, *cascade* com a campanha. A presença liga sessão e personagem; excluir o personagem o tira das sessões, e a sessão continua. Até 300 sessões por campanha e 50 personagens por sessão | Claude | Decisões 2 e 3. A presença guarda só quem está na mesa; quem falta é o resto dos personagens da campanha. |
| Rotas em `/api/campanhas/{id}/sessoes` (listar, criar, alterar com 409, excluir), sempre dentro da campanha do mestre. Personagem de outra campanha ou de outro mestre é recusado com 400, em vez de ignorado. Sem data, 400: o `DateOnly` chegaria como 01/01/0001 | Claude | A troca das presenças vai no mesmo `SaveChanges` que a sessão, e a versão da sessão protege as duas coisas. |
| A lista vem da data mais recente para a mais antiga | Claude | Na mesa, a sessão que importa é a da noite. |
| 16 testes de integração. Teste de mutação: sem o filtro por campanha ao alterar e sem a conferência do mestre ao listar, um teste falhou em cada caso | Claude | |
| Seção "Sessões" na página da campanha, depois dos jogadores: cada sessão mostra a data, quem está presente e quem falta e o plano. "Nova sessão" abre o formulário com a data de hoje e todos os personagens marcados; a edição é no lugar | Claude | Mostrar quem falta ajuda no caso d. A lista de personagens é lida de novo ao abrir o formulário, para um personagem recém-criado aparecer e já vir marcado. |
| A data de hoje e a data exibida são montadas no fuso do navegador | Claude | `toISOString()` daria o dia em UTC, que às 21h no Brasil já é amanhã; `new Date("2026-12-20")` exibiria o dia 19. Há teste para os dois casos. |
| 11 testes do Angular, `ng build` sem erros | Claude | |
| Navegador, na conta descartável da fatia 5, com dois personagens fictícios: criar com um ausente, editar a presença e conferir depois de recarregar, `<b>` como texto, celular sem rolagem lateral, nenhum erro no console. 100 testes unitários e 156 de integração no .NET, 170 no Angular | Claude | |

Registro honesto (erros do Claude):

- A legenda "Personagens presentes" ficou com outro estilo no formulário de nova sessão, porque a regra de CSS só valia dentro do cartão da sessão. Visto no navegador e corrigido.
- O navegador embutido não confia no certificado HTTPS de desenvolvimento da API; a conferência usou o `ng serve`, como nas fatias anteriores.
- Criei um convite para a conta descartável `sessoes-teste@exemplo.com` antes de ver que o navegador já estava logado na conta da fatia 5. O convite não foi usado e expira em 19 de dezembro.
- A digitação automática não altera o campo de data no navegador embutido. A troca da data foi conferida mudando o valor do campo por script; a digitação de verdade no campo fica para o autor conferir.

### 3. Etapa 2: a Mesa (12 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Seguir para a etapa 2** | Autor | |
| ADR 0016: opções em JSON sem fluxo, detalhe em fluxo, Mesa sem busca nos livros, "Abrir a mesa" com `keep_alive` longo, Mesa nunca altera a campanha | Claude | Registra as decisões 5 a 7 aprovadas pelo autor. |
| Migration `Mesa`: `conversas.modo` (padrão "Preparacao" para as conversas antigas) e `conversas.sessao_id` (única, *cascade* com a sessão); `mensagens.opcoes` (`jsonb`), `detalhe_de` e `opcao_detalhada` | Claude | Decisão 4. O detalhe aponta para as opções de onde veio, para a tela montar pedido, opções e detalhe sem adivinhar pela ordem. |
| As rotas da preparação (listar, criar, excluir e a conversa usada pelas propostas) filtram pelo modo | Claude | Sem isso, a conversa da Mesa apareceria na preparação e poderia gerar propostas. Há teste, e o teste de mutação o derruba. |
| Cliente da IA: `AjustesDaChamada` (tokens e `keep_alive`) e `AquecerAsync`, que manda uma conversa vazia ao Ollama com o mesmo `num_ctx` | Claude | Com outro `num_ctx`, o Ollama recarregaria o modelo no primeiro pedido e o aquecimento não serviria. |
| Contexto próprio e enxuto: campanha (ambientação, história troncal e elementos cortados), regras da casa, sessão (data, presentes, ausentes e plano) e os últimos 6 passos da Mesa. Tudo neutralizado, como dado | Claude | Decisão 8. Medido: de 665 a 1.156 tokens no prompt, de 6.144. |
| `POST /mesa/pedidos` devolve 2 ou 3 opções (título e resumo) pelo esquema JSON. Repetidas, curtas demais ou longas demais são descartadas; sem nenhuma válida, 502 e nada é guardado. A conversa da Mesa nasce no primeiro pedido | Claude | Guardar um pedido sem opções deixaria a Mesa com um passo sem saída. |
| `POST /mesa/opcoes/{id}/{indice}/detalhe` traz o detalhe em fluxo (SSE) e o guarda como completo, interrompido ou falho | Claude | Mesmo padrão da preparação. |
| `POST /mesa/aquecer` carrega o modelo com `keep_alive` de 2 h; pedidos e detalhes renovam esse tempo | Claude | Decisão 7. |
| 14 testes unitários das instruções e 19 de integração da Mesa. Teste de mutação: sem o filtro de modo na preparação, sem o filtro da conversa no detalhe e sem a conferência do mestre na sessão, um teste falhou em cada caso | Claude | |
| Tela da Mesa (`/campanhas/:id/sessoes/:sessaoId/mesa`), aberta pelo botão "Abrir a Mesa" de cada sessão: data, quem está e quem falta, plano recolhido, "Abrir a mesa", pedidos com as opções como botões, detalhe embaixo da opção escolhida, "Parar", segundos de espera e o link para a Consulta | Claude | Na mesa, o mestre precisa ver que a IA está trabalhando; e dúvida de regra precisa de página de origem, que a Mesa não dá. |
| 11 testes do Angular, `ng build` sem erros. 114 testes unitários e 175 de integração no .NET, 182 no Angular | Claude | |

Medição com a IA real (qwen3.5:4b), na conta descartável, com campanha, plano e PNJ fictícios:

| Passo | Tempo |
|---|---|
| "Abrir a mesa" com o modelo fora da memória | 12,8 s |
| Opções do caso c (o grupo vai ao shopping em vez da igreja do plano) | 5,2 s, 3 opções |
| Detalhe de uma opção do caso c | primeira palavra em 0,9 s, completo em 5,7 s |
| Opções do caso d (o jogador do personagem que abria a cena faltou) | 4,0 s, 2 opções |
| Detalhe de uma opção do caso d | primeira palavra em 1,0 s, completo em 6,3 s |

A meta de 15 s para as opções foi cumprida com folga, com o modelo já carregado. Na qualidade, as opções usaram os personagens presentes e as criaturas da campanha. No caso d, a IA deixou o ausente de fora e continuou do que tinha acontecido no shopping. Pontos fracos: no caso c, nenhuma opção aproveitou o PNJ e a chave do plano; os detalhes inventam PNJs e fatos novos (esperado na improvisação, mas o mestre precisa saber disso); um detalhe começou com "-O" sem espaço. A avaliação que vale é a do autor, com a campanha dele.

Registro honesto (erros do Claude):

- Os testes de integração da Mesa usavam um auxiliar `ConsultarAsync` que ainda não existia na `ApiFactory`; foi criado.
- Dois testes do Angular falharam na primeira execução porque `whenStable` não espera promessas resolvidas pelo próprio teste; foi acrescentada uma espera explícita.

### 4. Etapa 3: avaliação e documentação (12 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Commit das etapas 1 e 2** | Autor | Commit `783c4de`, sem push. |
| **Seguir para a etapa 3** | Autor | |
| [fatia-6.md](fatia-6.md) com o entregue, os testes, a medição dos casos c e d, os riscos e o roteiro de avaliação do autor | Claude | A medição usou só material fictício; a avaliação que vale é a do autor, com a campanha dele. |
| Nenhum ajuste na instrução da Mesa | Claude | No caso c, o plano pesou pouco, mas uma amostra só não justifica mudar o texto. Fica como pendente, a confirmar na avaliação do autor. |
| Situação no CLAUDE.md: fatia 6 concluída e commitada; depois, a fatia 7 | Claude | |

---

## Para decidir no plano da fatia 7

| Passo | Quem | Pensamento |
|---|---|---|
| **Há espaço para salvar a história contada e as fichas de monstros e NPCs?** | Autor | |
| A história tem espaço (história troncal, anotações, elementos planejados ou ocorridos e sessões); o resumo de cada sessão chega na fatia 7. Personagens têm ficha em texto (até 50 mil caracteres), mas PNJs e criaturas só têm nome e descrição (até 5 mil) | Claude | Na descrição, atributos e narrativa se misturam, e uma proposta da IA pode reescrever os números junto com o texto. |
| Proposta: campo opcional `Ficha`, em texto livre, nos elementos do tipo `Pnj` e `Criatura` | Claude | Texto livre, não formulário, porque cada RPG tem atributos diferentes e o código não pode ser de um sistema. |
| **Registrar para decidir no plano da fatia 7** | Autor | O encerramento é onde a ficha de um PNJ muda ("ferido", "virou aliado"). |

A decidir na fatia 7: tamanho máximo da ficha, se as propostas da IA podem alterá-la (e como mostrar a diferença ao mestre) e se ela entra no contexto da Preparação e da Mesa, que já têm orçamento de tokens medido.

---

## Fatia 7: encerramento (12 de dezembro de 2026)

### 1. Plano e decisões

| Passo | Quem | Pensamento |
|---|---|---|
| **Começar o plano da fatia 7** | Autor | A avaliação da fatia 6 com a campanha real continua pendente; o autor preferiu seguir. |
| Plano em três etapas: resumo da sessão e ficha de PNJ e criatura (sem IA); propostas do encerramento, a partir do resumo, com aprovação; resumo no contexto, avaliação, medição e documentação | Claude | O resumo vem primeiro porque é a fonte das propostas. A ficha entra na etapa 1, sem IA, porque é cadastro. |
| Conflito com a ADR 0015 apontado: ela manda todo elemento novo nascer planejado e proíbe a IA de alterar elementos existentes; o encerramento precisa marcar o que ocorreu e acrescentar o que mudou num elemento. Proposta: ADR 0017, sem apagar nada e sem reescrever texto | Claude | O que foi jogado é fato (regra 7), e a ADR 0015 foi escrita para a preparação, onde nada é fato (regra 8). |
| Nove decisões propostas, com recomendação do Claude | Claude | O risco maior é a IA ligar uma mudança ao elemento errado; por isso ela aponta o elemento por número da lista, conferido na API. |
| **Seguir as nove** | Autor | As nove estão resumidas abaixo. |
| 1. Resumo só do mestre, em texto livre, até 4.000 caracteres | Claude | O resumo é a fonte do que foi jogado; detalhar uma opção na Mesa não quer dizer que ela foi jogada. |
| 2. "Encerrada" é "tem resumo", sem coluna própria; a campanha avisa quando há sessões passadas sem resumo | Claude | Uma coluna a mais poderia discordar do resumo. O aviso ataca o risco 6 do discovery. |
| 3. A tela de encerramento mostra, só para leitura, os títulos das opções detalhadas na Mesa | Claude | Ajuda a lembrar o que aconteceu, com dados que já existem. |
| 4. Propostas novas, só no encerramento: elemento que nasce ocorrido, marcar como ocorrido, acrescentar ao fim da descrição de um elemento, além do acréscimo à história troncal | Claude | O não jogado continua planejado; nada é apagado nem reescrito. |
| 5. A IA aponta o elemento pelo número da lista ([E1]…), conferido na API | Claude | O modelo de 4B estraga UUIDs e erra a grafia dos nomes. |
| 6. Uma chamada em JSON pelo `format` do Ollama, a partir do resumo, do plano, dos presentes e dos elementos; até 8 propostas por pedido; mesma tabela `propostas`, com a sessão de origem e o elemento afetado | Claude | Uma sessão costuma mexer em mais coisas que uma conversa de preparação. |
| 7. Ficha opcional, em texto livre, só em `Pnj` e `Criatura`, até 10.000 caracteres; a lista de elementos diz só se há ficha, e a ficha vem ao abrir o elemento | Claude | A lista traz até 200 elementos de uma vez; fichas de 50 mil caracteres a deixariam pesada. |
| 8. Na fatia 7, a IA não lê nem altera a ficha; mudanças narrativas vão para a descrição | Claude | Evita uma tela de diferenças e não pesa no contexto. Rever na fatia 8. |
| 9. Só o resumo da última sessão encerrada entra no contexto: 600 caracteres na Mesa e 1.200 na Preparação, a medir | Claude | A Preparação já chega a 60% do contexto no pior caso. |
| ADR 0017 escrita: propostas do encerramento, que complementa a ADR 0015 sem mudá-la para a preparação | Claude | Decisões 4 a 6 e 8. |
| A etapa 1 junta o resumo, o aviso, a cola da Mesa e a ficha; as propostas ficam na etapa 2 | Claude | Tudo da etapa 1 é sem IA. |

### 2. Etapa 1: resumo da sessão e ficha de PNJ e criatura (12 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| Colunas `sessoes.resumo` (até 4.000) e `elementos_da_historia.ficha` (até 10.000), na migration `Encerramento` | Claude | Decisões 1, 2 e 7. Sem coluna de situação: a sessão com resumo está encerrada. |
| Rotas próprias: `GET` e `PUT .../sessoes/{id}/resumo` (com `GET .../sessoes/{id}`), e `GET` e `PUT .../elementos/{id}/ficha`, todas com a versão (`xmin`) e o 409 | Claude | O formulário da sessão e o do elemento não enviam resumo nem ficha; com rota própria, salvar data ou descrição não apaga o encerramento nem a ficha. Texto vazio reabre a sessão ou apaga a ficha. |
| A lista de elementos traz só `temFicha`, numa projeção que nem lê a ficha do banco | Claude | Decisão 7: até 200 elementos de uma vez. Preparação e Mesa já usavam projeções sem a ficha (decisão 8). |
| Mudar para um tipo sem ficha, com a ficha preenchida, dá 400 em vez de apagar a ficha | Claude | Perder a ficha em silêncio seria pior que pedir ao mestre para apagá-la antes. |
| 20 testes de integração (resumo 7, ficha 13). Teste de mutação: sem o filtro por campanha no resumo e sem a trava da troca de tipo, um teste falhou em cada caso | Claude | |
| Página "Encerrar a sessão" (`/campanhas/:id/sessoes/:sessaoId/encerramento`): quem esteve e quem faltou, o plano e os pedidos da Mesa com os títulos das opções detalhadas, recolhidos, e o resumo | Claude | Decisão 3. A Mesa aparece como lembrete, não como fato. A etapa 2 põe as propostas nesta página. |
| Na campanha: selo "Encerrada" e o resumo no lugar do plano; "Encerrar" ou "Ver o resumo"; "Abrir a Mesa" só nas sessões abertas; aviso de sessões passadas sem resumo | Claude | Decisão 2 e risco 6 do discovery. |
| Nos PNJs e criaturas, o botão "Criar ficha" ou "Ficha" abre um campo no próprio cartão; salvar recarrega a lista, porque a versão do elemento muda junto | Claude | Sem recarregar, editar o elemento logo depois daria 409. |
| 15 testes do Angular, `ng build` sem erros. Totais: 114 unitários e 195 de integração no .NET, 197 no Angular | Claude | |
| Navegador, na conta descartável da fatia 5: aviso com uma sessão passada sem resumo, encerramento com resumo fictício e conferido depois de recarregar, ficha criada, troca para "Local" recusada com a mensagem, edição sem 409 depois da ficha, `<b>` como texto, celular sem rolagem lateral, nenhum erro no console além do 400 esperado | Claude | |

Registro honesto (erros do Claude):

- Pus os testes novos das sessões fora do `describe` principal e quebrei dois textos de teste com `\n` ao gerar o arquivo por script; o compilador apontou os dois, e corrigi antes de rodar.
- A primeira tentativa de teste de mutação usou `if (false)`, que não compila por código inalcançável; troquei por uma condição que nunca vale.

Dados descartáveis criados: na campanha "Avaliação dos casos a e b" da conta `propostas-teste@exemplo.com`, a sessão de 05/12/2026 ("Sessão passada de teste."), o resumo fictício da sessão de 19/12/2026 e uma ficha fictícia no PNJ "Padre Anselmo".

### 3. Etapa 2: propostas a partir do resumo (12 de dezembro de 2026)

O autor pediu para começar a etapa 2.

| Passo | Quem | Pensamento |
|---|---|---|
| Três tipos novos de proposta (ADR 0017): novo elemento já ocorrido, marcar como ocorrido e acréscimo no elemento. A proposta ganhou `sessao_id` (migration `PropostasDoEncerramento`, com a sessão excluída a proposta fica, sem a sessão) | Claude | Decisões 4 e 5. Nada é apagado nem reescrito: o acréscimo entra no fim da descrição. |
| `POST .../sessoes/{id}/propostas`: só com a sessão encerrada (409 sem resumo), filtrando mestre e campanha. O prompt leva a história troncal (fim, até 800 caracteres), a lista numerada de elementos ([E1], [E2]...; os citados no resumo primeiro, até 2.500 caracteres, sem ficha nem anotações), quem esteve e quem faltou, o plano e o resumo, tudo como dado | Claude | A IA aponta o elemento pelo número da lista; a API traduz e confere. Nome ou id inventado não chega ao banco. |
| A leitura descarta: número fora da lista, "ocorreu" num elemento já ocorrido, acréscimo que não cabe nos 5.000 caracteres, nome repetido, a mesma mudança já pendente e mais de um acréscimo à história troncal por pedido | Claude | O mestre vê quantas foram descartadas. |
| Na aprovação, a API confere de novo: elemento excluído e acréscimo que deixou de caber dão 409, e a proposta fica pendente | Claude | Entre gerar e aprovar o mestre pode ter mudado o elemento. |
| Na página de encerramento, com a sessão encerrada: "Gerar propostas" com os segundos de espera, o resultado com as descartadas e os avisos, e a lista só com as propostas desta sessão. O rótulo traz o elemento afetado ("Marcar como ocorrido: Padre Anselmo"); marcar não tem "Editar" | Claude | Conferir o elemento é o que mais importa nesses tipos. |
| 22 testes unitários e 10 de integração novos; 8 do Angular. Teste de mutação: sem o filtro da sessão pela campanha e aceitando "ocorreu" em qualquer elemento, um teste falhou em cada caso. Totais: 136 unitários e 205 de integração no .NET, 205 no Angular; `ng build` sem erros | Claude | |
| Navegador com a IA real, numa conta descartável nova (`encerramento-teste@exemplo.com`) e uma campanha fictícia com 7 elementos, em que o resumo contradiz o plano (o grupo foi ao shopping, não à igreja). Três pedidos: 17,1 s com o modelo frio, depois 8,1 e 9,7 s; cerca de 1.020 tokens no prompt e 310 a 330 na resposta, de 6.144. Formato sempre certo; aprovação do acréscimo conferida na descrição; recusa; celular sem rolagem lateral; nenhum erro no console | Claude | Bem abaixo do contexto. |

Qualidade, com o modelo de 4B (o autor avalia com a campanha real):

- Acertos: o guarda que só existia no resumo veio como novo elemento já ocorrido, o acréscimo no padre foi certo e o segundo pedido não repetiu as pendentes.
- Erros: propôs marcar como ocorrida a igreja, justificando justamente que ela não foi visitada; inventou detalhes no texto do guarda ("ferido", "curando") e disse que ele protege a nascente; não propôs marcar o padre nem o shopping como ocorridos. A justificativa aparece para o mestre, e nada muda sem a aprovação dele.
- Depois de aprovado, o mesmo acréscimo no padre voltou a ser proposto. A causa estava no prompt: a descrição ia cortada nos primeiros 160 caracteres, e o acréscimo fica no fim. Passei a mandar o começo e o fim da descrição (com teste unitário), mas no pedido seguinte a IA repetiu o acréscimo assim mesmo. A API não tem como reconhecer um texto parecido com outro; fica para a avaliação do autor decidir se vale tratar.

Registro honesto (erros do Claude):

- O corte da descrição só no começo foi decisão minha nesta etapa e escondia da IA os acréscimos aprovados; corrigido, sem resolver a repetição.
- Errei a contagem do texto esperado no teste do corte; o teste falhou e corrigi o esperado, não o código.
- Para montar a campanha de teste pela API, o `curl` no Git Bash mandou os acentos na página de código do Windows e a API recusou o JSON; passei a enviar o corpo por arquivo UTF-8. Uma campanha de depuração foi criada e excluída.
- O Docker Desktop parou no meio da etapa; foi reiniciado (`docker desktop restart`) e o banco voltou saudável.

Dados descartáveis criados: a conta `encerramento-teste@exemplo.com` (convite local de 1 dia), com a campanha "Encerramento (teste)", dois jogadores, dois personagens, sete elementos, a sessão de 11/12/2026 com plano e resumo fictícios e as propostas geradas. A senha fica só na pasta temporária da sessão do Claude, fora do repositório.

### 4. Etapa 3: resumo no contexto e avaliação (12 e 13 de dezembro de 2026)

O autor pediu para fazer o commit da etapa 2 (commit `3872055`, sem push) e depois para começar a etapa 3.

| Passo | Quem | Pensamento |
|---|---|---|
| Só o resumo da última sessão encerrada entra no contexto, num bloco próprio com a data, pelo fim e com aviso quando é cortado: até 1.200 caracteres na Preparação e 600 na Mesa | Claude | Decisão 9. O fim é onde o grupo parou. As instruções das duas passaram a dizer que o resumo é fato. |
| Na Mesa, só conta uma sessão diferente da noite, de data até a dela e da mesma campanha | Claude | Um resumo de uma sessão futura (o mestre pode encerrar fora de ordem) não foi jogado antes. |
| A consulta fica em `SessoesEndpoints.UltimaEncerradaAsync`, usada pelas duas features | Claude | Uma regra, um lugar. |
| 4 testes unitários e 2 de integração novos; o auxiliar de resumir a sessão passou para o `ClienteApi`. Teste de mutação: sem o corte de data e sem o filtro de campanha, um teste falhou em cada caso. Totais: 140 unitários e 207 de integração no .NET, 205 no Angular (sem mudança no front) | Claude | |
| Medição com a IA real, pela API, na conta descartável da etapa 2: Preparação com resumo curto 1.002 tokens no prompt e no teto 1.186; Mesa 849 e 1.112. 1.200 caracteres custam cerca de 290 tokens, e o pior caso da fatia 5 iria de 60% para cerca de 65% do contexto | Claude | Não precisou mudar o contexto. |
| Preparação e Mesa usaram o que foi jogado (chave com Lia, padre ferido, guarda aliado) | Claude | |
| `docs/fatia-7.md` com os resultados, os riscos e o roteiro de avaliação para o autor | Claude | |

Registro honesto (erros e limites do Claude):

- Um `grep` recursivo entrou em `node_modules` e travou; parei e usei a busca do editor.
- As opções da Mesa levaram 8,7 e 7,7 s, mais que os 4 a 5 s da fatia 6. Não investiguei a causa; ficou registrado para a avaliação do autor.
- A Preparação escreveu "Dos livros" sem trechos. O problema é anterior a esta etapa e ficou só anotado.

Dados descartáveis criados: na conta `encerramento-teste@exemplo.com`, a sessão aberta de 18/12/2026 com uma rodada de Mesa, duas conversas de medição e o resumo de 11/12/2026 trocado por um texto fictício de 3.249 caracteres.

### 5. Envio (13 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Fazer o push** | Autor | |
| Conferência dos três commits da fatia 7 antes do envio (coautoria, e-mail, caminhos da máquina, senhas, nomes de livros): nada encontrado. Push para `main` (`be2040a..fddeb71`) | Claude | |
| CI aprovado nos dois jobs: API (.NET) em 2 min 4 s e Web (Angular) em 26 s | Claude | |

---

## Fatia 8: arquivos difíceis (13 de dezembro de 2026)

### 1. Plano e decisões

| Passo | Quem | Pensamento |
|---|---|---|
| **Começar a fatia 8** | Autor | As avaliações das fatias 5, 6 e 7 com o material real continuam pendentes. |
| Plano em três etapas: ficha do personagem por arquivo DOCX ou PDF (sem IA); OCR de livros escaneados; medição, avaliação e documentação | Claude | A ficha vem primeiro porque é simples e sem dependência nativa; o OCR é a parte arriscada. |
| Divergência com o `domain.md` apontada: ele lista "arquivo original" no personagem. Proposta: não guardar o arquivo | Claude | Privacidade e mínimo de dados de jogadores; as propostas alteram a ficha no sistema, nunca o arquivo. |
| Nove decisões propostas, com recomendação do Claude | Claude | |
| **Seguir as nove** | Autor | As nove estão resumidas abaixo. |
| 1. DOCX pelo Open XML SDK da Microsoft e PDF pelo PdfPig; tabelas viram linhas com colunas separadas por tabulação; `.doc` antigo não é aceito | Claude | Ler o XML do zip à mão daria menos uma dependência, mas tabelas e campos de formulário viram armadilha. |
| 2. Arquivo de até 5 MB, assinatura conferida (`PK` e `%PDF-`) e texto extraído cortado no teto da ficha (50 mil caracteres) | Claude | Um DOCX é um zip: pequeno no envio, enorme aberto. |
| 3. O arquivo original não é guardado: a extração é em memória e só o texto revisado fica no banco. `domain.md` atualizado | Claude | Ver a divergência acima. |
| 4. O envio não grava nada: devolve o texto para a revisão, e a ficha só é gravada quando o mestre salva, pela rota que já existe, com a versão | Claude | A regra 10 ("só vale depois da revisão") fica garantida pela API, sem estado pendente no banco. |
| 5. Ferramenta de OCR decidida por medição (OCR do Windows ou Tesseract), atrás de uma interface, com uma falsa nos testes; ADR 0018 com o resultado | Claude | O Windows ganhou na fatia 0 e a ADR 0011 já prende a execução ao notebook, mas complica o CI em Linux e depende do pacote de cada idioma. |
| 6. OCR só em páginas com uma imagem grande, extraída pelo PdfPig e ampliada 2x; as demais continuam sem texto, com aviso | Claude | Desenhar qualquer página exigiria o PDFium, com binário nativo. A ampliação 2x foi o ganho medido na fatia 0. |
| 7. A página guarda a origem do texto (PDF ou OCR); a citação de página lida por OCR avisa para conferir; livros já enviados ganham "Ler por OCR" em vez de reprocessamento automático | Claude | A ADR 0013 já registra que o OCR erra. |
| 8. Fora: a IA continua sem ler e sem propor mudanças nas fichas; decidir depois das avaliações das fatias 5 a 7, com ADR própria | Claude | Pede tela de diferenças e orçamento de contexto, e o risco 5 do discovery diz que aprovação errada de ficha não se desfaz. |
| 9. Fora: foto de ficha continua em "Depois"; ficha em PDF escaneado só depois da etapa 2 | Claude | |
| Riscos registrados: não há mais livro escaneado para testar (proposta: gerar um PDF só de imagens a partir de texto de licença aberta); OCR em outros idiomas depende de pacote instalado; avaliações pendentes se acumulam | Claude | |

### 2. Etapa 1: ficha do personagem por arquivo (13 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| Pacote `DocumentFormat.OpenXml` 3.5.1 (sem vulnerabilidades conhecidas) | Claude | Decisão 1. |
| `ExtratorDeFicha`: identifica o formato pela assinatura (`%PDF-`, `PK`); o formato composto da Microsoft (`.doc` antigo ou DOCX com senha) tem mensagem própria; texto limpo, linhas vazias repetidas juntadas, recusa sem texto legível e corte no teto da ficha, com aviso | Claude | Decisões 1 e 2. |
| DOCX: parágrafos, tabulações, quebras, caixas de texto e controles de conteúdo; `MaxCharactersInPart` de 20 milhões barra o zip que cresce ao ser aberto | Claude | Um DOCX de poucos KB pode ter centenas de MB de XML. |
| PDF: até 30 páginas (mais que isso é livro, que vai para a biblioteca) e, nos PDFs de formulário, os campos preenchidos ao fim ("Campos preenchidos:"), na ordem da página, com a dica do campo no lugar do nome interno | Claude | Fichas em PDF costumam ser formulários: o que o jogador digita fica nos campos, fora do texto da página, e se perderia. Não estava no plano. |
| Tabelas viram colunas alinhadas com espaços, e não com tabulação como dizia a decisão 1; células com mais de 30 caracteres não empurram a tabela | Claude | No navegador, com tabulação, "Vigor" e "Presença" caíram em colunas diferentes. A ficha usa fonte monoespaçada. |
| `POST .../personagens/{id}/ficha/leitura` (multipart, até 5 MB): confere campanha e personagem do mestre (404), lê em memória e devolve o texto, o formato, se foi cortado e quantos campos de formulário vieram. Não grava nada | Claude | Decisões 3 e 4: o arquivo não vai para o disco, e a ficha só muda pela rota de alteração, com a versão. |
| Página do personagem: "Ler a ficha de um arquivo" põe o texto no campo da ficha, pede confirmação se já houver ficha e avisa que nada foi salvo; arquivo acima de 5 MB nem vai para a API | Claude | Regra 10: o texto só vale depois da revisão, e o envio novo substitui a ficha com aviso. |
| 14 testes unitários, 7 de integração e 6 do Angular. Teste de mutação: sem o teto de caracteres do DOCX e sem o filtro do personagem pela campanha, um teste falhou em cada caso. Totais: 154 unitários e 214 de integração no .NET, 211 no Angular; `ng build` sem erros | Claude | |
| Navegador, na conta `encerramento-teste@exemplo.com`: DOCX fictício com acentos e tabela lido, salvo e conferido depois de recarregar; texto puro com nome `.docx` recusado com a mensagem; recusar a troca mantém a ficha; PDF de formulário com 2 campos; `<script>` de um campo aparece como texto; celular sem rolagem lateral; no console, só o 400 esperado | Claude | |

Registro honesto (erros do Claude):

- Rodei o `prettier --write` nos arquivos do Angular e ele reformatou linhas que eu não tinha mexido (o projeto não segue o prettier à risca); desfiz e reapliquei só as minhas mudanças.
- A API aberta no navegador travou a compilação dos testes (arquivo em uso); parei a API, rodei os testes e subi de novo.
- A tabulação nas tabelas, da decisão 1, foi proposta minha e desalinhava as colunas; trocada por espaços depois de ver a tela.

Dados descartáveis criados: na conta `encerramento-teste@exemplo.com`, a ficha fictícia salva na personagem "Lia Ventania".

### 3. Etapa 2: medição do OCR (13 de dezembro de 2026)

O autor pediu para começar a etapa 2. Tudo foi medido no notebook, com os livros locais. Na pasta temporária do Claude ficaram os textos e as imagens; no contexto e neste diário, só números.

| Passo | Quem | Pensamento |
|---|---|---|
| O Tesseract não está instalado; o OCR do Windows está, com pt-BR. Não há renderizador de PDF instalado, mas o Windows tem um (`Windows.Data.Pdf`) | Claude | Medir o Windows primeiro não exige download. |
| Desenho: renderizar páginas dos livros digitais como imagem, passar pelo OCR e comparar com o texto do próprio PDF, que serve de gabarito. Métricas: palavras e números certos, precisão e ordem de leitura | Claude | Gabarito sem trabalho manual e com a tipografia real dos livros. |
| O livro 3 (o livro básico, antes escaneado) tem em cada página uma imagem de cerca de 790 x 1.096 pixels e uma camada de texto feita por OCR. Ele é o escaneado real, mas sem gabarito; usado o indicador da fatia 0 (palavras de 4 letras ou mais que existem no vocabulário dos outros três livros) | Claude | O primeiro resultado do livro 3 (52% a 79%) comparava OCR com OCR. |

Livros digitais (livros 1, 2 e 4; páginas 31, 91 e 141; gabarito: o texto do PDF):

| Imagem | Palavras certas | Precisão | Números certos | Ordem | OCR por página |
|---|---|---|---|---|---|
| Renderizada com 850 px de largura (cerca de 100 dpi, como o escaneado) | 84% a 89% | 85% a 91% | 70% a 100% | 0,84 a 0,90 | 0,24 a 0,54 s |
| Renderizada com 1.700 px (2x) | 94,6% a 99,8% | 98,7% a 99,7% | 98,8% a 100% (82 números numa página de tabela) | 0,97 a 0,995 | 0,23 a 0,55 s |

Livro escaneado (livro 3; 9 páginas com texto entre a 21 e a 291; indicador de vocabulário, média):

| Texto | Indicador | Palavras por página | OCR por página |
|---|---|---|---|
| Camada de OCR que veio no PDF | 0,74 | igual às de 2x | |
| Windows, página renderizada 2x pelo renderizador de PDF | 0,71 | menos | 0,55 a 1,4 s |
| Windows, imagem extraída, sem ampliar | 0,77 | cerca de 60% das outras | 0,26 a 0,90 s |
| **Windows, imagem extraída e ampliada 2x (interpolação Fant)** | **0,84** (melhor que a camada nas 9 páginas) | iguais | 0,43 a 1,07 s |
| Windows, imagem extraída e ampliada 3x | 0,82 | iguais | 0,67 a 1,7 s |

Conclusões:

- Ampliar a imagem extraída 2x com interpolação de qualidade é o melhor caminho, como na fatia 0 (página 141: 0,91 aqui, 0,92 lá). Ampliar pelo renderizador de PDF piora; 3x não ajuda.
- Duas colunas saíram na ordem certa (ordem de 0,97 a 0,995 em 2x).
- Um livro de 313 páginas leva cerca de 5 minutos, em segundo plano.
- Limite: as páginas renderizadas dos livros digitais são mais limpas que um escaneado; o livro 3 é a única amostra real e não tem gabarito.

Registro honesto (erros do Claude):

- No script de medição, `$pagina` sobrescreveu o parâmetro `$Pagina`, porque o PowerShell não diferencia maiúsculas; corrigido.
- A primeira medição do livro 3 usou a página renderizada e ampliada pelo renderizador de PDF e indicava o contrário da fatia 0; o método certo é o da decisão 6 (imagem extraída).

### 4. Etapa 2: decisão e implementação do OCR (13 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| Opções para usar o OCR do Windows com o CI em Linux: API compilada para Windows (o banco do CI não sobe em Windows), biblioteca só de Windows (não se referencia de um projeto comum) ou programa auxiliar chamado como processo | Claude | O auxiliar mantém a API e o CI como estão e isola uma falha do OCR. |
| **Seguir com o Windows, sem medir o Tesseract** | Autor | |
| [ADR 0018](adr/0018-ocr-do-windows-por-processo.md): OCR do Windows num processo auxiliar, atrás de uma interface, com a imagem extraída e ampliada 2x | Claude | Decisão 5 da fatia 8, com a medição acima. |
| Programa auxiliar `src/Ocr.Windows` (Windows 10 ou mais novo): `--idioma <tag>` lê a imagem da entrada padrão, amplia 2x e escreve o texto; códigos de saída para uso errado (1), idioma sem pacote (2) e imagem inválida (3); pt-PT cai no pacote pt-BR. Fica fora da solução: a API o referencia só no Windows, sem usar o assembly, e o CI em Linux nem o vê | Claude | Assim `dotnet build` no Windows já deixa o OCR pronto, e o CI segue igual. |
| `ILeitorDeImagem` com `OcrPorProcesso` (caminho em `Biblioteca:Ocr:Executavel`, relativo à API; sem caminho ou sem o arquivo, "indisponível"; 60 s por página; o log nunca leva texto). `LeituraPorOcr`: só páginas sem texto com uma imagem que cubra ao menos metade da página; JPEG vai como está no PDF, os outros formatos viram PNG; sem auxiliar ou sem o idioma, para na primeira página e avisa | Claude | Decisão 5. Ilustrações pequenas não passam pelo OCR. |
| Livro guarda páginas para o OCR, páginas lidas (progresso durante o processamento) e o aviso; página guarda se foi lida por OCR. Migration `Ocr` | Claude | Decisão 6: a origem do texto precisa chegar até a citação. |
| `POST /api/livros/{id}/ocr` ("Ler por OCR"): devolve o livro à fila (409 sem páginas sem texto ou em processamento, 404 de outro mestre) | Claude | Para livros enviados antes do OCR ou antes de instalar o pacote do idioma. Não estava no plano. |
| A marca de OCR vai do trecho encontrado às fontes da consulta, da preparação e da conversa guardada (pela página atual, como o texto) | Claude | Decisão 6. |
| Tela: progresso "Lendo por OCR: x de y páginas", aviso com quantas páginas vieram do OCR e o pedido de conferir no PDF, aviso do OCR, botão "Ler por OCR" quando o OCR nunca rodou ou deixou aviso; no leitor e em cada fonte lida por OCR, o aviso para conferir no PDF | Claude | Decisão 6. |
| Testes: OCR falso que "lê" o comentário de JPEGs mínimos montados nos testes (nenhuma imagem versionada); 9 unitários da leitura e do extrator, 2 do livro, 4 do auxiliar (os 2 que chamam o auxiliar de verdade são pulados fora do Windows), 4 de integração e 8 do Angular. Mutações: sem parar no idioma sem pacote, sem a área mínima da imagem, oferecendo "Ler por OCR" sempre e relançando a escrita quebrada no auxiliar; um teste falhou em cada caso. Totais: 386 no .NET e 219 no Angular; `ng build` sem erros | Claude | |
| De ponta a ponta com o auxiliar real, numa conta de teste local nova (`ocr-teste@exemplo.com`): PDF de 10 páginas montado no scratchpad com as imagens do livro escaneado, sem camada de texto; 9 páginas lidas em cerca de 8 s, pronto para consulta em 24 s; o texto gravado é idêntico, palavra por palavra, ao da medição a 2x (indicador médio de 0,84); a página que é só imagem ficou sem texto. Na tela, aviso da biblioteca e do leitor conferidos | Claude | O livro escaneado de verdade já tem camada de texto e não passaria pelo OCR; por isso, o PDF montado. |
| Mesmo PDF como espanhol (sem pacote neste Windows): primeiro veio "O OCR falhou em 10 páginas" no lugar do aviso do idioma; corrigido, veio o aviso certo e o botão "Ler por OCR" | Claude | Ver o erro abaixo. |

Registro honesto (erros do Claude):

- O auxiliar confere o idioma antes de ler a imagem e sai na hora; a API tratava a escrita quebrada ("pipe finalizado") como erro e perdia o código de saída. Os testes com o OCR falso não pegavam isso; só o teste de ponta a ponta pegou. Corrigido (a escrita quebrada é ignorada e vale o código de saída), com um teste que usa o auxiliar de verdade.
- "Ler por OCR" mantinha o aviso e a contagem anteriores até a primeira página nova, e a tela mostrava o aviso velho durante a leitura; agora o livro limpa os dois ao voltar para a fila.
- A API aberta no navegador travou de novo a compilação dos testes; parei, testei e subi de novo.

Ainda não conferido: a compilação no CI em Linux (o auxiliar fica fora por condição no projeto da API) e a marca de OCR numa consulta na tela, com o Ollama (coberta por teste de integração).

Dados descartáveis criados: a conta local `ocr-teste@exemplo.com` com dois livros de teste (o PDF montado, em português e em espanhol). A sessão do navegador saiu da conta `encerramento-teste@exemplo.com` e entrou nesta.

### 5. Etapa 3: efeito do OCR na busca e documentação (13 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Começar a etapa 3** | Autor | |
| CI das etapas 1 e 2 aprovado depois do envio; a compilação em Linux funciona sem o auxiliar | Claude | Era o ponto não conferido da etapa 2. |
| O livro do gabarito da fatia 3 é o livro 3, o escaneado com camada de OCR antiga (identificado pelo tamanho do arquivo, sem exibir título nem nome) | Claude | Isso dá o gabarito que faltou na medição da etapa 2. |
| Cópia do livro 3 só com as imagens escaneadas, sem a camada de texto, montada na pasta temporária. Original e cópia enviados à conta de teste local, cada um sozinho, com o mesmo título; comando de avaliação com 3 repetições | Claude | Mesmas imagens, mesmas páginas e mesmas perguntas: muda só a origem do texto. |
| Original: 9 de 10, MRR 0,83, 16 páginas sem texto. OCR novo: 9 de 10, MRR 0,85, 22 páginas sem texto; 287 s de extração e OCR e 57 s de indexação | Claude | A busca não piora com o OCR novo. |
| Das 6 páginas a mais sem texto, 5 tinham de 1 a 44 palavras na camada antiga; uma tinha 154, e o OCR devolveu 11 letras. Causa não investigada | Claude | Ver a imagem traria o livro ao contexto. |
| Livro de teste e cópia do gabarito apagados depois da medição | Claude | Não deixar texto do livro duplicado no banco nem na pasta temporária. |
| [fatia-8.md](fatia-8.md) com o entregue, os testes, a medição, os riscos e o roteiro de avaliação do autor | Claude | |

---

## Avaliação do autor com o material real (14 de dezembro de 2026)

| Passo | Quem | Pensamento |
|---|---|---|
| **Pergunta: em que ponto podemos melhorar o projeto** | Autor | |
| Revisão do projeto: avaliações das fatias 5 a 8 pendentes, backup sem implementação, README parado na fatia 3, sem demonstração nem vídeo, endpoints grandes, sem teste de ponta a ponta no navegador, sem medida repetível das respostas da IA. Recomendação: avaliar antes de construir mais | Claude | Quatro fatias seguidas sem uso real; o risco 1 do discovery (modelo fraco para cocriar) continua aberto. |
| **Começar pelas avaliações pendentes** | Autor | |
| [avaliacao.md](avaliacao.md): os quatro roteiros juntados num ciclo da campanha real (encerrar a última sessão, preparar a próxima, Mesa, arquivos e consulta), com uma tabela de anotação e o que cada resultado decide | Claude | Os roteiros se sobrepunham: o da fatia 7 já pedia preparação e Mesa depois do encerramento. Um ciclo só dá menos trabalho e testa a continuidade entre as etapas. |
| A tabela preenchida fica em `docs/avaliacao-local.md`, fora do Git | Claude | Pode ter detalhes da campanha real. |
| **Fazer o backup** | Autor | |
| Levantamento: as ADRs 0009 e 0011 exigem cópia para fora do notebook do banco e da pasta dos PDFs, e nada estava implementado. Proposta de perguntas sobre destino, forma (script PowerShell ou comando na API) e frequência | Claude | O `pg_dump` dentro do contêiner dispensa a senha do `.env`. |
| **Pular o backup por enquanto** | Autor | O requisito do discovery continua aberto, e uma falha no notebook ainda leva a campanha. |
| **Atualizar o README, dizendo que há melhorias de usabilidade e de uso da IA a fazer** | Autor | |
| README: o que o sistema faz, situação (fatias 0 a 8, busca 9 de 10 e MRR 0,85, avaliação pendente, backup manual), links para todas as fatias e para o roteiro de avaliação, requisito do Windows e do pacote de idioma para o OCR, e a seção "Melhorias planejadas" com as listas de usabilidade e de IA | Claude | As listas saem só das pendências e dos riscos registrados nas fatias 3 a 8; a avaliação do autor deve confirmar ou reordenar. O README estava parado na fatia 3. |
| **Tornar o repositório público** | Autor | |
| Auditoria dos 34 commits antes de mudar a visibilidade: sem segredos, e-mail pessoal, PDFs, fichas ou caminhos da máquina. Os documentos citavam os títulos dos livros comerciais de teste, o cenário e a cidade dos exemplos | Claude | Público, isso mostraria quais livros comerciais o autor tem. Nada foi mudado antes da decisão. |
| **Generalizar antes de tornar público** | Autor | |
| Títulos dos livros viraram "livro do jogador", "suplemento A e B" e "livro básico"; termos do cenário, "reino espiritual", "lugares de poder" e afins; a cidade, "cidade brasileira real". Cerca de 40 linhas, quase todas na fatia 0 | Claude | O sentido das medições foi mantido. Os textos fictícios dos testes já eram genéricos. |
| `git filter-branch` aplicou as trocas aos Markdown de todos os commits, com `core.autocrlf` desligado e um branch local de backup. Conferido: nenhum termo em nenhum commit, só Markdown alterado, autores, datas e mensagens idênticos | Claude | Editar só a versão atual deixaria o texto no histórico. Todos os hashes mudaram, então os citados neste diário (por exemplo, nos envios) são os antigos. |
| Opções de envio: repositório novo, sem commits antigos nem registro de force push, ou force push no atual. Commits substituídos continuam acessíveis por hash no GitHub, e a página de atividade de um repositório público pode expor os force pushes | Claude | Recomendado o repositório novo. |
| **Force push no repositório atual**, aceitando o risco dos commits antigos | Autor | Apagá-los de vez exige pedir ao suporte do GitHub. |
| Envio com `--force-with-lease` preso ao hash que estava no GitHub; repositório tornado público; CI aprovado nos dois jobs. Sem login, os commits antigos ainda abrem pela API pública do GitHub por hash | Claude | O risco aceito, confirmado na prática. |
| **Apagar o branch de backup e o `refs/original`; depois, limpar o reflog** | Autor | |
| Branch e referências apagados; `reflog expire` e `gc --prune=now`: os commits antigos não existem mais no notebook | Claude | Só o suporte do GitHub consegue apagá-los de lá. |
| **Atualizar a situação no CLAUDE.md** | Autor | |
| Parágrafo de 14 de dezembro na Situação: roteiro único de avaliação, backup adiado, README, repositório público e o aviso sobre os hashes antigos no diário | Claude | |
