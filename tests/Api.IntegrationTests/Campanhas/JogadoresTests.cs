using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Campanhas;

[Collection(ColecaoApi.Nome)]
public sealed class JogadoresTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CadastraJogadoresComOsSeusPersonagens()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var ana = await mestre.CriarJogadorComSucessoAsync(campanha.Id, "  Ana  ");
        var bia = await mestre.CriarJogadorComSucessoAsync(campanha.Id, "Bia");
        await mestre.CriarPersonagemComSucessoAsync(campanha.Id, ana.Id, "Garra Lunar");
        await mestre.CriarPersonagemComSucessoAsync(campanha.Id, ana.Id, "Segundo personagem");

        var jogadores = (await mestre.ListarJogadoresAsync(campanha.Id))!;

        Assert.Equal(["Ana", "Bia"], jogadores.Select(j => j.Nome));
        Assert.Equal(["Garra Lunar", "Segundo personagem"], jogadores[0].Personagens.Select(p => p.Nome));
        Assert.Empty(jogadores[1].Personagens);
        Assert.Equal(bia.Id, jogadores[1].Id);
    }

    [Fact]
    public async Task AlteraOPersonagemETrocaDeJogador()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var ana = await mestre.CriarJogadorComSucessoAsync(campanha.Id, "Ana");
        var bia = await mestre.CriarJogadorComSucessoAsync(campanha.Id, "Bia");
        var criado = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, ana.Id);

        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/personagens/{criado.Id}",
            new AlteracaoDoPersonagem
            {
                JogadorId = bia.Id, Nome = "Novo nome", Ficha = "Forca 3\nVontade 5", Historia = "  ", Versao = criado.Versao,
            },
            Cancelamento);
        var alterado = await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<PersonagemResposta>(ClienteApi.Json, Cancelamento);
        var lido = await mestre.Http.GetFromJsonAsync<PersonagemResposta>(
            $"/api/campanhas/{campanha.Id}/personagens/{criado.Id}", ClienteApi.Json, Cancelamento);

        Assert.Equal("Bia", alterado!.Jogador);
        Assert.Equal("Forca 3\nVontade 5", lido!.Ficha); // quebras de linha preservadas
        Assert.Null(lido.Historia);
        Assert.NotEqual(criado.Versao, lido.Versao);
    }

    [Fact]
    public async Task VersaoAntigaDoPersonagemRecebe409()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var criado = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id);
        AlteracaoDoPersonagem Alteracao(string ficha) =>
            new() { JogadorId = jogador.Id, Nome = criado.Nome, Ficha = ficha, Versao = criado.Versao };

        using var primeira = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/personagens/{criado.Id}", Alteracao("Ficha da primeira aba"), Cancelamento);
        using var segunda = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/personagens/{criado.Id}", Alteracao("Ficha da segunda aba"), Cancelamento);

        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
    }

    [Fact]
    public async Task JogadorDeOutraCampanhaNaoRecebePersonagem()
    {
        // Mesmo mestre, outra campanha: o id existe, mas não pertence a esta campanha.
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 1");
        var outraCampanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 2");
        var jogadorDaOutra = await mestre.CriarJogadorComSucessoAsync(outraCampanha.Id);

        using var resposta = await mestre.CriarPersonagemAsync(
            campanha.Id, new DadosDoPersonagem { JogadorId = jogadorDaOutra.Id, Nome = "Intruso" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await mestre.ListarJogadoresAsync(outraCampanha.Id))![0].Personagens);
    }

    [Fact]
    public async Task PersonagemSoEAcessadoPelaSuaCampanha()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 1");
        var outraCampanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 2");
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var personagem = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id);

        using var resposta = await mestre.Http.GetAsync(
            new Uri($"/api/campanhas/{outraCampanha.Id}/personagens/{personagem.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact]
    public async Task OutroMestreNaoVeNaoCriaNaoAlteraENaoExclui()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var campanha = await dono.CriarCampanhaComSucessoAsync();
        var jogador = await dono.CriarJogadorComSucessoAsync(campanha.Id, "Ana");
        var personagem = await dono.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id);
        var base_ = $"/api/campanhas/{campanha.Id}";

        using var criarJogador = await outro.Http.PostAsJsonAsync($"{base_}/jogadores", new JogadorRequisicao("Intruso"), Cancelamento);
        using var renomear = await outro.Http.PutAsJsonAsync($"{base_}/jogadores/{jogador.Id}", new JogadorRequisicao("Trocado"), Cancelamento);
        using var criarPersonagem = await outro.CriarPersonagemAsync(campanha.Id, new DadosDoPersonagem { JogadorId = jogador.Id, Nome = "Intruso" });
        using var lerPersonagem = await outro.Http.GetAsync(new Uri($"{base_}/personagens/{personagem.Id}", UriKind.Relative), Cancelamento);
        using var alterar = await outro.Http.PutAsJsonAsync(
            $"{base_}/personagens/{personagem.Id}",
            new AlteracaoDoPersonagem { JogadorId = jogador.Id, Nome = "Trocado", Versao = personagem.Versao },
            Cancelamento);
        using var excluirPersonagem = await outro.Http.DeleteAsync(new Uri($"{base_}/personagens/{personagem.Id}", UriKind.Relative), Cancelamento);
        using var excluirJogador = await outro.Http.DeleteAsync(new Uri($"{base_}/jogadores/{jogador.Id}", UriKind.Relative), Cancelamento);

        Assert.Null(await outro.ListarJogadoresAsync(campanha.Id));
        Assert.All(
            [criarJogador, renomear, criarPersonagem, lerPersonagem, alterar, excluirPersonagem, excluirJogador],
            r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        var intacto = Assert.Single((await dono.ListarJogadoresAsync(campanha.Id))!);
        Assert.Equal("Ana", intacto.Nome);
        Assert.Equal(personagem.Nome, Assert.Single(intacto.Personagens).Nome);
    }

    [Fact]
    public async Task ExcluirOJogadorExcluiOsPersonagensDele()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var personagem = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id);

        (await mestre.Http.DeleteAsync(new Uri($"/api/campanhas/{campanha.Id}/jogadores/{jogador.Id}", UriKind.Relative), Cancelamento))
            .EnsureSuccessStatusCode();
        using var lido = await mestre.Http.GetAsync(
            new Uri($"/api/campanhas/{campanha.Id}/personagens/{personagem.Id}", UriKind.Relative), Cancelamento);

        Assert.Empty((await mestre.ListarJogadoresAsync(campanha.Id))!);
        Assert.Equal(HttpStatusCode.NotFound, lido.StatusCode);
    }

    [Fact]
    public async Task ExcluirACampanhaExcluiJogadoresEPersonagens()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id);

        (await mestre.Http.DeleteAsync(new Uri($"/api/campanhas/{campanha.Id}", UriKind.Relative), Cancelamento))
            .EnsureSuccessStatusCode();

        Assert.Null(await mestre.ListarJogadoresAsync(campanha.Id));
        Assert.Equal(0, await api.ContarAsync(db => db.Personagens.Count(p => p.CampanhaId == campanha.Id)));
        Assert.Equal(0, await api.ContarAsync(db => db.Jogadores.Count(j => j.CampanhaId == campanha.Id)));
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("")]
    public async Task NomeObrigatorio(string nome)
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);

        using var semNomeJogador = await mestre.Http.PostAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/jogadores", new JogadorRequisicao(nome), Cancelamento);
        using var semNomePersonagem = await mestre.CriarPersonagemAsync(
            campanha.Id, new DadosDoPersonagem { JogadorId = jogador.Id, Nome = nome });

        Assert.Equal(HttpStatusCode.BadRequest, semNomeJogador.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, semNomePersonagem.StatusCode);
    }

    [Fact]
    public async Task FichaLongaDemaisERecusada()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);

        using var resposta = await mestre.CriarPersonagemAsync(campanha.Id, new DadosDoPersonagem
        {
            JogadorId = jogador.Id, Nome = "Personagem", Ficha = new string('a', Personagem.TamanhoMaximoFicha + 1),
        });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task SemTokenCsrfERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        using var semCsrf = api.CriarClienteSemCsrf(mestre);

        using var resposta = await semCsrf.PostAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/jogadores", new JogadorRequisicao("Ana"), Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await mestre.ListarJogadoresAsync(campanha.Id))!);
    }
}
