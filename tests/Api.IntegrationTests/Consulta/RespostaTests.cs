using System.Net;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;

namespace AssistenteMestre.Api.IntegrationTests.Consulta;

/// <summary>Resposta por SSE, com o modelo falso no lugar do Ollama.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class RespostaTests(ApiFactory api) : IDisposable
{
    public void Dispose() => api.Modelo.Restaurar();

    [Fact]
    public async Task FontesChegamPrimeiroDepoisOTextoEOFimComCitacoesConferidas()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var livro = await mestre.EnviarLivroProntoAsync(
            PdfDeTeste.Criar("O ritual de purificacao limpa a lamina corrompida."), titulo: "Livro das regras");

        var (resposta, eventos) = await mestre.PerguntarAsync("qual ritual limpa a lamina?");
        using (resposta)
        {
            Assert.Equal("text/event-stream", resposta.Content.Headers.ContentType?.MediaType);
        }

        Assert.Equal(EventosDaConsulta.Fontes, eventos[0].Nome);
        Assert.Equal(EventosDaConsulta.Fim, eventos[^1].Nome);
        Assert.All(eventos[1..^1], e => Assert.Equal(EventosDaConsulta.Texto, e.Nome));

        var fonte = Assert.Single(eventos[0].Ler<FonteDaResposta[]>());
        Assert.Equal((1, livro.Id, "Livro das regras", 1), (fonte.Numero, fonte.LivroId, fonte.Livro, fonte.Pagina));
        Assert.Contains("ritual de purificacao", fonte.Texto, StringComparison.Ordinal);

        var texto = string.Concat(eventos[1..^1].Select(e => e.Ler<string>()));
        Assert.Equal(string.Concat(ModeloDeLinguagemFalso.RoteiroPadrao), texto);
        // A IA citou [1] e [9], mas só existe o trecho 1: o 9 é descartado.
        Assert.Equal([1], eventos[^1].Ler<FimDaResposta>().Citadas);
    }

    [Fact]
    public async Task OTrechoVaiParaAIaComoDadoEAPerguntaNoFim()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar("O ritual de purificacao limpa a lamina corrompida."));

        await mestre.PerguntarAsync("qual ritual limpa a lamina?");

        var usuario = api.Modelo.UltimasMensagens![1].Conteudo;
        Assert.Contains("<trecho numero=\"1\">\nO ritual de purificacao", usuario, StringComparison.Ordinal);
        Assert.EndsWith("Pergunta: qual ritual limpa a lamina?", usuario, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SemTrechosAIaNemEChamada()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var chamadas = api.Modelo.Chamadas;

        var (resposta, eventos) = await mestre.PerguntarAsync("qualquer pergunta");
        resposta.Dispose();

        Assert.Equal([EventosDaConsulta.Fontes, EventosDaConsulta.Texto, EventosDaConsulta.Fim], eventos.Select(e => e.Nome));
        Assert.Empty(eventos[0].Ler<FonteDaResposta[]>());
        Assert.Equal(ConsultaEndpoints.SemFontes, eventos[1].Ler<string>());
        Assert.Equal(chamadas, api.Modelo.Chamadas);
    }

    [Fact]
    public async Task LivroAindaEmPreparacaoGeraAviso()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        api.Vetores.MarcaQueFalha = "LIVROPRESO";
        try
        {
            var enviado = await mestre.EnviarLivroComSucessoAsync(PdfDeTeste.Criar("Texto do LIVROPRESO que nao indexa nunca."));
            await mestre.EsperarProcessamentoAsync(enviado.Id);

            var (resposta, eventos) = await mestre.PerguntarAsync("qualquer pergunta");
            resposta.Dispose();

            var aviso = Assert.Single(eventos, e => e.Nome == EventosDaConsulta.Aviso);
            Assert.StartsWith("1 livro(s) ainda em preparação", aviso.Ler<string>(), StringComparison.Ordinal);
        }
        finally
        {
            // Sem isso, o livro preso ficaria na frente da fila e travaria os outros testes.
            api.Vetores.MarcaQueFalha = null;
        }
    }

    [Fact]
    public async Task IaQueCaiNoMeioTerminaComEventoDeErro()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        await mestre.EnviarLivroProntoAsync(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao));
        api.Modelo.FalharDepoisDe = 1;

        var (resposta, eventos) = await mestre.PerguntarAsync("ponto de acao");
        resposta.Dispose();

        Assert.Equal([EventosDaConsulta.Fontes, EventosDaConsulta.Texto, EventosDaConsulta.Erro], eventos.Select(e => e.Nome));
        Assert.Contains("Ollama", eventos[^1].Ler<ErroDaResposta>().Mensagem, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ComAIaDeVetoresDesligadaResponde503AntesDoFluxo()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        api.Vetores.Disponivel = false;
        try
        {
            var (resposta, eventos) = await mestre.PerguntarAsync("qualquer pergunta");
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
    }

    [Fact]
    public async Task SemTokenCsrfERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        using var semCsrf = api.CriarClienteSemCsrf(mestre);

        using var resposta = await semCsrf.PostAsync(
            new Uri("/api/consulta/resposta", UriKind.Relative),
            System.Net.Http.Json.JsonContent.Create(new PerguntaRequisicao("pergunta")),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
