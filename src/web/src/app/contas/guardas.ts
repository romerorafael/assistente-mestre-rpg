import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Sessao } from './sessao';

// inject() só funciona antes do primeiro await: depois dele o contexto de injeção acabou.

/** Rotas que exigem login: sem sessão, vai para /entrar. */
export const somenteLogado: CanActivateFn = async () => {
  const sessao = inject(Sessao);
  const router = inject(Router);
  const usuario = await sessao.garantirCarregada();
  return usuario ? true : router.createUrlTree(['/entrar']);
};

/** Telas de login e cadastro: quem já está logado vai para o início. */
export const somenteAnonimo: CanActivateFn = async () => {
  const sessao = inject(Sessao);
  const router = inject(Router);
  const usuario = await sessao.garantirCarregada();
  return usuario ? router.createUrlTree(['/']) : true;
};
