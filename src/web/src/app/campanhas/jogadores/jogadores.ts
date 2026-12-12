import { Component, inject, input, resource, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { JogadorResposta } from '../../api/models';
import { ErrosDoCampo, errosDaSubmissao } from '../../contas/erros-do-formulario';
import { errosDoServidor } from '../../contas/mensagem-de-erro';
import { JogadoresDados, LIMITES_DO_PERSONAGEM } from '../jogadores-dados';

/**
 * Jogadores da campanha e os personagens de cada um. Do jogador, só o nome ou apelido
 * (mínimo de dados de uma pessoa real). O personagem nasce com o nome e é editado na página dele.
 */
@Component({
  selector: 'app-jogadores',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink],
  template: `
    <section class="painel" aria-labelledby="titulo-jogadores">
      <h2 id="titulo-jogadores">Jogadores e personagens</h2>
      @if (erro()) {
        <p class="erro" role="alert">{{ erro() }}</p>
      }
      @if (jogadores.error()) {
        <p class="erro" role="alert">Não foi possível carregar os jogadores.</p>
      } @else if (jogadores.hasValue()) {
        <ul class="jogadores">
          @for (jogador of jogadores.value(); track jogador.id) {
            <li class="jogador">
              <div class="jogador-cabeca">
                <h3>{{ jogador.nome }}</h3>
                <div class="acoes">
                  <button type="button" class="secundario" (click)="renomear(jogador)">Renomear</button>
                  <button type="button" class="secundario" (click)="excluir(jogador)">Excluir</button>
                </div>
              </div>
              <ul class="personagens">
                @for (personagem of jogador.personagens; track personagem.id) {
                  <li>
                    <a [routerLink]="['/campanhas', campanhaId(), 'personagens', personagem.id]">{{ personagem.nome }}</a>
                  </li>
                } @empty {
                  <li class="vazio">Sem personagem.</li>
                }
              </ul>
            </li>
          } @empty {
            <li class="vazio">Nenhum jogador cadastrado.</li>
          }
        </ul>

        <form class="formulario-curto" [formRoot]="formularioDoJogador">
          <label>
            <span>Novo jogador <span class="opcional">(nome ou apelido)</span></span>
            <input type="text" [formField]="formularioDoJogador.nome" />
            <app-erros-do-campo [campo]="formularioDoJogador.nome" />
          </label>
          <button type="submit" class="secundario" [disabled]="formularioDoJogador().submitting()">Adicionar jogador</button>
        </form>

        @if (jogadores.value().length > 0) {
          <form class="formulario-curto" [formRoot]="formularioDoPersonagem">
            <div class="campos-lado-a-lado">
              <label>
                Jogador
                <select [formField]="formularioDoPersonagem.jogadorId">
                  <option value="" disabled>Escolha</option>
                  @for (jogador of jogadores.value(); track jogador.id) {
                    <option [value]="jogador.id">{{ jogador.nome }}</option>
                  }
                </select>
                <app-erros-do-campo [campo]="formularioDoPersonagem.jogadorId" />
              </label>
              <label>
                Novo personagem
                <input type="text" [formField]="formularioDoPersonagem.nome" />
                <app-erros-do-campo [campo]="formularioDoPersonagem.nome" />
              </label>
            </div>
            <button type="submit" class="secundario" [disabled]="formularioDoPersonagem().submitting()">
              Criar personagem
            </button>
          </form>
        }
      }
    </section>
  `,
})
export class Jogadores {
  private readonly dados = inject(JogadoresDados);
  private readonly router = inject(Router);

  readonly campanhaId = input.required<string>();

  protected readonly jogadores = resource({
    params: () => ({ campanhaId: this.campanhaId() }),
    loader: ({ params }) => this.dados.listar(params.campanhaId),
  });

  protected readonly erro = signal<string | null>(null);

  private readonly novoJogador = signal({ nome: '' });
  private readonly novoPersonagem = signal({ jogadorId: '', nome: '' });

  protected readonly formularioDoJogador = form(
    this.novoJogador,
    (campo) => {
      required(campo.nome, { message: 'Informe o nome ou apelido.' });
      pattern(campo.nome, /\S/, { message: 'Informe o nome ou apelido.' });
      maxLength(campo.nome, LIMITES_DO_PERSONAGEM.nomeDoJogador, { message: 'Nome longo demais.' });
    },
    {
      submission: {
        action: async (formulario) => {
          this.erro.set(null);
          try {
            await this.dados.criarJogador(this.campanhaId(), formulario().value().nome);
            this.novoJogador.set({ nome: '' });
            formulario().reset();
            this.jogadores.reload();
            return undefined;
          } catch (falha) {
            const { erros, geral } = errosDaSubmissao(falha, { nome: formulario.nome });
            this.erro.set(geral);
            return erros;
          }
        },
      },
    },
  );

  protected readonly formularioDoPersonagem = form(
    this.novoPersonagem,
    (campo) => {
      required(campo.jogadorId, { message: 'Escolha o jogador.' });
      required(campo.nome, { message: 'Informe o nome.' });
      pattern(campo.nome, /\S/, { message: 'Informe o nome.' });
      maxLength(campo.nome, LIMITES_DO_PERSONAGEM.nome, { message: 'Nome longo demais.' });
    },
    {
      submission: {
        action: async (formulario) => {
          this.erro.set(null);
          const { jogadorId, nome } = formulario().value();
          try {
            const criado = await this.dados.criarPersonagem(this.campanhaId(), jogadorId, nome);
            await this.router.navigate(['/campanhas', this.campanhaId(), 'personagens', criado.id]);
            return undefined;
          } catch (falha) {
            const { erros, geral } = errosDaSubmissao(falha, {
              jogadorid: formulario.jogadorId,
              nome: formulario.nome,
            });
            this.erro.set(geral);
            return erros;
          }
        },
      },
    },
  );

  protected async renomear(jogador: JogadorResposta): Promise<void> {
    const nome = prompt('Novo nome ou apelido:', jogador.nome)?.trim();
    if (!nome || nome === jogador.nome) {
      return;
    }
    await this.executar(() => this.dados.renomearJogador(this.campanhaId(), jogador.id, nome));
  }

  protected async excluir(jogador: JogadorResposta): Promise<void> {
    const quantos = jogador.personagens.length;
    const aviso =
      quantos === 0 ? '' : ` ${quantos === 1 ? 'O personagem dele também será excluído' : `Os ${quantos} personagens dele também serão excluídos`}, com a ficha.`;
    if (!confirm(`Excluir o jogador "${jogador.nome}"?${aviso}`)) {
      return;
    }
    await this.executar(() => this.dados.excluirJogador(this.campanhaId(), jogador.id));
  }

  private async executar(acao: () => Promise<void>): Promise<void> {
    this.erro.set(null);
    try {
      await acao();
      this.jogadores.reload();
    } catch (falha) {
      const { porCampo, geral } = errosDoServidor(falha);
      this.erro.set(geral ?? Object.values(porCampo).flat()[0] ?? 'Não foi possível salvar.');
    }
  }
}
