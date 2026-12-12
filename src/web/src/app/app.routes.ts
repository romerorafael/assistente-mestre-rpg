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
        path: 'campanhas',
        title: 'Campanhas · Assistente do Mestre',
        loadComponent: () => import('./campanhas/campanhas').then((m) => m.Campanhas),
      },
      {
        path: 'campanhas/:id',
        title: 'Campanha · Assistente do Mestre',
        loadComponent: () => import('./campanhas/campanha/campanha').then((m) => m.Campanha),
      },
      {
        path: 'campanhas/:campanhaId/personagens/:id',
        title: 'Personagem · Assistente do Mestre',
        loadComponent: () => import('./campanhas/personagem/personagem').then((m) => m.Personagem),
      },
      {
        path: 'campanhas/:campanhaId/preparacao',
        title: 'Preparação · Assistente do Mestre',
        loadComponent: () => import('./preparacao/conversas').then((m) => m.Conversas),
      },
      {
        path: 'campanhas/:campanhaId/preparacao/:id',
        title: 'Conversa · Assistente do Mestre',
        loadComponent: () => import('./preparacao/conversa').then((m) => m.Conversa),
      },
      {
        path: 'campanhas/:campanhaId/sessoes/:sessaoId/mesa',
        title: 'Mesa · Assistente do Mestre',
        loadComponent: () => import('./mesa/mesa').then((m) => m.Mesa),
      },
      {
        path: 'campanhas/:campanhaId/sessoes/:sessaoId/encerramento',
        title: 'Encerramento · Assistente do Mestre',
        loadComponent: () => import('./encerramento/encerramento').then((m) => m.Encerramento),
      },
      {
        path: 'conta',
        title: 'Conta · Assistente do Mestre',
        loadComponent: () => import('./contas/conta/conta').then((m) => m.Conta),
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
