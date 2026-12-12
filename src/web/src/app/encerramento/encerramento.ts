import { Component, computed, effect, inject, input, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { ErrosDoCampo, errosDaSubmissao } from '../contas/erros-do-formulario';
import { mensagemDoRecurso } from '../contas/mensagem-de-erro';
import { MesaDados, rodadas } from '../mesa/mesa-dados';
import { LIMITES_DA_SESSAO, SessoesDados, dataPorExtenso } from '../sessoes/sessoes-dados';

/** Um pedido da Mesa e os títulos das opções que o mestre detalhou. */
interface LembreteDaMesa {
  pedido: string;
  detalhadas: string[];
}

/**
 * Encerramento de uma sessão (fatia 7): o mestre escreve o que foi jogado. O resumo é só dele
 * (decisão 1); a Mesa aparece ao lado como lembrete, porque detalhar uma opção não quer dizer
 * que ela foi jogada (decisão 3). As propostas a partir do resumo chegam na etapa 2.
 */
@Component({
  selector: 'app-encerramento',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink],
  template: `
    <a class="voltar" [routerLink]="['/campanhas', campanhaId()]">← Campanha</a>
    @if (mesa.error() || sessao.error()) {
      <p class="erro" role="alert">{{ mensagemDoErro(mesa.error() ?? sessao.error()) }}</p>
    } @else if (mesa.hasValue() && sessao.hasValue()) {
      @let naMesa = mesa.value().sessao;
      <h1>Encerrar a sessão de {{ dataPorExtenso(naMesa.data) }}</h1>
      <p class="presencas">{{ presenca() }}</p>
      <p class="introducao">
        Conte o que foi jogado, com as suas palavras. É o que vale como fato na campanha; o plano e a Mesa são só lembretes.
      </p>

      @if (naMesa.plano) {
        <details class="plano-na-mesa">
          <summary>Plano da sessão</summary>
          <p class="plano-da-sessao">{{ naMesa.plano }}</p>
        </details>
      }
      @if (lembretes().length > 0) {
        <details class="plano-na-mesa">
          <summary>O que você pediu na Mesa</summary>
          <ul class="lembretes-da-mesa">
            @for (lembrete of lembretes(); track $index) {
              <li>
                <p class="texto-do-mestre">{{ lembrete.pedido }}</p>
                @if (lembrete.detalhadas.length > 0) {
                  <p class="dica">Detalhou: {{ lembrete.detalhadas.join('; ') }}</p>
                }
              </li>
            }
          </ul>
        </details>
      }

      <section class="painel">
        <form [formRoot]="formulario">
          <label>
            <span>Resumo da sessão <span class="opcional">(até {{ tamanhoMaximo }} caracteres)</span></span>
            <textarea rows="10" [formField]="formulario.resumo"></textarea>
            <app-erros-do-campo [campo]="formulario.resumo" />
          </label>
          @if (erro()) {
            <p class="erro" role="alert">{{ erro() }}</p>
          }
          @if (situacao(); as texto) {
            <p class="dica" role="status">{{ texto }}</p>
          }
          <div class="acoes">
            <button type="submit" [disabled]="formulario().submitting()">
              {{ encerrada() ? 'Salvar o resumo' : 'Encerrar a sessão' }}
            </button>
          </div>
          @if (encerrada()) {
            <p class="dica">Para reabrir a sessão, apague o resumo e salve.</p>
          }
        </form>
      </section>
    }
  `,
})
export class Encerramento {
  private readonly sessoes = inject(SessoesDados);
  private readonly mesas = inject(MesaDados);

  readonly campanhaId = input.required<string>();
  /** :sessaoId da rota (withComponentInputBinding). */
  readonly sessaoId = input.required<string>();

  protected readonly tamanhoMaximo = LIMITES_DA_SESSAO.resumo;
  protected readonly dataPorExtenso = dataPorExtenso;

  /** Nomes de quem esteve e de quem faltou, o plano e os passos da Mesa. */
  protected readonly mesa = resource({
    params: () => ({ campanhaId: this.campanhaId(), sessaoId: this.sessaoId() }),
    loader: ({ params }) => this.mesas.obter(params.campanhaId, params.sessaoId),
  });

  /** O resumo e a versão. */
  protected readonly sessao = resource({
    params: () => ({ campanhaId: this.campanhaId(), sessaoId: this.sessaoId() }),
    loader: ({ params }) => this.sessoes.obter(params.campanhaId, params.sessaoId),
  });

  protected readonly encerrada = computed(() => this.sessao.hasValue() && !!this.sessao.value().resumo);

  protected readonly presenca = computed(() => {
    if (!this.mesa.hasValue()) {
      return '';
    }
    const { presentes, ausentes } = this.mesa.value().sessao;
    const partes = [presentes.length === 0 ? 'Ninguém marcado como presente.' : `Estiveram: ${presentes.join(', ')}.`];
    if (ausentes.length > 0) {
      partes.push(`${ausentes.length === 1 ? 'Faltou' : 'Faltaram'}: ${ausentes.join(', ')}.`);
    }
    return partes.join(' ');
  });

  protected readonly lembretes = computed<LembreteDaMesa[]>(() =>
    (this.mesa.hasValue() ? rodadas(this.mesa.value().mensagens) : []).map((rodada) => ({
      pedido: rodada.pedido.texto,
      detalhadas: [...rodada.detalhes.keys()]
        .sort((a, b) => a - b)
        .map((i) => rodada.opcoes?.opcoes?.[i]?.titulo)
        .filter((titulo): titulo is string => !!titulo),
    })),
  );

  protected readonly erro = signal<string | null>(null);
  protected readonly situacao = signal<string | null>(null);

  private readonly modelo = signal({ resumo: '' });

  protected readonly formulario = form(
    this.modelo,
    (campo) => maxLength(campo.resumo, LIMITES_DA_SESSAO.resumo, { message: 'Resumo longo demais.' }),
    {
      submission: {
        action: async (formulario) => {
          this.erro.set(null);
          this.situacao.set(null);
          if (!this.sessao.hasValue()) {
            return undefined;
          }
          try {
            const gravada = await this.sessoes.resumir(
              this.campanhaId(),
              this.sessaoId(),
              formulario().value().resumo,
              this.sessao.value().versao,
            );
            this.sessao.set(gravada);
            this.situacao.set(gravada.resumo ? 'Sessão encerrada.' : 'Sessão reaberta.');
            return undefined;
          } catch (falha) {
            // O texto digitado continua no formulário, inclusive no 409 (outra aba salvou antes).
            const { erros, geral } = errosDaSubmissao(falha, { resumo: formulario.resumo });
            this.erro.set(geral);
            return erros;
          }
        },
      },
    },
  );

  constructor() {
    // Preenche o formulário com o resumo gravado só na primeira leitura: depois de salvar,
    // a sessão muda, mas o texto do formulário já é o que foi gravado.
    let preenchido = false;
    effect(() => {
      if (!preenchido && this.sessao.hasValue()) {
        preenchido = true;
        this.modelo.set({ resumo: this.sessao.value().resumo ?? '' });
      }
    });
  }

  protected mensagemDoErro(erro: unknown): string {
    return mensagemDoRecurso(erro, 'Sessão não encontrada.');
  }
}
