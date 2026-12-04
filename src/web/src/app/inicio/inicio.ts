import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { Sessao } from '../contas/sessao';

@Component({
  selector: 'app-inicio',
  template: `
    <header class="topo">
      <strong>Assistente do Mestre</strong>
      <span>
        {{ sessao.usuario()?.email }}
        <button type="button" class="secundario" (click)="sair()">Sair</button>
      </span>
    </header>
    <main class="conteudo">
      <h1>Bem-vindo</h1>
      <p>A biblioteca de livros chega na próxima etapa.</p>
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
