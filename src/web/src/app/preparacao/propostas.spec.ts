import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { PropostaResposta } from '../api/models';
import { Propostas } from './propostas';
import { PropostasDados, rotuloDaProposta } from './propostas-dados';

describe('Propostas', () => {
  let dados: Record<'listar' | 'aprovar' | 'recusar', ReturnType<typeof vi.fn>>;

  function proposta(mudancas: Partial<PropostaResposta>): PropostaResposta {
    return {
      id: 'p1',
      conversaId: 'v1',
      sessaoId: null,
      tipo: 'NovoElemento',
      tipoDoElemento: 'Pnj',
      nome: 'Velha Ruth',
      texto: 'Vigia a ponte.',
      elementoId: null,
      nomeDoElemento: null,
      criadaEm: '',
      versao: 3,
      ...mudancas,
    };
  }

  const RUTH = proposta({});
  const ACRESCIMO = proposta({ id: 'p2', tipo: 'AcrescimoNaHistoriaTroncal', tipoDoElemento: null, nome: null, texto: '<b>O grupo</b> cruzou a ponte.' });

  async function renderizar(propostas: PropostaResposta[] = [RUTH, ACRESCIMO]) {
    dados = {
      listar: vi.fn().mockResolvedValue(propostas),
      aprovar: vi.fn().mockResolvedValue({ elementoId: 'e1' }),
      recusar: vi.fn().mockResolvedValue(undefined),
    };
    TestBed.configureTestingModule({ imports: [Propostas], providers: [{ provide: PropostasDados, useValue: dados }] });
    const fixture = TestBed.createComponent(Propostas);
    fixture.componentRef.setInput('campanhaId', 'c1');
    await fixture.whenStable();
    return fixture;
  }

  function botao(tela: HTMLElement, texto: string, indice = 0): HTMLButtonElement {
    return [...tela.querySelectorAll('button')].filter((b) => b.textContent!.trim() === texto)[indice];
  }

  async function clicar(fixture: Awaited<ReturnType<typeof renderizar>>, texto: string, indice = 0) {
    botao(fixture.nativeElement, texto, indice).click();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('lista com o tipo, o nome e o texto como texto', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    const itens = [...tela.querySelectorAll('.proposta')];
    expect(itens.map((i) => i.querySelector('.tipo-da-proposta')!.textContent!.trim())).toEqual([
      'Novo elemento: PNJ',
      'Acréscimo à história troncal',
    ]);
    expect(itens[0].querySelector('h3')!.textContent).toBe('Velha Ruth');
    expect(itens[1].querySelector('h3')).toBeNull();
    expect(itens[1].querySelector('.texto-da-proposta')!.textContent).toBe('<b>O grupo</b> cruzou a ponte.');
    expect(tela.querySelector('b')).toBeNull();
  });

  it('sem pendentes, explica de onde vêm', async () => {
    const tela = (await renderizar([])).nativeElement as HTMLElement;

    expect(tela.textContent).toContain('Nenhuma proposta pendente');
  });

  it('aprovar sem editar manda o texto da IA, tira da lista e avisa o pai', async () => {
    const fixture = await renderizar();
    const aprovadas: PropostaResposta[] = [];
    fixture.componentInstance.aprovada.subscribe((p) => aprovadas.push(p));

    await clicar(fixture, 'Aprovar');

    expect(dados.aprovar).toHaveBeenCalledWith('c1', RUTH, { tipoDoElemento: 'Pnj', nome: 'Velha Ruth', texto: 'Vigia a ponte.' });
    expect(aprovadas).toEqual([RUTH]);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('.proposta')).toHaveLength(1);
  });

  it('editar antes de aprovar manda o que o mestre mudou', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    await clicar(fixture, 'Editar');
    const nome = tela.querySelector<HTMLInputElement>('.proposta input')!;
    nome.value = 'Ruth, a vigia';
    nome.dispatchEvent(new Event('input'));
    const tipo = tela.querySelector<HTMLSelectElement>('.proposta select')!;
    tipo.value = 'Criatura';
    tipo.dispatchEvent(new Event('input'));
    tela.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();

    expect(dados.aprovar).toHaveBeenCalledWith('c1', RUTH, { tipoDoElemento: 'Criatura', nome: 'Ruth, a vigia', texto: 'Vigia a ponte.' });
  });

  it('acréscimo em edição não mostra tipo nem nome', async () => {
    const fixture = await renderizar([ACRESCIMO]);
    const tela = fixture.nativeElement as HTMLElement;

    await clicar(fixture, 'Editar');

    expect(tela.querySelector('.proposta select')).toBeNull();
    expect(tela.querySelector('.proposta input')).toBeNull();
    expect(tela.querySelector('.proposta label')!.textContent).toContain('Texto a acrescentar');
  });

  it('recusar tira da lista sem avisar o pai', async () => {
    const fixture = await renderizar();
    const aprovadas: PropostaResposta[] = [];
    fixture.componentInstance.aprovada.subscribe((p) => aprovadas.push(p));

    await clicar(fixture, 'Recusar', 1);

    expect(dados.recusar).toHaveBeenCalledWith('c1', 'p2');
    expect(aprovadas).toEqual([]);
    expect([...(fixture.nativeElement as HTMLElement).querySelectorAll('.proposta h3')].map((h) => h.textContent)).toEqual(['Velha Ruth']);
  });

  it('recusa da API aparece na própria proposta e ela fica na lista', async () => {
    const fixture = await renderizar();
    dados.aprovar.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'O texto passaria do limite da história troncal (20.000 caracteres).' } }),
    );

    await clicar(fixture, 'Aprovar', 1);

    const itens = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.proposta')];
    expect(itens).toHaveLength(2);
    expect(itens[1].querySelector('[role="alert"]')!.textContent).toContain('passaria do limite');
    expect(itens[0].querySelector('[role="alert"]')).toBeNull();
  });

  it('nome vazio recusado pela API abre a edição', async () => {
    const fixture = await renderizar();
    dados.aprovar.mockRejectedValue(new HttpErrorResponse({ status: 400, error: { errors: { Nome: ['Informe o nome.'] } } }));

    await clicar(fixture, 'Aprovar');

    const tela = fixture.nativeElement as HTMLElement;
    expect(tela.querySelector('.proposta form')).not.toBeNull();
    expect(tela.querySelector('.proposta [role="alert"]')!.textContent).toContain('Informe o nome.');
  });

  it('rótulos dos tipos', () => {
    expect(rotuloDaProposta(proposta({ tipoDoElemento: 'Faccao' }))).toBe('Novo elemento: Facção');
    expect(rotuloDaProposta(proposta({ tipo: 'AcrescimoNaAmbientacao' }))).toBe('Acréscimo à ambientação');
  });

  describe('do encerramento', () => {
    const MARCAR = proposta({
      id: 'p3', conversaId: null, sessaoId: 's1', tipo: 'MarcarComoOcorrido', tipoDoElemento: null, nome: null,
      texto: 'O padre apareceu no mercado.', elementoId: 'e1', nomeDoElemento: '<i>Padre</i> Anselmo',
    });
    const ACRESCENTAR = proposta({
      id: 'p4', conversaId: null, sessaoId: 's1', tipo: 'AcrescimoNoElemento', tipoDoElemento: null, nome: null,
      texto: 'Virou aliado.', elementoId: 'e1', nomeDoElemento: 'Padre Anselmo',
    });
    const NOVO = proposta({ id: 'p5', conversaId: null, sessaoId: 's1', tipo: 'NovoElementoOcorrido', nome: 'Guarda Nunes' });
    const DE_OUTRA_SESSAO = proposta({ id: 'p6', conversaId: null, sessaoId: 's2', tipo: 'NovoElementoOcorrido', nome: 'Outro' });

    it('rótulos mostram o elemento afetado, ou que ele foi excluído', () => {
      expect(rotuloDaProposta(MARCAR)).toBe('Marcar como ocorrido: <i>Padre</i> Anselmo');
      expect(rotuloDaProposta(ACRESCENTAR)).toBe('Acréscimo em Padre Anselmo');
      expect(rotuloDaProposta({ ...ACRESCENTAR, elementoId: null, nomeDoElemento: null })).toBe('Acréscimo em elemento excluído');
      expect(rotuloDaProposta(NOVO)).toBe('Novo elemento, já ocorrido: PNJ');
    });

    it('com a sessão, mostra só as dela, e o nome do elemento como texto', async () => {
      dados = {
        listar: vi.fn().mockResolvedValue([RUTH, MARCAR, NOVO, DE_OUTRA_SESSAO]),
        aprovar: vi.fn().mockResolvedValue({ elementoId: null }),
        recusar: vi.fn().mockResolvedValue(undefined),
      };
      TestBed.configureTestingModule({ imports: [Propostas], providers: [{ provide: PropostasDados, useValue: dados }] });
      const fixture = TestBed.createComponent(Propostas);
      fixture.componentRef.setInput('campanhaId', 'c1');
      fixture.componentRef.setInput('sessaoId', 's1');
      await fixture.whenStable();
      const tela = fixture.nativeElement as HTMLElement;

      expect([...tela.querySelectorAll('.proposta h3, .proposta .tipo-da-proposta')].map((e) => e.textContent!.trim())).toEqual([
        'Marcar como ocorrido: <i>Padre</i> Anselmo',
        'Novo elemento, já ocorrido: PNJ',
        'Guarda Nunes',
      ]);
      expect(tela.querySelector('i')).toBeNull();
    });

    it('marcar como ocorrido não tem edição; acréscimo no elemento edita só o texto', async () => {
      const fixture = await renderizar([MARCAR, ACRESCENTAR]);
      const [marcar, acrescentar] = [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('.proposta')];
      expect(botao(marcar, 'Editar')).toBeUndefined();

      botao(acrescentar, 'Editar').click();
      await fixture.whenStable();

      expect(acrescentar.querySelector('select')).toBeNull();
      expect(acrescentar.querySelector('input[type="text"]')).toBeNull();
      expect(acrescentar.querySelector('label')!.textContent).toContain('Texto a acrescentar');
    });

    it('novo elemento já ocorrido edita tipo e nome, como o da preparação', async () => {
      const fixture = await renderizar([NOVO]);
      const tela = fixture.nativeElement as HTMLElement;

      botao(tela, 'Editar').click();
      await fixture.whenStable();

      expect(tela.querySelector('.proposta select')).not.toBeNull();
      expect(tela.querySelector<HTMLInputElement>('.proposta input[type="text"]')!.value).toBe('Guarda Nunes');
    });
  });
});
