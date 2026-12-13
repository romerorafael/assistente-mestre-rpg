import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { FonteGuardada } from '../api/models';
import { RespostaDaIa } from './resposta-da-ia';

describe('RespostaDaIa', () => {
  const FONTE: FonteGuardada = {
    numero: 1, livroId: 'l1', livro: 'Livro das torres', pagina: 12, paginaImpressa: '10', texto: '<b>Trecho</b>', citada: true, lidaPorOcr: false,
  };
  const EXCLUIDA: FonteGuardada = { ...FONTE, numero: 2, livroId: null, texto: null, citada: false };

  async function renderizar(entradas: Record<string, unknown>) {
    TestBed.configureTestingModule({ imports: [RespostaDaIa], providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(RespostaDaIa);
    fixture.componentRef.setInput('chave', 'm1');
    for (const [nome, valor] of Object.entries(entradas)) {
      fixture.componentRef.setInput(nome, valor);
    }
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('mostra as fontes, com o texto do livro como texto, e marca as citadas', async () => {
    const tela = await renderizar({ texto: 'Dos livros:\n- Fato [1].', fontes: [FONTE] });

    expect(tela.querySelector('summary')!.textContent).toContain('Páginas de origem (1)');
    expect(tela.querySelector('.trecho')!.textContent).toBe('<b>Trecho</b>');
    expect(tela.querySelector('.trecho b')).toBeNull();
    expect(tela.querySelector('.fonte')!.getAttribute('data-citada')).toBe('true');
    expect(tela.querySelector('.fonte-cabeca')!.textContent).toContain('(impressa 10)');
    expect(tela.querySelector('a.botao')!.getAttribute('href')).toBe('/api/livros/l1/arquivo#page=12');
  });

  it('fonte de página lida por OCR pede para conferir no PDF', async () => {
    const tela = await renderizar({ texto: 'Fato [1].', fontes: [{ ...FONTE, lidaPorOcr: true }, { ...FONTE, numero: 2 }] });
    const fontes = [...tela.querySelectorAll<HTMLElement>('.fonte')];

    expect(fontes[0].textContent).toContain('Página lida por OCR');
    expect(fontes[1].textContent).not.toContain('OCR');
  });

  it('livro excluído: fica título e página, sem texto nem links', async () => {
    const tela = await renderizar({ texto: 'Texto', fontes: [EXCLUIDA] });

    expect(tela.querySelector('.fonte-cabeca')!.textContent).toContain('Livro das torres');
    expect(tela.textContent).toContain('O livro foi excluído');
    expect(tela.querySelector('.fonte a')).toBeNull();
  });

  it('a citação abre as fontes fechadas e leva à fonte desta resposta', async () => {
    const tela = await renderizar({ texto: 'Fato [1].', fontes: [FONTE], aberta: false });
    const detalhes = tela.querySelector('details')!;
    const rolar = vi.fn();
    tela.querySelector<HTMLElement>('#fonte-m1-1')!.scrollIntoView = rolar;

    expect(detalhes.open).toBe(false);
    tela.querySelector<HTMLButtonElement>('button.citacao')!.click();

    expect(detalhes.open).toBe(true);
    expect(rolar).toHaveBeenCalled();
  });

  it('sem nenhuma citação, não marca todas como "Não citada" e pede para conferir', async () => {
    const tela = await renderizar({ texto: 'Dos livros: fato 1 diz que...', fontes: [{ ...FONTE, citada: false }] });

    expect(tela.querySelector('.selo')).toBeNull();
    expect(tela.querySelector('details')!.textContent).toContain('A IA não marcou de qual trecho veio cada fato');
  });

  it('com alguma citação, as outras aparecem como "Não citada"', async () => {
    const tela = await renderizar({ texto: 'Fato [1].', fontes: [FONTE, { ...FONTE, numero: 2, citada: false }] });

    expect([...tela.querySelectorAll('.selo')].map((s) => s.textContent)).toEqual(['Citada', 'Não citada']);
    expect(tela.textContent).not.toContain('A IA não marcou');
  });

  it('enquanto chega, não diz o que foi citado', async () => {
    const tela = await renderizar({ texto: 'Parcial', fontes: [FONTE], concluida: false });

    expect(tela.querySelector('.selo')).toBeNull();
    expect(tela.querySelector('.fonte')!.getAttribute('data-citada')).toBe('false');
  });

  it('sem fontes, avisa que é só sugestão; interrompida e falha aparecem', async () => {
    const semFontes = await renderizar({ texto: 'Ideia', fontes: [] });
    expect(semFontes.textContent).toContain('a resposta é só sugestão');
    expect(semFontes.querySelector<HTMLElement>('details')!.hidden).toBe(true);

    TestBed.resetTestingModule();
    const interrompida = await renderizar({ texto: 'Ideia', fontes: [], situacao: 'Interrompida' });
    expect(interrompida.textContent).toContain('Resposta interrompida.');

    TestBed.resetTestingModule();
    const falhou = await renderizar({ texto: 'Ideia', fontes: [], situacao: 'Falhou' });
    expect(falhou.textContent).toContain('a resposta está incompleta');
  });
});
