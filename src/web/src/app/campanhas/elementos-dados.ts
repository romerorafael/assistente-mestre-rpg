import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCampanhasCampanhaIdElementosElementoIdDelete,
  apiCampanhasCampanhaIdElementosElementoIdPut,
  apiCampanhasCampanhaIdElementosGet,
  apiCampanhasCampanhaIdElementosPost,
  apiCsrfGet,
} from '../api/functions';
import { ElementoResposta, SituacaoDoElemento, TipoDeElemento } from '../api/models';

/** Elemento como o formulário edita: vazio em vez de null. */
export interface TextoDoElemento {
  tipo: TipoDeElemento;
  nome: string;
  descricao: string;
  situacao: SituacaoDoElemento;
}

/** Mesmos limites da API (ElementoDaHistoria). */
export const LIMITES_DO_ELEMENTO = { nome: 200, descricao: 5_000 } as const;

/** Na ordem da API, que é a ordem da lista. O rótulo explica a sigla para quem começa a mestrar. */
export const TIPOS_DE_ELEMENTO: readonly { valor: TipoDeElemento; rotulo: string; grupo: string }[] = [
  { valor: 'Pnj', rotulo: 'PNJ (personagem não jogador)', grupo: 'PNJs' },
  { valor: 'Criatura', rotulo: 'Criatura', grupo: 'Criaturas' },
  { valor: 'Local', rotulo: 'Local', grupo: 'Locais' },
  { valor: 'Faccao', rotulo: 'Facção', grupo: 'Facções' },
  { valor: 'Trama', rotulo: 'Trama', grupo: 'Tramas' },
  { valor: 'Outro', rotulo: 'Outro', grupo: 'Outros' },
];

export const SITUACOES_DO_ELEMENTO: readonly { valor: SituacaoDoElemento; rotulo: string }[] = [
  { valor: 'Planejado', rotulo: 'Planejado' },
  { valor: 'Ocorrido', rotulo: 'Ocorrido' },
];

export function textoDoElemento(elemento: ElementoResposta): TextoDoElemento {
  return {
    tipo: elemento.tipo,
    nome: elemento.nome,
    descricao: elemento.descricao ?? '',
    situacao: elemento.situacao,
  };
}

/** Acesso aos elementos da história de uma campanha. */
@Injectable({ providedIn: 'root' })
export class ElementosDados {
  private readonly api = inject(Api);

  listar(campanhaId: string): Promise<ElementoResposta[]> {
    return this.api.invoke(apiCampanhasCampanhaIdElementosGet, { campanhaId });
  }

  async criar(campanhaId: string, texto: TextoDoElemento): Promise<ElementoResposta> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN antes do POST
    return this.api.invoke(apiCampanhasCampanhaIdElementosPost, {
      campanhaId,
      body: { ...texto, descricao: texto.descricao || null },
    });
  }

  /** A versão é a que a tela leu: se outra aba salvou antes, a API responde 409. */
  async alterar(campanhaId: string, elementoId: string, texto: TextoDoElemento, versao: number): Promise<ElementoResposta> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasCampanhaIdElementosElementoIdPut, {
      campanhaId,
      elementoId,
      body: { ...texto, descricao: texto.descricao || null, versao },
    });
  }

  async excluir(campanhaId: string, elementoId: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiCampanhasCampanhaIdElementosElementoIdDelete, { campanhaId, elementoId });
  }
}
