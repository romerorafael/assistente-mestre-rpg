import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, input, linkedSignal, resource, signal, untracked } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { ErrosDoCampo, errosDaSubmissao } from '../../contas/erros-do-formulario';
import { errosDoServidor } from '../../contas/mensagem-de-erro';
import { FichaExtraida } from '../../api/models';
import { JogadoresDados, LIMITES_DO_PERSONAGEM, TextoDoPersonagem, textoDo } from '../jogadores-dados';

const TEXTO_VAZIO: TextoDoPersonagem = { jogadorId: '', nome: '', ficha: '', historia: '' };

/** O que a tela diz depois de ler o arquivo: lembra que nada foi salvo ainda. */
export function textoDoAvisoDaLeitura(lida: FichaExtraida): string {
  const quantos = lida.camposDoFormulario;
  const campos =
    quantos > 0
      ? `, com ${quantos} ${quantos === 1 ? 'campo preenchido' : 'campos preenchidos'} do formulário no fim`
      : '';
  const cortado = lida.cortado
    ? ` O texto passou de ${LIMITES_DO_PERSONAGEM.ficha.toLocaleString('pt-BR')} caracteres e foi cortado no fim.`
    : '';
  return (
    `Texto lido do ${lida.formato === 'Docx' ? 'DOCX' : 'PDF'}${campos}. ` +
    `Revise a ficha abaixo e clique em Salvar: até lá, a ficha salva não muda.${cortado}`
  );
}

/**
 * Página de um personagem: a ficha atual em texto livre e a história. Só a ficha atual é
 * mantida (regra 11 do domínio): salvar substitui a anterior.
 */
@Component({
  selector: 'app-personagem',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink],
  template: `
    <a class="voltar" [routerLink]="['/campanhas', campanhaId()]">← Campanha</a>
    @if (personagem.error()) {
      <p class="erro" role="alert">{{ mensagem(personagem.error()) }}</p>
    } @else if (personagem.value(); as atual) {
      <h1>{{ atual.nome }}</h1>
      <p class="introducao">Personagem de {{ atual.jogador }}.</p>

      <section class="painel" aria-labelledby="titulo-ficha">
        <h2 id="titulo-ficha" class="visualmente-oculto">Ficha</h2>
        <form [formRoot]="formulario">
          <div class="campos-lado-a-lado">
            <label>
              Nome
              <input type="text" [formField]="formulario.nome" />
              <app-erros-do-campo [campo]="formulario.nome" />
            </label>
            <label>
              Jogador
              <select [formField]="formulario.jogadorId">
                @for (jogador of jogadores.value() ?? []; track jogador.id) {
                  <option [value]="jogador.id">{{ jogador.nome }}</option>
                }
              </select>
              <app-erros-do-campo [campo]="formulario.jogadorId" />
            </label>
          </div>
          <div class="leitura-da-ficha">
            <label>
              <span>
                Ler a ficha de um arquivo
                <span class="opcional">(DOCX ou PDF, até 5 MB; o arquivo não é guardado)</span>
              </span>
              <input
                #seletorDaFicha
                type="file"
                accept=".docx,.pdf,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
                [disabled]="lendo()"
                (change)="lerArquivo(seletorDaFicha)"
              />
            </label>
            @if (lendo()) {
              <p class="dica" role="status">Lendo o arquivo…</p>
            }
            @if (erroDaLeitura()) {
              <p class="erro" role="alert">{{ erroDaLeitura() }}</p>
            }
            @if (avisoDaLeitura()) {
              <p class="aviso" data-tom="atencao" role="status">{{ avisoDaLeitura() }}</p>
            }
          </div>
          <label>
            <span>Ficha atual <span class="opcional">(texto livre; salvar substitui a anterior)</span></span>
            <textarea class="ficha" rows="16" [formField]="formulario.ficha"></textarea>
            <app-erros-do-campo [campo]="formulario.ficha" />
          </label>
          <label>
            <span>História <span class="opcional">(opcional)</span></span>
            <textarea rows="6" [formField]="formulario.historia"></textarea>
            <app-erros-do-campo [campo]="formulario.historia" />
          </label>
          @if (erroAoSalvar()) {
            <p class="erro" role="alert">{{ erroAoSalvar() }}</p>
          }
          @if (salvo()) {
            <p class="confirmacao" role="status">Personagem salvo.</p>
          }
          <div class="acoes">
            <button type="submit" [disabled]="formulario().submitting()">
              {{ formulario().submitting() ? 'Salvando…' : 'Salvar' }}
            </button>
            <button type="button" class="secundario" (click)="excluir(atual.nome)">Excluir personagem</button>
          </div>
        </form>
      </section>
    }
  `,
})
export class Personagem {
  private readonly dados = inject(JogadoresDados);
  private readonly router = inject(Router);

  /** Da rota /campanhas/:campanhaId/personagens/:id (withComponentInputBinding). */
  readonly campanhaId = input.required<string>();
  readonly id = input.required<string>();

  protected readonly personagem = resource({
    params: () => ({ campanhaId: this.campanhaId(), id: this.id() }),
    loader: ({ params }) => this.dados.obterPersonagem(params.campanhaId, params.id),
  });

  /** Para trocar o personagem de jogador. */
  protected readonly jogadores = resource({
    params: () => ({ campanhaId: this.campanhaId() }),
    loader: ({ params }) => this.dados.listar(params.campanhaId),
  });

  protected readonly erroAoSalvar = signal<string | null>(null);
  protected readonly salvo = signal(false);

  protected readonly lendo = signal(false);
  protected readonly erroDaLeitura = signal<string | null>(null);
  protected readonly avisoDaLeitura = signal<string | null>(null);

  /** Ler value() de um resource em erro lança exceção. */
  private readonly atual = computed(() => (this.personagem.hasValue() ? this.personagem.value() : undefined));

  /** Chave num computed: só uma versão nova recarrega o formulário (ver Campanha). */
  private readonly versaoSalva = computed(() => {
    const atual = this.atual();
    return atual ? `${atual.id}:${atual.versao}` : null;
  });

  private readonly texto = linkedSignal<string | null, TextoDoPersonagem>({
    source: this.versaoSalva,
    computation: () => {
      const atual = untracked(this.atual);
      return atual ? textoDo(atual) : { ...TEXTO_VAZIO };
    },
  });

  protected readonly formulario = form(
    this.texto,
    (campo) => {
      required(campo.nome, { message: 'Informe o nome.' });
      pattern(campo.nome, /\S/, { message: 'Informe o nome.' });
      maxLength(campo.nome, LIMITES_DO_PERSONAGEM.nome, { message: 'Nome longo demais.' });
      required(campo.jogadorId, { message: 'Escolha o jogador.' });
      maxLength(campo.ficha, LIMITES_DO_PERSONAGEM.ficha, { message: 'Texto longo demais.' });
      maxLength(campo.historia, LIMITES_DO_PERSONAGEM.historia, { message: 'Texto longo demais.' });
    },
    {
      submission: {
        action: async (formulario) => {
          const atual = this.atual();
          if (!atual) {
            return undefined;
          }
          this.erroAoSalvar.set(null);
          this.salvo.set(false);
          try {
            this.personagem.set(
              await this.dados.alterarPersonagem(this.campanhaId(), atual.id, formulario().value(), atual.versao),
            );
            this.salvo.set(true);
            this.avisoDaLeitura.set(null);
            return undefined;
          } catch (falha) {
            const { erros, geral } = errosDaSubmissao(falha, {
              nome: formulario.nome,
              jogadorid: formulario.jogadorId,
              ficha: formulario.ficha,
              historia: formulario.historia,
            });
            this.erroAoSalvar.set(geral);
            return erros;
          }
        },
      },
    },
  );

  /**
   * Põe o texto do arquivo no campo da ficha para o mestre revisar. Nada é salvo aqui:
   * a ficha só muda pelo botão Salvar, com a versão lida (decisão 4 da fatia 8).
   */
  protected async lerArquivo(seletor: HTMLInputElement): Promise<void> {
    const arquivo = seletor.files?.[0];
    seletor.value = ''; // permite escolher o mesmo arquivo de novo
    if (!arquivo) {
      return;
    }
    this.erroDaLeitura.set(null);
    this.avisoDaLeitura.set(null);
    this.salvo.set(false);
    if (arquivo.size === 0 || arquivo.size > LIMITES_DO_PERSONAGEM.arquivoDaFichaEmBytes) {
      this.erroDaLeitura.set('O arquivo precisa ter entre 1 byte e 5 MB.');
      return;
    }

    this.lendo.set(true);
    try {
      const lida = await this.dados.lerFicha(this.campanhaId(), this.id(), arquivo);
      // Regra 10: um envio novo substitui a ficha, com aviso.
      const atual = this.texto().ficha.trim();
      const pergunta = 'Trocar o texto da ficha pelo do arquivo? Nada é salvo até você clicar em Salvar.';
      if (atual && atual !== lida.texto && !confirm(pergunta)) {
        return;
      }
      this.texto.update((texto) => ({ ...texto, ficha: lida.texto }));
      this.avisoDaLeitura.set(textoDoAvisoDaLeitura(lida));
    } catch (falha) {
      const erros = errosDoServidor(falha);
      this.erroDaLeitura.set(
        erros.porCampo['arquivo']?.[0] ?? erros.geral ?? 'Não foi possível ler o arquivo.',
      );
    } finally {
      this.lendo.set(false);
    }
  }

  protected async excluir(nome: string): Promise<void> {
    if (!confirm(`Excluir o personagem "${nome}"? A ficha será apagada.`)) {
      return;
    }
    try {
      await this.dados.excluirPersonagem(this.campanhaId(), this.id());
      await this.router.navigate(['/campanhas', this.campanhaId()]);
    } catch (falha) {
      this.erroAoSalvar.set(errosDoServidor(falha).geral);
    }
  }

  protected mensagem(erro: unknown): string {
    // O resource embrulha o que não é Error (o HttpErrorResponse não é) e guarda o original em cause.
    const original = erro instanceof Error && erro.cause !== undefined ? erro.cause : erro;
    if (original instanceof HttpErrorResponse && original.status === 404) {
      return 'Personagem não encontrado.';
    }
    return errosDoServidor(original).geral ?? 'Não foi possível carregar.';
  }
}
