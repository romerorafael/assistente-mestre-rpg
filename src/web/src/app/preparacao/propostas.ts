import { Component, computed, inject, input, output, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required, schema } from '@angular/forms/signals';
import { PropostaResposta } from '../api/models';
import { TIPOS_DE_ELEMENTO } from '../campanhas/elementos-dados';
import { ErrosDoCampo, errosDaSubmissao } from '../contas/erros-do-formulario';
import { errosDoServidor } from '../contas/mensagem-de-erro';
import {
  EdicaoDaProposta,
  LIMITES_DA_PROPOSTA,
  PropostasDados,
  criaElemento,
  edicaoDaProposta,
  rotuloDaProposta,
} from './propostas-dados';

const VAZIA: EdicaoDaProposta = { tipoDoElemento: 'Outro', nome: '', texto: '' };

/** O nome obrigatório do novo elemento é conferido pela API, que sabe o tipo da proposta. */
const validarProposta = schema<EdicaoDaProposta>((campo) => {
  required(campo.texto, { message: 'Escreva o texto.' });
  pattern(campo.texto, /\S/, { message: 'Escreva o texto.' });
  maxLength(campo.texto, LIMITES_DA_PROPOSTA.texto, { message: 'Texto longo demais.' });
  maxLength(campo.nome, LIMITES_DA_PROPOSTA.nome, { message: 'Nome longo demais.' });
});

/**
 * Propostas pendentes da campanha (ADR 0012, 0015 e 0017). Nada muda na campanha até o mestre
 * aprovar; ele pode editar antes. Aparece na página da campanha, na conversa de preparação e,
 * só com as da sessão, no encerramento.
 */
@Component({
  selector: 'app-propostas',
  imports: [FormRoot, FormField, ErrosDoCampo],
  template: `
    <section class="painel" aria-labelledby="titulo-propostas">
      <h2 id="titulo-propostas">Propostas pendentes</h2>
      <p class="dica-da-secao">
        Sugestões da IA para a campanha. Nada muda até você aprovar; edite antes, se quiser.
      </p>
      @if (propostas.error()) {
        <p class="erro" role="alert">Não foi possível carregar as propostas.</p>
      } @else if (propostas.hasValue()) {
        <ul class="propostas">
          @for (proposta of visiveis(); track proposta.id) {
            <li class="proposta">
              <p class="tipo-da-proposta">{{ rotulo(proposta) }}</p>
              @if (editando() === proposta.id) {
                <form [formRoot]="formulario">
                  @if (criaElemento(proposta.tipo)) {
                    <div class="campos-lado-a-lado">
                      <label>
                        Tipo
                        <select [formField]="formulario.tipoDoElemento">
                          @for (tipo of tipos; track tipo.valor) {
                            <option [value]="tipo.valor">{{ tipo.rotulo }}</option>
                          }
                        </select>
                      </label>
                      <label>
                        Nome
                        <input type="text" [formField]="formulario.nome" />
                        <app-erros-do-campo [campo]="formulario.nome" />
                      </label>
                    </div>
                  }
                  <label>
                    {{ criaElemento(proposta.tipo) ? 'Descrição' : 'Texto a acrescentar' }}
                    <textarea rows="4" [formField]="formulario.texto"></textarea>
                    <app-erros-do-campo [campo]="formulario.texto" />
                  </label>
                  <div class="acoes">
                    <button type="submit" [disabled]="formulario().submitting()">Aprovar</button>
                    <button type="button" class="secundario" (click)="editando.set(null)">Cancelar</button>
                  </div>
                </form>
              } @else {
                @if (proposta.nome) {
                  <h3>{{ proposta.nome }}</h3>
                }
                <p class="texto-da-proposta">{{ proposta.texto }}</p>
                <div class="acoes">
                  <button type="button" [disabled]="decidindo() === proposta.id" (click)="aprovar(proposta)">Aprovar</button>
                  <!-- Marcar como ocorrido só muda a situação: o texto é a justificativa da IA, não há o que editar. -->
                  @if (proposta.tipo !== 'MarcarComoOcorrido') {
                    <button type="button" class="secundario" (click)="comecarEdicao(proposta)">Editar</button>
                  }
                  <button type="button" class="secundario" [disabled]="decidindo() === proposta.id" (click)="recusar(proposta)">
                    Recusar
                  </button>
                </div>
              }
              @if (erro()?.id === proposta.id) {
                <p class="erro" role="alert">{{ erro()!.mensagem }}</p>
              }
            </li>
          } @empty {
            <p class="vazio">
              {{ sessaoId() ? 'Nenhuma proposta pendente desta sessão.' : 'Nenhuma proposta pendente. Peça propostas numa conversa de preparação ou no encerramento de uma sessão.' }}
            </p>
          }
        </ul>
      }
    </section>
  `,
})
export class Propostas {
  private readonly dados = inject(PropostasDados);

  readonly campanhaId = input.required<string>();

  /** Muda quando o pai sabe que há propostas novas (a conversa acabou de gerar). */
  readonly atualizacao = input(0);

  /** No encerramento: só as propostas que vieram do resumo desta sessão. */
  readonly sessaoId = input<string | null>(null);

  /** Avisa o pai para recarregar o que a aprovação mudou (elementos ou texto da campanha). */
  readonly aprovada = output<PropostaResposta>();

  protected readonly tipos = TIPOS_DE_ELEMENTO;
  protected readonly rotulo = rotuloDaProposta;

  protected readonly propostas = resource({
    params: () => ({ campanhaId: this.campanhaId(), atualizacao: this.atualizacao() }),
    loader: ({ params }) => this.dados.listar(params.campanhaId),
  });

  protected readonly visiveis = computed(() => {
    const todas = this.propostas.hasValue() ? this.propostas.value() : [];
    const sessaoId = this.sessaoId();
    return sessaoId ? todas.filter((p) => p.sessaoId === sessaoId) : todas;
  });

  protected readonly criaElemento = criaElemento;

  protected readonly editando = signal<string | null>(null);
  protected readonly decidindo = signal<string | null>(null);
  protected readonly erro = signal<{ id: string; mensagem: string } | null>(null);

  private readonly edicao = signal<EdicaoDaProposta>({ ...VAZIA });

  protected readonly formulario = form(this.edicao, validarProposta, {
    submission: {
      action: async (formulario) => {
        const proposta = this.propostas.value()?.find((p) => p.id === this.editando());
        if (!proposta) {
          return undefined;
        }
        this.erro.set(null);
        try {
          await this.dados.aprovar(this.campanhaId(), proposta, formulario().value());
          this.concluir(proposta, true);
          return undefined;
        } catch (falha) {
          const { erros, geral } = errosDaSubmissao(falha, { nome: formulario.nome, texto: formulario.texto });
          if (geral) {
            this.erro.set({ id: proposta.id, mensagem: geral });
          }
          return erros;
        }
      },
    },
  });

  protected comecarEdicao(proposta: PropostaResposta): void {
    this.erro.set(null);
    this.edicao.set(edicaoDaProposta(proposta));
    this.formulario().reset();
    this.editando.set(proposta.id);
  }

  protected async aprovar(proposta: PropostaResposta): Promise<void> {
    await this.decidir(proposta, async () => {
      await this.dados.aprovar(this.campanhaId(), proposta, edicaoDaProposta(proposta));
      this.concluir(proposta, true);
    });
  }

  protected async recusar(proposta: PropostaResposta): Promise<void> {
    await this.decidir(proposta, async () => {
      await this.dados.recusar(this.campanhaId(), proposta.id);
      this.concluir(proposta, false);
    });
  }

  private async decidir(proposta: PropostaResposta, acao: () => Promise<void>): Promise<void> {
    this.erro.set(null);
    this.decidindo.set(proposta.id);
    try {
      await acao();
    } catch (falha) {
      const { geral, porCampo } = errosDoServidor(falha);
      // Sem edição, um erro de campo (nome vazio) só se corrige editando: abre a edição.
      if (porCampo['nome']) {
        this.comecarEdicao(proposta);
      }
      this.erro.set({ id: proposta.id, mensagem: geral ?? Object.values(porCampo).flat().join(' ') });
    } finally {
      this.decidindo.set(null);
    }
  }

  private concluir(proposta: PropostaResposta, aprovada: boolean): void {
    this.editando.set(null);
    const restantes = (this.propostas.value() ?? []).filter((p) => p.id !== proposta.id);
    this.propostas.set(restantes);
    if (aprovada) {
      this.aprovada.emit(proposta);
    }
  }
}
