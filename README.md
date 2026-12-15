# Assistente de Mestre de RPG

Assistente web com IA local que consulta os livros do mestre e o estado da campanha para ajudar a preparar e conduzir sessões. Auxilia, não substitui. Tudo roda no notebook, com custo zero.

Documentação: [discovery](docs/discovery.md), [domínio](docs/domain.md), [decisões (ADRs)](docs/adr/), [diário](docs/diario.md) e resultados das fatias ([0](docs/fatia-0.md), [1](docs/fatia-1.md), [2](docs/fatia-2.md), [3](docs/fatia-3.md), [4](docs/fatia-4.md), [5](docs/fatia-5.md), [6](docs/fatia-6.md), [7](docs/fatia-7.md), [8](docs/fatia-8.md)).

## O que ele faz

- **Biblioteca:** o mestre envia os PDFs dos livros, acompanha o processamento e lê o texto por página. Livros escaneados são lidos pelo OCR do Windows.
- **Consulta com citação:** perguntas sobre os livros, respondidas com livro e página de origem, que vêm do banco, e não da IA.
- **Campanha:** livros da campanha, jogadores, personagens (com a ficha lida de DOCX ou PDF), regras da casa e elementos da história.
- **Preparação:** conversa longa com a IA sobre a campanha. As ideias viram propostas, e só entra na campanha o que o mestre aprova.
- **Mesa:** durante o jogo, 2 ou 3 opções curtas quando o grupo foge do plano, e o detalhe da opção escolhida.
- **Encerramento:** o resumo da sessão vira propostas de atualização da campanha, também com aprovação do mestre.

A IA auxilia e nunca altera a campanha sozinha.

## Situação

As fatias 0 a 8 do [discovery](docs/discovery.md) estão concluídas, testadas e com o CI aprovado. A busca nos livros foi medida com um gabarito de 10 perguntas: 9 acertos, MRR 0,85. Falta a avaliação do autor com a campanha e os livros reais, num roteiro único em [docs/avaliacao.md](docs/avaliacao.md). O backup ainda não está automatizado.

## Melhorias planejadas

O sistema funciona de ponta a ponta, mas ainda há melhorias a fazer de **usabilidade** e no **uso da IA**. As listas abaixo saem dos limites registrados em cada fatia. A avaliação do autor deve confirmar, reordenar ou ampliar essas listas.

### Usabilidade

- **Espera até a primeira palavra:** na Preparação, de 14 a 25 s. A tela já mostra as fontes antes, mas a espera é longa.
- **Carregar os modelos antes do jogo, sem depender de clique:** hoje a Mesa tem o botão "Abrir a mesa". Sem ele, o primeiro pedido soma cerca de 13 s de carregamento.
- **Regras da casa citadas como [R1], com link,** como já acontece com os trechos dos livros.
- **Mostrar ao lado de cada proposta do encerramento o trecho do resumo que a justifica,** para o mestre conferir mais rápido.
- **Destacar na Mesa os elementos do plano da sessão.**
- **Ficha do personagem:** vem do arquivo como texto, sem estrutura, e tabelas e caixas podem precisar de correção à mão.
### Uso da IA

- **Personagens com mais que o nome no contexto:** hoje o grupo pesa pouco nas respostas da Preparação.
- **Aproveitar melhor o plano na Mesa** quando o grupo vai a outro lugar: o modelo prefere criar coisas novas a usar o que foi preparado.
- **Propostas que voltam:** recusadas podem reaparecer, e um acréscimo já aprovado pode ser sugerido de novo.
- **Sentido das propostas do encerramento:** a IA pode marcar como ocorrido o que não aconteceu. A API confere o formato, não o sentido.
- **Fatos do mundo real:** o modelo local de 4B erra geografia com segurança. Falta decidir se basta o modelo ou se haverá busca na web.
- **Medida repetível das respostas:** a busca tem gabarito, mas a Preparação e a Mesa não. Sem isso, não dá para saber se uma troca de modelo ou de instrução melhora.
- **Modelo:** reavaliar modelos que caibam na placa de 4 GB, sem sair do custo zero.
- **IA lendo a ficha do personagem** e foto de ficha: a decidir depois da avaliação.
- **OCR:** desenhar a página inteira antes do OCR (PDFium) se houver páginas importantes sem texto, e comparar com o Tesseract se as tabelas saírem ruins.

## Requisitos

- .NET SDK 11
- Node 26
- Docker Desktop
- Windows 10 ou mais novo para o OCR de livros escaneados, com o pacote de OCR do idioma do livro. Sem ele, o resto funciona, e o livro mostra um aviso.
- [Ollama](https://ollama.com), com os modelos usados pela IA:

```powershell
ollama pull bge-m3
ollama pull qwen3.5:4b
```

## Primeira execução

```powershell
# 1. Banco: copie .env.example para .env e troque a senha.
docker compose up -d

# 2. API: crie src/Api/appsettings.Local.json (não versionado) com a mesma senha:
#    { "ConnectionStrings": { "Banco": "Host=localhost;Port=5432;Database=assistente;Username=assistente;Password=..." } }
dotnet run --project src/Api --launch-profile https

# 3. Front-end (outro terminal), em http://localhost:4200
cd src/web
npm ci
npm start
```

As migrations são aplicadas quando a API inicia.

## Criar uma conta

O cadastro é por convite. Com o banco no ar:

```powershell
dotnet run --project src/Api -- convite criar email@exemplo.com
```

O comando mostra um link de uso único, válido por 7 dias (`--dias N` muda a validade).

## Onde ficam os livros

Os PDFs enviados ficam fora do repositório, em `%LOCALAPPDATA%\AssistenteMestre\arquivos` (ou na pasta de `Biblioteca:PastaArquivos` no `appsettings.Local.json`), com nomes gerados. O texto extraído fica no banco. Um backup precisa das duas coisas: o volume do banco e essa pasta. Por enquanto, a cópia é manual.

## IA local

A IA usa o Ollama em `http://localhost:11434`: o `bge-m3` gera os vetores dos trechos e da pergunta, e o `qwen3.5:4b` escreve as respostas da Consulta, da Preparação, da Mesa e do Encerramento. Modelos, camadas na placa de vídeo e quantidade de trechos ficam na seção `Ia` e `Consulta` do `appsettings.json` e podem ser sobrepostos no `appsettings.Local.json`.

- Com o Ollama desligado, os livros esperam na fila de preparo e continuam quando ele voltar.
- Trocar o `ModeloDeVetores` faz todos os livros serem preparados de novo.
- `"CamadasNaPlacaVetores": 0` deixa os vetores no processador: a pergunta fica mais rápida, porque os dois modelos não disputam a placa, mas usa mais RAM (medição na [fatia 0](docs/fatia-0.md)).

## Medir a busca

Com um gabarito local, fora do Git (pergunta, título do livro como aparece na biblioteca e páginas do PDF):

```json
[{ "pergunta": "Como funciona um teste?", "livro": "Meu livro", "paginas": [172] }]
```

```powershell
dotnet run --project src/Api -- avaliacao busca C:\caminho\gabarito.json --email email@exemplo.com
```

A saída tem só números: a posição da página certa em cada pergunta, os acertos entre os 6 primeiros, o MRR e se a busca mudou entre repetições.

## Testes

```powershell
dotnet test                              # unitários e integração (precisa do Docker; a IA é falsa)
cd src/web; npx ng test --watch=false    # Angular
```

## Contrato da API

O `dotnet build` gera `src/web/openapi/api.json`, e `npm run api` (em `src/web`) gera o cliente Angular em `src/app/api`. Os dois são versionados, e o CI falha se estiverem desatualizados.

## Uso sem `ng serve`

`npx ng build` (em `src/web`) compila o Angular para `src/Api/wwwroot`, e a API passa a servir o sistema em https://localhost:7218.
