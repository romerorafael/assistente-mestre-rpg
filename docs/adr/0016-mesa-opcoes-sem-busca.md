# 0016. Mesa com opções em JSON, detalhe em fluxo e sem busca nos livros

- Status: Aceita
- Data: 2026-12-12

## Contexto
Na Mesa (fatia 6), o mestre pede ajuda com o grupo esperando: o grupo saiu do planejado (caso c do discovery) ou faltou alguém (caso d). O discovery pede respostas curtas baseadas na preparação e, para reformulações, 2 ou 3 opções e o detalhe da escolhida. Na preparação (fatia 5), a primeira palavra levou de 14 a 25 s. Boa parte desse tempo é a busca nos livros: ela carrega o modelo de vetores, e a placa de 4 GB precisa trocar de modelo antes de a IA começar a escrever (fatias 3 e 4). A ADR 0013 manda mostrar a página de origem quando a resposta usa os livros; a ADR 0015 trata só de propostas.

## Opções consideradas
- Mesma conversa da preparação, com busca e texto livre em fluxo: nada novo / lenta e sem as opções separadas que o mestre escolhe com um toque
- Opções em texto livre, em fluxo, numeradas pela IA: a primeira palavra chega antes / o modelo pequeno erra a numeração e a tela não consegue transformar as opções em botões com segurança
- Opções em JSON pelo esquema do Ollama (`format`), sem fluxo, e o detalhe da escolhida em fluxo: formato garantido e opções como botões / o mestre espera as opções inteiras antes de ver qualquer coisa
- Busca nos livros na Mesa, com 2 trechos: a resposta pode citar regra / volta a troca de modelos

## Decisão
Todo pedido na Mesa vira de 2 a 3 opções curtas (título e resumo), geradas numa chamada sem fluxo, com o esquema JSON no campo `format`. A API confere cada opção (tamanhos e títulos repetidos); o que não passa é descartado, e sem nenhuma opção válida nada é guardado. Escolher uma opção pede o detalhe, numa segunda chamada em fluxo por SSE (ADR 0008), guardado como completo, interrompido ou com falha, como na preparação.

A Mesa **não busca nos livros**. O contexto é o da campanha e da sessão: plano da noite, personagens presentes e ausentes, elementos da história, o fim da ambientação e da história troncal, as regras da casa e os últimos passos da própria Mesa. Sem trechos, a resposta é sugestão, como a ADR 0013 já prevê para a criação. Para dúvida de regra, a tela leva à Consulta (fatia 3).

O botão "Abrir a mesa" carrega o modelo de texto antes do primeiro pedido, e as chamadas da Mesa pedem ao Ollama que o mantenha carregado por mais tempo que o padrão (`keep_alive`), para o modelo não sair da memória entre um pedido e outro durante o jogo.

A Mesa não altera a campanha (ADR 0012). Registrar o que foi jogado fica para o encerramento (fatia 7).

## Consequências
Sem a troca de modelos, as opções devem chegar dentro dos 15 s do discovery, o que precisa ser medido. O formato fica garantido, mas a qualidade não: as opções podem fugir do plano ou inventar nomes, e por isso são curtas e nada entra na campanha. A Mesa não responde regra com página; se o mestre perguntar regra ali, a resposta é ideia da IA. Manter o modelo carregado ocupa a placa de vídeo durante o jogo, e usar a Consulta no meio da sessão volta a trocar de modelo.
