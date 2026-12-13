using System.Net;
using System.Net.Http.Json;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.IntegrationTests.Infraestrutura;
using AssistenteMestre.Api.Testes;
using Microsoft.AspNetCore.Mvc;
using static AssistenteMestre.Api.Testes.FichaDeTeste;

namespace AssistenteMestre.Api.IntegrationTests.Campanhas;

/// <summary>Leitura da ficha do personagem a partir de DOCX ou PDF (fatia 8, etapa 1).</summary>
[Collection(ColecaoApi.Nome)]
public sealed class FichaDoPersonagemTests(ApiFactory api)
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    private static async Task<(CampanhaResposta Campanha, PersonagemResposta Personagem)> PersonagemAsync(ClienteApi mestre)
    {
        var campanha = await mestre.CriarCampanhaComSucessoAsync();
        var jogador = await mestre.CriarJogadorComSucessoAsync(campanha.Id);
        return (campanha, await mestre.CriarPersonagemComSucessoAsync(campanha.Id, jogador.Id));
    }

    private static async Task<string> ErroDoArquivoAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>(ClienteApi.Json, Cancelamento);
        return Assert.Single(problema!.Errors["Arquivo"]);
    }

    [Fact]
    public async Task DocxLidoVoltaParaRevisaoSemAlterarOPersonagem()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var (campanha, personagem) = await PersonagemAsync(mestre);
        var docx = Docx(Paragrafo("Nome: Garra Lunar"), Tabela(["Vigor", "3"], ["Vontade", "5"]));

        using var resposta = await mestre.LerFichaAsync(campanha.Id, personagem.Id, docx);
        var ficha = await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<FichaExtraida>(ClienteApi.Json, Cancelamento);
        var depois = await mestre.Http.GetFromJsonAsync<PersonagemResposta>(
            $"/api/campanhas/{campanha.Id}/personagens/{personagem.Id}", ClienteApi.Json, Cancelamento);

        Assert.Equal("Nome: Garra Lunar\nVigor    3\nVontade  5", ficha!.Texto);
        Assert.Equal(FormatoDaFicha.Docx, ficha.Formato);
        // Decisão 4: a leitura não grava; a ficha só muda quando o mestre salva.
        Assert.Equal("Ficha inicial", depois!.Ficha);
        Assert.Equal(personagem.Versao, depois.Versao);
    }

    [Fact]
    public async Task PdfDeFormularioTrazOsCamposPreenchidos()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var (campanha, personagem) = await PersonagemAsync(mestre);

        using var resposta = await mestre.LerFichaAsync(campanha.Id, personagem.Id, PdfDeFormulario(), "ficha.pdf");
        var ficha = await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<FichaExtraida>(ClienteApi.Json, Cancelamento);

        Assert.Equal(FormatoDaFicha.Pdf, ficha!.Formato);
        Assert.Equal(3, ficha.CamposDoFormulario);
        Assert.Contains("Vigor: 3", ficha.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PersonagemDeOutroMestreOuDeOutraCampanhaRespondem404()
    {
        using var dono = await api.CriarMestreLogadoAsync();
        using var outro = await api.CriarMestreLogadoAsync();
        var (campanha, personagem) = await PersonagemAsync(dono);
        var outraCampanha = await dono.CriarCampanhaComSucessoAsync("Outra campanha");
        var docx = Docx(Paragrafo("Ficha que nao deve ser lida por ninguem"));

        using var deOutroMestre = await outro.LerFichaAsync(campanha.Id, personagem.Id, docx);
        using var pelaOutraCampanha = await dono.LerFichaAsync(outraCampanha.Id, personagem.Id, docx);

        Assert.Equal(HttpStatusCode.NotFound, deOutroMestre.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, pelaOutraCampanha.StatusCode);
    }

    [Fact]
    public async Task ArquivoQueNaoEDocxNemPdfERecusadoPelaAssinatura()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var (campanha, personagem) = await PersonagemAsync(mestre);

        // O nome diz DOCX; o conteúdo é texto puro.
        using var resposta = await mestre.LerFichaAsync(campanha.Id, personagem.Id, "Nome: Garra"u8.ToArray(), "ficha.docx");

        Assert.Equal("O arquivo não é DOCX nem PDF.", await ErroDoArquivoAsync(resposta));
    }

    [Fact]
    public async Task ArquivoGrandeDemaisERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var (campanha, personagem) = await PersonagemAsync(mestre);
        var grande = new byte[ExtratorDeFicha.TamanhoMaximoBytes + 1];
        "%PDF-"u8.CopyTo(grande);

        using var resposta = await mestre.LerFichaAsync(campanha.Id, personagem.Id, grande, "ficha.pdf");

        Assert.Contains("5 MB", await ErroDoArquivoAsync(resposta), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PdfSemTextoEDocxCorrompidoTemMensagemLegivel()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var (campanha, personagem) = await PersonagemAsync(mestre);

        using var escaneado = await mestre.LerFichaAsync(campanha.Id, personagem.Id, PdfDeTeste.Criar((string?)null), "ficha.pdf");
        using var corrompido = await mestre.LerFichaAsync(campanha.Id, personagem.Id, "PK\u0003\u0004quebrado"u8.ToArray());

        Assert.Contains("escaneada", await ErroDoArquivoAsync(escaneado), StringComparison.Ordinal);
        Assert.Equal("O arquivo não pôde ser lido como DOCX.", await ErroDoArquivoAsync(corrompido));
    }

    [Fact]
    public async Task SemArquivoSemLoginOuSemTokenCsrfERecusado()
    {
        using var mestre = await api.CriarMestreLogadoAsync();
        var (campanha, personagem) = await PersonagemAsync(mestre);
        var rota = new Uri($"/api/campanhas/{campanha.Id}/personagens/{personagem.Id}/ficha/leitura", UriKind.Relative);
        var docx = Docx(Paragrafo("Ficha de teste com texto suficiente"));

        using var semArquivo = await mestre.Http.PostAsync(rota, new MultipartFormDataContent(), Cancelamento);
        using var anonimo = api.CriarCliente();
        await anonimo.PrepararCsrfAsync();
        using var semLogin = await anonimo.LerFichaAsync(campanha.Id, personagem.Id, docx);
        using var semCsrf = api.CriarClienteSemCsrf(mestre);
        using var formulario = new MultipartFormDataContent { { new ByteArrayContent(docx), "arquivo", "ficha.docx" } };
        using var semToken = await semCsrf.PostAsync(rota, formulario, Cancelamento);

        Assert.Equal(HttpStatusCode.BadRequest, semArquivo.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, semLogin.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, semToken.StatusCode);
        Assert.Contains("Token de segurança", await semToken.Content.ReadAsStringAsync(Cancelamento), StringComparison.Ordinal);
    }
}
