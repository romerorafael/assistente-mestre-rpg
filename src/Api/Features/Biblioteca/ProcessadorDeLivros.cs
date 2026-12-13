using AssistenteMestre.Api.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AssistenteMestre.Api.Features.Biblioteca;

/// <summary>Acorda o processador quando um livro é enviado, sem esperar o intervalo.</summary>
public sealed class SinalDeProcessamento : Sinal;

/// <summary>
/// Processa os PDFs em segundo plano, na própria API (ADR 0009). A fila é a tabela
/// livros: nada se perde num reinício, porque o estado está no banco.
/// </summary>
public sealed partial class ProcessadorDeLivros(
    IServiceScopeFactory escopos,
    IArmazenamentoDeArquivos arquivos,
    SinalDeProcessamento sinal,
    SinalDeIndexacao sinalDeIndexacao,
    TimeProvider relogio,
    IOptions<BibliotecaOpcoes> opcoes,
    ILogger<ProcessadorDeLivros> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var parada = stoppingToken;
        await RetomarInterrompidosAsync(parada);

        while (!parada.IsCancellationRequested)
        {
            try
            {
                while (await ReservarProximoAsync(parada) is { } livroId)
                {
                    await ProcessarAsync(livroId, parada);
                }
            }
            catch (OperationCanceledException) when (parada.IsCancellationRequested)
            {
                return;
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

    /// <summary>
    /// Um livro "processando" ao iniciar foi interrompido por um reinício: volta para a fila.
    /// Seguro porque só existe uma instância da API (ADR 0011).
    /// </summary>
    private async Task RetomarInterrompidosAsync(CancellationToken parada)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Livros
            .Where(l => l.Situacao == SituacaoLivro.Processando)
            .ExecuteUpdateAsync(l => l.SetProperty(x => x.Situacao, SituacaoLivro.Pendente), parada);
    }

    /// <summary>
    /// Pega o livro pendente mais antigo e o marca como processando num único comando.
    /// O SKIP LOCKED faz dois processadores (se um dia existirem) pegarem livros diferentes.
    /// </summary>
    private async Task<Guid?> ReservarProximoAsync(CancellationToken parada)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var reservados = await db.Database.SqlQuery<Guid>($"""
            UPDATE livros SET situacao = {nameof(SituacaoLivro.Processando)}, tentativas = tentativas + 1
            WHERE id = (
                SELECT id FROM livros
                WHERE situacao = {nameof(SituacaoLivro.Pendente)}
                ORDER BY enviado_em
                LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING id AS "Value"
            """).ToListAsync(parada);
        return reservados.Count == 0 ? null : reservados[0];
    }

    private async Task ProcessarAsync(Guid livroId, CancellationToken parada)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var livro = await db.Livros.SingleOrDefaultAsync(l => l.Id == livroId, parada);
        if (livro is null)
        {
            return; // excluído entre a reserva e a leitura
        }

        if (livro.ExcedeuTentativas)
        {
            livro.Falhar("O processamento foi interrompido várias vezes. Envie o arquivo de novo.", relogio.GetUtcNow());
            await db.SaveChangesAsync(parada);
            return;
        }

        IReadOnlyList<PaginaExtraida> paginas;
        ResultadoDoOcr ocr;
        bool passouPeloOcr;
        try
        {
            await using (var pdf = arquivos.AbrirLeitura(livro.ChaveDoArquivo))
            {
                paginas = ExtratorDePdf.Extrair(pdf, parada);
            }

            passouPeloOcr = paginas.Any(p => !p.TemTexto);

            var leitura = escopo.ServiceProvider.GetRequiredService<LeituraPorOcr>();
            ocr = await leitura.LerAsync(
                () => arquivos.AbrirLeitura(livro.ChaveDoArquivo),
                paginas,
                livro.Idioma,
                (feitas, total) => InformarProgressoAsync(livroId, feitas, total, parada),
                parada);
            paginas = ocr.Paginas;
        }
        catch (OperationCanceledException) when (parada.IsCancellationRequested)
        {
            // A API está parando: o livro volta para a fila sem gastar uma tentativa.
            await db.Livros
                .Where(l => l.Id == livroId)
                .ExecuteUpdateAsync(l => l
                    .SetProperty(x => x.Situacao, SituacaoLivro.Pendente)
                    .SetProperty(x => x.Tentativas, x => x.Tentativas - 1), CancellationToken.None);
            throw;
        }
        catch (PdfInvalidoException e)
        {
            LogPdfInvalido(livroId, e);
            livro.Falhar(e.Message, relogio.GetUtcNow());
            await db.SaveChangesAsync(parada);
            return;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return; // excluído durante o processamento
        }

        await using var transacao = await db.Database.BeginTransactionAsync(parada);
        // Reprocessar o mesmo livro não duplica páginas.
        await db.Paginas.Where(p => p.LivroId == livroId).ExecuteDeleteAsync(parada);
        db.Paginas.AddRange(paginas.Select(p => new PaginaDoLivro(livroId, p.Numero, p.Texto, p.TemTexto, p.LidaPorOcr)));
        livro.Concluir(
            paginas.Count,
            paginas.Count(p => !p.TemTexto),
            // Vazio: o OCR não rodou (nenhuma página sem texto). Zero: rodou e não leu nada.
            passouPeloOcr ? ocr.Tentadas : null,
            passouPeloOcr ? ocr.Lidas : null,
            ocr.Aviso,
            relogio.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(parada);
            await transacao.CommitAsync(parada);
        }
        catch (DbUpdateException)
        {
            if (await LivroExisteAsync(livroId))
            {
                throw;
            }

            return; // excluído enquanto o texto era extraído: não há o que salvar
        }

        LogProcessado(livroId, paginas.Count);
        sinalDeIndexacao.Avisar();
    }

    /// <summary>
    /// O OCR de um livro escaneado leva minutos: a tela mostra quantas páginas já foram.
    /// Grava a cada 5 páginas, num comando à parte, para não pesar no banco.
    /// </summary>
    private async Task InformarProgressoAsync(Guid livroId, int feitas, int total, CancellationToken parada)
    {
        if (feitas != 1 && feitas % 5 != 0)
        {
            return;
        }

        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Livros
            .Where(l => l.Id == livroId)
            .ExecuteUpdateAsync(l => l
                .SetProperty(x => x.PaginasParaOcr, total)
                .SetProperty(x => x.PaginasLidasPorOcr, feitas), parada);
    }

    private async Task<bool> LivroExisteAsync(Guid livroId)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Livros.AnyAsync(l => l.Id == livroId);
    }

    // Os logs têm só ids e contagens: nunca título, nome de arquivo ou texto do livro.
    [LoggerMessage(Level = LogLevel.Information, Message = "Livro {LivroId} processado: {Paginas} páginas.")]
    private partial void LogProcessado(Guid livroId, int paginas);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Livro {LivroId} recusado: PDF inválido.")]
    private partial void LogPdfInvalido(Guid livroId, Exception erro);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha ao processar a fila de livros.")]
    private partial void LogFalhaNaFila(Exception erro);
}
