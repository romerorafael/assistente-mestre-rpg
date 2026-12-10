import { EventoSse, lerEventosSse } from './leitor-sse';

/** Fluxo que entrega o texto nos pedaços dados, como a rede faria. */
function fluxo(...pedacos: string[]): ReadableStream<Uint8Array> {
  const codificador = new TextEncoder();
  return new ReadableStream({
    start(controle) {
      pedacos.forEach((p) => controle.enqueue(codificador.encode(p)));
      controle.close();
    },
  });
}

async function lerTudo(corpo: ReadableStream<Uint8Array>): Promise<EventoSse[]> {
  const eventos: EventoSse[] = [];
  for await (const evento of lerEventosSse(corpo)) {
    eventos.push(evento);
  }
  return eventos;
}

describe('lerEventosSse', () => {
  it('lê nome e dado de cada evento', async () => {
    const eventos = await lerTudo(fluxo('event: fontes\ndata: []\n\nevent: texto\ndata: "Oi"\n\n'));

    expect(eventos).toEqual([
      { evento: 'fontes', dado: '[]' },
      { evento: 'texto', dado: '"Oi"' },
    ]);
  });

  it('junta linhas cortadas entre pedaços da rede', async () => {
    const eventos = await lerTudo(fluxo('event: tex', 'to\ndata: "Re', 'gra"\n', '\n'));

    expect(eventos).toEqual([{ evento: 'texto', dado: '"Regra"' }]);
  });

  it('aceita quebra de linha \\r\\n, ignora comentários e junta várias linhas de dado', async () => {
    const eventos = await lerTudo(fluxo(': mantendo a conexão\r\ndata: linha 1\r\ndata: linha 2\r\n\r\n'));

    expect(eventos).toEqual([{ evento: 'message', dado: 'linha 1\nlinha 2' }]);
  });

  it('não quebra um acento dividido entre dois pedaços', async () => {
    const bytes = new TextEncoder().encode('data: "página"\n\n');
    const corte = bytes.indexOf(0xc3) + 1; // no meio dos dois bytes do "á"
    const corpo = new ReadableStream<Uint8Array>({
      start(controle) {
        controle.enqueue(bytes.slice(0, corte));
        controle.enqueue(bytes.slice(corte));
        controle.close();
      },
    });

    expect(await lerTudo(corpo)).toEqual([{ evento: 'message', dado: '"página"' }]);
  });

  it('descarta um evento incompleto no fim do fluxo', async () => {
    expect(await lerTudo(fluxo('event: texto\ndata: "pela metade"'))).toEqual([]);
  });
});
