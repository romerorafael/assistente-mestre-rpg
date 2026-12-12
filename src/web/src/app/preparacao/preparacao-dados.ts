import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCampanhasCampanhaIdConversasConversaIdDelete,
  apiCampanhasCampanhaIdConversasConversaIdGet,
  apiCampanhasCampanhaIdConversasConversaIdPut,
  apiCampanhasCampanhaIdConversasGet,
  apiCampanhasCampanhaIdConversasPost,
  apiCsrfGet,
} from '../api/functions';
import { ConversaResposta, ConversaResumo, FonteGuardada, MensagemResposta, RegraDaCasaResposta } from '../api/models';
import { FonteDaResposta, postarSse } from '../consulta/consulta-dados';

/** Mesmo limite da API (MensagemDaConversa.TamanhoMaximoDoMestre). */
export const TAMANHO_MAXIMO_DA_MENSAGEM = 2000;

/** Título dado pela API a uma conversa criada sem título. */
export const TITULO_PADRAO = /^Conversa de \d{2}\/\d{2}\/\d{4}$/;

/** Eventos na ordem em que chegam (EventosDaConversa na API). Fora do contrato OpenAPI, como na consulta. */
export type EventoDaConversa =
  | { tipo: 'mestre'; mensagem: MensagemResposta }
  | { tipo: 'fontes'; fontes: FonteGuardada[] }
  | { tipo: 'regras'; regras: RegraDaCasaResposta[] }
  | { tipo: 'avisos'; avisos: string[] }
  | { tipo: 'texto'; pedaco: string }
  | { tipo: 'fim'; mensagemId: string; citadas: number[] }
  | { tipo: 'erro'; mensagem: string };

/** A fonte do fluxo vira a mesma forma da fonte guardada; "citada" só se sabe no fim. */
export function fonteGuardada(fonte: FonteDaResposta): FonteGuardada {
  return { ...fonte, citada: false };
}

/** Título curto a partir do primeiro pedido, cortado numa palavra inteira. */
export function tituloDoPedido(texto: string, limite = 60): string {
  const limpo = texto.replace(/\s+/g, ' ').trim();
  if (limpo.length <= limite) {
    return limpo;
  }
  const corte = limpo.lastIndexOf(' ', limite - 1);
  return `${limpo.slice(0, corte > 20 ? corte : limite - 1)}…`;
}

/** Conversas de preparação de uma campanha. */
@Injectable({ providedIn: 'root' })
export class PreparacaoDados {
  private readonly api = inject(Api);

  listar(campanhaId: string): Promise<ConversaResumo[]> {
    return this.api.invoke(apiCampanhasCampanhaIdConversasGet, { campanhaId });
  }

  async criar(campanhaId: string): Promise<ConversaResumo> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN antes do POST
    return this.api.invoke(apiCampanhasCampanhaIdConversasPost, { campanhaId, body: { titulo: null } });
  }

  obter(campanhaId: string, conversaId: string): Promise<ConversaResposta> {
    return this.api.invoke(apiCampanhasCampanhaIdConversasConversaIdGet, { campanhaId, conversaId });
  }

  async renomear(campanhaId: string, conversaId: string, titulo: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiCampanhasCampanhaIdConversasConversaIdPut, { campanhaId, conversaId, body: { titulo } });
  }

  async excluir(campanhaId: string, conversaId: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiCampanhasCampanhaIdConversasConversaIdDelete, { campanhaId, conversaId });
  }

  /** Envia a mensagem e devolve os eventos da resposta conforme chegam. Abortar o sinal interrompe a IA. */
  async *enviar(campanhaId: string, conversaId: string, texto: string, sinal: AbortSignal): AsyncGenerator<EventoDaConversa> {
    await this.api.invoke(apiCsrfGet);
    const endereco = `/api/campanhas/${encodeURIComponent(campanhaId)}/conversas/${encodeURIComponent(conversaId)}/mensagens`;
    for await (const { evento, valor } of postarSse(endereco, { texto }, sinal)) {
      switch (evento) {
        case 'mestre':
          yield { tipo: 'mestre', mensagem: valor as MensagemResposta };
          break;
        case 'fontes':
          yield { tipo: 'fontes', fontes: (valor as FonteDaResposta[]).map(fonteGuardada) };
          break;
        case 'regras':
          yield { tipo: 'regras', regras: valor as RegraDaCasaResposta[] };
          break;
        case 'avisos':
          yield { tipo: 'avisos', avisos: valor as string[] };
          break;
        case 'texto':
          yield { tipo: 'texto', pedaco: valor as string };
          break;
        case 'fim': {
          const fim = valor as { mensagemId: string; citadas: number[] };
          yield { tipo: 'fim', mensagemId: fim.mensagemId, citadas: fim.citadas };
          break;
        }
        case 'erro':
          yield { tipo: 'erro', mensagem: (valor as { mensagem: string }).mensagem };
          break;
      }
    }
  }
}
