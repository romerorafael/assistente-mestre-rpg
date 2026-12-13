import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MensagemDaMesa, MesaResposta, PropostaResposta, SessaoResposta } from '../api/models';
import { MesaDados } from '../mesa/mesa-dados';
import { PropostasDados } from '../preparacao/propostas-dados';
import { SessoesDados } from '../sessoes/sessoes-dados';
import { Encerramento } from './encerramento';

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

const MESA: MesaResposta = {
  sessao: { id: 's1', data: '2026-12-20', plano: 'Cena na capela.', presentes: ['Lia', '<b>Tomé</b>'], ausentes: ['Vento'] },
  mensagens: [
    mensagem({}),
    mensagem({
      id: 'o1',
      papel: 'Assistente',
      texto: '',
      opcoes: [
        { titulo: 'Ladrão na feira', resumo: 'Um ladrão leva a chave.' },
        { titulo: '<i>Padre</i> às compras', resumo: 'O padre deixa escapar um segredo.' },
      ],
    }),
    mensagem({ id: 'd1', papel: 'Assistente', texto: 'Detalhe', detalheDe: 'o1', opcaoDetalhada: 1 }),
  ],
};

function sessao(mudancas: Partial<SessaoResposta> = {}): SessaoResposta {
  return {
    id: 's1',
    data: '2026-12-20',
    plano: 'Cena na capela.',
    resumo: null,
    personagensPresentes: [],
    versao: 4,
    atualizadaEm: '2026-12-20T23:00:00Z',
    ...mudancas,
  };
}

const MARCAR: PropostaResposta = {
  id: 'p1',
  conversaId: null,
  sessaoId: 's1',
  tipo: 'MarcarComoOcorrido',
  tipoDoElemento: null,
  nome: null,
  texto: 'O padre apareceu no mercado.',
  elementoId: 'e1',
  nomeDoElemento: 'Padre Anselmo',
  criadaEm: '',
  versao: 1,
};

describe('Encerramento', () => {
  let sessoes: Record<'obter' | 'resumir', ReturnType<typeof vi.fn>>;
  let mesas: { obter: ReturnType<typeof vi.fn> };
  let propostas: Record<'listar' | 'gerarDoEncerramento' | 'aprovar' | 'recusar', ReturnType<typeof vi.fn>>;

  async function renderizar(lida: SessaoResposta = sessao(), mesa: MesaResposta = MESA) {
    sessoes = {
      obter: vi.fn().mockResolvedValue(lida),
      resumir: vi.fn().mockImplementation((_c, _s, resumo: string) =>
        Promise.resolve(sessao({ resumo: resumo.trim() || null, versao: 5 })),
      ),
    };
    mesas = { obter: vi.fn().mockResolvedValue(mesa) };
    propostas = {
      listar: vi.fn().mockResolvedValue([]),
      gerarDoEncerramento: vi.fn().mockResolvedValue({ propostas: [MARCAR], descartadas: 0, avisos: [] }),
      aprovar: vi.fn().mockResolvedValue({ elementoId: 'e1' }),
      recusar: vi.fn().mockResolvedValue(undefined),
    };
    TestBed.configureTestingModule({
      imports: [Encerramento],
      providers: [
        provideRouter([]),
        { provide: SessoesDados, useValue: sessoes },
        { provide: MesaDados, useValue: mesas },
        { provide: PropostasDados, useValue: propostas },
      ],
    });
    const fixture = TestBed.createComponent(Encerramento);
    fixture.componentRef.setInput('campanhaId', 'c1');
    fixture.componentRef.setInput('sessaoId', 's1');
    await fixture.whenStable();
    return fixture;
  }

  function campo(tela: HTMLElement): HTMLTextAreaElement {
    return tela.querySelector<HTMLTextAreaElement>('textarea')!;
  }

  function digitar(alvo: HTMLTextAreaElement, valor: string) {
    alvo.value = valor;
    alvo.dispatchEvent(new Event('input'));
  }

  function enviar(tela: HTMLElement) {
    tela.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
  }

  it('mostra a sessão, quem esteve e o que foi pedido na Mesa, tudo como texto', async () => {
    const tela = (await renderizar()).nativeElement as HTMLElement;

    expect(tela.querySelector('h1')!.textContent).toBe('Encerrar a sessão de 20/12/2026');
    expect(tela.querySelector('.presencas')!.textContent).toBe('Estiveram: Lia, <b>Tomé</b>. Faltou: Vento.');
    expect(tela.querySelector('.lembretes-da-mesa .texto-do-mestre')!.textContent).toBe('O grupo foi ao mercado.');
    expect(tela.querySelector('.lembretes-da-mesa .dica')!.textContent).toBe('Detalhou: <i>Padre</i> às compras');
    expect(tela.querySelector('b, i')).toBeNull();
    expect(campo(tela).value).toBe('');
    expect(tela.querySelector('button[type="submit"]')!.textContent!.trim()).toBe('Encerrar a sessão');
  });

  it('sem nada na Mesa, não mostra o lembrete', async () => {
    const tela = (await renderizar(sessao(), { ...MESA, mensagens: [] })).nativeElement as HTMLElement;

    expect(tela.querySelector('.lembretes-da-mesa')).toBeNull();
  });

  it('encerra com o resumo e a versão lida, e passa a oferecer salvar', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    digitar(campo(tela), 'O grupo foi ao mercado e o guarda virou aliado.');
    enviar(tela);
    await fixture.whenStable();

    expect(sessoes.resumir).toHaveBeenCalledWith('c1', 's1', 'O grupo foi ao mercado e o guarda virou aliado.', 4);
    expect(tela.querySelector('[role="status"]')!.textContent).toBe('Sessão encerrada.');
    expect(tela.querySelector('button[type="submit"]')!.textContent!.trim()).toBe('Salvar o resumo');
  });

  it('abre com o resumo gravado e salva de novo com a versão nova', async () => {
    const fixture = await renderizar(sessao({ resumo: 'Já resumida.', versao: 4 }));
    const tela = fixture.nativeElement as HTMLElement;
    expect(campo(tela).value).toBe('Já resumida.');

    digitar(campo(tela), 'Primeira correção.');
    enviar(tela);
    await fixture.whenStable();
    digitar(campo(tela), 'Segunda correção.');
    enviar(tela);
    await fixture.whenStable();

    expect(sessoes.resumir).toHaveBeenLastCalledWith('c1', 's1', 'Segunda correção.', 5);
    expect(campo(tela).value).toBe('Segunda correção.');
  });

  it('apagar o resumo reabre a sessão', async () => {
    const fixture = await renderizar(sessao({ resumo: 'Já resumida.' }));
    const tela = fixture.nativeElement as HTMLElement;

    digitar(campo(tela), '  ');
    enviar(tela);
    await fixture.whenStable();

    expect(tela.querySelector('[role="status"]')!.textContent).toBe('Sessão reaberta.');
    expect(tela.querySelector('button[type="submit"]')!.textContent!.trim()).toBe('Encerrar a sessão');
  });

  it('resumo longo demais não vai para a API', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;

    digitar(campo(tela), 'a'.repeat(4_001));
    enviar(tela);
    await fixture.whenStable();

    expect(sessoes.resumir).not.toHaveBeenCalled();
    expect(tela.textContent).toContain('Resumo longo demais.');
  });

  it('no 409, mantém o texto digitado e mostra o erro', async () => {
    const fixture = await renderizar();
    const tela = fixture.nativeElement as HTMLElement;
    sessoes.resumir.mockRejectedValue(
      new HttpErrorResponse({ status: 409, error: { title: 'A sessão foi alterada em outra aba ou janela.' } }),
    );

    digitar(campo(tela), 'Meu resumo.');
    enviar(tela);
    await fixture.whenStable();

    expect(campo(tela).value).toBe('Meu resumo.');
    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('outra aba');
  });

  it('sessão de outro mestre ou inexistente avisa que não foi encontrada', async () => {
    mesas = { obter: vi.fn() };
    const fixture = await renderizarComErro();
    const tela = fixture.nativeElement as HTMLElement;

    expect(tela.querySelector('[role="alert"]')!.textContent).toBe('Sessão não encontrada.');
    expect(tela.querySelector('form')).toBeNull();
  });

  describe('propostas', () => {
    function gerar(tela: HTMLElement): HTMLButtonElement | undefined {
      return [...tela.querySelectorAll('button')].find((b) => b.textContent!.trim().startsWith('Gerar propostas'));
    }

    it('só a sessão encerrada oferece gerar propostas', async () => {
      const aberta = (await renderizar()).nativeElement as HTMLElement;
      expect(gerar(aberta)).toBeUndefined();
      expect(aberta.querySelector('app-propostas')).toBeNull();

      TestBed.resetTestingModule();
      const fechada = (await renderizar(sessao({ resumo: 'Já resumida.' }))).nativeElement as HTMLElement;
      expect(gerar(fechada)).toBeTruthy();
      expect(fechada.querySelector('app-propostas')).not.toBeNull();
    });

    it('encerrar a sessão já mostra o botão de gerar', async () => {
      const fixture = await renderizar();
      const tela = fixture.nativeElement as HTMLElement;

      digitar(campo(tela), 'O padre apareceu.');
      enviar(tela);
      await fixture.whenStable();

      expect(gerar(tela)).toBeTruthy();
    });

    it('gera, conta o que veio e o que foi ignorado, mostra os avisos e recarrega só as da sessão', async () => {
      const fixture = await renderizar(sessao({ resumo: 'Já resumida.' }));
      const tela = fixture.nativeElement as HTMLElement;
      propostas.gerarDoEncerramento.mockResolvedValue({
        propostas: [MARCAR],
        descartadas: 2,
        avisos: ['3 elementos ficaram fora da lista enviada à IA.'],
      });
      propostas.listar.mockResolvedValue([MARCAR, { ...MARCAR, id: 'p9', sessaoId: 'outra', nomeDoElemento: 'De outra sessão' }]);

      gerar(tela)!.click();
      await fixture.whenStable();

      expect(propostas.gerarDoEncerramento).toHaveBeenCalledWith('c1', 's1');
      expect(tela.querySelector('[role="status"]')!.textContent).toBe(
        '1 proposta nova, logo abaixo. 2 sugestões foram ignoradas por repetir o que já existe ou fugir do formato.',
      );
      expect(tela.querySelector('.aviso')!.textContent).toBe('3 elementos ficaram fora da lista enviada à IA.');
      expect(propostas.listar).toHaveBeenCalledTimes(2);
      expect([...tela.querySelectorAll('.tipo-da-proposta')].map((e) => e.textContent!.trim())).toEqual([
        'Marcar como ocorrido: Padre Anselmo',
      ]);
    });

    it('falha ao gerar aparece na seção', async () => {
      const fixture = await renderizar(sessao({ resumo: 'Já resumida.' }));
      const tela = fixture.nativeElement as HTMLElement;
      propostas.gerarDoEncerramento.mockRejectedValue(
        new HttpErrorResponse({ status: 503, error: { title: 'A IA local não respondeu.' } }),
      );

      gerar(tela)!.click();
      await fixture.whenStable();

      expect(tela.querySelector('[role="alert"]')!.textContent).toBe('A IA local não respondeu.');
      expect(gerar(tela)!.disabled).toBe(false);
    });
  });

  async function renderizarComErro() {
    const naoEncontrada = new HttpErrorResponse({ status: 404 });
    TestBed.configureTestingModule({
      imports: [Encerramento],
      providers: [
        provideRouter([]),
        { provide: SessoesDados, useValue: { obter: vi.fn().mockRejectedValue(naoEncontrada), resumir: vi.fn() } },
        { provide: MesaDados, useValue: { obter: vi.fn().mockRejectedValue(naoEncontrada) } },
      ],
    });
    const fixture = TestBed.createComponent(Encerramento);
    fixture.componentRef.setInput('campanhaId', 'c1');
    fixture.componentRef.setInput('sessaoId', 's1');
    await fixture.whenStable();
    return fixture;
  }
});
