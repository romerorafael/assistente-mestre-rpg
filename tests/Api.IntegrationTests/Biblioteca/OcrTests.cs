using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;

namespace AssistenteMestre.Api.IntegrationTests.Biblioteca;

/// <summary>OCR das páginas sem texto no processamento (fatia 8, ADR 0018), com o OCR falso.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class OcrTests(ApiFactory api)
{
    private const string Pagina1 = "Primeira pagina escaneada: o ritual de purificacao leva uma noite.";
    private const string Pagina2 = "Segunda pagina escaneada: a criatura teme o fogo e a prata.";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> LerPorOcrAsync(ClienteApi mestre, Guid livroId) =>
        mestre.Http.PostAsync(new Uri($"/api/livros/{livroId}/ocr", UriKind.Relative), null, Cancelamento);

    [Fact]
    public async Task LivroEscaneadoELidoPorOcrEEntraNaConsulta()
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        var enviado = await mestre.EnviarLivroComSucessoAsync(EscaneadoDeTeste.Criar(Pagina1, Pagina2, null));
        var detalhe = await mestre.EsperarIndexacaoAsync(enviado.Id);
        var pagina2 = await mestre.Http.GetFromJsonAsync<PaginaResposta>(
            $"/api/livros/{enviado.Id}/paginas/2", ClienteApi.Json, Cancelamento);
        var trechos = await mestre.BuscarTrechosComSucessoAsync("criatura teme o fogo");

        Assert.True(detalhe.Livro.ProntoParaConsulta);
        Assert.Equal((2, 2), (detalhe.Livro.PaginasParaOcr, detalhe.Livro.PaginasLidasPorOcr));
        Assert.Equal([3], detalhe.NumerosSemTexto); // a ilustração continua sem texto
        Assert.False(detalhe.Livro.PareceEscaneado);
        Assert.Null(detalhe.Livro.AvisoDoOcr);
        Assert.Equal(Pagina2, pagina2!.Texto);
        Assert.True(pagina2.LidaPorOcr);
        Assert.Contains(trechos, t => t.LivroId == enviado.Id && t.Pagina == 2 && t.LidaPorOcr);
    }

    [Fact]
    public async Task IdiomaSemPacoteAvisaEDepoisLerPorOcrLeAsPaginas()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        api.Ocr.FalhaFixa = FalhaDoOcr.IdiomaSemPacote;
        LivroDetalheResposta semPacote;
        try
        {
            var enviado = await mestre.EnviarLivroComSucessoAsync(EscaneadoDeTeste.Criar(Pagina1, Pagina2));
            semPacote = await mestre.EsperarProcessamentoAsync(enviado.Id);
        }
        finally
        {
            api.Ocr.FalhaFixa = null;
        }

        // O mestre instalou o pacote do idioma e pede para ler de novo.
        using var pedido = await LerPorOcrAsync(mestre, semPacote.Livro.Id);
        var devolvido = await pedido.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<LivroResposta>(ClienteApi.Json, Cancelamento);
        var lido = await mestre.EsperarProcessamentoAsync(semPacote.Livro.Id);

        Assert.Contains("pacote de OCR do idioma pt-BR", semPacote.Livro.AvisoDoOcr, StringComparison.Ordinal);
        Assert.True(semPacote.Livro.PareceEscaneado);
        Assert.True(semPacote.Livro.PodeLerPorOcr);
        Assert.Equal(SituacaoLivro.Pendente, devolvido!.Situacao);
        Assert.Equal(0, lido.Livro.PaginasSemTexto);
        Assert.Equal(2, lido.Livro.PaginasLidasPorOcr);
        Assert.Null(lido.Livro.AvisoDoOcr);
        Assert.False(lido.Livro.PodeLerPorOcr);
    }

    [Fact]
    public async Task LerPorOcrRecusaLivroSemPaginasSemTextoELivroDeOutroMestre()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var comTexto = await dono.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        await dono.EsperarProcessamentoAsync(comTexto.Id);
        var escaneado = await dono.EnviarLivroComSucessoAsync(EscaneadoDeTeste.Criar((string?)null));
        await dono.EsperarProcessamentoAsync(escaneado.Id);

        using var semPaginas = await LerPorOcrAsync(dono, comTexto.Id);
        using var deOutro = await LerPorOcrAsync(outro, escaneado.Id);
        using var semToken = await api.CriarClienteSemCsrf(dono)
            .PostAsync(new Uri($"/api/livros/{escaneado.Id}/ocr", UriKind.Relative), null, Cancelamento);

        Assert.Equal(HttpStatusCode.Conflict, semPaginas.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deOutro.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, semToken.StatusCode);
        Assert.Equal(SituacaoLivro.Concluido, (await dono.ObterLivroAsync(escaneado.Id))!.Livro.Situacao);
    }

    [Fact]
    public async Task CitacaoDePaginaLidaPorOcrVemMarcadaNaConsultaENaConversaGuardada()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroProntoAsync(EscaneadoDeTeste.Criar(Pagina1));
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.DefinirLivrosComSucessoAsync(campanha.Id, livro.Id);
        var conversa = await mestre.CriarConversaComSucessoAsync(campanha.Id);

        var (respostaDaConsulta, eventos) = await mestre.PerguntarAsync("ritual de purificacao", campanha.Id);
        respostaDaConsulta.Dispose();
        var (respostaDaConversa, _) = await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ritual de purificacao");
        respostaDaConversa.Dispose();
        var guardada = (await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!;

        var fonteDaConsulta = Assert.Single(eventos[0].Ler<FonteDaResposta[]>());
        Assert.True(fonteDaConsulta.LidaPorOcr);
        Assert.True(Assert.Single(guardada.Mensagens[1].Fontes).LidaPorOcr);
    }
}
