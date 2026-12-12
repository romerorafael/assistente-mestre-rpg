import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import {
  apiContasCadastroPost,
  apiContasEuGet,
  apiContasExclusaoPost,
  apiContasLoginPost,
  apiContasLogoutPost,
  apiCsrfGet,
} from '../api/functions';
import { UsuarioResposta } from '../api/models';

/**
 * Estado da sessão. O login vive num cookie HttpOnly que o JavaScript não lê:
 * a única forma de saber quem está logado é perguntar à API (/api/contas/eu).
 */
@Injectable({ providedIn: 'root' })
export class Sessao {
  private readonly api = inject(Api);

  /** undefined: ainda não consultado; null: ninguém logado. */
  private readonly estado = signal<UsuarioResposta | null | undefined>(undefined);

  readonly usuario = this.estado.asReadonly();
  readonly logado = computed(() => !!this.estado());

  /** Consulta a API só na primeira vez; as guardas de rota chamam a cada navegação. */
  async garantirCarregada(): Promise<UsuarioResposta | null> {
    const atual = this.estado();
    return atual === undefined ? this.recarregar() : atual;
  }

  async entrar(email: string, senha: string): Promise<void> {
    await this.prepararToken();
    await this.api.invoke(apiContasLoginPost, { body: { email, senha } });
    // O token CSRF é ligado ao usuário: o GET de /eu traz um token novo, já do usuário logado.
    await this.recarregar();
  }

  async cadastrar(email: string, senha: string, convite: string): Promise<void> {
    await this.prepararToken();
    await this.api.invoke(apiContasCadastroPost, { body: { email, senha, convite } });
  }

  async sair(): Promise<void> {
    await this.api.invoke(apiContasLogoutPost);
    // Também renova o token, agora para "anônimo".
    await this.recarregar();
  }

  /** Exclui a conta e tudo dela. A API encerra a sessão; aqui o estado passa a "ninguém logado". */
  async excluirConta(senha: string): Promise<void> {
    await this.prepararToken();
    await this.api.invoke(apiContasExclusaoPost, { body: { senha } });
    await this.recarregar();
  }

  private async recarregar(): Promise<UsuarioResposta | null> {
    try {
      const usuario = await this.api.invoke(apiContasEuGet);
      this.estado.set(usuario);
      return usuario;
    } catch (erro) {
      if (erro instanceof HttpErrorResponse && erro.status === 401) {
        this.estado.set(null);
        return null;
      }
      throw erro;
    }
  }

  /** Garante que o cookie XSRF-TOKEN exista antes de um POST. */
  private async prepararToken(): Promise<void> {
    await this.api.invoke(apiCsrfGet);
  }
}
