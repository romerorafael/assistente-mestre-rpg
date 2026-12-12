import { Component, inject, signal } from '@angular/core';
import { FormField, FormRoot, form, required } from '@angular/forms/signals';
import { Router } from '@angular/router';
import { ErrosDoCampo, errosDaSubmissao } from '../erros-do-formulario';
import { Sessao } from '../sessao';

/**
 * Dados da conta e exclusão. Pede a senha de novo: uma sessão esquecida aberta não basta
 * para apagar tudo. A caixa de confirmação deixa claro que não há como desfazer.
 */
@Component({
  selector: 'app-conta',
  imports: [FormRoot, FormField, ErrosDoCampo],
  template: `
    <h1>Conta</h1>
    <p class="introducao">Você entrou como {{ sessao.usuario()?.email }}.</p>

    <section class="painel perigo" aria-labelledby="titulo-exclusao">
      <h2 id="titulo-exclusao">Excluir a conta</h2>
      <p>Apaga de vez, sem como desfazer:</p>
      <ul>
        <li>os livros, o texto extraído e os arquivos PDF guardados neste computador;</li>
        <li>as campanhas, com jogadores, personagens e fichas;</li>
        <li>as regras da casa.</li>
      </ul>

      <form [formRoot]="formulario">
        <label>
          Senha
          <input type="password" [formField]="formulario.senha" autocomplete="current-password" />
          <app-erros-do-campo [campo]="formulario.senha" />
        </label>
        <label class="escolha">
          <input type="checkbox" [formField]="formulario.entendi" />
          <span>Entendo que tudo será apagado e que não dá para desfazer.</span>
        </label>
        <app-erros-do-campo [campo]="formulario.entendi" />
        @if (erro()) {
          <p class="erro" role="alert">{{ erro() }}</p>
        }
        <button type="submit" class="perigo" [disabled]="formulario().submitting()">
          {{ formulario().submitting() ? 'Excluindo...' : 'Excluir a conta' }}
        </button>
      </form>
    </section>
  `,
})
export class Conta {
  protected readonly sessao = inject(Sessao);
  private readonly router = inject(Router);

  protected readonly erro = signal<string | null>(null);

  private readonly dados = signal({ senha: '', entendi: false });

  protected readonly formulario = form(
    this.dados,
    (campo) => {
      required(campo.senha, { message: 'Digite sua senha para confirmar.' });
      // Num checkbox, "required" exige que esteja marcado.
      required(campo.entendi, { message: 'Marque para confirmar.' });
    },
    {
      submission: {
        action: async (formulario) => {
          this.erro.set(null);
          try {
            await this.sessao.excluirConta(formulario().value().senha);
            await this.router.navigate(['/entrar'], { queryParams: { excluida: 1 } });
            return undefined;
          } catch (falha) {
            const { erros, geral } = errosDaSubmissao(falha, { senha: formulario.senha });
            this.erro.set(geral);
            return erros;
          }
        },
      },
    },
  );
}
