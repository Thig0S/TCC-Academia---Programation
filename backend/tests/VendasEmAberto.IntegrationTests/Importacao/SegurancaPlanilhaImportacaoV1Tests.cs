using System.Globalization;
using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using VendasEmAberto.Infraestrutura.Importacao;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class SegurancaPlanilhaImportacaoV1Tests
{
    private string _diretorioTemporario = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-seguranca-importacao-{Guid.NewGuid():N}");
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
    public void Ler_RecusaFormulaEmQualquerCelulaDaAba()
    {
        var caminho = CriarModelo();
        AtualizarCelulaComFormula(caminho, "Vendas", "A1");

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "formula-nao-suportada"));
    }

    [TestMethod]
    public void Ler_RecusaPacoteComParteDeMacroMesmoComExtensaoXlsx()
    {
        var caminho = CriarModelo();
        AdicionarEntradaZip(caminho, "xl/vbaProject.bin", [1, 2, 3, 4]);

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "macro-nao-suportada"));
    }

    [TestMethod]
    public void Ler_RecusaRelacionamentoExternoSemResolverDestino()
    {
        var caminho = CriarModelo();
        var relacionamento = """
            <?xml version="1.0" encoding="UTF-8"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rIdExterno" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="https://example.invalid/referencia" TargetMode="External" />
            </Relationships>
            """;
        AdicionarEntradaZip(caminho, "xl/worksheets/_rels/sheet1.xml.rels", Encoding.UTF8.GetBytes(relacionamento));

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "link-externo-nao-suportado"));
    }

    [TestMethod]
    public void Ler_RecusaPacoteOfficeCriptografado()
    {
        var caminho = Path.Combine(_diretorioTemporario, "protegido.xlsx");
        File.WriteAllBytes(caminho, [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]);

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "pacote-criptografado-nao-suportado"));
    }

    [TestMethod]
    public void Ler_RecusaCelulasMescladas()
    {
        var caminho = CriarModelo();
        AdicionarMesclagem(caminho, "Vendas", "A1:B1");

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "celula-mesclada-nao-suportada"));
    }

    [TestMethod]
    public void Ler_RecusaPacoteZipInvalido()
    {
        var caminho = Path.Combine(_diretorioTemporario, "invalido.xlsx");
        File.WriteAllBytes(caminho, Encoding.UTF8.GetBytes("nao e um pacote Open XML"));

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "pacote-xlsx-invalido"));
        Assert.IsFalse(resultado.Erros.Any(erro => erro.Aba is not null || erro.Coluna is not null));
    }

    [TestMethod]
    public void Ler_RecusaXmlInternoMalformado()
    {
        var caminho = CriarModelo("xml-invalido.xlsx");
        SubstituirEntradaZip(
            caminho,
            "xl/worksheets/sheet1.xml",
            Encoding.UTF8.GetBytes("<worksheet><sheetData></worksheet>"));

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "pacote-xlsx-invalido"));
        Assert.IsFalse(resultado.Erros.Any(erro => erro.Aba is not null || erro.Coluna is not null));
    }

    [TestMethod]
    public void Ler_RecusaDtdSemResolverEntidadeExterna()
    {
        var caminho = CriarModelo("xml-com-dtd.xlsx");
        const string documentoComDtd = """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE worksheet [<!ENTITY conteudo SYSTEM "file:///C:/sintetico-nao-existente.txt">]>
            <worksheet>&conteudo;</worksheet>
            """;
        SubstituirEntradaZip(
            caminho,
            "xl/worksheets/sheet1.xml",
            Encoding.UTF8.GetBytes(documentoComDtd));

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "pacote-xlsx-invalido"));
        Assert.IsFalse(resultado.Erros.Any(erro => erro.Aba is not null || erro.Coluna is not null));
    }

    [TestMethod]
    public void Ler_AplicaLimitesDoContratoSemTruncarDados()
    {
        Assert.AreEqual(20L * 1024 * 1024, LimitesLeituraPlanilhaImportacaoV1.Padrao.BytesArquivoComprimido);
        Assert.AreEqual(200L * 1024 * 1024, LimitesLeituraPlanilhaImportacaoV1.Padrao.BytesDescomprimidos);
        Assert.AreEqual(100_000, LimitesLeituraPlanilhaImportacaoV1.Padrao.LinhasDeDados);
        Assert.AreEqual(32_000, LimitesLeituraPlanilhaImportacaoV1.Padrao.CaracteresPorCelula);

        var caminhoTamanho = CriarModelo("limite-tamanho.xlsx");
        var limiteComprimido = LimitesLeituraPlanilhaImportacaoV1.Padrao with
        {
            BytesArquivoComprimido = new FileInfo(caminhoTamanho).Length - 1
        };
        AssertCodigoErro(caminhoTamanho, limiteComprimido, "limite-arquivo-comprimido-excedido");

        var caminhoDescomprimido = CriarModelo("limite-descomprimido.xlsx");
        var limiteDescomprimido = LimitesLeituraPlanilhaImportacaoV1.Padrao with
        {
            BytesDescomprimidos = 1
        };
        AssertCodigoErro(caminhoDescomprimido, limiteDescomprimido, "limite-arquivo-descomprimido-excedido");

        var caminhoLinhas = CriarModelo("limite-linhas.xlsx");
        AdicionarCelulaTexto(caminhoLinhas, "Vendas", "A2", "venda-sintetica");
        var limiteLinhas = LimitesLeituraPlanilhaImportacaoV1.Padrao with { LinhasDeDados = 0 };
        AssertCodigoErro(caminhoLinhas, limiteLinhas, "limite-linhas-excedido");

        var caminhoCaracteres = CriarModelo("limite-caracteres.xlsx");
        var textoExcessivo = new string('x', 41);
        AdicionarCelulaTexto(caminhoCaracteres, "Vendas", "A2", textoExcessivo);
        var limiteCaracteres = LimitesLeituraPlanilhaImportacaoV1.Padrao with { CaracteresPorCelula = 40 };
        var resultadoCaracteres = LeitorPlanilhaImportacaoV1.Ler(caminhoCaracteres, limiteCaracteres);
        Assert.IsTrue(resultadoCaracteres.Erros.Any(erro => erro.Codigo == "limite-caracteres-celula-excedido"));
        var diagnosticos = string.Join("|", resultadoCaracteres.Erros);
        Assert.IsFalse(diagnosticos.Contains(textoExcessivo, StringComparison.Ordinal));
        Assert.IsFalse(diagnosticos.Contains(caminhoCaracteres, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void Ler_RecusaExtensaoMacroHabilitada()
    {
        var caminho = Path.Combine(_diretorioTemporario, "planilha.xlsm");
        File.WriteAllBytes(caminho, [1, 2, 3]);

        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);

        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == "macro-nao-suportada"));
    }

    private string CriarModelo(string nomeArquivo = "modelo.xlsx")
    {
        var caminho = Path.Combine(_diretorioTemporario, nomeArquivo);
        GeradorModeloPlanilhaImportacao.Gerar(caminho);
        return caminho;
    }

    private static void AssertCodigoErro(
        string caminho,
        LimitesLeituraPlanilhaImportacaoV1 limites,
        string codigo)
    {
        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho, limites);
        Assert.IsFalse(resultado.Sucesso);
        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == codigo),
            string.Join(", ", resultado.Erros.Select(erro => erro.Codigo)));
    }

    private static void AdicionarEntradaZip(string caminho, string nome, byte[] conteudo)
    {
        using var arquivo = new FileStream(caminho, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var pacote = new ZipArchive(arquivo, ZipArchiveMode.Update);
        var entrada = pacote.CreateEntry(nome);
        using var destino = entrada.Open();
        destino.Write(conteudo);
    }

    private static void SubstituirEntradaZip(string caminho, string nome, byte[] conteudo)
    {
        using var arquivo = new FileStream(caminho, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var pacote = new ZipArchive(arquivo, ZipArchiveMode.Update);
        pacote.GetEntry(nome)?.Delete();
        var entrada = pacote.CreateEntry(nome);
        using var destino = entrada.Open();
        destino.Write(conteudo);
    }

    private static void AtualizarCelulaComFormula(string caminho, string nomeAba, string referencia)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var (worksheet, linha) = ObterLinha(documento, nomeAba, referencia);
        var celula = linha.Elements<Cell>().Single(item => item.CellReference?.Value == referencia);
        celula.DataType = CellValues.String;
        celula.InlineString = null;
        celula.CellFormula = new CellFormula("\"cabecalho\"");
        celula.CellValue = new CellValue("cabecalho");
        worksheet.Save();
    }

    private static void AdicionarMesclagem(string caminho, string nomeAba, string referencia)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbookPart = documento.WorkbookPart!;
        var workbook = workbookPart.Workbook!;
        var aba = workbook.Sheets!.Elements<Sheet>().Single(item => item.Name == nomeAba);
        var idParte = aba.Id?.Value ?? throw new AssertFailedException("Parte de worksheet sem ID.");
        var parte = (WorksheetPart)workbookPart.GetPartById(idParte);
        var worksheet = parte.Worksheet!;
        worksheet.AppendChild(new MergeCells(new MergeCell { Reference = referencia }));
        worksheet.Save();
    }

    private static void AdicionarCelulaTexto(
        string caminho,
        string nomeAba,
        string referencia,
        string valor)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var (worksheet, linha) = ObterLinha(documento, nomeAba, referencia);
        linha.AppendChild(new Cell
        {
            CellReference = referencia,
            DataType = CellValues.InlineString,
            InlineString = new InlineString(new Text(valor)
            {
                Space = SpaceProcessingModeValues.Preserve
            })
        });
        worksheet.Save();
    }

    private static (Worksheet Worksheet, Row Linha) ObterLinha(
        SpreadsheetDocument documento,
        string nomeAba,
        string referencia)
    {
        var workbookPart = documento.WorkbookPart!;
        var aba = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == nomeAba);
        var idParte = aba.Id?.Value ?? throw new AssertFailedException("Parte de worksheet sem ID.");
        var parte = (WorksheetPart)workbookPart.GetPartById(idParte);
        var worksheet = parte.Worksheet!;
        var indice = 0;
        while (indice < referencia.Length && char.IsAsciiLetter(referencia[indice]))
        {
            indice++;
        }

        var numeroLinha = int.Parse(referencia.AsSpan(indice), NumberStyles.None, CultureInfo.InvariantCulture);
        var linha = worksheet.GetFirstChild<SheetData>()!.Elements<Row>()
            .SingleOrDefault(item => item.RowIndex?.Value == (uint)numeroLinha);
        if (linha is null)
        {
            linha = new Row { RowIndex = (uint)numeroLinha };
            worksheet.GetFirstChild<SheetData>()!.AppendChild(linha);
        }

        return (worksheet, linha);
    }
}
