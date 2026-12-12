using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Consulta;

/// <summary>Uma pergunta do gabarito: em que livro e páginas do PDF está a resposta.</summary>
public sealed record ItemDoGabarito(string Pergunta, string Livro, int[] Paginas);

/// <summary>
/// Mede a busca com o gabarito do autor (ADR 0010), sem a IA escrever nada:
/// <c>dotnet run --project src/Api -- avaliacao busca gabarito.json --email mestre@exemplo.com [--repeticoes 3]</c>
///
/// O gabarito fica fora do Git. A saída tem só números: nem a pergunta, nem o título, nem
/// o texto dos livros aparecem, para que o resultado possa ser lido e registrado.
/// </summary>
public static class ComandoAvaliacao
{
    /// <summary>A busca é feita com mais trechos que o normal para mostrar quão longe a página certa ficou.</summary>
    public const int PosicoesMedidas = 20;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static bool EhComando(string[] args) => args is ["avaliacao", ..];

    public static async Task<int> ExecutarAsync(IServiceProvider services, string[] args)
    {
        if (args is not ["avaliacao", "busca", var arquivo, "--email", var email, .. var resto])
        {
            Console.Error.WriteLine("Uso: avaliacao busca <gabarito.json> --email <email> [--repeticoes N]");
            return 2;
        }

        var repeticoes = 3;
        if (resto is ["--repeticoes", var texto] && (!int.TryParse(texto, CultureInfo.InvariantCulture, out repeticoes) || repeticoes < 1))
        {
            Console.Error.WriteLine("--repeticoes precisa ser um número inteiro maior que zero.");
            return 2;
        }

        ItemDoGabarito[] gabarito;
        try
        {
            await using var entrada = File.OpenRead(arquivo);
            gabarito = await JsonSerializer.DeserializeAsync<ItemDoGabarito[]>(entrada, Json) ?? [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Não foi possível ler o gabarito: {e.GetType().Name}.");
            return 2;
        }

        await using var escopo = services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var mestreId = await db.Users.Where(u => u.Email == email).Select(u => (Guid?)u.Id).SingleOrDefaultAsync();
        if (mestreId is null)
        {
            Console.Error.WriteLine("Conta não encontrada.");
            return 2;
        }

        var livros = await db.Livros.Where(l => l.MestreId == mestreId).Select(l => new { l.Id, l.Titulo }).ToListAsync();
        var opcoes = escopo.ServiceProvider.GetRequiredService<IOptions<ConsultaOpcoes>>().Value;
        var busca = new BuscaHibrida(
            db,
            escopo.ServiceProvider.GetRequiredService<IGeradorDeVetores>(),
            Options.Create(new ConsultaOpcoes
            {
                TrechosPorPergunta = PosicoesMedidas,
                CandidatosPorLista = Math.Max(opcoes.CandidatosPorLista, PosicoesMedidas),
            }));

        Console.WriteLine($"{gabarito.Length} perguntas, {repeticoes} repetições, acerto = página certa entre os {opcoes.TrechosPorPergunta} primeiros.");
        var posicoes = new List<int?>();
        var instaveis = 0;
        var tempos = new List<double>();
        for (var i = 0; i < gabarito.Length; i++)
        {
            var item = gabarito[i];
            var livro = livros.FirstOrDefault(l => string.Equals(l.Titulo, item.Livro.Trim(), StringComparison.OrdinalIgnoreCase));
            if (livro is null)
            {
                Console.WriteLine($"#{i + 1}: livro não encontrado na conta (confira o título).");
                continue;
            }

            var resultados = new List<IReadOnlyList<TrechoEncontrado>>();
            for (var r = 0; r < repeticoes; r++)
            {
                var cronometro = Stopwatch.StartNew();
                resultados.Add(await busca.BuscarAsync(mestreId.Value, campanhaId: null, item.Pergunta, CancellationToken.None));
                tempos.Add(cronometro.Elapsed.TotalMilliseconds);
            }

            var estavel = resultados.All(r => r.SequenceEqual(resultados[0]));
            instaveis += estavel ? 0 : 1;
            var posicao = Posicao(resultados[0], livro.Id, item.Paginas);
            posicoes.Add(posicao);
            var onde = posicao is { } p ? $"posição {p}" : $"fora dos {PosicoesMedidas}";
            var marca = posicao <= opcoes.TrechosPorPergunta ? "acerto" : "erro";
            Console.WriteLine($"#{i + 1}: {marca}, {onde}{(estavel ? string.Empty : ", INSTÁVEL entre repetições")}");
        }

        if (posicoes.Count == 0)
        {
            return 1;
        }

        var acertos = posicoes.Count(p => p <= opcoes.TrechosPorPergunta);
        // MRR: média de 1/posição (0 quando não achou). 1,0 = sempre em primeiro.
        var mrr = posicoes.Average(p => p is { } x ? 1.0 / x : 0);
        tempos.Sort();
        Console.WriteLine(string.Create(CultureInfo.GetCultureInfo("pt-BR"),
            $"Acertos: {acertos} de {posicoes.Count}. MRR: {mrr:0.00}. Instáveis: {instaveis}. Busca (mediana, com o vetor da pergunta): {tempos[tempos.Count / 2]:0} ms."));
        return 0;
    }

    /// <summary>Posição (a partir de 1) do primeiro trecho do livro numa das páginas esperadas.</summary>
    public static int? Posicao(IReadOnlyList<TrechoEncontrado> resultado, Guid livroId, int[] paginas)
    {
        for (var i = 0; i < resultado.Count; i++)
        {
            if (resultado[i].LivroId == livroId && paginas.Contains(resultado[i].Pagina))
            {
                return i + 1;
            }
        }

        return null;
    }
}
