import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, input, resource } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { errosDoServidor } from '../../contas/mensagem-de-erro';
import { BibliotecaDados, enderecoDoPdf } from '../biblioteca-dados';

/**
 * Texto extraído, página por página. A página exibida é a do PDF (ADR 0014).
 * O texto do livro é dado: a interpolação do Angular escapa tudo, nada vira HTML.
 */
@Component({
  selector: 'app-leitor',
  imports: [RouterLink],
  template: `
    <a class="voltar" routerLink="/">← Biblioteca</a>
    @if (livro.error()) {
      <p class="erro" role="alert">{{ mensagem(livro.error()) }}</p>
    } @else if (livro.value(); as detalhe) {
      <h1>{{ detalhe.livro.titulo }}</h1>

      <nav class="paginacao" aria-label="Páginas">
        <button type="button" class="secundario" [disabled]="numero() <= 1" (click)="irPara(numero() - 1)">
          ← Anterior
        </button>
        <form class="ir-para" (submit)="$event.preventDefault(); irPara(campoPagina.valueAsNumber)">
          <label>
            Página do PDF
            <input
              #campoPagina
              type="number"
              min="1"
              [max]="total()"
              [value]="numero()"
              inputmode="numeric"
            />
          </label>
          <span>de {{ total() }}</span>
        </form>
        <button
          type="button"
          class="secundario"
          [disabled]="numero() >= total()"
          (click)="irPara(numero() + 1)"
        >
          Próxima →
        </button>
      </nav>

      @if (pagina.error()) {
        <p class="erro" role="alert">{{ mensagem(pagina.error()) }}</p>
      } @else if (pagina.value(); as atual) {
        <p class="dica">
          <a [href]="enderecoDoPdf(atual.numero)" target="_blank" rel="noopener">
            Abrir o PDF original nesta página
          </a>
          para conferir a extração.
        </p>
        @if (atual.lidaPorOcr) {
          <p class="aviso" data-tom="atencao">
            O texto desta página foi lido por OCR (a página é uma imagem) e pode ter erros, sobretudo
            em números, tabelas e nomes. Confira no PDF antes de confiar numa regra.
          </p>
        }
        @if (!atual.temTexto) {
          <p class="aviso" data-tom="atencao">
            Esta página não tem texto extraído (provavelmente é uma imagem) e fica fora da consulta.
          </p>
        }
        @if (atual.texto) {
          <article class="texto-da-pagina" [attr.aria-label]="'Texto da página ' + atual.numero">{{ atual.texto }}</article>
        }
      } @else {
        <p class="dica">Carregando a página…</p>
      }
    } @else {
      <p class="dica">Carregando…</p>
    }
  `,
})
export class Leitor {
  private readonly dados = inject(BibliotecaDados);
  private readonly router = inject(Router);

  /** Da rota /livros/:id e de ?pagina=N (withComponentInputBinding). */
  readonly id = input.required<string>();
  readonly paginaNaUrl = input<string | undefined>(undefined, { alias: 'pagina' });

  protected readonly livro = resource({
    params: () => ({ id: this.id() }),
    loader: ({ params }) => this.dados.obter(params.id),
  });

  protected readonly total = computed(() => this.livro.value()?.livro.totalPaginas ?? 1);

  protected readonly numero = computed(() => {
    const pedido = Number.parseInt(this.paginaNaUrl() ?? '1', 10);
    return Number.isNaN(pedido) ? 1 : Math.min(Math.max(pedido, 1), this.total());
  });

  protected readonly pagina = resource({
    // undefined enquanto o livro carrega: o resource espera em vez de pedir a página.
    params: () => (this.livro.value() ? { id: this.id(), numero: this.numero() } : undefined),
    loader: ({ params }) => this.dados.pagina(params.id, params.numero),
  });

  protected enderecoDoPdf(numero: number): string {
    return enderecoDoPdf(this.id(), numero);
  }

  /** A página fica na URL: dá para recarregar, voltar e guardar o link. */
  protected irPara(numero: number): void {
    if (Number.isNaN(numero)) {
      return;
    }
    const pagina = Math.min(Math.max(Math.trunc(numero), 1), this.total());
    void this.router.navigate([], { queryParams: { pagina }, queryParamsHandling: 'merge' });
  }

  protected mensagem(erro: unknown): string {
    // O resource embrulha o que não é Error (o HttpErrorResponse não é) e guarda o original em cause.
    const original = erro instanceof Error && erro.cause !== undefined ? erro.cause : erro;
    if (original instanceof HttpErrorResponse && original.status === 404) {
      return 'Livro ou página não encontrados.';
    }
    return errosDoServidor(original).geral ?? 'Não foi possível carregar.';
  }
}
