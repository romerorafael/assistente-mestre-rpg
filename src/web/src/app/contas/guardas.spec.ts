import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { UsuarioResposta } from '../api/models';
import { somenteAnonimo, somenteLogado } from './guardas';
import { Sessao } from './sessao';

describe('guardas de rota', () => {
  const rota = {} as ActivatedRouteSnapshot;
  const estado = {} as RouterStateSnapshot;

  function configurar(usuario: UsuarioResposta | null) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: Sessao, useValue: { garantirCarregada: () => Promise.resolve(usuario) } },
      ],
    });
  }

  const executar = (guarda: typeof somenteLogado) =>
    TestBed.runInInjectionContext(() => guarda(rota, estado)) as Promise<boolean | UrlTree>;

  const usuario: UsuarioResposta = { id: '1', email: 'mestre@exemplo.com' };

  it('somenteLogado libera quem tem sessão', async () => {
    configurar(usuario);
    expect(await executar(somenteLogado)).toBe(true);
  });

  it('somenteLogado manda para /entrar quem não tem sessão', async () => {
    configurar(null);
    const resultado = await executar(somenteLogado);
    expect(resultado instanceof UrlTree && resultado.toString()).toBe('/entrar');
  });

  it('somenteAnonimo manda para o início quem já está logado', async () => {
    configurar(usuario);
    const resultado = await executar(somenteAnonimo);
    expect(resultado instanceof UrlTree && resultado.toString()).toBe('/');
  });

  it('somenteAnonimo libera quem não tem sessão', async () => {
    configurar(null);
    expect(await executar(somenteAnonimo)).toBe(true);
  });
});
