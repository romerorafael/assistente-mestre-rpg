/** Um evento do fluxo SSE: o nome (linha "event:") e o dado (linhas "data:"). */
export interface EventoSse {
  evento: string;
  dado: string;
}

/**
 * Lê um fluxo text/event-stream conforme ele chega. O EventSource do navegador só faz
 * GET, sem corpo e sem o cabeçalho CSRF; por isso a pergunta vai num POST com fetch e
 * o fluxo é lido aqui.
 *
 * Formato: linhas "campo: valor"; uma linha vazia encerra o evento. Os pedaços de rede
 * podem cortar uma linha ao meio, então o resto incompleto espera o próximo pedaço.
 */
export async function* lerEventosSse(corpo: ReadableStream<Uint8Array>): AsyncGenerator<EventoSse> {
  const leitor = corpo.getReader();
  // stream: true guarda um acento cortado entre dois pedaços até o próximo chegar.
  const decodificador = new TextDecoder();
  let resto = '';
  let evento = 'message';
  let dados: string[] = [];

  try {
    while (true) {
      const { value, done } = await leitor.read();
      if (done) {
        return;
      }
      resto += decodificador.decode(value, { stream: true });
      const linhas = resto.split('\n');
      resto = linhas.pop() ?? '';

      for (const linhaCrua of linhas) {
        const linha = linhaCrua.endsWith('\r') ? linhaCrua.slice(0, -1) : linhaCrua;
        if (linha === '') {
          if (dados.length > 0) {
            yield { evento, dado: dados.join('\n') };
          }
          evento = 'message';
          dados = [];
          continue;
        }
        if (linha.startsWith(':')) {
          continue; // comentário, usado para manter a conexão viva
        }
        const separador = linha.indexOf(':');
        const campo = separador < 0 ? linha : linha.slice(0, separador);
        const valor = separador < 0 ? '' : linha.slice(separador + 1).replace(/^ /, '');
        if (campo === 'event') {
          evento = valor;
        } else if (campo === 'data') {
          dados.push(valor);
        }
      }
    }
  } finally {
    leitor.releaseLock();
  }
}
