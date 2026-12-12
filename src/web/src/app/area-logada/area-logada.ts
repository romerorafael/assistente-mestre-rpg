import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Sessao } from '../contas/sessao';

/** Moldura das telas logadas: cabeçalho com a conta e o conteúdo da rota abaixo. */
@Component({
  selector: 'app-area-logada',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  template: `
    <header class="topo">
      <a class="marca" routerLink="/" aria-label="Assistente do Mestre, biblioteca">
        <span class="fita" aria-hidden="true"></span>
        <span>Assistente do Mestre</span>
      </a>
      <nav class="navegacao" aria-label="Seções">
        <a routerLink="/" routerLinkActive="ativo" [routerLinkActiveOptions]="{ exact: true }" ariaCurrentWhenActive="page">
          Biblioteca
        </a>
        <a routerLink="/campanhas" routerLinkActive="ativo" ariaCurrentWhenActive="page">Campanhas</a>
        <a routerLink="/consulta" routerLinkActive="ativo" ariaCurrentWhenActive="page">Consulta</a>
      </nav>
      <div class="conta">
        <a routerLink="/conta" routerLinkActive="ativo" ariaCurrentWhenActive="page" title="Sua conta">{{ sessao.usuario()?.email }}</a>
        <button type="button" class="secundario" (click)="sair()">Sair</button>
      </div>
    </header>
    <main class="conteudo">
      <router-outlet />
    </main>
  `,
})
export class AreaLogada {
  protected readonly sessao = inject(Sessao);
  private readonly router = inject(Router);

  protected async sair(): Promise<void> {
    await this.sessao.sair();
    await this.router.navigateByUrl('/entrar');
  }
}
