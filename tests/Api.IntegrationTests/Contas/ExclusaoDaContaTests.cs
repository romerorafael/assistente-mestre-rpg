using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.Features.RegrasDaCasa;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;

namespace AssistenteMestre.Api.IntegrationTests.Contas;

[Collection(ColecaoApi.Nome)]
public sealed class ExclusaoDaContaTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> ExcluirContaAsync(ClienteApi mestre, string senha) =>
        mestre.Http.PostAsJsonAsync("/api/contas/exclusao", new ExclusaoDaContaRequisicao(senha), Cancelamento);

    private static async Task<Guid> IdDoMestreAsync(ClienteApi mestre) =>
        (await mestre.Http.GetFromJsonAsync<UsuarioResposta>("/api/contas/eu", ClienteApi.Json, Cancelamento))!.Id;

    private string PastaDoMestre(Guid mestreId) => Path.Combine(api.PastaArquivos.FullName, mestreId.ToString("N"));

    [Fact]
    public async Task ExcluiTudoDoMestreNoBancoENoDiscoEEncerraASessao()
    {
        var email = ApiFactory.EmailUnico();
        using var mestre = await api.CriarMestreLogadoAsync(email);
        var mestreId = await IdDoMestreAsync(mestre);
        var livro = await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar("O ritual de purificacao limpa a lamina corrompida."));
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.DefinirLivrosComSucessoAsync(campanha.Id, livro.Id);
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id);
        (await mestre.Http.PostAsJsonAsync("/api/regras-da-casa", new NovaRegraDaCasa("Regra"), Cancelamento)).EnsureSuccessStatusCode();
        Assert.True(Directory.Exists(PastaDoMestre(mestreId)));

        using var resposta = await ExcluirContaAsync(mestre, ApiFactory.SenhaPadrao);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.False(Directory.Exists(PastaDoMestre(mestreId)));
        Assert.Equal(0, await api.ContarAsync(db => db.Users.Count(u => u.Id == mestreId)));
        Assert.Equal(0, await api.ContarAsync(db => db.Livros.Count(l => l.MestreId == mestreId)));
        Assert.Equal(0, await api.ContarAsync(db => db.Paginas.Count(p => p.LivroId == livro.Id)));
        Assert.Equal(0, await api.ContarAsync(db => db.Trechos.Count(t => t.LivroId == livro.Id)));
        Assert.Equal(0, await api.ContarAsync(db => db.Campanhas.Count(c => c.MestreId == mestreId)));
        Assert.Equal(0, await api.ContarAsync(db => db.Personagens.Count(p => p.CampanhaId == campanha.Id)));
        Assert.Equal(0, await api.ContarAsync(db => db.RegrasDaCasa.Count(r => r.MestreId == mestreId)));
        Assert.Equal(0, await api.ContarAsync(db => db.Convites.Count(c => c.Email == email)));

        // A sessão acabou e a conta não entra mais.
        using var eu = await mestre.ObterUsuarioAtualAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, eu.StatusCode);
        using var entrar = await mestre.EntrarAsync(email, ApiFactory.SenhaPadrao);
        Assert.Equal(HttpStatusCode.Unauthorized, entrar.StatusCode);
    }

    [Fact]
    public async Task SenhaErradaNaoExcluiNada()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var mestreId = await IdDoMestreAsync(mestre);
        await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));

        using var resposta = await ExcluirContaAsync(mestre, "senha errada");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(1, await api.ContarAsync(db => db.Users.Count(u => u.Id == mestreId)));
        Assert.True(Directory.Exists(PastaDoMestre(mestreId)));
        using var eu = await mestre.ObterUsuarioAtualAsync();
        Assert.Equal(HttpStatusCode.OK, eu.StatusCode);
    }

    [Fact]
    public async Task TentativasErradasBloqueiamComoNoLogin()
    {
        using var mestre = await api.CriarMestreLogadoAsync();

        HttpStatusCode ultima = default;
        for (var i = 0; i < 6; i++)
        {
            using var resposta = await ExcluirContaAsync(mestre, "senha errada");
            ultima = resposta.StatusCode;
        }

        // Bloqueada, nem a senha certa exclui.
        using var comASenhaCerta = await ExcluirContaAsync(mestre, ApiFactory.SenhaPadrao);
        Assert.Equal(HttpStatusCode.TooManyRequests, ultima);
        Assert.Equal(HttpStatusCode.TooManyRequests, comASenhaCerta.StatusCode);
    }

    [Fact]
    public async Task NaoTocaNaContaNemNosArquivosDeOutroMestre()
    {
        using var excluido = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var outroId = await IdDoMestreAsync(outro);
        var livroDoOutro = await outro.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        await outro.CriarCampanhaComSucessoAsync();

        (await ExcluirContaAsync(excluido, ApiFactory.SenhaPadrao)).EnsureSuccessStatusCode();

        Assert.True(Directory.Exists(PastaDoMestre(outroId)));
        Assert.NotNull(await outro.ObterLivroAsync(livroDoOutro.Id));
        Assert.Equal(1, await api.ContarAsync(db => db.Campanhas.Count(c => c.MestreId == outroId)));
    }

    [Fact]
    public async Task SemTokenCsrfOuSemLoginERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var mestreId = await IdDoMestreAsync(mestre);
        using var semCsrf = api.CriarClienteSemCsrf(mestre);
        using var anonimo = api.CriarCliente();
        await anonimo.PrepararCsrfAsync();

        using var respostaSemCsrf = await semCsrf.PostAsJsonAsync(
            "/api/contas/exclusao", new ExclusaoDaContaRequisicao(ApiFactory.SenhaPadrao), Cancelamento);
        using var respostaAnonima = await ExcluirContaAsync(anonimo, ApiFactory.SenhaPadrao);

        Assert.Equal(HttpStatusCode.BadRequest, respostaSemCsrf.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, respostaAnonima.StatusCode);
        Assert.Equal(1, await api.ContarAsync(db => db.Users.Count(u => u.Id == mestreId)));
    }

    [Fact]
    public async Task LivroInformaAsCampanhasQueOUsamEExcluirTiraDelas()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        var outroLivro = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao), "Outro livro");
        var sem = await mestre.CriarCampanhaComSucessoAsync("Com outro livro");
        await mestre.DefinirLivrosComSucessoAsync(sem.Id, outroLivro.Id);
        var zeta = await mestre.CriarCampanhaComSucessoAsync("Zeta");
        var alfa = await mestre.CriarCampanhaComSucessoAsync("Alfa");
        await mestre.DefinirLivrosComSucessoAsync(zeta.Id, livro.Id);
        await mestre.DefinirLivrosComSucessoAsync(alfa.Id, livro.Id);

        var campanhas = (await mestre.Http.GetFromJsonAsync<CampanhaQueUsaOLivro[]>(
            $"/api/livros/{livro.Id}/campanhas", ClienteApi.Json, Cancelamento))!;
        using var doOutro = await outro.Http.GetAsync(new Uri($"/api/livros/{livro.Id}/campanhas", UriKind.Relative), Cancelamento);
        (await mestre.Http.DeleteAsync(new Uri($"/api/livros/{livro.Id}", UriKind.Relative), Cancelamento)).EnsureSuccessStatusCode();

        Assert.Equal(["Alfa", "Zeta"], campanhas.Select(c => c.Nome));
        Assert.DoesNotContain(campanhas, c => c.Id == sem.Id);
        Assert.Equal(HttpStatusCode.NotFound, doOutro.StatusCode);
        Assert.Empty((await mestre.ObterCampanhaAsync(alfa.Id))!.Livros);
        Assert.Single((await mestre.ObterCampanhaAsync(sem.Id))!.Livros);
    }
}
