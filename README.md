# Assistente de Mestre de RPG

Assistente web com IA local que consulta os livros do mestre e o estado da campanha para ajudar a preparar e conduzir sessões. Auxilia, não substitui. Tudo roda no notebook, com custo zero.

Documentação: [discovery](docs/discovery.md), [domínio](docs/domain.md), [decisões (ADRs)](docs/adr/) e resultados das fatias ([0](docs/fatia-0.md), [1](docs/fatia-1.md), [2](docs/fatia-2.md)).

## Requisitos

- .NET SDK 11
- Node 26
- Docker Desktop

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

## Testes

```powershell
dotnet test                              # unitários e integração (precisa do Docker)
cd src/web; npx ng test --watch=false    # Angular
```

## Contrato da API

O `dotnet build` gera `src/web/openapi/api.json`, e `npm run api` (em `src/web`) gera o cliente Angular em `src/app/api`. Os dois são versionados, e o CI falha se estiverem desatualizados.

## Uso sem `ng serve`

`npx ng build` (em `src/web`) compila o Angular para `src/Api/wwwroot`, e a API passa a servir o sistema em https://localhost:7218.
