using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Text.Json;
using System.Text.Json.Serialization;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Consulta;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Features.Sessoes;
using AssistenteMestre.Api.Infraestrutura;

namespace AssistenteMestre.Api.IntegrationTests.Infraestrutura;

/// <summary>
/// Um "navegador" de teste: cada instância tem seus próprios cookies (sessão e CSRF).
/// </summary>
public sealed class ClienteApi(HttpClient http, CookieContainer cookies, Uri endereco) : IDisposable
{
    /// <summary>Os cookies desta "aba", para montar um cliente com a mesma sessão.</summary>
    public CookieContainer Cookies { get; } = cookies;

    /// <summary>Como a API: enums em texto.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public HttpClient Http { get; } = http;

    public Cookie? Cookie(string nome) => Cookies.GetCookies(endereco)[nome];

    /// <summary>Busca o token CSRF, como o Angular faz ao iniciar e depois de entrar ou sair.</summary>
    public async Task PrepararCsrfAsync()
    {
        using var resposta = await Http.GetAsync(new Uri("/api/csrf", UriKind.Relative));
        resposta.EnsureSuccessStatusCode();
    }

    public async Task<HttpResponseMessage> CadastrarAsync(string email, string senha, string convite)
    {
        await PrepararCsrfAsync();
        return await Http.PostAsJsonAsync("/api/contas/cadastro", new CadastroRequisicao(email, senha, convite));
    }

    public async Task<HttpResponseMessage> EntrarAsync(string email, string senha)
    {
        await PrepararCsrfAsync();
        return await Http.PostAsJsonAsync("/api/contas/login", new LoginRequisicao(email, senha));
    }

    public async Task<HttpResponseMessage> SairAsync()
    {
        await PrepararCsrfAsync();
        return await Http.PostAsync(new Uri("/api/contas/logout", UriKind.Relative), content: null);
    }

    public Task<HttpResponseMessage> ObterUsuarioAtualAsync() =>
        Http.GetAsync(new Uri("/api/contas/eu", UriKind.Relative));

    /// <summary>Envia um PDF como o formulário do Angular (multipart/form-data).</summary>
    public async Task<HttpResponseMessage> EnviarLivroAsync(
        byte[] arquivo, string titulo = "Livro de teste", string nomeArquivo = "teste.pdf", string idioma = "pt-BR")
    {
        using var formulario = new MultipartFormDataContent();
        var conteudo = new ByteArrayContent(arquivo);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        formulario.Add(conteudo, "arquivo", nomeArquivo);
        formulario.Add(new StringContent(titulo), "titulo");
        formulario.Add(new StringContent(idioma), "idioma");
        formulario.Add(new StringContent("Sistema aberto"), "sistema");
        return await Http.PostAsync(new Uri("/api/livros", UriKind.Relative), formulario);
    }

    /// <summary>Envia e devolve o livro criado; falha o teste se o envio for recusado.</summary>
    public async Task<LivroResposta> EnviarLivroComSucessoAsync(byte[] arquivo, string titulo = "Livro de teste", string idioma = "pt-BR")
    {
        using var resposta = await EnviarLivroAsync(arquivo, titulo, idioma: idioma);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<LivroResposta>(Json))!;
    }

    public async Task<LivroDetalheResposta?> ObterLivroAsync(Guid id)
    {
        using var resposta = await Http.GetAsync(new Uri($"/api/livros/{id}", UriKind.Relative));
        return resposta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<LivroDetalheResposta>(Json);
    }

    /// <summary>Espera o processador em segundo plano terminar (sem sleep fixo longo).</summary>
    public async Task<LivroDetalheResposta> EsperarProcessamentoAsync(Guid id)
    {
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < limite)
        {
            var detalhe = await ObterLivroAsync(id) ?? throw new InvalidOperationException("Livro sumiu.");
            if (detalhe.Livro.Situacao is SituacaoLivro.Concluido or SituacaoLivro.Falhou)
            {
                return detalhe;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("O livro não foi processado em 30 s.");
    }

    /// <summary>Espera o livro ficar pronto para a consulta (trechos com vetor).</summary>
    public async Task<LivroDetalheResposta> EsperarIndexacaoAsync(Guid id)
    {
        var limite = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < limite)
        {
            var detalhe = await ObterLivroAsync(id) ?? throw new InvalidOperationException("Livro sumiu.");
            if (detalhe.Livro.ProntoParaConsulta || detalhe.Livro.ErroDaIndexacao is not null)
            {
                return detalhe;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("O livro não foi indexado em 30 s.");
    }

    /// <summary>Envia, espera o processamento e a indexação, e devolve o livro pronto para consulta.</summary>
    public async Task<LivroResposta> EnviarLivroProntoAsync(byte[] arquivo, string titulo = "Livro de teste", string idioma = "pt-BR")
    {
        var enviado = await EnviarLivroComSucessoAsync(arquivo, titulo, idioma);
        var detalhe = await EsperarIndexacaoAsync(enviado.Id);
        Assert.True(detalhe.Livro.ProntoParaConsulta);
        return detalhe.Livro;
    }

    public Task<HttpResponseMessage> BuscarTrechosAsync(string pergunta, Guid? campanhaId = null) =>
        Http.PostAsJsonAsync("/api/consulta/trechos", new PerguntaRequisicao(pergunta, campanhaId));

    public async Task<TrechoEncontrado[]> BuscarTrechosComSucessoAsync(string pergunta, Guid? campanhaId = null)
    {
        using var resposta = await BuscarTrechosAsync(pergunta, campanhaId);
        return (await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<TrechoEncontrado[]>(Json))!;
    }

    /// <summary>Evento SSE recebido: nome e dado em JSON.</summary>
    public sealed record EventoSse(string Nome, string Dado)
    {
        public T Ler<T>() => JsonSerializer.Deserialize<T>(Dado, Json)!;
    }

    /// <summary>Pergunta e lê todos os eventos SSE da resposta, como a tela faz.</summary>
    public async Task<(HttpResponseMessage Resposta, List<EventoSse> Eventos)> PerguntarAsync(string pergunta, Guid? campanhaId = null)
    {
        var resposta = await Http.PostAsJsonAsync("/api/consulta/resposta", new PerguntaRequisicao(pergunta, campanhaId));
        var eventos = new List<EventoSse>();
        if (resposta.IsSuccessStatusCode)
        {
            await using var corpo = await resposta.Content.ReadAsStreamAsync();
            await foreach (var item in SseParser.Create(corpo).EnumerateAsync())
            {
                eventos.Add(new EventoSse(item.EventType, item.Data));
            }
        }

        return (resposta, eventos);
    }

    public Task<HttpResponseMessage> CriarCampanhaAsync(DadosDaCampanha dados) =>
        Http.PostAsJsonAsync("/api/campanhas", dados);

    /// <summary>Cria e devolve a campanha; falha o teste se for recusada.</summary>
    public async Task<CampanhaResposta> CriarCampanhaComSucessoAsync(string nome = "Campanha de teste", string? sistema = null, string? edicao = null)
    {
        using var resposta = await CriarCampanhaAsync(new DadosDaCampanha { Nome = nome, Sistema = sistema, Edicao = edicao });
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<CampanhaResposta>(Json))!;
    }

    public Task<HttpResponseMessage> DefinirLivrosAsync(Guid campanhaId, params Guid[] livroIds) =>
        Http.PutAsJsonAsync($"/api/campanhas/{campanhaId}/livros", new LivrosDaCampanhaRequisicao(livroIds));

    public async Task<CampanhaResposta> DefinirLivrosComSucessoAsync(Guid campanhaId, params Guid[] livroIds)
    {
        using var resposta = await DefinirLivrosAsync(campanhaId, livroIds);
        return (await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CampanhaResposta>(Json))!;
    }

    public async Task<CampanhaResposta?> ObterCampanhaAsync(Guid id)
    {
        using var resposta = await Http.GetAsync(new Uri($"/api/campanhas/{id}", UriKind.Relative));
        return resposta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CampanhaResposta>(Json);
    }

    public async Task<JogadorResposta> CriarJogadorComSucessoAsync(Guid campanhaId, string nome = "Jogadora")
    {
        using var resposta = await Http.PostAsJsonAsync($"/api/campanhas/{campanhaId}/jogadores", new JogadorRequisicao(nome));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<JogadorResposta>(Json))!;
    }

    public Task<HttpResponseMessage> CriarPersonagemAsync(Guid campanhaId, DadosDoPersonagem dados) =>
        Http.PostAsJsonAsync($"/api/campanhas/{campanhaId}/personagens", dados);

    public async Task<PersonagemResposta> CriarPersonagemComSucessoAsync(Guid campanhaId, Guid jogadorId, string nome = "Personagem")
    {
        using var resposta = await CriarPersonagemAsync(
            campanhaId, new DadosDoPersonagem { JogadorId = jogadorId, Nome = nome, Ficha = "Ficha inicial" });
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<PersonagemResposta>(Json))!;
    }

    /// <summary>Envia o arquivo da ficha para leitura, como o formulário do Angular.</summary>
    public async Task<HttpResponseMessage> LerFichaAsync(
        Guid campanhaId, Guid personagemId, byte[] arquivo, string nomeArquivo = "ficha.docx")
    {
        using var formulario = new MultipartFormDataContent();
        formulario.Add(new ByteArrayContent(arquivo), "arquivo", nomeArquivo);
        return await Http.PostAsync(
            new Uri($"/api/campanhas/{campanhaId}/personagens/{personagemId}/ficha/leitura", UriKind.Relative), formulario);
    }

    public async Task<JogadorResposta[]?> ListarJogadoresAsync(Guid campanhaId)
    {
        using var resposta = await Http.GetAsync(new Uri($"/api/campanhas/{campanhaId}/jogadores", UriKind.Relative));
        return resposta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JogadorResposta[]>(Json);
    }

    public Task<HttpResponseMessage> CriarElementoAsync(Guid campanhaId, DadosDoElemento dados) =>
        Http.PostAsJsonAsync($"/api/campanhas/{campanhaId}/elementos", dados);

    public async Task<ElementoResposta> CriarElementoComSucessoAsync(
        Guid campanhaId, string nome = "Elemento", TipoDeElemento tipo = TipoDeElemento.Pnj)
    {
        using var resposta = await CriarElementoAsync(campanhaId, new DadosDoElemento { Tipo = tipo, Nome = nome });
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<ElementoResposta>(Json))!;
    }

    public async Task<ElementoResposta[]?> ListarElementosAsync(Guid campanhaId)
    {
        using var resposta = await Http.GetAsync(new Uri($"/api/campanhas/{campanhaId}/elementos", UriKind.Relative));
        return resposta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ElementoResposta[]>(Json);
    }

    public Task<HttpResponseMessage> CriarSessaoAsync(Guid campanhaId, DadosDaSessao dados) =>
        Http.PostAsJsonAsync($"/api/campanhas/{campanhaId}/sessoes", dados);

    public async Task<SessaoResposta> CriarSessaoComSucessoAsync(
        Guid campanhaId, DateOnly? data = null, string? plano = null, params Guid[] presentes)
    {
        using var resposta = await CriarSessaoAsync(campanhaId, new DadosDaSessao
        {
            Data = data ?? new DateOnly(2026, 12, 20), Plano = plano, PersonagensPresentes = presentes,
        });
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<SessaoResposta>(Json))!;
    }

    /// <summary>Com texto, encerra a sessão; vazio, reabre.</summary>
    public async Task<SessaoResposta> ResumirSessaoComSucessoAsync(Guid campanhaId, SessaoResposta sessao, string? resumo)
    {
        using var resposta = await Http.PutAsJsonAsync(
            $"/api/campanhas/{campanhaId}/sessoes/{sessao.Id}/resumo", new ResumoDaSessao { Resumo = resumo, Versao = sessao.Versao });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<SessaoResposta>(Json))!;
    }

    public async Task<SessaoResposta[]?> ListarSessoesAsync(Guid campanhaId)
    {
        using var resposta = await Http.GetAsync(new Uri($"/api/campanhas/{campanhaId}/sessoes", UriKind.Relative));
        return resposta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<SessaoResposta[]>(Json);
    }

    public async Task<ConversaResumo> CriarConversaComSucessoAsync(Guid campanhaId, string? titulo = null)
    {
        using var resposta = await Http.PostAsJsonAsync($"/api/campanhas/{campanhaId}/conversas", new NovaConversa(titulo));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<ConversaResumo>(Json))!;
    }

    public async Task<ConversaResposta?> ObterConversaAsync(Guid campanhaId, Guid conversaId)
    {
        using var resposta = await Http.GetAsync(new Uri($"/api/campanhas/{campanhaId}/conversas/{conversaId}", UriKind.Relative));
        return resposta.StatusCode == HttpStatusCode.NotFound
            ? null
            : await resposta.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ConversaResposta>(Json);
    }

    /// <summary>Envia a mensagem e lê todos os eventos SSE da resposta, como a tela faz.</summary>
    public async Task<(HttpResponseMessage Resposta, List<EventoSse> Eventos)> EnviarMensagemAsync(
        Guid campanhaId, Guid conversaId, string texto)
    {
        var resposta = await Http.PostAsJsonAsync(
            $"/api/campanhas/{campanhaId}/conversas/{conversaId}/mensagens", new MensagemRequisicao(texto));
        var eventos = new List<EventoSse>();
        if (resposta.IsSuccessStatusCode)
        {
            await using var corpo = await resposta.Content.ReadAsStreamAsync();
            await foreach (var item in SseParser.Create(corpo).EnumerateAsync())
            {
                eventos.Add(new EventoSse(item.EventType, item.Data));
            }
        }

        return (resposta, eventos);
    }

    public void Dispose() => Http.Dispose();
}
