export type ParteDaResposta =
  | { tipo: 'texto'; texto: string }
  | { tipo: 'citacao'; texto: string; numeros: number[] };

/** Mesmo padrão da API (LeitorDeCitacoes): [2], [1, 3], [1; 2], [3 e 5]. */
const MARCA = /\[\s*\d{1,3}(?:\s*(?:,|;|e)\s*\d{1,3})*\s*\]/g;

/**
 * Separa o texto da IA em texto comum e marcas de citação, para que cada marca vire um
 * botão que leva à fonte. Uma marca sem fonte correspondente continua como texto: o
 * número saiu da IA, e livro e página só vêm do banco (ADR 0013).
 */
export function separarCitacoes(resposta: string, quantidadeDeFontes: number): ParteDaResposta[] {
  const partes: ParteDaResposta[] = [];
  let inicio = 0;
  for (const marca of resposta.matchAll(MARCA)) {
    const numeros = [...marca[0].matchAll(/\d{1,3}/g)]
      .map((n) => Number(n[0]))
      .filter((n) => n >= 1 && n <= quantidadeDeFontes);
    if (numeros.length === 0) {
      continue;
    }
    if (marca.index > inicio) {
      partes.push({ tipo: 'texto', texto: resposta.slice(inicio, marca.index) });
    }
    partes.push({ tipo: 'citacao', texto: marca[0], numeros });
    inicio = marca.index + marca[0].length;
  }
  if (inicio < resposta.length) {
    partes.push({ tipo: 'texto', texto: resposta.slice(inicio) });
  }
  return partes;
}
