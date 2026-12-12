import { Component, inject, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { CampanhaResumo } from '../api/models';
import { ErrosDoCampo, errosDaSubmissao } from '../contas/erros-do-formulario';
import { errosDoServidor } from '../contas/mensagem-de-erro';
import { CampanhasDados, LIMITES_DA_CAMPANHA } from './campanhas-dados';

/** Lista das campanhas do mestre e criação de uma nova (só o nome; o resto, na página dela). */
@Component({
  selector: 'app-campanhas',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink],
  template: `
    <h1>Campanhas</h1>
    <p class="introducao">
      Cada campanha escolhe os livros que consulta e guarda o que você já sabe da história.
      A IA nunca altera o que está aqui.
    </p>

    <section class="painel" aria-labelledby="titulo-nova">
      <h2 id="titulo-nova">Nova campanha</h2>
      <form [formRoot]="formulario">
        <label>
          Nome
          <input type="text" [formField]="formulario.nome" />
          <app-erros-do-campo [campo]="formulario.nome" />
        </label>
        @if (erroDaCriacao()) {
          <p class="erro" role="alert">{{ erroDaCriacao() }}</p>
        }
        <div class="acoes">
          <button type="submit" [disabled]="formulario().submitting()">
            {{ formulario().submitting() ? 'Criando…' : 'Criar' }}
          </button>
        </div>
      </form>
    </section>

    <section aria-labelledby="titulo-campanhas">
      <h2 id="titulo-campanhas">Suas campanhas</h2>
      @if (erroDaLista()) {
        <p class="erro" role="alert">{{ erroDaLista() }}</p>
      }
      <ul class="livros">
        @for (campanha of campanhas(); track campanha.id) {
          <li class="livro">
            <div class="livro-cabeca">
              <h3><a [routerLink]="['/campanhas', campanha.id]">{{ campanha.nome }}</a></h3>
              <span class="selo">{{ rotuloDosLivros(campanha.quantidadeDeLivros) }}</span>
            </div>
            @if (edicaoDa(campanha); as edicao) {
              <p class="detalhes">{{ edicao }}</p>
            }
          </li>
        } @empty {
          @if (carregado()) {
            <li class="vazio">Nenhuma campanha ainda. Crie a primeira acima.</li>
          }
        }
      </ul>
    </section>
  `,
})
export class Campanhas {
  private readonly dados = inject(CampanhasDados);
  private readonly router = inject(Router);

  protected readonly campanhas = signal<CampanhaResumo[]>([]);
  protected readonly carregado = signal(false);
  protected readonly erroDaLista = signal<string | null>(null);
  protected readonly erroDaCriacao = signal<string | null>(null);

  private readonly modelo = signal({ nome: '' });

  protected readonly formulario = form(
    this.modelo,
    (campo) => {
      required(campo.nome, { message: 'Informe o nome.' });
      pattern(campo.nome, /\S/, { message: 'Informe o nome.' });
      maxLength(campo.nome, LIMITES_DA_CAMPANHA.nome, { message: 'Nome longo demais.' });
    },
    {
      submission: {
        action: async (formulario) => {
          this.erroDaCriacao.set(null);
          try {
            const criada = await this.dados.criar({
              nome: formulario().value().nome,
              sistema: '',
              edicao: '',
              ambientacao: '',
              historiaTroncal: '',
              anotacoes: '',
            });
            await this.router.navigate(['/campanhas', criada.id]);
            return undefined;
          } catch (falha) {
            const { erros, geral } = errosDaSubmissao(falha, { nome: formulario.nome });
            this.erroDaCriacao.set(geral);
            return erros;
          }
        },
      },
    },
  );

  constructor() {
    void this.carregar();
  }

  protected edicaoDa(campanha: CampanhaResumo): string {
    return [campanha.sistema, campanha.edicao].filter(Boolean).join(' · ');
  }

  protected rotuloDosLivros(quantidade: number): string {
    return quantidade === 0 ? 'Sem livros' : quantidade === 1 ? '1 livro' : `${quantidade} livros`;
  }

  private async carregar(): Promise<void> {
    try {
      this.campanhas.set(await this.dados.listar());
    } catch (falha) {
      this.erroDaLista.set(errosDoServidor(falha).geral);
    } finally {
      this.carregado.set(true);
    }
  }
}
