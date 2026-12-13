import { Injectable, inject } from '@angular/core';
import { Api } from '../api/api';
import {
  apiCampanhasCampanhaIdJogadoresGet,
  apiCampanhasCampanhaIdJogadoresJogadorIdDelete,
  apiCampanhasCampanhaIdJogadoresJogadorIdPut,
  apiCampanhasCampanhaIdJogadoresPost,
  apiCampanhasCampanhaIdPersonagensPersonagemIdDelete,
  apiCampanhasCampanhaIdPersonagensPersonagemIdFichaLeituraPost,
  apiCampanhasCampanhaIdPersonagensPersonagemIdGet,
  apiCampanhasCampanhaIdPersonagensPersonagemIdPut,
  apiCampanhasCampanhaIdPersonagensPost,
  apiCsrfGet,
} from '../api/functions';
import { FichaExtraida, JogadorResposta, PersonagemResposta } from '../api/models';

/** Texto do personagem como o formulário edita: vazio em vez de null. */
export interface TextoDoPersonagem {
  jogadorId: string;
  nome: string;
  ficha: string;
  historia: string;
}

/** Mesmos limites da API (Jogador, Personagem e ExtratorDeFicha). */
export const LIMITES_DO_PERSONAGEM = {
  nomeDoJogador: 100,
  nome: 200,
  ficha: 50_000,
  historia: 20_000,
  arquivoDaFichaEmBytes: 5 * 1024 * 1024,
} as const;

export function textoDo(personagem: PersonagemResposta): TextoDoPersonagem {
  return {
    jogadorId: personagem.jogadorId,
    nome: personagem.nome,
    ficha: personagem.ficha ?? '',
    historia: personagem.historia ?? '',
  };
}

/** Acesso aos jogadores e personagens de uma campanha. */
@Injectable({ providedIn: 'root' })
export class JogadoresDados {
  private readonly api = inject(Api);

  listar(campanhaId: string): Promise<JogadorResposta[]> {
    return this.api.invoke(apiCampanhasCampanhaIdJogadoresGet, { campanhaId });
  }

  async criarJogador(campanhaId: string, nome: string): Promise<JogadorResposta> {
    await this.api.invoke(apiCsrfGet); // garante o cookie XSRF-TOKEN antes do POST
    return this.api.invoke(apiCampanhasCampanhaIdJogadoresPost, { campanhaId, body: { nome } });
  }

  async renomearJogador(campanhaId: string, jogadorId: string, nome: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiCampanhasCampanhaIdJogadoresJogadorIdPut, { campanhaId, jogadorId, body: { nome } });
  }

  async excluirJogador(campanhaId: string, jogadorId: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiCampanhasCampanhaIdJogadoresJogadorIdDelete, { campanhaId, jogadorId });
  }

  async criarPersonagem(campanhaId: string, jogadorId: string, nome: string): Promise<PersonagemResposta> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasCampanhaIdPersonagensPost, {
      campanhaId,
      body: { jogadorId, nome, ficha: null, historia: null },
    });
  }

  obterPersonagem(campanhaId: string, personagemId: string): Promise<PersonagemResposta> {
    return this.api.invoke(apiCampanhasCampanhaIdPersonagensPersonagemIdGet, { campanhaId, personagemId });
  }

  /** A versão é a que a tela leu: se outra aba salvou antes, a API responde 409. */
  async alterarPersonagem(
    campanhaId: string,
    personagemId: string,
    texto: TextoDoPersonagem,
    versao: number,
  ): Promise<PersonagemResposta> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasCampanhaIdPersonagensPersonagemIdPut, {
      campanhaId,
      personagemId,
      body: {
        jogadorId: texto.jogadorId,
        nome: texto.nome,
        ficha: texto.ficha || null,
        historia: texto.historia || null,
        versao,
      },
    });
  }

  /**
   * Só lê: a API devolve o texto do DOCX ou PDF para revisão e não grava nada nem guarda o
   * arquivo. A ficha muda quando o mestre salva (regra 10 do domínio).
   */
  async lerFicha(campanhaId: string, personagemId: string, arquivo: File): Promise<FichaExtraida> {
    await this.api.invoke(apiCsrfGet);
    return this.api.invoke(apiCampanhasCampanhaIdPersonagensPersonagemIdFichaLeituraPost, {
      campanhaId,
      personagemId,
      body: { arquivo },
    });
  }

  async excluirPersonagem(campanhaId: string, personagemId: string): Promise<void> {
    await this.api.invoke(apiCsrfGet);
    await this.api.invoke(apiCampanhasCampanhaIdPersonagensPersonagemIdDelete, { campanhaId, personagemId });
  }
}
