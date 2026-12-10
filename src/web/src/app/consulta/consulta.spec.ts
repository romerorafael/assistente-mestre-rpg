import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Consulta } from './consulta';
import { ConsultaDados, ErroDaConsulta, EventoDaConsulta, FonteDaResposta } from './consulta-dados';

const FONTES: FonteDaResposta[] = [
  { numero: 1, livroId: 'livro-1', livro: 'Livro de regras', pagina: 12, paginaImpressa: null, texto: 'O ritual dura uma noite.' },
  { numero: 2, livroId: 'livro-1', livro: 'Livro de regras', pagina: 40, paginaImpressa: '38', texto: 'Outro trecho.' },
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
      providers: [provideRouter([]), { provide: ConsultaDados, useValue: dados }],
    });
  });

  async function perguntar(pergunta: string) {
    const fixture = TestBed.createComponent(Consulta);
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

    expect(dados.perguntar).toHaveBeenCalledWith('Quanto dura o ritual?', expect.any(AbortSignal));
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
