import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import { apiCsrfGet } from '../api/functions';
import { RegraDaCasaResposta } from '../api/models';
import { lerEventosSse } from './leitor-sse';

/**
 * Fonte numerada como foi enviada à IA. Espelha FonteDaResposta da API: os eventos SSE
 * não entram no contrato OpenAPI, então este tipo é mantido à mão.
 */
export interface FonteDaResposta {
  numero: number;
  livroId: string;
  livro: string;
  pagina: number;
  paginaImpressa: string | null;
  texto: string;
  /** A página foi lida por OCR (ADR 0018): o texto pode ter erros. */
  lidaPorOcr: boolean;
}

/** Eventos na ordem em que chegam (EventosDaConsulta na API). */
export type EventoDaConsulta =
  | { tipo: 'fontes'; fontes: FonteDaResposta[] }
  | { tipo: 'regras'; regras: RegraDaCasaResposta[] }
  | { tipo: 'aviso'; mensagem: string }
  | { tipo: 'texto'; pedaco: string }
  | { tipo: 'fim'; citadas: number[] }
  | { tipo: 'erro'; mensagem: string };

/** Falha antes do fluxo começar (pergunta inválida, sessão expirada, IA desligada). */
export class ErroDaConsulta extends Error {}

export const ENDERECO_DA_RESPOSTA = '/api/consulta/resposta';

@Injectable({ providedIn: 'root' })
export class ConsultaDados {
  private readonly api = inject(Api);

  /**
   * Pergunta e devolve os eventos conforme chegam. Abortar o sinal interrompe a IA.
   * Com campanha, a busca usa só os livros dela; sem, a biblioteca inteira.
   */
  async *perguntar(pergunta: string, campanhaId: string | null, sinal: AbortSignal): AsyncGenerator<EventoDaConsulta> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN
    for await (const { evento, valor } of postarSse(ENDERECO_DA_RESPOSTA, { pergunta, campanhaId }, sinal)) {
      switch (evento) {
        case 'fontes':
          yield { tipo: 'fontes', fontes: valor as FonteDaResposta[] };
          break;
        case 'regras':
          yield { tipo: 'regras', regras: valor as RegraDaCasaResposta[] };
          break;
        case 'aviso':
          yield { tipo: 'aviso', mensagem: valor as string };
          break;
        case 'texto':
          yield { tipo: 'texto', pedaco: valor as string };
          break;
        case 'fim':
          yield { tipo: 'fim', citadas: (valor as { citadas: number[] }).citadas };
          break;
        case 'erro':
          yield { tipo: 'erro', mensagem: (valor as { mensagem: string }).mensagem };
          break;
      }
    }
  }
}

/**
 * POST com resposta SSE, usado pela consulta e pela conversa de preparação. O EventSource
 * só faz GET, sem corpo e sem o cabeçalho CSRF. Uma recusa antes do fluxo (dado inválido,
 * sessão expirada, IA desligada) vira {@link ErroDaConsulta}; abortar o sinal interrompe a IA.
 */
export async function* postarSse(
  endereco: string,
  corpo: unknown,
  sinal: AbortSignal,
): AsyncGenerator<{ evento: string; valor: unknown }> {
  const resposta = await fetch(endereco, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Accept: 'text/event-stream',
      // O HttpClient do Angular faz isso sozinho; com fetch, é preciso copiar o cookie.
      'X-XSRF-TOKEN': lerCookie('XSRF-TOKEN'),
    },
    body: JSON.stringify(corpo),
    credentials: 'same-origin',
    signal: sinal,
  });
  if (!resposta.ok || !resposta.body) {
    throw new ErroDaConsulta(await mensagemDoErro(resposta));
  }

  for await (const { evento, dado } of lerEventosSse(resposta.body)) {
    yield { evento, valor: JSON.parse(dado) as unknown };
  }
}

export function lerCookie(nome: string): string {
  const par = document.cookie.split('; ').find((c) => c.startsWith(`${nome}=`));
  return par ? decodeURIComponent(par.slice(nome.length + 1)) : '';
}

/** Mensagem legível a partir do problem+json da API. */
export async function mensagemDoErro(resposta: Response): Promise<string> {
  if (resposta.status === 401) {
    return 'Sua sessão expirou. Entre de novo.';
  }
  try {
    const problema = (await resposta.json()) as { title?: string; errors?: Record<string, string[]> };
    const doCampo = problema.errors ? Object.values(problema.errors).flat()[0] : undefined;
    if (doCampo ?? problema.title) {
      return (doCampo ?? problema.title)!;
    }
  } catch {
    // corpo sem JSON: cai na mensagem genérica
  }
  return `Não foi possível consultar (erro ${resposta.status}).`;
}
