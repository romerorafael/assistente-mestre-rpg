import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { CampanhasDados } from '../campanhas/campanhas-dados';
import { campanhaDeTeste } from '../campanhas/campanha-de-teste';
import { Conversas } from './conversas';
import { PreparacaoDados } from './preparacao-dados';

describe('Conversas', () => {
  async function renderizar(conversas = [{ id: 'v1', titulo: '<b>Torre</b>', atualizadaEm: '2026-12-11T15:30:00Z', mensagens: 1 }]) {
    const dados = { listar: vi.fn().mockResolvedValue(conversas), criar: vi.fn().mockResolvedValue({ id: 'v9' }) };
    TestBed.configureTestingModule({
      imports: [Conversas],
      providers: [
        provideRouter([]),
        { provide: PreparacaoDados, useValue: dados },
        { provide: CampanhasDados, useValue: { obter: vi.fn().mockResolvedValue(campanhaDeTeste()) } },
      ],
    });
    const fixture = TestBed.createComponent(Conversas);
    fixture.componentRef.setInput('campanhaId', 'c1');
    await fixture.whenStable();
    return { fixture, dados, tela: fixture.nativeElement as HTMLElement };
  }

  it('lista as conversas com link, como texto, e o nome da campanha no voltar', async () => {
    const { tela } = await renderizar();

    const link = tela.querySelector<HTMLAnchorElement>('.lista-de-conversas a')!;
    expect(link.textContent).toBe('<b>Torre</b>');
    expect(link.getAttribute('href')).toBe('/campanhas/c1/preparacao/v1');
    expect(tela.querySelector('.lista-de-conversas')!.textContent).toContain('1 mensagem');
    expect(tela.querySelector('.voltar')!.textContent).toContain('Vale sombrio');
  });

  it('sem conversas, avisa', async () => {
    const { tela } = await renderizar([]);

    expect(tela.textContent).toContain('Nenhuma conversa ainda.');
  });

  it('nova conversa cria e abre', async () => {
    const { tela, dados, fixture } = await renderizar();
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    [...tela.querySelectorAll('button')].find((b) => b.textContent!.trim() === 'Nova conversa')!.click();
    await fixture.whenStable();

    expect(dados.criar).toHaveBeenCalledWith('c1');
    expect(navegar).toHaveBeenCalledWith(['/campanhas', 'c1', 'preparacao', 'v9']);
  });
});
