import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { ConversaResposta, MensagemResposta } from '../api/models';
import { ErroDaConsulta } from '../consulta/consulta-dados';
import { Conversa } from './conversa';
import { EventoDaConversa, PreparacaoDados } from './preparacao-dados';
import { PropostasDados } from './propostas-dados';

describe('Conversa', () => {
  let dados: Record<'obter' | 'enviar' | 'renomear' | 'excluir', ReturnType<typeof vi.fn>>;
  let propostas: Record<'gerar' | 'listar', ReturnType<typeof vi.fn>>;

  function mensagem(mudancas: Partial<MensagemResposta>): MensagemResposta {
    return { id: 'm1', papel: 'Mestre', texto: 'Pedido', situacao: 'Completa', criadaEm: '', fontes: [], ...mudancas };
  }

  function conversa(mudancas: Partial<ConversaResposta> = {}): ConversaResposta {
    return { id: 'v1', titulo: 'Conversa de 11/12/2026', atualizadaEm: '', mensagens: [], ...mudancas };
  }

  const FONTE = { numero: 1, livroId: 'l1', livro: 'Livro', pagina: 3, paginaImpressa: null, texto: 'Trecho', citada: false, lidaPorOcr: false };

  /** Gera os eventos dados; se "travar", espera o sinal abortar, como a IA no meio da resposta. */
  function roteiro(eventos: EventoDaConversa[], travar = false) {
    return async function* (_c: string, _v: string, texto: string, sinal: AbortSignal): AsyncGenerator<EventoDaConversa> {
      yield { tipo: 'mestre', mensagem: mensagem({ id: 'novo', texto }) };
      for (const evento of eventos) {
        yield evento;
      }
      if (travar) {
        await new Promise((_, rejeitar) => sinal.addEventListener('abort', () => rejeitar(new DOMException('', 'AbortError'))));
      }
    };
  }

  async function renderizar(atual = conversa()) {
    dados = {
      obter: vi.fn().mockResolvedValue(atual),
      enviar: vi.fn(),
      renomear: vi.fn().mockResolvedValue(undefined),
      excluir: vi.fn().mockResolvedValue(undefined),
    };
    propostas = {
      gerar: vi.fn().mockResolvedValue({ propostas: [], descartadas: 0 }),
      listar: vi.fn().mockResolvedValue([]),
    };
    TestBed.configureTestingModule({
      imports: [Conversa],
      providers: [
        provideRouter([]),
        { provide: PreparacaoDados, useValue: dados },
        { provide: PropostasDados, useValue: propostas },
      ],
    });
    const fixture = TestBed.createComponent(Conversa);
    fixture.componentRef.setInput('campanhaId', 'c1');
    fixture.componentRef.setInput('id', 'v1');
    await fixture.whenStable();
    return fixture;
  }

  async function enviar(fixture: Awaited<ReturnType<typeof renderizar>>, texto: string) {
    const tela = fixture.nativeElement as HTMLElement;
    const campo = tela.querySelector('textarea')!;
    campo.value = texto;
    campo.dispatchEvent(new Event('input'));
    tela.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('mostra as mensagens guardadas, o pedido do mestre como texto', async () => {
    const fixture = await renderizar(conversa({
      titulo: 'Torre',
      mensagens: [
        mensagem({ texto: '<script>x</script>' }),
        mensagem({ id: 'm2', papel: 'Assistente', texto: 'Ideia [1]', fontes: [{ ...FONTE, citada: true }] }),
      ],
    }));
    const tela = fixture.nativeElement as HTMLElement;

    expect(tela.querySelector('h1')!.textContent).toBe('Torre');
    expect(tela.querySelector('.texto-do-mestre')!.textContent).toBe('<script>x</script>');
    expect(tela.querySelector('.texto-do-mestre script')).toBeNull();
    expect(tela.querySelector<HTMLDetailsElement>('[data-papel="Assistente"] details')!.open).toBe(true); // a última abre
  });

  it('envia, mostra a resposta chegando e guarda no fim com as citadas', async () => {
    const fixture = await renderizar(conversa({ titulo: 'Torre' }));
    dados.enviar.mockImplementation(roteiro([
      { tipo: 'fontes', fontes: [FONTE] },
      { tipo: 'avisos', avisos: ['A história troncal foi cortada.'] },
      { tipo: 'texto', pedaco: 'Dos livros: fato [1].' },
      { tipo: 'fim', mensagemId: 'r1', citadas: [1] },
    ]));

    await enviar(fixture, '  Ideias para a torre  ');
    const tela = fixture.nativeElement as HTMLElement;

    expect(dados.enviar).toHaveBeenCalledWith('c1', 'v1', 'Ideias para a torre', expect.any(AbortSignal));
    const mensagens = [...tela.querySelectorAll('.conversa > .mensagem')];
    expect(mensagens.map((m) => m.getAttribute('data-papel'))).toEqual(['Mestre', 'Assistente']);
    expect(mensagens[1].querySelector('.texto-da-resposta')!.textContent).toBe('Dos livros: fato [1].');
    expect(mensagens[1].querySelector('.fonte')!.getAttribute('data-citada')).toBe('true');
    expect(tela.querySelector('textarea')!.value).toBe('');
    expect(dados.renomear).not.toHaveBeenCalled(); // o título não era o padrão
  });

  it('na primeira mensagem, o título padrão vira o começo do pedido', async () => {
    const fixture = await renderizar();
    dados.enviar.mockImplementation(roteiro([{ tipo: 'texto', pedaco: 'Ok' }, { tipo: 'fim', mensagemId: 'r1', citadas: [] }]));

    await enviar(fixture, 'Ideias para a torre');

    expect(dados.renomear).toHaveBeenCalledWith('c1', 'v1', 'Ideias para a torre');
    expect((fixture.nativeElement as HTMLElement).querySelector('h1')!.textContent).toBe('Ideias para a torre');
  });

  it('parar interrompe e mantém o texto que chegou como interrompido', async () => {
    const fixture = await renderizar(conversa({ titulo: 'Torre' }));
    dados.enviar.mockImplementation(roteiro([{ tipo: 'texto', pedaco: 'Começo' }], true));
    const tela = fixture.nativeElement as HTMLElement;

    const envio = enviar(fixture, 'Ideias');
    await new Promise((r) => setTimeout(r));
    fixture.detectChanges();
    [...tela.querySelectorAll('button')].find((b) => b.textContent!.trim() === 'Parar')!.click();
    await envio;
    await fixture.whenStable();
    fixture.detectChanges();

    const daIa = tela.querySelector('[data-papel="Assistente"]')!;
    expect(daIa.querySelector('.texto-da-resposta')!.textContent).toBe('Começo');
    expect(daIa.textContent).toContain('Resposta interrompida.');
  });

  it('erro no meio mostra o alerta e a resposta parcial como incompleta', async () => {
    const fixture = await renderizar(conversa({ titulo: 'Torre' }));
    dados.enviar.mockImplementation(roteiro([
      { tipo: 'texto', pedaco: 'Parcial' },
      { tipo: 'erro', mensagem: 'A IA local parou de responder no meio.' },
    ]));

    await enviar(fixture, 'Ideias');
    const tela = fixture.nativeElement as HTMLElement;

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('parou de responder');
    expect(tela.querySelector('[data-papel="Assistente"]')!.textContent).toContain('a resposta está incompleta');
  });

  it('recusa antes do fluxo mantém o texto digitado', async () => {
    const fixture = await renderizar(conversa({ titulo: 'Torre' }));
    dados.enviar.mockImplementation(async function* () {
      yield* [];
      throw new ErroDaConsulta('A IA local não respondeu. Confira se o Ollama está aberto.');
    });

    await enviar(fixture, 'Pedido que não pode sumir');
    const tela = fixture.nativeElement as HTMLElement;

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('Ollama');
    expect(tela.querySelector('textarea')!.value).toBe('Pedido que não pode sumir');
    expect(tela.querySelectorAll('.conversa > .mensagem').length).toBe(0);
  });

  it('excluir só com confirmação e volta para a lista', async () => {
    const fixture = await renderizar(conversa({ titulo: 'Torre' }));
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const confirmar = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    const botao = () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find((b) => b.textContent!.trim() === 'Excluir conversa')!;

    botao().click();
    await fixture.whenStable();
    botao().click();
    await fixture.whenStable();

    expect(dados.excluir).toHaveBeenCalledTimes(1);
    expect(navegar).toHaveBeenCalledWith(['/campanhas', 'c1', 'preparacao']);
    confirmar.mockRestore();
  });

  it('"Gerar propostas" só aparece depois de uma resposta da IA', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    expect([...tela.querySelectorAll('button')].some((b) => b.textContent!.includes('Gerar propostas'))).toBe(false);
  });

  it('gera propostas, diz quantas vieram e recarrega a lista', async () => {
    const fixture = await renderizar(conversa({ mensagens: [mensagem({}), mensagem({ id: 'm2', papel: 'Assistente', texto: 'Ideia' })] }));
    const nova = {
      id: 'p1', conversaId: 'v1', sessaoId: null, tipo: 'NovoElemento' as const, tipoDoElemento: 'Pnj' as const, nome: 'Velha Ruth', texto: 'Vigia.',
      elementoId: null, nomeDoElemento: null, criadaEm: '', versao: 1,
    };
    propostas.gerar.mockResolvedValue({ propostas: [nova], descartadas: 2 });
    propostas.listar.mockResolvedValue([nova]);
    const tela = fixture.nativeElement as HTMLElement;

    [...tela.querySelectorAll('button')].find((b) => b.textContent!.trim() === 'Gerar propostas')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(propostas.gerar).toHaveBeenCalledWith('c1', 'v1');
    expect(tela.querySelector('[role="status"]')!.textContent).toContain('1 proposta nova, logo abaixo. 2 sugestões foram ignoradas');
    expect(propostas.listar).toHaveBeenCalledTimes(2);
    expect(tela.querySelector('app-propostas h3')!.textContent).toBe('Velha Ruth');
  });

  it('IA desligada ao gerar propostas mostra o erro', async () => {
    const fixture = await renderizar(conversa({ mensagens: [mensagem({}), mensagem({ id: 'm2', papel: 'Assistente', texto: 'Ideia' })] }));
    propostas.gerar.mockRejectedValue(new HttpErrorResponse({ status: 503, error: { title: 'A IA local não respondeu.' } }));
    const tela = fixture.nativeElement as HTMLElement;

    [...tela.querySelectorAll('button')].find((b) => b.textContent!.trim() === 'Gerar propostas')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('A IA local não respondeu.');
  });

  it('conversa inexistente avisa', async () => {
    dados = undefined!;
    TestBed.configureTestingModule({
      imports: [Conversa],
      providers: [
        provideRouter([]),
        { provide: PreparacaoDados, useValue: { obter: vi.fn().mockRejectedValue(new HttpErrorResponse({ status: 404 })) } },
      ],
    });
    const fixture = TestBed.createComponent(Conversa);
    fixture.componentRef.setInput('campanhaId', 'c1');
    fixture.componentRef.setInput('id', 'v1');
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')!.textContent).toContain('Conversa não encontrada.');
  });
});
