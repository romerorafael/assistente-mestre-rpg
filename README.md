# Assistente de Mestre de RPG

Assistente web com IA local que consulta os livros do mestre e o estado da campanha para ajudar a preparar e conduzir sessões. Auxilia, não substitui. Tudo roda no notebook, com custo zero.

Documentação: [discovery](docs/discovery.md), [domínio](docs/domain.md), [decisões (ADRs)](docs/adr/) e resultados das fatias ([0](docs/fatia-0.md), [1](docs/fatia-1.md), [2](docs/fatia-2.md), [3](docs/fatia-3.md)).

## Requisitos

- .NET SDK 11
- Node 26
- Docker Desktop
- [Ollama](https://ollama.com), com os modelos da consulta:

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

Os PDFs enviados ficam fora do repositório, em `%LOCALAPPDATA%\AssistenteMestre\arquivos` (ou na pasta de `Biblioteca:PastaArquivos` no `appsettings.Local.json`), com nomes gerados. O texto extraído fica no banco. O backup precisa das duas coisas: o volume do banco e essa pasta.

## IA local

A consulta usa o Ollama em `http://localhost:11434`: o `bge-m3` gera os vetores dos trechos e da pergunta, e o `qwen3.5:4b` escreve a resposta. Modelos, camadas na placa de vídeo e quantidade de trechos ficam na seção `Ia` e `Consulta` do `appsettings.json` e podem ser sobrepostos no `appsettings.Local.json`.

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
