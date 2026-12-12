import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, input, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required, schema } from '@angular/forms/signals';
import { ElementoResposta } from '../../api/models';
import { ErrosDoCampo, errosDaSubmissao } from '../../contas/erros-do-formulario';
import { errosDoServidor } from '../../contas/mensagem-de-erro';
import {
  ElementosDados,
  LIMITES_DO_ELEMENTO,
  SITUACOES_DO_ELEMENTO,
  TIPOS_DE_ELEMENTO,
  TextoDoElemento,
  textoDoElemento,
  tipoTemFicha,
} from '../elementos-dados';

/** Ficha aberta num elemento: o texto vem da API ao abrir. */
interface FichaAberta {
  elementoId: string;
  versao: number;
}

const VAZIO: TextoDoElemento = { tipo: 'Pnj', nome: '', descricao: '', situacao: 'Planejado' };

/** Regras dos dois formulários (novo e edição), iguais às da API. */
const validarElemento = schema<TextoDoElemento>((campo) => {
  required(campo.nome, { message: 'Informe o nome.' });
  pattern(campo.nome, /\S/, { message: 'Informe o nome.' });
  maxLength(campo.nome, LIMITES_DO_ELEMENTO.nome, { message: 'Nome longo demais.' });
  maxLength(campo.descricao, LIMITES_DO_ELEMENTO.descricao, { message: 'Descrição longa demais.' });
});

/**
 * Elementos da história da campanha (PNJs, criaturas, locais...), agrupados por tipo. O mestre
 * cria e edita à mão; na fatia 5, as propostas aprovadas da IA também chegam aqui.
 */
@Component({
  selector: 'app-elementos',
  imports: [FormRoot, FormField, ErrosDoCampo, NgTemplateOutlet],
  template: `
    <section class="painel" aria-labelledby="titulo-elementos">
      <h2 id="titulo-elementos">Elementos da história</h2>
      <p class="dica-da-secao">
        PNJs, criaturas, locais, facções e tramas da campanha. O que ainda não foi jogado fica como planejado.
      </p>
      @if (elementos.error()) {
        <p class="erro" role="alert">Não foi possível carregar os elementos da história.</p>
      } @else if (elementos.hasValue()) {
        @for (grupo of grupos(); track grupo.tipo) {
          <h3 class="grupo-de-elementos">{{ grupo.titulo }}</h3>
          <ul class="elementos">
            @for (elemento of grupo.elementos; track elemento.id) {
              <li class="elemento">
                @if (editando() === elemento.id) {
                  <form [formRoot]="formularioDeEdicao">
                    <ng-container *ngTemplateOutlet="campos; context: { $implicit: formularioDeEdicao }" />
                    <div class="acoes">
                      <button type="submit" [disabled]="formularioDeEdicao().submitting()">Salvar</button>
                      <button type="button" class="secundario" (click)="editando.set(null)">Cancelar</button>
                    </div>
                  </form>
                } @else {
                  <div class="elemento-cabeca">
                    <h4>{{ elemento.nome }}</h4>
                    <span class="selo" [attr.data-tom]="elemento.situacao === 'Ocorrido' ? null : 'atencao'">
                      {{ elemento.situacao === 'Ocorrido' ? 'Ocorrido' : 'Planejado' }}
                    </span>
                  </div>
                  @if (elemento.descricao) {
                    <p class="descricao-do-elemento">{{ elemento.descricao }}</p>
                  }
                  @if (fichaAberta()?.elementoId === elemento.id) {
                    <form class="ficha-do-elemento" [formRoot]="formularioDaFicha">
                      <label>
                        <span>Ficha <span class="opcional">(atributos, do jeito do seu sistema; a IA não lê)</span></span>
                        <textarea rows="8" [formField]="formularioDaFicha.ficha"></textarea>
                        <app-erros-do-campo [campo]="formularioDaFicha.ficha" />
                      </label>
                      <div class="acoes">
                        <button type="submit" [disabled]="formularioDaFicha().submitting()">Salvar ficha</button>
                        <button type="button" class="secundario" (click)="fichaAberta.set(null)">Fechar</button>
                      </div>
                    </form>
                  } @else {
                    <div class="acoes">
                      <button type="button" class="secundario" (click)="comecarEdicao(elemento)">Editar</button>
                      @if (temFicha(elemento.tipo)) {
                        <button type="button" class="secundario" (click)="abrirFicha(elemento)">
                          {{ elemento.temFicha ? 'Ficha' : 'Criar ficha' }}
                        </button>
                      }
                      <button type="button" class="secundario" (click)="excluir(elemento)">Excluir</button>
                    </div>
                  }
                }
              </li>
            }
          </ul>
        } @empty {
          <p class="vazio">Nenhum elemento da história.</p>
        }
        <!-- Perto do formulário: com a lista cheia, o topo da seção fica fora da tela. -->
        @if (erro()) {
          <p class="erro" role="alert">{{ erro() }}</p>
        }

        <form class="formulario-curto" [formRoot]="formularioNovo">
          <ng-container *ngTemplateOutlet="campos; context: { $implicit: formularioNovo, novo: true }" />
          <button type="submit" class="secundario" [disabled]="formularioNovo().submitting()">Adicionar elemento</button>
        </form>
      }
    </section>

    <!-- Os mesmos campos no novo e na edição. A situação só aparece na edição: todo elemento nasce planejado. -->
    <ng-template #campos let-f let-novo="novo">
      <div class="campos-lado-a-lado">
        <label>
          Tipo
          <select [formField]="f.tipo">
            @for (tipo of tipos; track tipo.valor) {
              <option [value]="tipo.valor">{{ tipo.rotulo }}</option>
            }
          </select>
        </label>
        <label>
          {{ novo ? 'Novo elemento' : 'Nome' }}
          <input type="text" [formField]="f.nome" />
          <app-erros-do-campo [campo]="f.nome" />
        </label>
        @if (!novo) {
          <label>
            Situação
            <select [formField]="f.situacao">
              @for (situacao of situacoes; track situacao.valor) {
                <option [value]="situacao.valor">{{ situacao.rotulo }}</option>
              }
            </select>
          </label>
        }
      </div>
      <label>
        <span>Descrição <span class="opcional">(opcional)</span></span>
        <textarea rows="3" [formField]="f.descricao"></textarea>
        <app-erros-do-campo [campo]="f.descricao" />
      </label>
    </ng-template>
  `,
})
export class Elementos {
  private readonly dados = inject(ElementosDados);

  readonly campanhaId = input.required<string>();

  /** Muda quando uma proposta aprovada cria um elemento fora desta seção. */
  readonly atualizacao = input(0);

  protected readonly tipos = TIPOS_DE_ELEMENTO;
  protected readonly temFicha = tipoTemFicha;
  protected readonly situacoes = SITUACOES_DO_ELEMENTO;

  protected readonly elementos = resource({
    params: () => ({ campanhaId: this.campanhaId(), atualizacao: this.atualizacao() }),
    loader: ({ params }) => this.dados.listar(params.campanhaId),
  });

  /** A API já ordena por tipo e nome; aqui só se separa em grupos, sem os vazios. */
  protected readonly grupos = computed(() => {
    const elementos = this.elementos.hasValue() ? this.elementos.value() : [];
    return TIPOS_DE_ELEMENTO.map((tipo) => ({
      tipo: tipo.valor,
      titulo: tipo.grupo,
      elementos: elementos.filter((e) => e.tipo === tipo.valor),
    })).filter((grupo) => grupo.elementos.length > 0);
  });

  protected readonly erro = signal<string | null>(null);
  protected readonly editando = signal<string | null>(null);

  private readonly novo = signal<TextoDoElemento>({ ...VAZIO });
  private readonly edicao = signal<TextoDoElemento>({ ...VAZIO });
  private versaoEmEdicao = 0;

  protected readonly formularioNovo = form(this.novo, validarElemento, {
    submission: {
      action: async (formulario) => {
        this.erro.set(null);
        try {
          await this.dados.criar(this.campanhaId(), formulario().value());
          // Mantém o tipo escolhido: é comum cadastrar vários do mesmo tipo seguidos.
          this.novo.set({ ...VAZIO, tipo: formulario().value().tipo });
          formulario().reset();
          this.elementos.reload();
          return undefined;
        } catch (falha) {
          const { erros, geral } = errosDaSubmissao(falha, { nome: formulario.nome, descricao: formulario.descricao });
          this.erro.set(geral);
          return erros;
        }
      },
    },
  });

  protected readonly formularioDeEdicao = form(this.edicao, validarElemento, {
    submission: {
      action: async (formulario) => {
        this.erro.set(null);
        const elementoId = this.editando();
        if (!elementoId) {
          return undefined;
        }
        try {
          await this.dados.alterar(this.campanhaId(), elementoId, formulario().value(), this.versaoEmEdicao);
          this.editando.set(null);
          this.elementos.reload();
          return undefined;
        } catch (falha) {
          // O texto digitado continua no formulário, inclusive no 409 (outra aba salvou antes).
          const { erros, geral } = errosDaSubmissao(falha, { nome: formulario.nome, descricao: formulario.descricao });
          this.erro.set(geral);
          return erros;
        }
      },
    },
  });

  protected readonly fichaAberta = signal<FichaAberta | null>(null);
  private readonly ficha = signal({ ficha: '' });

  protected readonly formularioDaFicha = form(
    this.ficha,
    (campo) => maxLength(campo.ficha, LIMITES_DO_ELEMENTO.ficha, { message: 'Ficha longa demais.' }),
    {
      submission: {
        action: async (formulario) => {
          this.erro.set(null);
          const aberta = this.fichaAberta();
          if (!aberta) {
            return undefined;
          }
          try {
            await this.dados.gravarFicha(this.campanhaId(), aberta.elementoId, formulario().value().ficha, aberta.versao);
            this.fichaAberta.set(null);
            // A versão do elemento mudou junto com a ficha: a lista precisa da nova para editar.
            this.elementos.reload();
            return undefined;
          } catch (falha) {
            const { erros, geral } = errosDaSubmissao(falha, { ficha: formulario.ficha });
            this.erro.set(geral);
            return erros;
          }
        },
      },
    },
  );

  protected async abrirFicha(elemento: ElementoResposta): Promise<void> {
    this.erro.set(null);
    this.editando.set(null);
    try {
      const { ficha, versao } = await this.dados.obterFicha(this.campanhaId(), elemento.id);
      this.ficha.set({ ficha: ficha ?? '' });
      this.formularioDaFicha().reset();
      this.fichaAberta.set({ elementoId: elemento.id, versao });
    } catch (falha) {
      this.erro.set(errosDoServidor(falha).geral ?? 'Não foi possível abrir a ficha.');
    }
  }

  protected comecarEdicao(elemento: ElementoResposta): void {
    this.erro.set(null);
    this.fichaAberta.set(null);
    this.edicao.set(textoDoElemento(elemento));
    this.versaoEmEdicao = elemento.versao;
    this.formularioDeEdicao().reset();
    this.editando.set(elemento.id);
  }

  protected async excluir(elemento: ElementoResposta): Promise<void> {
    if (!confirm(`Excluir o elemento "${elemento.nome}"?`)) {
      return;
    }
    this.erro.set(null);
    try {
      await this.dados.excluir(this.campanhaId(), elemento.id);
      this.elementos.reload();
    } catch (falha) {
      const { porCampo, geral } = errosDoServidor(falha);
      this.erro.set(geral ?? Object.values(porCampo).flat()[0] ?? 'Não foi possível excluir.');
    }
  }
}
