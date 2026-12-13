import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, input, linkedSignal, resource, signal, untracked } from '@angular/core';
import { FormField, FormRoot, form, maxLength, pattern, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { AlertaDeEdicao, CampanhaResposta, LivroResposta, PropostaResposta } from '../../api/models';
import { BibliotecaDados } from '../../biblioteca/biblioteca-dados';
import { ErrosDoCampo, errosDaSubmissao } from '../../contas/erros-do-formulario';
import { errosDoServidor } from '../../contas/mensagem-de-erro';
import { CampanhasDados, LIMITES_DA_CAMPANHA, TextoDaCampanha, textoDa } from '../campanhas-dados';
import { RegrasDaCasa } from '../../regras-da-casa/regras-da-casa';
import { Jogadores } from '../jogadores/jogadores';
import { Elementos } from '../elementos/elementos';
import { Propostas } from '../../preparacao/propostas';
import { alteraElemento, criaElemento } from '../../preparacao/propostas-dados';
import { Sessoes } from '../../sessoes/sessoes';

const TEXTO_VAZIO: TextoDaCampanha = {
  nome: '',
  sistema: '',
  edicao: '',
  ambientacao: '',
  historiaTroncal: '',
  anotacoes: '',
};

/** Página de uma campanha: o texto do mestre e os livros que ela consulta. */
@Component({
  selector: 'app-campanha',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink, Jogadores, Sessoes, Elementos, Propostas, RegrasDaCasa],
  template: `
    <a class="voltar" routerLink="/campanhas">← Campanhas</a>
    @if (campanha.error()) {
      <p class="erro" role="alert">{{ mensagem(campanha.error()) }}</p>
    } @else if (campanha.value(); as atual) {
      <h1>{{ atual.nome }}</h1>
      <div class="acoes-da-pagina">
        <a class="botao" [routerLink]="['/campanhas', atual.id, 'preparacao']">Preparar com a IA</a>
        <a class="botao secundario" routerLink="/consulta" [queryParams]="{ campanha: atual.id }">Consultar nesta campanha</a>
        <button type="button" class="secundario" (click)="excluir(atual)">Excluir campanha</button>
      </div>
      @if (erroDaExclusao()) {
        <p class="erro" role="alert">{{ erroDaExclusao() }}</p>
      }

      <section class="painel" aria-labelledby="titulo-dados">
        <h2 id="titulo-dados">Dados</h2>
        <form [formRoot]="formulario">
          <label>
            Nome
            <input type="text" [formField]="formulario.nome" />
            <app-erros-do-campo [campo]="formulario.nome" />
          </label>
          <div class="campos-lado-a-lado">
            <label>
              <span>Sistema <span class="opcional">(opcional)</span></span>
              <input type="text" list="sistemas-dos-livros" [formField]="formulario.sistema" />
              <app-erros-do-campo [campo]="formulario.sistema" />
            </label>
            <label>
              <span>Edição <span class="opcional">(opcional)</span></span>
              <input type="text" list="edicoes-dos-livros" [formField]="formulario.edicao" />
              <app-erros-do-campo [campo]="formulario.edicao" />
            </label>
          </div>
          <!-- Sugestões a partir dos livros da biblioteca; o mestre pode escrever outra coisa. -->
          <datalist id="sistemas-dos-livros">
            @for (valor of sugestoes().sistemas; track valor) {
              <option [value]="valor"></option>
            }
          </datalist>
          <datalist id="edicoes-dos-livros">
            @for (valor of sugestoes().edicoes; track valor) {
              <option [value]="valor"></option>
            }
          </datalist>
          <label>
            <span>Ambientação <span class="opcional">(onde e quando)</span></span>
            <textarea rows="3" [formField]="formulario.ambientacao"></textarea>
            <app-erros-do-campo [campo]="formulario.ambientacao" />
          </label>
          <label>
            <span>História troncal <span class="opcional">(a linha principal)</span></span>
            <textarea rows="6" [formField]="formulario.historiaTroncal"></textarea>
            <app-erros-do-campo [campo]="formulario.historiaTroncal" />
          </label>
          <label>
            <span>Anotações <span class="opcional">(só você edita; a IA apenas lê)</span></span>
            <textarea rows="8" [formField]="formulario.anotacoes"></textarea>
            <app-erros-do-campo [campo]="formulario.anotacoes" />
          </label>
          @if (erroDosDados()) {
            <p class="erro" role="alert">{{ erroDosDados() }}</p>
          }
          @if (dadosSalvos()) {
            <p class="confirmacao" role="status">Dados salvos.</p>
          }
          <div class="acoes">
            <button type="submit" [disabled]="formulario().submitting()">
              {{ formulario().submitting() ? 'Salvando…' : 'Salvar dados' }}
            </button>
          </div>
        </form>
      </section>

      <section class="painel" aria-labelledby="titulo-livros">
        <h2 id="titulo-livros">Livros da campanha</h2>
        <p class="dica-da-secao">A consulta desta campanha procura só nos livros marcados.</p>
        @for (alerta of atual.alertas; track alerta.campo) {
          <p class="aviso" data-tom="atencao">{{ descreverAlerta(alerta) }}</p>
        }
        @if (biblioteca.error()) {
          <p class="erro" role="alert">Não foi possível carregar a biblioteca.</p>
        } @else if (biblioteca.value(); as livros) {
          <fieldset class="escolhas">
            <legend class="visualmente-oculto">Livros da biblioteca</legend>
            @for (livro of livros; track livro.id) {
              <label class="escolha">
                <input type="checkbox" [checked]="escolhidos().has(livro.id)" (change)="alternar(livro.id)" />
                <span>
                  {{ livro.titulo }}
                  @if (detalhesDoLivro(livro); as detalhes) {
                    <span class="opcional">· {{ detalhes }}</span>
                  }
                  @if (!livro.prontoParaConsulta) {
                    <span class="opcional">· ainda em preparo</span>
                  }
                </span>
              </label>
            } @empty {
              <p class="vazio">Sua biblioteca está vazia. <a routerLink="/">Envie um livro</a> primeiro.</p>
            }
          </fieldset>
          @if (erroDosLivros()) {
            <p class="erro" role="alert">{{ erroDosLivros() }}</p>
          }
          @if (livrosSalvos()) {
            <p class="confirmacao" role="status">Livros salvos.</p>
          }
          <div class="acoes">
            <button type="button" [disabled]="salvandoLivros() || !livrosMudaram()" (click)="salvarLivros(atual)">
              {{ salvandoLivros() ? 'Salvando…' : 'Salvar livros' }}
            </button>
          </div>
        }
      </section>

      <app-jogadores [campanhaId]="atual.id" />
      <app-sessoes [campanhaId]="atual.id" />
      <app-elementos [campanhaId]="atual.id" [atualizacao]="elementosAtualizados()" />
      <app-propostas [campanhaId]="atual.id" (aprovada)="aoAprovar($event)" />
      @if (avisoDaProposta()) {
        <p class="aviso" data-tom="atencao" role="status">{{ avisoDaProposta() }}</p>
      }
      <app-regras-da-casa [campanhaId]="atual.id" />
    }
  `,
})
export class Campanha {
  private readonly dados = inject(CampanhasDados);
  private readonly livros = inject(BibliotecaDados);
  private readonly router = inject(Router);

  /** Da rota /campanhas/:id (withComponentInputBinding). */
  readonly id = input.required<string>();

  protected readonly campanha = resource({
    params: () => ({ id: this.id() }),
    loader: ({ params }) => this.dados.obter(params.id),
  });

  protected readonly biblioteca = resource({
    loader: () => this.livros.listar(),
  });

  /** A campanha carregada ou salva. Ler value() de um resource em erro lança exceção. */
  private readonly atual = computed(() => (this.campanha.hasValue() ? this.campanha.value() : undefined));

  private readonly livrosSalvosDaCampanha = computed(() => this.atual()?.livros.map((l) => l.id) ?? []);

  /*
   * Chaves em computed próprios: a função "source" de um linkedSignal roda dentro dele, então
   * qualquer objeto novo da campanha o recalcularia. O computed compara o valor, e uma
   * string igual não propaga a mudança.
   */
  private readonly versaoSalva = computed(() => {
    const atual = this.atual();
    return atual ? `${atual.id}:${atual.versao}` : null;
  });

  private readonly listaSalva = computed(() => this.livrosSalvosDaCampanha().join(','));

  protected readonly erroDosDados = signal<string | null>(null);
  protected readonly dadosSalvos = signal(false);
  protected readonly erroDosLivros = signal<string | null>(null);
  protected readonly livrosSalvos = signal(false);
  protected readonly salvandoLivros = signal(false);
  protected readonly erroDaExclusao = signal<string | null>(null);

  /**
   * Segue a versão salva da campanha. Salvar os livros não muda a versão, então não apaga
   * o texto que ainda está sendo editado. Num 409 nada é recarregado, e o texto digitado
   * continua na tela para o mestre copiar.
   */
  private readonly texto = linkedSignal<string | null, TextoDaCampanha>({
    source: this.versaoSalva,
    computation: () => {
      const atual = untracked(this.atual);
      return atual ? textoDa(atual) : { ...TEXTO_VAZIO };
    },
  });

  /** Segue a lista salva de livros: salvar os dados não desfaz as marcações ainda não salvas. */
  protected readonly escolhidos = linkedSignal<string, Set<string>>({
    source: this.listaSalva,
    computation: () => new Set(untracked(this.livrosSalvosDaCampanha)),
  });

  protected readonly livrosMudaram = computed(() => {
    const salvos = this.livrosSalvosDaCampanha();
    const escolhidos = this.escolhidos();
    return salvos.length !== escolhidos.size || salvos.some((id) => !escolhidos.has(id));
  });

  protected readonly sugestoes = computed(() => {
    const livros = this.biblioteca.hasValue() ? this.biblioteca.value() : [];
    const distintos = (valores: (string | null)[]) => [...new Set(valores.filter((v): v is string => !!v))].sort();
    return { sistemas: distintos(livros.map((l) => l.sistema)), edicoes: distintos(livros.map((l) => l.edicao)) };
  });

  protected readonly formulario = form(
    this.texto,
    (campo) => {
      required(campo.nome, { message: 'Informe o nome.' });
      pattern(campo.nome, /\S/, { message: 'Informe o nome.' });
      maxLength(campo.nome, LIMITES_DA_CAMPANHA.nome, { message: 'Nome longo demais.' });
      maxLength(campo.sistema, LIMITES_DA_CAMPANHA.sistema, { message: 'Texto longo demais.' });
      maxLength(campo.edicao, LIMITES_DA_CAMPANHA.edicao, { message: 'Texto longo demais.' });
      maxLength(campo.ambientacao, LIMITES_DA_CAMPANHA.ambientacao, { message: 'Texto longo demais.' });
      maxLength(campo.historiaTroncal, LIMITES_DA_CAMPANHA.historiaTroncal, { message: 'Texto longo demais.' });
      maxLength(campo.anotacoes, LIMITES_DA_CAMPANHA.anotacoes, { message: 'Texto longo demais.' });
    },
    {
      submission: {
        action: async (formulario) => {
          const atual = this.atual();
          if (!atual) {
            return undefined;
          }
          this.erroDosDados.set(null);
          this.dadosSalvos.set(false);
          try {
            this.campanha.set(await this.dados.alterar(atual.id, formulario().value(), atual.versao));
            this.dadosSalvos.set(true);
            return undefined;
          } catch (falha) {
            // Chaves em minúsculas, como errosDoServidor devolve (HistoriaTroncal -> historiatroncal).
            const { erros, geral } = errosDaSubmissao(falha, {
              nome: formulario.nome,
              sistema: formulario.sistema,
              edicao: formulario.edicao,
              ambientacao: formulario.ambientacao,
              historiatroncal: formulario.historiaTroncal,
              anotacoes: formulario.anotacoes,
            });
            this.erroDosDados.set(geral);
            return erros;
          }
        },
      },
    },
  );

  /** Muda quando uma proposta aprovada cria um elemento: a seção de elementos recarrega. */
  protected readonly elementosAtualizados = signal(0);
  protected readonly avisoDaProposta = signal<string | null>(null);

  /**
   * Um acréscimo aprovado muda a ambientação ou a história troncal. Com o formulário limpo, a
   * campanha recarrega; com alterações não salvas, recarregar apagaria o que o mestre digitou.
   */
  protected aoAprovar(proposta: PropostaResposta): void {
    this.avisoDaProposta.set(null);
    if (criaElemento(proposta.tipo) || alteraElemento(proposta.tipo)) {
      this.elementosAtualizados.update((n) => n + 1);
    } else if (this.formulario().dirty()) {
      this.avisoDaProposta.set(
        'O acréscimo foi salvo na campanha, mas os dados acima têm alterações não salvas. Copie o que digitou e recarregue a página antes de salvar.',
      );
    } else {
      this.campanha.reload();
    }
  }

  protected alternar(livroId: string): void {
    this.livrosSalvos.set(false);
    this.escolhidos.update((atuais) => {
      const novos = new Set(atuais);
      if (!novos.delete(livroId)) {
        novos.add(livroId);
      }
      return novos;
    });
  }

  protected async salvarLivros(atual: CampanhaResposta): Promise<void> {
    this.salvandoLivros.set(true);
    this.erroDosLivros.set(null);
    try {
      this.campanha.set(await this.dados.definirLivros(atual.id, [...this.escolhidos()]));
      this.livrosSalvos.set(true);
    } catch (falha) {
      const { porCampo, geral } = errosDoServidor(falha);
      this.erroDosLivros.set(geral ?? Object.values(porCampo).flat()[0] ?? 'Não foi possível salvar.');
    } finally {
      this.salvandoLivros.set(false);
    }
  }

  protected async excluir(atual: CampanhaResposta): Promise<void> {
    if (!confirm(`Excluir a campanha "${atual.nome}"? O texto dela será apagado. Os livros continuam na biblioteca.`)) {
      return;
    }
    try {
      await this.dados.excluir(atual.id);
      await this.router.navigateByUrl('/campanhas');
    } catch (falha) {
      this.erroDaExclusao.set(errosDoServidor(falha).geral);
    }
  }

  protected descreverAlerta(alerta: AlertaDeEdicao): string {
    const campo = alerta.campo === 'Sistema' ? 'sistemas' : 'edições';
    return `Atenção: a campanha mistura ${campo} diferentes (${alerta.valores.join(', ')}). As regras podem divergir entre eles.`;
  }

  protected detalhesDoLivro(livro: LivroResposta): string {
    return [livro.sistema, livro.edicao].filter(Boolean).join(' · ');
  }

  protected mensagem(erro: unknown): string {
    // O resource embrulha o que não é Error (o HttpErrorResponse não é) e guarda o original em cause.
    const original = erro instanceof Error && erro.cause !== undefined ? erro.cause : erro;
    if (original instanceof HttpErrorResponse && original.status === 404) {
      return 'Campanha não encontrada.';
    }
    return errosDoServidor(original).geral ?? 'Não foi possível carregar.';
  }
}
