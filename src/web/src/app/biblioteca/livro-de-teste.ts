import { LivroResposta } from '../api/models';

/** Livro pronto para os testes; cada teste muda só o que importa para ele. */
export function livroDeTeste(mudancas: Partial<LivroResposta> = {}): LivroResposta {
  return {
    id: 'livro-1',
    titulo: 'Livro de regras',
    sistema: 'Sistema aberto',
    edicao: null,
    idioma: 'pt-BR',
    nomeArquivo: 'regras.pdf',
    tamanhoBytes: 2 * 1024 * 1024,
    situacao: 'Concluido',
    erro: null,
    totalPaginas: 10,
    paginasSemTexto: 0,
    pareceEscaneado: false,
    enviadoEm: '2026-12-05T12:00:00Z',
    processadoEm: '2026-12-05T12:00:05Z',
    prontoParaConsulta: true,
    trechosIndexados: 30,
    totalTrechos: 30,
    erroDaIndexacao: null,
    paginasParaOcr: null,
    paginasLidasPorOcr: null,
    avisoDoOcr: null,
    podeLerPorOcr: false,
    ...mudancas,
  };
}
