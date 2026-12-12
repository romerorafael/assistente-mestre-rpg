import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCsrfGet,
  apiRegrasDaCasaGet,
  apiRegrasDaCasaIdDelete,
  apiRegrasDaCasaIdPut,
  apiRegrasDaCasaPost,
} from '../api/functions';
import { RegraDaCasaResposta, RegrasDaCasaResposta } from '../api/models';

/** Mesmo limite da API (RegraDaCasa.TamanhoMaximoTexto). */
export const TAMANHO_MAXIMO_DA_REGRA = 500;

/** Regras da biblioteca (sem campanha) ou de uma campanha. */
@Injectable({ providedIn: 'root' })
export class RegrasDaCasaDados {
  private readonly api = inject(Api);

  listar(campanhaId: string | null): Promise<RegrasDaCasaResposta> {
    return this.api.invoke(apiRegrasDaCasaGet, campanhaId ? { campanhaId } : {});
  }

  async criar(texto: string, campanhaId: string | null): Promise<RegraDaCasaResposta> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN antes do POST
    return this.api.invoke(apiRegrasDaCasaPost, { body: { texto, campanhaId } });
  }

  async alterar(id: string, texto: string): Promise<RegraDaCasaResposta> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiRegrasDaCasaIdPut, { id, body: { texto } });
  }

  async excluir(id: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiRegrasDaCasaIdDelete, { id });
  }
}
