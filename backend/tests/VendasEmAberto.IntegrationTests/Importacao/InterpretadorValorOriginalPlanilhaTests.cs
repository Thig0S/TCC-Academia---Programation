using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using VendasEmAberto.Infraestrutura.Importacao;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class InterpretadorValorOriginalPlanilhaTests
{
    [TestMethod]
    public void LerData_AceitaSomenteDatasExatasEReconheceSistemas1900E1904()
    {
        Assert.AreEqual(new DateOnly(1900, 1, 1), LerData("1", "Number").Valor);
        Assert.AreEqual(new DateOnly(1900, 2, 28), LerData("59", "Number").Valor);
        Assert.AreEqual(new DateOnly(1900, 3, 1), LerData("61", "Number").Valor);
        Assert.AreEqual(new DateOnly(1904, 1, 1), InterpretadorValorOriginalPlanilha.LerData(CriarCelula("0", "Number"), usaData1904: true).Valor);
        Assert.AreEqual(new DateOnly(2026, 11, 30), LerData("2026-11-30", "InlineString").Valor);
        Assert.AreEqual(new DateOnly(2026, 11, 30), LerData("30/11/2026", "String").Valor);

        Assert.AreEqual("data-original-ambigua", LerData("60", "Number").CodigoErro);
        Assert.AreEqual("data-original-ambigua", LerData("1.5", "Number").CodigoErro);
        Assert.AreEqual("data-original-ambigua", LerData("31/02/2026", "String").CodigoErro);
        Assert.AreEqual("data-original-ambigua", LerData("11/30/2026", "String").CodigoErro);
    }

    [TestMethod]
    public void LerValorCentavos_ExigeDecimalExatoSemArredondamentoOuTextoMisto()
    {
        Assert.AreEqual(123_456L, Valor("1234.56", "Number").Valor);
        Assert.AreEqual(123_456L, Valor("1.234,56", "InlineString").Valor);
        Assert.AreEqual(1_000L, Valor("10", "Number").Valor);
        Assert.AreEqual(1L, Valor("0,01", "String").Valor);

        Assert.AreEqual("valor-original-ambiguo", Valor("10.005", "Number").CodigoErro);
        Assert.AreEqual("valor-original-ambiguo", Valor("10,005", "String").CodigoErro);
        Assert.AreEqual("valor-original-ambiguo", Valor("R$ 10,00", "String").CodigoErro);
        Assert.AreEqual("valor-original-ambiguo", Valor("texto 10,00", "String").CodigoErro);
        Assert.AreEqual("valor-original-ambiguo", Valor("10.00", "String").CodigoErro);
    }

    [TestMethod]
    public void SugerirContato_ExigeRotuloValorCompletoValidoEConfirmacaoHumana()
    {
        var contato = InterpretadorValorOriginalPlanilha.SugerirContato(
            "Cliente Sintético CPF: 000.000.001-91 TEL: (11) 91234-5678");

        Assert.AreEqual("000.000.001-91", contato.CpfSugerido);
        Assert.AreEqual("11912345678", contato.TelefoneSugerido);
        Assert.IsTrue(contato.ExigeConfirmacaoHumana);
        Assert.AreEqual(0, contato.Erros.Count);
        StringAssert.Contains(contato.TextoClienteOriginal, "Cliente Sintético");

        var semRotulo = InterpretadorValorOriginalPlanilha.SugerirContato("Cliente Sintético 000.000.001-91 (11) 91234-5678");
        Assert.IsNull(semRotulo.CpfSugerido);
        Assert.IsNull(semRotulo.TelefoneSugerido);
        Assert.AreEqual("Cliente Sintético 000.000.001-91 (11) 91234-5678", semRotulo.TextoClienteOriginal);

        var cpfInvalido = InterpretadorValorOriginalPlanilha.SugerirContato("Cliente Sintético CPF: 123.456.789-00");
        Assert.IsNull(cpfInvalido.CpfSugerido);
        CollectionAssert.Contains(cpfInvalido.Erros.ToArray(), "contato-rotulado-invalido");

        var conflito = InterpretadorValorOriginalPlanilha.SugerirContato(
            "Cliente Sintético CPF: 000.000.001-91; CPF: 123.456.789-09");
        Assert.IsNull(conflito.CpfSugerido);
        CollectionAssert.Contains(conflito.Erros.ToArray(), "contato-rotulado-conflitante");
    }

    [TestMethod]
    public void SugerirAgrupamentos_UsaSomenteSequenciaPcELacunasESempreExigeRevisao()
    {
        var caminho = Path.Combine(Path.GetTempPath(), $"grupos-sinteticos-{Guid.NewGuid():N}.xlsx");
        try
        {
            FixturePlanilhaOriginalSintetica.Criar(caminho);
            var leitura = LeitorOriginalPlanilha.Ler(caminho);
            Assert.IsTrue(leitura.Sucesso);
            var linhas = leitura.Abas[0].Linhas.Where(linha => linha.Numero is >= 2 and <= 5).ToArray();

            var sugestoes = InterpretadorValorOriginalPlanilha.SugerirAgrupamentos(linhas);

            Assert.AreEqual(3, sugestoes.Grupos.Count);
            CollectionAssert.AreEqual(new[] { 2, 3 }, sugestoes.Grupos[0].Linhas.ToArray());
            CollectionAssert.AreEqual(new[] { 4 }, sugestoes.Grupos[1].Linhas.ToArray());
            CollectionAssert.AreEqual(new[] { 5 }, sugestoes.Grupos[2].Linhas.ToArray());
            Assert.IsTrue(sugestoes.Grupos.All(grupo => grupo.RequerConfirmacaoHumana));
            Assert.AreEqual("reinicio-de-pc", sugestoes.Grupos[0].MotivoCodigo);

            var linhaAmbigua = new LinhaOriginalPlanilha(8,
                [new CelulaOriginalPlanilha("C8", "String", "PC?", null)]);
            var comPendente = InterpretadorValorOriginalPlanilha.SugerirAgrupamentos([..linhas, linhaAmbigua]);
            CollectionAssert.AreEqual(new[] { 8 }, comPendente.LinhasPendentes.ToArray());
        }
        finally
        {
            File.Delete(caminho);
        }
    }

    [TestMethod]
    public void EstiloVisualPermaneceEvidenciaESituacaoColoridaNaoViraValorPago()
    {
        var caminho = Path.Combine(Path.GetTempPath(), $"estilo-original-sintetico-{Guid.NewGuid():N}.xlsx");
        try
        {
            FixturePlanilhaOriginalSintetica.Criar(caminho);
            using (var documento = SpreadsheetDocument.Open(caminho, isEditable: true))
            {
                var workbook = documento.WorkbookPart!.Workbook!;
                var aba = workbook.Sheets!.Elements<Sheet>().Single(sheet => sheet.Name == "CONTROLE POR FORA");
                var worksheet = ((WorksheetPart)documento.WorkbookPart.GetPartById(aba.Id!.Value!)).Worksheet!;
                var status = worksheet.Descendants<Cell>().Single(cell => cell.CellReference == "F2");
                status.StyleIndex = 7U;
                worksheet.Save();
            }

            var resultado = LeitorOriginalPlanilha.Ler(caminho);
            Assert.IsTrue(resultado.Sucesso);
            var celulaStatus = resultado.Abas[0].Linhas.Single(linha => linha.Numero == 2)
                .Celulas.Single(celula => celula.Referencia == "F2");
            Assert.AreEqual(7U, celulaStatus.IndiceEstilo);
            Assert.AreEqual("PAGO 100,00", celulaStatus.ValorBruto);
            Assert.AreEqual("valor-original-ambiguo", Valor(celulaStatus.ValorBruto, celulaStatus.TipoOpenXml ?? string.Empty).CodigoErro);
        }
        finally
        {
            File.Delete(caminho);
        }
    }

    private static CelulaOriginalPlanilha CriarCelula(string valor, string tipo) =>
        new("A1", tipo, valor, null);

    private static ResultadoInterpretacao<DateOnly> LerData(string valor, string tipo, bool usaData1904 = false) =>
        InterpretadorValorOriginalPlanilha.LerData(CriarCelula(valor, tipo), usaData1904);

    private static ResultadoInterpretacao<long> Valor(string valor, string tipo) =>
        InterpretadorValorOriginalPlanilha.LerValorCentavos(new CelulaOriginalPlanilha("D2", tipo, valor, null));
}
