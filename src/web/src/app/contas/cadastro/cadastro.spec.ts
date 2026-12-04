import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Sessao } from '../sessao';
import { Cadastro } from './cadastro';

describe('Cadastro', () => {
  let cadastrar: ReturnType<typeof vi.fn>;

  async function renderizar(convite?: string) {
    cadastrar = vi.fn().mockResolvedValue(undefined);
    TestBed.configureTestingModule({
      imports: [Cadastro],
      providers: [provideRouter([]), { provide: Sessao, useValue: { cadastrar } }],
    });
    const fixture = TestBed.createComponent(Cadastro);
    if (convite) {
      fixture.componentRef.setInput('convite', convite);
    }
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

  it('sem convite na URL, explica que é preciso um link e não mostra o formulário', async () => {
    const fixture = await renderizar();

    expect(fixture.nativeElement.textContent).toContain('precisa de um link de convite');
    expect(fixture.nativeElement.querySelector('form')).toBeNull();
  });

  it('exige senha com o tamanho mínimo antes de chamar a API', async () => {
    const fixture = await renderizar('token');
    digitar(fixture.nativeElement, 'input[type=email]', 'mestre@exemplo.com');
    digitar(fixture.nativeElement, 'input[type=password]', 'curta');

    const texto = await enviar(fixture);

    expect(cadastrar).not.toHaveBeenCalled();
    expect(texto).toContain('A senha precisa ter pelo menos 10 caracteres.');
  });

  it('envia e-mail, senha e convite, e mostra a confirmação', async () => {
    const fixture = await renderizar('token-do-link');
    digitar(fixture.nativeElement, 'input[type=email]', 'mestre@exemplo.com');
    digitar(fixture.nativeElement, 'input[type=password]', 'uma senha bem longa');

    const texto = await enviar(fixture);

    expect(cadastrar).toHaveBeenCalledWith('mestre@exemplo.com', 'uma senha bem longa', 'token-do-link');
    expect(texto).toContain('Conta criada.');
  });

  it('prende o erro de validação da API ao campo, e ele some quando o campo é editado', async () => {
    const fixture = await renderizar('token');
    cadastrar.mockRejectedValueOnce(
      new HttpErrorResponse({
        status: 400,
        error: JSON.stringify({ errors: { Email: ['Já existe uma conta com este e-mail.'] } }),
      }),
    );
    digitar(fixture.nativeElement, 'input[type=email]', 'mestre@exemplo.com');
    digitar(fixture.nativeElement, 'input[type=password]', 'uma senha bem longa');

    const comErro = await enviar(fixture);
    digitar(fixture.nativeElement, 'input[type=email]', 'outro@exemplo.com');
    await fixture.whenStable();

    expect(comErro).toContain('Já existe uma conta com este e-mail.');
    expect(fixture.nativeElement.textContent).not.toContain('Já existe uma conta');
  });

  it('mostra o erro geral do convite fora dos campos', async () => {
    const fixture = await renderizar('token');
    cadastrar.mockRejectedValueOnce(
      new HttpErrorResponse({ status: 400, error: { title: 'Convite inválido, expirado ou de outro e-mail.' } }),
    );
    digitar(fixture.nativeElement, 'input[type=email]', 'mestre@exemplo.com');
    digitar(fixture.nativeElement, 'input[type=password]', 'uma senha bem longa');

    await enviar(fixture);

    expect(fixture.nativeElement.querySelector('[role=alert]').textContent).toContain('Convite inválido');
  });
});
