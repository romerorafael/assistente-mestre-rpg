import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Sessao } from '../contas/sessao';

@Component({
  selector: 'app-inicio',
  imports: [RouterLink],
  template: `
    <header class="topo">
      <a class="marca" routerLink="/" aria-label="Assistente do Mestre, início">
        <span class="fita" aria-hidden="true"></span>
        <span>Assistente do Mestre</span>
      </a>
      <div class="conta">
        {{ sessao.usuario()?.email }}
        <button type="button" class="secundario" (click)="sair()">Sair</button>
      </div>
    </header>
    <main class="conteudo">
      <h1>Bem-vindo</h1>
      <p>Sua biblioteca ainda está vazia. O envio de livros em PDF chega na próxima versão.</p>
    </main>
  `,
})
export class Inicio {
  protected readonly sessao = inject(Sessao);
  private readonly router = inject(Router);

  protected async sair(): Promise<void> {
    await this.sessao.sair();
    await this.router.navigateByUrl('/entrar');
  }
}
