using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Infraestrutura.Ia;

/// <summary>
/// Chama a API REST do Ollama direto com HttpClient (decisão do autor na fatia 3): sem
/// pacote extra e com controle das opções que a fatia 0 mediu (num_gpu, keep_alive).
/// </summary>
public sealed class ClienteOllama(HttpClient http, IOptions<IaOpcoes> opcoes) : IGeradorDeVetores, IModeloDeLinguagem
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Modelo => opcoes.Value.ModeloDeVetores;

    public async Task<IReadOnlyList<float[]>> GerarAsync(IReadOnlyList<string> textos, CancellationToken cancelamento)
    {
        var ia = opcoes.Value;
        var pedido = new PedidoDeVetores(
            ia.ModeloDeVetores,
            textos,
            ia.ManterCarregado,
            new OpcoesDoModelo(ia.CamadasNaPlacaVetores));

        using var resposta = await EnviarAsync(
            new HttpRequestMessage(HttpMethod.Post, "api/embed") { Content = JsonContent.Create(pedido, options: Json) },
            HttpCompletionOption.ResponseContentRead,
            cancelamento);
        var corpo = await resposta.Content.ReadFromJsonAsync<RespostaDeVetores>(Json, cancelamento);
        if (corpo?.Embeddings is not { } vetores || vetores.Length != textos.Count)
        {
            throw new InvalidOperationException("O Ollama devolveu uma quantidade de vetores diferente da pedida.");
        }

        return vetores;
    }

    public async IAsyncEnumerable<string> ResponderAsync(
        IReadOnlyList<MensagemDoChat> mensagens,
        [EnumeratorCancellation] CancellationToken cancelamento)
    {
        var ia = opcoes.Value;
        var pedido = new PedidoDeChat(
            ia.ModeloDeResposta,
            mensagens.Select(m => new MensagemOllama(m.Papel == PapelNoChat.Sistema ? "system" : "user", m.Conteudo)).ToList(),
            Stream: true,
            Think: false, // sem raciocínio estendido: na fatia 0 ele levou 135 s numa consulta curta
            ia.ManterCarregado,
            new OpcoesDoModelo(ia.CamadasNaPlacaResposta, ia.TamanhoDoContexto, ia.MaximoDeTokens));

        // ResponseHeadersRead: o texto é lido conforme chega, sem esperar a resposta inteira.
        using var resposta = await EnviarAsync(
            new HttpRequestMessage(HttpMethod.Post, "api/chat") { Content = JsonContent.Create(pedido, options: Json) },
            HttpCompletionOption.ResponseHeadersRead,
            cancelamento);
        await using var corpo = await resposta.Content.ReadAsStreamAsync(cancelamento);
        using var leitor = new StreamReader(corpo);

        // O Ollama manda uma linha JSON por pedaço, e a última traz "done": true.
        while (await leitor.ReadLineAsync(cancelamento) is { } linha)
        {
            if (linha.Length == 0)
            {
                continue;
            }

            var pedaco = JsonSerializer.Deserialize<PedacoDoChat>(linha, Json);
            if (!string.IsNullOrEmpty(pedaco?.Message?.Content))
            {
                yield return pedaco.Message.Content;
            }

            if (pedaco?.Done == true)
            {
                yield break;
            }
        }
    }

    /// <summary>Converte falhas de rede e erros HTTP em <see cref="IaIndisponivelException"/>.</summary>
    private async Task<HttpResponseMessage> EnviarAsync(
        HttpRequestMessage pedido, HttpCompletionOption quando, CancellationToken cancelamento)
    {
        HttpResponseMessage resposta;
        try
        {
            resposta = await http.SendAsync(pedido, quando, cancelamento);
        }
        catch (HttpRequestException e)
        {
            throw new IaIndisponivelException("A IA local não respondeu. Confira se o Ollama está aberto.", e);
        }
        catch (TaskCanceledException e) when (!cancelamento.IsCancellationRequested)
        {
            throw new IaIndisponivelException("A IA local demorou demais para responder.", e);
        }
        finally
        {
            pedido.Dispose();
        }

        if (!resposta.IsSuccessStatusCode)
        {
            var codigo = (int)resposta.StatusCode;
            resposta.Dispose();
            // O corpo do erro pode repetir o texto enviado: não vai para a mensagem nem para o log.
            throw new IaIndisponivelException(codigo == 404
                ? "O modelo configurado não está instalado no Ollama."
                : $"A IA local recusou o pedido (HTTP {codigo}).");
        }

        return resposta;
    }

    private sealed record PedidoDeChat(
        string Model,
        IReadOnlyList<MensagemOllama> Messages,
        bool Stream,
        bool Think,
        [property: JsonPropertyName("keep_alive")] string KeepAlive,
        OpcoesDoModelo Options);

    private sealed record MensagemOllama(string Role, string Content);

    private sealed record PedacoDoChat(MensagemOllama? Message, bool Done);

    private sealed record PedidoDeVetores(
        string Model,
        IReadOnlyList<string> Input,
        [property: JsonPropertyName("keep_alive")] string KeepAlive,
        OpcoesDoModelo Options);

    private sealed record OpcoesDoModelo(
        [property: JsonPropertyName("num_gpu"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? NumGpu,
        [property: JsonPropertyName("num_ctx"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? NumCtx = null,
        [property: JsonPropertyName("num_predict"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? NumPredict = null);

    private sealed record RespostaDeVetores(float[][]? Embeddings);
}
