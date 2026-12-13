import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LivroResposta } from '../api/models';
import { Biblioteca, INTERVALO_DE_ATUALIZACAO, avisoDasCampanhas } from './biblioteca';
import { BibliotecaDados } from './biblioteca-dados';
import { livroDeTeste } from './livro-de-teste';
import { RegrasDaCasaDados } from '../regras-da-casa/regras-da-casa-dados';
import { respostaDeRegras } from '../regras-da-casa/regras-de-teste';

describe('Biblioteca', () => {
  let dados: {
    listar: ReturnType<typeof vi.fn>;
    enviar: ReturnType<typeof vi.fn>;
    excluir: ReturnType<typeof vi.fn>;
    lerPorOcr: ReturnType<typeof vi.fn>;
    campanhasQueUsam: ReturnType<typeof vi.fn>;
  };

  /** "depois": o que a lista devolve da segunda consulta em diante. */
  async function renderizar(livros: LivroResposta[] = [], depois?: LivroResposta[]) {
    dados = {
      listar: depois ? vi.fn().mockResolvedValueOnce(livros).mockResolvedValue(depois) : vi.fn().mockResolvedValue(livros),
      enviar: vi.fn().mockResolvedValue(livroDeTeste({ situacao: 'Pendente' })),
      excluir: vi.fn().mockResolvedValue(undefined),
      lerPorOcr: vi.fn().mockResolvedValue(livroDeTeste({ id: 'b', situacao: 'Pendente' })),
      campanhasQueUsam: vi.fn().mockResolvedValue([]),
    };
    TestBed.configureTestingModule({
      imports: [Biblioteca],
      providers: [
        provideRouter([]),
        { provide: BibliotecaDados, useValue: dados },
        { provide: INTERVALO_DE_ATUALIZACAO, useValue: 10 },
        { provide: RegrasDaCasaDados, useValue: { listar: vi.fn().mockResolvedValue(respostaDeRegras()) } },
      ],
    });
    const fixture = TestBed.createComponent(Biblioteca);
    await fixture.whenStable();
    return fixture;
  }

  function escolherArquivo(elemento: HTMLElement, arquivo: File) {
    const input = elemento.querySelector<HTMLInputElement>('input[type=file]')!;
    Object.defineProperty(input, 'files', { value: [arquivo], configurable: true });
    input.dispatchEvent(new Event('change'));
  }

  async function enviar(fixture: Awaited<ReturnType<typeof renderizar>>) {
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
    return fixture.nativeElement.textContent as string;
  }

  const pdf = () => new File(['%PDF-1.7'], 'Livro Básico.pdf', { type: 'application/pdf' });

  it('lista os livros com a situação, o aviso de escaneado e o link de leitura só quando pronto', async () => {
    const fixture = await renderizar([
      livroDeTeste({ id: 'a', titulo: 'Pronto', totalPaginas: 3 }),
      livroDeTeste({ id: 'b', titulo: 'Escaneado', totalPaginas: 4, paginasSemTexto: 4, pareceEscaneado: true }),
      livroDeTeste({ id: 'c', titulo: 'Quebrado', situacao: 'Falhou', erro: 'O PDF não tem páginas.' }),
    ]);
    const texto: string = fixture.nativeElement.textContent;
    const links = [...fixture.nativeElement.querySelectorAll('a.botao')].map((a: HTMLAnchorElement) =>
      a.getAttribute('href'),
    );

    expect(texto).toContain('3 páginas');
    expect(texto).toContain('Parece escaneado: 4 de 4 páginas');
    expect(texto).toContain('O PDF não tem páginas.');
    expect(texto).toContain('Sistema aberto · Português (Brasil) · regras.pdf · 2 MB');
    expect(links).toEqual(['/livros/a', '/livros/b']);
  });

  it('biblioteca vazia convida a enviar o primeiro PDF', async () => {
    const fixture = await renderizar([]);

    expect(fixture.nativeElement.textContent).toContain('Sua biblioteca está vazia.');
  });

  it('não envia sem arquivo nem com arquivo que não é PDF', async () => {
    const fixture = await renderizar();

    const semArquivo = await enviar(fixture);
    escolherArquivo(fixture.nativeElement, new File(['x'], 'foto.png', { type: 'image/png' }));
    await fixture.whenStable();
    const naoPdf = fixture.nativeElement.textContent as string;

    expect(dados.enviar).not.toHaveBeenCalled();
    expect(semArquivo).toContain('Escolha um arquivo PDF.');
    expect(naoPdf).toContain('O arquivo precisa ser um PDF.');
  });

  it('sugere o título pelo nome do arquivo, envia e recarrega a lista', async () => {
    const fixture = await renderizar();
    const arquivo = pdf();
    escolherArquivo(fixture.nativeElement, arquivo);
    await fixture.whenStable();
    const titulo = fixture.nativeElement.querySelector('input[type=text]') as HTMLInputElement;

    await enviar(fixture);

    expect(dados.enviar).toHaveBeenCalledWith(arquivo, {
      titulo: 'Livro Básico',
      sistema: '',
      edicao: '',
      idioma: 'pt-BR',
    });
    expect(dados.listar).toHaveBeenCalledTimes(2);
    expect(titulo.value).toBe(''); // formulário limpo para o próximo envio
  });

  it('mostra o erro da API fora do formulário, como o limite de livros', async () => {
    const fixture = await renderizar();
    dados.enviar.mockRejectedValueOnce(
      new HttpErrorResponse({ status: 409, error: JSON.stringify({ title: 'Limite de 10 livros atingido.' }) }),
    );
    escolherArquivo(fixture.nativeElement, pdf());

    const texto = await enviar(fixture);

    expect(texto).toContain('Limite de 10 livros atingido.');
  });

  it('consulta de novo enquanto há livro em andamento e para quando termina', async () => {
    // A sequência é definida antes de renderizar: trocar a resposta depois corria contra o
    // intervalo de 10 ms e, com a máquina carregada, a segunda consulta ainda via "Processando".
    const fixture = await renderizar([livroDeTeste({ situacao: 'Processando' })], [livroDeTeste()]);

    await vi.waitFor(() => expect(dados.listar).toHaveBeenCalledTimes(2));
    await new Promise((fim) => setTimeout(fim, 50)); // vários intervalos de 10 ms
    await fixture.whenStable();

    expect(dados.listar).toHaveBeenCalledTimes(2);
    expect(fixture.nativeElement.textContent).toContain('10 páginas');
  });

  it('"Ler por OCR" só aparece quando cabe e devolve o livro à fila', async () => {
    const fixture = await renderizar(
      [
        livroDeTeste({ id: 'a', titulo: 'Sem OCR' }),
        livroDeTeste({ id: 'b', titulo: 'Antigo', paginasSemTexto: 2, podeLerPorOcr: true }),
      ],
      [livroDeTeste({ id: 'a' }), livroDeTeste({ id: 'b', situacao: 'Processando', paginasParaOcr: 2 })],
    );
    const botoesDeOcr = () =>
      [...fixture.nativeElement.querySelectorAll('.livro')].filter((li: HTMLElement) =>
        li.textContent?.includes('Ler por OCR'),
      );
    expect(botoesDeOcr().length).toBe(1);

    const botao = [...fixture.nativeElement.querySelectorAll('.livro button')].find(
      (b: HTMLButtonElement) => b.textContent?.trim() === 'Ler por OCR',
    ) as HTMLButtonElement;
    botao.click();
    await fixture.whenStable();

    expect(dados.lerPorOcr).toHaveBeenCalledWith('b');
    await vi.waitFor(() => expect(fixture.nativeElement.textContent).toContain('Lendo por OCR: 0 de 2'));
    expect(fixture.nativeElement.textContent).not.toContain('Ler por OCR');
  });

  it('exclui só depois da confirmação', async () => {
    const fixture = await renderizar([livroDeTeste({ id: 'a', titulo: 'Para apagar' })]);
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    const botao = () => fixture.nativeElement.querySelector('.livro button') as HTMLButtonElement;

    botao().click();
    await fixture.whenStable();
    expect(dados.excluir).not.toHaveBeenCalled();

    botao().click();
    await fixture.whenStable();
    expect(confirmar).toHaveBeenCalledTimes(2);
    expect(dados.excluir).toHaveBeenCalledWith('a');
    expect(fixture.nativeElement.textContent).not.toContain('Para apagar');
    expect(confirmar.mock.calls[0][0]).not.toContain('em uso');
    confirmar.mockRestore();
  });

  it('livro em uso: a confirmação nomeia as campanhas que vão perdê-lo', async () => {
    const fixture = await renderizar([livroDeTeste({ id: 'a', titulo: 'Em uso' })]);
    dados.campanhasQueUsam.mockResolvedValue([
      { id: 'c1', nome: 'Vale' },
      { id: 'c2', nome: 'Torre' },
    ]);
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValue(false);

    (fixture.nativeElement.querySelector('.livro button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(dados.campanhasQueUsam).toHaveBeenCalledWith('a');
    expect(confirmar.mock.calls[0][0]).toContain('será tirado das 2 campanhas: "Vale", "Torre". As consultas delas deixam de usá-lo.');
    expect(dados.excluir).not.toHaveBeenCalled();
    confirmar.mockRestore();
  });

  it('se não der para saber as campanhas, não pergunta nem exclui', async () => {
    const fixture = await renderizar([livroDeTeste({ id: 'a', titulo: 'Em uso' })]);
    dados.campanhasQueUsam.mockRejectedValue(new Error('fora do ar'));
    const confirmar = vi.spyOn(window, 'confirm');

    (fixture.nativeElement.querySelector('.livro button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(confirmar).not.toHaveBeenCalled();
    expect(dados.excluir).not.toHaveBeenCalled();
    confirmar.mockRestore();
  });
});

describe('avisoDasCampanhas', () => {
  it('fica vazio sem campanhas e usa o singular com uma', () => {
    expect(avisoDasCampanhas([])).toBe('');
    expect(avisoDasCampanhas([{ id: 'c', nome: 'Vale' }])).toContain('será tirado da campanha: "Vale". A consulta dela deixa de usá-lo.');
  });
});
