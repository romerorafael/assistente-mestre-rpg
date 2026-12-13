import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCampanhasCampanhaIdConversasConversaIdPropostasPost,
  apiCampanhasCampanhaIdPropostasGet,
  apiCampanhasCampanhaIdPropostasPropostaIdAprovarPost,
  apiCampanhasCampanhaIdPropostasPropostaIdRecusarPost,
  apiCampanhasCampanhaIdSessoesSessaoIdPropostasPost,
  apiCsrfGet,
} from '../api/functions';
import {
  PropostaAprovada,
  PropostaResposta,
  PropostasDoEncerramento,
  PropostasGeradas,
  TipoDeElemento,
  TipoDeProposta,
} from '../api/models';
import { TIPOS_DE_ELEMENTO } from '../campanhas/elementos-dados';

/** Mesmos limites da API (Proposta). */
export const LIMITES_DA_PROPOSTA = { nome: 200, texto: 2_000 } as const;

/** O que o mestre aprova, já editado. */
export interface EdicaoDaProposta {
  tipoDoElemento: TipoDeElemento;
  nome: string;
  texto: string;
}

/** Os tipos que criam um elemento novo: só eles têm tipo do elemento e nome editáveis. */
export function criaElemento(tipo: TipoDeProposta): boolean {
  return tipo === 'NovoElemento' || tipo === 'NovoElementoOcorrido';
}

/** Os tipos do encerramento que marcam ou completam um elemento existente (ADR 0017). */
export function alteraElemento(tipo: TipoDeProposta): boolean {
  return tipo === 'MarcarComoOcorrido' || tipo === 'AcrescimoNoElemento';
}

/**
 * "Novo elemento: PNJ", "Marcar como ocorrido: Padre Anselmo"... O nome do elemento afetado
 * aparece no rótulo para o mestre conferir a quem a IA ligou a mudança.
 */
export function rotuloDaProposta(proposta: PropostaResposta): string {
  const alvo = proposta.nomeDoElemento ?? 'elemento excluído';
  switch (proposta.tipo) {
    case 'AcrescimoNaAmbientacao':
      return 'Acréscimo à ambientação';
    case 'AcrescimoNaHistoriaTroncal':
      return 'Acréscimo à história troncal';
    case 'MarcarComoOcorrido':
      return `Marcar como ocorrido: ${alvo}`;
    case 'AcrescimoNoElemento':
      return `Acréscimo em ${alvo}`;
    default: {
      const tipo = proposta.tipoDoElemento === 'Pnj' ? 'PNJ' : TIPOS_DE_ELEMENTO.find((t) => t.valor === proposta.tipoDoElemento)?.rotulo;
      return `${proposta.tipo === 'NovoElementoOcorrido' ? 'Novo elemento, já ocorrido' : 'Novo elemento'}: ${tipo ?? 'Outro'}`;
    }
  }
}

export function edicaoDaProposta(proposta: PropostaResposta): EdicaoDaProposta {
  return { tipoDoElemento: proposta.tipoDoElemento ?? 'Outro', nome: proposta.nome ?? '', texto: proposta.texto };
}

/** Propostas da IA, que só mudam a campanha com a aprovação do mestre (ADR 0012 e 0015). */
@Injectable({ providedIn: 'root' })
export class PropostasDados {
  private readonly api = inject(Api);

  async gerar(campanhaId: string, conversaId: string): Promise<PropostasGeradas> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN antes do POST
    return this.api.invoke(apiCampanhasCampanhaIdConversasConversaIdPropostasPost, { campanhaId, conversaId });
  }

  /** A partir do resumo da sessão encerrada (ADR 0017). */
  async gerarDoEncerramento(campanhaId: string, sessaoId: string): Promise<PropostasDoEncerramento> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasCampanhaIdSessoesSessaoIdPropostasPost, { campanhaId, sessaoId });
  }

  listar(campanhaId: string): Promise<PropostaResposta[]> {
    return this.api.invoke(apiCampanhasCampanhaIdPropostasGet, { campanhaId });
  }

  async aprovar(campanhaId: string, proposta: PropostaResposta, edicao: EdicaoDaProposta): Promise<PropostaAprovada> {
    await this.api.invoke(apiCsrfGet);
    const elemento = criaElemento(proposta.tipo);
    return this.api.invoke(apiCampanhasCampanhaIdPropostasPropostaIdAprovarPost, {
      campanhaId,
      propostaId: proposta.id,
      body: {
        tipoDoElemento: elemento ? edicao.tipoDoElemento : null,
        nome: elemento ? edicao.nome : null,
        texto: edicao.texto,
        versao: proposta.versao,
      },
    });
  }

  async recusar(campanhaId: string, propostaId: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiCampanhasCampanhaIdPropostasPropostaIdRecusarPost, { campanhaId, propostaId });
  }
}
