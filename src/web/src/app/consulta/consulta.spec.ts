import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { CampanhasDados } from '../campanhas/campanhas-dados';
import { Consulta } from './consulta';
import { ConsultaDados, ErroDaConsulta, EventoDaConsulta, FonteDaResposta } from './consulta-dados';

const FONTES: FonteDaResposta[] = [
  { numero: 1, livroId: 'livro-1', livro: 'Livro de regras', pagina: 12, paginaImpressa: null, texto: 'O ritual dura uma noite.', lidaPorOcr: true },
  { numero: 2, livroId: 'livro-1', livro: 'Livro de regras', pagina: 40, paginaImpressa: '38', texto: 'Outro trecho.', lidaPorOcr: false },
];

describe('Consulta', () => {
  let roteiro: EventoDaConsulta[];
  let falha: Error | null;
  let dados: { perguntar: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    roteiro = [
      { tipo: 'fontes', fontes: FONTES },
      { tipo: 'texto', pedaco: 'Dura uma noite ' },
      { tipo: 'texto', pedaco: '[1]. Inventado [7].' },
      { tipo: 'fim', citadas: [1] },
    ];
    falha = null;
    dados = {
      perguntar: vi.fn().mockImplementation(async function* () {
        if (falha) {
          throw falha;
        }
        yield* roteiro;
      }),
    };
    TestBed.configureTestingModule({
      imports: [Consulta],
      providers: [
        provideRouter([]),
        { provide: ConsultaDados, useValue: dados },
        {
          provide: CampanhasDados,
          useValue: {
            listar: vi.fn().mockResolvedValue([
              { id: 'campanha-1', nome: 'Vale sombrio', sistema: null, edicao: null, quantidadeDeLivros: 1, atualizadaEm: '' },
            ]),
          },
        },
      ],
    });
  });

  async function perguntar(pergunta: string, campanha?: string) {
    const fixture = TestBed.createComponent(Consulta);
    if (campanha) {
      fixture.componentRef.setInput('campanha', campanha);
    }
    await fixture.whenStable();
    const campo = fixture.nativeElement.querySelector('textarea') as HTMLTextAreaElement;
    campo.value = pergunta;
    campo.dispatchEvent(new Event('input'));
    (fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    // O for await consome o gerador em várias voltas da fila de microtarefas.
    await new Promise((pronto) => setTimeout(pronto));
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('mostra a resposta com citações clicáveis e as páginas de origem', async () => {
    const tela = await perguntar('  Quanto dura o ritual?  ');

    expect(dados.perguntar).toHaveBeenCalledWith('Quanto dura o ritual?', null, expect.any(AbortSignal));
    expect(tela.querySelector('.texto-da-resposta')!.textContent).toBe('Dura uma noite [1]. Inventado [7].');
    // Só [1] vira botão: não existe fonte 7.
    expect([...tela.querySelectorAll('.citacao')].map((b) => b.textContent)).toEqual(['[1]']);

    const fontes = [...tela.querySelectorAll<HTMLElement>('.fonte')];
    expect(fontes.map((f) => f.dataset['citada'])).toEqual(['true', 'false']);
    expect(fontes[0].textContent).toContain('p. 12 do PDF');
    expect(fontes[1].textContent).toContain('(impressa 38)');
    expect(fontes[0].querySelector('a[target="_blank"]')!.getAttribute('href')).toBe(
      '/api/livros/livro-1/arquivo#page=12',
    );
    expect(fontes[0].querySelector('a:not([target])')!.getAttribute('href')).toBe('/livros/livro-1?pagina=12');
  });

  it('fonte de página lida por OCR pede para conferir no PDF', async () => {
    const tela = await perguntar('Quanto dura o ritual?');
    const fontes = [...tela.querySelectorAll<HTMLElement>('.fonte')];

    expect(fontes[0].textContent).toContain('Página lida por OCR');
    expect(fontes[1].textContent).not.toContain('OCR');
  });

  it('mostra as regras da casa consideradas depois das páginas, fechadas, como texto e com o escopo', async () => {
    roteiro.splice(1, 0, {
      tipo: 'regras',
      regras: [
        { id: 'r1', texto: 'Rituais duram metade.', campanhaId: null },
        { id: 'r2', texto: '<b>Sem</b> rituais.', campanhaId: 'campanha-1' },
      ],
    });

    const tela = await perguntar('Quanto dura o ritual?');

    const bloco = tela.querySelector<HTMLDetailsElement>('.fontes details.regras-consideradas')!;
    expect(bloco.open).toBe(false);
    expect(bloco.querySelector('summary')!.textContent).toBe('Regras da casa consideradas (2)');
    expect(tela.querySelector('.fonte')!.compareDocumentPosition(bloco) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    const regras = [...bloco.querySelectorAll('.regra')];
    expect(regras.map((r) => r.querySelector('.selo')!.textContent)).toEqual(['Biblioteca', 'Campanha']);
    expect(regras[1].querySelector('.texto-da-regra')!.textContent).toBe('<b>Sem</b> rituais.');
    expect(bloco.querySelector('b')).toBeNull();
  });

  it('sem regras da casa, não mostra a seção', async () => {
    const tela = await perguntar('Quanto dura o ritual?');

    expect(tela.querySelector('.regras-consideradas')).toBeNull();
  });

  it('pergunta na campanha da URL, que aparece escolhida', async () => {
    roteiro = [
      { tipo: 'fontes', fontes: [] },
      { tipo: 'aviso', mensagem: 'Esta campanha ainda não tem livros escolhidos.' },
      { tipo: 'texto', pedaco: 'Não encontrei nada sobre isso nos seus livros.' },
      { tipo: 'fim', citadas: [] },
    ];

    const tela = await perguntar('Pergunta', 'campanha-1');

    expect(dados.perguntar).toHaveBeenCalledWith('Pergunta', 'campanha-1', expect.any(AbortSignal));
    const opcoes = [...tela.querySelectorAll('option')];
    expect(opcoes.map((o) => o.textContent!.trim())).toEqual(['Todos os livros', 'Campanha: Vale sombrio']);
    expect(opcoes[1].selected).toBe(true);
    expect(tela.querySelector('.aviso')!.textContent).toContain('não tem livros');
    // Sem trechos numa campanha, o caminho é conferir os livros dela, não a biblioteca.
    expect(tela.querySelector('.fontes .vazio a')!.getAttribute('href')).toBe('/campanhas/campanha-1');
  });

  it('trocar a campanha muda a URL', async () => {
    const fixture = TestBed.createComponent(Consulta);
    await fixture.whenStable();
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const seletor = fixture.nativeElement.querySelector('select') as HTMLSelectElement;

    seletor.value = 'campanha-1';
    seletor.dispatchEvent(new Event('change'));
    seletor.value = '';
    seletor.dispatchEvent(new Event('change'));

    expect(navegar).toHaveBeenNthCalledWith(1, [], { queryParams: { campanha: 'campanha-1' }, queryParamsHandling: 'merge' });
    expect(navegar).toHaveBeenNthCalledWith(2, [], { queryParams: { campanha: null }, queryParamsHandling: 'merge' });
  });

  it('mostra o trecho como texto, nunca como HTML', async () => {
    roteiro = [
      { tipo: 'fontes', fontes: [{ ...FONTES[0], texto: '<img src=x onerror=alert(1)> Regra' }] },
      { tipo: 'texto', pedaco: '<b>negrito</b>' },
      { tipo: 'fim', citadas: [] },
    ];

    const tela = await perguntar('Pergunta');

    expect(tela.querySelector('img')).toBeNull();
    expect(tela.querySelector('.texto-da-resposta b')).toBeNull();
    expect(tela.querySelector('.trecho')!.textContent).toContain('<img src=x');
  });

  it('sem trechos, avisa e leva à biblioteca', async () => {
    roteiro = [
      { tipo: 'fontes', fontes: [] },
      { tipo: 'texto', pedaco: 'Não encontrei nada sobre isso nos seus livros.' },
      { tipo: 'fim', citadas: [] },
    ];

    const tela = await perguntar('Pergunta');

    expect(tela.querySelector('.fontes .vazio')!.textContent).toContain('biblioteca');
  });

  it('erro antes do fluxo aparece como alerta', async () => {
    falha = new ErroDaConsulta('A IA local não respondeu. Confira se o Ollama está aberto.');

    const tela = await perguntar('Pergunta');

    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('Ollama');
  });

  it('erro no meio do fluxo mantém o texto parcial e mostra o alerta', async () => {
    roteiro = [
      { tipo: 'fontes', fontes: FONTES },
      { tipo: 'texto', pedaco: 'Começo da resposta' },
      { tipo: 'erro', mensagem: 'A IA local parou de responder no meio. Tente de novo.' },
    ];

    const tela = await perguntar('Pergunta');

    expect(tela.querySelector('.texto-da-resposta')!.textContent).toBe('Começo da resposta');
    expect(tela.querySelector('[role="alert"]')!.textContent).toContain('parou de responder');
  });

  it('pergunta vazia não chega à API', async () => {
    const tela = await perguntar('   ');

    expect(dados.perguntar).not.toHaveBeenCalled();
    expect(tela.textContent).toContain('Escreva a pergunta.');
  });
});
