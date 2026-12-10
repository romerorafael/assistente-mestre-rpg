using System.Net;
using System.Net.Http.Json;
using System.Text;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AssistenteMestre.Api.IntegrationTests.Biblioteca;

[Collection(ColecaoApi.Nome)]
public sealed class BibliotecaTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EnvioEProcessadoComTextoPorPagina()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var pdf = PdfDeTeste.Criar(PdfDeTeste.TextoPadrao, null, "Segunda regra: o ritual dura uma noite inteira.");

        var enviado = await mestre.EnviarLivroComSucessoAsync(pdf);
        var detalhe = await mestre.EsperarProcessamentoAsync(enviado.Id);
        var pagina3 = await mestre.Http.GetFromJsonAsync<PaginaResposta>(
            $"/api/livros/{enviado.Id}/paginas/3", ClienteApi.Json, Cancelamento);

        Assert.Equal(SituacaoLivro.Pendente, enviado.Situacao);
        Assert.Equal(SituacaoLivro.Concluido, detalhe.Livro.Situacao);
        Assert.Equal(3, detalhe.Livro.TotalPaginas);
        Assert.Equal(1, detalhe.Livro.PaginasSemTexto);
        Assert.Equal([2], detalhe.NumerosSemTexto);
        Assert.False(detalhe.Livro.PareceEscaneado);
        Assert.Equal("teste.pdf", detalhe.Livro.NomeArquivo);
        Assert.Contains("o ritual dura uma noite", pagina3!.Texto, StringComparison.Ordinal);
        Assert.True(pagina3.TemTexto);
        Assert.Null(pagina3.NumeroImpresso);
        Assert.Equal(3, pagina3.TotalPaginas);
    }

    [Fact]
    public async Task DonoAbreOPdfOriginalEOutroMestreNao()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var pdf = PdfDeTeste.Criar(PdfDeTeste.TextoPadrao);
        var livro = await dono.EnviarLivroComSucessoAsync(pdf);

        using var doDono = await dono.Http.GetAsync(new Uri($"/api/livros/{livro.Id}/arquivo", UriKind.Relative), Cancelamento);
        using var doOutro = await outro.Http.GetAsync(new Uri($"/api/livros/{livro.Id}/arquivo", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.OK, doDono.StatusCode);
        Assert.Equal("application/pdf", doDono.Content.Headers.ContentType?.MediaType);
        Assert.Null(doDono.Content.Headers.ContentDisposition); // abre no navegador, não baixa
        Assert.Contains("no-store", doDono.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(pdf, await doDono.Content.ReadAsByteArrayAsync(Cancelamento));
        Assert.Equal(HttpStatusCode.NotFound, doOutro.StatusCode);
    }

    [Fact]
    public async Task PdfOriginalAceitaLeituraPorPartes()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        var pdf = PdfDeTeste.Criar(PdfDeTeste.TextoPadrao);
        var livro = await dono.EnviarLivroComSucessoAsync(pdf);
        using var pedido = new HttpRequestMessage(HttpMethod.Get, $"/api/livros/{livro.Id}/arquivo");
        pedido.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 4);

        using var resposta = await dono.Http.SendAsync(pedido, Cancelamento);

        Assert.Equal(HttpStatusCode.PartialContent, resposta.StatusCode);
        Assert.Equal("%PDF-"u8.ToArray(), await resposta.Content.ReadAsByteArrayAsync(Cancelamento));
    }

    [Fact]
    public async Task PdfComMaioriaDasPaginasSemTextoPareceEscaneado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        var enviado = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(null, null, PdfDeTeste.TextoPadrao));
        var detalhe = await mestre.EsperarProcessamentoAsync(enviado.Id);

        Assert.True(detalhe.Livro.PareceEscaneado);
        Assert.Equal([1, 2], detalhe.NumerosSemTexto);
    }

    [Fact]
    public async Task PdfCorrompidoTerminaComErroLegivel()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var corrompido = Encoding.ASCII.GetBytes("%PDF-1.7\nconteudo que nao e um PDF de verdade");

        var enviado = await mestre.EnviarLivroComSucessoAsync(corrompido);
        var detalhe = await mestre.EsperarProcessamentoAsync(enviado.Id);

        Assert.Equal(SituacaoLivro.Falhou, detalhe.Livro.Situacao);
        Assert.Equal("O arquivo não pôde ser lido como PDF.", detalhe.Livro.Erro);
    }

    [Fact]
    public async Task OutroMestreNaoVeNemExcluiOLivro()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var livro = await dono.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        await dono.EsperarProcessamentoAsync(livro.Id);

        var listaDoOutro = await outro.Http.GetFromJsonAsync<LivroResposta[]>("/api/livros", ClienteApi.Json, Cancelamento);
        using var detalhe = await outro.Http.GetAsync(new Uri($"/api/livros/{livro.Id}", UriKind.Relative), Cancelamento);
        using var pagina = await outro.Http.GetAsync(new Uri($"/api/livros/{livro.Id}/paginas/1", UriKind.Relative), Cancelamento);
        using var exclusao = await outro.Http.DeleteAsync(new Uri($"/api/livros/{livro.Id}", UriKind.Relative), Cancelamento);

        Assert.Empty(listaDoOutro!);
        Assert.Equal(HttpStatusCode.NotFound, detalhe.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, pagina.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, exclusao.StatusCode);
        Assert.NotNull(await dono.ObterLivroAsync(livro.Id));
    }

    [Fact]
    public async Task SemLoginRecebe401()
    {
        using var anonimo = api.CriarCliente();

        using var lista = await anonimo.Http.GetAsync(new Uri("/api/livros", UriKind.Relative), Cancelamento);
        await anonimo.PrepararCsrfAsync();
        using var envio = await anonimo.EnviarLivroAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));

        Assert.Equal(HttpStatusCode.Unauthorized, lista.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, envio.StatusCode);
    }

    [Fact]
    public async Task EnvioEExclusaoSemTokenCsrfSaoRecusados()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        using var semCsrf = api.CriarClienteSemCsrf(mestre); // logado, mas sem o cabeçalho X-XSRF-TOKEN
        using var formulario = new MultipartFormDataContent
        {
            { new ByteArrayContent(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao)), "arquivo", "teste.pdf" },
            { new StringContent("Livro"), "titulo" },
            { new StringContent("pt-BR"), "idioma" },
        };

        using var envio = await semCsrf.PostAsync(new Uri("/api/livros", UriKind.Relative), formulario, Cancelamento);
        using var exclusao = await semCsrf.DeleteAsync(new Uri($"/api/livros/{livro.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, envio.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, exclusao.StatusCode);
        Assert.Contains("Token de segurança", await envio.Content.ReadAsStringAsync(Cancelamento), StringComparison.Ordinal);
        Assert.Single(await mestre.Http.GetFromJsonAsync<LivroResposta[]>("/api/livros", ClienteApi.Json, Cancelamento) ?? []);
    }

    [Fact]
    public async Task ArquivoQueNaoEPdfERecusadoNoEnvio()
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        using var resposta = await mestre.EnviarLivroAsync(Encoding.UTF8.GetBytes("<html>não sou um PDF</html>"));
        var problema = await resposta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(["O arquivo não é um PDF."], problema!.Errors["Arquivo"]);
        Assert.Empty(await mestre.Http.GetFromJsonAsync<LivroResposta[]>("/api/livros", ClienteApi.Json, Cancelamento) ?? []);
    }

    [Fact]
    public async Task ArquivoAcimaDoLimiteERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var grande = new byte[ApiFactory.TamanhoMaximoBytes + 1];
        "%PDF-1.7"u8.CopyTo(grande);

        using var resposta = await mestre.EnviarLivroAsync(grande);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Theory]
    [InlineData("", "pt-BR", "Titulo")]
    [InlineData("Livro", "português", "Idioma")]
    public async Task CamposInvalidosSaoRecusados(string titulo, string idioma, string campo)
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        using var resposta = await mestre.EnviarLivroAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao), titulo, idioma: idioma);
        var problema = await resposta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains(problema!.Errors.Keys, k => k.Equals(campo, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task LimiteDeLivrosPorMestre()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var pdf = PdfDeTeste.Criar(PdfDeTeste.TextoPadrao);
        for (var i = 0; i < 10; i++)
        {
            await mestre.EnviarLivroComSucessoAsync(pdf);
        }

        using var decimoPrimeiro = await mestre.EnviarLivroAsync(pdf);

        Assert.Equal(HttpStatusCode.Conflict, decimoPrimeiro.StatusCode);
    }

    [Fact]
    public async Task ExcluirRemoveLivroPaginasEArquivo()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        await mestre.EsperarProcessamentoAsync(livro.Id);
        var arquivo = CaminhoDoArquivo(livro.Id);
        Assert.True(File.Exists(arquivo));

        using var exclusao = await mestre.Http.DeleteAsync(new Uri($"/api/livros/{livro.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.NoContent, exclusao.StatusCode);
        Assert.Null(await mestre.ObterLivroAsync(livro.Id));
        Assert.False(File.Exists(arquivo));
        await using var escopo = api.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Paginas.AnyAsync(p => p.LivroId == livro.Id, Cancelamento));
    }

    [Fact]
    public async Task LivroInterrompidoPorReinicioEProcessadoAoIniciar()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livro = await InserirNoBancoAsync(mestre, SituacaoLivro.Processando, tentativas: 1);

        // Um segundo host com o mesmo banco simula a API reiniciando.
        await using var reiniciada = api.WithWebHostBuilder(_ => { });
        reiniciada.CreateClient().Dispose(); // força o início do host e do processador

        var detalhe = await mestre.EsperarProcessamentoAsync(livro);
        Assert.Equal(SituacaoLivro.Concluido, detalhe.Livro.Situacao);
    }

    [Fact]
    public async Task LivroQueEsgotouAsTentativasFalha()
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        var livro = await InserirNoBancoAsync(mestre, SituacaoLivro.Pendente, tentativas: Livro.MaximoDeTentativas);
        var detalhe = await mestre.EsperarProcessamentoAsync(livro);

        Assert.Equal(SituacaoLivro.Falhou, detalhe.Livro.Situacao);
        Assert.StartsWith("O processamento foi interrompido várias vezes", detalhe.Livro.Erro, StringComparison.Ordinal);
    }

    private string CaminhoDoArquivo(Guid livroId) =>
        Directory.GetFiles(api.PastaArquivos.FullName, $"{livroId:N}.pdf", SearchOption.AllDirectories).SingleOrDefault()
        ?? Path.Combine(api.PastaArquivos.FullName, "inexistente.pdf");

    /// <summary>Grava um livro direto no banco, numa situação escolhida, com o arquivo no disco.</summary>
    private async Task<Guid> InserirNoBancoAsync(ClienteApi mestre, SituacaoLivro situacao, int tentativas)
    {
        var eu = await mestre.Http.GetFromJsonAsync<UsuarioResposta>("/api/contas/eu", Cancelamento);
        await using var escopo = api.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var arquivos = escopo.ServiceProvider.GetRequiredService<IArmazenamentoDeArquivos>();
        var pdf = PdfDeTeste.Criar(PdfDeTeste.TextoPadrao);
        var livro = Livro.Criar(eu!.Id, "Livro", null, null, "pt-BR", "teste.pdf", pdf.Length, DateTimeOffset.UtcNow);
        await arquivos.SalvarAsync(livro.ChaveDoArquivo, new MemoryStream(pdf), Cancelamento);

        db.Livros.Add(livro);
        // Os setters são privados: o EF consegue preenchê-los sem abrir a entidade.
        db.Entry(livro).Property(l => l.Situacao).CurrentValue = situacao;
        db.Entry(livro).Property(l => l.Tentativas).CurrentValue = tentativas;
        await db.SaveChangesAsync(Cancelamento);
        return livro.Id;
    }
}
