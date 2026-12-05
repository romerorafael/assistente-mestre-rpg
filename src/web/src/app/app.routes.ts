import { Routes } from '@angular/router';
import { somenteAnonimo, somenteLogado } from './contas/guardas';

export const routes: Routes = [
  {
    path: '',
    canActivate: [somenteLogado],
    loadComponent: () => import('./inicio/inicio').then((m) => m.Inicio),
  },
  {
    path: 'entrar',
    canActivate: [somenteAnonimo],
    loadComponent: () => import('./contas/entrar/entrar').then((m) => m.Entrar),
  },
  {
    path: 'cadastro',
    canActivate: [somenteAnonimo],
    loadComponent: () => import('./contas/cadastro/cadastro').then((m) => m.Cadastro),
  },
  {
    path: 'indisponivel',
    loadComponent: () => import('./contas/indisponivel/indisponivel').then((m) => m.Indisponivel),
  },
  { path: '**', redirectTo: '' },
];
