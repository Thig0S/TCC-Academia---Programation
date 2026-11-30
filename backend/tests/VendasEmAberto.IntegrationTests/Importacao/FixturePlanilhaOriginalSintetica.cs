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
        dados.AppendChild(CriarLinha(1, ["CLIENTE", "DATA", "PC", "VALOR", "VENCIMENTO", "STATUS", "OBS", "RECEBIDO", "DATA RECEBIMENTO"]));
        dados.AppendChild(CriarLinha(2, ["Cliente Sintético Repetido", "2026-01-10", "1", "100,00", "2026-02-10", "VERDE", "vínculos sintéticos conferidos", "100,00", "2026-02-10"]));
        dados.AppendChild(CriarLinha(3, ["Cliente Sintético Repetido", "2026-01-10", "2", "100,00", "2026-03-10", "BRANCO", "mesmo bloco sintético", "", ""]));
        dados.AppendChild(CriarLinha(4, ["Cliente Sintético Repetido", "2026-01-10", "1", "80,00", "2026-02-10", "VERMELHO", "PC reiniciada; candidato distinto", "", ""]));
        dados.AppendChild(CriarLinha(5, ["Cliente Sintético Pendente", "2026-02-01", "1", "50,00", "2026-03-01", "VERDE", "valor de recebimento não comprovado", "", ""]));

        var linhaAuxiliar = CriarLinha(7, ["", "", "", "", "", "", "", "ANOTAÇÃO AUXILIAR SINTÉTICA"]);
        dados.AppendChild(linhaAuxiliar);
        worksheet.AppendChild(new MergeCells(new MergeCell { Reference = "A6:B6" }));
    }

    private static void PreencherAbaAuxiliar(Worksheet worksheet, int indice)
    {
        var dados = worksheet.GetFirstChild<SheetData>()!;
        dados.AppendChild(CriarLinha(1, ["CLIENTE", "DATA", "PC", "VALOR", "VENCIMENTO", "STATUS", "OBS"]));
        dados.AppendChild(CriarLinha(2, [$"Registro Sintético Aba {indice + 1}", "2026-02-05", "1", "25,00", "2026-03-05", "BRANCO", "origem sintética"]));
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
