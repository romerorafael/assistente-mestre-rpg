import { HttpErrorResponse } from '@angular/common/http';
import { errosDoServidor } from './mensagem-de-erro';

describe('errosDoServidor', () => {
  it('separa os erros de validação por campo, com a chave em minúsculas', () => {
    const erro = new HttpErrorResponse({
      status: 400,
      error: JSON.stringify({
        title: 'Dados inválidos.',
        errors: { Senha: ['A senha precisa ter pelo menos 10 caracteres.'] },
      }),
    });

    expect(errosDoServidor(erro)).toEqual({
      porCampo: { senha: ['A senha precisa ter pelo menos 10 caracteres.'] },
      geral: null,
    });
  });

  it('usa o título do ProblemDetails como erro geral', () => {
    const erro = new HttpErrorResponse({ status: 401, error: { title: 'E-mail ou senha inválidos.' } });

    expect(errosDoServidor(erro)).toEqual({ porCampo: {}, geral: 'E-mail ou senha inválidos.' });
  });

  it('avisa quando o servidor não responde', () => {
    expect(errosDoServidor(new HttpErrorResponse({ status: 0 })).geral).toContain('servidor');
  });

  it('tem mensagem genérica para corpo ilegível ou erro desconhecido', () => {
    expect(errosDoServidor(new HttpErrorResponse({ status: 500, error: '<html>' })).geral).toBe(
      'Erro 500.',
    );
    expect(errosDoServidor(new Error('x')).geral).toBe('Erro inesperado. Tente de novo.');
  });
});
