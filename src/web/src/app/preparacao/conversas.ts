import { DatePipe } from '@angular/common';
import { Component, inject, input, resource, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { CampanhasDados } from '../campanhas/campanhas-dados';
import { errosDoServidor, mensagemDoRecurso } from '../contas/mensagem-de-erro';
import { PreparacaoDados } from './preparacao-dados';

/** Conversas de preparação de uma campanha, das mais recentes para as mais antigas. */
@Component({
  selector: 'app-conversas',
  imports: [RouterLink, DatePipe],
  template: `
    <a class="voltar" [routerLink]="['/campanhas', campanhaId()]">← {{ campanha.value()?.nome ?? 'Campanha' }}</a>
    <h1>Preparação</h1>
    <div class="acoes-da-pagina">
      <button type="button" class="botao" [disabled]="criando()" (click)="novaConversa()">Nova conversa</button>
    </div>
    <p class="introducao">
      Converse com a IA para criar a história, PNJs, locais e desafios da campanha. As conversas ficam
      guardadas; nada muda na campanha sem a sua aprovação.
    </p>
    @if (erro()) {
      <p class="erro" role="alert">{{ erro() }}</p>
    }

    <section class="painel" aria-labelledby="titulo-conversas">
      <h2 id="titulo-conversas">Conversas</h2>
      @if (conversas.error()) {
        <p class="erro" role="alert">{{ mensagem(conversas.error()) }}</p>
      } @else if (conversas.hasValue()) {
        <ul class="lista-de-conversas">
          @for (conversa of conversas.value(); track conversa.id) {
            <li>
              <a [routerLink]="['/campanhas', campanhaId(), 'preparacao', conversa.id]">{{ conversa.titulo }}</a>
              <span class="detalhe-da-conversa">
                {{ conversa.mensagens }} {{ conversa.mensagens === 1 ? 'mensagem' : 'mensagens' }} ·
                {{ conversa.atualizadaEm | date: 'dd/MM/yyyy HH:mm' }}
              </span>
            </li>
          } @empty {
            <li class="vazio">Nenhuma conversa ainda.</li>
          }
        </ul>
      }
    </section>
  `,
})
export class Conversas {
  private readonly dados = inject(PreparacaoDados);
  private readonly campanhasDados = inject(CampanhasDados);
  private readonly router = inject(Router);

  readonly campanhaId = input.required<string>();

  protected readonly campanha = resource({
    params: () => ({ id: this.campanhaId() }),
    loader: ({ params }) => this.campanhasDados.obter(params.id),
  });

  protected readonly conversas = resource({
    params: () => ({ campanhaId: this.campanhaId() }),
    loader: ({ params }) => this.dados.listar(params.campanhaId),
  });

  protected readonly criando = signal(false);
  protected readonly erro = signal<string | null>(null);

  protected mensagem(erro: unknown): string {
    return mensagemDoRecurso(erro, 'Campanha não encontrada.');
  }

  protected async novaConversa(): Promise<void> {
    this.criando.set(true);
    this.erro.set(null);
    try {
      const criada = await this.dados.criar(this.campanhaId());
      await this.router.navigate(['/campanhas', this.campanhaId(), 'preparacao', criada.id]);
    } catch (falha) {
      const { geral } = errosDoServidor(falha);
      this.erro.set(geral ?? 'Não foi possível criar a conversa.');
    } finally {
      this.criando.set(false);
    }
  }
}
