import { Component, computed, inject, input, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required } from '@angular/forms/signals';
import { RegraDaCasaResposta } from '../api/models';
import { ErrosDoCampo, errosDaSubmissao } from '../contas/erros-do-formulario';
import { errosDoServidor } from '../contas/mensagem-de-erro';
import { RegrasDaCasaDados, TAMANHO_MAXIMO_DA_REGRA } from './regras-da-casa-dados';

/**
 * Regras e interpretações do mestre. Sem campanha, as da biblioteca (valem em toda consulta);
 * com campanha, só as dela. Vão inteiras para a IA, por isso há um limite de caracteres somados.
 */
@Component({
  selector: 'app-regras-da-casa',
  imports: [FormRoot, FormField, ErrosDoCampo],
  template: `
    <section class="painel" aria-labelledby="titulo-regras">
      <h2 id="titulo-regras">Regras da casa</h2>
      <p class="dica-da-secao">
        @if (campanhaId()) {
          Valem só nas consultas desta campanha, junto com as da biblioteca.
        } @else {
          Valem em todas as consultas. As de uma campanha ficam na página dela.
        }
        Na resposta, a regra da casa prevalece sobre o livro e aparece à parte.
      </p>
      @if (regras.error()) {
        <p class="erro" role="alert">Não foi possível carregar as regras da casa.</p>
      } @else if (regras.hasValue()) {
        <ul class="regras">
          @for (regra of regras.value().regras; track regra.id) {
            <li class="regra">
              @if (editando() === regra.id) {
                <label>
                  <span class="visualmente-oculto">Texto da regra</span>
                  <textarea rows="3" [maxLength]="tamanhoMaximo" [value]="textoEditado()" (input)="editar($event)"></textarea>
                </label>
                <div class="acoes">
                  <button type="button" (click)="salvar(regra)">Salvar</button>
                  <button type="button" class="secundario" (click)="editando.set(null)">Cancelar</button>
                </div>
              } @else {
                <p class="texto-da-regra">{{ regra.texto }}</p>
                <div class="acoes">
                  <button type="button" class="secundario" (click)="comecarEdicao(regra)">Editar</button>
                  <button type="button" class="secundario" (click)="excluir(regra)">Excluir</button>
                </div>
              }
            </li>
          } @empty {
            <li class="vazio">Nenhuma regra da casa.</li>
          }
        </ul>
        <p class="dica" [attr.data-tom]="quaseCheio() ? 'atencao' : null">
          {{ regras.value().caracteresUsados }} de {{ regras.value().caracteresPermitidos }} caracteres usados.
        </p>
        <!-- Perto do formulário: com a lista cheia, o topo da seção fica fora da tela. -->
        @if (erro()) {
          <p class="erro" role="alert">{{ erro() }}</p>
        }

        <form class="formulario-curto" [formRoot]="formulario">
          <label>
            <span>Nova regra <span class="opcional">(até {{ tamanhoMaximo }} caracteres)</span></span>
            <textarea rows="3" [formField]="formulario.texto"></textarea>
            <app-erros-do-campo [campo]="formulario.texto" />
          </label>
          <button type="submit" class="secundario" [disabled]="formulario().submitting()">Adicionar regra</button>
        </form>
      }
    </section>
  `,
})
export class RegrasDaCasa {
  private readonly dados = inject(RegrasDaCasaDados);

  /** Vazio: regras da biblioteca. */
  readonly campanhaId = input<string | null>(null);

  protected readonly tamanhoMaximo = TAMANHO_MAXIMO_DA_REGRA;

  protected readonly regras = resource({
    params: () => ({ campanhaId: this.campanhaId() }),
    loader: ({ params }) => this.dados.listar(params.campanhaId),
  });

  protected readonly quaseCheio = computed(() => {
    if (!this.regras.hasValue()) {
      return false;
    }
    const { caracteresUsados, caracteresPermitidos } = this.regras.value();
    return caracteresUsados >= caracteresPermitidos * 0.8;
  });

  protected readonly erro = signal<string | null>(null);
  protected readonly editando = signal<string | null>(null);
  protected readonly textoEditado = signal('');

  private readonly nova = signal({ texto: '' });

  protected readonly formulario = form(
    this.nova,
    (campo) => {
      required(campo.texto, { message: 'Escreva a regra.' });
      pattern(campo.texto, /\S/, { message: 'Escreva a regra.' });
      maxLength(campo.texto, TAMANHO_MAXIMO_DA_REGRA, { message: 'Regra longa demais.' });
    },
    {
      submission: {
        action: async (formulario) => {
          this.erro.set(null);
          try {
            await this.dados.criar(formulario().value().texto, this.campanhaId());
            this.nova.set({ texto: '' });
            formulario().reset();
            this.regras.reload();
            return undefined;
          } catch (falha) {
            const { erros, geral } = errosDaSubmissao(falha, { texto: formulario.texto });
            this.erro.set(geral);
            return erros;
          }
        },
      },
    },
  );

  protected comecarEdicao(regra: RegraDaCasaResposta): void {
    this.erro.set(null);
    this.textoEditado.set(regra.texto);
    this.editando.set(regra.id);
  }

  protected editar(evento: Event): void {
    this.textoEditado.set((evento.target as HTMLTextAreaElement).value);
  }

  protected async salvar(regra: RegraDaCasaResposta): Promise<void> {
    const texto = this.textoEditado().trim();
    if (!texto) {
      this.erro.set('Escreva a regra ou exclua.');
      return;
    }
    if (await this.executar(() => this.dados.alterar(regra.id, texto))) {
      this.editando.set(null);
    }
  }

  protected async excluir(regra: RegraDaCasaResposta): Promise<void> {
    if (confirm(`Excluir a regra "${resumo(regra.texto)}"?`)) {
      await this.executar(() => this.dados.excluir(regra.id));
    }
  }

  /** Mantém o texto em edição se a API recusar (por exemplo, limite de caracteres). */
  private async executar(acao: () => Promise<unknown>): Promise<boolean> {
    this.erro.set(null);
    try {
      await acao();
      this.regras.reload();
      return true;
    } catch (falha) {
      const { porCampo, geral } = errosDoServidor(falha);
      this.erro.set(geral ?? Object.values(porCampo).flat()[0] ?? 'Não foi possível salvar.');
      return false;
    }
  }
}

function resumo(texto: string): string {
  return texto.length > 60 ? `${texto.slice(0, 60)}…` : texto;
}
