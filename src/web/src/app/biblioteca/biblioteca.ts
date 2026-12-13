import { Component, DestroyRef, ElementRef, InjectionToken, inject, signal, viewChild } from '@angular/core';
import { FormField, FormRoot, form, maxLength, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { CampanhaQueUsaOLivro, LivroResposta } from '../api/models';
import { ErrosDoCampo, errosDaSubmissao } from '../contas/erros-do-formulario';
import { errosDoServidor } from '../contas/mensagem-de-erro';
import { RegrasDaCasa } from '../regras-da-casa/regras-da-casa';
import { BibliotecaDados, DadosDoEnvio } from './biblioteca-dados';
import { descreverSituacao, formatarTamanho } from './situacao';

/** Mesmo limite da API (BibliotecaOpcoes.TamanhoMaximoBytes): avisa antes de enviar. */
export const TAMANHO_MAXIMO_MB = 200;

/** Enquanto houver livro na fila, sendo lido ou em preparo para a consulta, a lista é consultada de novo (em ms). */
export const INTERVALO_DE_ATUALIZACAO = new InjectionToken<number>('INTERVALO_DE_ATUALIZACAO', {
  factory: () => 2000,
});

export const IDIOMAS = [
  { codigo: 'pt-BR', nome: 'Português (Brasil)' },
  { codigo: 'pt-PT', nome: 'Português (Portugal)' },
  { codigo: 'en', nome: 'Inglês' },
  { codigo: 'es', nome: 'Espanhol' },
  { codigo: 'fr', nome: 'Francês' },
  { codigo: 'de', nome: 'Alemão' },
  { codigo: 'it', nome: 'Italiano' },
] as const;

const ENVIO_VAZIO: DadosDoEnvio = { titulo: '', sistema: '', edicao: '', idioma: 'pt-BR' };

@Component({
  selector: 'app-biblioteca',
  imports: [FormRoot, FormField, ErrosDoCampo, RouterLink, RegrasDaCasa],
  template: `
    <h1>Biblioteca</h1>
    <p class="introducao">
      Envie os PDFs dos seus livros. O texto de cada página é extraído aqui no notebook e
      só você tem acesso a ele.
    </p>

    <section class="painel" aria-labelledby="titulo-envio">
      <h2 id="titulo-envio">Enviar livro</h2>
      <!-- O (submit) confere o arquivo mesmo quando o título inválido impede a action. -->
      <form [formRoot]="formulario" (submit)="conferirArquivo()">
        <label>
          Arquivo PDF (até {{ tamanhoMaximoMb }} MB)
          <input #seletor type="file" accept="application/pdf,.pdf" (change)="escolherArquivo(seletor)" />
          @if (erroDoArquivo()) {
            <span class="erro">{{ erroDoArquivo() }}</span>
          }
        </label>
        <label>
          Título
          <input type="text" [formField]="formulario.titulo" />
          <app-erros-do-campo [campo]="formulario.titulo" />
        </label>
        <div class="campos-lado-a-lado">
          <label>
            <span>Sistema <span class="opcional">(opcional)</span></span>
            <input type="text" [formField]="formulario.sistema" />
            <app-erros-do-campo [campo]="formulario.sistema" />
          </label>
          <label>
            <span>Edição <span class="opcional">(opcional)</span></span>
            <input type="text" [formField]="formulario.edicao" />
            <app-erros-do-campo [campo]="formulario.edicao" />
          </label>
          <label>
            Idioma
            <select [formField]="formulario.idioma">
              @for (idioma of idiomas; track idioma.codigo) {
                <option [value]="idioma.codigo">{{ idioma.nome }}</option>
              }
            </select>
          </label>
        </div>
        @if (erroDoEnvio()) {
          <p class="erro" role="alert">{{ erroDoEnvio() }}</p>
        }
        <button type="submit" [disabled]="formulario().submitting()">
          {{ formulario().submitting() ? 'Enviando…' : 'Enviar' }}
        </button>
      </form>
    </section>

    <section aria-labelledby="titulo-livros">
      <h2 id="titulo-livros">Seus livros</h2>
      @if (erroDaLista()) {
        <p class="erro" role="alert">{{ erroDaLista() }}</p>
      }
      <ul class="livros">
        @for (livro of livros(); track livro.id) {
          @let situacao = descrever(livro);
          <li class="livro">
            <div class="livro-cabeca">
              <h3>{{ livro.titulo }}</h3>
              <span class="selo" [attr.data-tom]="situacao.tom">{{ situacao.rotulo }}</span>
            </div>
            <p class="detalhes">{{ detalhes(livro) }}</p>
            @if (situacao.aviso) {
              <p class="aviso" [attr.data-tom]="situacao.tom">{{ situacao.aviso }}</p>
            }
            @if (situacao.consulta) {
              <p class="aviso" [attr.data-tom]="situacao.consulta.tom">{{ situacao.consulta.texto }}</p>
            }
            <div class="acoes">
              @if (livro.situacao === 'Concluido') {
                <a class="botao" [routerLink]="['/livros', livro.id]">Ler</a>
              }
              @if (situacao.oferecerOcr) {
                <button type="button" class="secundario" (click)="lerPorOcr(livro)">
                  Ler por OCR
                </button>
              }
              <button type="button" class="secundario" (click)="excluir(livro)">Excluir</button>
            </div>
          </li>
        } @empty {
          @if (carregado()) {
            <li class="vazio">Sua biblioteca está vazia. Envie o primeiro PDF acima.</li>
          }
        }
      </ul>
    </section>

    <app-regras-da-casa />
  `,
})
export class Biblioteca {
  private readonly dados = inject(BibliotecaDados);
  private readonly intervalo = inject(INTERVALO_DE_ATUALIZACAO);

  protected readonly tamanhoMaximoMb = TAMANHO_MAXIMO_MB;
  protected readonly idiomas = IDIOMAS;
  protected readonly descrever = descreverSituacao;

  protected readonly livros = signal<LivroResposta[]>([]);
  protected readonly carregado = signal(false);
  protected readonly erroDaLista = signal<string | null>(null);
  protected readonly erroDoArquivo = signal<string | null>(null);
  protected readonly erroDoEnvio = signal<string | null>(null);

  private readonly arquivo = signal<File | null>(null);
  private readonly seletor = viewChild.required<ElementRef<HTMLInputElement>>('seletor');
  private readonly envio = signal<DadosDoEnvio>({ ...ENVIO_VAZIO });
  private proximaAtualizacao: ReturnType<typeof setTimeout> | undefined;
  private destruido = false;

  protected readonly formulario = form(
    this.envio,
    (campo) => {
      required(campo.titulo, { message: 'Informe o título.' });
      maxLength(campo.titulo, 200, { message: 'Título longo demais.' });
      maxLength(campo.sistema, 100, { message: 'Texto longo demais.' });
      maxLength(campo.edicao, 50, { message: 'Texto longo demais.' });
      required(campo.idioma, { message: 'Escolha o idioma.' });
    },
    {
      submission: {
        action: async (formulario) => {
          this.erroDoEnvio.set(null);
          const arquivo = this.arquivo();
          const problema = validarArquivo(arquivo);
          if (problema) {
            this.erroDoArquivo.set(problema);
            return undefined;
          }
          try {
            await this.dados.enviar(arquivo!, formulario().value());
            this.limparEnvio();
            await this.carregar();
            return undefined;
          } catch (falha) {
            // Erros do arquivo (não é PDF, grande demais) e o limite de livros vêm como gerais.
            const { erros, geral } = errosDaSubmissao(falha, {
              titulo: formulario.titulo,
              sistema: formulario.sistema,
              edicao: formulario.edicao,
              idioma: formulario.idioma,
            });
            this.erroDoEnvio.set(geral);
            return erros;
          }
        },
      },
    },
  );

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destruido = true;
      clearTimeout(this.proximaAtualizacao);
    });
    void this.carregar();
  }

  protected escolherArquivo(seletor: HTMLInputElement): void {
    const arquivo = seletor.files?.[0] ?? null;
    this.arquivo.set(arquivo);
    this.erroDoArquivo.set(arquivo ? validarArquivo(arquivo) : null);
    // Sugere o título pelo nome do arquivo, sem sobrescrever o que já foi digitado.
    if (arquivo && !this.envio().titulo.trim()) {
      this.envio.update((atual) => ({ ...atual, titulo: arquivo.name.replace(/\.pdf$/i, '') }));
    }
  }

  protected conferirArquivo(): void {
    this.erroDoArquivo.set(validarArquivo(this.arquivo()));
  }

  protected async lerPorOcr(livro: LivroResposta): Promise<void> {
    this.erroDaLista.set(null);
    try {
      const naFila = await this.dados.lerPorOcr(livro.id);
      this.livros.update((livros) => livros.map((l) => (l.id === livro.id ? naFila : l)));
      void this.carregar(); // volta a acompanhar o processamento
    } catch (falha) {
      this.erroDaLista.set(errosDoServidor(falha).geral);
    }
  }

  protected async excluir(livro: LivroResposta): Promise<void> {
    this.erroDaLista.set(null);
    let campanhas: CampanhaQueUsaOLivro[];
    try {
      campanhas = await this.dados.campanhasQueUsam(livro.id);
    } catch (falha) {
      this.erroDaLista.set(errosDoServidor(falha).geral);
      return;
    }
    if (!confirm(`Excluir "${livro.titulo}"? O texto extraído e o arquivo serão apagados.${avisoDasCampanhas(campanhas)}`)) {
      return;
    }
    try {
      await this.dados.excluir(livro.id);
      this.livros.update((livros) => livros.filter((l) => l.id !== livro.id));
    } catch (falha) {
      this.erroDaLista.set(errosDoServidor(falha).geral);
    }
  }

  protected detalhes(livro: LivroResposta): string {
    const idioma = IDIOMAS.find((i) => i.codigo === livro.idioma)?.nome ?? livro.idioma;
    return [livro.sistema, livro.edicao, idioma, livro.nomeArquivo, formatarTamanho(livro.tamanhoBytes)]
      .filter(Boolean)
      .join(' · ');
  }

  private async carregar(): Promise<void> {
    clearTimeout(this.proximaAtualizacao);
    try {
      const livros = await this.dados.listar();
      this.livros.set(livros);
      this.erroDaLista.set(null);
      if (livros.some((l) => descreverSituacao(l).emAndamento) && !this.destruido) {
        this.proximaAtualizacao = setTimeout(() => void this.carregar(), this.intervalo);
      }
    } catch (falha) {
      this.erroDaLista.set(errosDoServidor(falha).geral);
    } finally {
      this.carregado.set(true);
    }
  }

  private limparEnvio(): void {
    this.envio.set({ ...ENVIO_VAZIO });
    this.formulario().reset();
    this.arquivo.set(null);
    this.seletor().nativeElement.value = '';
  }
}

/** Mesmas regras da API, conferidas antes de enviar 200 MB à toa. */
export function validarArquivo(arquivo: File | null): string | null {
  if (!arquivo) {
    return 'Escolha um arquivo PDF.';
  }
  if (!/\.pdf$/i.test(arquivo.name) && arquivo.type !== 'application/pdf') {
    return 'O arquivo precisa ser um PDF.';
  }
  if (arquivo.size > TAMANHO_MAXIMO_MB * 1024 * 1024) {
    return `O arquivo passa de ${TAMANHO_MAXIMO_MB} MB.`;
  }
  return null;
}

/** Texto acrescentado à confirmação quando o livro está em campanhas (decisão 8 da fatia 4). */
export function avisoDasCampanhas(campanhas: CampanhaQueUsaOLivro[]): string {
  if (campanhas.length === 0) {
    return '';
  }
  const nomes = campanhas.map((c) => `"${c.nome}"`).join(', ');
  const [onde, consultas] =
    campanhas.length === 1
      ? ['da campanha', 'A consulta dela deixa']
      : [`das ${campanhas.length} campanhas`, 'As consultas delas deixam'];
  return `\n\nEle está em uso e será tirado ${onde}: ${nomes}. ${consultas} de usá-lo.`;
}
