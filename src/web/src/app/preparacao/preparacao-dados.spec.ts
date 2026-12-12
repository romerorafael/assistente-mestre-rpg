import { TestBed } from '@angular/core/testing';
import { Api } from '../api/api';
import { EventoDaConversa, PreparacaoDados, tituloDoPedido } from './preparacao-dados';

describe('PreparacaoDados', () => {
  let dados: PreparacaoDados;
  let buscar: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [{ provide: Api, useValue: { invoke: vi.fn().mockResolvedValue(undefined) } }],
    });
    dados = TestBed.inject(PreparacaoDados);
    buscar = vi.fn();
    vi.stubGlobal('fetch', buscar);
    document.cookie = 'XSRF-TOKEN=token; path=/';
  });

  afterEach(() => vi.unstubAllGlobals());

  it('envia a mensagem para a conversa e converte os eventos', async () => {
    const mestre = { id: 'm1', papel: 'Mestre', texto: 'Ideias?', situacao: 'Completa', criadaEm: '', fontes: [] };
    const fonte = { numero: 1, livroId: 'l1', livro: 'Livro', pagina: 3, paginaImpressa: null, texto: 'Trecho' };
    buscar.mockResolvedValue(
      new Response(
        `event: mestre\ndata: ${JSON.stringify(mestre)}\n\n` +
          `event: fontes\ndata: ${JSON.stringify([fonte])}\n\n` +
          'event: avisos\ndata: ["Campo cortado."]\n\n' +
          'event: texto\ndata: "Sugestão: [1]"\n\n' +
          'event: fim\ndata: {"mensagemId":"m2","citadas":[1]}\n\n',
        { status: 200 },
      ),
    );

    const lidos: EventoDaConversa[] = [];
    for await (const evento of dados.enviar('c 1', 'v1', 'Ideias?', new AbortController().signal)) {
      lidos.push(evento);
    }

    const [endereco, opcoes] = buscar.mock.calls[0] as [string, RequestInit];
    expect(endereco).toBe('/api/campanhas/c%201/conversas/v1/mensagens');
    expect(JSON.parse(opcoes.body as string)).toEqual({ texto: 'Ideias?' });
    expect(lidos).toEqual([
      { tipo: 'mestre', mensagem: mestre },
      { tipo: 'fontes', fontes: [{ ...fonte, citada: false }] },
      { tipo: 'avisos', avisos: ['Campo cortado.'] },
      { tipo: 'texto', pedaco: 'Sugestão: [1]' },
      { tipo: 'fim', mensagemId: 'm2', citadas: [1] },
    ]);
  });

  it('título do pedido: curto fica igual, longo corta numa palavra', () => {
    expect(tituloDoPedido('  Ideias   para a\ntorre  ')).toBe('Ideias para a torre');
    const longo = 'Crie uma história troncal para a campanha na serra com três facções em guerra pelo vale';
    const titulo = tituloDoPedido(longo);
    expect(titulo.length).toBeLessThanOrEqual(60);
    expect(titulo.endsWith('…')).toBe(true);
    expect(longo.startsWith(titulo.slice(0, -1))).toBe(true);
    expect(titulo.at(-2)).not.toBe(' ');
  });
});
