using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using VendasEmAberto.Infraestrutura.Importacao;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class LeitorOriginalPlanilhaTests
{
    private string _diretorioTemporario = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(Path.GetTempPath(), $"leitor-original-sintetico-{Guid.NewGuid():N}");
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
    public void Ler_InventariaQuatroAbasConteudoBrutoAuxiliaresMesclagensECabecalhoRepetido()
    {
        var caminho = CriarFonte();
        AdicionarLinha(caminho, "CONTROLE POR FORA", CriarLinhaTexto(6, ["DATA VENDA", "CLIENTE", "PC", "VALOR", "VENCIMENTO", "STATUS", "DATA PAGTO"]));
        AdicionarLinha(caminho, "CONTROLE POR FORA", new Row(
            new Cell { CellReference = "A9", StyleIndex = 1U }));
        var hashAntes = SHA256.HashData(File.ReadAllBytes(caminho));

        var resultado = LeitorOriginalPlanilha.Ler(caminho);

        Assert.IsTrue(resultado.Sucesso, String.Join(",", resultado.Erros.Select(erro => erro.Codigo)));
        Assert.AreEqual(4, resultado.Abas.Count);
        Assert.IsTrue(resultado.Abas.Single(aba => aba.Nome == "CONTROLE POR FORA").Linhas.Any(linha => linha.Numero == 6));
        Assert.IsFalse(resultado.Abas.Single(aba => aba.Nome == "CONTROLE POR FORA").Linhas.Any(linha => linha.Numero == 9));
        Assert.AreEqual("PAGO 100,00", resultado.Abas[0].Linhas.Single(linha => linha.Numero == 2)
            .Celulas.Single(celula => celula.Referencia == "F2").ValorBruto);
        Assert.AreEqual("I1:J1", resultado.Abas.Single(aba => aba.Nome == "PREJUIZOS PARA LANÇAR 2026").Mesclagens.Single());
        Assert.IsTrue(resultado.Abas.Single(aba => aba.Nome == "PREJUIZOS PARA LANÇAR 2026").Linhas
            .SelectMany(linha => linha.Celulas).Any(celula => celula.Referencia == "H3" && celula.ValorBruto == "ANOTAÇÃO AUXILIAR SINTÉTICA"));
        CollectionAssert.AreEqual(hashAntes, SHA256.HashData(File.ReadAllBytes(caminho)));
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.sqlite", SearchOption.AllDirectories).Any());
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.db", SearchOption.AllDirectories).Any());
    }

    [TestMethod]
    public void Ler_RecusaAbaAusenteDesconhecidaOuDuplicada()
    {
        var ausente = CriarFonte("ausente.xlsx");
        RemoverAba(ausente, "JÁ ENCERRADOS");
        AssertCodigo(LeitorOriginalPlanilha.Ler(ausente), "aba-ausente");

        var desconhecida = CriarFonte("desconhecida.xlsx");
        RenomearAba(desconhecida, "JÁ ENCERRADOS", "ABA EXTRA SINTÉTICA");
        AssertCodigo(LeitorOriginalPlanilha.Ler(desconhecida), "aba-desconhecida");

        var duplicada = CriarFonte("duplicada.xlsx");
        DuplicarAba(duplicada, "CONTROLE POR FORA");
        AssertCodigo(LeitorOriginalPlanilha.Ler(duplicada), "aba-duplicada");
    }

    [TestMethod]
    public void Ler_RecusaFormulaMacroLinkExternoDtdECriptografia()
    {
        var formula = CriarFonte("formula.xlsx");
        AtualizarCelulaComFormula(formula);
        AssertCodigo(LeitorOriginalPlanilha.Ler(formula), "formula-nao-suportada");

        var macro = CriarFonte("macro.xlsx");
        AdicionarEntradaZip(macro, "xl/vbaProject.bin", [1, 2, 3]);
        AssertCodigo(LeitorOriginalPlanilha.Ler(macro), "macro-nao-suportada");

        var link = CriarFonte("link.xlsx");
        AdicionarEntradaZip(link, "xl/worksheets/_rels/sheet1.xml.rels", Encoding.UTF8.GetBytes("""
            <?xml version="1.0" encoding="UTF-8"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="https://example.invalid/sintetico" TargetMode="External" />
            </Relationships>
            """));
        AssertCodigo(LeitorOriginalPlanilha.Ler(link), "link-externo-nao-suportado");

        var dtd = CriarFonte("dtd.xlsx");
        SubstituirEntradaZip(dtd, "xl/worksheets/sheet1.xml", Encoding.UTF8.GetBytes("""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE worksheet [<!ENTITY x SYSTEM "file:///sintetico-nao-existente">]>
            <worksheet>&x;</worksheet>
            """));
        AssertCodigo(LeitorOriginalPlanilha.Ler(dtd), "pacote-xlsx-invalido");

        var criptografado = Path.Combine(_diretorioTemporario, "criptografado.xlsx");
        File.WriteAllBytes(criptografado, [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]);
        AssertCodigo(LeitorOriginalPlanilha.Ler(criptografado), "pacote-criptografado-nao-suportado");
    }

    [TestMethod]
    public void Ler_RecusaLimitesSemTruncarECancelamento()
    {
        var caminho = CriarFonte();
        var limitesCompactados = LimitesLeituraPlanilhaImportacaoV1.Padrao with
        {
            BytesArquivoComprimido = new FileInfo(caminho).Length - 1
        };
        AssertCodigo(LeitorOriginalPlanilha.Ler(caminho, limitesCompactados), "limite-arquivo-comprimido-excedido");

        var limitesDescompactados = LimitesLeituraPlanilhaImportacaoV1.Padrao with { BytesDescomprimidos = 1 };
        AssertCodigo(LeitorOriginalPlanilha.Ler(caminho, limitesDescompactados), "limite-arquivo-descomprimido-excedido");

        var limitesLinhas = LimitesLeituraPlanilhaImportacaoV1.Padrao with { LinhasDeDados = 1 };
        AssertCodigo(LeitorOriginalPlanilha.Ler(caminho, limitesLinhas), "limite-linhas-excedido");

        var limitesCelula = LimitesLeituraPlanilhaImportacaoV1.Padrao with { CaracteresPorCelula = 4 };
        var resultadoCelula = LeitorOriginalPlanilha.Ler(caminho, limitesCelula);
        AssertCodigo(resultadoCelula, "limite-caracteres-celula-excedido");
        Assert.IsFalse(String.Join("|", resultadoCelula.Erros).Contains("Cliente Sintético", StringComparison.Ordinal));

        using var cancelamento = new CancellationTokenSource();
        cancelamento.Cancel();
        AssertCodigo(LeitorOriginalPlanilha.Ler(caminho, cancelamento.Token), "operacao-cancelada");
    }

    [TestMethod]
    public void Ler_DiagnosticosNaoExibemValorPrivadoNemCaminho()
    {
        var caminho = CriarFonte("canario-sintetico-nao-diagnosticar.xlsx");
        AtualizarCelulaTexto(caminho, "CONTROLE POR FORA", "B2", "CANARIO PRIVADO SINTETICO");
        AdicionarFormulaNomeado(caminho);

        var resultado = LeitorOriginalPlanilha.Ler(caminho);
        var diagnosticos = String.Join("|", resultado.Erros);

        AssertCodigo(resultado, "formula-nao-suportada");
        Assert.IsFalse(diagnosticos.Contains("CANARIO PRIVADO SINTETICO", StringComparison.Ordinal));
        Assert.IsFalse(diagnosticos.Contains(caminho, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void Ler_PreservaSistemaDeDatas1904DoWorkbook()
    {
        var caminho = CriarFonte("sistema-1904.xlsx");
        using (var documento = SpreadsheetDocument.Open(caminho, isEditable: true))
        {
            var workbook = documento.WorkbookPart!.Workbook!;
            workbook.WorkbookProperties ??= new WorkbookProperties();
            workbook.WorkbookProperties.Date1904 = true;
            workbook.Save();
        }

        var resultado = LeitorOriginalPlanilha.Ler(caminho);

        Assert.IsTrue(resultado.Sucesso);
        Assert.IsTrue(resultado.UsaData1904);
    }

    private string CriarFonte(string nome = "fonte.xlsx") =>
        FixturePlanilhaOriginalSintetica.Criar(Path.Combine(_diretorioTemporario, nome));

    private static void AssertCodigo(ResultadoLeituraOriginalPlanilha resultado, string codigo)
    {
        Assert.IsFalse(resultado.Sucesso);
        Assert.IsTrue(resultado.Erros.Any(erro => erro.Codigo == codigo),
            String.Join(",", resultado.Erros.Select(erro => erro.Codigo)));
    }

    private static Row CriarLinhaTexto(uint numero, IReadOnlyList<string> valores)
    {
        var linha = new Row { RowIndex = numero };
        for (var indice = 0; indice < valores.Count; indice++)
        {
            linha.AppendChild(new Cell
            {
                CellReference = $"{(char)('A' + indice)}{numero}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(valores[indice]))
            });
        }

        return linha;
    }

    private static void AdicionarLinha(string caminho, string nomeAba, Row linha)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbookPart = documento.WorkbookPart!;
        var sheet = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == nomeAba);
        var worksheet = ((WorksheetPart)workbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
        worksheet.GetFirstChild<SheetData>()!.AppendChild(linha);
        worksheet.Save();
    }

    private static void RemoverAba(string caminho, string nome)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbookPart = documento.WorkbookPart!;
        var sheet = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == nome);
        workbookPart.DeletePart(sheet.Id!.Value!);
        sheet.Remove();
        workbookPart.Workbook.Save();
    }

    private static void RenomearAba(string caminho, string origem, string destino)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbook = documento.WorkbookPart!.Workbook!;
        workbook.Sheets!.Elements<Sheet>().Single(item => item.Name == origem).Name = destino;
        workbook.Save();
    }

    private static void DuplicarAba(string caminho, string nome)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbookPart = documento.WorkbookPart!;
        var original = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == nome);
        var copia = workbookPart.AddNewPart<WorksheetPart>();
        copia.Worksheet = new Worksheet(new SheetData());
        copia.Worksheet.Save();
        workbookPart.Workbook.Sheets.Append(new Sheet
        {
            Id = workbookPart.GetIdOfPart(copia),
            SheetId = 10U,
            Name = original.Name!.Value
        });
        workbookPart.Workbook.Save();
    }

    private static void AtualizarCelulaComFormula(string caminho)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var worksheet = documento.WorkbookPart!.WorksheetParts.First().Worksheet!;
        var cell = worksheet.Descendants<Cell>().First();
        cell.CellFormula = new CellFormula("1+1");
        cell.CellValue = new CellValue("2");
        worksheet.Save();
    }

    private static void AtualizarCelulaTexto(string caminho, string nomeAba, string referencia, string texto)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbookPart = documento.WorkbookPart!;
        var sheet = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == nomeAba);
        var worksheet = ((WorksheetPart)workbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
        var cell = worksheet.Descendants<Cell>().Single(item => item.CellReference == referencia);
        cell.DataType = CellValues.InlineString;
        cell.CellValue = null;
        cell.InlineString = new InlineString(new Text(texto));
        worksheet.Save();
    }

    private static void AdicionarFormulaNomeado(string caminho)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbook = documento.WorkbookPart!.Workbook!;
        workbook.DefinedNames ??= new DefinedNames();
        workbook.DefinedNames.Append(new DefinedName("A1") { Name = "NomeSintetico" });
        workbook.Save();
    }

    private static void AdicionarEntradaZip(string caminho, string nome, byte[] conteudo)
    {
        using var arquivo = new FileStream(caminho, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var zip = new ZipArchive(arquivo, ZipArchiveMode.Update);
        using var destino = zip.CreateEntry(nome).Open();
        destino.Write(conteudo);
    }

    private static void SubstituirEntradaZip(string caminho, string nome, byte[] conteudo)
    {
        using var arquivo = new FileStream(caminho, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var zip = new ZipArchive(arquivo, ZipArchiveMode.Update);
        zip.GetEntry(nome)?.Delete();
        using var destino = zip.CreateEntry(nome).Open();
        destino.Write(conteudo);
    }
}
