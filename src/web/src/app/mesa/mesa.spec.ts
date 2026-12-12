import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MensagemDaMesa, MesaResposta, OpcoesGeradas } from '../api/models';
import { ErroDaConsulta } from '../consulta/consulta-dados';
import { EventoDoDetalhe, MesaDados, rodadas } from './mesa-dados';
import { Mesa } from './mesa';

function mensagem(mudancas: Partial<MensagemDaMesa>): MensagemDaMesa {
  return {
    id: 'm1',
    papel: 'Mestre',
    texto: 'O grupo foi ao mercado.',
    situacao: 'Completa',
    criadaEm: '2026-12-20T22:00:00Z',
    opcoes: null,
    detalheDe: null,
    opcaoDetalhada: null,
    ...mudancas,
  };
}

const PEDIDO = mensagem({});
const OPCOES = mensagem({
  id: 'o1',
  papel: 'Assistente',
  texto: '1. Ladrão: ...',
  opcoes: [
    { titulo: 'Ladrão na feira', resumo: 'Um ladrão leva a chave da capela.' },
    { titulo: '<b>Padre</b> às compras', resumo: 'O padre deixa escapar um segredo.' },
  ],
});
const DETALHE = mensagem({ id: 'd1', papel: 'Assistente', texto: '- O padre sussurra.', detalheDe: 'o1', opcaoDetalhada: 1 });

describe('rodadas', () => {
  it('junta pedido, opções e o último detalhe de cada opção', () => {
    const novoDetalhe = { ...DETALHE, id: 'd2', texto: 'Mais novo' };
    const segundo = mensagem({ id: 'm2', texto: 'Outro pedido' });

    const lista = rodadas([PEDIDO, OPCOES, DETALHE, novoDetalhe, segundo]);

    expect(lista.length).toBe(2);
    expect(lista[0].opcoes!.id).toBe('o1');
    expect(lista[0].detalhes.get(1)!.texto).toBe('Mais novo');
    expect(lista[0].detalhes.has(0)).toBe(false);
    expect(lista[1]).toEqual({ pedido: segundo, opcoes: null, detalhes: new Map() });
  });
});

describe('Mesa', () => {
  let dados: Record<'obter' | 'aquecer' | 'pedir' | 'detalhar', ReturnType<typeof vi.fn>>;

  const SESSAO: MesaResposta['sessao'] = {
    id: 's1',
    data: '2026-12-20',
    plano: 'Cena na capela.',
    presentes: ['Lia', 'Tomé'],
    ausentes: ['Vento'],
  };

  async function* fluxo(...eventos: EventoDoDetalhe[]): AsyncGenerator<EventoDoDetalhe> {
    for (const evento of eventos) {
      await Promise.resolve();
      yield evento;
    }
  }

  async function renderizar(mensagens: MensagemDaMesa[] = []) {
    dados = {
      obter: vi.fn().mockResolvedValue({ sessao: SESSAO, mensagens } satisfies MesaResposta),
      aquecer: vi.fn().mockResolvedValue(undefined),
      pedir: vi.fn().mockResolvedValue({ pedido: PEDIDO, opcoes: OPCOES, avisos: [] } satisfies OpcoesGeradas),
      detalhar: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [Mesa],
      providers: [provideRouter([]), { provide: MesaDados, useValue: dados }],
    });
    const fixture = TestBed.createComponent(Mesa);
    fixture.componentRef.setInput('campanhaId', 'c1');
    fixture.componentRef.setInput('sessaoId', 's1');
    await fixture.whenStable();
    return fixture;
  }

  /** Promessas resolvidas pelo próprio teste ficam fora do whenStable: espera uma volta do relógio. */
  async function esperar(fixture: { whenStable(): Promise<unknown>; detectChanges(): void }) {
    await new Promise((r) => setTimeout(r));
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function botao(tela: HTMLElement, texto: string): HTMLButtonElement {
    return [...tela.querySelectorAll('button')].find((b) => b.textContent!.trim() === texto)!;
  }

  function opcoes(tela: HTMLElement): HTMLButtonElement[] {
    return [...tela.querySelectorAll<HTMLButtonElement>('.escolher-opcao')];
  }

  function digitar(tela: HTMLElement, valor: string) {
    const campo = tela.querySelector('textarea')!;
    campo.value = valor;
    campo.dispatchEvent(new Event('input'));
  }

  function enviar(tela: HTMLElement) {
    tela.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
  }

  it('mostra a data, quem está e quem falta, o plano e o caminho para a consulta', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    expect(tela.querySelector('h1')!.textContent).toBe('Mesa de 20/12/2026');
    expect(tela.querySelector('.presencas')!.textContent).toBe('Na mesa: Lia, Tomé. Falta: Vento.');
    expect(tela.querySelector('.plano-na-mesa .plano-da-sessao')!.textContent).toBe('Cena na capela.');
    expect(tela.querySelector('.introducao a')!.getAttribute('href')).toBe('/consulta?campanha=c1');
    expect(tela.textContent).toContain('Conte o que o grupo fez de diferente do plano');
  });

  it('pede as opções, mostra a espera e depois as opções como texto', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    let responder!: (valor: OpcoesGeradas) => void;
    dados.pedir.mockReturnValue(new Promise<OpcoesGeradas>((r) => (responder = r)));

    digitar(tela, '  O grupo foi ao mercado.  ');
    enviar(tela);
    await fixture.whenStable();
    expect(tela.textContent).toContain('Pensando nas opções… 0 s');
    expect(botao(tela, 'Pensando…').disabled).toBe(true);

    responder({ pedido: PEDIDO, opcoes: OPCOES, avisos: ['A história troncal tem 3.000 caracteres.'] });
    await esperar(fixture);

    expect(dados.pedir).toHaveBeenCalledWith('c1', 's1', 'O grupo foi ao mercado.');
    expect(opcoes(tela).map((b) => b.querySelector('strong')!.textContent)).toEqual(['Ladrão na feira', '<b>Padre</b> às compras']);
    expect(tela.querySelector('.opcao b')).toBeNull();
    expect(tela.querySelector('.aviso')!.textContent).toContain('3.000 caracteres');
    expect(tela.querySelector('textarea')!.value).toBe('');
    expect(tela.textContent).toContain('IA carregada. Pode pedir.');
  });

  it('pedido recusado mantém o texto e mostra o erro', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    dados.pedir.mockRejectedValue(
      new HttpErrorResponse({ status: 502, error: { title: 'A IA não trouxe opções que deem para usar.' } }),
    );

    digitar(tela, 'Pedido que não pode sumir');
    enviar(tela);
    await fixture.whenStable();

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('não trouxe opções');
    expect(tela.querySelector('textarea')!.value).toBe('Pedido que não pode sumir');
    expect(opcoes(tela)).toEqual([]);
  });

  it('sem texto, não chega à API', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    digitar(tela, '   ');
    enviar(tela);
    await fixture.whenStable();

    expect(dados.pedir).not.toHaveBeenCalled();
    expect(tela.textContent).toContain('Escreva o pedido.');
  });

  it('mostra o detalhe guardado embaixo da opção certa', async () => {
    const tela = (await renderizar([PEDIDO, OPCOES, DETALHE])).nativeElement as HTMLElement;

    const [primeira, segunda] = [...tela.querySelectorAll('.opcao')];
    expect(primeira.querySelector('.detalhe')).toBeNull();
    expect(segunda.classList).toContain('escolhida');
    expect(segunda.querySelector('.detalhe')!.textContent).toContain('- O padre sussurra.');
  });

  it('detalha em fluxo, trava os botões enquanto chega e guarda no fim', async () => {
    const fixture = await renderizar([PEDIDO, OPCOES]);
    const tela = fixture.nativeElement as HTMLElement;
    let liberar!: () => void;
    const espera = new Promise<void>((r) => (liberar = r));
    dados.detalhar.mockImplementation(async function* () {
      yield { tipo: 'texto', pedaco: '- O ladrão' } satisfies EventoDoDetalhe;
      await espera;
      yield { tipo: 'texto', pedaco: ' corre.' } satisfies EventoDoDetalhe;
      yield { tipo: 'fim', mensagemId: 'd9' } satisfies EventoDoDetalhe;
    });

    opcoes(tela)[0].click();
    await new Promise((r) => setTimeout(r));
    fixture.detectChanges();
    expect(tela.querySelector('.opcao .detalhe')!.textContent).toContain('- O ladrão');
    expect(opcoes(tela).every((b) => b.disabled)).toBe(true);
    expect(botao(tela, 'Parar')).toBeTruthy();

    liberar();
    await esperar(fixture);

    expect(dados.detalhar).toHaveBeenCalledWith('c1', 's1', 'o1', 0, expect.any(AbortSignal));
    expect(tela.querySelector('.opcao .detalhe')!.textContent).toContain('- O ladrão corre.');
    expect(opcoes(tela).every((b) => !b.disabled)).toBe(true);
    expect(botao(tela, 'Parar')).toBeUndefined();
  });

  it('erro no meio do detalhe aparece e o que chegou fica marcado', async () => {
    const fixture = await renderizar([PEDIDO, OPCOES]);
    const tela = fixture.nativeElement as HTMLElement;
    dados.detalhar.mockReturnValue(
      fluxo({ tipo: 'texto', pedaco: 'Começo' }, { tipo: 'erro', mensagem: 'A IA local parou de responder no meio.' }),
    );

    opcoes(tela)[1].click();
    await fixture.whenStable();

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('parou de responder');
    const detalhe = tela.querySelectorAll('.opcao')[1].querySelector('.detalhe')!;
    expect(detalhe.textContent).toContain('Começo');
    expect(detalhe.textContent).toContain('A IA parou no meio.');
  });

  it('recusa antes do fluxo aparece como erro', async () => {
    const fixture = await renderizar([PEDIDO, OPCOES]);
    const tela = fixture.nativeElement as HTMLElement;
    dados.detalhar.mockImplementation(async function* () {
      yield* [];
      throw new ErroDaConsulta('A IA local não respondeu. Confira se o Ollama está aberto.');
    });

    opcoes(tela)[0].click();
    await fixture.whenStable();

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('Ollama');
    expect(tela.querySelector('.opcao .detalhe')).toBeNull();
  });

  it('abrir a mesa carrega a IA e avisa; a falha aparece como erro', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    botao(tela, 'Abrir a mesa').click();
    await fixture.whenStable();
    expect(dados.aquecer).toHaveBeenCalledWith('c1', 's1');
    expect(tela.textContent).toContain('IA carregada. Pode pedir.');

    dados.aquecer.mockRejectedValue(new HttpErrorResponse({ status: 503, error: { title: 'A IA local não respondeu.' } }));
    botao(tela, 'Abrir a mesa').click();
    await fixture.whenStable();
    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('não respondeu');
    expect(tela.textContent).not.toContain('IA carregada');
  });

  it('sessão que não existe mostra o aviso', async () => {
    dados = {
      obter: vi.fn().mockRejectedValue(new HttpErrorResponse({ status: 404 })),
      aquecer: vi.fn(),
      pedir: vi.fn(),
      detalhar: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [Mesa],
      providers: [provideRouter([]), { provide: MesaDados, useValue: dados }],
    });
    const fixture = TestBed.createComponent(Mesa);
    fixture.componentRef.setInput('campanhaId', 'c1');
    fixture.componentRef.setInput('sessaoId', 'nao-existe');
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')!.textContent).toContain('Sessão não encontrada.');
  });
});
