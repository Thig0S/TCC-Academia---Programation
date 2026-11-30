using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VendasEmAberto.Infraestrutura.Importacao;

public static class GeradorModeloPlanilhaImportacao
{
    public static void Gerar(string caminhoAbsoluto)
        => Gerar(caminhoAbsoluto, ContratoPlanilhaImportacaoV1.Abas);

    public static void GerarV2(string caminhoAbsoluto)
        => Gerar(caminhoAbsoluto, ContratoPlanilhaImportacaoV2.Abas);

    private static void Gerar(string caminhoAbsoluto, IReadOnlyList<AbaPlanilhaImportacao> contrato)
    {
        if (string.IsNullOrWhiteSpace(caminhoAbsoluto) || !Path.IsPathFullyQualified(caminhoAbsoluto))
        {
            throw new ArgumentException("O destino do modelo deve ser um caminho absoluto.", nameof(caminhoAbsoluto));
        }

        var destino = Path.GetFullPath(caminhoAbsoluto);
        if (!string.Equals(Path.GetExtension(destino), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("O destino do modelo deve usar a extensao .xlsx.", nameof(caminhoAbsoluto));
        }

        var diretorio = Path.GetDirectoryName(destino);
        if (string.IsNullOrEmpty(diretorio) || !Directory.Exists(diretorio))
        {
            throw new DirectoryNotFoundException("O diretorio de destino deve existir.");
        }

        if (File.Exists(destino) || Directory.Exists(destino))
        {
            throw new IOException("O destino do modelo ja existe.");
        }

        var temporario = Path.Combine(
            diretorio,
            $".{Path.GetFileName(destino)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (File.Create(temporario))
            {
            }

            CriarPlanilha(temporario, contrato);
            File.Move(temporario, destino);
        }
        finally
        {
            if (File.Exists(temporario))
            {
                File.Delete(temporario);
            }
        }
    }

    private static void CriarPlanilha(string caminho, IReadOnlyList<AbaPlanilhaImportacao> contrato)
    {
        using var documento = SpreadsheetDocument.Create(caminho, SpreadsheetDocumentType.Workbook);
        var partePasta = documento.AddWorkbookPart();
        partePasta.Workbook = new Workbook();
        var abas = partePasta.Workbook.AppendChild(new Sheets());

        uint idAba = 1;
        foreach (var definicao in contrato)
        {
            var parteAba = partePasta.AddNewPart<WorksheetPart>();
            var linhaCabecalho = new Row { RowIndex = 1U };

            for (var indiceColuna = 0; indiceColuna < definicao.Colunas.Count; indiceColuna++)
            {
                var coluna = definicao.Colunas[indiceColuna];
                linhaCabecalho.AppendChild(new Cell
                {
                    CellReference = $"{NomeColuna(indiceColuna)}1",
                    DataType = CellValues.InlineString,
                    InlineString = new InlineString(new Text(coluna.Nome))
                });
            }

            parteAba.Worksheet = new Worksheet(new SheetData(linhaCabecalho));
            abas.AppendChild(new Sheet
            {
                Name = definicao.Nome,
                SheetId = idAba,
                Id = partePasta.GetIdOfPart(parteAba)
            });
            idAba++;
        }

        partePasta.Workbook.Save();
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
}
