import { livroDeTeste } from './livro-de-teste';
import { descreverSituacao, formatarTamanho } from './situacao';

describe('descreverSituacao', () => {
  it('livro na fila ou sendo lido continua em andamento', () => {
    expect(descreverSituacao(livroDeTeste({ situacao: 'Pendente' }))).toMatchObject({
      rotulo: 'Na fila',
      emAndamento: true,
    });
    expect(descreverSituacao(livroDeTeste({ situacao: 'Processando' })).emAndamento).toBe(true);
  });

  it('falha mostra o erro vindo da API', () => {
    const descricao = descreverSituacao(livroDeTeste({ situacao: 'Falhou', erro: 'O PDF está protegido por senha.' }));

    expect(descricao).toMatchObject({ rotulo: 'Falhou', tom: 'erro', emAndamento: false });
    expect(descricao.aviso).toBe('O PDF está protegido por senha.');
  });

  it('livro escaneado avisa que as páginas ficam fora da consulta', () => {
    const descricao = descreverSituacao(
      livroDeTeste({ totalPaginas: 313, paginasSemTexto: 313, pareceEscaneado: true }),
    );

    expect(descricao.tom).toBe('atencao');
    expect(descricao.aviso).toContain('Parece escaneado: 313 de 313 páginas');
  });

  it('poucas páginas sem texto geram só uma nota, no singular quando é uma', () => {
    expect(descreverSituacao(livroDeTeste({ paginasSemTexto: 1 })).aviso).toBe(
      '1 página sem texto fica fora da consulta.',
    );
    expect(descreverSituacao(livroDeTeste({ paginasSemTexto: 0 })).aviso).toBeNull();
  });

  it('mostra o progresso do OCR enquanto lê', () => {
    const descricao = descreverSituacao(
      livroDeTeste({ situacao: 'Processando', paginasParaOcr: 313, paginasLidasPorOcr: 40 }),
    );

    expect(descricao).toMatchObject({ rotulo: 'Lendo por OCR: 40 de 313 páginas…', emAndamento: true });
  });

  it('páginas lidas por OCR pedem para conferir as citações no PDF', () => {
    const descricao = descreverSituacao(
      livroDeTeste({ paginasParaOcr: 313, paginasLidasPorOcr: 310, paginasSemTexto: 3 }),
    );

    expect(descricao.aviso).toBe(
      '310 páginas foram lidas por OCR: o texto pode ter erros; confira as citações delas no PDF. ' +
        '3 páginas sem texto ficam fora da consulta.',
    );
    expect(descricao).toMatchObject({ tom: 'neutro', oferecerOcr: false });
  });

  it('idioma sem pacote mostra o aviso e oferece ler de novo por OCR', () => {
    const aviso = 'O Windows não tem o pacote de OCR do idioma es.';
    const descricao = descreverSituacao(
      livroDeTeste({
        paginasSemTexto: 4,
        pareceEscaneado: true,
        totalPaginas: 4,
        paginasParaOcr: 0,
        paginasLidasPorOcr: 0,
        avisoDoOcr: aviso,
        podeLerPorOcr: true,
      }),
    );

    expect(descricao.aviso).toContain(aviso);
    expect(descricao).toMatchObject({ tom: 'atencao', oferecerOcr: true });
  });

  it('livro enviado antes do OCR sugere ler por OCR; o que já passou por ele, sem aviso, não', () => {
    const antigo = descreverSituacao(livroDeTeste({ paginasSemTexto: 2, podeLerPorOcr: true }));
    const jaLido = descreverSituacao(
      livroDeTeste({ paginasSemTexto: 2, podeLerPorOcr: true, paginasParaOcr: 2, paginasLidasPorOcr: 0 }),
    );

    expect(antigo.aviso).toContain('Use "Ler por OCR"');
    expect(antigo.oferecerOcr).toBe(true);
    expect(jaLido.aviso).not.toContain('Ler por OCR');
    expect(jaLido.oferecerOcr).toBe(false);
  });

  it('livro lido mas ainda sem vetores mostra o preparo e continua em andamento', () => {
    const naFila = descreverSituacao(livroDeTeste({ prontoParaConsulta: false, totalTrechos: 0, trechosIndexados: 0 }));
    const preparando = descreverSituacao(livroDeTeste({ prontoParaConsulta: false, totalTrechos: 900, trechosIndexados: 120 }));

    expect(naFila).toMatchObject({ consulta: { texto: 'Na fila para a consulta.', tom: 'neutro' }, emAndamento: true });
    expect(preparando.consulta?.texto).toBe('Preparando para a consulta: 120 de 900 trechos.');
    expect(preparando.emAndamento).toBe(true);
  });

  it('livro pronto para consulta não mostra aviso de preparo e para de atualizar', () => {
    expect(descreverSituacao(livroDeTeste())).toMatchObject({ consulta: null, emAndamento: false });
  });

  it('erro na preparação aparece e não fica atualizando para sempre', () => {
    const descricao = descreverSituacao(
      livroDeTeste({ prontoParaConsulta: false, erroDaIndexacao: 'Não foi possível preparar o livro.' }),
    );

    expect(descricao).toMatchObject({
      consulta: { texto: 'Não foi possível preparar o livro.', tom: 'erro' },
      emAndamento: false,
    });
  });

  it('formata o tamanho em MB ou KB', () => {
    expect(formatarTamanho(16.4 * 1024 * 1024)).toBe('16,4 MB');
    expect(formatarTamanho(820 * 1024)).toBe('820 KB');
  });
});
