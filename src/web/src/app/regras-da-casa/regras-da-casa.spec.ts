import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { RegraDaCasaResposta } from '../api/models';
import { RegrasDaCasa } from './regras-da-casa';
import { RegrasDaCasaDados } from './regras-da-casa-dados';
import { respostaDeRegras } from './regras-de-teste';

describe('RegrasDaCasa', () => {
  let dados: Record<'listar' | 'criar' | 'alterar' | 'excluir', ReturnType<typeof vi.fn>>;

  const REGRAS: RegraDaCasaResposta[] = [
    { id: 'r1', texto: 'Rituais duram metade.', campanhaId: null },
    { id: 'r2', texto: '<b>Cura</b> dobrada.', campanhaId: null },
  ];

  async function renderizar(campanhaId: string | null = null, caracteresUsados = 40) {
    dados = {
      listar: vi.fn().mockResolvedValue(respostaDeRegras({ regras: REGRAS, caracteresUsados })),
      criar: vi.fn().mockResolvedValue(undefined),
      alterar: vi.fn(),
      excluir: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [RegrasDaCasa],
      providers: [{ provide: RegrasDaCasaDados, useValue: dados }],
    });
    const fixture = TestBed.createComponent(RegrasDaCasa);
    fixture.componentRef.setInput('campanhaId', campanhaId);
    await fixture.whenStable();
    return fixture;
  }

  function botao(tela: HTMLElement, texto: string, indice = 0): HTMLButtonElement {
    return [...tela.querySelectorAll('button')].filter((b) => b.textContent!.trim() === texto)[indice];
  }

  async function adicionar(fixture: Awaited<ReturnType<typeof renderizar>>, texto: string) {
    const tela = fixture.nativeElement as HTMLElement;
    const campo = tela.querySelector<HTMLTextAreaElement>('form textarea')!;
    campo.value = texto;
    campo.dispatchEvent(new Event('input'));
    tela.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
    return campo;
  }

  it('lista as regras como texto, com o uso do limite', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    expect(dados.listar).toHaveBeenCalledWith(null);
    expect([...tela.querySelectorAll('.texto-da-regra')].map((p) => p.textContent)).toEqual([
      'Rituais duram metade.',
      '<b>Cura</b> dobrada.',
    ]);
    expect(tela.querySelector('.regras b')).toBeNull();
    expect(tela.textContent).toContain('40 de 1000 caracteres usados.');
    expect(tela.textContent).toContain('Valem em todas as consultas.');
  });

  it('com campanha, lista e cria só nela', async () => {
    const fixture = await renderizar('c1');
    const tela = fixture.nativeElement as HTMLElement;

    await adicionar(fixture, 'Sem acerto critico.');

    expect(dados.listar).toHaveBeenCalledWith('c1');
    expect(dados.criar).toHaveBeenCalledWith('Sem acerto critico.', 'c1');
    expect(dados.listar).toHaveBeenCalledTimes(2);
    expect(tela.textContent).toContain('Valem só nas consultas desta campanha');
  });

  it('regra vazia não chega à API', async () => {
    const fixture = await renderizar();

    await adicionar(fixture, '   ');

    expect(dados.criar).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Escreva a regra.');
  });

  it('limite de caracteres da API aparece e mantém o texto digitado', async () => {
    const fixture = await renderizar(null, 900);
    const tela = fixture.nativeElement as HTMLElement;
    dados.criar.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'As regras da biblioteca passariam de 1000 caracteres.' } }),
    );

    const campo = await adicionar(fixture, 'Uma regra comprida.');

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('passariam de 1000');
    expect(campo.value).toBe('Uma regra comprida.');
    expect(tela.querySelector('.dica[data-tom="atencao"]')).not.toBeNull();
  });

  it('edita no lugar e salva o texto sem espaços nas pontas', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.alterar.mockResolvedValue({ ...REGRAS[0], texto: 'Rituais duram um terço.' });

    botao(tela, 'Editar').click();
    await fixture.whenStable();
    const campo = tela.querySelector<HTMLTextAreaElement>('.regra textarea')!;
    expect(campo.value).toBe('Rituais duram metade.');
    campo.value = '  Rituais duram um terço. ';
    campo.dispatchEvent(new Event('input'));
    botao(tela, 'Salvar').click();
    await fixture.whenStable();

    expect(dados.alterar).toHaveBeenCalledWith('r1', 'Rituais duram um terço.');
    expect(tela.querySelector('.regra textarea')).toBeNull();
  });

  it('exclui só com confirmação', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.excluir.mockResolvedValue(undefined);
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);

    botao(tela, 'Excluir', 1).click();
    await fixture.whenStable();
    botao(tela, 'Excluir', 1).click();
    await fixture.whenStable();

    expect(confirmar.mock.calls[0][0]).toContain('<b>Cura</b> dobrada.');
    expect(dados.excluir).toHaveBeenCalledTimes(1);
    expect(dados.excluir).toHaveBeenCalledWith('r2');
    confirmar.mockRestore();
  });
});
