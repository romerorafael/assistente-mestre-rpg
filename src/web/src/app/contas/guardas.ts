import { inject } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { UsuarioResposta } from '../api/models';
import { Sessao } from './sessao';

// inject() só funciona antes do primeiro await: depois dele o contexto de injeção acabou.

/** Rotas que exigem login: sem sessão, vai para /entrar. */
export const somenteLogado: CanActivateFn = async (_rota, estado) => {
  const sessao = inject(Sessao);
  const router = inject(Router);
  const usuario = await consultar(sessao, router, estado.url);
  if (usuario instanceof UrlTree) {
    return usuario;
  }
  return usuario ? true : router.createUrlTree(['/entrar']);
};

/** Telas de login e cadastro: quem já está logado vai para o início. */
export const somenteAnonimo: CanActivateFn = async (_rota, estado) => {
  const sessao = inject(Sessao);
  const router = inject(Router);
  const usuario = await consultar(sessao, router, estado.url);
  if (usuario instanceof UrlTree) {
    return usuario;
  }
  return usuario ? router.createUrlTree(['/']) : true;
};

/**
 * Pergunta à API quem está logado. Se ela falhar com algo que não seja 401 (fora do ar,
 * erro 500), a guarda não pode decidir: sem este desvio, o erro cancelava a navegação e
 * a tela ficava em branco. A URL pedida vai junto, para não perder um link de convite.
 */
async function consultar(
  sessao: Sessao,
  router: Router,
  url: string,
): Promise<UsuarioResposta | null | UrlTree> {
  try {
    return await sessao.garantirCarregada();
  } catch (erro) {
    console.error('Falha ao consultar a sessão.', erro);
    return router.createUrlTree(['/indisponivel'], { queryParams: { voltar: url } });
  }
}
