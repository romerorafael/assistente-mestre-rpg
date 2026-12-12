import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Sessao } from '../sessao';
import { Conta } from './conta';

describe('Conta', () => {
  let excluirConta: ReturnType<typeof vi.fn>;
  let navegar: ReturnType<typeof vi.spyOn>;

  async function renderizar() {
    excluirConta = vi.fn().mockResolvedValue(undefined);
    TestBed.configureTestingModule({
      imports: [Conta],
      providers: [
        provideRouter([]),
        { provide: Sessao, useValue: { excluirConta, usuario: () => ({ id: 'u', email: 'mestre@exemplo.com' }) } },
      ],
    });
    const fixture = TestBed.createComponent(Conta);
    navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await fixture.whenStable();
    return fixture;
  }

  async function preencherEEnviar(fixture: Awaited<ReturnType<typeof renderizar>>, senha: string, entendi: boolean) {
    const tela = fixture.nativeElement as HTMLElement;
    const campo = tela.querySelector<HTMLInputElement>('input[type="password"]')!;
    campo.value = senha;
    campo.dispatchEvent(new Event('input'));
    const caixa = tela.querySelector<HTMLInputElement>('input[type="checkbox"]')!;
    if (caixa.checked !== entendi) {
      caixa.click();
    }
    tela.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
    return tela;
  }

  it('mostra a conta e o que será apagado', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    expect(tela.textContent).toContain('Você entrou como mestre@exemplo.com.');
    expect(tela.textContent).toContain('arquivos PDF guardados neste computador');
  });

  it('sem marcar a confirmação, não exclui', async () => {
    const fixture = await renderizar();

    const tela = await preencherEEnviar(fixture, 'minha senha', false);

    expect(excluirConta).not.toHaveBeenCalled();
    expect(tela.textContent).toContain('Marque para confirmar.');
  });

  it('sem senha, não exclui', async () => {
    const fixture = await renderizar();

    const tela = await preencherEEnviar(fixture, '', true);

    expect(excluirConta).not.toHaveBeenCalled();
    expect(tela.textContent).toContain('Digite sua senha para confirmar.');
  });

  it('com senha e confirmação, exclui e vai para a tela de entrar com o aviso', async () => {
    const fixture = await renderizar();

    await preencherEEnviar(fixture, 'minha senha', true);

    expect(excluirConta).toHaveBeenCalledWith('minha senha');
    expect(navegar).toHaveBeenCalledWith(['/entrar'], { queryParams: { excluida: 1 } });
  });

  it('senha incorreta aparece no campo e nada muda de tela', async () => {
    const fixture = await renderizar();
    excluirConta.mockRejectedValue(
      new HttpErrorResponse({ status: 400, error: { title: 'Senha incorreta.', errors: { Senha: ['Senha incorreta.'] } } }),
    );

    const tela = await preencherEEnviar(fixture, 'errada', true);

    expect(tela.textContent).toContain('Senha incorreta.');
    expect(navegar).not.toHaveBeenCalled();
  });
});
