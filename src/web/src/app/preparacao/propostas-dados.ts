import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCampanhasCampanhaIdConversasConversaIdPropostasPost,
  apiCampanhasCampanhaIdPropostasGet,
  apiCampanhasCampanhaIdPropostasPropostaIdAprovarPost,
  apiCampanhasCampanhaIdPropostasPropostaIdRecusarPost,
  apiCsrfGet,
} from '../api/functions';
import { PropostaAprovada, PropostaResposta, PropostasGeradas, TipoDeElemento } from '../api/models';
import { TIPOS_DE_ELEMENTO } from '../campanhas/elementos-dados';

/** Mesmos limites da API (Proposta). */
export const LIMITES_DA_PROPOSTA = { nome: 200, texto: 2_000 } as const;

/** O que o mestre aprova, já editado. */
export interface EdicaoDaProposta {
  tipoDoElemento: TipoDeElemento;
  nome: string;
  texto: string;
}

/** "Novo PNJ", "Acréscimo à história troncal"... */
export function rotuloDaProposta(proposta: PropostaResposta): string {
  switch (proposta.tipo) {
    case 'AcrescimoNaAmbientacao':
      return 'Acréscimo à ambientação';
    case 'AcrescimoNaHistoriaTroncal':
      return 'Acréscimo à história troncal';
    default: {
      const tipo = proposta.tipoDoElemento === 'Pnj' ? 'PNJ' : TIPOS_DE_ELEMENTO.find((t) => t.valor === proposta.tipoDoElemento)?.rotulo;
      return `Novo elemento: ${tipo ?? 'Outro'}`;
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

  listar(campanhaId: string): Promise<PropostaResposta[]> {
    return this.api.invoke(apiCampanhasCampanhaIdPropostasGet, { campanhaId });
  }

  async aprovar(campanhaId: string, proposta: PropostaResposta, edicao: EdicaoDaProposta): Promise<PropostaAprovada> {
    await this.api.invoke(apiCsrfGet);
    const elemento = proposta.tipo === 'NovoElemento';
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
