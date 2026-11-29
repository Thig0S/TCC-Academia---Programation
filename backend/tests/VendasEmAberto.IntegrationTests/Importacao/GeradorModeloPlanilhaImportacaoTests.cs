using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using VendasEmAberto.Infraestrutura.Importacao;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class GeradorModeloPlanilhaImportacaoTests
{
    private string _diretorioTemporario = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-modelo-importacao-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_diretorioTemporario);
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
    public void Gerar_CriaSomenteCabecalhosNaOrdemDoContratoEWorkbookValido()
    {
        var caminho = Path.Combine(_diretorioTemporario, "modelo.xlsx");

        GeradorModeloPlanilhaImportacao.Gerar(caminho);

        using var documento = SpreadsheetDocument.Open(caminho, isEditable: false);
        var workbookPart = documento.WorkbookPart ?? throw new AssertFailedException("WorkbookPart ausente.");
        var workbook = workbookPart.Workbook ?? throw new AssertFailedException("Workbook ausente.");
        var abas = workbook.Sheets?.Elements<Sheet>().ToArray() ?? [];

        CollectionAssert.AreEqual(
            ContratoPlanilhaImportacaoV1.Abas.Select(aba => aba.Nome).ToArray(),
            abas.Select(aba => aba.Name!.Value).ToArray());

        for (var indiceAba = 0; indiceAba < abas.Length; indiceAba++)
        {
            var idParte = abas[indiceAba].Id?.Value ?? throw new AssertFailedException("Parte de worksheet sem ID.");
            var parteAba = (WorksheetPart)workbookPart.GetPartById(idParte);
            var worksheet = parteAba.Worksheet ?? throw new AssertFailedException("Worksheet ausente.");
            var sheetData = worksheet.GetFirstChild<SheetData>()
                ?? throw new AssertFailedException("SheetData ausente.");
            var linhas = sheetData.Elements<Row>().ToArray();
            Assert.AreEqual(1, linhas.Length, $"A aba {abas[indiceAba].Name} deve conter apenas o cabeçalho.");

            var cabecalhos = linhas[0]
                .Elements<Cell>()
                .Select(celula => celula.InlineString?.Text?.Text)
                .ToArray();
            CollectionAssert.AreEqual(
                ContratoPlanilhaImportacaoV1.Abas[indiceAba].Colunas.Select(coluna => coluna.Nome).ToArray(),
                cabecalhos,
                $"Cabeçalhos divergentes na aba {abas[indiceAba].Name}.");
        }

        var erros = new OpenXmlValidator(FileFormatVersions.Office2013)
            .Validate(documento)
            .ToArray();
        Assert.AreEqual(0, erros.Length, string.Join(Environment.NewLine, erros.Select(erro => erro.Description)));
    }

    [TestMethod]
    public void Gerar_ModeloPermiteRoundTripSinteticoSemPerderZerosIniciais()
    {
        var caminhoOrigemSintetica = Path.Combine(_diretorioTemporario, "original-sintetico.xlsx");
        var bytesOrigem = new byte[] { 10, 20, 30, 40 };
        File.WriteAllBytes(caminhoOrigemSintetica, bytesOrigem);
        var caminho = Path.Combine(_diretorioTemporario, "modelo.xlsx");
        GeradorModeloPlanilhaImportacao.Gerar(caminho);
        CollectionAssert.AreEqual(bytesOrigem, File.ReadAllBytes(caminhoOrigemSintetica));

        using (var documento = SpreadsheetDocument.Open(caminho, isEditable: true))
        {
            var workbookPart = documento.WorkbookPart ?? throw new AssertFailedException("WorkbookPart ausente.");
            var workbook = workbookPart.Workbook ?? throw new AssertFailedException("Workbook ausente.");
            var abas = workbook.Sheets?.Elements<Sheet>().ToArray() ?? [];
            var planilhaVendas = abas.Single(aba => aba.Name == "Vendas");
            var idParte = planilhaVendas.Id?.Value ?? throw new AssertFailedException("Parte de worksheet sem ID.");
            var parteAba = (WorksheetPart)workbookPart.GetPartById(idParte);
            var worksheet = parteAba.Worksheet ?? throw new AssertFailedException("Worksheet ausente.");
            var linha = new Row { RowIndex = 2U };
            var valores = new[]
            {
                "venda-sintetica-001",
                "Cliente Sintético",
                "00123456789",
                "01123456789",
                string.Empty,
                "2026-11-29",
                "false",
                "ControlePorFora"
            };

            for (var indice = 0; indice < valores.Length; indice++)
            {
                var referencia = $"{(char)('A' + indice)}2";
                linha.AppendChild(new Cell
                {
                    CellReference = referencia,
                    DataType = CellValues.InlineString,
                    InlineString = new InlineString(new Text(valores[indice]))
                });
            }

            var sheetData = worksheet.GetFirstChild<SheetData>()
                ?? throw new AssertFailedException("SheetData ausente.");
            sheetData.AppendChild(linha);
            worksheet.Save();
        }

        using var leitura = SpreadsheetDocument.Open(caminho, isEditable: false);
        var workbookPartLeitura = leitura.WorkbookPart ?? throw new AssertFailedException("WorkbookPart ausente.");
        var workbookLeitura = workbookPartLeitura.Workbook ?? throw new AssertFailedException("Workbook ausente.");
        var abasLeitura = workbookLeitura.Sheets?.Elements<Sheet>().ToArray() ?? [];
        var abaVendas = abasLeitura.Single(aba => aba.Name == "Vendas");
        var idParteLeitura = abaVendas.Id?.Value ?? throw new AssertFailedException("Parte de worksheet sem ID.");
        var vendasPart = (WorksheetPart)workbookPartLeitura.GetPartById(idParteLeitura);
        var worksheetLeitura = vendasPart.Worksheet ?? throw new AssertFailedException("Worksheet ausente.");
        var sheetDataLeitura = worksheetLeitura.GetFirstChild<SheetData>()
            ?? throw new AssertFailedException("SheetData ausente.");
        var segundaLinha = sheetDataLeitura.Elements<Row>().Single(linha => linha.RowIndex?.Value == 2U);
        var celulas = segundaLinha
            .Elements<Cell>()
            .Select(celula => (
                Celula: celula,
                Referencia: celula.CellReference?.Value
                    ?? throw new AssertFailedException("Célula sem referência.")))
            .ToDictionary(item => item.Referencia, item => item.Celula);

        Assert.AreEqual(CellValues.InlineString, celulas["A2"].DataType!.Value);
        Assert.AreEqual("venda-sintetica-001", celulas["A2"].InlineString!.Text!.Text);
        Assert.AreEqual(CellValues.InlineString, celulas["C2"].DataType!.Value);
        Assert.AreEqual("00123456789", celulas["C2"].InlineString!.Text!.Text);
        Assert.AreEqual(CellValues.InlineString, celulas["D2"].DataType!.Value);
        Assert.AreEqual("01123456789", celulas["D2"].InlineString!.Text!.Text);
        Assert.AreEqual(2, sheetDataLeitura.Elements<Row>().Count());
    }

    [TestMethod]
    public void Gerar_RecusaSobrescritaSemAlterarDestinoExistente()
    {
        var caminho = Path.Combine(_diretorioTemporario, "existente.xlsx");
        var bytesOriginais = new byte[] { 1, 2, 3, 4, 5 };
        File.WriteAllBytes(caminho, bytesOriginais);

        Assert.ThrowsExactly<IOException>(() => GeradorModeloPlanilhaImportacao.Gerar(caminho));

        CollectionAssert.AreEqual(bytesOriginais, File.ReadAllBytes(caminho));
    }
}
