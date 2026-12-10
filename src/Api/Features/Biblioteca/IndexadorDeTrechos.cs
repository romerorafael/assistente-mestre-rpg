using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector;

namespace AssistenteMestre.Api.Features.Biblioteca;

/// <summary>Acorda o indexador quando um livro termina de ser processado.</summary>
public sealed class SinalDeIndexacao : Sinal;

/// <summary>
/// Prepara os livros processados para a consulta: divide o texto em trechos e pede à IA
/// um vetor para cada um (ADR 0005). Roda em segundo plano, como o processador (ADR 0009).
///
/// A fila é o próprio banco: o livro concluído sem trechos do modelo atual, e o trecho
/// sem vetor. Por isso a indexação continua de onde parou depois de um reinício ou de
/// uma queda do Ollama, sem refazer o que já foi feito.
/// </summary>
public sealed partial class IndexadorDeTrechos(
    IServiceScopeFactory escopos,
    SinalDeIndexacao sinal,
    TimeProvider relogio,
    IOptions<BibliotecaOpcoes> opcoes,
    IOptions<IaOpcoes> opcoesDaIa,
    ILogger<IndexadorDeTrechos> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var parada = stoppingToken;
        while (!parada.IsCancellationRequested)
        {
            try
            {
                while (await ProximoLivroAsync(parada) is { } livroId)
                {
                    await IndexarAsync(livroId, parada);
                }
            }
            catch (OperationCanceledException) when (parada.IsCancellationRequested)
            {
                return;
            }
            catch (IaIndisponivelException e)
            {
                // Passageiro: o livro continua na fila e a próxima volta tenta de novo.
                LogIaIndisponivel(e.Message);
            }
            catch (Exception e)
            {
                // Uma exceção não tratada num BackgroundService derruba a API inteira.
                LogFalhaNaFila(e);
            }

            try
            {
                await sinal.EsperarAsync(TimeSpan.FromSeconds(opcoes.Value.SegundosEntreVerificacoes), parada);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task<Guid?> ProximoLivroAsync(CancellationToken parada)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var modelo = escopo.ServiceProvider.GetRequiredService<IGeradorDeVetores>().Modelo;
        var ids = await db.Livros
            .Where(l => l.Situacao == SituacaoLivro.Concluido
                && l.ErroDaIndexacao == null
                && (l.IndexadoEm == null || l.ModeloDosVetores != modelo))
            .OrderBy(l => l.ProcessadoEm)
            .Select(l => l.Id)
            .Take(1)
            .ToListAsync(parada);
        return ids.Count == 0 ? null : ids[0];
    }

    private async Task IndexarAsync(Guid livroId, CancellationToken parada)
    {
        try
        {
            await CriarTrechosSeNecessarioAsync(livroId, parada);
            while (await GerarVetoresDoProximoLoteAsync(livroId, parada))
            {
            }

            await ConcluirAsync(livroId, parada);
        }
        catch (Exception e) when (e is not (OperationCanceledException or IaIndisponivelException))
        {
            if (!await LivroExisteAsync(livroId))
            {
                return; // excluído durante a indexação: não há o que salvar
            }

            LogFalhaNoLivro(livroId, e);
            await using var escopo = escopos.CreateAsyncScope();
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Livros
                .Where(l => l.Id == livroId)
                .ExecuteUpdateAsync(l => l.SetProperty(
                    x => x.ErroDaIndexacao,
                    "Não foi possível preparar o livro para a consulta. Envie o arquivo de novo."), CancellationToken.None);
        }
    }

    /// <summary>
    /// Cria os trechos de todas as páginas com texto numa só transação, se ainda não
    /// existirem para o modelo atual. Páginas sem texto ficam de fora (fatia 2).
    /// </summary>
    private async Task CriarTrechosSeNecessarioAsync(Guid livroId, CancellationToken parada)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var modelo = escopo.ServiceProvider.GetRequiredService<IGeradorDeVetores>().Modelo;
        var livro = await db.Livros.SingleOrDefaultAsync(l => l.Id == livroId, parada);
        if (livro is null || livro.ModeloDosVetores == modelo)
        {
            return;
        }

        var dicionario = DicionarioDeBusca.De(livro.Idioma);
        var paginas = await db.Paginas
            .AsNoTracking()
            .Where(p => p.LivroId == livroId && p.TemTexto)
            .OrderBy(p => p.Numero)
            .Select(p => new { p.Numero, p.Texto })
            .ToListAsync(parada);

        await using var transacao = await db.Database.BeginTransactionAsync(parada);
        await db.Trechos.Where(t => t.LivroId == livroId).ExecuteDeleteAsync(parada);
        db.Trechos.AddRange(paginas
            .SelectMany(p => DivisorDeTrechos.Dividir(p.Numero, p.Texto))
            .Select(t => new Trecho(livroId, t.Pagina, t.Ordem, t.Texto, dicionario)));
        livro.IniciarIndexacao(modelo);
        await db.SaveChangesAsync(parada);
        // As palavras da busca textual são calculadas pelo próprio banco, com o dicionário
        // do idioma. O nome do dicionário vem de uma lista fixa (DicionarioDeBusca).
        await db.Database.ExecuteSqlAsync(
            $"UPDATE trechos SET palavras = to_tsvector(dicionario::regconfig, texto) WHERE livro_id = {livroId}",
            parada);
        await transacao.CommitAsync(parada);
        LogTrechosCriados(livroId, paginas.Count);
    }

    /// <summary>Gera os vetores de um lote de trechos. Falso quando não há mais nenhum sem vetor.</summary>
    private async Task<bool> GerarVetoresDoProximoLoteAsync(Guid livroId, CancellationToken parada)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var gerador = escopo.ServiceProvider.GetRequiredService<IGeradorDeVetores>();
        var lote = await db.Trechos
            .Where(t => t.LivroId == livroId && t.Vetor == null)
            .OrderBy(t => t.Pagina).ThenBy(t => t.Ordem)
            .Take(opcoesDaIa.Value.TrechosPorLote)
            .ToListAsync(parada);
        if (lote.Count == 0)
        {
            return false;
        }

        var vetores = await gerador.GerarAsync(lote.Select(t => t.Texto).ToList(), parada);
        for (var i = 0; i < lote.Count; i++)
        {
            lote[i].DefinirVetor(new Vector(vetores[i]));
        }

        await db.SaveChangesAsync(parada);
        return true;
    }

    private async Task ConcluirAsync(Guid livroId, CancellationToken parada)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var modelo = escopo.ServiceProvider.GetRequiredService<IGeradorDeVetores>().Modelo;
        var agora = relogio.GetUtcNow();
        // A condição no modelo evita marcar como pronto um livro que foi reprocessado no meio.
        var marcados = await db.Livros
            .Where(l => l.Id == livroId && l.ModeloDosVetores == modelo)
            .ExecuteUpdateAsync(l => l.SetProperty(x => x.IndexadoEm, agora), parada);
        if (marcados == 1)
        {
            LogIndexado(livroId);
        }
    }

    private async Task<bool> LivroExisteAsync(Guid livroId)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Livros.AnyAsync(l => l.Id == livroId);
    }

    // Os logs têm só ids e contagens: nunca título nem texto do livro.
    [LoggerMessage(Level = LogLevel.Information, Message = "Livro {LivroId}: trechos criados a partir de {Paginas} páginas.")]
    private partial void LogTrechosCriados(Guid livroId, int paginas);

    [LoggerMessage(Level = LogLevel.Information, Message = "Livro {LivroId} pronto para consulta.")]
    private partial void LogIndexado(Guid livroId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Indexação em espera: {Motivo}")]
    private partial void LogIaIndisponivel(string motivo);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha ao indexar o livro {LivroId}.")]
    private partial void LogFalhaNoLivro(Guid livroId, Exception erro);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha ao processar a fila de indexação.")]
    private partial void LogFalhaNaFila(Exception erro);
}
