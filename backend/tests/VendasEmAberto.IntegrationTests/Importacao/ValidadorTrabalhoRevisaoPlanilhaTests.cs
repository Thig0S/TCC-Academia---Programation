using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using VendasEmAberto.Infraestrutura.Importacao;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class ValidadorTrabalhoRevisaoPlanilhaTests
{
    private string _diretorioTemporario = string.Empty;
    private string _pacote = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(Path.GetTempPath(), $"validar-trabalho-sintetico-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_diretorioTemporario);
        var fonte = FixturePlanilhaOriginalSintetica.Criar(Path.Combine(_diretorioTemporario, "fonte.xlsx"));
        _pacote = Path.Combine(_diretorioTemporario, "pacote");
        var resultado = PreparadorOriginalPlanilha.Preparar(fonte, _pacote, new DateOnly(2026, 11, 30));
        Assert.IsTrue(resultado.Preparado, string.Join(',', resultado.Erros));
    }

    [TestCleanup]
    public void LimparFixture()
    {
        if (Directory.Exists(_diretorioTemporario))
        {
            Directory.Delete(_diretorioTemporario, recursive: true);
        }
    }

    [TestMethod]
    public void Validar_PacoteInicialTemCoberturaIntegralMasNenhumaAprovacao()
    {
        var resultado = ValidadorTrabalhoRevisaoPlanilha.Validar(_pacote);

        Assert.IsTrue(resultado.Valido, string.Join(',', resultado.Erros));
        Assert.AreEqual(0, resultado.QuantidadeLinhasIncluidas);
        Assert.IsNotNull(resultado.Trabalho);
        Assert.IsTrue(resultado.Trabalho!.Candidatos.All(candidato => candidato.Decisao == "Revisar"));
        Assert.AreEqual(0, resultado.Trabalho.Vinculos.Count);
        Assert.AreEqual(0, Directory.GetFiles(_pacote, "*.sqlite").Length);
    }

    [TestMethod]
    public void Validar_RecusaLinhaOmitidaCandidatoDesconhecidoECruzamentoInventado()
    {
        RemoverUltimaLinha("Linhas");
        AssertCodigo("cobertura-fonte-incompleta-ou-excedente");

        PrepararNovoPacote();
        DefinirCelula("Linhas", 2, "D", "cand-ausente-sintetico");
        AssertCodigo("candidato-referenciado-ausente");

        PrepararNovoPacote();
        AdicionarLinhaVinculo("CONTROLE POR FORA", 9999, "Venda", "venda-sintetica-01", "Canonica", "CONTROLE POR FORA", 2);
        AssertCodigo("vinculo-origem-invalido");
    }

    [TestMethod]
    public void Validar_RecusaDecisaoParcialPendenciaIncluidaEIdentidadeDeFonteDivergente()
    {
        DefinirCelula("Candidatos", 2, "B", "Incluir");
        AssertCodigo("decisao-parcial-ou-classificacao-incompativel");

        PrepararNovoPacote();
        DefinirCelula("Candidatos", 2, "B", "Incluir");
        DefinirCelula("Linhas", 2, "C", "Incluir");
        DefinirCelula("Linhas", 2, "E", "valor-ambiguo");
        AssertCodigo("pendencia-em-candidato-incluido");

        PrepararNovoPacote();
        DefinirCelula("Controle", 2, "B", new string('0', 64));
        AssertCodigo("identidade-fonte-ou-trabalho-divergente");
    }

    [TestMethod]
    public void Validar_ExigeJustificativaEImpedeClassificacaoNaoFinanceiraDeDadosTabulares()
    {
        var idLinhaFinanceira = LerCelula("Linhas", 2, "D");
        DefinirCelula("Candidatos", 2, "B", "Excluir");
        DefinirCelula("Linhas", 2, "C", "NaoFinanceira");
        DefinirCelula("Linhas", 2, "E", "linha-nao-financeira");
        AssertCodigo("classificacao-nao-financeira-invalida");

        PrepararNovoPacote();
        var linhaH = LocalizarLinhaPorAbaNumero("PREJUIZOS PARA LANÇAR 2026", 3);
        var candidatoH = LerCelula("Linhas", linhaH, "D");
        DefinirCelulaPorValor("Candidatos", "A", candidatoH, "B", "Excluir");
        DefinirCelula("Linhas", linhaH, "C", "NaoFinanceira");
        DefinirCelula("Linhas", linhaH, "E", "auxiliar-conferido");

        var resultado = ValidadorTrabalhoRevisaoPlanilha.Validar(_pacote);

        Assert.IsTrue(resultado.Valido, string.Join(',', resultado.Erros));
        Assert.AreEqual("NaoFinanceira", resultado.Trabalho!.Linhas.Single(linha =>
            linha.AbaOriginal == "PREJUIZOS PARA LANÇAR 2026" && linha.LinhaOriginal == 3).Classificacao);
        Assert.IsNotNull(idLinhaFinanceira);
    }

    [TestMethod]
    public void Validar_ExigeReferenciaCanonicaParaDuplicataEExclusaoDoGrupoInteiro()
    {
        DefinirCelula("Candidatos", 2, "B", "Excluir");
        DefinirCelula("Linhas", 2, "C", "DuplicataConferida");
        DefinirCelula("Linhas", 2, "E", "duplicata-conferida");
        AdicionarLinhaVinculo("CONTROLE POR FORA", 2, "Venda", "venda-sintetica-01", "Duplicata", "", "");
        AssertCodigo("duplicata-sem-canonica");

        PrepararNovoPacote();
        var candidato1 = LerCelula("Linhas", 2, "D");
        var candidato2 = LerCelula("Linhas", 3, "D");
        DefinirCelula("Linhas", 3, "D", candidato1);
        DefinirCelulaPorValor("Candidatos", "A", candidato1, "B", "Excluir");
        RemoverCandidato(candidato2);
        DefinirCelula("Linhas", 2, "C", "ExcluirPendente");
        DefinirCelula("Linhas", 3, "C", "ExcluirPendente");
        DefinirCelula("Linhas", 2, "E", "fronteira-ambigua");
        DefinirCelula("Linhas", 3, "E", "fronteira-ambigua");

        var resultado = ValidadorTrabalhoRevisaoPlanilha.Validar(_pacote);

        Assert.IsTrue(resultado.Valido, string.Join(',', resultado.Erros));
        Assert.AreEqual(0, resultado.QuantidadeLinhasIncluidas);
    }

    private void PrepararNovoPacote()
    {
        Directory.Delete(_pacote, recursive: true);
        var fonte = Path.Combine(_diretorioTemporario, "fonte.xlsx");
        _pacote = Path.Combine(_diretorioTemporario, $"pacote-{Guid.NewGuid():N}");
        var resultado = PreparadorOriginalPlanilha.Preparar(fonte, _pacote, new DateOnly(2026, 11, 30));
        Assert.IsTrue(resultado.Preparado, string.Join(',', resultado.Erros));
    }

    private void AssertCodigo(string codigo)
    {
        var resultado = ValidadorTrabalhoRevisaoPlanilha.Validar(_pacote);
        Assert.IsFalse(resultado.Valido);
        CollectionAssert.Contains(resultado.Erros.ToArray(), codigo);
    }

    private void DefinirCelula(string aba, uint linha, string coluna, string valor) =>
        DefinirCelulaReferencia(aba, $"{coluna}{linha}", valor);

    private void DefinirCelulaPorValor(string aba, string colunaChave, string valorChave, string colunaDestino, string valor) 
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: true);
        var workbook = documento.WorkbookPart!.Workbook!;
        var sheet = workbook.Sheets!.Elements<Sheet>().Single(item => item.Name == aba);
        var worksheet = ((WorksheetPart)documento.WorkbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
        var chave = worksheet.Descendants<Cell>().Single(cell => cell.CellReference!.Value!.StartsWith(colunaChave, StringComparison.Ordinal) &&
            LerValor(cell) == valorChave);
        var numeroLinha = uint.Parse(new string(chave.CellReference!.Value!.Where(char.IsAsciiDigit).ToArray()));
        DefinirValor(worksheet, $"{colunaDestino}{numeroLinha}", valor);
        worksheet.Save();
    }

    private string LerCelula(string aba, uint linha, string coluna)
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: false);
        var sheet = documento.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == aba);
        var worksheet = ((WorksheetPart)documento.WorkbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
        return LerValor(worksheet.Descendants<Cell>().Single(cell => cell.CellReference == $"{coluna}{linha}"));
    }

    private uint LocalizarLinhaPorAbaNumero(string aba, int numero)
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: false);
        var sheet = documento.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == "Linhas");
        var worksheet = ((WorksheetPart)documento.WorkbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
        var row = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().Single(item =>
            LerValor(item.Elements<Cell>().Single(cell => cell.CellReference!.Value!.StartsWith("A", StringComparison.Ordinal))) == aba &&
            LerValor(item.Elements<Cell>().Single(cell => cell.CellReference!.Value!.StartsWith("B", StringComparison.Ordinal))) == numero.ToString());
        return row.RowIndex!.Value;
    }

    private void DefinirCelulaReferencia(string aba, string referencia, string valor)
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: true);
        var sheet = documento.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == aba);
        var worksheet = ((WorksheetPart)documento.WorkbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
        DefinirValor(worksheet, referencia, valor);
        worksheet.Save();
    }

    private static void DefinirValor(Worksheet worksheet, string referencia, string valor)
    {
        var cell = worksheet.Descendants<Cell>().SingleOrDefault(item => item.CellReference == referencia);
        if (cell is null)
        {
            var numeroLinha = uint.Parse(new string(referencia.Where(char.IsAsciiDigit).ToArray()));
            var numeroColuna = IndiceColuna(referencia);
            var row = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().Single(item => item.RowIndex?.Value == numeroLinha);
            cell = new Cell { CellReference = referencia };
            var seguinte = row.Elements<Cell>().FirstOrDefault(item => IndiceColuna(item.CellReference!.Value!) > numeroColuna);
            if (seguinte is null) row.AppendChild(cell); else row.InsertBefore(cell, seguinte);
        }

        cell.DataType = CellValues.InlineString;
        cell.CellValue = null;
        cell.InlineString = new InlineString(new Text(valor) { Space = SpaceProcessingModeValues.Preserve });
    }

    private void RemoverUltimaLinha(string aba)
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: true);
        var sheet = documento.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == aba);
        var worksheet = ((WorksheetPart)documento.WorkbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
        worksheet.GetFirstChild<SheetData>()!.Elements<Row>().Last().Remove();
        worksheet.Save();
    }

    private void RemoverCandidato(string candidatoId)
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: true);
        var sheet = documento.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == "Candidatos");
        var worksheet = ((WorksheetPart)documento.WorkbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
        var row = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().Single(item =>
            LerValor(item.Elements<Cell>().Single(cell => cell.CellReference!.Value!.StartsWith("A", StringComparison.Ordinal))) == candidatoId);
        row.Remove();
        worksheet.Save();
    }

    private void AdicionarLinhaVinculo(string aba, int linha, string tipo, string id, string papel, string abaCanonica, object linhaCanonica)
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: true);
        var sheet = documento.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == "Vinculos");
        var worksheet = ((WorksheetPart)documento.WorkbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
        var rowIndex = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().Max(item => item.RowIndex?.Value ?? 0U) + 1;
        var valores = new[] { aba, linha.ToString(), tipo, id, papel, abaCanonica, linhaCanonica.ToString() };
        var row = new Row { RowIndex = rowIndex };
        for (var i = 0; i < valores.Length; i++)
        {
            if (valores[i] == "") continue;
            row.AppendChild(new Cell
            {
                CellReference = $"{(char)('A' + i)}{rowIndex}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(valores[i]!))
            });
        }

        worksheet.GetFirstChild<SheetData>()!.AppendChild(row);
        worksheet.Save();
    }

    private static string LerValor(Cell cell) =>
        cell.DataType?.Value == CellValues.InlineString ? cell.InlineString?.InnerText ?? "" : cell.CellValue?.Text ?? "";

    private static int IndiceColuna(string referencia)
    {
        var indice = 0;
        foreach (var caractere in referencia.TakeWhile(char.IsAsciiLetter))
        {
            indice = (indice * 26) + char.ToUpperInvariant(caractere) - 'A' + 1;
        }

        return indice - 1;
    }
}
