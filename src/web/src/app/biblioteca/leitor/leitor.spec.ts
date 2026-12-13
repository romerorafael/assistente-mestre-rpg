import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PaginaResposta } from '../../api/models';
import { BibliotecaDados } from '../biblioteca-dados';
import { livroDeTeste } from '../livro-de-teste';
import { Leitor } from './leitor';

describe('Leitor', () => {
  let dados: { obter: ReturnType<typeof vi.fn>; pagina: ReturnType<typeof vi.fn> };

  function pagina(numero: number, mudancas: Partial<PaginaResposta> = {}): PaginaResposta {
    return { numero, numeroImpresso: null, texto: `Texto da pagina ${numero}.`, temTexto: true, totalPaginas: 3, lidaPorOcr: false, ...mudancas };
  }

  async function renderizar(paginaNaUrl?: string) {
    dados = {
      obter: vi.fn().mockResolvedValue({ livro: livroDeTeste({ totalPaginas: 3 }), numerosSemTexto: [] }),
      pagina: vi.fn().mockImplementation((_id: string, numero: number) => Promise.resolve(pagina(numero))),
    };
    TestBed.configureTestingModule({
      imports: [Leitor],
      providers: [provideRouter([]), { provide: BibliotecaDados, useValue: dados }],
    });
    const fixture = TestBed.createComponent(Leitor);
    fixture.componentRef.setInput('id', 'livro-1');
    if (paginaNaUrl) {
      fixture.componentRef.setInput('pagina', paginaNaUrl);
    }
    await fixture.whenStable();
    return fixture;
  }

  const botoes = (elemento: HTMLElement) =>
    [...elemento.querySelectorAll<HTMLButtonElement>('.paginacao button')].map((b) => b.disabled);

  it('mostra o título e a primeira página, com "anterior" desabilitado', async () => {
    const fixture = await renderizar();
    const texto: string = fixture.nativeElement.textContent;

    expect(dados.pagina).toHaveBeenCalledWith('livro-1', 1);
    expect(texto).toContain('Livro de regras');
    expect(texto).toContain('Texto da pagina 1.');
    expect(texto).toContain('de 3');
    expect(botoes(fixture.nativeElement)).toEqual([true, false]);
  });

  it('usa a página da URL, limitada ao total do livro', async () => {
    const fixture = await renderizar('99');

    expect(dados.pagina).toHaveBeenCalledWith('livro-1', 3);
    expect(botoes(fixture.nativeElement)).toEqual([false, true]);
  });

  it('oferece o PDF original na mesma página, em outra aba', async () => {
    const fixture = await renderizar('2');

    const link = fixture.nativeElement.querySelector('a[target="_blank"]') as HTMLAnchorElement;
    expect(link.getAttribute('href')).toBe('/api/livros/livro-1/arquivo#page=2');
    expect(link.rel).toBe('noopener');
  });

  it('avisa quando a página não tem texto', async () => {
    const fixture = await renderizar();
    dados.pagina.mockResolvedValue(pagina(2, { texto: '', temTexto: false }));
    fixture.componentRef.setInput('pagina', '2');
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('Esta página não tem texto extraído');
    expect(fixture.nativeElement.querySelector('.texto-da-pagina')).toBeNull();
  });

  it('avisa quando o texto da página veio do OCR', async () => {
    const fixture = await renderizar();
    expect(fixture.nativeElement.textContent).not.toContain('lido por OCR');

    dados.pagina.mockResolvedValue(pagina(2, { lidaPorOcr: true }));
    fixture.componentRef.setInput('pagina', '2');
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('O texto desta página foi lido por OCR');
    expect(fixture.nativeElement.querySelector('.texto-da-pagina')).not.toBeNull();
  });

  it('"próxima" leva a página para a URL', async () => {
    const fixture = await renderizar();
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    fixture.nativeElement.querySelectorAll('.paginacao button')[1].click();

    expect(navegar).toHaveBeenCalledWith([], { queryParams: { pagina: 2 }, queryParamsHandling: 'merge' });
  });

  it('mostra o texto do livro como texto, nunca como HTML', async () => {
    const fixture = await renderizar();
    dados.pagina.mockResolvedValue(pagina(2, { texto: '<img src=x onerror=alert(1)> Regra' }));
    fixture.componentRef.setInput('pagina', '2');
    await fixture.whenStable();
    const artigo = fixture.nativeElement.querySelector('.texto-da-pagina') as HTMLElement;

    expect(artigo.querySelector('img')).toBeNull();
    expect(artigo.textContent).toContain('<img src=x onerror=alert(1)> Regra');
  });

  it('livro de outro mestre ou inexistente aparece como não encontrado', async () => {
    dados = undefined!;
    TestBed.configureTestingModule({
      imports: [Leitor],
      providers: [
        provideRouter([]),
        {
          provide: BibliotecaDados,
          useValue: { obter: vi.fn().mockRejectedValue(new HttpErrorResponse({ status: 404 })), pagina: vi.fn() },
        },
      ],
    });
    const fixture = TestBed.createComponent(Leitor);
    fixture.componentRef.setInput('id', 'de-outro');
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('Livro ou página não encontrados.');
  });
});
