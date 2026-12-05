# Discovery: Assistente de Mestre de RPG

## Visão e problema

Quem mestra RPG enfrenta duas dores:

- **Regras espalhadas** em vários livros, com pouca ou nenhuma referência entre eles.
- **Criação de NPCs, monstros e histórias** que reduz o ritmo das sessões.

O projeto é um assistente web com IA que consulta os livros enviados pelo mestre e o estado da campanha, conversa e propõe opções. Ele **auxilia, não substitui**: a decisão é sempre do mestre. Hoje o usuário principal não usa nenhuma ferramenta e é iniciante como mestre.

## Objetivo e sucesso

- Uso próprio e portfólio para vagas de emprego.
- Sucesso: o autor usar o sistema pelo navegador o quanto antes.
- Aprendizado: cada passo da construção é explicado.

## Escopo

**Dentro:** biblioteca de livros, consulta com citação, campanhas, cocriação da história, apoio à construção de fichas quando pedido e armazenamento da ficha atual.

**Fora:** mapas, rolagem de dados, criação da ficha completa pelo assistente, acesso de jogadores, compartilhamento de livros entre contas e controle de quem sabe cada segredo.

**Prioridade:** cocriar a história com base nos livros e na campanha. A consulta aos livros é a base técnica. Essa prioridade substituiu a inicial (consulta de regras), porque os exemplos reais de uso eram criativos.

## Usuários

- **Mestre:** único usuário, vê apenas os próprios dados.
- **Jogador:** existe só como registro.
- **Administração:** sem tela própria no MVP.

## Operação

1. **Montar a biblioteca:** enviar PDFs e acompanhar o processamento, com aviso de trechos ilegíveis.
2. **Configurar:** registrar regras da casa e interpretações.
3. **Criar a campanha:** escolher livros, cadastrar jogadores e personagens.
4. **Preparar:** conversa longa; só o que for aprovado entra na campanha.
5. **Jogar (Mesa):** respostas curtas baseadas principalmente na preparação; para reformulações, 2 ou 3 opções e detalhe da escolhida.
6. **Encerrar:** resumo livre do mestre, propostas do assistente e aprovação.

O assistente entende linguagem comum e ensina o termo do livro.

## Casos de uso de referência (testes da IA)

São **exemplos ilustrativos**, não requisitos: cidade, sistema, cenário e termos variam por campanha. O sistema não deve ter nada específico deles no código.

- **a.** Ambientar uma história numa cidade brasileira real, em 2026, e criar os lugares de poder e a história troncal.
- **b.** Sugerir desafios e criaturas do reino espiritual conforme o ponto da história e o grupo.
- **c.** Adaptar a história quando o grupo vai ao shopping em vez da igreja preparada.
- **d.** Criar uma missão paralela quando falta um jogador importante.
- **e.** Dizer se um poder pode cegar certo tipo de adversário.
- **f.** Dizer qual ritual purifica uma arma.

## Requisitos não funcionais

| Tema | Requisito |
|---|---|
| Usuários | Até 5 contas, 1 ou 2 simultâneas |
| Dados | Até 10 livros por conta, cerca de 300 páginas cada |
| Conteúdo | Vários idiomas; PDFs digitais e escaneados. Um RPG comercial de horror, em português, é só o primeiro conjunto de teste |
| Tempo | Começar a responder em até 15 s e terminar em até 1 min |
| Processamento | Em segundo plano |
| Execução | Só no notebook, pelo navegador (i5-12500H, 16 GB de RAM, RTX 3050 de 4 GB) |
| Contas | Login obrigatório, cadastro por convite |
| Privacidade | Dados isolados por conta, sem download público, mínimo de dados de jogadores, exclusão de conta |
| Segurança | Texto de PDF é dado, nunca instrução à IA; limite de tamanho de arquivo |
| Custo | R$ 0 |
| Backup | Cópia regular para fora do notebook; livros podem ser reenviados |
| Prazo | Sem data fixa; cerca de 6 h semanais, mais tempo no fim de dezembro de 2026 |

Portfólio: GitHub, documentação, testes, integração contínua e vídeo com material de licença aberta. Nenhum livro comercial no repositório.

## MVP e ordem de construção

| # | Fatia | Resultado |
|---|---|---|
| 0 | Teste da IA local (descartável) | Conhecer a qualidade, o tempo e o uso de memória |
| 1 | Base e login | Entrar no sistema, com testes e integração contínua |
| 2 | Biblioteca | Enviar PDFs digitais e ver o texto por página |
| 3 | Consulta com citação | Resposta com livro e página |
| 4 | Campanha | Livros, jogadores, personagens, anotações e regras da casa |
| 5 | Preparação | Conversa e propostas (a, b) |
| 6 | Mesa | Adaptação com opções curtas (c, d) |
| 7 | Encerramento | Resumo vira atualizações aprovadas |
| 8 | Arquivos difíceis | Livros escaneados e fichas DOCX/PDF |

O MVP são as fatias 0 a 7. A 8 continua no escopo. A fatia 2 detecta páginas sem texto, avisa o mestre que o PDF parece escaneado e deixa essas páginas fora da consulta; a leitura por OCR fica na fatia 8. Uma fatia só começa quando a anterior está testada e commitada, sem código antecipado.

> Até 2026-12-05 a regra era: se o livro básico for escaneado, sua leitura sobe para a fatia 2. Ela mudou porque o livro de teste passou a ser digital. Mesmo assim, o sistema continua precisando tratar PDFs de imagem enviados por outros mestres.

**Depois:** cadastro aberto, login com Google pelo Identity (sem Firebase), hospedagem pública, foto de ficha e histórico de fichas.

## Riscos

1. O modelo local pode ser fraco para cocriação, que é a prioridade. **Aceito pelo usuário**, para manter custo zero.
2. 16 GB de RAM podem ser insuficientes para banco, IA, IDE e navegador juntos.
3. Extração ruim de PDFs (colunas, tabelas, escaneados).
4. Regra inventada pela IA: mitigado por citação obrigatória, sem eliminar o risco.
5. Aprovação errada de ficha não pode ser desfeita automaticamente.
6. Campanha desatualizada se o encerramento não for feito.

## Perguntas em aberto

- ~~Os PDFs usados no primeiro teste têm texto selecionável?~~ Sim: o livro básico, antes escaneado, passou a ser digital (2026-12-05).
- Qual modelo usar (fatia 0)?
- Para ambientações reais, basta o conhecimento do modelo ou haverá busca na web?
