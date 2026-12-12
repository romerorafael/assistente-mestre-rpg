# 0017. Propostas do encerramento: marcar o que ocorreu e acrescentar a elementos

- Status: Aceita
- Data: 2026-12-12

## Contexto
No encerramento (fatia 7), o mestre escreve o resumo da sessão, e esse resumo deve virar atualizações aprovadas da campanha. A ADR 0015 foi escrita para a preparação, onde nada é fato (regra 8): todo elemento proposto nasce planejado, e a IA não altera nem apaga elementos existentes. No encerramento, o que foi jogado é fato e prevalece sobre o preparado (regra 7). Um elemento planejado passa a ter ocorrido, um PNJ muda ("ferido", "virou aliado"), e aparece gente nova na mesa. Com só os tipos da ADR 0015, o mestre teria que fazer essas mudanças à mão, e a campanha ficaria desatualizada (risco 6 do discovery).

O modelo é pequeno (4B): estraga identificadores longos e erra a grafia de nomes. Uma mudança ligada ao elemento errado é o pior erro possível aqui.

## Opções consideradas
- Manter a ADR 0015 e o mestre atualiza à mão: nada novo / trabalho manual a cada sessão, campanha desatualizada
- A IA reescreve a descrição inteira do elemento: texto sempre arrumado / pode apagar o que o mestre escreveu, e a diferença é difícil de conferir
- Novos tipos só de criar, marcar e acrescentar ao fim, com o elemento apontado por número da lista: nada se perde e a conferência é simples / a descrição cresce com partes repetidas

## Decisão
As propostas do encerramento saem do resumo da sessão, numa chamada sem fluxo, com o esquema JSON no campo `format` do Ollama, como na ADR 0015. Além do acréscimo à história troncal, há três tipos novos, só no encerramento:

- novo elemento que já nasce **ocorrido**;
- marcar como **ocorrido** um elemento planejado;
- **acrescentar** um parágrafo ao fim da descrição de um elemento.

A IA aponta o elemento pelo número que ele tem na lista enviada a ela ([E1], [E2]…), nunca pelo id ou pelo nome. A API traduz o número para o elemento e confere: número existente, elemento ainda planejado (para marcar), texto e tamanho final dentro dos limites. O que não passa é descartado. Aprovar aplica a mudança numa transação, com a versão do elemento; se o elemento mudou ou já não cabe o texto, nada muda.

A IA continua sem apagar elementos, sem reescrever texto, sem tocar nas anotações (regra 9) e sem ler ou alterar a ficha de PNJ e criatura (decisão 8 da fatia 7). O que não foi jogado continua planejado. A ADR 0015 continua valendo para a preparação.

## Consequências
O mestre aprova a atualização da campanha em vez de digitá-la. A descrição dos elementos cresce com parágrafos acrescentados, e reorganizá-la continua sendo trabalho do mestre. O número da lista evita o erro de grafia, mas não impede a IA de escolher o número errado: por isso a tela mostra o nome do elemento em cada proposta. A IA ainda pode acrescentar algo que não está no resumo; a aprovação com edição atenua, sem eliminar. Aprovar várias propostas por sessão pode cansar (ADR 0012).
