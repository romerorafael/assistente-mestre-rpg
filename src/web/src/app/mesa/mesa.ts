import { Component, DestroyRef, computed, inject, input, linkedSignal, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { MensagemDaMesa } from '../api/models';
import { ErroDaConsulta } from '../consulta/consulta-dados';
import { ErrosDoCampo } from '../contas/erros-do-formulario';
import { errosDoServidor, mensagemDoRecurso } from '../contas/mensagem-de-erro';
import { dataPorExtenso } from '../sessoes/sessoes-dados';
import { MesaDados, TAMANHO_MAXIMO_DO_PEDIDO, rodadas } from './mesa-dados';

type Aquecimento = 'parado' | 'carregando' | 'pronto' | 'falhou';

/** O detalhe que está chegando. */
interface DetalheEmAndamento {
  opcoesId: string;
  indice: number;
  texto: string;
}

/**
 * Mesa de uma sessão (fatia 6, ADR 0016): durante o jogo, o mestre descreve o que aconteceu e
 * recebe 2 ou 3 opções curtas; escolher uma traz o detalhe. Sem livros e sem alterar a campanha.
 */
@Component({
  selector: 'app-mesa',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink],
  template: `
    <a class="voltar" [routerLink]="['/campanhas', campanhaId()]">← Campanha</a>
    @if (mesa.error()) {
      <p class="erro" role="alert">{{ mensagemDoErro(mesa.error()) }}</p>
    } @else if (mesa.hasValue()) {
      @let sessao = mesa.value().sessao;
      <h1>Mesa de {{ dataPorExtenso(sessao.data) }}</h1>
      <p class="presencas">{{ presenca() }}</p>
      @if (sessao.plano) {
        <details class="plano-na-mesa">
          <summary>Plano da sessão</summary>
          <p class="plano-da-sessao">{{ sessao.plano }}</p>
        </details>
      }
      <p class="introducao">
        Opções rápidas a partir do plano da sessão e da campanha, sem consultar os livros. Nada muda na campanha.
        Dúvida de regra? <a [routerLink]="['/consulta']" [queryParams]="{ campanha: campanhaId() }">Consulte nos livros</a>.
      </p>

      <div class="acoes-da-pagina">
        <button type="button" class="secundario" [disabled]="aquecimento() === 'carregando'" (click)="aquecer()">
          {{ aquecimento() === 'carregando' ? 'Carregando a IA…' : 'Abrir a mesa' }}
        </button>
        @switch (aquecimento()) {
          @case ('pronto') {
            <span class="dica" role="status">IA carregada. Pode pedir.</span>
          }
          @case ('parado') {
            <span class="dica">Carrega a IA antes do primeiro pedido, para ele não demorar.</span>
          }
        }
      </div>

      <ol class="mesa" aria-label="Pedidos da mesa">
        @for (rodada of rodadas(); track rodada.pedido.id) {
          <li class="rodada">
            <p class="texto-do-mestre">{{ rodada.pedido.texto }}</p>
            @if (rodada.opcoes?.opcoes; as opcoes) {
              <ul class="opcoes">
                @for (opcao of opcoes; track $index; let i = $index) {
                  @let detalhe = rodada.detalhes.get(i);
                  @let chegando = detalheDe(rodada.opcoes!.id, i);
                  <li class="opcao" [class.escolhida]="detalhe || chegando">
                    <button
                      type="button"
                      class="escolher-opcao"
                      [disabled]="ocupada()"
                      [attr.aria-label]="'Detalhar: ' + opcao.titulo"
                      (click)="detalhar(rodada.opcoes!.id, i)"
                    >
                      <strong>{{ opcao.titulo }}</strong>
                      <span>{{ opcao.resumo }}</span>
                    </button>
                    @if (chegando) {
                      <div class="detalhe" aria-live="polite">
                        <p class="texto-da-resposta">{{ chegando.texto }}</p>
                        @if (!chegando.texto) {
                          <p class="dica">Detalhando…</p>
                        }
                      </div>
                    } @else if (detalhe) {
                      <div class="detalhe">
                        <p class="texto-da-resposta">{{ detalhe.texto }}</p>
                        @if (detalhe.situacao !== 'Completa') {
                          <p class="dica">{{ detalhe.situacao === 'Interrompida' ? 'Detalhe interrompido.' : 'A IA parou no meio.' }}</p>
                        }
                      </div>
                    }
                  </li>
                }
              </ul>
            }
          </li>
        } @empty {
          @if (!pedindo()) {
            <li class="vazio">
              Conte o que o grupo fez de diferente do plano, ou o que você precisa agora: um PNJ, um desafio, uma saída.
            </li>
          }
        }
        @if (pedindo(); as pedido) {
          <li class="rodada" aria-live="polite">
            <p class="texto-do-mestre">{{ pedido }}</p>
            <p class="dica">Pensando nas opções… {{ segundos() }} s</p>
          </li>
        }
      </ol>

      @for (aviso of avisos(); track $index) {
        <p class="aviso" data-tom="atencao">{{ aviso }}</p>
      }
      <!-- Perto do formulário: na mesa, o topo da página fica fora da tela. -->
      @if (erro()) {
        <p class="erro" role="alert">{{ erro() }}</p>
      }
      <section class="painel">
        <form [formRoot]="formulario">
          <label>
            <span>O que aconteceu? <span class="opcional">(até {{ tamanhoMaximo }} caracteres)</span></span>
            <textarea rows="3" [formField]="formulario.texto"></textarea>
            <app-erros-do-campo [campo]="formulario.texto" />
          </label>
          <div class="acoes">
            <button type="submit" class="botao" [disabled]="ocupada()">
              {{ pedindo() ? 'Pensando…' : 'Pedir opções' }}
            </button>
            @if (detalhando()) {
              <button type="button" class="botao secundario" (click)="parar()">Parar</button>
            }
          </div>
        </form>
      </section>
    }
  `,
})
export class Mesa {
  private readonly dados = inject(MesaDados);

  readonly campanhaId = input.required<string>();
  /** :sessaoId da rota (withComponentInputBinding). */
  readonly sessaoId = input.required<string>();

  protected readonly tamanhoMaximo = TAMANHO_MAXIMO_DO_PEDIDO;
  protected readonly dataPorExtenso = dataPorExtenso;

  protected readonly mesa = resource({
    params: () => ({ campanhaId: this.campanhaId(), sessaoId: this.sessaoId() }),
    loader: ({ params }) => this.dados.obter(params.campanhaId, params.sessaoId),
  });

  /** Cópia local: pedidos e detalhes novos entram aqui sem recarregar a Mesa inteira. */
  private readonly mensagens = linkedSignal<MensagemDaMesa[]>(() => (this.mesa.hasValue() ? this.mesa.value().mensagens : []));
  protected readonly rodadas = computed(() => rodadas(this.mensagens()));

  protected readonly presenca = computed(() => {
    if (!this.mesa.hasValue()) {
      return '';
    }
    const { presentes, ausentes } = this.mesa.value().sessao;
    const partes = [presentes.length === 0 ? 'Ninguém marcado como presente.' : `Na mesa: ${presentes.join(', ')}.`];
    if (ausentes.length > 0) {
      partes.push(`${ausentes.length === 1 ? 'Falta' : 'Faltam'}: ${ausentes.join(', ')}.`);
    }
    return partes.join(' ');
  });

  protected readonly aquecimento = signal<Aquecimento>('parado');
  /** O texto do pedido enquanto a IA pensa nas opções. */
  protected readonly pedindo = signal<string | null>(null);
  protected readonly detalhando = signal<DetalheEmAndamento | null>(null);
  protected readonly ocupada = computed(() => this.pedindo() !== null || this.detalhando() !== null);
  protected readonly segundos = signal(0);
  protected readonly avisos = signal<string[]>([]);
  protected readonly erro = signal<string | null>(null);

  private readonly modelo = signal({ texto: '' });
  private cancelamento: AbortController | null = null;
  private relogio: ReturnType<typeof setInterval> | null = null;

  protected readonly formulario = form(
    this.modelo,
    (campo) => {
      required(campo.texto, { message: 'Escreva o pedido.' });
      pattern(campo.texto, /\S/, { message: 'Escreva o pedido.' });
      maxLength(campo.texto, TAMANHO_MAXIMO_DO_PEDIDO, { message: 'Pedido longo demais.' });
    },
    {
      submission: {
        action: async (formulario) => {
          if (this.ocupada()) {
            return undefined;
          }
          const texto = formulario().value().texto.trim();
          if (await this.pedir(texto)) {
            this.modelo.set({ texto: '' });
            formulario().reset();
          }
          return undefined;
        },
      },
    },
  );

  constructor() {
    // Sair da tela interrompe o detalhe; o que já chegou fica guardado como interrompido.
    inject(DestroyRef).onDestroy(() => {
      this.cancelamento?.abort();
      this.pararRelogio();
    });
  }

  protected mensagemDoErro(erro: unknown): string {
    return mensagemDoRecurso(erro, 'Sessão não encontrada.');
  }

  protected detalheDe(opcoesId: string, indice: number): DetalheEmAndamento | null {
    const atual = this.detalhando();
    return atual && atual.opcoesId === opcoesId && atual.indice === indice ? atual : null;
  }

  protected async aquecer(): Promise<void> {
    this.erro.set(null);
    this.aquecimento.set('carregando');
    try {
      await this.dados.aquecer(this.campanhaId(), this.sessaoId());
      this.aquecimento.set('pronto');
    } catch (falha) {
      this.aquecimento.set('falhou');
      this.erro.set(errosDoServidor(falha).geral ?? 'Não foi possível carregar a IA.');
    }
  }

  protected parar(): void {
    this.cancelamento?.abort();
  }

  protected async detalhar(opcoesId: string, indice: number): Promise<void> {
    if (this.ocupada()) {
      return;
    }
    const cancelamento = new AbortController();
    this.cancelamento = cancelamento;
    this.erro.set(null);
    this.detalhando.set({ opcoesId, indice, texto: '' });
    try {
      for await (const evento of this.dados.detalhar(this.campanhaId(), this.sessaoId(), opcoesId, indice, cancelamento.signal)) {
        switch (evento.tipo) {
          case 'avisos':
            this.avisos.set(evento.avisos);
            break;
          case 'texto':
            this.detalhando.update((d) => d && { ...d, texto: d.texto + evento.pedaco });
            break;
          case 'fim':
            this.concluirDetalhe(evento.mensagemId, 'Completa');
            break;
          case 'erro':
            this.erro.set(evento.mensagem);
            this.concluirDetalhe(`falha-${Date.now()}`, 'Falhou');
            break;
        }
      }
    } catch (falha) {
      if (cancelamento.signal.aborted) {
        this.concluirDetalhe(`interrompido-${Date.now()}`, 'Interrompida');
      } else {
        this.erro.set(falha instanceof ErroDaConsulta ? falha.message : 'Não foi possível detalhar. O servidor está no ar?');
      }
    } finally {
      this.detalhando.set(null);
      if (this.cancelamento === cancelamento) {
        this.cancelamento = null;
      }
    }
  }

  /** Devolve falso quando a API recusou: o texto digitado fica no formulário. */
  private async pedir(texto: string): Promise<boolean> {
    this.erro.set(null);
    this.pedindo.set(texto);
    this.iniciarRelogio();
    try {
      const geradas = await this.dados.pedir(this.campanhaId(), this.sessaoId(), texto);
      this.mensagens.update((lista) => [...lista, geradas.pedido, geradas.opcoes]);
      this.avisos.set(geradas.avisos);
      // Pedir já carregou a IA: o botão de abrir a mesa não é mais preciso.
      this.aquecimento.set('pronto');
      return true;
    } catch (falha) {
      this.erro.set(errosDoServidor(falha).geral ?? 'Não foi possível pedir as opções.');
      return false;
    } finally {
      this.pedindo.set(null);
      this.pararRelogio();
    }
  }

  /** Passa o detalhe em andamento para a lista, como a API o guardou (sem texto, ele não é guardado). */
  private concluirDetalhe(id: string, situacao: MensagemDaMesa['situacao']): void {
    const atual = this.detalhando();
    if (!atual || (situacao !== 'Completa' && atual.texto.length === 0)) {
      return;
    }
    const mensagem: MensagemDaMesa = {
      id,
      papel: 'Assistente',
      texto: atual.texto,
      situacao,
      criadaEm: new Date().toISOString(),
      opcoes: null,
      detalheDe: atual.opcoesId,
      opcaoDetalhada: atual.indice,
    };
    this.mensagens.update((lista) => [...lista, mensagem]);
    this.detalhando.set(null);
  }

  /** Os segundos de espera aparecem na tela: na mesa, saber que a IA está trabalhando acalma. */
  private iniciarRelogio(): void {
    this.pararRelogio();
    this.segundos.set(0);
    this.relogio = setInterval(() => this.segundos.update((s) => s + 1), 1000);
  }

  private pararRelogio(): void {
    if (this.relogio !== null) {
      clearInterval(this.relogio);
      this.relogio = null;
    }
  }
}
