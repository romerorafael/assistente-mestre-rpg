import { Component, inject, input, signal } from '@angular/core';
import { FormField, FormRoot, email, form, minLength, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { ErrosDoCampo, errosDaSubmissao } from '../erros-do-formulario';
import { MolduraDeConta } from '../moldura-de-conta';
import { Sessao } from '../sessao';

/** Tamanho mínimo exigido pela API (ContasServicos.cs). */
const TAMANHO_MINIMO_SENHA = 10;

@Component({
  selector: 'app-cadastro',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink, MolduraDeConta],
  template: `
    <app-moldura-de-conta>
      <h1>Criar conta</h1>
      @if (!convite()) {
        <p class="erro" role="alert">
          O cadastro precisa de um link de convite. Peça um ao administrador.
        </p>
      } @else if (concluido()) {
        <p class="confirmacao">Conta criada. Agora é só entrar com o e-mail e a senha.</p>
        <a class="botao" routerLink="/entrar">Entrar</a>
      } @else {
        <form [formRoot]="formulario">
          <label>
            E-mail convidado
            <input type="email" [formField]="formulario.email" autocomplete="username" />
            <app-erros-do-campo [campo]="formulario.email" />
          </label>
          <label>
            Senha (mínimo de {{ tamanhoMinimo }} caracteres; uma frase funciona bem)
            <input type="password" [formField]="formulario.senha" autocomplete="new-password" />
            <app-erros-do-campo [campo]="formulario.senha" />
          </label>
          @if (erro()) {
            <p class="erro" role="alert">{{ erro() }}</p>
          }
          <button type="submit" [disabled]="formulario().submitting()">
            {{ formulario().submitting() ? 'Criando...' : 'Criar conta' }}
          </button>
        </form>
      }
    </app-moldura-de-conta>
  `,
})
export class Cadastro {
  private readonly sessao = inject(Sessao);

  /** Vem da URL (?convite=...), pelo withComponentInputBinding. */
  readonly convite = input<string>();

  protected readonly tamanhoMinimo = TAMANHO_MINIMO_SENHA;
  protected readonly erro = signal<string | null>(null);
  protected readonly concluido = signal(false);

  private readonly dados = signal({ email: '', senha: '' });

  protected readonly formulario = form(
    this.dados,
    (campo) => {
      required(campo.email, { message: 'Informe o e-mail convidado.' });
      email(campo.email, { message: 'E-mail inválido.' });
      required(campo.senha, { message: 'Informe a senha.' });
      minLength(campo.senha, TAMANHO_MINIMO_SENHA, {
        message: `A senha precisa ter pelo menos ${TAMANHO_MINIMO_SENHA} caracteres.`,
      });
    },
    {
      submission: {
        action: async (formulario) => {
          this.erro.set(null);
          try {
            const { email, senha } = formulario().value();
            await this.sessao.cadastrar(email, senha, this.convite()!);
            this.concluido.set(true);
            return undefined;
          } catch (falha) {
            // Ex.: "Já existe uma conta com este e-mail." vai para o campo de e-mail.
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
