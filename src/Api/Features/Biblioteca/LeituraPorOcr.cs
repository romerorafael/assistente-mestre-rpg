namespace AssistenteMestre.Api.Features.Biblioteca;

/// <summary>Páginas depois do OCR, quantas foram tentadas e lidas, e o aviso ao mestre.</summary>
public sealed record ResultadoDoOcr(IReadOnlyList<PaginaExtraida> Paginas, int Tentadas, int Lidas, string? Aviso);

/// <summary>
/// Passa pelo OCR as páginas sem texto que têm uma imagem grande (ADR 0018). A página
/// só ganha texto se o OCR achar letras suficientes; capas e ilustrações continuam sem
/// texto, fora da consulta.
/// </summary>
public sealed class LeituraPorOcr(ILeitorDeImagem leitor)
{
    /// <param name="abrirPdf">Abre o PDF de novo: as imagens são lidas uma página por vez.</param>
    /// <param name="progresso">Recebe quantas páginas já foram tentadas e o total.</param>
    public async Task<ResultadoDoOcr> LerAsync(
        Func<Stream> abrirPdf,
        IReadOnlyList<PaginaExtraida> paginas,
        string idioma,
        Func<int, int, Task> progresso,
        CancellationToken cancelamento)
    {
        var semTexto = paginas.Where(p => !p.TemTexto).Select(p => p.Numero).ToList();
        if (semTexto.Count == 0)
        {
            return new ResultadoDoOcr(paginas, 0, 0, null);
        }

        var lidas = new Dictionary<int, string>();
        var formatoNaoSuportado = 0;
        var falharam = 0;
        var tentadas = 0;
        FalhaDoOcr? parou = null;

        await using (var pdf = abrirPdf())
        {
            foreach (var imagem in ExtratorDePdf.ImagensDasPaginas(pdf, semTexto, cancelamento))
            {
                if (!imagem.TemImagemGrande)
                {
                    continue; // capa, ilustração ou página em branco: não é um escaneado
                }

                if (imagem.Bytes is null)
                {
                    formatoNaoSuportado++;
                    continue;
                }

                var resultado = await leitor.LerAsync(imagem.Bytes, idioma, cancelamento);
                tentadas++;
                // Sem o auxiliar ou sem o idioma, todas as outras páginas falhariam igual.
                if (resultado.Falha is FalhaDoOcr.Indisponivel or FalhaDoOcr.IdiomaSemPacote)
                {
                    parou = resultado.Falha;
                    tentadas = 0;
                    break;
                }

                if (resultado.Falha is not null)
                {
                    falharam++;
                }
                else
                {
                    var texto = ExtratorDePdf.Limpar(resultado.Texto);
                    if (ExtratorDePdf.TemTexto(texto))
                    {
                        lidas[imagem.Numero] = texto;
                    }
                }

                await progresso(tentadas, semTexto.Count);
            }
        }

        var novas = paginas
            .Select(p => lidas.TryGetValue(p.Numero, out var texto) ? new PaginaExtraida(p.Numero, texto, true, LidaPorOcr: true) : p)
            .ToList();
        return new ResultadoDoOcr(novas, tentadas, lidas.Count, Aviso(parou, idioma, formatoNaoSuportado, falharam));
    }

    private static string? Aviso(FalhaDoOcr? parou, string idioma, int formatoNaoSuportado, int falharam)
    {
        var partes = new List<string>();
        switch (parou)
        {
            case FalhaDoOcr.Indisponivel:
                partes.Add("O OCR não está disponível neste computador; as páginas sem texto ficaram fora da consulta.");
                break;
            case FalhaDoOcr.IdiomaSemPacote:
                partes.Add($"O Windows não tem o pacote de OCR do idioma {idioma}. Instale-o nas configurações de idioma do Windows e use \"Ler por OCR\".");
                break;
        }

        if (formatoNaoSuportado > 0)
        {
            partes.Add($"{Paginas(formatoNaoSuportado)} sem texto {(formatoNaoSuportado == 1 ? "tem" : "têm")} a imagem num formato que o OCR não lê.");
        }

        if (falharam > 0)
        {
            partes.Add($"O OCR falhou em {Paginas(falharam)}.");
        }

        return partes.Count == 0 ? null : string.Join(' ', partes);
    }

    private static string Paginas(int quantidade) => quantidade == 1 ? "1 página" : $"{quantidade} páginas";
}
