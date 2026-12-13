using AssistenteMestre.Api.Infraestrutura;
using AssistenteMestre.Api.Infraestrutura.Ia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector;

namespace AssistenteMestre.Api.Features.Consulta;

/// <summary>Trecho achado pela busca. Livro e página vêm do banco (ADR 0013).</summary>
/// <param name="LidaPorOcr">A página foi lida por OCR (ADR 0018): a tela pede para conferir no PDF.</param>
public sealed record TrechoEncontrado(
    Guid LivroId,
    string Livro,
    int Pagina,
    string? PaginaImpressa,
    int Ordem,
    string Texto,
    bool LidaPorOcr);

/// <summary>
/// Busca híbrida (ADR 0005): uma lista por significado (vetores) e outra por palavras
/// (busca textual do PostgreSQL), unidas por RRF. Cada lista dá ao trecho a nota
/// 1/(60 + posição) e as notas se somam: só a posição importa, então não é preciso
/// comparar a distância dos vetores com a nota das palavras, que têm escalas diferentes.
///
/// Empates são desfeitos por livro, página e ordem, para que a mesma pergunta traga
/// sempre os mesmos trechos (a falta disso causou instabilidade na fatia 0).
/// </summary>
public sealed class BuscaHibrida(AppDbContext db, IGeradorDeVetores vetores, IOptions<ConsultaOpcoes> opcoes)
{
    /// <summary>Constante usual do RRF: diminui o peso das primeiras posições de cada lista.</summary>
    private const int ConstanteRrf = 60;

    /// <param name="campanhaId">
    /// Com campanha, só os livros escolhidos para ela (regra 2 do domínio). A campanha já deve
    /// ter sido conferida como do mestre; o filtro por mestre continua valendo mesmo assim.
    /// </param>
    /// <param name="quantidade">Quantos trechos trazer; vazio, o da consulta (<see cref="ConsultaOpcoes.TrechosPorPergunta"/>).</param>
    public async Task<IReadOnlyList<TrechoEncontrado>> BuscarAsync(
        Guid mestreId, Guid? campanhaId, string pergunta, CancellationToken cancelamento, int? quantidade = null)
    {
        var vetor = new Vector((await vetores.GerarAsync([pergunta], cancelamento))[0]);
        var modelo = vetores.Modelo;
        var candidatos = opcoes.Value.CandidatosPorLista;
        var limite = quantidade ?? opcoes.Value.TrechosPorPergunta;

        // As colunas do resultado seguem o snake_case do contexto (pagina_impressa → PaginaImpressa).
        // Só livros do mestre (regra 1 do domínio) com trechos do modelo atual. A pergunta
        // vira uma consulta "OU": com "E", uma pergunta em linguagem comum quase nunca
        // teria todas as palavras num trecho. Cada livro usa o dicionário do seu idioma.
        return await db.Database.SqlQuery<TrechoEncontrado>($"""
            WITH candidatos AS (
                SELECT t.livro_id, t.pagina, t.ordem, t.vetor, t.palavras, t.dicionario
                FROM trechos t
                JOIN livros l ON l.id = t.livro_id
                WHERE l.mestre_id = {mestreId}
                  AND l.situacao = 'Concluido'
                  AND l.modelo_dos_vetores = {modelo}
                  -- O ::uuid dá tipo ao parâmetro quando ele é nulo (consulta sem campanha).
                  AND ({campanhaId}::uuid IS NULL OR EXISTS (
                      SELECT 1 FROM livros_das_campanhas lc
                      WHERE lc.campanha_id = {campanhaId} AND lc.livro_id = l.id))
            ),
            por_significado AS (
                SELECT livro_id, pagina, ordem,
                       row_number() OVER (ORDER BY vetor <=> {vetor}, livro_id, pagina, ordem) AS posicao
                FROM candidatos
                WHERE vetor IS NOT NULL
                ORDER BY posicao
                LIMIT {candidatos}
            ),
            por_palavras AS (
                SELECT livro_id, pagina, ordem,
                       row_number() OVER (ORDER BY ts_rank(palavras, consulta) DESC, livro_id, pagina, ordem) AS posicao
                FROM candidatos,
                     LATERAL (SELECT replace(plainto_tsquery(dicionario::regconfig, {pergunta})::text, ' & ', ' | ')::tsquery AS consulta) c
                WHERE palavras @@ consulta
                ORDER BY posicao
                LIMIT {candidatos}
            ),
            fundidos AS (
                SELECT livro_id, pagina, ordem,
                       COALESCE(1.0 / ({ConstanteRrf} + s.posicao), 0) + COALESCE(1.0 / ({ConstanteRrf} + p.posicao), 0) AS nota
                FROM por_significado s
                FULL JOIN por_palavras p USING (livro_id, pagina, ordem)
            )
            SELECT f.livro_id, l.titulo AS livro, f.pagina, pg.numero_impresso AS pagina_impressa, f.ordem, t.texto,
                   pg.lida_por_ocr
            FROM fundidos f
            JOIN trechos t USING (livro_id, pagina, ordem)
            JOIN livros l ON l.id = f.livro_id
            JOIN paginas pg ON pg.livro_id = f.livro_id AND pg.numero = f.pagina
            ORDER BY f.nota DESC, f.livro_id, f.pagina, f.ordem
            LIMIT {limite}
            """).ToListAsync(cancelamento);
    }
}
