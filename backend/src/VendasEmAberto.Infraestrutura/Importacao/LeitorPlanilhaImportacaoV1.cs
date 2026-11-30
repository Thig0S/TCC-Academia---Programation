using System.Globalization;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VendasEmAberto.Infraestrutura.Importacao;

public static class LeitorPlanilhaImportacaoV1
{
    public static ResultadoLeituraPlanilhaImportacaoV1 Ler(string caminhoAbsoluto)
        => Ler(caminhoAbsoluto, LimitesLeituraPlanilhaImportacaoV1.Padrao);

    internal static ResultadoLeituraPlanilhaImportacaoV1 Ler(
        string caminhoAbsoluto,
        LimitesLeituraPlanilhaImportacaoV1 limites)
        => Ler(caminhoAbsoluto, limites, ContratoPlanilhaImportacaoV1.Abas, ContratoPlanilhaImportacaoV1.Versao);

    internal static ResultadoLeituraPlanilhaImportacaoV1 Ler(
        string caminhoAbsoluto,
        LimitesLeituraPlanilhaImportacaoV1 limites,
        IReadOnlyList<AbaPlanilhaImportacao> contrato,
        string versaoEsperada)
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

        var extensao = Path.GetExtension(caminho);
        if (string.Equals(extensao, ".xlsm", StringComparison.OrdinalIgnoreCase))
        {
            return Falha("macro-nao-suportada");
        }

        if (!string.Equals(extensao, ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return Falha("extensao-arquivo-incompativel");
        }

        if (!File.Exists(caminho))
        {
            return Falha("arquivo-ausente");
        }

        try
        {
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
                return ResultadoLeituraPlanilhaImportacaoV1.CriarFalha([erroPacote]);
            }

            arquivo.Position = 0;
            using var documento = SpreadsheetDocument.Open(arquivo, isEditable: false, new OpenSettings
            {
                AutoSave = false,
                MaxCharactersInPart = limites.BytesDescomprimidos
            });
            return Ler(documento, limites, contrato, versaoEsperada);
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

    private static ResultadoLeituraPlanilhaImportacaoV1 Ler(
        SpreadsheetDocument documento,
        LimitesLeituraPlanilhaImportacaoV1 limites,
        IReadOnlyList<AbaPlanilhaImportacao> contrato,
        string versaoEsperada)
    {
        var erros = new List<DiagnosticoPlanilhaImportacaoV1>();
        var workbookPart = documento.WorkbookPart;
        var workbook = workbookPart?.Workbook;
        var sheets = workbook?.Sheets?.Elements<Sheet>().ToArray() ?? [];
        if (workbookPart is null || workbook is null)
        {
            return Falha("workbook-ausente");
        }

        var nomes = sheets
            .Select(aba => aba.Name?.Value ?? string.Empty)
            .ToArray();

        foreach (var grupo in nomes.GroupBy(nome => nome, StringComparer.Ordinal).Where(grupo => grupo.Count() > 1))
        {
            erros.Add(new DiagnosticoPlanilhaImportacaoV1("aba-duplicada"));
        }

        foreach (var nome in nomes.Where(nome =>
                      !contrato.Any(aba => string.Equals(aba.Nome, nome, StringComparison.Ordinal))))
        {
            erros.Add(new DiagnosticoPlanilhaImportacaoV1("aba-desconhecida"));
        }

        foreach (var definicao in contrato)
        {
            if (!nomes.Contains(definicao.Nome, StringComparer.Ordinal))
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("aba-ausente", definicao.Nome));
            }
        }

        if (erros.Count > 0)
        {
            return ResultadoLeituraPlanilhaImportacaoV1.CriarFalha(erros.AsReadOnly());
        }

        ValidarConteudoPlanilhas(workbookPart, sheets, limites, erros);
        if (erros.Count > 0)
        {
            return ResultadoLeituraPlanilhaImportacaoV1.CriarFalha(erros.AsReadOnly());
        }

        var sharedStrings = workbookPart.SharedStringTablePart?
            .SharedStringTable?
            .Elements<SharedStringItem>()
            .Select(item => item.InnerText)
            .ToArray() ?? [];
        var abasLidas = new Dictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(StringComparer.Ordinal);

        foreach (var definicao in contrato)
        {
            var aba = sheets.Single(item => string.Equals(item.Name?.Value, definicao.Nome, StringComparison.Ordinal));
            var idParte = aba.Id?.Value;
            if (string.IsNullOrWhiteSpace(idParte))
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("relacionamento-aba-invalido", definicao.Nome));
                continue;
            }

            if (workbookPart.GetPartById(idParte) is not WorksheetPart worksheetPart || worksheetPart.Worksheet is null)
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("worksheet-ausente", definicao.Nome));
                continue;
            }

            var linhasPlanilha = worksheetPart.Worksheet.GetFirstChild<SheetData>()?.Elements<Row>().ToArray();
            if (linhasPlanilha is null)
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("dados-aba-ausentes", definicao.Nome));
                continue;
            }

            var linhasNumeradas = NumerarLinhas(linhasPlanilha, definicao.Nome, erros);
            var cabecalho = linhasNumeradas.SingleOrDefault(item => item.Numero == 1);
            if (cabecalho.Linha is null)
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("cabecalho-ausente", definicao.Nome, 1));
                continue;
            }

            ValidarCabecalho(
                cabecalho.Linha,
                definicao,
                definicao.Nome,
                sharedStrings,
                limites.CaracteresPorCelula,
                erros);
            var linhasDados = new List<LinhaPlanilhaImportacaoV1>();

            foreach (var (linha, numeroLinha) in linhasNumeradas.Where(item => item.Numero > 1))
            {
                if (!PossuiConteudo(linha))
                {
                    continue;
                }

                var celulas = MapearCelulas(linha, numeroLinha, definicao, erros);
                var campos = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var (coluna, indice) in definicao.Colunas.Select((coluna, indice) => (coluna, indice)))
                {
                    celulas.TryGetValue(indice, out var celula);
                    campos[coluna.Nome] = LerValorCelula(
                        celula,
                        coluna,
                        definicao.Nome,
                        numeroLinha,
                        sharedStrings,
                        limites.CaracteresPorCelula,
                        erros);
                }

                linhasDados.Add(new LinhaPlanilhaImportacaoV1(numeroLinha, campos));
            }

            if (string.Equals(definicao.Nome, "Lote", StringComparison.Ordinal))
            {
                ValidarVersao(linhasDados, definicao.Nome, versaoEsperada, erros);
            }

            abasLidas[definicao.Nome] = linhasDados.AsReadOnly();
        }

        return erros.Count > 0
            ? ResultadoLeituraPlanilhaImportacaoV1.CriarFalha(erros.AsReadOnly())
            : ResultadoLeituraPlanilhaImportacaoV1.CriarSucesso(abasLidas);
    }

    private static void ValidarConteudoPlanilhas(
        WorkbookPart workbookPart,
        IReadOnlyList<Sheet> abas,
        LimitesLeituraPlanilhaImportacaoV1 limites,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        if (workbookPart.Workbook?.DefinedNames?.Elements<DefinedName>().Any() == true)
        {
            erros.Add(new DiagnosticoPlanilhaImportacaoV1("formula-nao-suportada"));
        }

        long quantidadeLinhasDados = 0;
        foreach (var aba in abas)
        {
            var nome = aba.Name?.Value ?? string.Empty;
            var idParte = aba.Id?.Value;
            if (string.IsNullOrWhiteSpace(idParte) || workbookPart.GetPartById(idParte) is not WorksheetPart parte)
            {
                continue;
            }

            var worksheet = parte.Worksheet;
            if (worksheet is null)
            {
                continue;
            }

            if (worksheet.Descendants<Cell>().Any(celula => celula.CellFormula is not null))
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("formula-nao-suportada", nome));
            }

            if (worksheet.Descendants<MergeCell>().Any())
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("celula-mesclada-nao-suportada", nome));
            }

            var numeroLinhaAnterior = 0L;
            foreach (var linha in worksheet.GetFirstChild<SheetData>()?.Elements<Row>() ?? [])
            {
                var numeroLinha = linha.RowIndex?.Value ?? (uint)(numeroLinhaAnterior + 1);
                numeroLinhaAnterior = numeroLinha;
                if (numeroLinha > 1 && PossuiConteudo(linha))
                {
                    quantidadeLinhasDados++;
                    if (quantidadeLinhasDados > limites.LinhasDeDados)
                    {
                        erros.Add(new DiagnosticoPlanilhaImportacaoV1("limite-linhas-excedido", nome));
                        return;
                    }
                }
            }
        }
    }

    private static IReadOnlyList<(Row Linha, int Numero)> NumerarLinhas(
        IReadOnlyList<Row> linhas,
        string nomeAba,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        var resultado = new List<(Row Linha, int Numero)>();
        var numeroAnterior = 0;

        foreach (var linha in linhas)
        {
            var indiceExplicito = linha.RowIndex?.Value;
            if (indiceExplicito.HasValue && indiceExplicito.Value > int.MaxValue)
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("numero-linha-invalido", nomeAba));
                continue;
            }

            var numero = indiceExplicito is null ? numeroAnterior + 1 : (int)indiceExplicito.Value;
            if (numero <= numeroAnterior || numero < 1)
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("numero-linha-invalido", nomeAba));
                continue;
            }

            resultado.Add((linha, numero));
            numeroAnterior = numero;
        }

        return resultado;
    }

    private static void ValidarCabecalho(
        Row linha,
        AbaPlanilhaImportacao definicao,
        string nomeAba,
        IReadOnlyList<string> sharedStrings,
        int limiteCaracteres,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        var celulas = MapearCelulas(linha, 1, definicao, erros);
        for (var indice = 0; indice < definicao.Colunas.Count; indice++)
        {
            var nomeEsperado = definicao.Colunas[indice].Nome;
            if (!celulas.TryGetValue(indice, out var celula))
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("cabecalho-incompativel", nomeAba, 1, nomeEsperado));
                continue;
            }

            var valor = LerTexto(celula, sharedStrings, out var tipoTexto, out var codigoErro);
            if (valor?.Length > limiteCaracteres)
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("limite-caracteres-celula-excedido", nomeAba, 1, nomeEsperado));
                continue;
            }

            if (codigoErro || !tipoTexto || !string.Equals(valor, nomeEsperado, StringComparison.Ordinal))
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("cabecalho-incompativel", nomeAba, 1, nomeEsperado));
            }
        }
    }

    private static Dictionary<int, Cell> MapearCelulas(
        Row linha,
        int numeroLinha,
        AbaPlanilhaImportacao definicao,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        var celulas = new Dictionary<int, Cell>();
        var indiceInferido = -1;

        foreach (var celula in linha.Elements<Cell>())
        {
            int indiceColuna;
            if (celula.CellReference?.Value is { } referencia)
            {
                if (!TentarLerReferencia(referencia, numeroLinha, out indiceColuna))
                {
                    erros.Add(new DiagnosticoPlanilhaImportacaoV1("referencia-celula-invalida", definicao.Nome, numeroLinha));
                    continue;
                }
            }
            else
            {
                indiceColuna = indiceInferido + 1;
            }

            indiceInferido = indiceColuna;
            if (!celulas.TryAdd(indiceColuna, celula))
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("celula-duplicada", definicao.Nome, numeroLinha));
                continue;
            }

            if (indiceColuna >= definicao.Colunas.Count && PossuiValor(celula))
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("coluna-extra", definicao.Nome, numeroLinha));
            }
        }

        return celulas;
    }

    private static bool TentarLerReferencia(string referencia, int numeroLinha, out int indiceColuna)
    {
        indiceColuna = -1;
        var indice = 0;
        var numeroColuna = 0;
        while (indice < referencia.Length && char.IsAsciiLetter(referencia[indice]))
        {
            var letra = char.ToUpperInvariant(referencia[indice]);
            var valorLetra = letra - 'A' + 1;
            if (numeroColuna > (16384 - valorLetra) / 26)
            {
                return false;
            }

            numeroColuna = (numeroColuna * 26) + valorLetra;
            indice++;
        }

        if (indice == 0 || indice == referencia.Length || numeroColuna < 1 ||
            !int.TryParse(referencia.AsSpan(indice), NumberStyles.None, CultureInfo.InvariantCulture, out var linhaReferencia) ||
            linhaReferencia != numeroLinha)
        {
            return false;
        }

        indiceColuna = numeroColuna - 1;
        return true;
    }

    private static object? LerValorCelula(
        Cell? celula,
        ColunaPlanilhaImportacao coluna,
        string nomeAba,
        int numeroLinha,
        IReadOnlyList<string> sharedStrings,
        int limiteCaracteres,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        if (celula is null)
        {
            if (coluna.Obrigatoria)
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("campo-obrigatorio-vazio", nomeAba, numeroLinha, coluna.Nome));
            }

            return null;
        }

        if (celula.CellFormula is not null)
        {
            erros.Add(new DiagnosticoPlanilhaImportacaoV1("formula-nao-suportada", nomeAba, numeroLinha, coluna.Nome));
            return null;
        }

        var tipoCelula = celula.DataType?.Value;
        string? valor;
        if (tipoCelula == CellValues.SharedString)
        {
            valor = LerTextoCompartilhado(celula, sharedStrings, out var erroCompartilhado);
            if (erroCompartilhado)
            {
                RegistrarErroCompartilhado(nomeAba, numeroLinha, coluna.Nome, erros);
                return null;
            }
        }
        else if (tipoCelula == CellValues.InlineString)
        {
            valor = celula.InlineString?.InnerText;
        }
        else if (tipoCelula == CellValues.String || tipoCelula == CellValues.Number || tipoCelula is null)
        {
            valor = celula.CellValue?.Text;
        }
        else
        {
            RegistrarTipoIncompativel(nomeAba, numeroLinha, coluna.Nome, erros);
            return null;
        }

        if (valor?.Length > limiteCaracteres)
        {
            erros.Add(new DiagnosticoPlanilhaImportacaoV1("limite-caracteres-celula-excedido", nomeAba, numeroLinha, coluna.Nome));
            return null;
        }

        if (string.IsNullOrWhiteSpace(valor))
        {
            if (coluna.Obrigatoria)
            {
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("campo-obrigatorio-vazio", nomeAba, numeroLinha, coluna.Nome));
            }

            return null;
        }

        var tipoTexto = tipoCelula == CellValues.SharedString ||
            tipoCelula == CellValues.InlineString ||
            tipoCelula == CellValues.String;
        var tipoNumero = tipoCelula is null || tipoCelula == CellValues.Number;

        switch (coluna.TipoValor)
        {
            case TipoValorPlanilhaImportacaoV1.Texto when tipoTexto:
                return valor;

            case TipoValorPlanilhaImportacaoV1.Inteiro when tipoNumero:
                if (long.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var inteiro) &&
                    inteiro >= coluna.ValorMinimo)
                {
                    return inteiro;
                }

                erros.Add(new DiagnosticoPlanilhaImportacaoV1("inteiro-invalido", nomeAba, numeroLinha, coluna.Nome));
                return null;

            case TipoValorPlanilhaImportacaoV1.DataIso when tipoTexto:
                if (DateOnly.TryParseExact(
                        valor,
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var data))
                {
                    return data;
                }

                erros.Add(new DiagnosticoPlanilhaImportacaoV1("data-iso-invalida", nomeAba, numeroLinha, coluna.Nome));
                return null;

            case TipoValorPlanilhaImportacaoV1.Booleano when tipoTexto:
                if (string.Equals(valor, "true", StringComparison.Ordinal))
                {
                    return true;
                }

                if (string.Equals(valor, "false", StringComparison.Ordinal))
                {
                    return false;
                }

                erros.Add(new DiagnosticoPlanilhaImportacaoV1("booleano-invalido", nomeAba, numeroLinha, coluna.Nome));
                return null;

            default:
                erros.Add(new DiagnosticoPlanilhaImportacaoV1("tipo-celula-incompativel", nomeAba, numeroLinha, coluna.Nome));
                return null;
        }
    }

    private static string? LerTextoCompartilhado(
        Cell celula,
        IReadOnlyList<string> sharedStrings,
        out bool erro)
    {
        erro = false;
        var indiceTexto = celula.CellValue?.Text;
        if (!int.TryParse(indiceTexto, NumberStyles.None, CultureInfo.InvariantCulture, out var indice) ||
            indice < 0 || indice >= sharedStrings.Count)
        {
            erro = true;
            return null;
        }

        return sharedStrings[indice];
    }

    private static string? LerTexto(
        Cell celula,
        IReadOnlyList<string> sharedStrings,
        out bool tipoTexto,
        out bool codigoErro)
    {
        var tipoCelula = celula.DataType?.Value;
        tipoTexto = tipoCelula == CellValues.SharedString ||
            tipoCelula == CellValues.InlineString ||
            tipoCelula == CellValues.String;
        codigoErro = false;
        if (tipoCelula == CellValues.SharedString)
        {
            return LerTextoCompartilhado(celula, sharedStrings, out codigoErro);
        }

        if (tipoCelula == CellValues.InlineString)
        {
            return celula.InlineString?.InnerText;
        }

        return tipoCelula == CellValues.String ? celula.CellValue?.Text : null;
    }

    private static void RegistrarErroCompartilhado(
        string nomeAba,
        int numeroLinha,
        string coluna,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        erros.Add(new DiagnosticoPlanilhaImportacaoV1("texto-compartilhado-invalido", nomeAba, numeroLinha, coluna));
    }

    private static void RegistrarTipoIncompativel(
        string nomeAba,
        int numeroLinha,
        string coluna,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        erros.Add(new DiagnosticoPlanilhaImportacaoV1("tipo-celula-incompativel", nomeAba, numeroLinha, coluna));
    }

    private static bool PossuiConteudo(Row linha) => linha.Elements<Cell>().Any(PossuiValor);

    private static bool PossuiValor(Cell celula) =>
        celula.CellFormula is not null ||
        !string.IsNullOrEmpty(celula.CellValue?.Text) ||
        !string.IsNullOrEmpty(celula.InlineString?.InnerText);

    private static void ValidarVersao(
        IReadOnlyList<LinhaPlanilhaImportacaoV1> linhas,
        string nomeAba,
        string versaoEsperada,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        if (linhas.Count == 0)
        {
            erros.Add(new DiagnosticoPlanilhaImportacaoV1("versao-ausente", nomeAba, 2, "versaoFormato"));
            return;
        }

        foreach (var linha in linhas)
        {
            if (linha.Campos.TryGetValue("versaoFormato", out var valor) &&
                string.Equals(valor as string, versaoEsperada, StringComparison.Ordinal))
            {
                continue;
            }

            erros.Add(new DiagnosticoPlanilhaImportacaoV1("versao-incompativel", nomeAba, linha.NumeroLinha, "versaoFormato"));
        }
    }

    private static ResultadoLeituraPlanilhaImportacaoV1 Falha(
        string codigo,
        string? aba = null,
        int? linha = null,
        string? coluna = null) =>
        ResultadoLeituraPlanilhaImportacaoV1.CriarFalha(
            [new DiagnosticoPlanilhaImportacaoV1(codigo, aba, linha, coluna)]);
}
