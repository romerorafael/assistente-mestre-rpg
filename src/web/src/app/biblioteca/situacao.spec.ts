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
