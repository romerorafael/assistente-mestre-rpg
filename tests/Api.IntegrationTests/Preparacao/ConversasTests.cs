using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Infraestrutura.Ia;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;

namespace AssistenteMestre.Api.IntegrationTests.Preparacao;

/// <summary>Conversa de preparação por SSE, com o modelo falso no lugar do Ollama.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class ConversasTests(ApiFactory api) : IDisposable
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public void Dispose() => api.Modelo.Restaurar();

    /// <summary>Mestre com uma campanha que usa um livro pronto, e uma conversa nela.</summary>
    private async Task<(ClienteApi Mestre, CampanhaResposta Campanha, Guid LivroId, ConversaResumo Conversa)> PrepararAsync(
        string textoDoLivro = "A torre antiga guarda o espirito do vigia.")
    {
        var mestre = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar(textoDoLivro), titulo: "Livro das torres");
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        await mestre.DefinirLivrosComSucessoAsync(campanha.Id, livro.Id);
        var conversa = await mestre.CriarConversaComSucessoAsync(campanha.Id);
        return (mestre, campanha, livro.Id, conversa);
    }

    [Fact]
    public async Task CriaComTituloPadraoListaRenomeiaEExclui()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var padrao = await mestre.CriarConversaComSucessoAsync(campanha.Id);
        var comTitulo = await mestre.CriarConversaComSucessoAsync(campanha.Id, "  Torre do vale  ");
        var rota = $"/api/campanhas/{campanha.Id}/conversas";

        using var renomear = await mestre.Http.PutAsJsonAsync($"{rota}/{padrao.Id}", new TituloDaConversa("Novo título"), Cancelamento);
        var lista = await mestre.Http.GetFromJsonAsync<ConversaResumo[]>(rota, ClienteApi.Json, Cancelamento);
        using var excluir = await mestre.Http.DeleteAsync(new Uri($"{rota}/{comTitulo.Id}", UriKind.Relative), Cancelamento);

        Assert.StartsWith("Conversa de ", padrao.Titulo, StringComparison.Ordinal);
        Assert.Matches(@"^Conversa de \d{2}/\d{2}/\d{4}$", padrao.Titulo);
        Assert.Equal("Torre do vale", comTitulo.Titulo);
        Assert.Equal(HttpStatusCode.NoContent, renomear.StatusCode);
        Assert.Equal(["Torre do vale", "Novo título"], lista!.Select(c => c.Titulo)); // a mais recente primeiro
        Assert.Equal(HttpStatusCode.NoContent, excluir.StatusCode);
        Assert.Null(await mestre.ObterConversaAsync(campanha.Id, comTitulo.Id));
    }

    [Fact]
    public async Task RespostaChegaNaOrdemEFicaGuardadaComAsFontes()
    {
        var (mestre, campanha, livroId, conversa) = await PrepararAsync();
        using var _ = mestre;

        var (resposta, eventos) = await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ideias para a torre antiga");
        resposta.Dispose();

        Assert.Equal(EventosDaConversa.Mestre, eventos[0].Nome);
        Assert.Equal(EventosDaConversa.Fontes, eventos[1].Nome);
        Assert.Equal(EventosDaConversa.Fim, eventos[^1].Nome);
        Assert.All(eventos[2..^1], e => Assert.Equal(EventosDaConversa.Texto, e.Nome));
        Assert.Equal("ideias para a torre antiga", eventos[0].Ler<MensagemResposta>().Texto);
        var fim = eventos[^1].Ler<FimDaMensagem>();
        Assert.Equal([1], fim.Citadas); // o [9] do roteiro não tem trecho e é descartado

        var guardada = (await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!;
        Assert.Equal([PapelNaConversa.Mestre, PapelNaConversa.Assistente], guardada.Mensagens.Select(m => m.Papel));
        var daIa = guardada.Mensagens[1];
        Assert.Equal(fim.MensagemId, daIa.Id);
        Assert.Equal(SituacaoDaMensagem.Completa, daIa.Situacao);
        Assert.Equal(string.Concat(ModeloDeLinguagemFalso.RoteiroPadrao), daIa.Texto);
        var fonte = Assert.Single(daIa.Fontes);
        Assert.Equal((1, livroId, "Livro das torres", 1, true), (fonte.Numero, fonte.LivroId, fonte.Livro, fonte.Pagina, fonte.Citada));
        Assert.Contains("torre antiga", fonte.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AIaLeACampanhaSemAnotacoesNemNomesDosJogadores()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        using (var alterar = await mestre.Http.PutAsJsonAsync($"/api/campanhas/{campanha.Id}", new AlteracaoDaCampanha
        {
            Nome = campanha.Nome, Ambientacao = "Vila na serra, inverno.", HistoriaTroncal = "O grupo busca a torre.",
            Anotacoes = "SEGREDO-DAS-ANOTACOES", Versao = campanha.Versao,
        }, Cancelamento))
        {
            alterar.EnsureSuccessStatusCode();
        }

        await mestre.CriarElementoComSucessoAsync(campanha.Id, "Zelador Orin");
        var jogadora = await mestre.CriarJogadorComSucessoAsync(campanha.Id, "NOME-DA-JOGADORA");
        await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogadora.Id, "Garra Lunar");

        (await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ideias para a torre")).Resposta.Dispose();

        var mensagens = api.Modelo.UltimasMensagens!;
        Assert.Equal(InstrucoesDePreparacao.Sistema, mensagens[0].Conteudo);
        var usuario = mensagens[^1].Conteudo;
        Assert.Contains("<ambientacao>\nVila na serra, inverno.", usuario, StringComparison.Ordinal);
        Assert.Contains("O grupo busca a torre.", usuario, StringComparison.Ordinal);
        Assert.Contains("- PNJ: Zelador Orin (planejado)", usuario, StringComparison.Ordinal);
        Assert.Contains("- Garra Lunar", usuario, StringComparison.Ordinal);
        Assert.Contains("<trecho numero=\"1\">\nA torre antiga", usuario, StringComparison.Ordinal);
        Assert.EndsWith("Pedido do mestre: ideias para a torre", usuario, StringComparison.Ordinal);
        Assert.All(mensagens, m => Assert.DoesNotContain("SEGREDO-DAS-ANOTACOES", m.Conteudo, StringComparison.Ordinal));
        Assert.All(mensagens, m => Assert.DoesNotContain("NOME-DA-JOGADORA", m.Conteudo, StringComparison.Ordinal));
    }

    [Fact]
    public async Task AIaLeOResumoDaSessaoEncerradaMaisRecente()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        var antiga = await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 6));
        await mestre.ResumirSessaoComSucessoAsync(campanha.Id, antiga, "RESUMO-ANTIGO");
        var recente = await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 13));
        await mestre.ResumirSessaoComSucessoAsync(campanha.Id, recente, "RESUMO-RECENTE");
        await mestre.CriarSessaoComSucessoAsync(campanha.Id, new DateOnly(2026, 12, 20), "Plano sem resumo.");

        (await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ideias para a torre")).Resposta.Dispose();
        var usuario = api.Modelo.UltimasMensagens![^1].Conteudo;

        Assert.Contains("Última sessão jogada: 13/12/2026\n<resumo_da_ultima_sessao>\nRESUMO-RECENTE\n", usuario, StringComparison.Ordinal);
        Assert.DoesNotContain("RESUMO-ANTIGO", usuario, StringComparison.Ordinal);
        Assert.DoesNotContain("Plano sem resumo.", usuario, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OHistoricoVaiComoTurnosSemAsRespostasQueFalharam()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        (await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "primeiro pedido")).Resposta.Dispose();
        api.Modelo.FalharDepoisDe = 1;
        (await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "segundo pedido")).Resposta.Dispose();
        api.Modelo.Restaurar();

        (await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "terceiro pedido")).Resposta.Dispose();

        var mensagens = api.Modelo.UltimasMensagens!;
        Assert.Equal(
            [PapelNoChat.Sistema, PapelNoChat.Usuario, PapelNoChat.Assistente, PapelNoChat.Usuario, PapelNoChat.Usuario],
            mensagens.Select(m => m.Papel));
        Assert.Equal("primeiro pedido", mensagens[1].Conteudo);
        Assert.Equal("Fato do livro. Conclusao: veja e.", mensagens[2].Conteudo); // sem as marcas antigas
        Assert.Equal("segundo pedido", mensagens[3].Conteudo);
    }

    [Fact]
    public async Task SoUsaOsLivrosDaCampanhaESemLivrosAIaRespondeComAviso()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar("A torre antiga guarda o espirito do vigia."));
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var conversa = await mestre.CriarConversaComSucessoAsync(campanha.Id);

        var (resposta, eventos) = await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ideias para a torre antiga");
        resposta.Dispose();

        Assert.Empty(eventos.Single(e => e.Nome == EventosDaConversa.Fontes).Ler<FonteDaResposta[]>());
        Assert.Contains("Esta campanha ainda não tem livros escolhidos.", eventos.Single(e => e.Nome == EventosDaConversa.Avisos).Ler<string[]>());
        // Em criação, a IA responde mesmo sem fonte: tudo vira sugestão (ADR 0013).
        Assert.Contains(InstrucoesDePreparacao.SemTrechos, api.Modelo.UltimasMensagens![^1].Conteudo, StringComparison.Ordinal);
        Assert.Equal(EventosDaConversa.Fim, eventos[^1].Nome);
    }

    [Fact]
    public async Task IaQueCaiNoMeioGuardaOTextoParcialComoFalha()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.FalharDepoisDe = 1;

        var (resposta, eventos) = await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ideias para a torre");
        resposta.Dispose();

        Assert.Equal(EventosDaConversa.Erro, eventos[^1].Nome);
        var daIa = (await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!.Mensagens[^1];
        Assert.Equal((PapelNaConversa.Assistente, SituacaoDaMensagem.Falhou), (daIa.Papel, daIa.Situacao));
        Assert.Equal(ModeloDeLinguagemFalso.RoteiroPadrao[0], daIa.Texto);
    }

    [Fact]
    public async Task IaQueCaiAntesDeEscreverNaoGuardaRespostaVazia()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.FalharDepoisDe = 0;

        var (resposta, eventos) = await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ideias para a torre");
        resposta.Dispose();

        Assert.Equal(EventosDaConversa.Erro, eventos[^1].Nome);
        var mensagem = Assert.Single((await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!.Mensagens);
        Assert.Equal(PapelNaConversa.Mestre, mensagem.Papel);
    }

    [Fact]
    public async Task SairNoMeioGuardaARespostaComoInterrompida()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        api.Modelo.TravarDepoisDe = 1;

        // Lê até o primeiro pedaço de texto e desiste, como quem fecha a tela.
        // ResponseHeadersRead: sem isso, o HttpClient esperaria a resposta inteira, que nunca termina.
        using var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/campanhas/{campanha.Id}/conversas/{conversa.Id}/mensagens")
        {
            Content = JsonContent.Create(new MensagemRequisicao("ideias para a torre")),
        };
        using (var resposta = await mestre.Http.SendAsync(pedido, HttpCompletionOption.ResponseHeadersRead, Cancelamento))
        {
            await using var corpo = await resposta.Content.ReadAsStreamAsync(Cancelamento);
            await foreach (var item in System.Net.ServerSentEvents.SseParser.Create(corpo).EnumerateAsync(Cancelamento))
            {
                if (item.EventType == EventosDaConversa.Texto)
                {
                    break;
                }
            }
        }

        MensagemResposta? daIa = null;
        for (var tentativa = 0; tentativa < 50 && daIa is null; tentativa++)
        {
            await Task.Delay(100, Cancelamento);
            daIa = (await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!.Mensagens
                .SingleOrDefault(m => m.Papel == PapelNaConversa.Assistente);
        }

        Assert.NotNull(daIa);
        Assert.Equal(SituacaoDaMensagem.Interrompida, daIa.Situacao);
        Assert.Equal(ModeloDeLinguagemFalso.RoteiroPadrao[0], daIa.Texto);
        Assert.Single(daIa.Fontes);
    }

    [Fact]
    public async Task ComAIaDesligadaResponde503ENaoGuardaAMensagem()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        api.Vetores.Disponivel = false;
        try
        {
            var (resposta, eventos) = await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ideias");
            using (resposta)
            {
                Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
                Assert.Empty(eventos);
            }
        }
        finally
        {
            api.Vetores.Disponivel = true;
        }

        Assert.Empty((await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!.Mensagens);
    }

    [Fact]
    public async Task LivroExcluidoMantemACitacaoSemOTexto()
    {
        var (mestre, campanha, livroId, conversa) = await PrepararAsync();
        using var _ = mestre;
        (await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ideias para a torre antiga")).Resposta.Dispose();

        (await mestre.Http.DeleteAsync(new Uri($"/api/livros/{livroId}", UriKind.Relative), Cancelamento)).EnsureSuccessStatusCode();

        var fonte = Assert.Single((await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!.Mensagens[1].Fontes);
        Assert.Equal(("Livro das torres", 1, true), (fonte.Livro, fonte.Pagina, fonte.Citada));
        Assert.Null(fonte.LivroId);
        Assert.Null(fonte.Texto);
    }

    [Fact]
    public async Task ExcluirACampanhaExcluiConversasMensagensEFontes()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        (await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, "ideias para a torre antiga")).Resposta.Dispose();
        var mensagens = (await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!.Mensagens.Select(m => m.Id).ToList();

        (await mestre.Http.DeleteAsync(new Uri($"/api/campanhas/{campanha.Id}", UriKind.Relative), Cancelamento)).EnsureSuccessStatusCode();

        Assert.Equal(0, await api.ContarAsync(db => db.Conversas.Count(c => c.Id == conversa.Id)));
        Assert.Equal(0, await api.ContarAsync(db => db.Mensagens.Count(m => m.ConversaId == conversa.Id)));
        Assert.Equal(0, await api.ContarAsync(db => db.FontesDasMensagens.Count(f => mensagens.Contains(f.MensagemId))));
    }

    [Fact]
    public async Task OutroMestreNaoVeNaoEscreveNaoRenomeiaENaoExclui()
    {
        var (dono, campanha, _, conversa) = await PrepararAsync();
        using var _ = dono;
        using var outro = await api.CriarMestreLogadoAsync();
        var rota = $"/api/campanhas/{campanha.Id}/conversas";
        var chamadas = api.Modelo.Chamadas;

        using var listar = await outro.Http.GetAsync(new Uri(rota, UriKind.Relative), Cancelamento);
        using var criar = await outro.Http.PostAsJsonAsync(rota, new NovaConversa(null), Cancelamento);
        using var renomear = await outro.Http.PutAsJsonAsync($"{rota}/{conversa.Id}", new TituloDaConversa("Trocado"), Cancelamento);
        using var excluir = await outro.Http.DeleteAsync(new Uri($"{rota}/{conversa.Id}", UriKind.Relative), Cancelamento);
        var (enviar, eventos) = await outro.EnviarMensagemAsync(campanha.Id, conversa.Id, "intruso");
        using (enviar)
        {
            Assert.Equal(HttpStatusCode.NotFound, enviar.StatusCode);
        }

        Assert.Null(await outro.ObterConversaAsync(campanha.Id, conversa.Id));
        Assert.All([listar, criar, renomear, excluir], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Empty(eventos);
        Assert.Equal(chamadas, api.Modelo.Chamadas);
        var intacta = (await dono.ObterConversaAsync(campanha.Id, conversa.Id))!;
        Assert.Equal(conversa.Titulo, intacta.Titulo);
        Assert.Empty(intacta.Mensagens);
    }

    [Fact]
    public async Task ConversaSoEAcessadaPelaSuaCampanha()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        var outraCampanha = await mestre.CriarCampanhaComSucessoAsync("Outra");

        var (enviar, _) = await mestre.EnviarMensagemAsync(outraCampanha.Id, conversa.Id, "pela campanha errada");
        using (enviar)
        {
            Assert.Equal(HttpStatusCode.NotFound, enviar.StatusCode);
        }

        Assert.Null(await mestre.ObterConversaAsync(outraCampanha.Id, conversa.Id));
        Assert.Empty((await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!.Mensagens);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task MensagemVaziaOuLongaDemaisERecusada(string? texto)
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;

        var (vazia, _) = await mestre.EnviarMensagemAsync(campanha.Id, conversa.Id, texto ?? "");
        var (longa, _) = await mestre.EnviarMensagemAsync(
            campanha.Id, conversa.Id, new string('a', MensagemDaConversa.TamanhoMaximoDoMestre + 1));

        Assert.Equal(HttpStatusCode.BadRequest, vazia.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longa.StatusCode);
        vazia.Dispose();
        longa.Dispose();
        Assert.Empty((await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!.Mensagens);
    }

    [Fact]
    public async Task SemTokenCsrfERecusado()
    {
        var (mestre, campanha, _, conversa) = await PrepararAsync();
        using var _ = mestre;
        using var semCsrf = api.CriarClienteSemCsrf(mestre);

        using var resposta = await semCsrf.PostAsJsonAsync(
            $"/api/campanhas/{campanha.Id}/conversas/{conversa.Id}/mensagens", new MensagemRequisicao("ideias"), Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Empty((await mestre.ObterConversaAsync(campanha.Id, conversa.Id))!.Mensagens);
    }
}
