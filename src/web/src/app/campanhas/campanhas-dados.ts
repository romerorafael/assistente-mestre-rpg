import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCampanhasGet,
  apiCampanhasIdDelete,
  apiCampanhasIdGet,
  apiCampanhasIdLivrosPut,
  apiCampanhasIdPut,
  apiCampanhasPost,
  apiCsrfGet,
} from '../api/functions';
import { CampanhaResposta, CampanhaResumo, DadosDaCampanha } from '../api/models';

/** Texto da campanha como o formulário edita: vazio em vez de null. */
export interface TextoDaCampanha {
  nome: string;
  sistema: string;
  edicao: string;
  ambientacao: string;
  historiaTroncal: string;
  anotacoes: string;
}

/** Mesmos limites da API (Campanha.TamanhoMaximo*). */
export const LIMITES_DA_CAMPANHA = {
  nome: 200,
  sistema: 100,
  edicao: 50,
  ambientacao: 10_000,
  historiaTroncal: 20_000,
  anotacoes: 50_000,
} as const;

export function textoDa(campanha: CampanhaResposta): TextoDaCampanha {
  return {
    nome: campanha.nome,
    sistema: campanha.sistema ?? '',
    edicao: campanha.edicao ?? '',
    ambientacao: campanha.ambientacao ?? '',
    historiaTroncal: campanha.historiaTroncal ?? '',
    anotacoes: campanha.anotacoes ?? '',
  };
}

function paraApi(texto: TextoDaCampanha): DadosDaCampanha {
  return {
    nome: texto.nome,
    sistema: texto.sistema || null,
    edicao: texto.edicao || null,
    ambientacao: texto.ambientacao || null,
    historiaTroncal: texto.historiaTroncal || null,
    anotacoes: texto.anotacoes || null,
  };
}

/** Acesso às campanhas na API. */
@Injectable({ providedIn: 'root' })
export class CampanhasDados {
  private readonly api = inject(Api);

  listar(): Promise<CampanhaResumo[]> {
    return this.api.invoke(apiCampanhasGet);
  }

  obter(id: string): Promise<CampanhaResposta> {
    return this.api.invoke(apiCampanhasIdGet, { id });
  }

  async criar(texto: TextoDaCampanha): Promise<CampanhaResposta> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN antes do POST
    return this.api.invoke(apiCampanhasPost, { body: paraApi(texto) });
  }

  /** A versão é a que a tela leu: se outra aba salvou antes, a API responde 409. */
  async alterar(id: string, texto: TextoDaCampanha, versao: number): Promise<CampanhaResposta> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasIdPut, { id, body: { ...paraApi(texto), versao } });
  }

  async definirLivros(id: string, livroIds: string[]): Promise<CampanhaResposta> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasIdLivrosPut, { id, body: { livroIds } });
  }

  async excluir(id: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiCampanhasIdDelete, { id });
  }
}
