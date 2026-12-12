import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { JogadorResposta, SessaoResposta } from '../api/models';
import { JogadoresDados } from '../campanhas/jogadores-dados';
import { SessoesDados, dataPorExtenso, hoje } from './sessoes-dados';
import { Sessoes } from './sessoes';

describe('Sessoes', () => {
  let dados: Record<'listar' | 'criar' | 'alterar' | 'excluir', ReturnType<typeof vi.fn>>;
  let jogadores: { listar: ReturnType<typeof vi.fn> };

  function sessao(mudancas: Partial<SessaoResposta>): SessaoResposta {
    return {
      id: 's1',
      data: '2026-12-20',
      plano: null,
      resumo: null,
      personagensPresentes: [],
      versao: 3,
      atualizadaEm: '2026-12-12T12:00:00Z',
      ...mudancas,
    };
  }

  const GRUPO: JogadorResposta[] = [
    { id: 'j1', nome: 'Ana', personagens: [{ id: 'p1', nome: 'Íris' }, { id: 'p2', nome: 'Bento' }] },
    { id: 'j2', nome: 'Caio', personagens: [{ id: 'p3', nome: '<b>Vento</b>' }] },
  ];

  const IGREJA = sessao({ plano: 'Cena na igreja.\nO padre mente.', personagensPresentes: ['p1', 'p3'] });

  async function renderizar(sessoes: SessaoResposta[] = [IGREJA], grupo: JogadorResposta[] = GRUPO) {
    dados = {
      listar: vi.fn().mockResolvedValue(sessoes),
      criar: vi.fn().mockResolvedValue(sessao({ id: 's9' })),
      alterar: vi.fn().mockResolvedValue(sessao({})),
      excluir: vi.fn().mockResolvedValue(undefined),
    };
    jogadores = { listar: vi.fn().mockResolvedValue(grupo) };
    TestBed.configureTestingModule({
      imports: [Sessoes],
      providers: [
        provideRouter([]),
        { provide: SessoesDados, useValue: dados },
        { provide: JogadoresDados, useValue: jogadores },
      ],
    });
    const fixture = TestBed.createComponent(Sessoes);
    fixture.componentRef.setInput('campanhaId', 'c1');
    await fixture.whenStable();
    return fixture;
  }

  function botao(tela: HTMLElement, texto: string, indice = 0): HTMLButtonElement {
    return [...tela.querySelectorAll('button')].filter((b) => b.textContent!.trim() === texto)[indice];
  }

  function digitar(campo: HTMLInputElement | HTMLTextAreaElement, valor: string) {
    campo.value = valor;
    campo.dispatchEvent(new Event('input'));
  }

  function enviar(formulario: HTMLFormElement) {
    formulario.dispatchEvent(new Event('submit', { cancelable: true }));
  }

  function caixas(formulario: HTMLFormElement): HTMLInputElement[] {
    return [...formulario.querySelectorAll<HTMLInputElement>('input[type="checkbox"]')];
  }

  it('mostra data, presentes, ausentes e o plano como texto', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    expect(tela.querySelector('.sessao h3')!.textContent).toBe('20/12/2026');
    expect(tela.querySelector('.presencas')!.textContent).toBe('Presentes: Íris e <b>Vento</b>. Ausente: Bento.');
    expect(tela.querySelector('.sessao b')).toBeNull();
    expect(tela.querySelector('.plano-da-sessao')!.textContent).toBe('Cena na igreja.\nO padre mente.');
  });

  it('cada sessão leva à Mesa dela', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    const link = [...tela.querySelectorAll('a')].find((a) => a.textContent!.trim() === 'Abrir a Mesa')!;
    expect(link.getAttribute('href')).toBe('/campanhas/c1/sessoes/s1/mesa');
  });

  it('sem sessões, avisa e só oferece o botão de nova sessão', async () => {
    const tela = (await renderizar([])).nativeElement as HTMLElement;

    expect(tela.textContent).toContain('Nenhuma sessão.');
    expect(tela.querySelector('form')).toBeNull();
    expect(botao(tela, 'Nova sessão')).toBeTruthy();
  });

  it('nova sessão vem com hoje e todos os personagens atuais marcados', async () => {
    const fixture = await renderizar([]);
    const tela = fixture.nativeElement as HTMLElement;
    // Um personagem criado depois de abrir a página, na seção de jogadores.
    jogadores.listar.mockResolvedValue([...GRUPO, { id: 'j3', nome: 'Davi', personagens: [{ id: 'p4', nome: 'Novo' }] }]);

    botao(tela, 'Nova sessão').click();
    await fixture.whenStable();
    const formulario = tela.querySelector('form')!;
    expect(formulario.querySelector<HTMLInputElement>('input[type="date"]')!.value).toBe(hoje());
    expect(caixas(formulario).map((c) => c.checked)).toEqual([true, true, true, true]);

    caixas(formulario)[1].click(); // Bento falta
    digitar(formulario.querySelector('textarea')!, 'Missão paralela no porto.');
    enviar(formulario);
    await fixture.whenStable();

    expect(dados.criar).toHaveBeenCalledWith('c1', { data: hoje(), plano: 'Missão paralela no porto.' }, ['p1', 'p3', 'p4']);
    expect(dados.listar).toHaveBeenCalledTimes(2);
    expect(tela.querySelector('form')).toBeNull();
  });

  it('sem data, não chega à API', async () => {
    const fixture = await renderizar([]);
    const tela = fixture.nativeElement as HTMLElement;

    botao(tela, 'Nova sessão').click();
    await fixture.whenStable();
    const formulario = tela.querySelector('form')!;
    digitar(formulario.querySelector<HTMLInputElement>('input[type="date"]')!, '');
    enviar(formulario);
    await fixture.whenStable();

    expect(dados.criar).not.toHaveBeenCalled();
    expect(tela.textContent).toContain('Informe a data.');
  });

  it('edita no lugar com a versão lida e troca a presença', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    botao(tela, 'Editar').click();
    await fixture.whenStable();
    const edicao = tela.querySelector<HTMLFormElement>('.sessao form')!;
    expect(caixas(edicao).map((c) => c.checked)).toEqual([true, false, true]);
    caixas(edicao)[2].click(); // Vento sai
    caixas(edicao)[1].click(); // Bento entra
    digitar(edicao.querySelector<HTMLInputElement>('input[type="date"]')!, '2026-12-27');
    enviar(edicao);
    await fixture.whenStable();

    expect(dados.alterar).toHaveBeenCalledWith(
      'c1',
      's1',
      { data: '2026-12-27', plano: 'Cena na igreja.\nO padre mente.' },
      ['p1', 'p2'],
      3,
    );
    expect(tela.querySelector('.sessao form')).toBeNull();
  });

  it('409 mantém o texto em edição e mostra o aviso', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.alterar.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'A sessão foi alterada em outra aba ou janela.' } }),
    );

    botao(tela, 'Editar').click();
    await fixture.whenStable();
    digitar(tela.querySelector<HTMLTextAreaElement>('.sessao form textarea')!, 'Texto que não pode sumir');
    enviar(tela.querySelector<HTMLFormElement>('.sessao form')!);
    await fixture.whenStable();

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('outra aba');
    expect(tela.querySelector<HTMLTextAreaElement>('.sessao form textarea')!.value).toBe('Texto que não pode sumir');
  });

  it('personagem que sumiu aparece como alerta geral', async () => {
    const fixture = await renderizar([]);
    const tela = fixture.nativeElement as HTMLElement;
    dados.criar.mockRejectedValue(
      new HttpErrorResponse({
        status: 400,
        error: { errors: { PersonagensPresentes: ['Algum personagem escolhido não existe mais. Recarregue a página.'] } },
      }),
    );

    botao(tela, 'Nova sessão').click();
    await fixture.whenStable();
    enviar(tela.querySelector('form')!);
    await fixture.whenStable();

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('não existe mais');
    expect(tela.querySelector('form')).not.toBeNull();
  });

  it('sem personagens na campanha, diz isso na lista e no formulário', async () => {
    const fixture = await renderizar([sessao({})], []);
    const tela = fixture.nativeElement as HTMLElement;

    expect(tela.querySelector('.presencas')!.textContent).toBe('Nenhum personagem cadastrado.');
    botao(tela, 'Editar').click();
    await fixture.whenStable();
    expect(tela.querySelector('.sessao form')!.textContent).toContain('Nenhum personagem cadastrado na campanha.');
  });

  it('só exclui com confirmação', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);

    botao(tela, 'Excluir').click();
    await fixture.whenStable();
    botao(tela, 'Excluir').click();
    await fixture.whenStable();

    expect(confirmar.mock.calls[0][0]).toBe('Excluir a sessão de 20/12/2026?');
    expect(dados.excluir).toHaveBeenCalledTimes(1);
    expect(dados.excluir).toHaveBeenCalledWith('c1', 's1');
    confirmar.mockRestore();
  });
  describe('encerramento', () => {
    it('sessão sem resumo leva ao encerramento; encerrada mostra o resumo e não abre mais a Mesa', async () => {
      const encerrada = sessao({ id: 's2', data: '2026-12-06', plano: 'Plano antigo', resumo: 'O guarda virou aliado.' });
      const tela = (await renderizar([IGREJA, encerrada])).nativeElement as HTMLElement;

      const [aberta, fechada] = [...tela.querySelectorAll<HTMLElement>('.sessao')];
      const links = (el: HTMLElement) => [...el.querySelectorAll('a')].map((a) => [a.textContent!.trim(), a.getAttribute('href')]);
      expect(links(aberta)).toEqual([
        ['Abrir a Mesa', '/campanhas/c1/sessoes/s1/mesa'],
        ['Encerrar', '/campanhas/c1/sessoes/s1/encerramento'],
      ]);
      expect(links(fechada)).toEqual([['Ver o resumo', '/campanhas/c1/sessoes/s2/encerramento']]);
      expect(fechada.querySelector('.selo')!.textContent!.trim()).toBe('Encerrada');
      expect(fechada.querySelector('.plano-da-sessao')!.textContent).toBe('O guarda virou aliado.');
      expect(aberta.querySelector('.selo')).toBeNull();
    });

    it('avisa as sessões passadas sem resumo, sem contar as de hoje em diante', async () => {
      const ontem = sessao({ id: 's2', data: '2000-01-01' });
      const antiga = sessao({ id: 's3', data: '2000-01-02' });
      const resumida = sessao({ id: 's4', data: '2000-01-03', resumo: 'Feito.' });
      const deHoje = sessao({ id: 's5', data: hoje() });

      const tela = (await renderizar([deHoje, resumida, antiga, ontem])).nativeElement as HTMLElement;

      expect(tela.querySelector('.aviso')!.textContent).toContain('2 sessões passadas estão sem resumo');
    });

    it('sem sessões passadas abertas, não há aviso', async () => {
      const tela = (await renderizar([IGREJA, sessao({ id: 's2', data: '2000-01-01', resumo: 'Feito.' })])).nativeElement as HTMLElement;

      expect(tela.querySelector('.aviso')).toBeNull();
    });
  });

});

describe('datas da sessão', () => {
  it('hoje usa o dia local, não o de UTC', () => {
    // 23h30 do dia 20 no fuso local: em UTC-3 já seria dia 21.
    expect(hoje(new Date(2026, 11, 20, 23, 30))).toBe('2026-12-20');
    expect(hoje(new Date(2026, 0, 5))).toBe('2026-01-05');
  });

  it('data por extenso não volta um dia', () => {
    expect(dataPorExtenso('2026-12-20')).toBe('20/12/2026');
    expect(dataPorExtenso('2027-01-01')).toBe('01/01/2027');
  });

});
