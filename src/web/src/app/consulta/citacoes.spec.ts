import { separarCitacoes } from './citacoes';

describe('separarCitacoes', () => {
  it('separa texto e marcas de citação', () => {
    expect(separarCitacoes('O ritual dura uma noite [2]. Fim [1, 3]', 6)).toEqual([
      { tipo: 'texto', texto: 'O ritual dura uma noite ' },
      { tipo: 'citacao', texto: '[2]', numeros: [2] },
      { tipo: 'texto', texto: '. Fim ' },
      { tipo: 'citacao', texto: '[1, 3]', numeros: [1, 3] },
    ]);
  });

  it('marca sem fonte correspondente continua como texto', () => {
    expect(separarCitacoes('Inventado [9] e certo [1]', 2)).toEqual([
      { tipo: 'texto', texto: 'Inventado [9] e certo ' },
      { tipo: 'citacao', texto: '[1]', numeros: [1] },
    ]);
  });

  it('descarta só os números inválidos de uma marca', () => {
    expect(separarCitacoes('[1, 7]', 2)).toEqual([{ tipo: 'citacao', texto: '[1, 7]', numeros: [1] }]);
  });

  it('colchetes que não são citação ficam como texto', () => {
    expect(separarCitacoes('Teste [dificuldade 6]', 6)).toEqual([{ tipo: 'texto', texto: 'Teste [dificuldade 6]' }]);
  });
});
