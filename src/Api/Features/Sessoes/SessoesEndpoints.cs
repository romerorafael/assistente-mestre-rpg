using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Infraestrutura;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.Features.Sessoes;

public class DadosDaSessao
{
    public DateOnly Data { get; set; }

    [MaxLength(Sessao.TamanhoMaximoPlano, ErrorMessage = "Texto longo demais.")]
    public string? Plano { get; set; }

    /// <summary>Personagens da campanha presentes; os demais ficam ausentes (decisão 3).</summary>
    [MaxLength(SessoesEndpoints.PersonagensPorSessao, ErrorMessage = "Personagens demais.")]
    public Guid[] PersonagensPresentes { get; set; } = [];
}

/// <summary>Os mesmos dados, mais a versão lida pela tela (controle otimista).</summary>
public sealed class AlteracaoDaSessao : DadosDaSessao
{
    public uint Versao { get; set; }
}

/// <summary>
/// Rota própria para o resumo: o formulário da sessão não o envia, e salvar data e presenças
/// não pode apagar o encerramento.
/// </summary>
public sealed class ResumoDaSessao
{
    [MaxLength(Sessao.TamanhoMaximoResumo, ErrorMessage = "Texto longo demais.")]
    public string? Resumo { get; set; }

    public uint Versao { get; set; }
}

/// <summary>Com resumo, a sessão está encerrada (decisão 2 da fatia 7).</summary>
public sealed record SessaoResposta(
    Guid Id,
    DateOnly Data,
    string? Plano,
    string? Resumo,
    Guid[] PersonagensPresentes,
    uint Versao,
    DateTimeOffset AtualizadaEm);

public static class SessoesEndpoints
{
    /// <summary>
    /// A sessão encerrada mais recente da campanha (decisão 9 da fatia 7). Na Mesa, a da noite
    /// fica de fora, e só contam as de data até a dela: uma sessão futura não foi jogada antes.
    /// </summary>
    internal static Task<UltimaSessaoParaIa?> UltimaEncerradaAsync(
        AppDbContext db, Guid campanhaId, CancellationToken cancelamento, Sessao? antesDe = null)
    {
        var consulta = db.Sessoes.AsNoTracking().Where(s => s.CampanhaId == campanhaId && s.Resumo != null);
        if (antesDe is not null)
        {
            consulta = consulta.Where(s => s.Id != antesDe.Id && s.Data <= antesDe.Data);
        }

        return consulta
            .OrderByDescending(s => s.Data)
            .ThenByDescending(s => s.CriadaEm)
            .Select(s => new UltimaSessaoParaIa(s.Data, s.Resumo!))
            .FirstOrDefaultAsync(cancelamento);
    }

    /// <summary>Tetos contra uso acidental, não barreiras de segurança.</summary>
    public const int SessoesPorCampanha = 300;

    public const int PersonagensPorSessao = 50;

    public static RouteGroupBuilder MapSessoes(this RouteGroupBuilder api)
    {
        var sessoes = api.MapGroup("/campanhas/{campanhaId:guid}/sessoes")
            .WithTags("Sessões")
            .RequireAuthorization();

        sessoes.MapGet("/", ListarAsync)
            .WithSummary("Sessões da campanha, da mais recente para a mais antiga.");
        sessoes.MapGet("/{sessaoId:guid}", ObterAsync)
            .WithSummary("Uma sessão da campanha.");
        sessoes.MapPost("/", CriarAsync)
            .WithSummary("Cria uma sessão com data, plano e personagens presentes.");
        sessoes.MapPut("/{sessaoId:guid}", AlterarAsync)
            .WithSummary("Altera a sessão. Responde 409 se outra aba salvou antes.");
        sessoes.MapPut("/{sessaoId:guid}/resumo", ResumirAsync)
            .WithSummary("Grava o resumo e encerra a sessão; sem texto, reabre. Responde 409 se outra aba salvou antes.");
        sessoes.MapDelete("/{sessaoId:guid}", ExcluirAsync)
            .WithSummary("Exclui a sessão.");

        return sessoes;
    }

    private static async Task<Results<Ok<SessaoResposta[]>, NotFound>> ListarAsync(
        Guid campanhaId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var sessoes = await db.Sessoes.AsNoTracking()
            .Where(s => s.CampanhaId == campanhaId)
            .OrderByDescending(s => s.Data)
            .ThenByDescending(s => s.CriadaEm)
            .ToListAsync(cancelamento);
        var ids = sessoes.Select(s => s.Id).ToArray();
        var presencas = (await db.PresencasNasSessoes.AsNoTracking()
                .Where(p => ids.Contains(p.SessaoId))
                .ToListAsync(cancelamento))
            .ToLookup(p => p.SessaoId, p => p.PersonagemId);
        return TypedResults.Ok(sessoes.Select(s => Resposta(s, presencas[s.Id])).ToArray());
    }

    private static async Task<Results<Ok<SessaoResposta>, NotFound>> ObterAsync(
        Guid campanhaId, Guid sessaoId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var sessao = await db.Sessoes.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == sessaoId && s.CampanhaId == campanhaId, cancelamento);
        if (sessao is null)
        {
            return TypedResults.NotFound();
        }

        var presentes = await db.PresencasNasSessoes.AsNoTracking()
            .Where(p => p.SessaoId == sessaoId)
            .Select(p => p.PersonagemId)
            .ToListAsync(cancelamento);
        return TypedResults.Ok(Resposta(sessao, presentes));
    }

    private static async Task<Results<Created<SessaoResposta>, NotFound, ValidationProblem, ProblemHttpResult>> CriarAsync(
        Guid campanhaId,
        DadosDaSessao dados,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        if (await db.Sessoes.CountAsync(s => s.CampanhaId == campanhaId, cancelamento) >= SessoesPorCampanha)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: $"Limite de {SessoesPorCampanha} sessões por campanha atingido.");
        }

        if (dados.Data == default)
        {
            return SemData();
        }

        var presentes = await PersonagensDaCampanhaAsync(db, campanhaId, dados.PersonagensPresentes, cancelamento);
        if (presentes is null)
        {
            return PersonagemInvalido();
        }

        var sessao = Sessao.Criar(campanhaId, dados.Data, dados.Plano, relogio.GetUtcNow());
        db.Sessoes.Add(sessao);
        db.PresencasNasSessoes.AddRange(presentes.Select(p => new PresencaNaSessao(sessao.Id, p)));
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Created($"/api/campanhas/{campanhaId}/sessoes/{sessao.Id}", Resposta(sessao, presentes));
    }

    private static async Task<Results<Ok<SessaoResposta>, NotFound, ValidationProblem, ProblemHttpResult>> AlterarAsync(
        Guid campanhaId,
        Guid sessaoId,
        AlteracaoDaSessao alteracao,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var sessao = await db.Sessoes
            .SingleOrDefaultAsync(s => s.Id == sessaoId && s.CampanhaId == campanhaId, cancelamento);
        if (sessao is null)
        {
            return TypedResults.NotFound();
        }

        if (alteracao.Data == default)
        {
            return SemData();
        }

        var presentes = await PersonagensDaCampanhaAsync(db, campanhaId, alteracao.PersonagensPresentes, cancelamento);
        if (presentes is null)
        {
            return PersonagemInvalido();
        }

        // A troca das presenças vai no mesmo SaveChanges que a sessão: a versão (xmin) da
        // sessão protege as duas coisas, porque a sessão sempre recebe um UPDATE (AtualizadaEm).
        db.Entry(sessao).Property(s => s.Versao).OriginalValue = alteracao.Versao;
        sessao.Alterar(alteracao.Data, alteracao.Plano, relogio.GetUtcNow());
        var atuais = await db.PresencasNasSessoes.Where(p => p.SessaoId == sessaoId).ToListAsync(cancelamento);
        db.PresencasNasSessoes.RemoveRange(atuais.Where(p => !presentes.Contains(p.PersonagemId)));
        db.PresencasNasSessoes.AddRange(presentes
            .Where(p => atuais.All(a => a.PersonagemId != p))
            .Select(p => new PresencaNaSessao(sessaoId, p)));
        try
        {
            await db.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A sessão foi alterada em outra aba ou janela. Copie o seu texto, recarregue a página e aplique de novo.");
        }

        return TypedResults.Ok(Resposta(sessao, presentes));
    }

    private static async Task<Results<Ok<SessaoResposta>, NotFound, ProblemHttpResult>> ResumirAsync(
        Guid campanhaId,
        Guid sessaoId,
        ResumoDaSessao dados,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var sessao = await db.Sessoes
            .SingleOrDefaultAsync(s => s.Id == sessaoId && s.CampanhaId == campanhaId, cancelamento);
        if (sessao is null)
        {
            return TypedResults.NotFound();
        }

        db.Entry(sessao).Property(s => s.Versao).OriginalValue = dados.Versao;
        sessao.DefinirResumo(dados.Resumo, relogio.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "A sessão foi alterada em outra aba ou janela. Copie o seu texto, recarregue a página e aplique de novo.");
        }

        var presentes = await db.PresencasNasSessoes.AsNoTracking()
            .Where(p => p.SessaoId == sessaoId)
            .Select(p => p.PersonagemId)
            .ToListAsync(cancelamento);
        return TypedResults.Ok(Resposta(sessao, presentes));
    }

    private static async Task<Results<NoContent, NotFound>> ExcluirAsync(
        Guid campanhaId, Guid sessaoId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancelamento)
    {
        if (!await JogadoresEndpoints.CampanhaDoMestreAsync(db, principal, campanhaId, cancelamento))
        {
            return TypedResults.NotFound();
        }

        var excluidas = await db.Sessoes
            .Where(s => s.Id == sessaoId && s.CampanhaId == campanhaId)
            .ExecuteDeleteAsync(cancelamento);
        return excluidas == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    /// <summary>
    /// Os pedidos sem repetição, se todos forem personagens da campanha; senão, null. Um id de
    /// outra campanha (ou de outro mestre) é recusado em vez de ignorado, para a tela saber.
    /// </summary>
    private static async Task<Guid[]?> PersonagensDaCampanhaAsync(
        AppDbContext db, Guid campanhaId, Guid[] pedidos, CancellationToken cancelamento)
    {
        var unicos = pedidos.Distinct().ToArray();
        var existentes = await db.Personagens
            .Where(p => p.CampanhaId == campanhaId && unicos.Contains(p.Id))
            .CountAsync(cancelamento);
        return existentes == unicos.Length ? unicos : null;
    }

    /// <summary>Sem a data no JSON, o DateOnly chega como 01/01/0001.</summary>
    private static ValidationProblem SemData() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["Data"] = ["Informe a data."] });

    private static ValidationProblem PersonagemInvalido() =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["PersonagensPresentes"] = ["Algum personagem escolhido não existe mais. Recarregue a página."],
            });

    private static SessaoResposta Resposta(Sessao s, IEnumerable<Guid> presentes) =>
        new(s.Id, s.Data, s.Plano, s.Resumo, presentes.ToArray(), s.Versao, s.AtualizadaEm);
}
