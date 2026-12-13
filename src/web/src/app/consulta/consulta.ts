import { Component, DestroyRef, computed, inject, input, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { RegraDaCasaResposta } from '../api/models';
import { enderecoDoPdf } from '../biblioteca/biblioteca-dados';
import { CampanhasDados } from '../campanhas/campanhas-dados';
import { ErrosDoCampo } from '../contas/erros-do-formulario';
import { separarCitacoes } from './citacoes';
import { ConsultaDados, ErroDaConsulta, FonteDaResposta } from './consulta-dados';

/** Mesmo limite da API (PerguntaRequisicao.TamanhoMaximo). */
export const TAMANHO_MAXIMO_DA_PERGUNTA = 1000;

/**
 * Consulta com citação (fatia 3). As páginas de origem chegam antes da resposta e ficam
 * ao lado dela: o texto da IA é uma interpretação, e o mestre confere na página
 * (ADR 0013). Nada é guardado: a consulta some ao sair da tela.
 */
@Component({
  selector: 'app-consulta',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink],
  template: `
    <h1>Consulta</h1>
    <p class="introducao">
      Pergunte sobre os seus livros. A resposta é uma interpretação da IA local: confira
      sempre na página de origem.
    </p>

    <section class="painel">
      <form [formRoot]="formulario">
        <label>
          Onde procurar
          <!-- [selected] em cada opção: as campanhas chegam depois, e um [value] no select se perderia. -->
          <select (change)="escolherCampanha($any($event.target).value)">
            <option value="" [selected]="!campanhaEscolhida()">Todos os livros</option>
            @for (campanha of campanhas.value() ?? []; track campanha.id) {
              <option [value]="campanha.id" [selected]="campanha.id === campanhaEscolhida()">
                Campanha: {{ campanha.nome }}
              </option>
            }
          </select>
        </label>
        <label>
          Pergunta
          <textarea rows="3" [formField]="formulario.pergunta"></textarea>
          <app-erros-do-campo [campo]="formulario.pergunta" />
        </label>
        <div class="acoes">
          <button type="submit" class="botao" [disabled]="formulario().submitting()">
            {{ formulario().submitting() ? 'Consultando…' : 'Perguntar' }}
          </button>
          @if (formulario().submitting()) {
            <button type="button" class="botao secundario" (click)="parar()">Parar</button>
          }
        </div>
      </form>
    </section>

    @if (erro()) {
      <p class="erro" role="alert">{{ erro() }}</p>
    }

    @if (perguntaFeita(); as pergunta) {
      <div class="consulta-resultado">
        <section class="resposta" aria-labelledby="titulo-resposta">
          <h2 id="titulo-resposta">Interpretação da IA</h2>
          <p class="pergunta-feita">{{ pergunta }}</p>
          @if (aviso()) {
            <p class="aviso" data-tom="atencao">{{ aviso() }}</p>
          }
          <!-- Sem espaço em volta das interpolações: o texto usa pre-wrap e mostraria cada espaço. -->
          <div class="texto-da-resposta" aria-live="polite">
            @for (parte of partes(); track $index) {
              @if (parte.tipo === 'texto') {
                <span>{{ parte.texto }}</span>
              } @else {
                <button
                  type="button"
                  class="citacao"
                  [attr.aria-label]="'Ver fonte ' + parte.numeros.join(' e ')"
                  (click)="irParaFonte(parte.numeros[0])"
                >{{ parte.texto }}</button>
              }
            }
          </div>
          @if (formulario().submitting() && !texto()) {
            <p class="dica">{{ fontes() ? 'A IA está lendo os trechos…' : 'Procurando nos livros…' }}</p>
          }
          @if (interrompida()) {
            <p class="dica">Resposta interrompida.</p>
          }
          <p class="dica">
            A IA local pode trocar números e nomes, mesmo citando a fonte certa. Os números entre
            colchetes levam ao trecho usado.
          </p>
        </section>

        @if (fontes(); as fontes) {
          <section class="fontes" aria-labelledby="titulo-fontes">
            <h2 id="titulo-fontes">Páginas de origem</h2>
            @for (fonte of fontes; track fonte.numero) {
              <article class="fonte" [id]="'fonte-' + fonte.numero" tabindex="-1" [attr.data-citada]="foiCitada(fonte)">
                <div class="fonte-cabeca">
                  <span class="numero">[{{ fonte.numero }}]</span>
                  <span>
                    <strong>{{ fonte.livro }}</strong>
                    · p. {{ fonte.pagina }} do PDF
                    @if (fonte.paginaImpressa) {
                      (impressa {{ fonte.paginaImpressa }})
                    }
                  </span>
                  @if (citadas() !== null) {
                    <span class="selo">{{ foiCitada(fonte) ? 'Citada' : 'Não citada' }}</span>
                  }
                </div>
                <blockquote class="trecho">{{ fonte.texto }}</blockquote>
                @if (fonte.lidaPorOcr) {
                  <p class="aviso" data-tom="atencao">Página lida por OCR: o texto pode ter erros. Confira no PDF.</p>
                }
                <div class="acoes">
                  <a class="botao" [href]="pdf(fonte)" target="_blank" rel="noopener">Abrir a página no PDF</a>
                  <a class="botao secundario" [routerLink]="['/livros', fonte.livroId]" [queryParams]="{ pagina: fonte.pagina }">
                    Texto extraído
                  </a>
                </div>
              </article>
            } @empty {
              @if (campanhaDaPergunta(); as campanhaId) {
                <p class="vazio">
                  Nenhum trecho encontrado nos livros desta campanha. Confira os
                  <a [routerLink]="['/campanhas', campanhaId]">livros da campanha</a>.
                </p>
              } @else {
                <p class="vazio">
                  Nenhum trecho encontrado. Confira se os livros terminaram de ser preparados na
                  <a routerLink="/">biblioteca</a>.
                </p>
              }
            }

            <!--
              Todas as regras que valem nesta consulta foram enviadas à IA, não só as que ela usou.
              Fechado por padrão, depois das páginas: a página de origem vem primeiro (ADR 0013).
            -->
            @if (regras().length > 0) {
              <details class="regras-consideradas">
                <summary>Regras da casa consideradas ({{ regras().length }})</summary>
                <p class="dica">Enviadas à IA junto dos trechos; escritas por você, prevalecem sobre os livros.</p>
                <ul class="regras">
                  @for (regra of regras(); track regra.id) {
                    <li class="regra">
                      <span class="selo">{{ regra.campanhaId ? 'Campanha' : 'Biblioteca' }}</span>
                      <p class="texto-da-regra">{{ regra.texto }}</p>
                    </li>
                  }
                </ul>
              </details>
            }
          </section>
        }
      </div>
    }
  `,
})
export class Consulta {
  private readonly dados = inject(ConsultaDados);
  private readonly campanhasDados = inject(CampanhasDados);
  private readonly router = inject(Router);

  /** ?campanha=id (withComponentInputBinding): a escolha fica na URL e sobrevive a recarregar. */
  readonly campanhaNaUrl = input<string | undefined>(undefined, { alias: 'campanha' });

  protected readonly campanhas = resource({ loader: () => this.campanhasDados.listar() });

  protected readonly campanhaEscolhida = computed(() => this.campanhaNaUrl() || null);

  /** A campanha da pergunta já feita, que pode ser diferente da escolhida agora. */
  protected readonly campanhaDaPergunta = signal<string | null>(null);

  protected readonly perguntaFeita = signal<string | null>(null);
  protected readonly fontes = signal<FonteDaResposta[] | null>(null);
  protected readonly texto = signal('');
  /** Null até o fim da resposta: só então se sabe o que foi citado. */
  protected readonly citadas = signal<number[] | null>(null);
  protected readonly aviso = signal<string | null>(null);
  protected readonly regras = signal<RegraDaCasaResposta[]>([]);
  protected readonly erro = signal<string | null>(null);
  protected readonly interrompida = signal(false);

  protected readonly partes = computed(() => separarCitacoes(this.texto(), this.fontes()?.length ?? 0));

  private readonly modelo = signal({ pergunta: '' });
  private cancelamento: AbortController | null = null;

  protected readonly formulario = form(
    this.modelo,
    (campo) => {
      required(campo.pergunta, { message: 'Escreva a pergunta.' });
      // Só espaços passaria pelo required, mas a API recusaria.
      pattern(campo.pergunta, /\S/, { message: 'Escreva a pergunta.' });
      maxLength(campo.pergunta, TAMANHO_MAXIMO_DA_PERGUNTA, { message: 'Pergunta longa demais.' });
    },
    {
      submission: {
        action: async (formulario) => {
          await this.perguntar(formulario().value().pergunta.trim());
          return undefined;
        },
      },
    },
  );

  constructor() {
    // Sair da tela interrompe a IA: não faz sentido ela continuar gerando para ninguém.
    inject(DestroyRef).onDestroy(() => this.cancelamento?.abort());
  }

  protected escolherCampanha(id: string): void {
    void this.router.navigate([], { queryParams: { campanha: id || null }, queryParamsHandling: 'merge' });
  }

  protected parar(): void {
    this.cancelamento?.abort();
  }

  protected foiCitada(fonte: FonteDaResposta): boolean {
    return this.citadas()?.includes(fonte.numero) ?? false;
  }

  protected pdf(fonte: FonteDaResposta): string {
    return enderecoDoPdf(fonte.livroId, fonte.pagina);
  }

  /** Um link "#fonte-1" iria para a raiz por causa do <base href>; por isso, rolagem direta. */
  protected irParaFonte(numero: number): void {
    const fonte = document.getElementById(`fonte-${numero}`);
    fonte?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    fonte?.focus({ preventScroll: true });
  }

  private async perguntar(pergunta: string): Promise<void> {
    this.cancelamento?.abort();
    const cancelamento = new AbortController();
    this.cancelamento = cancelamento;
    const campanhaId = this.campanhaEscolhida();
    this.perguntaFeita.set(pergunta);
    this.campanhaDaPergunta.set(campanhaId);
    this.fontes.set(null);
    this.texto.set('');
    this.citadas.set(null);
    this.aviso.set(null);
    this.regras.set([]);
    this.erro.set(null);
    this.interrompida.set(false);

    try {
      for await (const evento of this.dados.perguntar(pergunta, campanhaId, cancelamento.signal)) {
        switch (evento.tipo) {
          case 'fontes':
            this.fontes.set(evento.fontes);
            break;
          case 'regras':
            this.regras.set(evento.regras);
            break;
          case 'aviso':
            this.aviso.set(evento.mensagem);
            break;
          case 'texto':
            this.texto.update((atual) => atual + evento.pedaco);
            break;
          case 'fim':
            this.citadas.set(evento.citadas);
            break;
          case 'erro':
            this.erro.set(evento.mensagem);
            break;
        }
      }
    } catch (falha) {
      if (cancelamento.signal.aborted) {
        this.interrompida.set(true);
      } else {
        this.erro.set(
          falha instanceof ErroDaConsulta ? falha.message : 'Não foi possível consultar. O servidor está no ar?',
        );
      }
    } finally {
      if (this.cancelamento === cancelamento) {
        this.cancelamento = null;
      }
    }
  }
}
