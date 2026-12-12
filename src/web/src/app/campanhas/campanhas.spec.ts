import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { CampanhaResumo } from '../api/models';
import { Campanhas } from './campanhas';
import { CampanhasDados } from './campanhas-dados';
import { campanhaDeTeste } from './campanha-de-teste';

describe('Campanhas', () => {
  let dados: { listar: ReturnType<typeof vi.fn>; criar: ReturnType<typeof vi.fn> };

  async function renderizar(campanhas: CampanhaResumo[] = []) {
    dados = {
      listar: vi.fn().mockResolvedValue(campanhas),
      criar: vi.fn().mockResolvedValue(campanhaDeTeste({ id: 'nova' })),
    };
    TestBed.configureTestingModule({
      imports: [Campanhas],
      providers: [provideRouter([]), { provide: CampanhasDados, useValue: dados }],
    });
    const fixture = TestBed.createComponent(Campanhas);
    await fixture.whenStable();
    return fixture;
  }

  async function criar(fixture: Awaited<ReturnType<typeof renderizar>>, nome: string) {
    const campo = fixture.nativeElement.querySelector('input') as HTMLInputElement;
    campo.value = nome;
    campo.dispatchEvent(new Event('input'));
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
  }

  const resumo = (mudancas: Partial<CampanhaResumo>): CampanhaResumo => ({
    id: 'c1',
    nome: 'Vale sombrio',
    sistema: null,
    edicao: null,
    quantidadeDeLivros: 0,
    atualizadaEm: '2026-12-09T12:00:00Z',
    ...mudancas,
  });

  it('lista as campanhas com link, sistema e quantidade de livros', async () => {
    const fixture = await renderizar([
      resumo({ id: 'c1', nome: 'Vale sombrio', sistema: 'Sistema A', edicao: '2ª edição', quantidadeDeLivros: 2 }),
      resumo({ id: 'c2', nome: 'Sem nada' }),
    ]);
    const tela = fixture.nativeElement as HTMLElement;

    expect([...tela.querySelectorAll('h3 a')].map((a) => a.getAttribute('href'))).toEqual(['/campanhas/c1', '/campanhas/c2']);
    expect(tela.textContent).toContain('Sistema A · 2ª edição');
    expect([...tela.querySelectorAll('.selo')].map((s) => s.textContent!.trim())).toEqual(['2 livros', 'Sem livros']);
  });

  it('sem campanhas, convida a criar a primeira', async () => {
    const fixture = await renderizar([]);

    expect(fixture.nativeElement.textContent).toContain('Nenhuma campanha ainda.');
  });

  it('cria a campanha e abre a página dela', async () => {
    const fixture = await renderizar();
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    await criar(fixture, 'Nova campanha');

    expect(dados.criar).toHaveBeenCalledWith(expect.objectContaining({ nome: 'Nova campanha', anotacoes: '' }));
    expect(navegar).toHaveBeenCalledWith(['/campanhas', 'nova']);
  });

  it('nome só com espaços não chega à API', async () => {
    const fixture = await renderizar();

    await criar(fixture, '   ');

    expect(dados.criar).not.toHaveBeenCalled();
    expect(fixture.nativeElement.textContent).toContain('Informe o nome.');
  });

  it('limite atingido aparece como erro geral', async () => {
    const fixture = await renderizar();
    dados.criar.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'Limite de 50 campanhas atingido.' } }),
    );

    await criar(fixture, 'Mais uma');

    expect(fixture.nativeElement.querySelector('[role="alert"]').textContent).toContain('Limite de 50');
  });
});
