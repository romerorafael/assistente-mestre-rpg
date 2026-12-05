using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AssistenteMestre.Api.Infraestrutura;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Biblioteca;

/// <summary>Formulário de envio (multipart/form-data).</summary>
public sealed class EnvioDeLivro
{
    [Required(ErrorMessage = "Escolha um arquivo PDF.")]
    public IFormFile? Arquivo { get; set; }

    [Required(ErrorMessage = "Campo obrigatório.")]
    [MaxLength(Livro.TamanhoMaximoTitulo, ErrorMessage = "Texto longo demais.")]
    public string Titulo { get; set; } = string.Empty;

    [MaxLength(Livro.TamanhoMaximoSistema, ErrorMessage = "Texto longo demais.")]
    public string? Sistema { get; set; }

    [MaxLength(Livro.TamanhoMaximoEdicao, ErrorMessage = "Texto longo demais.")]
    public string? Edicao { get; set; }

    /// <summary>Código do idioma (por exemplo, pt-BR); a busca da fatia 3 depende dele.</summary>
    [Required(ErrorMessage = "Campo obrigatório.")]
    [RegularExpression("^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$", ErrorMessage = "Idioma inválido.")]
    [MaxLength(Livro.TamanhoMaximoIdioma, ErrorMessage = "Texto longo demais.")]
    public string Idioma { get; set; } = string.Empty;
}

public sealed record LivroResposta(
    Guid Id,
    string Titulo,
    string? Sistema,
    string? Edicao,
    string Idioma,
    string NomeArquivo,
    long TamanhoBytes,
    SituacaoLivro Situacao,
    string? Erro,
    int? TotalPaginas,
    int? PaginasSemTexto,
    bool PareceEscaneado,
    DateTimeOffset EnviadoEm,
    DateTimeOffset? ProcessadoEm)
{
    public static LivroResposta De(Livro l) => new(
        l.Id, l.Titulo, l.Sistema, l.Edicao, l.Idioma, l.NomeArquivo, l.TamanhoBytes, l.Situacao, l.Erro,
        l.TotalPaginas, l.PaginasSemTexto, l.PareceEscaneado, l.EnviadoEm, l.ProcessadoEm);
}

/// <summary>Livro e os números das páginas sem texto, que ficam fora da consulta.</summary>
public sealed record LivroDetalheResposta(LivroResposta Livro, int[] NumerosSemTexto);

public sealed record PaginaResposta(int Numero, string? NumeroImpresso, string Texto, bool TemTexto, int TotalPaginas);

public static partial class BibliotecaEndpoints
{
    public static RouteGroupBuilder MapBiblioteca(this RouteGroupBuilder api)
    {
        var limite = ((IEndpointRouteBuilder)api).ServiceProvider.GetRequiredService<IOptions<BibliotecaOpcoes>>().Value.TamanhoMaximoBytes;
        var limiteDaRequisicao = limite + (1024 * 1024); // folga para os outros campos do formulário

        var livros = api.MapGroup("/livros").WithTags("Biblioteca").RequireAuthorization();

        livros.MapPost("/", EnviarAsync)
            .DisableAntiforgery() // o CSRF já é validado pelo filtro do grupo /api (ProtecaoCsrf)
            .Accepts<EnvioDeLivro>("multipart/form-data")
            .WithMetadata(
                new RequestSizeLimitAttribute(limiteDaRequisicao),
                new RequestFormLimitsAttribute { MultipartBodyLengthLimit = limiteDaRequisicao })
            .WithSummary("Envia um PDF para a biblioteca; o texto é extraído em segundo plano.");

        livros.MapGet("/", ListarAsync)
            .WithSummary("Livros do mestre logado, com a situação do processamento.");

        livros.MapGet("/{id:guid}", ObterAsync)
            .WithSummary("Um livro e as páginas sem texto.");

        livros.MapGet("/{id:guid}/paginas/{numero:int}", ObterPaginaAsync)
            .WithSummary("Texto de uma página do PDF.");

        livros.MapDelete("/{id:guid}", ExcluirAsync)
            .WithSummary("Exclui o livro, o texto e o arquivo.");

        return livros;
    }

    private static async Task<Results<Created<LivroResposta>, ValidationProblem, ProblemHttpResult>> EnviarAsync(
        [FromForm] EnvioDeLivro envio,
        ClaimsPrincipal principal,
        AppDbContext db,
        IArmazenamentoDeArquivos arquivos,
        SinalDeProcessamento sinal,
        TimeProvider relogio,
        IOptions<BibliotecaOpcoes> opcoes,
        ILoggerFactory logs,
        CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var arquivo = envio.Arquivo!;
        var limite = opcoes.Value;

        if (arquivo.Length == 0 || arquivo.Length > limite.TamanhoMaximoBytes)
        {
            return ErroNoArquivo($"O arquivo precisa ter entre 1 byte e {limite.TamanhoMaximoBytes / (1024 * 1024)} MB.");
        }

        if (!await ComecaComoPdfAsync(arquivo, cancelamento))
        {
            return ErroNoArquivo("O arquivo não é um PDF.");
        }

        // Verificação simples: dois envios simultâneos podem passar do limite por um livro.
        // Aceitável com um ou dois usuários; não é uma barreira de segurança.
        if (await db.Livros.CountAsync(l => l.MestreId == mestreId, cancelamento) >= limite.LivrosPorMestre)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: $"Limite de {limite.LivrosPorMestre} livros atingido. Exclua um livro para enviar outro.");
        }

        var livro = Livro.Criar(
            mestreId, envio.Titulo, envio.Sistema, envio.Edicao, envio.Idioma,
            arquivo.FileName, arquivo.Length, relogio.GetUtcNow());

        // Primeiro o arquivo, depois a linha: o processador nunca encontra livro sem arquivo.
        await using (var conteudo = arquivo.OpenReadStream())
        {
            await arquivos.SalvarAsync(livro.ChaveDoArquivo, conteudo, cancelamento);
        }

        try
        {
            db.Livros.Add(livro);
            await db.SaveChangesAsync(cancelamento);
        }
        catch
        {
            ExcluirArquivo(arquivos, livro, logs);
            throw;
        }

        sinal.Avisar();
        return TypedResults.Created($"/api/livros/{livro.Id}", LivroResposta.De(livro));
    }

    private static async Task<Ok<LivroResposta[]>> ListarAsync(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var livros = await db.Livros
            .AsNoTracking()
            .Where(l => l.MestreId == mestreId)
            .OrderByDescending(l => l.EnviadoEm)
            .ToListAsync(cancelamento);
        return TypedResults.Ok(livros.Select(LivroResposta.De).ToArray());
    }

    private static async Task<Results<Ok<LivroDetalheResposta>, NotFound>> ObterAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var livro = await db.Livros.AsNoTracking()
            .SingleOrDefaultAsync(l => l.Id == id && l.MestreId == mestreId, cancelamento);
        if (livro is null)
        {
            return TypedResults.NotFound();
        }

        var semTexto = await db.Paginas
            .Where(p => p.LivroId == id && !p.TemTexto)
            .OrderBy(p => p.Numero)
            .Select(p => p.Numero)
            .ToArrayAsync(cancelamento);
        return TypedResults.Ok(new LivroDetalheResposta(LivroResposta.De(livro), semTexto));
    }

    private static async Task<Results<Ok<PaginaResposta>, NotFound>> ObterPaginaAsync(
        Guid id, int numero, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        // O join com livros garante o dono: o id do livro sozinho não basta.
        var pagina = await db.Paginas.AsNoTracking()
            .Where(p => p.LivroId == id && p.Numero == numero)
            .Join(
                db.Livros.Where(l => l.MestreId == mestreId),
                p => p.LivroId,
                l => l.Id,
                (p, l) => new PaginaResposta(p.Numero, p.NumeroImpresso, p.Texto, p.TemTexto, l.TotalPaginas ?? 0))
            .SingleOrDefaultAsync(cancelamento);
        return pagina is null ? TypedResults.NotFound() : TypedResults.Ok(pagina);
    }

    private static async Task<Results<NoContent, NotFound>> ExcluirAsync(
        Guid id,
        ClaimsPrincipal principal,
        AppDbContext db,
        IArmazenamentoDeArquivos arquivos,
        ILoggerFactory logs,
        CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var livro = await db.Livros.SingleOrDefaultAsync(l => l.Id == id && l.MestreId == mestreId, cancelamento);
        if (livro is null)
        {
            return TypedResults.NotFound();
        }

        db.Livros.Remove(livro); // as páginas saem junto (cascade no banco)
        await db.SaveChangesAsync(cancelamento);
        ExcluirArquivo(arquivos, livro, logs);
        return TypedResults.NoContent();
    }

    /// <summary>A especificação aceita a assinatura nos primeiros 1024 bytes.</summary>
    private static async Task<bool> ComecaComoPdfAsync(IFormFile arquivo, CancellationToken cancelamento)
    {
        var inicio = new byte[1024];
        await using var conteudo = arquivo.OpenReadStream();
        var lidos = await conteudo.ReadAtLeastAsync(inicio, inicio.Length, throwOnEndOfStream: false, cancelamento);
        return inicio.AsSpan(0, lidos).IndexOf("%PDF-"u8) >= 0;
    }

    /// <summary>
    /// Melhor esforço: o banco já não aponta para o arquivo. Uma sobra no disco não
    /// aparece para ninguém, mas fica registrada para limpeza manual.
    /// </summary>
    private static void ExcluirArquivo(IArmazenamentoDeArquivos arquivos, Livro livro, ILoggerFactory logs)
    {
        try
        {
            arquivos.Excluir(livro.ChaveDoArquivo);
        }
        catch (IOException e)
        {
            LogArquivoNaoExcluido(logs.CreateLogger(typeof(BibliotecaEndpoints)), livro.Id, e);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Arquivo do livro {LivroId} não foi excluído.")]
    private static partial void LogArquivoNaoExcluido(ILogger log, Guid livroId, Exception erro);

    private static ValidationProblem ErroNoArquivo(string mensagem) =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]> { ["Arquivo"] = [mensagem] },
            title: "Dados inválidos.");
}
