import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CampanhaResposta } from '../../api/models';
import { BibliotecaDados } from '../../biblioteca/biblioteca-dados';
import { livroDeTeste } from '../../biblioteca/livro-de-teste';
import { campanhaDeTeste } from '../campanha-de-teste';
import { CampanhasDados } from '../campanhas-dados';
import { JogadoresDados } from '../jogadores-dados';
import { Campanha } from './campanha';
import { RegrasDaCasaDados } from '../../regras-da-casa/regras-da-casa-dados';
import { respostaDeRegras } from '../../regras-da-casa/regras-de-teste';

describe('Campanha', () => {
  let dados: {
    obter: ReturnType<typeof vi.fn>;
    alterar: ReturnType<typeof vi.fn>;
    definirLivros: ReturnType<typeof vi.fn>;
    excluir: ReturnType<typeof vi.fn>;
  };

  const livros = [
    livroDeTeste({ id: 'l1', titulo: 'Livro básico', sistema: 'Sistema A', edicao: '2ª edição' }),
    livroDeTeste({ id: 'l2', titulo: 'Suplemento', sistema: 'Sistema A', edicao: null, prontoParaConsulta: false }),
  ];

  async function renderizar(campanha: CampanhaResposta | HttpErrorResponse = campanhaDeTeste()) {
    dados = {
      // HttpErrorResponse não herda de Error: a condição precisa ser por ele mesmo.
      obter:
        campanha instanceof HttpErrorResponse
          ? vi.fn().mockRejectedValue(campanha)
          : vi.fn().mockResolvedValue(campanha),
      alterar: vi.fn(),
      definirLivros: vi.fn(),
      excluir: vi.fn().mockResolvedValue(undefined),
    };
    TestBed.configureTestingModule({
      imports: [Campanha],
      providers: [
        provideRouter([]),
        { provide: CampanhasDados, useValue: dados },
        { provide: BibliotecaDados, useValue: { listar: vi.fn().mockResolvedValue(livros) } },
        { provide: JogadoresDados, useValue: { listar: vi.fn().mockResolvedValue([]) } },
        { provide: RegrasDaCasaDados, useValue: { listar: vi.fn().mockResolvedValue(respostaDeRegras()) } },
      ],
    });
    const fixture = TestBed.createComponent(Campanha);
    fixture.componentRef.setInput('id', 'campanha-1');
    await fixture.whenStable();
    return fixture;
  }

  function campo(tela: HTMLElement, rotulo: string): HTMLInputElement | HTMLTextAreaElement {
    const label = [...tela.querySelectorAll('label')].find((l) => l.textContent!.trim().startsWith(rotulo))!;
    return label.querySelector('input, textarea')!;
  }

  function digitar(tela: HTMLElement, rotulo: string, valor: string) {
    const elemento = campo(tela, rotulo);
    elemento.value = valor;
    elemento.dispatchEvent(new Event('input'));
  }

  async function salvarDados(fixture: Awaited<ReturnType<typeof renderizar>>) {
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
  }

  it('mostra o texto da campanha nos campos, sem virar HTML', async () => {
    const fixture = await renderizar(
      campanhaDeTeste({ nome: '<b>Vale</b>', ambientacao: 'Cidade grande', anotacoes: 'O padre mente.' }),
    );
    const tela = fixture.nativeElement as HTMLElement;

    expect(tela.querySelector('h1')!.textContent).toBe('<b>Vale</b>');
    expect(tela.querySelector('h1 b')).toBeNull();
    expect(campo(tela, 'Ambientação').value).toBe('Cidade grande');
    expect(campo(tela, 'Anotações').value).toBe('O padre mente.');
    expect(tela.querySelector('a.botao')!.getAttribute('href')).toBe('/consulta?campanha=campanha-1');
  });

  it('salva os dados com a versão lida', async () => {
    const fixture = await renderizar(campanhaDeTeste({ versao: 7 }));
    const tela = fixture.nativeElement as HTMLElement;
    dados.alterar.mockResolvedValue(campanhaDeTeste({ versao: 8, anotacoes: 'Nova anotação' }));

    digitar(tela, 'Anotações', 'Nova anotação');
    await salvarDados(fixture);

    expect(dados.alterar).toHaveBeenCalledWith('campanha-1', expect.objectContaining({ anotacoes: 'Nova anotação' }), 7);
    expect(tela.textContent).toContain('Dados salvos.');
  });

  it('em conflito (409), mantém o texto digitado e explica', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.alterar.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'A campanha foi alterada em outra aba ou janela.' } }),
    );

    digitar(tela, 'Anotações', 'Texto que não pode sumir');
    await salvarDados(fixture);

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('outra aba');
    expect(campo(tela, 'Anotações').value).toBe('Texto que não pode sumir');
  });

  it('marca os livros da campanha e salva a nova escolha', async () => {
    const fixture = await renderizar(campanhaDeTeste({ livros: [{ id: 'l1', titulo: 'Livro básico', sistema: null, edicao: null, prontoParaConsulta: true }] }));
    const tela = fixture.nativeElement as HTMLElement;
    const caixas = [...tela.querySelectorAll<HTMLInputElement>('input[type=checkbox]')];
    const salvar = [...tela.querySelectorAll('button')].find((b) => b.textContent!.includes('Salvar livros'))!;
    dados.definirLivros.mockResolvedValue(
      campanhaDeTeste({ livros: [{ id: 'l2', titulo: 'Suplemento', sistema: null, edicao: null, prontoParaConsulta: false }] }),
    );

    expect(caixas.map((c) => c.checked)).toEqual([true, false]);
    expect(tela.textContent).toContain('ainda em preparo');
    expect(salvar.disabled).toBe(true); // nada mudou ainda

    caixas[0].click();
    caixas[1].click();
    await fixture.whenStable();
    salvar.click();
    await fixture.whenStable();

    expect(dados.definirLivros).toHaveBeenCalledWith('campanha-1', ['l2']);
    expect(tela.textContent).toContain('Livros salvos.');
  });

  it('salvar os livros não apaga o texto ainda não salvo', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.definirLivros.mockResolvedValue(
      campanhaDeTeste({ livros: [{ id: 'l1', titulo: 'Livro básico', sistema: null, edicao: null, prontoParaConsulta: true }] }),
    );

    digitar(tela, 'Anotações', 'Rascunho em andamento');
    tela.querySelector<HTMLInputElement>('input[type=checkbox]')!.click();
    await fixture.whenStable();
    [...tela.querySelectorAll('button')].find((b) => b.textContent!.includes('Salvar livros'))!.click();
    await fixture.whenStable();

    expect(campo(tela, 'Anotações').value).toBe('Rascunho em andamento');
  });

  it('mostra o alerta de edições misturadas', async () => {
    const fixture = await renderizar(
      campanhaDeTeste({ alertas: [{ campo: 'Edicao', valores: ['2ª edição', '3ª edição'] }] }),
    );

    expect(fixture.nativeElement.querySelector('.aviso').textContent).toContain('edições diferentes (2ª edição, 3ª edição)');
  });

  it('sugere sistema e edição a partir dos livros', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    const valores = (id: string) => [...tela.querySelectorAll(`#${id} option`)].map((o) => o.getAttribute('value'));
    expect(valores('sistemas-dos-livros')).toEqual(['Sistema A']);
    expect(valores('edicoes-dos-livros')).toEqual(['2ª edição']);
  });

  it('campanha inexistente ou de outro mestre aparece como não encontrada', async () => {
    const fixture = await renderizar(new HttpErrorResponse({ status: 404 }));

    expect(fixture.nativeElement.querySelector('[role="alert"]').textContent).toContain('Campanha não encontrada.');
  });
});
