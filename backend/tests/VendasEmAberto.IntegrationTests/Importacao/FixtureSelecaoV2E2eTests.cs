using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using VendasEmAberto.Aplicacao.Persistencia;
using VendasEmAberto.Infraestrutura.Importacao;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
[DoNotParallelize]
public sealed class FixtureSelecaoV2E2eTests
{
    [TestMethod]
    public void CriarFonteOriginalSinteticaParaE2eV2()
    {
        var caminho = ExigirCaminho("VENDAS_E2E_V2_FONTE");
        Assert.IsFalse(File.Exists(caminho));
        FixturePlanilhaOriginalSintetica.Criar(caminho);
        Assert.IsTrue(File.Exists(caminho));
    }

    [TestMethod]
    public void RevisarPacoteSinteticoParaSelecaoV2E2e()
    {
        var pacote = ExigirCaminho("VENDAS_E2E_V2_PACOTE");
        var caminhoTrabalho = Path.Combine(pacote, "trabalho.xlsx");
        Assert.IsTrue(File.Exists(caminhoTrabalho));
        var variacao = Environment.GetEnvironmentVariable("VENDAS_E2E_V2_VARIACAO") ?? "principal";
        using (var documento = SpreadsheetDocument.Open(caminhoTrabalho, isEditable: true))
        {
            var candidatos = ObterWorksheet(documento, "Candidatos");
            foreach (var linha in candidatos.GetFirstChild<SheetData>()!.Elements<Row>().Skip(1))
            {
                DefinirValor(linha, "B", "Excluir");
                DefinirValor(linha, "C", "fora-da-selecao-sintetica");
            }

            var linhas = ObterWorksheet(documento, "Linhas");
            foreach (var linha in linhas.GetFirstChild<SheetData>()!.Elements<Row>().Skip(1))
            {
                DefinirValor(linha, "C", "ExcluirPendente");
                DefinirValor(linha, "E", "fora-da-selecao-sintetica");
            }

            var linhaSelecionada = linhas.GetFirstChild<SheetData>()!.Elements<Row>().Skip(1).Single(linha =>
                LerValor(linha, "A") == "CONTROLE POR FORA" && LerValor(linha, "B") == "2");
            var candidatoId = LerValor(linhaSelecionada, "D")!;
            var candidato = candidatos.GetFirstChild<SheetData>()!.Elements<Row>().Skip(1).Single(linha =>
                LerValor(linha, "A") == candidatoId);
            DefinirValor(candidato, "B", "Incluir");
            DefinirValor(candidato, "C", "");
            DefinirValor(candidato, "D", "venda-e2e-v2-sintetica");
            DefinirValor(linhaSelecionada, "C", "Incluir");
            DefinirValor(linhaSelecionada, "E", "");

            var vendas = ObterWorksheet(documento, "Vendas");
            AdicionarLinhaFinanceira(vendas, new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["vendaOrigemId"] = "venda-e2e-v2-sintetica",
                ["nome"] = variacao == "segunda" ? "E2E V2 Seleção Alternativa" : "E2E V2 Venda Sintética",
                ["cpf"] = null,
                ["telefone"] = null,
                ["descricao"] = $"Seleção parcial sintética {variacao}",
                ["dataVenda"] = "2026-01-10",
                ["temEntrada"] = "false",
                ["origemAdministrativa"] = "ControlePorFora"
            });
            AdicionarLinhaFinanceira(ObterWorksheet(documento, "Parcelas"), new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["parcelaOrigemId"] = "parcela-e2e-v2-1",
                ["vendaOrigemId"] = "venda-e2e-v2-sintetica",
                ["numero"] = "1",
                ["valorBaseCentavos"] = "10000",
                ["vencimento"] = "2026-02-10",
                ["situacaoConferidaOrigem"] = "Paga"
            });
            AdicionarLinhaFinanceira(ObterWorksheet(documento, "Parcelas"), new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["parcelaOrigemId"] = "parcela-e2e-v2-2",
                ["vendaOrigemId"] = "venda-e2e-v2-sintetica",
                ["numero"] = "2",
                ["valorBaseCentavos"] = "10000",
                ["vencimento"] = "2026-03-10",
                ["situacaoConferidaOrigem"] = "Atrasada"
            });
            AdicionarLinhaFinanceira(ObterWorksheet(documento, "Recebimentos"), new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["recebimentoOrigemId"] = "recebimento-e2e-v2-entrada",
                ["vendaOrigemId"] = "venda-e2e-v2-sintetica",
                ["ordemRegistro"] = "1",
                ["tipo"] = "Historico",
                ["valorRecebidoCentavos"] = "10000",
                ["data"] = "2026-02-10",
                ["forma"] = "Pix"
            });
            AdicionarLinhaFinanceira(ObterWorksheet(documento, "Alocacoes"), new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["recebimentoOrigemId"] = "recebimento-e2e-v2-entrada",
                ["parcelaOrigemId"] = "parcela-e2e-v2-1",
                ["valorRecebidoAlocadoCentavos"] = "10000",
                ["ordem"] = "1"
            });
            var vinculos = ObterWorksheet(documento, "Vinculos");
            AdicionarVinculo(vinculos, "CONTROLE POR FORA", 2, "Venda", "venda-e2e-v2-sintetica");
            AdicionarVinculo(vinculos, "CONTROLE POR FORA", 2, "Parcela", "parcela-e2e-v2-1");
            AdicionarVinculo(vinculos, "CONTROLE POR FORA", 2, "Parcela", "parcela-e2e-v2-2");
            AdicionarVinculo(vinculos, "CONTROLE POR FORA", 2, "Recebimento", "recebimento-e2e-v2-entrada");
            documento.WorkbookPart!.Workbook!.Save();
        }

        var validacao = ValidadorTrabalhoRevisaoPlanilha.Validar(pacote);
        Assert.IsTrue(validacao.Valido, string.Join(",", validacao.Erros));
        var destinoDiagnostico = Path.Combine(pacote, "exportacao-diagnostico");
        var exportacaoDiagnostico = ExportadorSelecaoPlanilha.Exportar(pacote, destinoDiagnostico);
        Assert.IsTrue(exportacaoDiagnostico.Exportada, string.Join(",", exportacaoDiagnostico.Erros));
        Directory.Delete(destinoDiagnostico, recursive: true);
    }

    [TestMethod]
    public async Task InicializarBancoVazioSinteticoParaE2eV2()
    {
        var caminho = ExigirCaminho("VENDAS_E2E_V2_BANCO");
        Assert.IsFalse(File.Exists(caminho));
        var resultado = await new InicializadorSqlite().InicializarAsync(caminho);
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(resultado);
        Assert.IsTrue(File.Exists(caminho));
    }

    private static string ExigirCaminho(string variavel)
    {
        var caminho = Environment.GetEnvironmentVariable(variavel);
        if (string.IsNullOrWhiteSpace(caminho))
        {
            Assert.Inconclusive($"Fixture auxiliar do E2E; defina {variavel} com um caminho sintético absoluto.");
        }
        Assert.IsTrue(Path.IsPathFullyQualified(caminho));
        return caminho!;
    }

    private static Worksheet ObterWorksheet(SpreadsheetDocument documento, string nome)
    {
        var workbookPart = documento.WorkbookPart!;
        var sheet = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == nome);
        return ((WorksheetPart)workbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
    }

    private static string? LerValor(Row row, string coluna)
    {
        var celula = row.Elements<Cell>().SingleOrDefault(item =>
            item.CellReference!.Value!.StartsWith(coluna, StringComparison.Ordinal));
        return celula?.InlineString?.InnerText ?? celula?.CellValue?.Text;
    }

    private static void DefinirValor(Row row, string coluna, string valor)
    {
        var celula = row.Elements<Cell>().SingleOrDefault(item =>
            item.CellReference!.Value!.StartsWith(coluna, StringComparison.Ordinal));
        if (celula is null)
        {
            celula = new Cell { CellReference = $"{coluna}{row.RowIndex!.Value}" };
            row.AppendChild(celula);
        }
        celula.DataType = CellValues.InlineString;
        celula.CellValue = null;
        celula.InlineString = new InlineString(new Text(valor) { Space = SpaceProcessingModeValues.Preserve });
    }

    private static void AdicionarLinhaFinanceira(Worksheet worksheet, IReadOnlyDictionary<string, string?> campos)
    {
        var dados = worksheet.GetFirstChild<SheetData>()!;
        var linha = new Row { RowIndex = dados.Elements<Row>().Max(row => row.RowIndex?.Value ?? 0U) + 1 };
        var cabecalhos = dados.Elements<Row>().First().Elements<Cell>().ToDictionary(
            celula => LerValor(celula)!,
            celula => ColunaReferencia(celula.CellReference!.Value!),
            StringComparer.Ordinal);
        foreach (var (campo, valor) in campos)
        {
            if (valor is null) continue;
            var coluna = cabecalhos[campo];
            var referencia = $"{coluna}{linha.RowIndex!.Value}";
            var celula = new Cell { CellReference = referencia };
            if (campo is "numero" or "valorBaseCentavos" or "ordemRegistro" or "valorRecebidoCentavos" or "valorRecebidoAlocadoCentavos" or "ordem")
            {
                celula.DataType = CellValues.Number;
                celula.CellValue = new CellValue(valor);
            }
            else
            {
                celula.DataType = CellValues.InlineString;
                celula.InlineString = new InlineString(new Text(valor));
            }
            linha.AppendChild(celula);
        }
        dados.AppendChild(linha);
    }

    private static string ColunaReferencia(string referencia) =>
        new(referencia.TakeWhile(char.IsAsciiLetter).ToArray());

    private static void AdicionarVinculo(Worksheet worksheet, string aba, uint linhaOrigem, string tipo, string entidade)
    {
        var dados = worksheet.GetFirstChild<SheetData>()!;
        var numeroLinha = dados.Elements<Row>().Max(row => row.RowIndex?.Value ?? 0U) + 1;
        var valores = new[]
        {
            aba,
            linhaOrigem.ToString(CultureInfo.InvariantCulture),
            tipo,
            entidade,
            "Canonica",
            aba,
            linhaOrigem.ToString(CultureInfo.InvariantCulture)
        };
        var row = new Row { RowIndex = numeroLinha };
        for (var indice = 0; indice < valores.Length; indice++)
        {
            row.AppendChild(new Cell
            {
                CellReference = $"{(char)('A' + indice)}{numeroLinha}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(valores[indice]))
            });
        }
        dados.AppendChild(row);
    }

    private static string? LerValor(Cell celula) => celula.InlineString?.InnerText ?? celula.CellValue?.Text;
}
