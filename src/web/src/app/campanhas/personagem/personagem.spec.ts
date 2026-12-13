import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { PersonagemResposta } from '../../api/models';
import { JogadoresDados } from '../jogadores-dados';
import { Personagem, textoDoAvisoDaLeitura } from './personagem';

describe('Personagem', () => {
  let dados: Record<
    'obterPersonagem' | 'listar' | 'alterarPersonagem' | 'excluirPersonagem' | 'lerFicha',
    ReturnType<typeof vi.fn>
  >;

  const personagem = (mudancas: Partial<PersonagemResposta> = {}): PersonagemResposta => ({
    id: 'p1',
    jogadorId: 'j1',
    jogador: 'Ana',
    nome: 'Garra Lunar',
    ficha: 'Forca    3\nVontade  5',
    historia: null,
    versao: 4,
    atualizadoEm: '2026-12-09T12:00:00Z',
    ...mudancas,
  });

  async function renderizar(lido: PersonagemResposta | HttpErrorResponse = personagem()) {
    dados = {
      obterPersonagem:
        lido instanceof HttpErrorResponse ? vi.fn().mockRejectedValue(lido) : vi.fn().mockResolvedValue(lido),
      listar: vi.fn().mockResolvedValue([
        { id: 'j1', nome: 'Ana', personagens: [] },
        { id: 'j2', nome: 'Bia', personagens: [] },
      ]),
      alterarPersonagem: vi.fn(),
      excluirPersonagem: vi.fn().mockResolvedValue(undefined),
      lerFicha: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [Personagem],
      providers: [provideRouter([]), { provide: JogadoresDados, useValue: dados }],
    });
    const fixture = TestBed.createComponent(Personagem);
    fixture.componentRef.setInput('campanhaId', 'c1');
    fixture.componentRef.setInput('id', 'p1');
    await fixture.whenStable();
    return fixture;
  }

  it('mostra a ficha com as quebras e espaços originais', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    expect(tela.querySelector('h1')!.textContent).toBe('Garra Lunar');
    expect(tela.textContent).toContain('Personagem de Ana.');
    expect(tela.querySelector<HTMLTextAreaElement>('textarea.ficha')!.value).toBe('Forca    3\nVontade  5');
    expect(tela.querySelector<HTMLSelectElement>('select')!.value).toBe('j1');
    expect(tela.querySelector('a.voltar')!.getAttribute('href')).toBe('/campanhas/c1');
  });

  it('salva com a versão lida, inclusive trocando o jogador', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.alterarPersonagem.mockResolvedValue(personagem({ versao: 5, jogadorId: 'j2', jogador: 'Bia' }));
    const seletor = tela.querySelector('select')!;
    const ficha = tela.querySelector<HTMLTextAreaElement>('textarea.ficha')!;

    seletor.value = 'j2';
    // O navegador dispara "input" e "change" num select; o [formField] ouve o "input".
    seletor.dispatchEvent(new Event('input'));
    ficha.value = 'Ficha nova';
    ficha.dispatchEvent(new Event('input'));
    tela.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();

    expect(dados.alterarPersonagem).toHaveBeenCalledWith(
      'c1',
      'p1',
      { jogadorId: 'j2', nome: 'Garra Lunar', ficha: 'Ficha nova', historia: '' },
      4,
    );
    expect(tela.textContent).toContain('Personagem salvo.');
    expect(tela.textContent).toContain('Personagem de Bia.');
  });

  it('em conflito (409), mantém a ficha digitada', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.alterarPersonagem.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'O personagem foi alterado em outra aba ou janela.' } }),
    );
    const ficha = tela.querySelector<HTMLTextAreaElement>('textarea.ficha')!;

    ficha.value = 'Ficha que não pode sumir';
    ficha.dispatchEvent(new Event('input'));
    tela.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('outra aba');
    expect(ficha.value).toBe('Ficha que não pode sumir');
  });

  it('exclui com confirmação e volta para a campanha', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValue(true);

    [...tela.querySelectorAll('button')].find((b) => b.textContent!.includes('Excluir personagem'))!.click();
    await fixture.whenStable();

    expect(dados.excluirPersonagem).toHaveBeenCalledWith('c1', 'p1');
    expect(navegar).toHaveBeenCalledWith(['/campanhas', 'c1']);
    confirmar.mockRestore();
  });

  it('personagem inexistente aparece como não encontrado', async () => {
    const tela = (await renderizar(new HttpErrorResponse({ status: 404 }))).nativeElement as HTMLElement;

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('Personagem não encontrado.');
  });

  /** Simula a escolha de um arquivo no seletor da ficha. */
  async function escolherArquivo(fixture: Awaited<ReturnType<typeof renderizar>>, arquivo: File) {
    const seletor = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[type="file"]')!;
    Object.defineProperty(seletor, 'files', { value: [arquivo], configurable: true });
    seletor.dispatchEvent(new Event('change'));
    await fixture.whenStable();
  }

  const docx = (bytes = 10) =>
    new File([new Uint8Array(bytes)], 'ficha.docx', {
      type: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
    });

  it('lê o arquivo para o campo da ficha, com confirmação e sem salvar', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValue(true);
    dados.lerFicha.mockResolvedValue({ texto: 'Vigor\t3', formato: 'Docx', cortado: false, camposDoFormulario: 0 });

    await escolherArquivo(fixture, docx());

    expect(dados.lerFicha).toHaveBeenCalledWith('c1', 'p1', expect.any(File));
    expect(confirmar).toHaveBeenCalled(); // já havia ficha: o envio novo a substitui, com aviso
    expect(tela.querySelector<HTMLTextAreaElement>('textarea.ficha')!.value).toBe('Vigor\t3');
    expect(tela.querySelector('.aviso')!.textContent).toContain('clique em Salvar');
    expect(dados.alterarPersonagem).not.toHaveBeenCalled();
    confirmar.mockRestore();
  });

  it('recusar a troca mantém a ficha digitada', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValue(false);
    dados.lerFicha.mockResolvedValue({ texto: 'Outra ficha', formato: 'Pdf', cortado: false, camposDoFormulario: 0 });

    await escolherArquivo(fixture, docx());

    expect(tela.querySelector<HTMLTextAreaElement>('textarea.ficha')!.value).toBe('Forca    3\nVontade  5');
    expect(tela.querySelector('.aviso')).toBeNull();
    confirmar.mockRestore();
  });

  it('sem ficha, lê sem perguntar', async () => {
    const fixture = await renderizar(personagem({ ficha: null }));
    const confirmar = vi.spyOn(window, 'confirm');
    dados.lerFicha.mockResolvedValue({ texto: 'Ficha nova', formato: 'Pdf', cortado: false, camposDoFormulario: 0 });

    await escolherArquivo(fixture, docx());

    expect(confirmar).not.toHaveBeenCalled();
    expect(
      (fixture.nativeElement as HTMLElement).querySelector<HTMLTextAreaElement>('textarea.ficha')!.value,
    ).toBe('Ficha nova');
    confirmar.mockRestore();
  });

  it('mostra o erro do arquivo vindo da API', async () => {
    const fixture = await renderizar();
    dados.lerFicha.mockRejectedValue(
      new HttpErrorResponse({ status: 400, error: { errors: { Arquivo: ['O arquivo não é DOCX nem PDF.'] } } }),
    );

    await escolherArquivo(fixture, docx());

    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')!.textContent).toContain(
      'não é DOCX nem PDF',
    );
  });

  it('arquivo acima de 5 MB nem vai para a API', async () => {
    const fixture = await renderizar();

    await escolherArquivo(fixture, docx(5 * 1024 * 1024 + 1));

    expect(dados.lerFicha).not.toHaveBeenCalled();
    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')!.textContent).toContain('5 MB');
  });

  it('o aviso conta os campos do formulário e o corte', () => {
    const aviso = textoDoAvisoDaLeitura({ texto: 'x', formato: 'Pdf', cortado: true, camposDoFormulario: 1 });

    expect(aviso).toContain('Texto lido do PDF, com 1 campo preenchido do formulário no fim.');
    expect(aviso).toContain('passou de 50.000 caracteres');
  });
});
