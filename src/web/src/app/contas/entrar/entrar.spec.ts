import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Sessao } from '../sessao';
import { Entrar } from './entrar';

describe('Entrar', () => {
  let entrar: ReturnType<typeof vi.fn>;

  async function renderizar() {
    entrar = vi.fn().mockResolvedValue(undefined);
    TestBed.configureTestingModule({
      imports: [Entrar],
      providers: [provideRouter([]), { provide: Sessao, useValue: { entrar } }],
    });
    const fixture = TestBed.createComponent(Entrar);
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    await fixture.whenStable();
    return fixture;
  }

  function digitar(elemento: HTMLElement, seletor: string, valor: string) {
    const input = elemento.querySelector<HTMLInputElement>(seletor)!;
    input.value = valor;
    input.dispatchEvent(new Event('input'));
  }

  async function enviar(fixture: Awaited<ReturnType<typeof renderizar>>) {
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
    return fixture.nativeElement.textContent as string;
  }

  it('depois de excluir a conta, confirma a exclusão', async () => {
    const fixture = await renderizar();
    expect(fixture.nativeElement.querySelector('[role="status"]')).toBeNull();

    fixture.componentRef.setInput('excluida', '1');
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('[role="status"]').textContent).toContain('Sua conta foi excluída');
  });

  it('não chama a API e mostra os erros dos campos quando o formulário está vazio', async () => {
    const fixture = await renderizar();

    const texto = await enviar(fixture);

    expect(entrar).not.toHaveBeenCalled();
    expect(texto).toContain('Informe o e-mail.');
    expect(texto).toContain('Informe a senha.');
  });

  it('valida o formato do e-mail', async () => {
    const fixture = await renderizar();
    digitar(fixture.nativeElement, 'input[type=email]', 'nao-e-email');
    digitar(fixture.nativeElement, 'input[type=password]', 'qualquer');

    const texto = await enviar(fixture);

    expect(entrar).not.toHaveBeenCalled();
    expect(texto).toContain('E-mail inválido.');
  });

  it('entra e vai para o início com dados válidos', async () => {
    const fixture = await renderizar();
    digitar(fixture.nativeElement, 'input[type=email]', 'mestre@exemplo.com');
    digitar(fixture.nativeElement, 'input[type=password]', 'uma senha bem longa');

    await enviar(fixture);

    expect(entrar).toHaveBeenCalledWith('mestre@exemplo.com', 'uma senha bem longa');
    expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/');
  });

  it('mostra o erro geral da API e permite tentar de novo sem editar', async () => {
    const fixture = await renderizar();
    entrar.mockRejectedValueOnce(
      new HttpErrorResponse({ status: 401, error: { title: 'E-mail ou senha inválidos.' } }),
    );
    digitar(fixture.nativeElement, 'input[type=email]', 'mestre@exemplo.com');
    digitar(fixture.nativeElement, 'input[type=password]', 'senha errada');

    const texto = await enviar(fixture);
    await enviar(fixture);

    expect(texto).toContain('E-mail ou senha inválidos.');
    // O erro geral não invalida o formulário: a segunda tentativa chega à API.
    expect(entrar).toHaveBeenCalledTimes(2);
  });
});
