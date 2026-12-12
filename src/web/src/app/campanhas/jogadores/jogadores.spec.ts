import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { JogadorResposta } from '../../api/models';
import { JogadoresDados } from '../jogadores-dados';
import { Jogadores } from './jogadores';

describe('Jogadores', () => {
  let dados: Record<'listar' | 'criarJogador' | 'renomearJogador' | 'excluirJogador' | 'criarPersonagem', ReturnType<typeof vi.fn>>;

  const ANA: JogadorResposta = {
    id: 'j1',
    nome: 'Ana',
    personagens: [
      { id: 'p1', nome: 'Garra Lunar' },
      { id: 'p2', nome: '<b>Outro</b>' },
    ],
  };
  const BIA: JogadorResposta = { id: 'j2', nome: 'Bia', personagens: [] };

  async function renderizar(jogadores: JogadorResposta[] = [ANA, BIA]) {
    dados = {
      listar: vi.fn().mockResolvedValue(jogadores),
      criarJogador: vi.fn().mockResolvedValue({ id: 'j3', nome: 'Caio', personagens: [] }),
      renomearJogador: vi.fn().mockResolvedValue(undefined),
      excluirJogador: vi.fn().mockResolvedValue(undefined),
      criarPersonagem: vi.fn().mockResolvedValue({ id: 'p9' }),
    };
    TestBed.configureTestingModule({
      imports: [Jogadores],
      providers: [provideRouter([]), { provide: JogadoresDados, useValue: dados }],
    });
    const fixture = TestBed.createComponent(Jogadores);
    fixture.componentRef.setInput('campanhaId', 'c1');
    await fixture.whenStable();
    return fixture;
  }

  function botao(tela: HTMLElement, texto: string, indice = 0): HTMLButtonElement {
    return [...tela.querySelectorAll('button')].filter((b) => b.textContent!.trim() === texto)[indice];
  }

  function enviar(formulario: HTMLFormElement) {
    formulario.dispatchEvent(new Event('submit', { cancelable: true }));
  }

  it('lista jogadores com links para os personagens, como texto', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    expect([...tela.querySelectorAll('.jogador h3')].map((h) => h.textContent)).toEqual(['Ana', 'Bia']);
    const links = [...tela.querySelectorAll('.personagens a')];
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/campanhas/c1/personagens/p1', '/campanhas/c1/personagens/p2']);
    expect(links[1].textContent).toBe('<b>Outro</b>');
    expect(tela.querySelector('.personagens b')).toBeNull();
    expect(tela.textContent).toContain('Sem personagem.');
  });

  it('sem jogadores, não oferece criar personagem', async () => {
    const tela = (await renderizar([])).nativeElement as HTMLElement;

    expect(tela.textContent).toContain('Nenhum jogador cadastrado.');
    expect(tela.querySelectorAll('form').length).toBe(1);
  });

  it('adiciona o jogador e recarrega a lista', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const campo = tela.querySelector<HTMLInputElement>('form input')!;

    campo.value = 'Caio';
    campo.dispatchEvent(new Event('input'));
    enviar(tela.querySelector('form')!);
    await fixture.whenStable();

    expect(dados.criarJogador).toHaveBeenCalledWith('c1', 'Caio');
    expect(dados.listar).toHaveBeenCalledTimes(2);
    expect(campo.value).toBe('');
  });

  it('cria o personagem para o jogador escolhido e abre a página dele', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const formulario = tela.querySelectorAll('form')[1] as HTMLFormElement;
    const seletor = formulario.querySelector('select')!;
    const nome = formulario.querySelector('input')!;

    seletor.value = 'j2';
    // O navegador dispara "input" e "change" num select; o [formField] ouve o "input".
    seletor.dispatchEvent(new Event('input'));
    nome.value = 'Nevoa';
    nome.dispatchEvent(new Event('input'));
    enviar(formulario);
    await fixture.whenStable();

    expect(dados.criarPersonagem).toHaveBeenCalledWith('c1', 'j2', 'Nevoa');
    expect(navegar).toHaveBeenCalledWith(['/campanhas', 'c1', 'personagens', 'p9']);
  });

  it('sem escolher o jogador, o personagem não chega à API', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const formulario = tela.querySelectorAll('form')[1] as HTMLFormElement;
    const nome = formulario.querySelector('input')!;

    nome.value = 'Nevoa';
    nome.dispatchEvent(new Event('input'));
    enviar(formulario);
    await fixture.whenStable();

    expect(dados.criarPersonagem).not.toHaveBeenCalled();
    expect(tela.textContent).toContain('Escolha o jogador.');
  });

  it('excluir avisa quantos personagens vão junto e só exclui com confirmação', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);

    botao(tela, 'Excluir').click();
    await fixture.whenStable();
    botao(tela, 'Excluir').click();
    await fixture.whenStable();

    expect(confirmar.mock.calls[0][0]).toContain('Os 2 personagens dele também serão excluídos');
    expect(dados.excluirJogador).toHaveBeenCalledTimes(1);
    expect(dados.excluirJogador).toHaveBeenCalledWith('c1', 'j1');
    confirmar.mockRestore();
  });

  it('renomeia pelo prompt e ignora cancelar', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    const perguntar = vi.spyOn(window, 'prompt').mockReturnValueOnce(null).mockReturnValueOnce('  Bianca ');

    botao(tela, 'Renomear').click();
    await fixture.whenStable();
    botao(tela, 'Renomear', 1).click();
    await fixture.whenStable();

    expect(dados.renomearJogador).toHaveBeenCalledTimes(1);
    expect(dados.renomearJogador).toHaveBeenCalledWith('c1', 'j2', 'Bianca');
    perguntar.mockRestore();
  });

  it('limite atingido aparece como alerta', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.criarJogador.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'Limite de 20 jogadores por campanha atingido.' } }),
    );
    const campo = tela.querySelector<HTMLInputElement>('form input')!;

    campo.value = 'Mais um';
    campo.dispatchEvent(new Event('input'));
    enviar(tela.querySelector('form')!);
    await fixture.whenStable();

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('Limite de 20');
  });
});
