using System.Text;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Testes;
using static AssistenteMestre.Api.Testes.FichaDeTeste;

namespace AssistenteMestre.Api.UnitTests.Campanhas;

public sealed class ExtratorDeFichaTests
{
    private static FichaExtraida Extrair(byte[] arquivo)
    {
        var formato = ExtratorDeFicha.Identificar(arquivo.AsSpan(0, Math.Min(arquivo.Length, 1024)));
        Assert.NotNull(formato);
        return ExtratorDeFicha.Extrair(new MemoryStream(arquivo), formato.Value, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void IdentificaPelaAssinaturaENaoPeloNome()
    {
        Assert.Equal(FormatoDaFicha.Pdf, ExtratorDeFicha.Identificar(PdfDeTeste.Criar(PdfDeTeste.TextoPadrao)));
        Assert.Equal(FormatoDaFicha.Docx, ExtratorDeFicha.Identificar(Docx(Paragrafo("Ficha"))));
        Assert.Null(ExtratorDeFicha.Identificar("Nome: Garra\nVigor: 3"u8));
        Assert.Null(ExtratorDeFicha.Identificar([]));
    }

    [Fact]
    public void DocAntigoOuProtegidoTemMensagemPropria()
    {
        byte[] doc = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0];

        var erro = Assert.Throws<FichaInvalidaException>(() => ExtratorDeFicha.Identificar(doc));

        Assert.Contains("Salve como DOCX", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DocxViraLinhasComTabulacaoEQuebraDoWord()
    {
        var docx = Docx(
            Paragrafo("Nome: Garra Lunar"),
            Paragrafo("Vigor", "\t", "3"),
            Paragrafo("Primeira linha", "\n", "segunda linha"));

        var ficha = Extrair(docx);

        Assert.Equal("Nome: Garra Lunar\nVigor\t3\nPrimeira linha\nsegunda linha", ficha.Texto);
        Assert.Equal(FormatoDaFicha.Docx, ficha.Formato);
        Assert.False(ficha.Cortado);
        Assert.Equal(0, ficha.CamposDoFormulario);
    }

    [Fact]
    public void TabelaViraColunasAlinhadasComEspacos()
    {
        var docx = Docx(
            Paragrafo("Atributos do personagem"),
            Tabela(["Vigor", "3", "Astúcia", "2"], ["Presença", "", "Vontade", "5"]),
            Paragrafo("Depois da tabela"));

        var ficha = Extrair(docx);

        Assert.Equal(
            "Atributos do personagem\n"
                + "Vigor     3  Astúcia  2\n"
                + "Presença     Vontade  5\n\n"
                + "Depois da tabela",
            ficha.Texto);
    }

    [Fact]
    public void CelulaLongaNaoEmpurraATabelaToda()
    {
        var longa = new string('x', 50);
        var docx = Docx(Tabela(["Nota", longa, "fim"], ["Vigor", "3", "ok"]));

        var linhas = Extrair(docx).Texto.Split('\n');

        Assert.Equal($"Nota   {longa}  fim", linhas[0]);
        Assert.Equal("Vigor  3" + new string(' ', 29) + "  ok", linhas[1]);
    }

    [Fact]
    public void LeOTextoDentroDeControlesDeConteudo()
    {
        var docx = Docx(Paragrafo("Ficha com campos"), Controle(Paragrafo("Valor digitado no campo")));

        Assert.Equal("Ficha com campos\nValor digitado no campo", Extrair(docx).Texto);
    }

    [Fact]
    public void JuntaLinhasVaziasRepetidas()
    {
        var docx = Docx(Paragrafo("Antes do espaco"), Paragrafo(), Paragrafo(), Paragrafo(), Paragrafo("Depois do espaco"));

        Assert.Equal("Antes do espaco\n\nDepois do espaco", Extrair(docx).Texto);
    }

    [Fact]
    public void TextoMaiorQueAFichaECortadoEAvisado()
    {
        var linha = new string('a', 999);
        var docx = Docx(Enumerable.Range(0, 60).Select(_ => Paragrafo(linha)).ToArray());

        var ficha = Extrair(docx);

        Assert.True(ficha.Cortado);
        Assert.True(ficha.Texto.Length <= Personagem.TamanhoMaximoFicha);
        Assert.True(ficha.Texto.Length > Personagem.TamanhoMaximoFicha - 1000);
    }

    [Fact]
    public void DocxSemTextoOuCorrompidoERecusado()
    {
        Assert.Throws<FichaInvalidaException>(() => Extrair(Docx(Paragrafo("12 34"))));

        var corrompido = Encoding.ASCII.GetBytes("PK\u0003\u0004 isto nao e um zip de verdade");
        Assert.Throws<FichaInvalidaException>(() => Extrair(corrompido));
    }

    [Fact]
    public void DocxQueCresceDemaisAoAbrirERecusado()
    {
        var docx = DocxQueCresceAoAbrir(25_000_000);
        Assert.True(docx.Length < ExtratorDeFicha.TamanhoMaximoBytes);

        var erro = Assert.Throws<FichaInvalidaException>(() => Extrair(docx));

        Assert.Equal("O arquivo não pôde ser lido como DOCX.", erro.Message);
    }

    [Fact]
    public void PdfComTextoNasPaginas()
    {
        var ficha = Extrair(PdfDeTeste.Criar("Nome: Garra Lunar\nVigor 3", "Historia curta do personagem."));

        Assert.Contains("Garra Lunar", ficha.Texto, StringComparison.Ordinal);
        Assert.Contains("Historia curta", ficha.Texto, StringComparison.Ordinal);
        Assert.Equal(FormatoDaFicha.Pdf, ficha.Formato);
    }

    [Fact]
    public void PdfDeFormularioTrazOsCamposPreenchidosNaOrdemDaPagina()
    {
        var ficha = Extrair(PdfDeFormulario());

        Assert.StartsWith("Ficha do personagem de teste", ficha.Texto, StringComparison.Ordinal);
        // De cima para baixo; a dica ("Vigor") no lugar do nome interno; caixa desmarcada fica fora.
        Assert.EndsWith("Campos preenchidos:\nApelido: Garra\nVigor: 3\nMarcada: marcado", ficha.Texto, StringComparison.Ordinal);
        Assert.Equal(3, ficha.CamposDoFormulario);
    }

    [Fact]
    public void PdfSemTextoSugereDigitar()
    {
        var erro = Assert.Throws<FichaInvalidaException>(() => Extrair(PdfDeTeste.Criar(null, null)));

        Assert.Contains("escaneada", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PdfComPaginasDemaisEstaNoLugarErrado()
    {
        var paginas = Enumerable.Repeat<string?>(PdfDeTeste.TextoPadrao, ExtratorDeFicha.MaximoDePaginasPdf + 1).ToArray();

        var erro = Assert.Throws<FichaInvalidaException>(() => Extrair(PdfDeTeste.Criar(paginas)));

        Assert.Contains("biblioteca", erro.Message, StringComparison.Ordinal);
    }
}
