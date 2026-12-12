import { Component, DestroyRef, computed, inject, input, linkedSignal, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { FonteGuardada, MensagemResposta, RegraDaCasaResposta } from '../api/models';
import { ErroDaConsulta } from '../consulta/consulta-dados';
import { ErrosDoCampo } from '../contas/erros-do-formulario';
import { errosDoServidor, mensagemDoRecurso } from '../contas/mensagem-de-erro';
import { PreparacaoDados, TAMANHO_MAXIMO_DA_MENSAGEM, TITULO_PADRAO, tituloDoPedido } from './preparacao-dados';
import { Propostas } from './propostas';
import { PropostasDados } from './propostas-dados';
import { RespostaDaIa } from './resposta-da-ia';

/** A resposta que está chegando. */
interface EmAndamento {
  texto: string;
  fontes: FonteGuardada[] | null;
  regras: RegraDaCasaResposta[];
  avisos: string[];
}

/**
 * Conversa de preparação (fatia 5): longa e guardada. Cada resposta traz as páginas de
 * origem logo abaixo (ADR 0013). Nada aqui altera a campanha (ADR 0012).
 */
@Component({
  selector: 'app-conversa',
  imports: [Propostas, FormRoot, FormField, ErrosDoCampo, RouterLink, RespostaDaIa],
  template: `
    <a class="voltar" [routerLink]="['/campanhas', campanhaId(), 'preparacao']">← Preparação</a>
    @if (conversa.error()) {
      <p class="erro" role="alert">{{ mensagem(conversa.error()) }}</p>
    } @else if (conversa.hasValue()) {
      <h1>{{ titulo() }}</h1>
      <div class="acoes-da-pagina">
        <button type="button" class="secundario" (click)="renomear()">Renomear</button>
        <button type="button" class="secundario" (click)="excluir()">Excluir conversa</button>
      </div>
      <p class="introducao">
        A IA sugere a partir dos livros e da campanha; nada muda na campanha sem a sua aprovação.
        Confira o que vem dos livros na página de origem.
      </p>

      <ol class="conversa" aria-label="Mensagens">
        @for (mensagem of mensagens(); track mensagem.id; let ultima = $last) {
          <li class="mensagem" [attr.data-papel]="mensagem.papel">
            @if (mensagem.papel === 'Mestre') {
              <p class="texto-do-mestre">{{ mensagem.texto }}</p>
            } @else {
              <app-resposta-da-ia
                [chave]="mensagem.id"
                [texto]="mensagem.texto"
                [fontes]="mensagem.fontes"
                [situacao]="mensagem.situacao"
                [aberta]="ultima && !emAndamento()"
              />
            }
          </li>
        } @empty {
          @if (!emAndamento()) {
            <li class="vazio">
              Peça ideias de história, PNJs, locais ou desafios. A IA usa os livros e o que já está na campanha.
            </li>
          }
        }
        @if (emAndamento(); as atual) {
          <li class="mensagem" data-papel="Assistente" aria-live="polite">
            @for (aviso of atual.avisos; track $index) {
              <p class="aviso" data-tom="atencao">{{ aviso }}</p>
            }
            <app-resposta-da-ia chave="atual" [texto]="atual.texto" [fontes]="atual.fontes ?? []" [concluida]="false" [aberta]="true" />
            @if (!atual.texto) {
              <p class="dica">{{ atual.fontes ? 'A IA está lendo a campanha e os trechos…' : 'Procurando nos livros…' }}</p>
            }
            @if (atual.regras.length > 0) {
              <details class="regras-consideradas">
                <summary>Regras da casa consideradas ({{ atual.regras.length }})</summary>
                <ul class="regras">
                  @for (regra of atual.regras; track regra.id) {
                    <li class="regra">
                      <span class="selo">{{ regra.campanhaId ? 'Campanha' : 'Biblioteca' }}</span>
                      <p class="texto-da-regra">{{ regra.texto }}</p>
                    </li>
                  }
                </ul>
              </details>
            }
          </li>
        }
      </ol>

      <!-- Perto do formulário: numa conversa longa, o topo fica fora da tela. -->
      @if (erro()) {
        <p class="erro" role="alert">{{ erro() }}</p>
      }
      <section class="painel">
        <form [formRoot]="formulario">
          <label>
            <span>Seu pedido <span class="opcional">(até {{ tamanhoMaximo }} caracteres)</span></span>
            <textarea rows="4" [formField]="formulario.texto"></textarea>
            <app-erros-do-campo [campo]="formulario.texto" />
          </label>
          <div class="acoes">
            <button type="submit" class="botao" [disabled]="formulario().submitting()">
              {{ formulario().submitting() ? 'Respondendo…' : 'Enviar' }}
            </button>
            @if (formulario().submitting()) {
              <button type="button" class="botao secundario" (click)="parar()">Parar</button>
            } @else if (temResposta()) {
              <button type="button" class="botao secundario" [disabled]="gerando()" (click)="gerarPropostas()">
                {{ gerando() ? 'Gerando propostas…' : 'Gerar propostas' }}
              </button>
            }
          </div>
          @if (resultadoDasPropostas()) {
            <p class="dica" role="status">{{ resultadoDasPropostas() }}</p>
          }
        </form>
      </section>

      <app-propostas [campanhaId]="campanhaId()" [atualizacao]="atualizacaoDasPropostas()" />
    }
  `,
})
export class Conversa {
  private readonly dados = inject(PreparacaoDados);
  private readonly propostas = inject(PropostasDados);
  private readonly router = inject(Router);

  readonly campanhaId = input.required<string>();
  /** :id da rota (withComponentInputBinding). */
  readonly id = input.required<string>();

  protected readonly tamanhoMaximo = TAMANHO_MAXIMO_DA_MENSAGEM;

  protected readonly conversa = resource({
    params: () => ({ campanhaId: this.campanhaId(), id: this.id() }),
    loader: ({ params }) => this.dados.obter(params.campanhaId, params.id),
  });

  // Cópias locais: as respostas novas entram aqui sem recarregar a conversa inteira.
  protected readonly titulo = linkedSignal(() => (this.conversa.hasValue() ? this.conversa.value().titulo : ''));
  protected readonly mensagens = linkedSignal<MensagemResposta[]>(() =>
    this.conversa.hasValue() ? this.conversa.value().mensagens : [],
  );

  protected readonly emAndamento = signal<EmAndamento | null>(null);
  protected readonly erro = signal<string | null>(null);

  /** Propostas saem das respostas da IA: sem nenhuma, não há o que propor. */
  protected readonly temResposta = computed(() => this.mensagens().some((m) => m.papel === 'Assistente'));
  protected readonly gerando = signal(false);
  protected readonly resultadoDasPropostas = signal<string | null>(null);
  protected readonly atualizacaoDasPropostas = signal(0);

  private readonly modelo = signal({ texto: '' });
  private cancelamento: AbortController | null = null;

  protected readonly formulario = form(
    this.modelo,
    (campo) => {
      required(campo.texto, { message: 'Escreva o pedido.' });
      pattern(campo.texto, /\S/, { message: 'Escreva o pedido.' });
      maxLength(campo.texto, TAMANHO_MAXIMO_DA_MENSAGEM, { message: 'Pedido longo demais.' });
    },
    {
      submission: {
        action: async (formulario) => {
          const texto = formulario().value().texto.trim();
          if (await this.enviar(texto)) {
            this.modelo.set({ texto: '' });
            formulario().reset();
          }
          return undefined;
        },
      },
    },
  );

  constructor() {
    // Sair da tela interrompe a IA; o que já chegou fica guardado como interrompido.
    inject(DestroyRef).onDestroy(() => this.cancelamento?.abort());
  }

  protected mensagem(erro: unknown): string {
    return mensagemDoRecurso(erro, 'Conversa não encontrada.');
  }

  /** Segunda chamada à IA (ADR 0015), sem fluxo: pode levar meio minuto. */
  protected async gerarPropostas(): Promise<void> {
    this.erro.set(null);
    this.resultadoDasPropostas.set(null);
    this.gerando.set(true);
    try {
      const { propostas, descartadas } = await this.propostas.gerar(this.campanhaId(), this.id());
      const ignoradas = descartadas > 0 ? ` ${descartadas === 1 ? '1 sugestão foi ignorada' : `${descartadas} sugestões foram ignoradas`} por repetir um nome ou fugir do formato.` : '';
      this.resultadoDasPropostas.set(
        (propostas.length === 0
          ? 'A IA não encontrou nada novo para propor nesta conversa.'
          : propostas.length === 1
            ? '1 proposta nova, logo abaixo.'
            : `${propostas.length} propostas novas, logo abaixo.`) + ignoradas,
      );
      this.atualizacaoDasPropostas.update((n) => n + 1);
    } catch (falha) {
      this.erro.set(errosDoServidor(falha).geral);
    } finally {
      this.gerando.set(false);
    }
  }

  protected parar(): void {
    this.cancelamento?.abort();
  }

  protected async renomear(): Promise<void> {
    const titulo = prompt('Novo título da conversa:', this.titulo())?.trim();
    if (!titulo || titulo === this.titulo()) {
      return;
    }
    await this.executar(async () => {
      await this.dados.renomear(this.campanhaId(), this.id(), titulo);
      this.titulo.set(titulo);
    });
  }

  protected async excluir(): Promise<void> {
    if (!confirm(`Excluir a conversa "${this.titulo()}" e todas as mensagens dela?`)) {
      return;
    }
    await this.executar(async () => {
      await this.dados.excluir(this.campanhaId(), this.id());
      await this.router.navigate(['/campanhas', this.campanhaId(), 'preparacao']);
    });
  }

  /** Devolve falso quando a API recusou antes do fluxo: o texto digitado fica no formulário. */
  private async enviar(texto: string): Promise<boolean> {
    this.cancelamento?.abort();
    const cancelamento = new AbortController();
    this.cancelamento = cancelamento;
    const primeira = this.mensagens().length === 0;
    this.erro.set(null);
    const atual: EmAndamento = { texto: '', fontes: null, regras: [], avisos: [] };
    this.emAndamento.set(atual);
    let aceita = false;

    try {
      for await (const evento of this.dados.enviar(this.campanhaId(), this.id(), texto, cancelamento.signal)) {
        switch (evento.tipo) {
          case 'mestre':
            aceita = true;
            this.mensagens.update((lista) => [...lista, evento.mensagem]);
            if (primeira && TITULO_PADRAO.test(this.titulo())) {
              void this.nomearPeloPedido(texto);
            }
            break;
          case 'fontes':
            this.emAndamento.update((a) => a && { ...a, fontes: evento.fontes });
            break;
          case 'regras':
            this.emAndamento.update((a) => a && { ...a, regras: evento.regras });
            break;
          case 'avisos':
            this.emAndamento.update((a) => a && { ...a, avisos: evento.avisos });
            break;
          case 'texto':
            this.emAndamento.update((a) => a && { ...a, texto: a.texto + evento.pedaco });
            break;
          case 'fim':
            this.concluir(evento.mensagemId, 'Completa', evento.citadas);
            break;
          case 'erro':
            this.erro.set(evento.mensagem);
            this.concluir(`falha-${Date.now()}`, 'Falhou', []);
            break;
        }
      }
    } catch (falha) {
      if (cancelamento.signal.aborted) {
        this.concluir(`interrompida-${Date.now()}`, 'Interrompida', []);
      } else {
        this.erro.set(
          falha instanceof ErroDaConsulta ? falha.message : 'Não foi possível enviar. O servidor está no ar?',
        );
      }
    } finally {
      this.emAndamento.set(null);
      if (this.cancelamento === cancelamento) {
        this.cancelamento = null;
      }
    }
    return aceita;
  }

  /** Passa a resposta em andamento para a lista, como a API a guardou (sem texto, ela não é guardada). */
  private concluir(id: string, situacao: MensagemResposta['situacao'], citadas: number[]): void {
    const atual = this.emAndamento();
    if (!atual || (situacao !== 'Completa' && atual.texto.length === 0)) {
      return;
    }
    const fontes = (atual.fontes ?? []).map((f) => ({ ...f, citada: citadas.includes(f.numero) }));
    const mensagem: MensagemResposta = {
      id,
      papel: 'Assistente',
      texto: atual.texto,
      situacao,
      criadaEm: new Date().toISOString(),
      fontes,
    };
    this.mensagens.update((lista) => [...lista, mensagem]);
    this.emAndamento.set(null);
  }

  /** O título padrão ("Conversa de 11/12/2026") vira o começo do primeiro pedido. Falhar aqui não importa. */
  private async nomearPeloPedido(texto: string): Promise<void> {
    const titulo = tituloDoPedido(texto);
    try {
      await this.dados.renomear(this.campanhaId(), this.id(), titulo);
      this.titulo.set(titulo);
    } catch {
      // O título padrão continua; o mestre pode renomear.
    }
  }

  private async executar(acao: () => Promise<void>): Promise<void> {
    this.erro.set(null);
    try {
      await acao();
    } catch (falha) {
      const { porCampo, geral } = errosDoServidor(falha);
      this.erro.set(geral ?? Object.values(porCampo).flat()[0] ?? 'Não foi possível salvar.');
    }
  }
}
