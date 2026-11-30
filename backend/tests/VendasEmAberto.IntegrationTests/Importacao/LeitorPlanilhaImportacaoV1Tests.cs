using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using VendasEmAberto.Infraestrutura.Importacao;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class LeitorPlanilhaImportacaoV1Tests
{
    private string _diretorioTemporario = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-leitor-importacao-{Guid.NewGuid():N}");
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
    public void Ler_ConverteCelulasExplicitasEDeixaFonteInalterada()
    {
        var caminho = CriarArquivoSintetico();
        var bytesAntes = File.ReadAllBytes(caminho);

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Sucesso, DescreverErros(resultado));
        var lote = resultado.Planilha!.Abas["Lote"];
        var vendas = resultado.Planilha!.Abas["Vendas"].Single();
        var parcela = resultado.Planilha.Abas["Parcelas"].Single();
        var recebimento = resultado.Planilha.Abas["Recebimentos"].Single();

        Assert.AreEqual(7, lote.Count);
        Assert.AreEqual(ContratoPlanilhaImportacaoV1.Versao, lote[0].Campos["versaoFormato"]);
        Assert.AreEqual("lote-sintetico-001", lote[0].Campos["loteId"]);
        Assert.AreEqual("venda-sintetica-001", vendas.Campos["vendaOrigemId"]);
        Assert.AreEqual("00123456789", vendas.Campos["cpf"]);
        Assert.AreEqual("01123456789", vendas.Campos["telefone"]);
        Assert.AreEqual(new DateOnly(2026, 11, 29), vendas.Campos["dataVenda"]);
        Assert.AreEqual(true, vendas.Campos["temEntrada"]);
        Assert.IsNull(vendas.Campos["descricao"]);
        Assert.AreEqual(1L, parcela.Campos["numero"]);
        Assert.AreEqual(10_000L, parcela.Campos["valorBaseCentavos"]);
        Assert.AreEqual(new DateOnly(2026, 12, 1), parcela.Campos["vencimento"]);
        Assert.IsNull(recebimento.Campos["data"]);
        Assert.IsNull(recebimento.Campos["forma"]);

        using (var documento = SpreadsheetDocument.Open(caminho, isEditable: false))
        {
            var workbookPart = documento.WorkbookPart!;
            var workbook = workbookPart.Workbook ?? throw new AssertFailedException("Workbook ausente.");
            var aba = workbook.Sheets!.Elements<Sheet>().Single(item => item.Name == "Vendas");
            var idParte = aba.Id?.Value ?? throw new AssertFailedException("Parte de worksheet sem ID.");
            var worksheetPart = (WorksheetPart)workbookPart.GetPartById(idParte);
            var worksheet = worksheetPart.Worksheet ?? throw new AssertFailedException("Worksheet ausente.");
            var linha = worksheet.GetFirstChild<SheetData>()!.Elements<Row>()
                .Single(item => item.RowIndex?.Value == 2U);
            Assert.IsTrue(linha.Elements<Cell>().Any(cell => cell.DataType?.Value == CellValues.SharedString));
            Assert.IsTrue(linha.Elements<Cell>().Any(cell => cell.DataType?.Value == CellValues.InlineString));
        }

        CollectionAssert.AreEqual(bytesAntes, File.ReadAllBytes(caminho));
    }

    [TestMethod]
    public void Ler_PreservaContatosLegadosDesconhecidosComoNulos()
    {
        var caminho = CriarArquivoSintetico(contatoDesconhecido: true);

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Sucesso, DescreverErros(resultado));
        var venda = resultado.Planilha!.Abas["Vendas"].Single();
        Assert.IsNull(venda.Campos["cpf"]);
        Assert.IsNull(venda.Campos["telefone"]);
    }

    [TestMethod]
    public void Ler_RecusaVersaoIncompativel()
    {
        var caminho = CriarArquivoSintetico();
        AtualizarCelulaTexto(caminho, "Lote", "A2", "2");

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsFalse(resultado.Sucesso);
        Assert.IsNull(resultado.Planilha);
        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "versao-incompativel"));
    }

    [TestMethod]
    public void Ler_RecusaCabecalhoIncompativel()
    {
        var caminho = CriarArquivoSintetico();
        AtualizarCelulaTexto(caminho, "Vendas", "A1", "idAlternativo");

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsFalse(resultado.Sucesso);
        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "cabecalho-incompativel"));
    }

    [TestMethod]
    public void Ler_RecusaColunaExtra()
    {
        var caminho = CriarArquivoSintetico();
        AdicionarCelulaTexto(caminho, "Vendas", "I1", "campoExtra");

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsFalse(resultado.Sucesso);
        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "coluna-extra"));
    }

    [TestMethod]
    public void Ler_RecusaCpfArmazenadoComoNumero()
    {
        var caminho = CriarArquivoSintetico();
        AtualizarCelulaNumero(caminho, "Vendas", "C2", "123456789");

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsFalse(resultado.Sucesso);
        Assert.IsTrue(resultado.Erros.Any(erro =>
            erro.Codigo == "tipo-celula-incompativel" && erro.Aba == "Vendas" && erro.Coluna == "cpf"));
    }

    [TestMethod]
    public void Ler_RecusaDataNaoIsoEValorFracionario()
    {
        var caminhoData = CriarArquivoSintetico();
        AtualizarCelulaTexto(caminhoData, "Vendas", "F2", "29/11/2026");

        var resultadoData = LeitorPlanilhaImportacaoV1.Ler(caminhoData);
        Assert.IsTrue(resultadoData.Erros.Any(erro => erro.Codigo == "data-iso-invalida"));

        var caminhoNumero = CriarArquivoSintetico("fracionario.xlsx");
        AtualizarCelulaNumero(caminhoNumero, "Parcelas", "D2", "10000.5");

        var resultadoNumero = LeitorPlanilhaImportacaoV1.Ler(caminhoNumero);
        Assert.IsTrue(resultadoNumero.Erros.Any(erro => erro.Codigo == "inteiro-invalido"));
    }

    private string CriarArquivoSintetico(string nomeArquivo = "planilha-sintetica.xlsx", bool contatoDesconhecido = false) =>
        CriarArquivoSinteticoNoCaminho(Path.Combine(_diretorioTemporario, nomeArquivo), contatoDesconhecido);

    internal static string CriarArquivoSinteticoNoCaminho(string caminho, bool contatoDesconhecido = false)
    {
        GeradorModeloPlanilhaImportacao.Gerar(caminho);

        var linhasPorAba = CriarLinhasSinteticas(contatoDesconhecido);
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbookPart = documento.WorkbookPart!;
        var sharedPart = workbookPart.AddNewPart<SharedStringTablePart>();
        var sharedTable = new SharedStringTable();
        sharedPart.SharedStringTable = sharedTable;
        var indicesShared = new Dictionary<string, int>(StringComparer.Ordinal);
        var workbook = workbookPart.Workbook ?? throw new AssertFailedException("Workbook ausente.");

        foreach (var definicao in ContratoPlanilhaImportacaoV1.Abas)
        {
            var aba = workbook.Sheets!.Elements<Sheet>()
                .Single(item => item.Name == definicao.Nome);
            var idParte = aba.Id?.Value ?? throw new AssertFailedException("Parte de worksheet sem ID.");
            var worksheetPart = (WorksheetPart)workbookPart.GetPartById(idParte);
            var worksheet = worksheetPart.Worksheet ?? throw new AssertFailedException("Worksheet ausente.");
            var sheetData = worksheet.GetFirstChild<SheetData>()
                ?? throw new AssertFailedException("SheetData ausente.");
            var numeroLinha = 2;

            foreach (var valores in linhasPorAba[definicao.Nome])
            {
                Assert.AreEqual(definicao.Colunas.Count, valores.Length, $"Fixture inválida para {definicao.Nome}.");
                var linha = new Row { RowIndex = (uint)numeroLinha };
                for (var indiceColuna = 0; indiceColuna < valores.Length; indiceColuna++)
                {
                    if (valores[indiceColuna] is null)
                    {
                        continue;
                    }

                    linha.AppendChild(CriarCelula(
                        definicao.Colunas[indiceColuna],
                        indiceColuna,
                        numeroLinha,
                        valores[indiceColuna]!,
                        sharedTable,
                        indicesShared));
                }

                sheetData.AppendChild(linha);
                numeroLinha++;
            }

            worksheet.Save();
        }

        sharedTable.Save();
        workbook.Save();
        return caminho;
    }

    private static Dictionary<string, object?[][]> CriarLinhasSinteticas(bool contatoDesconhecido)
    {
        const string vendaId = "venda-sintetica-001";
        const string parcelaId = "parcela-sintetica-001";
        const string recebimentoId = "recebimento-sintetico-001";
        const string abaControle = "ControlePorFora";
        var resumoGlobal = CriarResumo("Global", "GLOBAL", null, 1, 1, 1, 10_000, 0, 10_000, 0);
        var resumoControle = CriarResumo("Aba", abaControle, 4, 1, 1, 1, 10_000, 0, 10_000, 0);
        var resumoVazio = new object?[]
        {
            ContratoPlanilhaImportacaoV1.Versao,
            "lote-sintetico-001",
            new DateOnly(2026, 11, 29),
            "fixture-sintetica-v1",
            "Aba",
            "PrejuizosParaLancamento2026",
            1L,
            0L,
            0L,
            0L,
            0L,
            0L,
            0L,
            0L
        };
        var resumoPrejuizosJaLancados = resumoVazio.ToArray();
        resumoPrejuizosJaLancados[5] = "PrejuizosJaLancados";
        var resumoEncerrados = resumoVazio.ToArray();
        resumoEncerrados[5] = "JaEncerrados";
        var resumoStatusAtivo = CriarResumo("Status", "Ativo", null, 1, 1, 1, 10_000, 0, 10_000, 0);
        var resumoStatusPrejuizo = CriarResumo("Status", "Prejuizo", null, 0, 0, 0, 0, 0, 0, 0);

        var origens = new List<object?[]>
        {
            CriarOrigem("ControlePorFora", 1, "Outro", null, null, null, "NaoFinanceira", "Cabecalho"),
            CriarOrigem("PrejuizosParaLancamento2026", 1, "Outro", null, null, null, "NaoFinanceira", "Cabecalho"),
            CriarOrigem("PrejuizosJaLancados", 1, "Outro", null, null, null, "NaoFinanceira", "Cabecalho"),
            CriarOrigem("JaEncerrados", 1, "Outro", null, null, null, "NaoFinanceira", "Cabecalho"),
            CriarOrigem(abaControle, 2, "Venda", vendaId, null, null, "Incluir", null),
            CriarOrigem(abaControle, 3, "Parcela", vendaId, parcelaId, null, "Incluir", null),
            CriarOrigem(abaControle, 4, "Recebimento", vendaId, parcelaId, recebimentoId, "Incluir", null)
        };

        return new Dictionary<string, object?[][]>(StringComparer.Ordinal)
        {
            ["Lote"] =
            [
                resumoGlobal,
                resumoControle,
                resumoVazio,
                resumoPrejuizosJaLancados,
                resumoEncerrados,
                resumoStatusAtivo,
                resumoStatusPrejuizo
            ],
            ["Vendas"] =
            [
                [
                    vendaId,
                    "Cliente Sintético",
                    contatoDesconhecido ? null : "00123456789",
                    contatoDesconhecido ? null : "01123456789",
                    null,
                    new DateOnly(2026, 11, 29),
                    true,
                    abaControle
                ]
            ],
            ["Parcelas"] =
            [
                [parcelaId, vendaId, 1L, 10_000L, new DateOnly(2026, 12, 1), "Paga"]
            ],
            ["Recebimentos"] =
            [
                [recebimentoId, vendaId, 1L, "Entrada", 10_000L, null, null]
            ],
            ["Alocacoes"] =
            [
                [recebimentoId, parcelaId, 10_000L, 1L]
            ],
            ["Origens"] = origens.ToArray()
        };
    }

    private static object?[] CriarResumo(
        string escopo,
        string codigo,
        long? linhasOriginais,
        long vendas,
        long parcelas,
        long recebimentos,
        long baseCentavos,
        long recebidoDatado,
        long recebidoSemData,
        long acrescimos) =>
    [
        ContratoPlanilhaImportacaoV1.Versao,
        "lote-sintetico-001",
        new DateOnly(2026, 11, 29),
        "fixture-sintetica-v1",
        escopo,
        codigo,
        linhasOriginais,
        vendas,
        parcelas,
        recebimentos,
        baseCentavos,
        recebidoDatado,
        recebidoSemData,
        acrescimos
    ];

    private static object?[] CriarOrigem(
        string aba,
        long linha,
        string tipo,
        string? vendaId,
        string? parcelaId,
        string? recebimentoId,
        string decisao,
        string? justificativa) =>
    [
        aba,
        linha,
        tipo,
        vendaId,
        parcelaId,
        recebimentoId,
        decisao,
        null,
        null,
        justificativa
    ];

    private static Cell CriarCelula(
        ColunaPlanilhaImportacao coluna,
        int indiceColuna,
        int numeroLinha,
        object valor,
        SharedStringTable sharedTable,
        IDictionary<string, int> indicesShared)
    {
        var referencia = $"{NomeColuna(indiceColuna)}{numeroLinha}";
        if (coluna.TipoValor == TipoValorPlanilhaImportacaoV1.Inteiro)
        {
            var inteiro = (long)valor;
            return new Cell
            {
                CellReference = referencia,
                DataType = CellValues.Number,
                CellValue = new CellValue(inteiro.ToString(CultureInfo.InvariantCulture))
            };
        }

        var texto = coluna.TipoValor switch
        {
            TipoValorPlanilhaImportacaoV1.DataIso => ((DateOnly)valor).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TipoValorPlanilhaImportacaoV1.Booleano => (bool)valor ? "true" : "false",
            _ => (string)valor
        };

        if ((indiceColuna + numeroLinha) % 2 == 0)
        {
            if (!indicesShared.TryGetValue(texto, out var indiceTexto))
            {
                indiceTexto = indicesShared.Count;
                indicesShared.Add(texto, indiceTexto);
                sharedTable.AppendChild(new SharedStringItem(new Text(texto)
                {
                    Space = SpaceProcessingModeValues.Preserve
                }));
            }

            return new Cell
            {
                CellReference = referencia,
                DataType = CellValues.SharedString,
                CellValue = new CellValue(indiceTexto.ToString(CultureInfo.InvariantCulture))
            };
        }

        return new Cell
        {
            CellReference = referencia,
            DataType = CellValues.InlineString,
            InlineString = new InlineString(new Text(texto)
            {
                Space = SpaceProcessingModeValues.Preserve
            })
        };
    }

    internal static void AtualizarCelulaTexto(string caminho, string nomeAba, string referencia, string valor)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var celula = ObterCelula(documento, nomeAba, referencia);
        celula.DataType = CellValues.InlineString;
        celula.CellValue = null;
        celula.InlineString = new InlineString(new Text(valor));
        celula.Ancestors<Worksheet>().Single().Save();
    }

    private static void AtualizarCelulaNumero(string caminho, string nomeAba, string referencia, string valor)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var celula = ObterCelula(documento, nomeAba, referencia);
        celula.DataType = CellValues.Number;
        celula.InlineString = null;
        celula.CellValue = new CellValue(valor);
        celula.Ancestors<Worksheet>().Single().Save();
    }

    private static void AdicionarCelulaTexto(string caminho, string nomeAba, string referencia, string valor)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var (worksheet, rowNumber) = ObterWorksheet(documento, nomeAba, referencia);
        var linha = worksheet.GetFirstChild<SheetData>()!.Elements<Row>()
            .Single(item => item.RowIndex?.Value == (uint)rowNumber);
        linha.AppendChild(new Cell
        {
            CellReference = referencia,
            DataType = CellValues.InlineString,
            InlineString = new InlineString(new Text(valor))
        });
        worksheet.Save();
    }

    private static Cell ObterCelula(SpreadsheetDocument documento, string nomeAba, string referencia)
    {
        var (worksheet, rowNumber) = ObterWorksheet(documento, nomeAba, referencia);
        return worksheet.GetFirstChild<SheetData>()!.Elements<Row>()
            .Single(item => item.RowIndex?.Value == (uint)rowNumber)
            .Elements<Cell>()
            .Single(cell => cell.CellReference?.Value == referencia);
    }

    private static (Worksheet Worksheet, int NumeroLinha) ObterWorksheet(
        SpreadsheetDocument documento,
        string nomeAba,
        string referencia)
    {
        var workbookPart = documento.WorkbookPart!;
        var workbook = workbookPart.Workbook ?? throw new AssertFailedException("Workbook ausente.");
        var aba = workbook.Sheets!.Elements<Sheet>().Single(item => item.Name == nomeAba);
        var idParte = aba.Id?.Value ?? throw new AssertFailedException("Parte de worksheet sem ID.");
        var worksheetPart = (WorksheetPart)workbookPart.GetPartById(idParte);
        var worksheet = worksheetPart.Worksheet ?? throw new AssertFailedException("Worksheet ausente.");
        var indice = 0;
        while (indice < referencia.Length && char.IsAsciiLetter(referencia[indice]))
        {
            indice++;
        }

        var numeroLinha = int.Parse(referencia.AsSpan(indice), NumberStyles.None, CultureInfo.InvariantCulture);
        return (worksheet, numeroLinha);
    }

    private static string NomeColuna(int indiceZeroBased)
    {
        var numero = indiceZeroBased + 1;
        var nome = string.Empty;
        while (numero > 0)
        {
            var resto = (numero - 1) % 26;
            nome = (char)('A' + resto) + nome;
            numero = (numero - 1) / 26;
        }

        return nome;
    }

    private static string DescreverErros(ResultadoLeituraPlanilhaImportacaoV1 resultado) =>
        string.Join(", ", resultado.Erros.Select(erro =>
            $"{erro.Codigo}:{erro.Aba}:{erro.Linha}:{erro.Coluna}"));
}
