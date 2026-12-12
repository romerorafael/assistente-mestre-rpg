import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCampanhasCampanhaIdSessoesSessaoIdMesaAquecerPost,
  apiCampanhasCampanhaIdSessoesSessaoIdMesaGet,
  apiCampanhasCampanhaIdSessoesSessaoIdMesaPedidosPost,
  apiCsrfGet,
} from '../api/functions';
import { MensagemDaMesa, MesaResposta, OpcoesGeradas } from '../api/models';
import { postarSse } from '../consulta/consulta-dados';

/** Mesmo limite da API (MensagemDaConversa.TamanhoMaximoDoMestre). */
export const TAMANHO_MAXIMO_DO_PEDIDO = 2000;

/** Eventos do detalhe, na ordem em que chegam (EventosDaMesa na API). Fora do contrato OpenAPI, como na consulta. */
export type EventoDoDetalhe =
  | { tipo: 'avisos'; avisos: string[] }
  | { tipo: 'texto'; pedaco: string }
  | { tipo: 'fim'; mensagemId: string }
  | { tipo: 'erro'; mensagem: string };

/** Um pedido do mestre com as opções da IA e o detalhe mais recente de cada opção. */
export interface Rodada {
  pedido: MensagemDaMesa;
  opcoes: MensagemDaMesa | null;
  /** Por posição da opção: o último detalhe pedido dela. */
  detalhes: ReadonlyMap<number, MensagemDaMesa>;
}

/**
 * Agrupa os passos guardados em rodadas. A API devolve em ordem: o pedido, logo depois as
 * opções, e os detalhes apontam para as opções de onde vieram.
 */
export function rodadas(mensagens: MensagemDaMesa[]): Rodada[] {
  const lista: { pedido: MensagemDaMesa; opcoes: MensagemDaMesa | null; detalhes: Map<number, MensagemDaMesa> }[] = [];
  for (const mensagem of mensagens) {
    if (mensagem.papel === 'Mestre') {
      lista.push({ pedido: mensagem, opcoes: null, detalhes: new Map() });
    } else if (mensagem.opcoes) {
      const atual = lista.at(-1);
      if (atual && !atual.opcoes) {
        atual.opcoes = mensagem;
      }
    } else if (mensagem.detalheDe !== null && mensagem.opcaoDetalhada !== null) {
      lista.find((r) => r.opcoes?.id === mensagem.detalheDe)?.detalhes.set(mensagem.opcaoDetalhada, mensagem);
    }
  }
  return lista;
}

/** A Mesa de uma sessão (ADR 0016). */
@Injectable({ providedIn: 'root' })
export class MesaDados {
  private readonly api = inject(Api);

  obter(campanhaId: string, sessaoId: string): Promise<MesaResposta> {
    return this.api.invoke(apiCampanhasCampanhaIdSessoesSessaoIdMesaGet, { campanhaId, sessaoId });
  }

  async aquecer(campanhaId: string, sessaoId: string): Promise<void> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN antes do POST
    await this.api.invoke(apiCampanhasCampanhaIdSessoesSessaoIdMesaAquecerPost, { campanhaId, sessaoId });
  }

  /** Sem fluxo: as opções chegam juntas, em JSON. */
  async pedir(campanhaId: string, sessaoId: string, texto: string): Promise<OpcoesGeradas> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasCampanhaIdSessoesSessaoIdMesaPedidosPost, { campanhaId, sessaoId, body: { texto } });
  }

  /** Detalhe de uma opção, conforme chega. Abortar o sinal interrompe a IA. */
  async *detalhar(
    campanhaId: string,
    sessaoId: string,
    opcoesId: string,
    indice: number,
    sinal: AbortSignal,
  ): AsyncGenerator<EventoDoDetalhe> {
    await this.api.invoke(apiCsrfGet);
    const endereco =
      `/api/campanhas/${encodeURIComponent(campanhaId)}/sessoes/${encodeURIComponent(sessaoId)}` +
      `/mesa/opcoes/${encodeURIComponent(opcoesId)}/${indice}/detalhe`;
    for await (const { evento, valor } of postarSse(endereco, {}, sinal)) {
      switch (evento) {
        case 'avisos':
          yield { tipo: 'avisos', avisos: valor as string[] };
          break;
        case 'texto':
          yield { tipo: 'texto', pedaco: valor as string };
          break;
        case 'fim':
          yield { tipo: 'fim', mensagemId: (valor as { mensagemId: string }).mensagemId };
          break;
        case 'erro':
          yield { tipo: 'erro', mensagem: (valor as { mensagem: string }).mensagem };
          break;
      }
    }
  }
}
