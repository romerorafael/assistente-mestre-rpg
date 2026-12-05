import { Component, computed, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import { MolduraDeConta } from '../moldura-de-conta';

/**
 * Mostrada quando a API não respondeu ao conferir a sessão. Não tem guarda: precisa
 * abrir justamente quando a API está fora.
 */
@Component({
  selector: 'app-indisponivel',
  imports: [MolduraDeConta],
  template: `
    <app-moldura-de-conta>
      <h1>Servidor indisponível</h1>
      <p class="confirmacao" role="alert">
        Não foi possível conferir a sua sessão. Confira se a API está rodando e tente de novo.
      </p>
      <button type="button" (click)="tentarDeNovo()">Tentar de novo</button>
    </app-moldura-de-conta>
  `,
})
export class Indisponivel {
  private readonly router = inject(Router);

  /** Vem da URL (?voltar=...), pelo withComponentInputBinding. */
  readonly voltar = input<string>();

  /** Só caminhos deste app: "//site" seria outro domínio para o navegador. */
  private readonly destino = computed(() => {
    const url = this.voltar();
    return url?.startsWith('/') && !url.startsWith('//') ? url : '/';
  });

  protected async tentarDeNovo(): Promise<void> {
    // A sessão continua "não consultada" após a falha, então a guarda pergunta à API de novo.
    await this.router.navigateByUrl(this.destino());
  }
}
