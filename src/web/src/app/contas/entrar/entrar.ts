import { Component, inject, input, signal } from '@angular/core';
import { FormField, FormRoot, email, form, required } from '@angular/forms/signals';
import { Router } from '@angular/router';
import { ErrosDoCampo, errosDaSubmissao } from '../erros-do-formulario';
import { MolduraDeConta } from '../moldura-de-conta';
import { Sessao } from '../sessao';

@Component({
  selector: 'app-entrar',
  imports: [FormRoot, FormField, ErrosDoCampo, MolduraDeConta],
  template: `
    <app-moldura-de-conta>
      <h1>Entrar</h1>
      @if (excluida()) {
        <p class="aviso aviso-de-entrada" role="status">Sua conta foi excluída, com os livros, os arquivos e as campanhas.</p>
      }
      <form [formRoot]="formulario">
        <label>
          E-mail
          <input type="email" [formField]="formulario.email" autocomplete="username" />
          <app-erros-do-campo [campo]="formulario.email" />
        </label>
        <label>
          Senha
          <input type="password" [formField]="formulario.senha" autocomplete="current-password" />
          <app-erros-do-campo [campo]="formulario.senha" />
        </label>
        @if (erro()) {
          <p class="erro" role="alert">{{ erro() }}</p>
        }
        <button type="submit" [disabled]="formulario().submitting()">
          {{ formulario().submitting() ? 'Entrando...' : 'Entrar' }}
        </button>
      </form>
      <p class="dica">Não tem conta? O cadastro é feito por convite.</p>
    </app-moldura-de-conta>
  `,
})
export class Entrar {
  private readonly sessao = inject(Sessao);
  private readonly router = inject(Router);

  /** Vem de ?excluida=1, depois de excluir a conta. */
  readonly excluida = input<string>();

  /** Erro que não pertence a um campo (senha errada, servidor fora). */
  protected readonly erro = signal<string | null>(null);

  /** O modelo é um signal comum; o form() deriva dele o estado e a validação de cada campo. */
  private readonly dados = signal({ email: '', senha: '' });

  protected readonly formulario = form(
    this.dados,
    (campo) => {
      required(campo.email, { message: 'Informe o e-mail.' });
      email(campo.email, { message: 'E-mail inválido.' });
      required(campo.senha, { message: 'Informe a senha.' });
    },
    {
      // Chamado pelo FormRoot no submit, só se o formulário estiver válido.
      submission: {
        action: async (formulario) => {
          this.erro.set(null);
          try {
            const { email, senha } = formulario().value();
            await this.sessao.entrar(email, senha);
            await this.router.navigateByUrl('/');
            return undefined;
          } catch (falha) {
            const { erros, geral } = errosDaSubmissao(falha, {
              email: formulario.email,
              senha: formulario.senha,
            });
            this.erro.set(geral);
            return erros;
          }
        },
      },
    },
  );
}
