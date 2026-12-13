import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FonteGuardada, SituacaoDaMensagem } from '../api/models';
import { enderecoDoPdf } from '../biblioteca/biblioteca-dados';
import { separarCitacoes } from '../consulta/citacoes';

/**
 * Uma resposta da IA na conversa, com as páginas de origem logo abaixo (ADR 0013). Os
 * números [n] viram botões que abrem a lista e levam à fonte. Serve para as respostas
 * guardadas e para a que está chegando.
 */
@Component({
  selector: 'app-resposta-da-ia',
  imports: [RouterLink],
  template: `
    <!-- Sem espaço em volta das interpolações: o texto usa pre-wrap e mostraria cada espaço. -->
    <div class="texto-da-resposta">
      @for (parte of partes(); track $index) {
        @if (parte.tipo === 'texto') {
          <span>{{ parte.texto }}</span>
        } @else {
          <button
            type="button"
            class="citacao"
            [attr.aria-label]="'Ver fonte ' + parte.numeros.join(' e ')"
            (click)="irParaFonte(detalhes, parte.numeros[0])"
          >{{ parte.texto }}</button>
        }
      }
    </div>
    @if (situacao() === 'Interrompida') {
      <p class="dica">Resposta interrompida.</p>
    } @else if (situacao() === 'Falhou') {
      <p class="dica" data-tom="atencao">A IA parou no meio: a resposta está incompleta.</p>
    }

    <details class="fontes-da-mensagem" [open]="aberta()" #detalhes [hidden]="fontes().length === 0">
      <summary>Páginas de origem ({{ fontes().length }})</summary>
      @if (concluida() && !algumaCitada()) {
        <p class="dica">A IA não marcou de qual trecho veio cada fato. Confira nestas páginas o que a resposta diz dos livros.</p>
      }
      @for (fonte of fontes(); track fonte.numero) {
        <article class="fonte" [id]="idDaFonte(fonte.numero)" tabindex="-1" [attr.data-citada]="concluida() && fonte.citada">
          <div class="fonte-cabeca">
            <span class="numero">[{{ fonte.numero }}]</span>
            <span>
              <strong>{{ fonte.livro }}</strong>
              · p. {{ fonte.pagina }} do PDF
              @if (fonte.paginaImpressa) {
                (impressa {{ fonte.paginaImpressa }})
              }
            </span>
            @if (concluida() && algumaCitada()) {
              <span class="selo">{{ fonte.citada ? 'Citada' : 'Não citada' }}</span>
            }
          </div>
          @if (fonte.texto !== null) {
            <blockquote class="trecho">{{ fonte.texto }}</blockquote>
            @if (fonte.lidaPorOcr) {
              <p class="aviso" data-tom="atencao">Página lida por OCR: o texto pode ter erros. Confira no PDF.</p>
            }
          } @else {
            <p class="vazio">O livro foi excluído: ficaram o título e a página, sem o texto do trecho.</p>
          }
          @if (fonte.livroId; as livroId) {
            <div class="acoes">
              <a class="botao" [href]="pdf(livroId, fonte.pagina)" target="_blank" rel="noopener">Abrir a página no PDF</a>
              <a class="botao secundario" [routerLink]="['/livros', livroId]" [queryParams]="{ pagina: fonte.pagina }">
                Texto extraído
              </a>
            </div>
          }
        </article>
      }
    </details>
    @if (concluida() && fontes().length === 0) {
      <p class="dica">Nenhum trecho dos livros foi usado: a resposta é só sugestão.</p>
    }
  `,
})
export class RespostaDaIa {
  /** Identifica as fontes desta resposta na página, que tem várias respostas. */
  readonly chave = input.required<string>();
  readonly texto = input.required<string>();
  readonly fontes = input.required<FonteGuardada[]>();
  readonly situacao = input<SituacaoDaMensagem>('Completa');
  /** Falso enquanto a resposta chega: só no fim se sabe o que foi citado. */
  readonly concluida = input(true);
  /** A última resposta abre as páginas de origem; as antigas ficam fechadas. */
  readonly aberta = input(false);

  protected readonly partes = computed(() => separarCitacoes(this.texto(), this.fontes().length));

  /**
   * Na criação, o modelo pequeno muitas vezes não põe os números [n] (medição da fatia 5). Sem
   * nenhuma marca, "Não citada" em todas as fontes sugeriria que os livros não foram usados.
   */
  protected readonly algumaCitada = computed(() => this.fontes().some((f) => f.citada));

  protected idDaFonte(numero: number): string {
    return `fonte-${this.chave()}-${numero}`;
  }

  protected pdf(livroId: string, pagina: number): string {
    return enderecoDoPdf(livroId, pagina);
  }

  /** Um link "#fonte" iria para a raiz por causa do <base href>; por isso, rolagem direta. */
  protected irParaFonte(detalhes: HTMLDetailsElement, numero: number): void {
    detalhes.open = true;
    const fonte = document.getElementById(this.idDaFonte(numero));
    fonte?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    fonte?.focus({ preventScroll: true });
  }
}
