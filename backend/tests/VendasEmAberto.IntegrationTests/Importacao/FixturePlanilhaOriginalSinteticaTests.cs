using System.Security.Cryptography;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class FixturePlanilhaOriginalSinteticaTests
{
    private string _diretorioTemporario = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(Path.GetTempPath(), $"planilha-original-sintetica-{Guid.NewGuid():N}");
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
    public void Criar_GeraQuatroAbasHomonomimosReinicioPendenciaAuxiliaresEMesclagem()
    {
        var caminho = Path.Combine(_diretorioTemporario, "fonte-sintetica.xlsx");
        FixturePlanilhaOriginalSintetica.Criar(caminho);
        var hashAntes = SHA256.HashData(File.ReadAllBytes(caminho));

        using (var documento = SpreadsheetDocument.Open(caminho, isEditable: false))
        {
            var workbookPart = documento.WorkbookPart ?? throw new AssertFailedException("WorkbookPart ausente.");
            var workbook = workbookPart.Workbook ?? throw new AssertFailedException("Workbook ausente.");
            var sheets = workbook.Sheets?.Elements<Sheet>().ToArray() ?? [];
            CollectionAssert.AreEqual(
                new[] { "CONTROLE POR FORA", "PREJUIZOS PARA LANÇAR 2026", "PREJUÍZOS JÁ LANÇADOS", "JÁ ENCERRADOS" },
                sheets.Select(sheet => sheet.Name!.Value).ToArray());

            var controlePart = (WorksheetPart)workbookPart.GetPartById(sheets[0].Id!.Value!);
            var controle = controlePart.Worksheet ?? throw new AssertFailedException("Worksheet ausente.");
            var dados = controle.GetFirstChild<SheetData>()!;
            Assert.AreEqual(5, dados.Elements<Row>().Count());

            var linhasClienteRepetido = dados.Elements<Row>()
                .Where(linha => linha.RowIndex?.Value is 2 or 3 or 4)
                .Select(linha => string.Join("|", linha.Elements<Cell>().Select(cell => cell.InlineString?.Text?.Text)))
                .ToArray();
            Assert.AreEqual(3, linhasClienteRepetido.Length);
            Assert.IsTrue(linhasClienteRepetido.All(linha => linha.Contains("Cliente Sintético Repetido", StringComparison.Ordinal)));
            StringAssert.Contains(linhasClienteRepetido[1], "|2|");
            StringAssert.Contains(linhasClienteRepetido[2], "|1|");

            var linhaComTresEntidades = dados.Elements<Row>().Single(linha => linha.RowIndex?.Value == 2U);
            var valoresLinhaComTresEntidades = linhaComTresEntidades.Elements<Cell>()
                .Select(cell => cell.InlineString?.Text?.Text)
                .ToArray();
            Assert.AreEqual("PAGO 100,00", valoresLinhaComTresEntidades[5]);
            Assert.AreEqual("2026-02-10", valoresLinhaComTresEntidades[6]);

            var linhaPagamentoAmbiguo = dados.Elements<Row>().Single(linha => linha.RowIndex?.Value == 5U);
            Assert.AreEqual("VERDE", linhaPagamentoAmbiguo.Elements<Cell>().Single(cell => cell.CellReference == "F5").InlineString!.Text!.Text);
            Assert.IsFalse(linhaPagamentoAmbiguo.Elements<Cell>().Any(cell => cell.CellReference == "G5" && !string.IsNullOrEmpty(cell.InlineString?.Text?.Text)));

            var abaPrejuizosPart = (WorksheetPart)workbookPart.GetPartById(sheets[1].Id!.Value!);
            var abaPrejuizos = abaPrejuizosPart.Worksheet ?? throw new AssertFailedException("Worksheet ausente.");
            var anotacao = abaPrejuizos.GetFirstChild<SheetData>()!.Elements<Row>()
                .Single(linha => linha.RowIndex?.Value == 3U);
            Assert.AreEqual("ANOTAÇÃO AUXILIAR SINTÉTICA", anotacao.Elements<Cell>().Last().InlineString!.Text!.Text);
            Assert.AreEqual("I1:J1", abaPrejuizos.Elements<MergeCells>().Single().Elements<MergeCell>().Single().Reference!.Value);
        }

        CollectionAssert.AreEqual(hashAntes, SHA256.HashData(File.ReadAllBytes(caminho)));
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.sqlite", SearchOption.AllDirectories).Any());
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.db", SearchOption.AllDirectories).Any());
    }

    [TestMethod]
    public void OraculoSelecaoSintetica_SelecionaContratoCompletoEExcluiPendenciasInteiras()
    {
        var oraculo = new
        {
            Incluidos = new[] { (Candidato: "cand-sintetico-01", Linhas: new[] { 2, 3 }) },
            Excluidos = new[]
            {
                (Candidato: "cand-sintetico-02", Linhas: new[] { 4 }, Motivo: "fronteira-pc-nao-resolvida"),
                (Candidato: "cand-sintetico-03", Linhas: new[] { 5 }, Motivo: "valor-recebido-nao-comprovado")
            },
            QuantidadeVendas = 1,
            QuantidadeParcelas = 2,
            QuantidadeRecebimentos = 1,
            TotalBaseCentavos = 20_000L,
            TotalRecebidoDatadoCentavos = 10_000L,
            TotalRecebidoSemDataCentavos = 0L,
            TotalAcrescimosCentavos = 0L
        };

        Assert.AreEqual("cand-sintetico-01", oraculo.Incluidos.Single().Candidato);
        CollectionAssert.AreEqual(new[] { 2, 3 }, oraculo.Incluidos.Single().Linhas);
        CollectionAssert.AreEqual(new[] { 4 }, oraculo.Excluidos[0].Linhas);
        CollectionAssert.AreEqual(new[] { 5 }, oraculo.Excluidos[1].Linhas);
        Assert.AreEqual("fronteira-pc-nao-resolvida", oraculo.Excluidos[0].Motivo);
        Assert.AreEqual("valor-recebido-nao-comprovado", oraculo.Excluidos[1].Motivo);
        Assert.AreEqual(1, oraculo.QuantidadeVendas);
        Assert.AreEqual(2, oraculo.QuantidadeParcelas);
        Assert.AreEqual(1, oraculo.QuantidadeRecebimentos);
        Assert.AreEqual(20_000L, oraculo.TotalBaseCentavos);
        Assert.AreEqual(10_000L, oraculo.TotalRecebidoDatadoCentavos);
        Assert.AreEqual(0L, oraculo.TotalRecebidoSemDataCentavos);
        Assert.AreEqual(0L, oraculo.TotalAcrescimosCentavos);
    }
}
