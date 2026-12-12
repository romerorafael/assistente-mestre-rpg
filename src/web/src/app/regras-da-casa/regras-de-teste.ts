import { RegrasDaCasaResposta } from '../api/models';

/** Resposta da listagem de regras para testes; vazia por padrão. Só dados, sem o vi do Vitest. */
export function respostaDeRegras(mudancas: Partial<RegrasDaCasaResposta> = {}): RegrasDaCasaResposta {
  return { regras: [], caracteresUsados: 0, caracteresPermitidos: 1000, ...mudancas };
}
