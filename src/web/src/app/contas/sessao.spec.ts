import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Sessao } from './sessao';

describe('Sessao', () => {
  let sessao: Sessao;
  let http: HttpTestingController;

  /** Espera a próxima requisição: os passos da sessão são sequenciais e assíncronos. */
  const proxima = (metodo: string, url: string) =>
    vi.waitFor(() => http.expectOne({ method: metodo, url }));

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    sessao = TestBed.inject(Sessao);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('considera ninguém logado quando /eu responde 401', async () => {
    const carregando = sessao.garantirCarregada();

    (await proxima('GET', '/api/contas/eu')).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(await carregando).toBeNull();
    expect(sessao.logado()).toBe(false);
  });

  it('depois de uma falha que não é 401, consulta a API de novo na próxima vez', async () => {
    const primeira = sessao.garantirCarregada();
    (await proxima('GET', '/api/contas/eu')).flush(null, { status: 500, statusText: 'Erro' });
    await expect(primeira).rejects.toBeTruthy();

    const segunda = sessao.garantirCarregada();
    (await proxima('GET', '/api/contas/eu')).flush({ id: '1', email: 'mestre@exemplo.com' });

    expect((await segunda)?.email).toBe('mestre@exemplo.com');
  });

  it('consulta a API só uma vez', async () => {
    const primeira = sessao.garantirCarregada();
    (await proxima('GET', '/api/contas/eu')).flush({ id: '1', email: 'mestre@exemplo.com' });
    await primeira;

    const segunda = await sessao.garantirCarregada();

    expect(segunda?.email).toBe('mestre@exemplo.com');
    http.expectNone('/api/contas/eu');
  });

  it('ao entrar, busca o token, faz login e recarrega a conta (que renova o token)', async () => {
    const entrando = sessao.entrar('mestre@exemplo.com', 'uma senha bem longa');

    (await proxima('GET', '/api/csrf')).flush(null, { status: 204, statusText: 'No Content' });
    const login = await proxima('POST', '/api/contas/login');
    expect(login.request.body).toEqual({ email: 'mestre@exemplo.com', senha: 'uma senha bem longa' });
    login.flush(null, { status: 204, statusText: 'No Content' });
    (await proxima('GET', '/api/contas/eu')).flush({ id: '1', email: 'mestre@exemplo.com' });
    await entrando;

    expect(sessao.logado()).toBe(true);
    expect(sessao.usuario()?.email).toBe('mestre@exemplo.com');
  });

  it('não marca como logado quando o login falha', async () => {
    const entrando = sessao.entrar('mestre@exemplo.com', 'errada');

    (await proxima('GET', '/api/csrf')).flush(null, { status: 204, statusText: 'No Content' });
    (await proxima('POST', '/api/contas/login')).flush(
      { title: 'E-mail ou senha inválidos.' },
      { status: 401, statusText: 'Unauthorized' },
    );

    await expect(entrando).rejects.toBeTruthy();
    expect(sessao.logado()).toBe(false);
  });

  it('ao sair, faz logout e fica sem usuário', async () => {
    const saindo = sessao.sair();

    (await proxima('POST', '/api/contas/logout')).flush(null, { status: 204, statusText: 'No Content' });
    (await proxima('GET', '/api/contas/eu')).flush(null, { status: 401, statusText: 'Unauthorized' });
    await saindo;

    expect(sessao.usuario()).toBeNull();
  });

  it('ao excluir a conta, busca o token, envia a senha e fica sem usuário', async () => {
    const excluindo = sessao.excluirConta('minha senha');

    (await proxima('GET', '/api/csrf')).flush(null, { status: 204, statusText: 'No Content' });
    const exclusao = await proxima('POST', '/api/contas/exclusao');
    expect(exclusao.request.body).toEqual({ senha: 'minha senha' });
    exclusao.flush(null, { status: 204, statusText: 'No Content' });
    (await proxima('GET', '/api/contas/eu')).flush(null, { status: 401, statusText: 'Unauthorized' });
    await excluindo;

    expect(sessao.usuario()).toBeNull();
  });
});
