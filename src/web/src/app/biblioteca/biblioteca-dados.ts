import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCsrfGet,
  apiLivrosGet,
  apiLivrosIdDelete,
  apiLivrosIdGet,
  apiLivrosIdPaginasNumeroGet,
  apiLivrosPost,
} from '../api/functions';
import { LivroDetalheResposta, LivroResposta, PaginaResposta } from '../api/models';

export interface DadosDoEnvio {
  titulo: string;
  sistema: string;
  edicao: string;
  idioma: string;
}

/**
 * Acesso à biblioteca na API. Os componentes falam com este serviço, não com o
 * cliente gerado: nos testes basta trocar este serviço.
 */
@Injectable({ providedIn: 'root' })
export class BibliotecaDados {
  private readonly api = inject(Api);

  listar(): Promise<LivroResposta[]> {
    return this.api.invoke(apiLivrosGet);
  }

  obter(id: string): Promise<LivroDetalheResposta> {
    return this.api.invoke(apiLivrosIdGet, { id });
  }

  pagina(id: string, numero: number): Promise<PaginaResposta> {
    return this.api.invoke(apiLivrosIdPaginasNumeroGet, { id, numero });
  }

  async enviar(arquivo: File, dados: DadosDoEnvio): Promise<LivroResposta> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN antes do POST
    return this.api.invoke(apiLivrosPost, {
      body: {
        arquivo,
        titulo: dados.titulo,
        sistema: dados.sistema || null,
        edicao: dados.edicao || null,
        idioma: dados.idioma,
      },
    });
  }

  async excluir(id: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiLivrosIdDelete, { id });
  }
}
