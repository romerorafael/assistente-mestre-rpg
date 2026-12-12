import { CampanhaResposta } from '../api/models';

/** Campanha para os testes; cada teste muda só o que importa para ele. */
export function campanhaDeTeste(mudancas: Partial<CampanhaResposta> = {}): CampanhaResposta {
  return {
    id: 'campanha-1',
    nome: 'Vale sombrio',
    sistema: null,
    edicao: null,
    ambientacao: null,
    historiaTroncal: null,
    anotacoes: null,
    versao: 1,
    criadaEm: '2026-12-09T12:00:00Z',
    atualizadaEm: '2026-12-09T12:00:00Z',
    livros: [],
    alertas: [],
    ...mudancas,
  };
}
