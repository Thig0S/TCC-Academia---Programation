using System.Globalization;
using System.Security.Cryptography;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VendasEmAberto.Infraestrutura.Importacao;

/// <summary>Lê decisões do XLSX revisável e confere a cobertura contra a cópia-fonte.</summary>
public static class ValidadorTrabalhoRevisaoPlanilha
{
    private static readonly IReadOnlyDictionary<string, string[]> Cabecalhos =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Controle"] = ["versaoTrabalho", "hashFonteSha256", "dataReferencia", "pacoteId"],
            ["Candidatos"] = ["candidatoId", "decisao", "motivoCodigo", "vendaOrigemId"],
            ["Linhas"] = ["abaOriginal", "linhaOriginal", "classificacao", "candidatoId", "motivoCodigo", "conteudoOriginalJson"],
            ["Vinculos"] = ["abaOriginal", "linhaOriginal", "tipoRegistro", "entidadeOrigemId", "papel", "abaCanonica", "linhaCanonica"]
        };

    public static ResultadoValidacaoTrabalhoPlanilha Validar(string diretorioTrabalhoAbsoluto)
    {
        if (string.IsNullOrWhiteSpace(diretorioTrabalhoAbsoluto) || !Path.IsPathFullyQualified(diretorioTrabalhoAbsoluto))
        {
            return Falha("caminho-invalido");
        }

        string diretorio;
        try
        {
            diretorio = Path.GetFullPath(diretorioTrabalhoAbsoluto);
        }
        catch (Exception excecao) when (excecao is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Falha("caminho-invalido");
        }

        var caminhoFonte = Path.Combine(diretorio, "fonte.xlsx");
        var caminhoTrabalho = Path.Combine(diretorio, "trabalho.xlsx");
        if (!File.Exists(caminhoFonte) || !File.Exists(caminhoTrabalho))
        {
            return Falha("pacote-trabalho-incompleto");
        }

        var leituraFonte = LeitorOriginalPlanilha.Ler(caminhoFonte);
        if (!leituraFonte.Sucesso)
        {
            return Falha(leituraFonte.Erros.Select(erro => erro.Codigo).Distinct(StringComparer.Ordinal).ToArray());
        }

        try
        {
            var hashFonte = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(caminhoFonte)));
            using var documento = SpreadsheetDocument.Open(caminhoTrabalho, isEditable: false);
            var workbookPart = documento.WorkbookPart;
            var sheets = workbookPart?.Workbook?.Sheets?.Elements<Sheet>().ToArray() ?? [];
            var nomes = sheets.Select(sheet => sheet.Name?.Value ?? string.Empty).ToArray();
            if (nomes.Length != 8 || nomes.Distinct(StringComparer.Ordinal).Count() != 8 ||
                !new[] { "Controle", "Candidatos", "Vendas", "Parcelas", "Recebimentos", "Alocacoes", "Linhas", "Vinculos" }
                    .SequenceEqual(nomes, StringComparer.Ordinal))
            {
                return Falha("abas-trabalho-incompativeis");
            }

            var sharedStrings = workbookPart?.SharedStringTablePart?.SharedStringTable?
                .Elements<SharedStringItem>().Select(item => item.InnerText).ToArray() ?? [];

            var tabelas = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string?>>>(StringComparer.Ordinal);
            foreach (var nome in new[] { "Controle", "Candidatos", "Linhas", "Vinculos" })
            {
                var sheet = sheets.Single(item => item.Name?.Value == nome);
                if (workbookPart!.GetPartById(sheet.Id!.Value!) is not WorksheetPart parte || parte.Worksheet is null)
                {
                    return Falha("aba-trabalho-invalida");
                }

                if (parte.Worksheet.Descendants<Cell>().Any(cell => cell.CellFormula is not null) ||
                    parte.Worksheet.Descendants<MergeCell>().Any())
                {
                    return Falha("conteudo-trabalho-nao-suportado");
                }

                var tabela = LerTabela(parte.Worksheet, Cabecalhos[nome], sharedStrings);
                if (tabela is null)
                {
                    return Falha("cabecalho-trabalho-incompativel");
                }

                tabelas.Add(nome, tabela);
            }

            var controle = tabelas["Controle"];
            if (controle.Count != 1)
            {
                return Falha("controle-trabalho-invalido");
            }

            var metadados = controle[0];
            if (metadados["versaoTrabalho"] != "trabalho-v1" ||
                !string.Equals(metadados["hashFonteSha256"], hashFonte, StringComparison.OrdinalIgnoreCase) ||
                !DateOnly.TryParseExact(metadados["dataReferencia"], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var referencia) ||
                string.IsNullOrWhiteSpace(metadados["pacoteId"]))
            {
                return Falha("identidade-fonte-ou-trabalho-divergente");
            }

            var candidatos = new List<CandidatoRevisaoPlanilhaV1>();
            foreach (var linha in tabelas["Candidatos"])
            {
                var id = linha["candidatoId"];
                var decisao = linha["decisao"];
                if (string.IsNullOrWhiteSpace(id) || decisao is not ("Revisar" or "Incluir" or "Excluir") ||
                    candidatos.Any(candidato => candidato.CandidatoId == id))
                {
                    return Falha("decisao-candidato-invalida");
                }

                candidatos.Add(new CandidatoRevisaoPlanilhaV1(id, decisao, linha["motivoCodigo"], linha["vendaOrigemId"]));
            }

            var candidatoPorId = candidatos.ToDictionary(candidato => candidato.CandidatoId, StringComparer.Ordinal);
            var linhas = new List<LinhaManifestoSelecaoPlanilhaV1>();
            var coordenadas = new HashSet<(string Aba, int Linha)>();
            foreach (var linha in tabelas["Linhas"])
            {
                if (string.IsNullOrWhiteSpace(linha["abaOriginal"]) ||
                    !int.TryParse(linha["linhaOriginal"], NumberStyles.None, CultureInfo.InvariantCulture, out var numeroLinha) || numeroLinha <= 0 ||
                    !coordenadas.Add((linha["abaOriginal"]!, numeroLinha)))
                {
                    return Falha("coordenada-trabalho-invalida-ou-duplicada");
                }

                var classificacao = linha["classificacao"];
                var candidatoId = linha["candidatoId"];
                var motivo = linha["motivoCodigo"];
                if (classificacao is not ("Revisar" or "Incluir" or "ExcluirPendente" or "DuplicataConferida" or "NaoFinanceira"))
                {
                    return Falha("classificacao-linha-invalida");
                }

                if (candidatoId is null || !candidatoPorId.TryGetValue(candidatoId, out var candidato))
                {
                    return Falha("candidato-referenciado-ausente");
                }

                if (candidato.Decisao == "Revisar" && classificacao != "Revisar" ||
                    candidato.Decisao == "Incluir" && classificacao != "Incluir" ||
                    candidato.Decisao == "Excluir" && classificacao is not ("ExcluirPendente" or "DuplicataConferida" or "NaoFinanceira"))
                {
                    return Falha("decisao-parcial-ou-classificacao-incompativel");
                }

                if (classificacao == "Incluir" && !string.IsNullOrWhiteSpace(motivo))
                {
                    return Falha("pendencia-em-candidato-incluido");
                }

                if (classificacao is "ExcluirPendente" or "NaoFinanceira" or "DuplicataConferida" && string.IsNullOrWhiteSpace(motivo))
                {
                    return Falha("justificativa-obrigatoria");
                }

                linhas.Add(new LinhaManifestoSelecaoPlanilhaV1(
                    linha["abaOriginal"]!, numeroLinha, classificacao, candidatoId, motivo));
            }

            var coordenadasEsperadas = leituraFonte.Abas
                .SelectMany(aba => aba.Linhas.Select(linha => (aba.Nome, linha.Numero)))
                .ToHashSet();
            if (!coordenadas.SetEquals(coordenadasEsperadas))
            {
                return Falha("cobertura-fonte-incompleta-ou-excedente");
            }

            var linhasFonte = leituraFonte.Abas
                .SelectMany(aba => aba.Linhas.Select(linha => new KeyValuePair<(string Aba, int Linha), LinhaOriginalPlanilha>(
                    (aba.Nome, linha.Numero), linha)))
                .ToDictionary(par => par.Key, par => par.Value);
            foreach (var linha in linhas.Where(linha => linha.Classificacao == "NaoFinanceira"))
            {
                var original = linhasFonte[(linha.AbaOriginal, linha.LinhaOriginal)];
                // Campos A:G são os campos tabulares documentados; conteúdo fora deles
                // pode ser classificado como auxiliar após decisão humana explícita.
                var possuiConteudoFinanceiro = original.Celulas.Any(celula =>
                    NumeroColuna(celula.Referencia) is >= 1 and <= 7);
                if (possuiConteudoFinanceiro)
                {
                    return Falha("classificacao-nao-financeira-invalida");
                }
            }

            foreach (var grupo in linhas.GroupBy(linha => linha.CandidatoId, StringComparer.Ordinal))
            {
                var candidato = candidatoPorId[grupo.Key!];
                var estados = grupo.Select(linha => linha.Classificacao).Distinct(StringComparer.Ordinal).ToArray();
                if (estados.Length != 1 || candidato.Decisao == "Incluir" && estados[0] != "Incluir")
                {
                    return Falha("contrato-parcial-ou-ambiguidade-de-fronteira");
                }
            }

            if (!linhas.Select(linha => linha.CandidatoId!).ToHashSet(StringComparer.Ordinal)
                    .SetEquals(candidatoPorId.Keys))
            {
                return Falha("candidato-sem-linhas-ou-linha-sem-candidato");
            }

            var vinculos = new List<VinculoOrigemPlanilhaV1>();
            var chavesVinculo = new HashSet<(string Aba, int Linha, string Tipo, string Entidade, string Papel)>();
            foreach (var vinculo in tabelas["Vinculos"])
            {
                if (!int.TryParse(vinculo["linhaOriginal"], NumberStyles.None, CultureInfo.InvariantCulture, out var numeroLinha) ||
                    !coordenadas.Contains((vinculo["abaOriginal"] ?? string.Empty, numeroLinha)) ||
                    vinculo["tipoRegistro"] is not ("Venda" or "Parcela" or "Recebimento") || string.IsNullOrWhiteSpace(vinculo["entidadeOrigemId"]) ||
                    vinculo["papel"] is not ("Canonica" or "Relacionada" or "Duplicata") ||
                    !chavesVinculo.Add((vinculo["abaOriginal"]!, numeroLinha, vinculo["tipoRegistro"]!, vinculo["entidadeOrigemId"]!, vinculo["papel"]!)))
                {
                    return Falha("vinculo-origem-invalido");
                }

                if (vinculo["papel"] == "Duplicata" &&
                    (string.IsNullOrWhiteSpace(vinculo["abaCanonica"]) ||
                     !int.TryParse(vinculo["linhaCanonica"], NumberStyles.None, CultureInfo.InvariantCulture, out var linhaCanonica) ||
                     !coordenadas.Contains((vinculo["abaCanonica"]!, linhaCanonica))))
                {
                    return Falha("duplicata-sem-canonica");
                }

                vinculos.Add(new VinculoOrigemPlanilhaV1(
                    vinculo["abaOriginal"]!, numeroLinha, vinculo["tipoRegistro"]!, vinculo["entidadeOrigemId"]!,
                    vinculo["papel"]!, vinculo["abaCanonica"],
                    int.TryParse(vinculo["linhaCanonica"], NumberStyles.None, CultureInfo.InvariantCulture, out var canonica) ? canonica : null));
            }

            foreach (var duplicata in vinculos.Where(vinculo => vinculo.Papel == "Duplicata"))
            {
                if (!vinculos.Any(canonica =>
                        canonica.Papel == "Canonica" &&
                        canonica.TipoRegistro == duplicata.TipoRegistro &&
                        canonica.EntidadeOrigemId == duplicata.EntidadeOrigemId &&
                        canonica.AbaOriginal == duplicata.AbaCanonica &&
                        canonica.LinhaOriginal == duplicata.LinhaCanonica))
                {
                    return Falha("duplicata-sem-canonica");
                }
            }

            foreach (var linhaIncluida in linhas.Where(linha => linha.Classificacao == "Incluir"))
            {
                if (!vinculos.Any(vinculo => vinculo.Papel == "Canonica" &&
                    vinculo.AbaOriginal == linhaIncluida.AbaOriginal && vinculo.LinhaOriginal == linhaIncluida.LinhaOriginal))
                {
                    return Falha("inclusao-sem-vinculo-canonico");
                }
            }

            var trabalho = new TrabalhoRevisaoPlanilhaV1(
                "trabalho-v1", hashFonte, referencia, metadados["pacoteId"]!,
                Array.AsReadOnly(candidatos.ToArray()), Array.AsReadOnly(linhas.ToArray()), Array.AsReadOnly(vinculos.ToArray()));
            return ResultadoValidacaoTrabalhoPlanilha.Sucesso(trabalho, linhas.Count(linha => linha.Classificacao == "Incluir"));
        }
        catch (Exception excecao) when (
            excecao is IOException or UnauthorizedAccessException or OpenXmlPackageException or
                InvalidDataException or ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            return Falha("arquivo-trabalho-invalido");
        }
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, string?>>? LerTabela(
        Worksheet worksheet,
        IReadOnlyList<string> cabecalhosEsperados,
        IReadOnlyList<string> sharedStrings)
    {
        var sheetData = worksheet.GetFirstChild<SheetData>();
        var rows = sheetData?.Elements<Row>().ToArray();
        if (rows is null || rows.Length == 0)
        {
            return null;
        }

        var cabecalhos = LerLinha(rows[0], cabecalhosEsperados.Count, sharedStrings);
        if (cabecalhos is null || cabecalhos.Length != cabecalhosEsperados.Count || !cabecalhos.SequenceEqual(cabecalhosEsperados, StringComparer.Ordinal))
        {
            return null;
        }

        var resultado = new List<IReadOnlyDictionary<string, string?>>();
        foreach (var row in rows.Skip(1))
        {
            var campos = LerLinha(row, cabecalhos.Length, sharedStrings);
            if (campos is null)
            {
                return null;
            }

            var dicionario = new Dictionary<string, string?>(StringComparer.Ordinal);
            for (var indice = 0; indice < cabecalhos.Length; indice++)
            {
                dicionario.Add(cabecalhos[indice], campos[indice]);
            }

            if (dicionario.Values.Any(valor => valor is not null))
            {
                resultado.Add(dicionario);
            }
        }

        return resultado.AsReadOnly();
    }

    private static string[]? LerLinha(Row row, int quantidadeColunas, IReadOnlyList<string> sharedStrings)
    {
        var valores = new string[quantidadeColunas];
        foreach (var cell in row.Elements<Cell>())
        {
            var indice = IndiceColuna(cell.CellReference?.Value);
            if (indice < 0 || indice >= quantidadeColunas || cell.CellFormula is not null ||
                cell.DataType is not null && cell.DataType != CellValues.InlineString &&
                cell.DataType != CellValues.String && cell.DataType != CellValues.SharedString)
            {
                return null;
            }

            if (cell.DataType?.Value == CellValues.SharedString)
            {
                if (!int.TryParse(cell.CellValue?.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var indiceCompartilhado) ||
                    indiceCompartilhado < 0 || indiceCompartilhado >= sharedStrings.Count)
                {
                    return null;
                }

                valores[indice] = sharedStrings[indiceCompartilhado];
            }
            else
            {
                valores[indice] = cell.DataType?.Value == CellValues.InlineString
                    ? cell.InlineString?.InnerText ?? string.Empty
                    : cell.CellValue?.Text ?? string.Empty;
            }
        }

        return valores;
    }

    private static int IndiceColuna(string? referencia)
    {
        if (string.IsNullOrWhiteSpace(referencia))
        {
            return int.MaxValue;
        }

        var indice = 0;
        foreach (var caractere in referencia.TakeWhile(char.IsAsciiLetter))
        {
            indice = (indice * 26) + char.ToUpperInvariant(caractere) - 'A' + 1;
        }

        return indice - 1;
    }

    private static int NumeroColuna(string? referencia) => IndiceColuna(referencia) + 1;

    private static ResultadoValidacaoTrabalhoPlanilha Falha(params string[] erros) =>
        ResultadoValidacaoTrabalhoPlanilha.Falha(Array.AsReadOnly(erros));
}

public sealed record ResultadoValidacaoTrabalhoPlanilha(
    bool Valido,
    TrabalhoRevisaoPlanilhaV1? Trabalho,
    int QuantidadeLinhasIncluidas,
    IReadOnlyList<string> Erros)
{
    internal static ResultadoValidacaoTrabalhoPlanilha Sucesso(TrabalhoRevisaoPlanilhaV1 trabalho, int incluidas) =>
        new(true, trabalho, incluidas, Array.Empty<string>());

    internal static ResultadoValidacaoTrabalhoPlanilha Falha(IReadOnlyList<string> erros) =>
        new(false, null, 0, erros);
}
