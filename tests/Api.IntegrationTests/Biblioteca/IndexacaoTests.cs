using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssistenteMestre.Api.IntegrationTests.Biblioteca;

/// <summary>Trechos e vetores criados em segundo plano, com a IA falsa no lugar do Ollama.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class IndexacaoTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LivroProcessadoFicaProntoComTrechosSoDasPaginasComTexto()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var pdf = PdfDeTeste.Criar(PdfDeTeste.TextoPadrao, null, "Segunda regra: o ritual dura uma noite inteira.");

        var enviado = await mestre.EnviarLivroComSucessoAsync(pdf);
        var detalhe = await mestre.EsperarIndexacaoAsync(enviado.Id);
        var trechos = await TrechosAsync(enviado.Id);

        Assert.True(detalhe.Livro.ProntoParaConsulta);
        Assert.Null(detalhe.Livro.ErroDaIndexacao);
        Assert.Equal(2, detalhe.Livro.TotalTrechos);
        Assert.Equal(2, detalhe.Livro.TrechosIndexados);
        Assert.Equal([1, 3], trechos.Select(t => t.Pagina));
        Assert.All(trechos, t =>
        {
            Assert.True(t.TemVetor);
            Assert.True(t.TemPalavras);
            Assert.Equal("portuguese", t.Dicionario);
        });
    }

    [Fact]
    public async Task ComAIaDesligadaOLivroEsperaEContinuaDepois()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        api.Vetores.Disponivel = false;
        try
        {
            var enviado = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
            await mestre.EsperarProcessamentoAsync(enviado.Id);
            var chamadas = api.Vetores.Chamadas;
            await EsperarAsync(() => api.Vetores.Chamadas > chamadas); // tentou e não conseguiu

            var esperando = (await mestre.ObterLivroAsync(enviado.Id))!.Livro;
            Assert.False(esperando.ProntoParaConsulta);
            Assert.Null(esperando.ErroDaIndexacao); // IA desligada é passageira, não erro do livro
            Assert.Equal(1, esperando.TotalTrechos);
            Assert.Equal(0, esperando.TrechosIndexados);

            api.Vetores.Disponivel = true;
            var pronto = await mestre.EsperarIndexacaoAsync(enviado.Id);
            Assert.True(pronto.Livro.ProntoParaConsulta);
        }
        finally
        {
            api.Vetores.Disponivel = true;
        }
    }

    [Fact]
    public async Task TrocarOModeloDeVetoresIndexaDeNovo()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var enviado = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        await mestre.EsperarIndexacaoAsync(enviado.Id);
        var modeloOriginal = api.Vetores.Modelo;

        api.Vetores.Modelo = "falso-2";
        try
        {
            // Com outro modelo, os vetores antigos não servem: o livro deixa de estar pronto
            // e volta a ficar pronto quando for indexado de novo.
            Assert.False((await mestre.ObterLivroAsync(enviado.Id))!.Livro.ProntoParaConsulta);
            var detalhe = await mestre.EsperarIndexacaoAsync(enviado.Id);

            Assert.True(detalhe.Livro.ProntoParaConsulta);
            Assert.Equal("falso-2", await ModeloDoLivroAsync(enviado.Id));
        }
        finally
        {
            api.Vetores.Modelo = modeloOriginal;
        }
    }

    [Fact]
    public async Task ExcluirOLivroApagaOsTrechos()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var enviado = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        await mestre.EsperarIndexacaoAsync(enviado.Id);

        using var exclusao = await mestre.Http.DeleteAsync(new Uri($"/api/livros/{enviado.Id}", UriKind.Relative), Cancelamento);

        exclusao.EnsureSuccessStatusCode();
        Assert.Empty(await TrechosAsync(enviado.Id));
    }

    private sealed record TrechoNoBanco(int Pagina, string Dicionario, bool TemVetor, bool TemPalavras);

    private async Task<List<TrechoNoBanco>> TrechosAsync(Guid livroId)
    {
        await using var escopo = api.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Trechos
            .Where(t => t.LivroId == livroId)
            .OrderBy(t => t.Pagina).ThenBy(t => t.Ordem)
            .Select(t => new TrechoNoBanco(t.Pagina, t.Dicionario, t.Vetor != null, t.Palavras != null))
            .ToListAsync(Cancelamento);
    }

    private async Task<string?> ModeloDoLivroAsync(Guid livroId)
    {
        await using var escopo = api.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Livros.Where(l => l.Id == livroId).Select(l => l.ModeloDosVetores).SingleAsync(Cancelamento);
    }

    private static async Task EsperarAsync(Func<bool> condicao)
    {
        var limite = DateTime.UtcNow.AddSeconds(15);
        while (!condicao())
        {
            if (DateTime.UtcNow > limite)
            {
                throw new TimeoutException("A condição não foi atendida em 15 s.");
            }

            await Task.Delay(50, Cancelamento);
        }
    }
}
