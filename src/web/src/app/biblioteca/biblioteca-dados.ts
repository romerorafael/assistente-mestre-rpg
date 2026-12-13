import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCsrfGet,
  apiLivrosGet,
  apiLivrosIdCampanhasGet,
  apiLivrosIdDelete,
  apiLivrosIdGet,
  apiLivrosIdOcrPost,
  apiLivrosIdPaginasNumeroGet,
  apiLivrosPost,
} from '../api/functions';
import { CampanhaQueUsaOLivro, LivroDetalheResposta, LivroResposta, PaginaResposta } from '../api/models';

export interface DadosDoEnvio {
  titulo: string;
  sistema: string;
  edicao: string;
  idioma: string;
}

/**
 * Endereço do PDF original já na página: o "#page=N" é lido pelo visualizador de PDF do
 * navegador. A API só entrega o arquivo ao dono (ADR 0013).
 */
export function enderecoDoPdf(livroId: string, pagina: number): string {
  return `/api/livros/${encodeURIComponent(livroId)}/arquivo#page=${pagina}`;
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

  /** Campanhas que escolheram o livro: a tela avisa antes de excluí-lo. */
  campanhasQueUsam(id: string): Promise<CampanhaQueUsaOLivro[]> {
    return this.api.invoke(apiLivrosIdCampanhasGet, { id });
  }

  /** Devolve o livro à fila para ler por OCR as páginas sem texto (ADR 0018). */
  async lerPorOcr(id: string): Promise<LivroResposta> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiLivrosIdOcrPost, { id });
  }

  async excluir(id: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiLivrosIdDelete, { id });
  }
}
