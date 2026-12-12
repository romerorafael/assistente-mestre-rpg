import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ElementoResposta } from '../../api/models';
import { ElementosDados } from '../elementos-dados';
import { Elementos } from './elementos';

describe('Elementos', () => {
  let dados: Record<'listar' | 'criar' | 'alterar' | 'excluir', ReturnType<typeof vi.fn>>;

  function elemento(mudancas: Partial<ElementoResposta>): ElementoResposta {
    return {
      id: 'e1',
      tipo: 'Pnj',
      nome: 'Zelador',
      descricao: null,
      situacao: 'Planejado',
      versao: 7,
      atualizadoEm: '2026-12-11T12:00:00Z',
      ...mudancas,
    };
  }

  const ZELADOR = elemento({ descricao: 'Sabe demais.\nMente pouco.' });
  const TORRE = elemento({ id: 'e2', tipo: 'Local', nome: '<b>Torre</b>', situacao: 'Ocorrido' });

  async function renderizar(elementos: ElementoResposta[] = [ZELADOR, TORRE]) {
    dados = {
      listar: vi.fn().mockResolvedValue(elementos),
      criar: vi.fn().mockResolvedValue(elemento({ id: 'e9' })),
      alterar: vi.fn().mockResolvedValue(elemento({})),
      excluir: vi.fn().mockResolvedValue(undefined),
    };
    TestBed.configureTestingModule({
      imports: [Elementos],
      providers: [{ provide: ElementosDados, useValue: dados }],
    });
    const fixture = TestBed.createComponent(Elementos);
    fixture.componentRef.setInput('campanhaId', 'c1');
    await fixture.whenStable();
    return fixture;
  }

  function botao(tela: HTMLElement, texto: string, indice = 0): HTMLButtonElement {
    return [...tela.querySelectorAll('button')].filter((b) => b.textContent!.trim() === texto)[indice];
  }

  function digitar(campo: HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement, valor: string) {
    campo.value = valor;
    // O navegador dispara "input" também num select; o [formField] ouve o "input".
    campo.dispatchEvent(new Event('input'));
  }

  function enviar(formulario: HTMLFormElement) {
    formulario.dispatchEvent(new Event('submit', { cancelable: true }));
  }

  /** O formulário de novo elemento é sempre o último da seção. */
  function formularioNovo(tela: HTMLElement): HTMLFormElement {
    return [...tela.querySelectorAll('form')].at(-1)!;
  }

  it('agrupa por tipo, sem grupos vazios, com o texto do mestre como texto', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    expect([...tela.querySelectorAll('.grupo-de-elementos')].map((h) => h.textContent)).toEqual(['PNJs', 'Locais']);
    expect([...tela.querySelectorAll('.elemento h4')].map((h) => h.textContent)).toEqual(['Zelador', '<b>Torre</b>']);
    expect(tela.querySelector('.elemento b')).toBeNull();
    expect(tela.querySelector('.descricao-do-elemento')!.textContent).toBe('Sabe demais.\nMente pouco.');
    expect([...tela.querySelectorAll('.elemento .selo')].map((s) => s.textContent!.trim())).toEqual(['Planejado', 'Ocorrido']);
  });

  it('sem elementos, avisa e oferece só o formulário de novo, sem a situação', async () => {
    const tela = (await renderizar([])).nativeElement as HTMLElement;

    expect(tela.textContent).toContain('Nenhum elemento da história.');
    expect(tela.querySelectorAll('form').length).toBe(1);
    expect(formularioNovo(tela).querySelectorAll('select').length).toBe(1);
  });

  it('adiciona com o tipo escolhido, mantém o tipo e limpa o resto', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const formulario = formularioNovo(tela);
    const tipo = formulario.querySelector('select')!;

    digitar(tipo, 'Criatura');
    digitar(formulario.querySelector('input')!, 'Lobo cinzento');
    digitar(formulario.querySelector('textarea')!, 'Caça em bando.');
    enviar(formulario);
    await fixture.whenStable();

    expect(dados.criar).toHaveBeenCalledWith('c1', {
      tipo: 'Criatura',
      nome: 'Lobo cinzento',
      descricao: 'Caça em bando.',
      situacao: 'Planejado',
    });
    expect(dados.listar).toHaveBeenCalledTimes(2);
    expect(formulario.querySelector('input')!.value).toBe('');
    expect(tipo.value).toBe('Criatura');
  });

  it('sem nome, não chega à API', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    digitar(formularioNovo(tela).querySelector('input')!, '   ');
    enviar(formularioNovo(tela));
    await fixture.whenStable();

    expect(dados.criar).not.toHaveBeenCalled();
    expect(tela.textContent).toContain('Informe o nome.');
  });

  it('edita no lugar com a versão lida e marca como ocorrido', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    botao(tela, 'Editar').click();
    await fixture.whenStable();
    const edicao = tela.querySelector<HTMLFormElement>('.elemento form')!;
    const [, situacao] = [...edicao.querySelectorAll('select')];
    expect(edicao.querySelector('input')!.value).toBe('Zelador');
    digitar(situacao, 'Ocorrido');
    enviar(edicao);
    await fixture.whenStable();

    expect(dados.alterar).toHaveBeenCalledWith(
      'c1',
      'e1',
      { tipo: 'Pnj', nome: 'Zelador', descricao: 'Sabe demais.\nMente pouco.', situacao: 'Ocorrido' },
      7,
    );
    expect(tela.querySelector('.elemento form')).toBeNull();
  });

  it('409 mantém o texto em edição e mostra o aviso', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.alterar.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'O elemento foi alterado em outra aba ou janela.' } }),
    );

    botao(tela, 'Editar').click();
    await fixture.whenStable();
    const edicao = tela.querySelector<HTMLFormElement>('.elemento form')!;
    digitar(edicao.querySelector('textarea')!, 'Texto que não pode sumir');
    enviar(edicao);
    await fixture.whenStable();

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('outra aba');
    expect(tela.querySelector<HTMLTextAreaElement>('.elemento form textarea')!.value).toBe('Texto que não pode sumir');
  });

  it('cancelar a edição não salva', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    botao(tela, 'Editar').click();
    await fixture.whenStable();
    botao(tela, 'Cancelar').click();
    await fixture.whenStable();

    expect(dados.alterar).not.toHaveBeenCalled();
    expect(tela.querySelector('.elemento form')).toBeNull();
  });

  it('só exclui com confirmação', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);

    botao(tela, 'Excluir', 1).click();
    await fixture.whenStable();
    botao(tela, 'Excluir', 1).click();
    await fixture.whenStable();

    expect(confirmar.mock.calls[0][0]).toBe('Excluir o elemento "<b>Torre</b>"?');
    expect(dados.excluir).toHaveBeenCalledTimes(1);
    expect(dados.excluir).toHaveBeenCalledWith('c1', 'e2');
    confirmar.mockRestore();
  });

  it('limite atingido aparece como alerta perto do formulário', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.criar.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'Limite de 200 elementos por campanha atingido.' } }),
    );

    digitar(formularioNovo(tela).querySelector('input')!, 'Mais um');
    enviar(formularioNovo(tela));
    await fixture.whenStable();

    const alerta = tela.querySelector('[role="alert"]')!;
    expect(alerta.textContent).toContain('Limite de 200');
    expect(alerta.nextElementSibling).toBe(formularioNovo(tela));
  });
});
