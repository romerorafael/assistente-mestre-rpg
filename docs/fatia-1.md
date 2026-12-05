# Fatia 1: base e login

Situação: **concluída em 2026-12-04**, com o CI aprovado no GitHub na primeira execução. O passo a passo de quem fez o quê está em [diario.md](diario.md).

## Entregue

- Monólito com a funcionalidade de Contas em `src/Api/Features/Contas` (ADR 0001), .NET 11 e Angular 22.3 (ADR 0002). Não foi preciso voltar ao .NET 10: todos os pacotes tinham versão para o 11.
- PostgreSQL 18 com pgvector 0.8.7 no Docker Compose, porta só em `127.0.0.1`, limite de 512 MB e senha no `.env` (ADR 0004). A extensão pgvector ainda não foi ativada.
- EF Core com `snake_case`, chaves `Guid` e migrations aplicadas ao iniciar a API.
- ASP.NET Core Identity com cookie (ADR 0007), sem tabelas de papéis:
  - Senha de 10 caracteres no mínimo, sem exigir símbolos (NIST 800-63B).
  - Bloqueio de 5 minutos após 5 erros e limite de 10 tentativas por minuto por IP no login e no cadastro.
  - Cookie `HttpOnly`, `Secure` e `SameSite=Strict`, com sessão de 7 dias renovada pelo uso.
- Proteção CSRF no padrão do Angular (`XSRF-TOKEN` / `X-XSRF-TOKEN`), exigida em todo POST da API.
- Cadastro por convite: o banco guarda só o hash SHA-256 do token. Cada convite vale uma vez, até expirar (7 dias), e só para o e-mail convidado. O uso é marcado por um `UPDATE` condicional, o que impede dois cadastros com o mesmo convite.
- Convites pela linha de comando (decisão do usuário): `dotnet run --project src/Api -- convite criar email@exemplo.com [--dias N]`.
- OpenAPI gerado no build (`src/web/openapi/api.json`), com cliente Angular gerado pelo ng-openapi-gen (ADR 0008).
- Angular sem zone.js, com estado em signals: telas de login, de cadastro (pelo link do convite) e inicial; guardas de rota; proxy para a API no desenvolvimento.
- Formulários com **Signal Forms** (`form()`, `[formField]`, `[formRoot]`), API estável desde o Angular 22.0. Erros de validação da API ficam presos ao campo e somem quando ele é editado. Erros gerais ficam fora do formulário, para não bloquear uma nova tentativa.
- A API serve o Angular compilado (`src/Api/wwwroot`) para o uso real sem `ng serve`.
- GitHub Actions: build, testes e conferência do contrato e do cliente gerado.

## Testes

| Conjunto | Quantidade | Tempo |
|---|---|---|
| Unitários .NET (regras do convite) | 14 | cerca de 2 s |
| Integração .NET (Testcontainers + PostgreSQL real) | 18 | cerca de 11 a 18 s |
| Angular (Vitest: sessão, guardas, erros, os dois formulários e a tela de servidor indisponível) | 29 | cerca de 3 s |

A integração cobre: cadastro e login completos, reuso de convite, **cinco cadastros simultâneos com o mesmo convite criando uma só conta**, convite expirado ou de outro e-mail, rollback quando a senha é recusada, CSRF ausente e token de outra identidade, bloqueio após 5 erros, logout, atributos do cookie e o Angular servido pela API.

Também foi feito um teste manual no navegador (cadastro, erros, login, recarregar, sair), com estes resultados:

- O `document.cookie` mostrou só o `XSRF-TOKEN`: o cookie de sessão não é visível ao JavaScript.
- Os únicos erros no console foram os 401 esperados (`/eu` sem sessão e senha errada).

## Problemas encontrados e corrigidos

1. **Ordem dos middlewares.**
   - O token CSRF não era entregue quando a autorização respondia 401. A entrega passou para antes do `UseAuthorization`.
   - Os arquivos `.js` voltavam como `index.html`, porque o roteamento implícito escolhia o fallback antes dos arquivos estáticos. Agora o `UseRouting()` é chamado explicitamente depois dos estáticos, com um teste que falha sem a correção.
2. **Geração do OpenAPI no build executava as migrations.** Com o banco desligado (como no CI), o build quebrava. A migration agora é pulada quando quem executa é o `GetDocument.Insider`.
3. **OpenAPI 3.2.** O .NET 11 gera 3.2 por padrão e o ng-openapi-gen só lê até a 3.1. A API foi configurada para emitir 3.1, no código e no parâmetro do build. Este é o tipo de risco previsto na ADR 0002.
4. **Configuração lida cedo demais.** Os testes rodariam contra o banco de desenvolvimento. A configuração passou a ser lida quando o serviço é criado, e o `appsettings.Local.json` entra antes das variáveis de ambiente.
5. **xUnit v3 4.x exige o Microsoft Testing Platform.** A adesão foi feita no `global.json`.

## Memória (pendência da fatia 0)

Medida em 2026-12-04 com Docker, PostgreSQL, API, `ng serve`, o app do Claude e o navegador abertos, **sem IDE** e sem modelo do Ollama carregado:

| Processo | RAM |
|---|---|
| WSL (Docker + PostgreSQL) | 1,41 GB |
| Docker Desktop e serviço do Docker | 0,76 GB |
| API (.NET, com o processo do `dotnet run`) | 0,26 GB |
| `ng serve` (Node) | 0,79 GB |
| App do Claude | 3,2 GB |
| Edge e WebView | 1,4 GB |
| **Livre** | **1,28 GB de 15,7 GB** |

- A pilha da fatia 1 usa cerca de 3,2 GB (Docker, API e `ng serve`). No uso real, sem `ng serve`, cerca de 2,4 GB.
- Com o `qwen3.5:4b` e a IDE abertos, a memória deve faltar. As fatias de IA precisam ser medidas com o app do Claude fechado ou num modo mais leve.
- Ainda não medido: IDE aberta e sessão longa.

## Decisões desta fatia

- Signal Forms em vez de Reactive Forms (decisão do usuário). A primeira versão usou Reactive Forms porque eu supus que os Signal Forms ainda eram experimentais, mas a versão instalada marca a API como estável (`@publicApi 22.0`). A troca custou cerca de 5 KB a mais no chunk compartilhado das telas de conta, e a regra dos erros gerais foi confirmada por um teste de mutação.

- O SSO ("Entrar com Google") fica para depois do MVP, pelo login externo do próprio Identity (sem Firebase), sem substituir a ADR 0007.
- Não há mensageria: o processamento em segundo plano será na própria API (ADR 0009).
- Exclusão de conta fica para quando houver dados do mestre (fatias 2 e 4).
- O isolamento por mestre começa na fatia 2, com o primeiro dado que pertence a alguém.


## Identidade visual (fechamento)

Feita com a skill frontend-design. O registro de quem decidiu o quê está na seção 8 do [diario.md](diario.md).

- **Cor:** papel mineral `#E8EBE5`, superfície `#FBFCFA`, tinta azul-ardósia `#1C2430` e destaque verdete `#2F5D50`, com modo escuro automático (`prefers-color-scheme`).
- **Tipografia:** Literata nos títulos e Atkinson Hyperlegible na interface. São pacotes `@fontsource` com versão fixa e licença OFL, empacotados no build. Só o subconjunto `latin` é usado, e ele cobre os acentos do português. Funciona sem internet (ADR 0011).
- **Elemento marcante:** a fita marcadora de página, no cartão das telas de conta e na marca do cabeçalho. Tem uma só animação, desativada quando o sistema pede menos movimento.
- **Estrutura:** `MolduraDeConta` reúne a apresentação comum ao login e ao cadastro. Os estilos continuam globais em `styles.scss`, com os tokens em variáveis CSS.
- **Acessibilidade:** foco visível, campos e botões com 44 px de altura e borda vermelha no campo com erro.
- **Conferência:** testes do Angular passando. No navegador, desktop (1280 px) e celular (375 px), nos temas claro e escuro, com o fluxo convite → cadastro → login → início.

## Pendente

- ~~Primeira execução do CI no GitHub~~: aprovada em 2026-12-04, nos dois jobs (API e Web).
- Medir a memória com a IDE aberta.
- ~~Tela em branco quando `/api/contas/eu` falha com um erro diferente de 401~~: corrigido em 2026-12-04. As guardas levam a uma tela de servidor indisponível, que guarda a URL pedida (inclusive o link de convite) e volta para ela em "Tentar de novo".
