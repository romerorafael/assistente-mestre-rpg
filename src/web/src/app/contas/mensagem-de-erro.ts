import { HttpErrorResponse } from '@angular/common/http';

interface ProblemDetails {
  title?: string;
  errors?: Record<string, string[]>;
}

export interface ErrosDoServidor {
  /** Erros de validação por campo, com a chave em minúsculas (Email -> email). */
  porCampo: Record<string, string[]>;
  /** Erro que não pertence a um campo: convite inválido, senha errada, servidor fora. */
  geral: string | null;
}

/**
 * Lê a resposta de erro da API (ProblemDetails, RFC 9457).
 * O cliente gerado pede respostas como texto, então o corpo pode chegar como string.
 */
export function errosDoServidor(erro: unknown): ErrosDoServidor {
  if (!(erro instanceof HttpErrorResponse)) {
    return { porCampo: {}, geral: 'Erro inesperado. Tente de novo.' };
  }
  if (erro.status === 0) {
    return { porCampo: {}, geral: 'Não foi possível falar com o servidor. Ele está ligado?' };
  }

  const problema = lerProblema(erro.error);
  const porCampo = Object.fromEntries(
    Object.entries(problema?.errors ?? {}).map(([campo, mensagens]) => [campo.toLowerCase(), mensagens]),
  );
  if (Object.keys(porCampo).length > 0) {
    return { porCampo, geral: null };
  }
  return { porCampo: {}, geral: problema?.title ?? `Erro ${erro.status}.` };
}

function lerProblema(corpo: unknown): ProblemDetails | null {
  if (typeof corpo === 'string') {
    try {
      return JSON.parse(corpo) as ProblemDetails;
    } catch {
      return null;
    }
  }
  return typeof corpo === 'object' && corpo !== null ? (corpo as ProblemDetails) : null;
}

/**
 * Mensagem para o erro de um resource. Ele embrulha o que não é Error (o HttpErrorResponse
 * não é) e guarda o original em cause.
 */
export function mensagemDoRecurso(erro: unknown, naoEncontrado: string, padrao = 'Não foi possível carregar.'): string {
  const original = erro instanceof Error && erro.cause !== undefined ? erro.cause : erro;
  if (original instanceof HttpErrorResponse && original.status === 404) {
    return naoEncontrado;
  }
  return errosDoServidor(original).geral ?? padrao;
}
