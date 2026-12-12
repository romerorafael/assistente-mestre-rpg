using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Sessoes;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Sessoes;

[Collection(ColecaoApi.Nome)]
public sealed class SessoesTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CriaComDataPlanoEPresentes()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var presente = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id, "Presente");
        await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id, "Ausente");

        using var resposta = await mestre.CriarSessaoAsync(campanha.Id, new DadosDaSessao
        {
            Data = new DateOnly(2026, 12, 20),
            Plano = "  Cena na igreja\nO padre esconde algo  ",
            PersonagensPresentes = [presente.Id, presente.Id], // repetido conta uma vez
        });
        var criada = await resposta.Content.ReadFromJsonAsync<SessaoResposta>(ClienteApi.Json, Cancelamento);
        var lida = Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!);

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.Equal("Cena na igreja\nO padre esconde algo", criada!.Plano);
        Assert.Equal(new DateOnly(2026, 12, 20), lida.Data);
        Assert.Equal([presente.Id], lida.PersonagensPresentes);
    }

    [Fact]
    public async Task DataVaiNoJsonSemHorario()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 20));

        var json = await mestre.Http.GetStringAsync(new Uri($"/api/campanhas/{campanha.Id}/sessoes", UriKind.Relative), Cancelamento);

        Assert.Contains("\"data\":\"2026-12-20\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListaDaMaisRecenteParaAMaisAntiga()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 6), "Primeira");
        await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 20), "Terceira");
        await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 13), "Segunda");

        var sessoes = (await mestre.ListarSessoesAsync(campanha.Id))!;

        Assert.Equal(["Terceira", "Segunda", "Primeira"], sessoes.Select(s => s.Plano));
    }

    [Fact]
    public async Task AlteraDataPlanoEPresencas()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var a = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id, "A");
        var b = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id, "B");
        var c = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id, "C");
        var criada = await mestre.CriarSessaoComSucessoAsync(campanha.Id, null, "Plano", a.Id, b.Id);

        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/sessoes/{criada.Id}",
            new AlteracaoDaSessao
            {
                Data = new DateOnly(2026, 12, 27), Plano = "   ", PersonagensPresentes = [b.Id, c.Id], Versao = criada.Versao,
            },
            Cancelamento);
        var lida = Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(new DateOnly(2026, 12, 27), lida.Data);
        Assert.Null(lida.Plano);
        Assert.Equal(new[] { b.Id, c.Id }.Order(), lida.PersonagensPresentes.Order());
        Assert.NotEqual(criada.Versao, lida.Versao);
    }

    [Fact]
    public async Task VersaoAntigaRecebe409SemMudarAsPresencas()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var a = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id, "A");
        var b = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id, "B");
        var criada = await mestre.CriarSessaoComSucessoAsync(campanha.Id, null, "Plano");
        AlteracaoDaSessao Alteracao(string plano, Guid presente) =>
            new() { Data = criada.Data, Plano = plano, PersonagensPresentes = [presente], Versao = criada.Versao };

        using var primeira = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/sessoes/{criada.Id}", Alteracao("Da primeira aba", a.Id), Cancelamento);
        using var segunda = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/sessoes/{criada.Id}", Alteracao("Da segunda aba", b.Id), Cancelamento);
        var lida = Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!);

        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("Da primeira aba", lida.Plano);
        Assert.Equal([a.Id], lida.PersonagensPresentes);
    }

    [Fact]
    public async Task PersonagemDeOutraCampanhaERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 1");
        var outra = await mestre.CriarCampanhaComSucessoAsync("Campanha 2");
        var jogador = await mestre.CriarJogadorComSucessoAsync(outra.Id);
        var deOutra = await mestre.CriarPersonagemComSucessoAsync(outra.Id, jogador.Id);

        using var criar = await mestre.CriarSessaoAsync(campanha.Id, new DadosDaSessao
        {
            Data = new DateOnly(2026, 12, 20), PersonagensPresentes = [deOutra.Id],
        });
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id);
        using var alterar = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/sessoes/{sessao.Id}",
            new AlteracaoDaSessao { Data = sessao.Data, PersonagensPresentes = [deOutra.Id], Versao = sessao.Versao },
            Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, criar.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, alterar.StatusCode);
        Assert.Empty(Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!).PersonagensPresentes);
    }

    [Fact]
    public async Task SessaoSoEAlteradaPelaSuaCampanha()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 1");
        var outra = await mestre.CriarCampanhaComSucessoAsync("Campanha 2");
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id, null, "Original");

        using var alterar = await mestre.Http.PutAsJsonAsync(
            $"/api/campanhas/{outra.Id}/sessoes/{sessao.Id}",
            new AlteracaoDaSessao { Data = sessao.Data, Plano = "Trocado", Versao = sessao.Versao },
            Cancelamento);
        using var excluir = await mestre.Http.DeleteAsync(
            new Uri($"/api/campanhas/{outra.Id}/sessoes/{sessao.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.NotFound, alterar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, excluir.StatusCode);
        Assert.Equal("Original", Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!).Plano);
    }

    [Fact]
    public async Task OutroMestreNaoVeNaoCriaNaoAlteraENaoExclui()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var campanha = await dono.CriarCampanhaComSucessoAsync();
        var sessao = await dono.CriarSessaoComSucessoAsync(campanha.Id, null, "Segredo do mestre");
        var base_ = $"/api/campanhas/{campanha.Id}/sessoes";

        using var criar = await outro.CriarSessaoAsync(campanha.Id, new DadosDaSessao { Data = new DateOnly(2026, 12, 20) });
        using var alterar = await outro.Http.PutAsJsonAsync(
            $"{base_}/{sessao.Id}", new AlteracaoDaSessao { Data = sessao.Data, Plano = "Trocado", Versao = sessao.Versao }, Cancelamento);
        using var excluir = await outro.Http.DeleteAsync(new Uri($"{base_}/{sessao.Id}", UriKind.Relative), Cancelamento);

        Assert.Null(await outro.ListarSessoesAsync(campanha.Id));
        Assert.All([criar, alterar, excluir], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal("Segredo do mestre", Assert.Single((await dono.ListarSessoesAsync(campanha.Id))!).Plano);
    }

    [Fact]
    public async Task ExcluiASessaoESuasPresencas()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var personagem = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id);
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id, null, null, personagem.Id);

        using var excluir = await mestre.Http.DeleteAsync(
            new Uri($"/api/campanhas/{campanha.Id}/sessoes/{sessao.Id}", UriKind.Relative), Cancelamento);
        using var deNovo = await mestre.Http.DeleteAsync(
            new Uri($"/api/campanhas/{campanha.Id}/sessoes/{sessao.Id}", UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.NoContent, excluir.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deNovo.StatusCode);
        Assert.Equal(0, await api.ContarAsync(db => db.PresencasNasSessoes.Count(p => p.SessaoId == sessao.Id)));
    }

    [Fact]
    public async Task ExcluirOPersonagemOTiraDaSessao()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var personagem = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id);
        await mestre.CriarSessaoComSucessoAsync(campanha.Id, null, "Plano", personagem.Id);

        (await mestre.Http.DeleteAsync(
                new Uri($"/api/campanhas/{campanha.Id}/personagens/{personagem.Id}", UriKind.Relative), Cancelamento))
            .EnsureSuccessStatusCode();
        var sessao = Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!);

        Assert.Equal("Plano", sessao.Plano);
        Assert.Empty(sessao.PersonagensPresentes);
    }

    [Fact]
    public async Task ExcluirACampanhaExcluiAsSessoes()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.CriarSessaoComSucessoAsync(campanha.Id);

        (await mestre.Http.DeleteAsync(new Uri($"/api/campanhas/{campanha.Id}", UriKind.Relative), Cancelamento))
            .EnsureSuccessStatusCode();

        Assert.Equal(0, await api.ContarAsync(db => db.Sessoes.Count(s => s.CampanhaId == campanha.Id)));
    }

    [Theory]
    [InlineData("""{"plano":"Sem data"}""")]
    [InlineData("""{"data":"20/12/2026"}""")]
    [InlineData("""{"data":"2026-12-20","personagensPresentes":["nao-e-guid"]}""")]
    public async Task DadosInvalidosSaoRecusados(string corpo)
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();

        using var conteudo = new StringContent(corpo, System.Text.Encoding.UTF8, "application/json");
        using var resposta = await mestre.Http.PostAsync(
            new Uri($"/api/campanhas/{campanha.Id}/sessoes", UriKind.Relative), conteudo, Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await mestre.ListarSessoesAsync(campanha.Id))!);
    }

    [Fact]
    public async Task PlanoLongoDemaisERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();

        using var resposta = await mestre.CriarSessaoAsync(campanha.Id, new DadosDaSessao
        {
            Data = new DateOnly(2026, 12, 20), Plano = new string('a', Sessao.TamanhoMaximoPlano + 1),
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
            $"/api/campanhas/{campanha.Id}/sessoes", new DadosDaSessao { Data = new DateOnly(2026, 12, 20) }, Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await mestre.ListarSessoesAsync(campanha.Id))!);
    }
}
