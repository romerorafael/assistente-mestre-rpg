import { TestBed } from '@angular/core/testing';
import { Api } from '../api/api';
import { ConsultaDados, ErroDaConsulta, EventoDaConsulta, mensagemDoErro } from './consulta-dados';

function respostaSse(texto: string): Response {
  return new Response(texto, { status: 200, headers: { 'Content-Type': 'text/event-stream' } });
}

describe('ConsultaDados', () => {
  let dados: ConsultaDados;
  let buscar: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [{ provide: Api, useValue: { invoke: vi.fn().mockResolvedValue(undefined) } }],
    });
    dados = TestBed.inject(ConsultaDados);
    buscar = vi.fn();
    vi.stubGlobal('fetch', buscar);
    document.cookie = 'XSRF-TOKEN=token%20de%20teste; path=/';
  });

  afterEach(() => vi.unstubAllGlobals());

  async function eventos(pergunta = 'Quanto dura?', campanhaId: string | null = null): Promise<EventoDaConsulta[]> {
    const lidos: EventoDaConsulta[] = [];
    for await (const evento of dados.perguntar(pergunta, campanhaId, new AbortController().signal)) {
      lidos.push(evento);
    }
    return lidos;
  }

  it('envia a pergunta com o token CSRF e converte os eventos', async () => {
    const fonte = { numero: 1, livroId: 'l1', livro: 'Livro', pagina: 3, paginaImpressa: null, texto: 'Trecho' };
    const regra = { id: 'r1', texto: 'Rituais duram metade.', campanhaId: null };
    buscar.mockResolvedValue(
      respostaSse(
        `event: fontes\ndata: ${JSON.stringify([fonte])}\n\n` +
          `event: regras\ndata: ${JSON.stringify([regra])}\n\n` +
          'event: aviso\ndata: "1 livro(s) ainda em preparação"\n\n' +
          'event: texto\ndata: "Dura uma noite [1]."\n\n' +
          'event: fim\ndata: {"citadas":[1]}\n\n',
      ),
    );

    const lidos = await eventos();

    const [endereco, opcoes] = buscar.mock.calls[0] as [string, RequestInit];
    expect(endereco).toBe('/api/consulta/resposta');
    expect(opcoes.method).toBe('POST');
    expect((opcoes.headers as Record<string, string>)['X-XSRF-TOKEN']).toBe('token de teste');
    expect(opcoes.body).toBe(JSON.stringify({ pergunta: 'Quanto dura?', campanhaId: null }));
    expect(lidos).toEqual([
      { tipo: 'fontes', fontes: [fonte] },
      { tipo: 'regras', regras: [regra] },
      { tipo: 'aviso', mensagem: '1 livro(s) ainda em preparação' },
      { tipo: 'texto', pedaco: 'Dura uma noite [1].' },
      { tipo: 'fim', citadas: [1] },
    ]);
  });

  it('envia a campanha escolhida', async () => {
    buscar.mockResolvedValue(respostaSse('event: fim\ndata: {"citadas":[]}\n\n'));

    await eventos('Quanto dura?', 'campanha-1');

    const [, opcoes] = buscar.mock.calls[0] as [string, RequestInit];
    expect(opcoes.body).toBe(JSON.stringify({ pergunta: 'Quanto dura?', campanhaId: 'campanha-1' }));
  });

  it('falha antes do fluxo vira ErroDaConsulta com a mensagem da API', async () => {
    buscar.mockResolvedValue(
      new Response(JSON.stringify({ title: 'A IA local não respondeu.' }), { status: 503 }),
    );

    await expect(eventos()).rejects.toThrow(new ErroDaConsulta('A IA local não respondeu.'));
  });
});

describe('mensagemDoErro', () => {
  it('usa o erro do campo, o título ou uma mensagem genérica', async () => {
    const validacao = new Response(JSON.stringify({ title: 'Dados inválidos.', errors: { Pergunta: ['Escreva a pergunta.'] } }), {
      status: 400,
    });

    expect(await mensagemDoErro(validacao)).toBe('Escreva a pergunta.');
    expect(await mensagemDoErro(new Response('', { status: 401 }))).toBe('Sua sessão expirou. Entre de novo.');
    expect(await mensagemDoErro(new Response('sem json', { status: 502 }))).toBe('Não foi possível consultar (erro 502).');
  });
});
