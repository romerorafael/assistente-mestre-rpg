import { Component, DestroyRef, computed, effect, inject, input, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { ErrosDoCampo, errosDaSubmissao } from '../contas/erros-do-formulario';
import { errosDoServidor, mensagemDoRecurso } from '../contas/mensagem-de-erro';
import { MesaDados, rodadas } from '../mesa/mesa-dados';
import { Propostas } from '../preparacao/propostas';
import { PropostasDados } from '../preparacao/propostas-dados';
import { LIMITES_DA_SESSAO, SessoesDados, dataPorExtenso } from '../sessoes/sessoes-dados';

/** Um pedido da Mesa e os títulos das opções que o mestre detalhou. */
interface LembreteDaMesa {
  pedido: string;
  detalhadas: string[];
}

/**
 * Encerramento de uma sessão (fatia 7): o mestre escreve o que foi jogado. O resumo é só dele
 * (decisão 1); a Mesa aparece ao lado como lembrete, porque detalhar uma opção não quer dizer
 * que ela foi jogada (decisão 3). Com a sessão encerrada, a IA propõe atualizações da campanha
 * a partir do resumo (ADR 0017), que o mestre aprova, edita ou recusa.
 */
@Component({
  selector: 'app-encerramento',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink, Propostas],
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

      @if (encerrada()) {
        <section class="painel" aria-labelledby="titulo-atualizar">
          <h2 id="titulo-atualizar">Atualizar a campanha</h2>
          <p class="dica-da-secao">
            A IA lê o resumo salvo e propõe o que mudar: elementos que ocorreram, o que mudou neles, quem apareceu e a
            história troncal. Confira o elemento de cada proposta antes de aprovar.
          </p>
          <div class="acoes">
            <button type="button" class="botao secundario" [disabled]="gerando()" (click)="gerarPropostas()">
              {{ gerando() ? 'Gerando propostas… ' + segundos() + ' s' : 'Gerar propostas' }}
            </button>
          </div>
          @if (resultado(); as texto) {
            <p class="dica" role="status">{{ texto }}</p>
          }
          @for (aviso of avisos(); track $index) {
            <p class="aviso" data-tom="atencao">{{ aviso }}</p>
          }
          @if (erroDasPropostas()) {
            <p class="erro" role="alert">{{ erroDasPropostas() }}</p>
          }
        </section>
        <app-propostas [campanhaId]="campanhaId()" [sessaoId]="sessaoId()" [atualizacao]="atualizacaoDasPropostas()" />
      }
    }
  `,
})
export class Encerramento {
  private readonly sessoes = inject(SessoesDados);
  private readonly mesas = inject(MesaDados);
  private readonly propostas = inject(PropostasDados);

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

  protected readonly gerando = signal(false);
  protected readonly segundos = signal(0);
  protected readonly resultado = signal<string | null>(null);
  protected readonly avisos = signal<string[]>([]);
  protected readonly erroDasPropostas = signal<string | null>(null);
  protected readonly atualizacaoDasPropostas = signal(0);
  private relogio: ReturnType<typeof setInterval> | null = null;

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
    inject(DestroyRef).onDestroy(() => this.pararRelogio());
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

  /** Uma chamada sem fluxo: a tela conta os segundos para a espera não parecer travada. */
  protected async gerarPropostas(): Promise<void> {
    this.erroDasPropostas.set(null);
    this.resultado.set(null);
    this.avisos.set([]);
    this.gerando.set(true);
    this.segundos.set(0);
    this.relogio = setInterval(() => this.segundos.update((s) => s + 1), 1000);
    try {
      const { propostas, descartadas, avisos } = await this.propostas.gerarDoEncerramento(this.campanhaId(), this.sessaoId());
      const ignoradas =
        descartadas > 0
          ? ` ${descartadas === 1 ? '1 sugestão foi ignorada' : `${descartadas} sugestões foram ignoradas`} por repetir o que já existe ou fugir do formato.`
          : '';
      this.resultado.set(
        (propostas.length === 0
          ? 'A IA não encontrou nada para propor a partir do resumo.'
          : propostas.length === 1
            ? '1 proposta nova, logo abaixo.'
            : `${propostas.length} propostas novas, logo abaixo.`) + ignoradas,
      );
      this.avisos.set(avisos);
      this.atualizacaoDasPropostas.update((n) => n + 1);
    } catch (falha) {
      this.erroDasPropostas.set(errosDoServidor(falha).geral ?? 'Não foi possível gerar as propostas.');
    } finally {
      this.pararRelogio();
      this.gerando.set(false);
    }
  }

  private pararRelogio(): void {
    if (this.relogio) {
      clearInterval(this.relogio);
      this.relogio = null;
    }
  }

  protected mensagemDoErro(erro: unknown): string {
    return mensagemDoRecurso(erro, 'Sessão não encontrada.');
  }
}
