import { Component, input } from '@angular/core';
import { FieldTree, ValidationError } from '@angular/forms/signals';
import { errosDoServidor } from './mensagem-de-erro';

export interface ResultadoDaSubmissao {
  /** Erros presos a campos: somem quando o usuário edita o campo. */
  erros: ValidationError.WithOptionalFieldTree[];
  /** O resto vai para fora do formulário, para não impedir uma nova tentativa. */
  geral: string | null;
}

/**
 * Converte o erro da API em erros dos campos do Signal Form. Erros gerais (senha errada,
 * servidor fora) não entram no formulário: se entrassem, ele ficaria inválido e o
 * submit() recusaria tentar de novo até o usuário editar algo.
 */
export function errosDaSubmissao(
  erro: unknown,
  campos: Record<string, FieldTree<string>>,
): ResultadoDaSubmissao {
  const { porCampo, geral } = errosDoServidor(erro);
  const erros: ValidationError.WithOptionalFieldTree[] = [];
  const semCampo = geral ? [geral] : [];

  for (const [nome, mensagens] of Object.entries(porCampo)) {
    const campo = campos[nome];
    if (campo) {
      erros.push(...mensagens.map((message) => ({ kind: 'server', fieldTree: campo, message })));
    } else {
      semCampo.push(...mensagens);
    }
  }

  return { erros, geral: semCampo.length > 0 ? semCampo.join(' ') : null };
}

/** Mostra os erros de um campo depois que ele foi tocado (ou o formulário enviado). */
@Component({
  selector: 'app-erros-do-campo',
  template: `
    @if (campo()().touched()) {
      @for (erro of campo()().errors(); track $index) {
        <span class="erro">{{ erro.message }}</span>
      }
    }
  `,
})
export class ErrosDoCampo {
  /** Texto ou caixa de marcar: o componente só lê se foi tocado e os erros. */
  readonly campo = input.required<FieldTree<string> | FieldTree<boolean>>();
}
