using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Sessoes;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Encerramento;

/// <summary>Resumo da sessão (decisões 1 e 2 da fatia 7): com resumo, a sessão está encerrada.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class ResumoDaSessaoTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private static string Rota(Guid campanhaId, Guid sessaoId) => $"/api/campanhas/{campanhaId}/sessoes/{sessaoId}";

    [Fact]
    public async Task GravaOResumoEOEntregaNaListaENaSessao()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var personagem = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id);
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id, null, "Plano", personagem.Id);

        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, sessao.Id)}/resumo",
            new ResumoDaSessao { Resumo = "  O grupo foi ao mercado.\nO guarda virou aliado.  ", Versao = sessao.Versao },
            Cancelamento);
        var gravada = await resposta.Content.ReadFromJsonAsync<SessaoResposta>(ClienteApi.Json, Cancelamento);
        var lida = await mestre.Http.GetFromJsonAsync<SessaoResposta>(Rota(campanha.Id, sessao.Id), ClienteApi.Json, Cancelamento);
        var listada = Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("O grupo foi ao mercado.\nO guarda virou aliado.", gravada!.Resumo);
        Assert.Equal(gravada.Resumo, lida!.Resumo);
        Assert.Equal("Plano", lida.Plano);
        Assert.Equal([personagem.Id], lida.PersonagensPresentes);
        Assert.Equal(gravada.Resumo, listada.Resumo);
        Assert.Equal(gravada.Versao, listada.Versao);
    }

    [Fact]
    public async Task ResumoEmBrancoReabreASessao()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id);
        var encerrada = await ResumirComSucessoAsync(mestre, campanha.Id, sessao, "Aconteceu algo.");

        using var reabrir = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, sessao.Id)}/resumo", new ResumoDaSessao { Resumo = "   ", Versao = encerrada.Versao }, Cancelamento);

        Assert.Equal(HttpStatusCode.OK, reabrir.StatusCode);
        Assert.Null(Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!).Resumo);
    }

    [Fact]
    public async Task AlterarASessaoNaoApagaOResumo()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id, null, "Plano");
        var encerrada = await ResumirComSucessoAsync(mestre, campanha.Id, sessao, "Aconteceu algo.");

        using var alterar = await mestre.Http.PutAsJsonAsync(
            Rota(campanha.Id, sessao.Id),
            new AlteracaoDaSessao { Data = sessao.Data, Plano = "Plano novo", Versao = encerrada.Versao },
            Cancelamento);
        var lida = Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!);

        Assert.Equal(HttpStatusCode.OK, alterar.StatusCode);
        Assert.Equal("Plano novo", lida.Plano);
        Assert.Equal("Aconteceu algo.", lida.Resumo);
    }

    [Fact]
    public async Task VersaoAntigaRecebe409SemMudarOResumo()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id);
        await ResumirComSucessoAsync(mestre, campanha.Id, sessao, "Da primeira aba.");

        using var segunda = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, sessao.Id)}/resumo", new ResumoDaSessao { Resumo = "Da segunda aba.", Versao = sessao.Versao }, Cancelamento);

        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Equal("Da primeira aba.", Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!).Resumo);
    }

    [Fact]
    public async Task ResumoLongoDemaisERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id);

        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, sessao.Id)}/resumo",
            new ResumoDaSessao { Resumo = new string('a', Sessao.TamanhoMaximoResumo + 1), Versao = sessao.Versao },
            Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Null(Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!).Resumo);
    }

    [Fact]
    public async Task SessaoSoEResumidaELidaPelaSuaCampanha()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync("Campanha 1");
        var outra = await mestre.CriarCampanhaComSucessoAsync("Campanha 2");
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id);

        using var resumir = await mestre.Http.PutAsJsonAsync(
            $"{Rota(outra.Id, sessao.Id)}/resumo", new ResumoDaSessao { Resumo = "Trocado", Versao = sessao.Versao }, Cancelamento);
        using var ler = await mestre.Http.GetAsync(new Uri(Rota(outra.Id, sessao.Id), UriKind.Relative), Cancelamento);

        Assert.Equal(HttpStatusCode.NotFound, resumir.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ler.StatusCode);
        Assert.Null(Assert.Single((await mestre.ListarSessoesAsync(campanha.Id))!).Resumo);
    }

    [Fact]
    public async Task OutroMestreNaoLeNemResume()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var campanha = await dono.CriarCampanhaComSucessoAsync();
        var sessao = await dono.CriarSessaoComSucessoAsync(campanha.Id);
        await ResumirComSucessoAsync(dono, campanha.Id, sessao, "Segredo do mestre");

        using var ler = await outro.Http.GetAsync(new Uri(Rota(campanha.Id, sessao.Id), UriKind.Relative), Cancelamento);
        using var resumir = await outro.Http.PutAsJsonAsync(
            $"{Rota(campanha.Id, sessao.Id)}/resumo", new ResumoDaSessao { Resumo = "Trocado", Versao = sessao.Versao }, Cancelamento);

        Assert.Equal(HttpStatusCode.NotFound, ler.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, resumir.StatusCode);
        Assert.Equal("Segredo do mestre", Assert.Single((await dono.ListarSessoesAsync(campanha.Id))!).Resumo);
    }

    private static async Task<SessaoResposta> ResumirComSucessoAsync(ClienteApi mestre, Guid campanhaId, SessaoResposta sessao, string resumo)
    {
        using var resposta = await mestre.Http.PutAsJsonAsync(
            $"{Rota(campanhaId, sessao.Id)}/resumo", new ResumoDaSessao { Resumo = resumo, Versao = sessao.Versao }, Cancelamento);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<SessaoResposta>(ClienteApi.Json, Cancelamento))!;
    }
}
