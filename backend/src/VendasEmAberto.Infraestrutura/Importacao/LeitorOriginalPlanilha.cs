using System.Globalization;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VendasEmAberto.Infraestrutura.Importacao;

/// <summary>
/// Inventaria a estrutura do XLSX original sem interpretar valores financeiros.
/// Os valores retornados podem conter dados pessoais e devem permanecer locais.
/// </summary>
public static class LeitorOriginalPlanilha
{
    private static readonly IReadOnlyList<string> NomesAbasFonte = Array.AsReadOnly(
    [
        "CONTROLE POR FORA",
        "PREJUIZOS PARA LANÇAR 2026",
        "PREJUÍZOS JÁ LANÇADOS",
        "JÁ ENCERRADOS"
    ]);

    public static ResultadoLeituraOriginalPlanilha Ler(
        string caminhoAbsoluto,
        CancellationToken cancellationToken = default) =>
        Ler(caminhoAbsoluto, LimitesLeituraPlanilhaImportacaoV1.Padrao, cancellationToken);

    internal static ResultadoLeituraOriginalPlanilha Ler(
        string caminhoAbsoluto,
        LimitesLeituraPlanilhaImportacaoV1 limites,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(caminhoAbsoluto) || !Path.IsPathFullyQualified(caminhoAbsoluto))
        {
            return Falha("caminho-invalido");
        }

        string caminho;
        try
        {
            caminho = Path.GetFullPath(caminhoAbsoluto);
        }
        catch (Exception excecao) when (excecao is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Falha("caminho-invalido");
        }

        if (string.Equals(Path.GetExtension(caminho), ".xlsm", StringComparison.OrdinalIgnoreCase))
        {
            return Falha("macro-nao-suportada");
        }

        if (!string.Equals(Path.GetExtension(caminho), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return Falha("extensao-arquivo-incompativel");
        }

        if (!File.Exists(caminho))
        {
            return Falha("arquivo-ausente");
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var arquivo = new FileStream(
                caminho,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81920,
                FileOptions.SequentialScan);
            var erroPacote = ValidadorPacoteXlsxImportacaoV1.Validar(arquivo, limites);
            if (erroPacote is not null)
            {
                return ResultadoLeituraOriginalPlanilha.CriarFalha(
                    [new DiagnosticoOriginalPlanilha(erroPacote.Codigo)]);
            }

            arquivo.Position = 0;
            using var documento = SpreadsheetDocument.Open(arquivo, isEditable: false, new OpenSettings
            {
                AutoSave = false,
                MaxCharactersInPart = limites.BytesDescomprimidos
            });
            return Ler(documento, limites, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return Falha("operacao-cancelada");
        }
        catch (Exception excecao) when (
            excecao is OpenXmlPackageException or XmlException or InvalidDataException or
                ArgumentException or InvalidOperationException or KeyNotFoundException or NotSupportedException)
        {
            return Falha("arquivo-xlsx-invalido");
        }
        catch (IOException)
        {
            return Falha("arquivo-indisponivel");
        }
        catch (UnauthorizedAccessException)
        {
            return Falha("arquivo-indisponivel");
        }
    }

    private static ResultadoLeituraOriginalPlanilha Ler(
        SpreadsheetDocument documento,
        LimitesLeituraPlanilhaImportacaoV1 limites,
        CancellationToken cancellationToken)
    {
        var erros = new List<DiagnosticoOriginalPlanilha>();
        var workbookPart = documento.WorkbookPart;
        var workbook = workbookPart?.Workbook;
        var sheets = workbook?.Sheets?.Elements<Sheet>().ToArray() ?? [];
        if (workbookPart is null || workbook is null)
        {
            return Falha("workbook-ausente");
        }

        var nomes = sheets.Select(sheet => sheet.Name?.Value ?? string.Empty).ToArray();
        foreach (var grupo in nomes.GroupBy(nome => nome, StringComparer.Ordinal).Where(grupo => grupo.Count() > 1))
        {
            erros.Add(new DiagnosticoOriginalPlanilha("aba-duplicada", grupo.Key));
        }

        foreach (var nome in nomes.Where(nome => !NomesAbasFonte.Contains(nome, StringComparer.Ordinal)))
        {
            erros.Add(new DiagnosticoOriginalPlanilha("aba-desconhecida", nome));
        }

        foreach (var nome in NomesAbasFonte.Where(nome => !nomes.Contains(nome, StringComparer.Ordinal)))
        {
            erros.Add(new DiagnosticoOriginalPlanilha("aba-ausente", nome));
        }

        if (erros.Count > 0)
        {
            return ResultadoLeituraOriginalPlanilha.CriarFalha(erros.AsReadOnly());
        }

        if (workbook.DefinedNames?.Elements<DefinedName>().Any() == true)
        {
            erros.Add(new DiagnosticoOriginalPlanilha("formula-nao-suportada"));
        }

        var sharedStrings = workbookPart.SharedStringTablePart?.SharedStringTable?
            .Elements<SharedStringItem>().Select(item => item.InnerText).ToArray() ?? [];
        var abas = new List<AbaOriginalPlanilha>();
        var totalLinhasConteudo = 0;

        foreach (var nome in NomesAbasFonte)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sheet = sheets.Single(item => string.Equals(item.Name?.Value, nome, StringComparison.Ordinal));
            var relationshipId = sheet.Id?.Value;
            if (string.IsNullOrWhiteSpace(relationshipId) ||
                workbookPart.GetPartById(relationshipId) is not WorksheetPart worksheetPart ||
                worksheetPart.Worksheet is null)
            {
                erros.Add(new DiagnosticoOriginalPlanilha("worksheet-ausente", nome));
                continue;
            }

            var worksheet = worksheetPart.Worksheet;
            if (worksheet.Descendants<Cell>().Any(cell => cell.CellFormula is not null))
            {
                erros.Add(new DiagnosticoOriginalPlanilha("formula-nao-suportada", nome));
                continue;
            }

            var linhas = new List<LinhaOriginalPlanilha>();
            var merges = worksheet.Descendants<MergeCell>()
                .Select(merge => merge.Reference?.Value)
                .Where(reference => !string.IsNullOrWhiteSpace(reference))
                .Select(reference => reference!)
                .ToArray();
            var sheetData = worksheet.GetFirstChild<SheetData>();
            if (sheetData is null)
            {
                erros.Add(new DiagnosticoOriginalPlanilha("dados-aba-ausentes", nome));
                continue;
            }

            var indiceAnterior = 0;
            foreach (var row in sheetData.Elements<Row>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var numeroLinhaLongo = row.RowIndex?.Value ?? (uint)(indiceAnterior + 1);
                if (numeroLinhaLongo > int.MaxValue || numeroLinhaLongo <= indiceAnterior)
                {
                    erros.Add(new DiagnosticoOriginalPlanilha("numero-linha-invalido", nome));
                    continue;
                }

                var numeroLinha = (int)numeroLinhaLongo;
                indiceAnterior = numeroLinha;
                var celulas = new List<CelulaOriginalPlanilha>();
                foreach (var cell in row.Elements<Cell>())
                {
                    var valor = LerTextoBruto(cell, sharedStrings, out var erroTextoCompartilhado);
                    if (erroTextoCompartilhado)
                    {
                        erros.Add(new DiagnosticoOriginalPlanilha("texto-compartilhado-invalido", nome, numeroLinha));
                        continue;
                    }

                    if (valor?.Length > limites.CaracteresPorCelula)
                    {
                        erros.Add(new DiagnosticoOriginalPlanilha("limite-caracteres-celula-excedido", nome, numeroLinha));
                        continue;
                    }

                    if (cell.CellFormula is not null)
                    {
                        erros.Add(new DiagnosticoOriginalPlanilha("formula-nao-suportada", nome, numeroLinha));
                        continue;
                    }

                    if (string.IsNullOrEmpty(valor))
                    {
                        continue;
                    }

                    celulas.Add(new CelulaOriginalPlanilha(
                        cell.CellReference?.Value,
                        cell.DataType is { } tipoCelula ? tipoCelula.Value.ToString() : null,
                        valor,
                        cell.StyleIndex?.Value));
                }

                if (celulas.Count == 0)
                {
                    continue;
                }

                totalLinhasConteudo++;
                if (totalLinhasConteudo > limites.LinhasDeDados)
                {
                    erros.Add(new DiagnosticoOriginalPlanilha("limite-linhas-excedido", nome));
                    return ResultadoLeituraOriginalPlanilha.CriarFalha(erros.AsReadOnly());
                }

                linhas.Add(new LinhaOriginalPlanilha(numeroLinha, celulas.AsReadOnly()));
            }

            abas.Add(new AbaOriginalPlanilha(
                nome,
                linhas.AsReadOnly(),
                Array.AsReadOnly(merges),
                worksheet.Elements<ConditionalFormatting>().Any()));
        }

        if (erros.Count > 0)
        {
            return ResultadoLeituraOriginalPlanilha.CriarFalha(erros.AsReadOnly());
        }

        var usaData1904 = workbook.WorkbookProperties?.Date1904?.Value ?? false;
        return ResultadoLeituraOriginalPlanilha.CriarSucesso(abas.AsReadOnly(), totalLinhasConteudo, usaData1904);
    }

    private static string? LerTextoBruto(Cell celula, IReadOnlyList<string> sharedStrings, out bool erro)
    {
        erro = false;
        var tipo = celula.DataType?.Value;
        if (tipo == CellValues.InlineString)
        {
            return celula.InlineString?.InnerText;
        }

        var valor = celula.CellValue?.Text;
        if (tipo != CellValues.SharedString)
        {
            return valor;
        }

        if (!int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var indice) ||
            indice < 0 || indice >= sharedStrings.Count)
        {
            erro = true;
            return null;
        }

        return sharedStrings[indice];
    }

    private static ResultadoLeituraOriginalPlanilha Falha(string codigo) =>
        ResultadoLeituraOriginalPlanilha.CriarFalha([new DiagnosticoOriginalPlanilha(codigo)]);
}

public sealed class ResultadoLeituraOriginalPlanilha
{
    private ResultadoLeituraOriginalPlanilha(
        IReadOnlyList<AbaOriginalPlanilha> abas,
        IReadOnlyList<DiagnosticoOriginalPlanilha> erros,
        int totalLinhasConteudo,
        bool usaData1904)
    {
        Abas = abas;
        Erros = erros;
        TotalLinhasConteudo = totalLinhasConteudo;
        UsaData1904 = usaData1904;
    }

    public IReadOnlyList<AbaOriginalPlanilha> Abas { get; }

    public IReadOnlyList<DiagnosticoOriginalPlanilha> Erros { get; }

    public int TotalLinhasConteudo { get; }

    public bool UsaData1904 { get; }

    public bool Sucesso => Erros.Count == 0 && Abas.Count == 4;

    internal static ResultadoLeituraOriginalPlanilha CriarSucesso(
        IReadOnlyList<AbaOriginalPlanilha> abas,
        int totalLinhasConteudo,
        bool usaData1904) =>
        new(abas, Array.Empty<DiagnosticoOriginalPlanilha>(), totalLinhasConteudo, usaData1904);

    internal static ResultadoLeituraOriginalPlanilha CriarFalha(
        IReadOnlyList<DiagnosticoOriginalPlanilha> erros) =>
        new(Array.Empty<AbaOriginalPlanilha>(), erros, 0, false);
}

public sealed record AbaOriginalPlanilha(
    string Nome,
    IReadOnlyList<LinhaOriginalPlanilha> Linhas,
    IReadOnlyList<string> Mesclagens,
    bool PossuiFormatacaoCondicional);

public sealed record LinhaOriginalPlanilha(int Numero, IReadOnlyList<CelulaOriginalPlanilha> Celulas);

public sealed record CelulaOriginalPlanilha(
    string? Referencia,
    string? TipoOpenXml,
    string ValorBruto,
    uint? IndiceEstilo);

public sealed record DiagnosticoOriginalPlanilha(
    string Codigo,
    string? Aba = null,
    int? Linha = null);
