import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCampanhasCampanhaIdSessoesGet,
  apiCampanhasCampanhaIdSessoesPost,
  apiCampanhasCampanhaIdSessoesSessaoIdDelete,
  apiCampanhasCampanhaIdSessoesSessaoIdGet,
  apiCampanhasCampanhaIdSessoesSessaoIdPut,
  apiCampanhasCampanhaIdSessoesSessaoIdResumoPut,
  apiCsrfGet,
} from '../api/functions';
import { SessaoResposta } from '../api/models';

/** Sessão como o formulário edita: data em AAAA-MM-DD (o valor do input date) e plano vazio em vez de null. */
export interface TextoDaSessao {
  data: string;
  plano: string;
}

/** Mesmos limites da API (Sessao). */
export const LIMITES_DA_SESSAO = { plano: 1_500, resumo: 4_000 } as const;

/**
 * Sessões de antes de hoje ainda sem resumo (decisão 2 da fatia 7): o que foi jogado nelas
 * não chegou à campanha. As datas em AAAA-MM-DD se comparam como texto.
 */
export function passadasSemResumo(sessoes: SessaoResposta[], dataDeHoje = hoje()): SessaoResposta[] {
  return sessoes.filter((s) => s.data < dataDeHoje && !s.resumo);
}

export function textoDaSessao(sessao: SessaoResposta): TextoDaSessao {
  return { data: sessao.data, plano: sessao.plano ?? '' };
}

/** Hoje no fuso do navegador, em AAAA-MM-DD. toISOString() daria o dia em UTC, que à noite já é amanhã. */
export function hoje(agora = new Date()): string {
  const mes = String(agora.getMonth() + 1).padStart(2, '0');
  const dia = String(agora.getDate()).padStart(2, '0');
  return `${agora.getFullYear()}-${mes}-${dia}`;
}

/**
 * "2026-12-20" como "20/12/2026". Monta a data pelas partes: new Date("2026-12-20") seria
 * meia-noite em UTC, que no Brasil ainda é o dia 19.
 */
export function dataPorExtenso(data: string): string {
  const [ano, mes, dia] = data.split('-').map(Number);
  return new Date(ano, mes - 1, dia).toLocaleDateString('pt-BR');
}

/** Acesso às sessões de uma campanha. */
@Injectable({ providedIn: 'root' })
export class SessoesDados {
  private readonly api = inject(Api);

  listar(campanhaId: string): Promise<SessaoResposta[]> {
    return this.api.invoke(apiCampanhasCampanhaIdSessoesGet, { campanhaId });
  }

  obter(campanhaId: string, sessaoId: string): Promise<SessaoResposta> {
    return this.api.invoke(apiCampanhasCampanhaIdSessoesSessaoIdGet, { campanhaId, sessaoId });
  }

  /** Grava o resumo e encerra a sessão; texto vazio reabre. */
  async resumir(campanhaId: string, sessaoId: string, resumo: string, versao: number): Promise<SessaoResposta> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasCampanhaIdSessoesSessaoIdResumoPut, {
      campanhaId,
      sessaoId,
      body: { resumo: resumo.trim() || null, versao },
    });
  }

  async criar(campanhaId: string, texto: TextoDaSessao, presentes: string[]): Promise<SessaoResposta> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN antes do POST
    return this.api.invoke(apiCampanhasCampanhaIdSessoesPost, {
      campanhaId,
      body: { data: texto.data, plano: texto.plano || null, personagensPresentes: presentes },
    });
  }

  /** A versão é a que a tela leu: se outra aba salvou antes, a API responde 409. */
  async alterar(
    campanhaId: string,
    sessaoId: string,
    texto: TextoDaSessao,
    presentes: string[],
    versao: number,
  ): Promise<SessaoResposta> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasCampanhaIdSessoesSessaoIdPut, {
      campanhaId,
      sessaoId,
      body: { data: texto.data, plano: texto.plano || null, personagensPresentes: presentes, versao },
    });
  }

  async excluir(campanhaId: string, sessaoId: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiCampanhasCampanhaIdSessoesSessaoIdDelete, { campanhaId, sessaoId });
  }
}
