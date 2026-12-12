using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.Features.Campanhas;

/// <summary>Texto da campanha, como o mestre escreve. Só o nome é obrigatório.</summary>
public class DadosDaCampanha
{
    [Required(ErrorMessage = "Informe o nome.")]
    [MaxLength(Campanha.TamanhoMaximoNome, ErrorMessage = "Texto longo demais.")]
    public string Nome { get; set; } = string.Empty;

    [MaxLength(Campanha.TamanhoMaximoSistema, ErrorMessage = "Texto longo demais.")]
    public string? Sistema { get; set; }

    [MaxLength(Campanha.TamanhoMaximoEdicao, ErrorMessage = "Texto longo demais.")]
    public string? Edicao { get; set; }

    [MaxLength(Campanha.TamanhoMaximoAmbientacao, ErrorMessage = "Texto longo demais.")]
    public string? Ambientacao { get; set; }

    [MaxLength(Campanha.TamanhoMaximoHistoriaTroncal, ErrorMessage = "Texto longo demais.")]
    public string? HistoriaTroncal { get; set; }

    [MaxLength(Campanha.TamanhoMaximoAnotacoes, ErrorMessage = "Texto longo demais.")]
    public string? Anotacoes { get; set; }
}

/// <summary>Os mesmos dados, mais a versão lida pela tela (controle otimista).</summary>
public sealed class AlteracaoDaCampanha : DadosDaCampanha
{
    public uint Versao { get; set; }
}

/// <summary>Substitui o conjunto de livros da campanha.</summary>
public sealed record LivrosDaCampanhaRequisicao(
    [property: Required]
    [property: MaxLength(LivrosDaCampanhaRequisicao.Maximo, ErrorMessage = "Livros demais.")]
    Guid[] LivroIds)
{
    /// <summary>Folga sobre o limite de livros por conta; só impede listas absurdas.</summary>
    public const int Maximo = 100;
}

public sealed record CampanhaResumo(
    Guid Id, string Nome, string? Sistema, string? Edicao, int QuantidadeDeLivros, DateTimeOffset AtualizadaEm);

public sealed record LivroDaCampanhaResposta(Guid Id, string Titulo, string? Sistema, string? Edicao, bool ProntoParaConsulta);

public sealed record CampanhaResposta(
    Guid Id,
    string Nome,
    string? Sistema,
    string? Edicao,
    string? Ambientacao,
    string? HistoriaTroncal,
    string? Anotacoes,
    uint Versao,
    DateTimeOffset CriadaEm,
    DateTimeOffset AtualizadaEm,
    LivroDaCampanhaResposta[] Livros,
    AlertaDeEdicao[] Alertas);

public static class CampanhasEndpoints
{
    /// <summary>Não é uma barreira de segurança, só um teto contra uso acidental.</summary>
    public const int CampanhasPorMestre = 50;

    public static RouteGroupBuilder MapCampanhas(this RouteGroupBuilder api)
    {
        var campanhas = api.MapGroup("/campanhas").WithTags("Campanhas").RequireAuthorization();

        campanhas.MapGet("/", ListarAsync)
            .WithSummary("Campanhas do mestre logado.");

        campanhas.MapPost("/", CriarAsync)
            .WithSummary("Cria uma campanha.");

        campanhas.MapGet("/{id:guid}", ObterAsync)
            .WithSummary("Uma campanha, com os livros e os alertas de edição.");

        campanhas.MapPut("/{id:guid}", AlterarAsync)
            .WithSummary("Altera o texto da campanha. Responde 409 se outra aba salvou antes.");

        campanhas.MapPut("/{id:guid}/livros", DefinirLivrosAsync)
            .WithSummary("Define os livros que a campanha consulta.");

        campanhas.MapDelete("/{id:guid}", ExcluirAsync)
            .WithSummary("Exclui a campanha e tudo o que pertence a ela. Os livros continuam na biblioteca.");

        return campanhas;
    }

    private static async Task<Ok<CampanhaResumo[]>> ListarAsync(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var campanhas = await db.Campanhas.AsNoTracking()
            .Where(c => c.MestreId == mestreId)
            .OrderByDescending(c => c.AtualizadaEm)
            .Select(c => new CampanhaResumo(
                c.Id, c.Nome, c.Sistema, c.Edicao,
                db.LivrosDasCampanhas.Count(l => l.CampanhaId == c.Id),
                c.AtualizadaEm))
            .ToArrayAsync(cancelamento);
        return TypedResults.Ok(campanhas);
    }

    private static async Task<Results<Created<CampanhaResposta>, ProblemHttpResult>> CriarAsync(
        DadosDaCampanha dados,
        ClaimsPrincipal principal,
        AppDbContext db,
        IGeradorDeVetores vetores,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        if (await db.Campanhas.CountAsync(c => c.MestreId == mestreId, cancelamento) >= CampanhasPorMestre)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: $"Limite de {CampanhasPorMestre} campanhas atingido.");
        }

        var campanha = Campanha.Criar(mestreId, dados, relogio.GetUtcNow());
        db.Campanhas.Add(campanha);
        await db.SaveChangesAsync(cancelamento);
        var resposta = await MontarRespostaAsync(db, campanha, vetores.Modelo, cancelamento);
        return TypedResults.Created($"/api/campanhas/{campanha.Id}", resposta);
    }

    private static async Task<Results<Ok<CampanhaResposta>, NotFound>> ObterAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, IGeradorDeVetores vetores, CancellationToken cancelamento)
    {
        var campanha = await db.Campanhas.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == id && c.MestreId == principal.IdDoMestre(), cancelamento);
        return campanha is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(await MontarRespostaAsync(db, campanha, vetores.Modelo, cancelamento));
    }

    private static async Task<Results<Ok<CampanhaResposta>, NotFound, ProblemHttpResult>> AlterarAsync(
        Guid id,
        AlteracaoDaCampanha alteracao,
        ClaimsPrincipal principal,
        AppDbContext db,
        IGeradorDeVetores vetores,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        var campanha = await db.Campanhas
            .SingleOrDefaultAsync(c => c.Id == id && c.MestreId == principal.IdDoMestre(), cancelamento);
        if (campanha is null)
        {
            return TypedResults.NotFound();
        }

        // O UPDATE sai com "WHERE xmin = versão da tela". Se outra aba salvou antes, o xmin
        // mudou, nenhuma linha é afetada e o EF lança DbUpdateConcurrencyException.
        db.Entry(campanha).Property(c => c.Versao).OriginalValue = alteracao.Versao;
        campanha.Alterar(alteracao, relogio.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A campanha foi alterada em outra aba ou janela. Copie o seu texto, recarregue a página e aplique de novo.");
        }

        return TypedResults.Ok(await MontarRespostaAsync(db, campanha, vetores.Modelo, cancelamento));
    }

    private static async Task<Results<Ok<CampanhaResposta>, NotFound, ValidationProblem>> DefinirLivrosAsync(
        Guid id,
        LivrosDaCampanhaRequisicao requisicao,
        ClaimsPrincipal principal,
        AppDbContext db,
        IGeradorDeVetores vetores,
        CancellationToken cancelamento)
    {
        var mestreId = principal.IdDoMestre();
        var campanha = await db.Campanhas.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == id && c.MestreId == mestreId, cancelamento);
        if (campanha is null)
        {
            return TypedResults.NotFound();
        }

        // Só livros do próprio mestre: um id de outra conta é tratado como inexistente.
        var pedidos = requisicao.LivroIds.Distinct().ToArray();
        var existentes = await db.Livros
            .Where(l => l.MestreId == mestreId && pedidos.Contains(l.Id))
            .Select(l => l.Id)
            .ToArrayAsync(cancelamento);
        if (existentes.Length != pedidos.Length)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["LivroIds"] = ["Algum livro escolhido não existe mais. Recarregue a página."] },
                title: "Dados inválidos.");
        }

        // Substituição simples do conjunto: apaga e insere na mesma transação do SaveChanges.
        var atuais = await db.LivrosDasCampanhas.Where(l => l.CampanhaId == id).ToListAsync(cancelamento);
        db.LivrosDasCampanhas.RemoveRange(atuais.Where(l => !existentes.Contains(l.LivroId)));
        db.LivrosDasCampanhas.AddRange(existentes
            .Where(livroId => atuais.All(l => l.LivroId != livroId))
            .Select(livroId => new LivroDaCampanha(id, livroId)));
        await db.SaveChangesAsync(cancelamento);

        return TypedResults.Ok(await MontarRespostaAsync(db, campanha, vetores.Modelo, cancelamento));
    }

    private static async Task<Results<NoContent, NotFound>> ExcluirAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        // Os vínculos com livros saem junto (cascade no banco); os livros ficam.
        var excluidas = await db.Campanhas
            .Where(c => c.Id == id && c.MestreId == principal.IdDoMestre())
            .ExecuteDeleteAsync(cancelamento);
        return excluidas == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>A campanha já foi conferida como do mestre; os livros vêm pelo vínculo.</summary>
    private static async Task<CampanhaResposta> MontarRespostaAsync(
        AppDbContext db, Campanha c, string modelo, CancellationToken cancelamento)
    {
        var livros = await db.LivrosDasCampanhas
            .Where(v => v.CampanhaId == c.Id)
            .Join(db.Livros, v => v.LivroId, l => l.Id, (_, l) => l)
            .OrderBy(l => l.Titulo)
            .Select(l => new LivroDaCampanhaResposta(
                l.Id, l.Titulo, l.Sistema, l.Edicao,
                l.Situacao == SituacaoLivro.Concluido && l.IndexadoEm != null && l.ModeloDosVetores == modelo))
            .ToArrayAsync(cancelamento);
        var alertas = ConferenciaDeEdicao.Conferir(
            c.Sistema, c.Edicao, livros.Select(l => new EdicaoDoLivro(l.Sistema, l.Edicao)));
        return new CampanhaResposta(
            c.Id, c.Nome, c.Sistema, c.Edicao, c.Ambientacao, c.HistoriaTroncal, c.Anotacoes,
            c.Versao, c.CriadaEm, c.AtualizadaEm, livros, alertas);
    }
}
