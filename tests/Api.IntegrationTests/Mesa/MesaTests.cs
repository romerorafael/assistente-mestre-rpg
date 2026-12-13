using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Mesa;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Features.Sessoes;
using AssistenteMestre.Api.Infraestrutura.Ia;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Mesa;

/// <summary>A Mesa (ADR 0016), com o modelo falso devolvendo as opções e o detalhe.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class MesaTests(ApiFactory api) : IDisposable
{
    private const string TresOpcoes = """
        {"opcoes":[
          {"titulo":"Ladrão na feira","resumo":"Um ladrão leva a chave da capela e foge pelo mercado."},
          {"titulo":"Encontro com o padre","resumo":"O padre faz compras e deixa escapar um segredo."},
          {"titulo":"Guarda desconfiado","resumo":"Um guarda segue o grupo até a saída do mercado."}
        ]}
        """;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public void Dispose() => api.Modelo.Restaurar();

    /// <summary>Mestre com campanha, dois personagens (um ausente) e uma sessão com plano.</summary>
    private async Task<(ClienteApi Mestre, CampanhaResposta Campanha, SessaoResposta Sessao)> PrepararAsync()
    {
        var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        var presente = await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id, "Lia");
        await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id, "Vento");
        var sessao = await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 20), "Cena na capela.", presente.Id);
        return (mestre, campanha, sessao);
    }

    private static string Base(Guid campanhaId, Guid sessaoId) => $"/api/campanhas/{campanhaId}/sessoes/{sessaoId}/mesa";

    private static async Task<(HttpResponseMessage Resposta, OpcoesGeradas? Geradas)> PedirAsync(
        ClienteApi mestre, Guid campanhaId, Guid sessaoId, string texto = "O grupo foi ao mercado em vez da capela.")
    {
        var resposta = await mestre.Http.PostAsJsonAsync($"{Base(campanhaId, sessaoId)}/pedidos", new PedidoDaMesa(texto), Cancelamento);
        var geradas = resposta.IsSuccessStatusCode
            ? await resposta.Content.ReadFromJsonAsync<OpcoesGeradas>(ClienteApi.Json, Cancelamento)
            : null;
        return (resposta, geradas);
    }

    private static async Task<MesaResposta?> ObterAsync(ClienteApi mestre, Guid campanhaId, Guid sessaoId)
    {
        using var resposta = await mestre.Http.GetAsync(new Uri(Base(campanhaId, sessaoId), UriKind.Relative), Cancelamento);
        return resposta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<MesaResposta>(ClienteApi.Json, Cancelamento);
    }

    private static async Task<(HttpResponseMessage Resposta, List<ClienteApi.EventoSse> Eventos)> DetalharAsync(
        ClienteApi mestre, Guid campanhaId, Guid sessaoId, Guid mensagemId, int indice)
    {
        var resposta = await mestre.Http.PostAsync(
            new Uri($"{Base(campanhaId, sessaoId)}/opcoes/{mensagemId}/{indice}/detalhe", UriKind.Relative), null, Cancelamento);
        var eventos = new List<ClienteApi.EventoSse>();
        if (resposta.IsSuccessStatusCode)
        {
            await using var corpo = await resposta.Content.ReadAsStreamAsync(Cancelamento);
            await foreach (var item in SseParser.Create(corpo).EnumerateAsync(Cancelamento))
            {
                eventos.Add(new ClienteApi.EventoSse(item.EventType, item.Data));
            }
        }

        return (resposta, eventos);
    }

    [Fact]
    public async Task SemPedidosMostraASessaoComPresentesEAusentes()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;

        var mesa = (await ObterAsync(mestre, campanha.Id, sessao.Id))!;

        Assert.Equal(new DateOnly(2026, 12, 20), mesa.Sessao.Data);
        Assert.Equal("Cena na capela.", mesa.Sessao.Plano);
        Assert.Equal(["Lia"], mesa.Sessao.Presentes);
        Assert.Equal(["Vento"], mesa.Sessao.Ausentes);
        Assert.Empty(mesa.Mensagens);
    }

    [Fact]
    public async Task PedidoDevolveEGuardaAsOpcoes()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.Json = TresOpcoes;

        var (resposta, geradas) = await PedirAsync(mestre, campanha.Id, sessao.Id);
        using (resposta)
        {
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        }

        Assert.Equal("O grupo foi ao mercado em vez da capela.", geradas!.Pedido.Texto);
        Assert.Equal(["Ladrão na feira", "Encontro com o padre", "Guarda desconfiado"], geradas.Opcoes.Opcoes!.Select(o => o.Titulo));
        var mesa = (await ObterAsync(mestre, campanha.Id, sessao.Id))!;
        Assert.Equal([PapelNaConversa.Mestre, PapelNaConversa.Assistente], mesa.Mensagens.Select(m => m.Papel));
        Assert.Equal(geradas.Opcoes.Opcoes, mesa.Mensagens[1].Opcoes);
        Assert.StartsWith("1. Ladrão na feira: ", mesa.Mensagens[1].Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OContextoTemPlanoAusentesESemTrechosDosLivros()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.Json = TresOpcoes;

        (await PedirAsync(mestre, campanha.Id, sessao.Id)).Resposta.Dispose();
        var usuario = api.Modelo.UltimasMensagens!.Single(m => m.Papel == PapelNoChat.Usuario).Conteudo;

        Assert.Contains("<plano>\nCena na capela.\n</plano>", usuario, StringComparison.Ordinal);
        Assert.Contains("Personagens presentes: Lia\n", usuario, StringComparison.Ordinal);
        Assert.Contains("Personagens ausentes: Vento\n", usuario, StringComparison.Ordinal);
        Assert.DoesNotContain("<trechos>", usuario, StringComparison.Ordinal);
        Assert.Equal("2h", api.Modelo.UltimoManterCarregado); // decisão 7: o modelo fica carregado no jogo
    }

    [Fact]
    public async Task OContextoTemOResumoDaUltimaSessaoJogadaAntesDestaNaMesmaCampanha()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        var anterior = await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 6));
        await mestre.ResumirSessaoComSucessoAsync(campanha.Id, anterior, "RESUMO-ANTIGO");
        var ultima = await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 13));
        await mestre.ResumirSessaoComSucessoAsync(campanha.Id, ultima, "RESUMO-DA-ULTIMA");
        var futura = await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 27));
        await mestre.ResumirSessaoComSucessoAsync(campanha.Id, futura, "RESUMO-DO-FUTURO");
        var outra = await mestre.CriarCampanhaComSucessoAsync("Outra");
        var deOutra = await mestre.CriarSessaoComSucessoAsync(outra.Id, new DateOnly(2026, 12, 19));
        await mestre.ResumirSessaoComSucessoAsync(outra.Id, deOutra, "RESUMO-DE-OUTRA-CAMPANHA");
        api.Modelo.Json = TresOpcoes;

        (await PedirAsync(mestre, campanha.Id, sessao.Id)).Resposta.Dispose();
        var usuario = api.Modelo.UltimasMensagens!.Single(m => m.Papel == PapelNoChat.Usuario).Conteudo;

        Assert.Contains("Última sessão jogada: 13/12/2026\n<resumo_da_ultima_sessao>\nRESUMO-DA-ULTIMA\n", usuario, StringComparison.Ordinal);
        Assert.DoesNotContain("RESUMO-ANTIGO", usuario, StringComparison.Ordinal);
        Assert.DoesNotContain("RESUMO-DO-FUTURO", usuario, StringComparison.Ordinal);
        Assert.DoesNotContain("RESUMO-DE-OUTRA-CAMPANHA", usuario, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SemOpcoesValidasRespondeErroENaoGuardaNada()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.Json = """{"opcoes":[{"titulo":"Curta","resumo":"Pouco."}]}""";

        var (resposta, _) = await PedirAsync(mestre, campanha.Id, sessao.Id);
        using (resposta)
        {
            Assert.Equal(HttpStatusCode.BadGateway, resposta.StatusCode);
        }

        Assert.Empty((await ObterAsync(mestre, campanha.Id, sessao.Id))!.Mensagens);
    }

    [Fact]
    public async Task ComAIaDesligadaResponde503ENaoGuardaNada()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.FalharNoJson = true;

        var (resposta, _) = await PedirAsync(mestre, campanha.Id, sessao.Id);
        using var aquecer = await mestre.Http.PostAsync(new Uri($"{Base(campanha.Id, sessao.Id)}/aquecer", UriKind.Relative), null, Cancelamento);
        using (resposta)
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        }

        Assert.Equal(HttpStatusCode.ServiceUnavailable, aquecer.StatusCode);
        Assert.Empty((await ObterAsync(mestre, campanha.Id, sessao.Id))!.Mensagens);
    }

    [Fact]
    public async Task AquecerCarregaOModeloPorDuasHoras()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        var antes = api.Modelo.Aquecimentos;

        using var resposta = await mestre.Http.PostAsync(new Uri($"{Base(campanha.Id, sessao.Id)}/aquecer", UriKind.Relative), null, Cancelamento);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.Equal(antes + 1, api.Modelo.Aquecimentos);
        Assert.Equal("2h", api.Modelo.UltimoManterCarregado);
    }

    [Fact]
    public async Task DetalheVemEmFluxoEFicaGuardadoLigadoAOpcao()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.Json = TresOpcoes;
        var (pedido, geradas) = await PedirAsync(mestre, campanha.Id, sessao.Id);
        pedido.Dispose();
        api.Modelo.Roteiro = ["- O ladrão corre", " para o estacionamento."];

        var (resposta, eventos) = await DetalharAsync(mestre, campanha.Id, sessao.Id, geradas!.Opcoes.Id, 1);
        using (resposta)
        {
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        }

        Assert.Equal([EventosDaMesa.Texto, EventosDaMesa.Texto, EventosDaMesa.Fim], eventos.Select(e => e.Nome));
        var usuario = api.Modelo.UltimasMensagens!.Single(m => m.Papel == PapelNoChat.Usuario).Conteudo;
        Assert.Contains("Opção escolhida: Encontro com o padre. O padre faz compras", usuario, StringComparison.Ordinal);
        Assert.Contains("Pedido do mestre: O grupo foi ao mercado em vez da capela.", usuario, StringComparison.Ordinal);
        var detalhe = (await ObterAsync(mestre, campanha.Id, sessao.Id))!.Mensagens[^1];
        Assert.Equal("- O ladrão corre para o estacionamento.", detalhe.Texto);
        Assert.Equal(geradas.Opcoes.Id, detalhe.DetalheDe);
        Assert.Equal(1, detalhe.OpcaoDetalhada);
        Assert.Equal(SituacaoDaMensagem.Completa, detalhe.Situacao);
    }

    [Fact]
    public async Task IaQueCaiNoMeioDoDetalheDaErroEGuardaComoFalha()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.Json = TresOpcoes;
        var (pedido, geradas) = await PedirAsync(mestre, campanha.Id, sessao.Id);
        pedido.Dispose();
        api.Modelo.Roteiro = ["Começo", " e o resto"];
        api.Modelo.FalharDepoisDe = 1;

        var (resposta, eventos) = await DetalharAsync(mestre, campanha.Id, sessao.Id, geradas!.Opcoes.Id, 0);
        resposta.Dispose();

        Assert.Equal([EventosDaMesa.Texto, EventosDaMesa.Erro], eventos.Select(e => e.Nome));
        var detalhe = (await ObterAsync(mestre, campanha.Id, sessao.Id))!.Mensagens[^1];
        Assert.Equal("Começo", detalhe.Texto);
        Assert.Equal(SituacaoDaMensagem.Falhou, detalhe.Situacao);
    }

    [Fact]
    public async Task SegundoPedidoLevaOsPassosAnteriores()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.Json = TresOpcoes;
        (await PedirAsync(mestre, campanha.Id, sessao.Id, "Primeiro pedido")).Resposta.Dispose();

        (await PedirAsync(mestre, campanha.Id, sessao.Id, "Segundo pedido")).Resposta.Dispose();
        var usuario = api.Modelo.UltimasMensagens!.Single(m => m.Papel == PapelNoChat.Usuario).Conteudo;

        Assert.Contains("<passo de=\"mestre\">\nPrimeiro pedido\n</passo>", usuario, StringComparison.Ordinal);
        Assert.Contains("1. Ladrão na feira:", usuario, StringComparison.Ordinal);
        Assert.EndsWith("Pedido do mestre: Segundo pedido", usuario, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-1)]
    public async Task OpcaoQueNaoExisteResponde404(int indice)
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.Json = TresOpcoes;
        var (pedido, geradas) = await PedirAsync(mestre, campanha.Id, sessao.Id);
        pedido.Dispose();

        var (resposta, _) = await DetalharAsync(mestre, campanha.Id, sessao.Id, geradas!.Opcoes.Id, indice);
        var (doPedido, _) = await DetalharAsync(mestre, campanha.Id, sessao.Id, geradas.Pedido.Id, 0);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, doPedido.StatusCode); // o pedido do mestre não tem opções
        resposta.Dispose();
        doPedido.Dispose();
    }

    [Fact]
    public async Task OpcoesDeOutraSessaoNaoSaoDetalhadas()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        var outra = await mestre.CriarSessaoComSucessoAsync(campanha.Id);
        api.Modelo.Json = TresOpcoes;
        var (pedido, geradas) = await PedirAsync(mestre, campanha.Id, sessao.Id);
        pedido.Dispose();
        (await PedirAsync(mestre, campanha.Id, outra.Id)).Resposta.Dispose();

        var (resposta, _) = await DetalharAsync(mestre, campanha.Id, outra.Id, geradas!.Opcoes.Id, 0);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        resposta.Dispose();
    }

    [Fact]
    public async Task OutroMestreNaoVeNaoPedeNaoAqueceENaoDetalha()
    {
        var (dono, campanha, sessao) = await PrepararAsync();
        using var _ = dono;
        using var outro = await api.CriarMestreLogadoAsync();
        api.Modelo.Json = TresOpcoes;
        var (pedido, geradas) = await PedirAsync(dono, campanha.Id, sessao.Id);
        pedido.Dispose();
        var chamadas = api.Modelo.Chamadas;

        var (pedir, _) = await PedirAsync(outro, campanha.Id, sessao.Id);
        using var aquecer = await outro.Http.PostAsync(new Uri($"{Base(campanha.Id, sessao.Id)}/aquecer", UriKind.Relative), null, Cancelamento);
        var (detalhar, _) = await DetalharAsync(outro, campanha.Id, sessao.Id, geradas!.Opcoes.Id, 0);

        Assert.Null(await ObterAsync(outro, campanha.Id, sessao.Id));
        Assert.All([pedir, aquecer, detalhar], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal(chamadas, api.Modelo.Chamadas);
        pedir.Dispose();
        detalhar.Dispose();
    }

    [Fact]
    public async Task SessaoDeOutraCampanhaDoMesmoMestreResponde404()
    {
        var (mestre, _, sessao) = await PrepararAsync();
        using var _ = mestre;
        var outra = await mestre.CriarCampanhaComSucessoAsync("Outra");

        Assert.Null(await ObterAsync(mestre, outra.Id, sessao.Id));
    }

    [Fact]
    public async Task AConversaDaMesaNaoApareceNaPreparacao()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.Json = TresOpcoes;
        (await PedirAsync(mestre, campanha.Id, sessao.Id)).Resposta.Dispose();
        var conversaDaMesa = await api.ContarAsync(db => db.Conversas.Count(c => c.SessaoId == sessao.Id));
        var id = await api.ConsultarAsync(db => db.Conversas.Single(c => c.SessaoId == sessao.Id).Id);
        var base_ = $"/api/campanhas/{campanha.Id}/conversas";

        var lista = await mestre.Http.GetFromJsonAsync<ConversaResumo[]>(base_, ClienteApi.Json, Cancelamento);
        using var obter = await mestre.Http.GetAsync(new Uri($"{base_}/{id}", UriKind.Relative), Cancelamento);
        using var renomear = await mestre.Http.PutAsJsonAsync($"{base_}/{id}", new TituloDaConversa("Trocado"), Cancelamento);
        using var propostas = await mestre.Http.PostAsync(new Uri($"{base_}/{id}/propostas", UriKind.Relative), null, Cancelamento);
        var (enviar, _) = await mestre.EnviarMensagemAsync(campanha.Id, id, "mensagem pela preparação");
        using var excluir = await mestre.Http.DeleteAsync(new Uri($"{base_}/{id}", UriKind.Relative), Cancelamento);

        Assert.Equal(1, conversaDaMesa);
        Assert.Empty(lista!);
        Assert.All([obter, renomear, propostas, enviar, excluir], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal(2, (await ObterAsync(mestre, campanha.Id, sessao.Id))!.Mensagens.Length);
        enviar.Dispose();
    }

    [Fact]
    public async Task ExcluirASessaoExcluiAMesa()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.Json = TresOpcoes;
        (await PedirAsync(mestre, campanha.Id, sessao.Id)).Resposta.Dispose();

        (await mestre.Http.DeleteAsync(new Uri($"/api/campanhas/{campanha.Id}/sessoes/{sessao.Id}", UriKind.Relative), Cancelamento))
            .EnsureSuccessStatusCode();

        Assert.Equal(0, await api.ContarAsync(db => db.Conversas.Count(c => c.SessaoId == sessao.Id)));
    }

    [Theory]
    [InlineData("""{"texto":"   "}""")]
    [InlineData("""{}""")]
    public async Task PedidoVazioERecusado(string corpo)
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;

        using var conteudo = new StringContent(corpo, System.Text.Encoding.UTF8, "application/json");
        using var resposta = await mestre.Http.PostAsync(new Uri($"{Base(campanha.Id, sessao.Id)}/pedidos", UriKind.Relative), conteudo, Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task SemTokenCsrfERecusado()
    {
        var (mestre, campanha, sessao) = await PrepararAsync();
        using var _ = mestre;
        using var semCsrf = api.CriarClienteSemCsrf(mestre);

        using var resposta = await semCsrf.PostAsJsonAsync($"{Base(campanha.Id, sessao.Id)}/pedidos", new PedidoDaMesa("Pedido"), Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
