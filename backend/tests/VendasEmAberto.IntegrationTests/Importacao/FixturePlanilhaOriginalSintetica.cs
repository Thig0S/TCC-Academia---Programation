using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VendasEmAberto.IntegrationTests.Importacao;

internal static class FixturePlanilhaOriginalSintetica
{
    private static readonly string[] AbasOriginais =
    [
        "CONTROLE POR FORA",
        "PREJUIZOS PARA LANÇAR 2026",
        "PREJUÍZOS JÁ LANÇADOS",
        "JÁ ENCERRADOS"
    ];

    public static string Criar(string caminho)
    {
        using var documento = SpreadsheetDocument.Create(caminho, SpreadsheetDocumentType.Workbook);
        var workbookPart = documento.AddWorkbookPart();
        workbookPart.Workbook = new Workbook();
        var sheets = workbookPart.Workbook.AppendChild(new Sheets());

        for (var indice = 0; indice < AbasOriginais.Length; indice++)
        {
            var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
            worksheetPart.Worksheet = new Worksheet(new SheetData());
            var sheet = new Sheet
            {
                Id = workbookPart.GetIdOfPart(worksheetPart),
                SheetId = (uint)(indice + 1),
                Name = AbasOriginais[indice]
            };
            sheets.Append(sheet);

            if (indice == 0)
            {
                PreencherControlePorFora(worksheetPart.Worksheet);
            }
            else
            {
                PreencherAbaAuxiliar(worksheetPart.Worksheet, indice);
            }

            worksheetPart.Worksheet.Save();
        }

        workbookPart.Workbook.Save();
        return caminho;
    }

    private static void PreencherControlePorFora(Worksheet worksheet)
    {
        var dados = worksheet.GetFirstChild<SheetData>()!;
        dados.AppendChild(CriarLinha(1, ["DATA VENDA", "CLIENTE", "PC", "VALOR", "VENCIMENTO", "STATUS", "DATA PAGTO"]));
        dados.AppendChild(CriarLinha(2, ["2026-01-10", "Cliente Sintético Repetido", "1", "100,00", "2026-02-10", "PAGO 100,00", "2026-02-10"]));
        dados.AppendChild(CriarLinha(3, ["2026-01-10", "Cliente Sintético Repetido", "2", "100,00", "2026-03-10", "BRANCO", ""]));
        dados.AppendChild(CriarLinha(4, ["2026-01-10", "Cliente Sintético Repetido", "1", "80,00", "2026-02-10", "VERMELHO", ""]));
        dados.AppendChild(CriarLinha(5, ["2026-02-01", "Cliente Sintético Pendente", "1", "50,00", "2026-03-01", "VERDE", ""]));
    }

    private static void PreencherAbaAuxiliar(Worksheet worksheet, int indice)
    {
        var dados = worksheet.GetFirstChild<SheetData>()!;
        dados.AppendChild(CriarLinha(1, ["DATA VENDA", "CLIENTE", "PC", "VALOR", "VENCIMENTO", "STATUS", "DATA PAGTO"]));
        dados.AppendChild(CriarLinha(2, [$"2026-02-05", $"Registro Sintético Aba {indice + 1}", "1", "25,00", "2026-03-05", "BRANCO", ""]));
        if (indice == 1)
        {
            dados.AppendChild(CriarLinha(3, ["", "", "", "", "", "", "", "ANOTAÇÃO AUXILIAR SINTÉTICA"]));
            worksheet.AppendChild(new MergeCells(new MergeCell { Reference = "I1:J1" }));
        }
    }

    private static Row CriarLinha(uint numero, IReadOnlyList<string> valores)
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
}
