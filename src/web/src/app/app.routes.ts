import { Routes } from '@angular/router';
import { somenteAnonimo, somenteLogado } from './contas/guardas';

export const routes: Routes = [
  {
    path: '',
    canActivate: [somenteLogado],
    loadComponent: () => import('./area-logada/area-logada').then((m) => m.AreaLogada),
    children: [
      {
        path: '',
        title: 'Biblioteca · Assistente do Mestre',
        loadComponent: () => import('./biblioteca/biblioteca').then((m) => m.Biblioteca),
      },
      {
        path: 'consulta',
        title: 'Consulta · Assistente do Mestre',
        loadComponent: () => import('./consulta/consulta').then((m) => m.Consulta),
      },
      {
        path: 'livros/:id',
        title: 'Leitor · Assistente do Mestre',
        loadComponent: () => import('./biblioteca/leitor/leitor').then((m) => m.Leitor),
      },
    ],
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
