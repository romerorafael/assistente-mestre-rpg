import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, input, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, required, schema } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { SessaoResposta } from '../api/models';
import { JogadoresDados } from '../campanhas/jogadores-dados';
import { ErrosDoCampo, errosDaSubmissao } from '../contas/erros-do-formulario';
import { errosDoServidor } from '../contas/mensagem-de-erro';
import {
  LIMITES_DA_SESSAO,
  SessoesDados,
  TextoDaSessao,
  dataPorExtenso,
  hoje,
  passadasSemResumo,
  textoDaSessao,
} from './sessoes-dados';

/** Personagem com o jogador ao lado, para a lista de presença. */
interface PersonagemDaMesa {
  id: string;
  nome: string;
  jogador: string;
}

/** Regras do formulário, iguais às da API. */
const validarSessao = schema<TextoDaSessao>((campo) => {
  required(campo.data, { message: 'Informe a data.' });
  maxLength(campo.plano, LIMITES_DA_SESSAO.plano, { message: 'Plano longo demais.' });
});

/**
 * Sessões da campanha (fatia 6): data, quem está presente e o plano da noite. É o que a Mesa
 * vai ler para adaptar a história quando o grupo sai do planejado ou alguém falta.
 */
@Component({
  selector: 'app-sessoes',
  imports: [FormRoot, FormField, ErrosDoCampo, NgTemplateOutlet, RouterLink],
  template: `
    <section class="painel" aria-labelledby="titulo-sessoes">
      <h2 id="titulo-sessoes">Sessões</h2>
      <p class="dica-da-secao">Cada dia de jogo, com quem estará na mesa e o que você preparou para a noite.</p>
      @if (sessoes.error() || personagens.error()) {
        <p class="erro" role="alert">Não foi possível carregar as sessões.</p>
      } @else if (sessoes.hasValue() && personagens.hasValue()) {
        @if (semResumo().length > 0) {
          <p class="aviso" data-tom="atencao">
            {{ semResumo().length === 1 ? 'Uma sessão passada está sem resumo' : semResumo().length + ' sessões passadas estão sem resumo' }}:
            o que foi jogado ainda não chegou à campanha. Encerre com o resumo da noite.
          </p>
        }
        <ul class="sessoes">
          @for (sessao of sessoes.value(); track sessao.id) {
            <li class="sessao">
              @if (editando() === sessao.id) {
                <form [formRoot]="formularioDeEdicao">
                  <ng-container *ngTemplateOutlet="campos; context: { $implicit: formularioDeEdicao }" />
                  <div class="acoes">
                    <button type="submit" [disabled]="formularioDeEdicao().submitting()">Salvar</button>
                    <button type="button" class="secundario" (click)="editando.set(null)">Cancelar</button>
                  </div>
                </form>
              } @else {
                <div class="sessao-cabeca">
                  <h3>{{ dataPorExtenso(sessao.data) }}</h3>
                  @if (sessao.resumo) {
                    <span class="selo">Encerrada</span>
                  }
                </div>
                <p class="presencas">{{ descreverPresenca(sessao) }}</p>
                @if (sessao.resumo) {
                  <p class="plano-da-sessao">{{ sessao.resumo }}</p>
                } @else if (sessao.plano) {
                  <p class="plano-da-sessao">{{ sessao.plano }}</p>
                }
                <div class="acoes">
                  @if (!sessao.resumo) {
                    <a class="botao" [routerLink]="['/campanhas', campanhaId(), 'sessoes', sessao.id, 'mesa']">Abrir a Mesa</a>
                  }
                  <a
                    class="botao"
                    [class.secundario]="!sessao.resumo"
                    [routerLink]="['/campanhas', campanhaId(), 'sessoes', sessao.id, 'encerramento']"
                  >
                    {{ sessao.resumo ? 'Ver o resumo' : 'Encerrar' }}
                  </a>
                  <button type="button" class="secundario" (click)="comecarEdicao(sessao)">Editar</button>
                  <button type="button" class="secundario" (click)="excluir(sessao)">Excluir</button>
                </div>
              }
            </li>
          } @empty {
            <li class="vazio">Nenhuma sessão.</li>
          }
        </ul>
        <!-- Perto do formulário: com a lista cheia, o topo da seção fica fora da tela. -->
        @if (erro()) {
          <p class="erro" role="alert">{{ erro() }}</p>
        }

        @if (criando()) {
          <form class="formulario-curto" [formRoot]="formularioNovo">
            <ng-container *ngTemplateOutlet="campos; context: { $implicit: formularioNovo }" />
            <div class="acoes">
              <button type="submit" [disabled]="formularioNovo().submitting()">Criar sessão</button>
              <button type="button" class="secundario" (click)="criando.set(false)">Cancelar</button>
            </div>
          </form>
        } @else {
          <button type="button" class="secundario" (click)="comecarNova()">Nova sessão</button>
        }
      }
    </section>

    <!-- Os mesmos campos na nova sessão e na edição. -->
    <ng-template #campos let-f>
      <label>
        Data
        <input type="date" [formField]="f.data" />
        <app-erros-do-campo [campo]="f.data" />
      </label>
      <fieldset class="escolhas presencas-da-sessao">
        <legend>Personagens presentes</legend>
        @for (personagem of personagens.value(); track personagem.id) {
          <label class="escolha">
            <input type="checkbox" [checked]="presentes().has(personagem.id)" (change)="alternar(personagem.id)" />
            <span>{{ personagem.nome }} <span class="opcional">({{ personagem.jogador }})</span></span>
          </label>
        } @empty {
          <p class="vazio">Nenhum personagem cadastrado na campanha.</p>
        }
      </fieldset>
      <label>
        <span>Plano da sessão <span class="opcional">(opcional)</span></span>
        <textarea rows="4" [formField]="f.plano"></textarea>
        <app-erros-do-campo [campo]="f.plano" />
      </label>
    </ng-template>
  `,
})
export class Sessoes {
  private readonly dados = inject(SessoesDados);
  private readonly jogadores = inject(JogadoresDados);

  readonly campanhaId = input.required<string>();

  protected readonly dataPorExtenso = dataPorExtenso;

  protected readonly sessoes = resource({
    params: () => ({ campanhaId: this.campanhaId() }),
    loader: ({ params }) => this.dados.listar(params.campanhaId),
  });

  /** Lido de novo ao abrir um formulário: um personagem criado na seção de jogadores já aparece. */
  protected readonly personagens = resource({
    params: () => ({ campanhaId: this.campanhaId() }),
    loader: ({ params }) => this.carregarPersonagens(params.campanhaId),
  });

  protected readonly semResumo = computed(() => passadasSemResumo(this.sessoes.hasValue() ? this.sessoes.value() : []));

  private readonly nomes = computed(
    () => new Map((this.personagens.hasValue() ? this.personagens.value() : []).map((p) => [p.id, p.nome])),
  );

  protected readonly erro = signal<string | null>(null);
  protected readonly editando = signal<string | null>(null);
  protected readonly criando = signal(false);

  /** Fora do Signal Form: a lista de presença é um conjunto de ids, não um campo de texto. */
  protected readonly presentes = signal<ReadonlySet<string>>(new Set());

  private readonly nova = signal<TextoDaSessao>({ data: hoje(), plano: '' });
  private readonly edicao = signal<TextoDaSessao>({ data: hoje(), plano: '' });
  private versaoEmEdicao = 0;

  protected readonly formularioNovo = form(this.nova, validarSessao, {
    submission: {
      action: async (formulario) => {
        this.erro.set(null);
        try {
          await this.dados.criar(this.campanhaId(), formulario().value(), [...this.presentes()]);
          this.criando.set(false);
          this.sessoes.reload();
          return undefined;
        } catch (falha) {
          const { erros, geral } = errosDaSubmissao(falha, { data: formulario.data, plano: formulario.plano });
          this.erro.set(geral);
          return erros;
        }
      },
    },
  });

  protected readonly formularioDeEdicao = form(this.edicao, validarSessao, {
    submission: {
      action: async (formulario) => {
        this.erro.set(null);
        const sessaoId = this.editando();
        if (!sessaoId) {
          return undefined;
        }
        try {
          await this.dados.alterar(
            this.campanhaId(),
            sessaoId,
            formulario().value(),
            [...this.presentes()],
            this.versaoEmEdicao,
          );
          this.editando.set(null);
          this.sessoes.reload();
          return undefined;
        } catch (falha) {
          // O texto digitado continua no formulário, inclusive no 409 (outra aba salvou antes).
          const { erros, geral } = errosDaSubmissao(falha, { data: formulario.data, plano: formulario.plano });
          this.erro.set(geral);
          return erros;
        }
      },
    },
  });

  /** "Presentes: A e B. Ausente: C." Os ausentes contam tanto quanto os presentes (caso d). */
  protected descreverPresenca(sessao: SessaoResposta): string {
    const todos = this.personagens.hasValue() ? this.personagens.value() : [];
    if (todos.length === 0) {
      return 'Nenhum personagem cadastrado.';
    }
    const marcados = new Set(sessao.personagensPresentes);
    const presentes = todos.filter((p) => marcados.has(p.id)).map((p) => p.nome);
    const ausentes = todos.filter((p) => !marcados.has(p.id)).map((p) => p.nome);
    const partes = [
      presentes.length === 0 ? 'Ninguém marcado como presente.' : `${presentes.length === 1 ? 'Presente' : 'Presentes'}: ${lista(presentes)}.`,
    ];
    if (presentes.length > 0 && ausentes.length > 0) {
      partes.push(`${ausentes.length === 1 ? 'Ausente' : 'Ausentes'}: ${lista(ausentes)}.`);
    }
    return partes.join(' ');
  }

  protected alternar(personagemId: string): void {
    const novo = new Set(this.presentes());
    if (!novo.delete(personagemId)) {
      novo.add(personagemId);
    }
    this.presentes.set(novo);
  }

  /** A nova sessão já vem com hoje e todos presentes: é o caso mais comum. */
  protected async comecarNova(): Promise<void> {
    this.erro.set(null);
    this.editando.set(null);
    if (!(await this.atualizarPersonagens())) {
      return;
    }
    this.presentes.set(new Set(this.nomes().keys()));
    this.nova.set({ data: hoje(), plano: '' });
    this.formularioNovo().reset();
    this.criando.set(true);
  }

  protected async comecarEdicao(sessao: SessaoResposta): Promise<void> {
    this.erro.set(null);
    this.criando.set(false);
    if (!(await this.atualizarPersonagens())) {
      return;
    }
    this.edicao.set(textoDaSessao(sessao));
    this.presentes.set(new Set(sessao.personagensPresentes));
    this.versaoEmEdicao = sessao.versao;
    this.formularioDeEdicao().reset();
    this.editando.set(sessao.id);
  }

  private async carregarPersonagens(campanhaId: string): Promise<PersonagemDaMesa[]> {
    return (await this.jogadores.listar(campanhaId)).flatMap((j) =>
      j.personagens.map((p) => ({ id: p.id, nome: p.nome, jogador: j.nome })),
    );
  }

  /** Espera a lista nova antes de abrir o formulário, para a nova sessão marcar todos os atuais. */
  private async atualizarPersonagens(): Promise<boolean> {
    try {
      this.personagens.set(await this.carregarPersonagens(this.campanhaId()));
      return true;
    } catch (falha) {
      this.erro.set(errosDoServidor(falha).geral ?? 'Não foi possível carregar os personagens.');
      return false;
    }
  }

  protected async excluir(sessao: SessaoResposta): Promise<void> {
    if (!confirm(`Excluir a sessão de ${dataPorExtenso(sessao.data)}?`)) {
      return;
    }
    this.erro.set(null);
    try {
      await this.dados.excluir(this.campanhaId(), sessao.id);
      this.sessoes.reload();
    } catch (falha) {
      const { porCampo, geral } = errosDoServidor(falha);
      this.erro.set(geral ?? Object.values(porCampo).flat()[0] ?? 'Não foi possível excluir.');
    }
  }
}

/** "A", "A e B", "A, B e C". */
function lista(nomes: string[]): string {
  return nomes.length <= 1 ? nomes.join('') : `${nomes.slice(0, -1).join(', ')} e ${nomes.at(-1)}`;
}
