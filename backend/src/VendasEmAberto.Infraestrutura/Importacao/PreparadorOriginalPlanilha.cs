using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VendasEmAberto.Infraestrutura.Importacao;

/// <summary>Cria um pacote privado inicial. Não aprova seleção, gera lote nem abre SQLite.</summary>
public static class PreparadorOriginalPlanilha
{
    private static readonly JsonSerializerOptions OpcoesJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static ResultadoPreparacaoOriginalPlanilha Preparar(
        string origemAbsoluta,
        string destinoAbsoluto,
        DateOnly dataReferencia,
        CancellationToken cancellationToken = default)
    {
        if (!CaminhoAbsolutoValido(origemAbsoluta) || !CaminhoAbsolutoValido(destinoAbsoluto))
        {
            return ResultadoPreparacaoOriginalPlanilha.Falha("caminho-invalido");
        }

        string origem;
        string destino;
        try
        {
            origem = Path.GetFullPath(origemAbsoluta);
            destino = Path.GetFullPath(destinoAbsoluto);
        }
        catch (Exception excecao) when (excecao is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return ResultadoPreparacaoOriginalPlanilha.Falha("caminho-invalido");
        }

        if (!File.Exists(origem) || !string.Equals(Path.GetExtension(origem), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return ResultadoPreparacaoOriginalPlanilha.Falha("fonte-indisponivel");
        }

        var diretorioDestino = Path.GetDirectoryName(destino);
        if (string.IsNullOrEmpty(diretorioDestino) || !Directory.Exists(diretorioDestino))
        {
            return ResultadoPreparacaoOriginalPlanilha.Falha("diretorio-destino-indisponivel");
        }

        if (CaminhosIguais(origem, destino) || Directory.Exists(destino) || File.Exists(destino))
        {
            return ResultadoPreparacaoOriginalPlanilha.Falha("destino-existente-ou-invalido");
        }

        var temporario = Path.Combine(
            diretorioDestino,
            $".{Path.GetFileName(destino)}.{Guid.NewGuid():N}.tmp");

        try
        {
            Directory.CreateDirectory(temporario);
            cancellationToken.ThrowIfCancellationRequested();
            var caminhoFonte = Path.Combine(temporario, "fonte.xlsx");
            string hashFonte;
            using (var entrada = new FileStream(origem, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.SequentialScan))
            using (var saida = new FileStream(caminhoFonte, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.SequentialScan))
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[81920];
                int lidos;
                while ((lidos = entrada.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    saida.Write(buffer, 0, lidos);
                    hash.AppendData(buffer, 0, lidos);
                }

                saida.Flush(flushToDisk: true);
                hashFonte = Convert.ToHexStringLower(hash.GetHashAndReset());
            }

            var leitura = LeitorOriginalPlanilha.Ler(caminhoFonte, cancellationToken);
            if (!leitura.Sucesso)
            {
                return ResultadoPreparacaoOriginalPlanilha.Falha(
                    leitura.Erros.Select(erro => erro.Codigo).Distinct(StringComparer.Ordinal).ToArray());
            }

            var pacoteId = CriarIdentificador("pacote", hashFonte, dataReferencia.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            var (trabalho, linhasComConteudo) = CriarTrabalho(leitura, hashFonte, dataReferencia, pacoteId);
            var caminhoTrabalho = Path.Combine(temporario, "trabalho.xlsx");
            GerarPlanilhaTrabalho(caminhoTrabalho, trabalho, linhasComConteudo);
            var caminhoManifesto = Path.Combine(temporario, "manifesto.json");
            File.WriteAllText(caminhoManifesto, JsonSerializer.Serialize(trabalho, OpcoesJson));

            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(temporario, destino);
            return ResultadoPreparacaoOriginalPlanilha.Sucesso(hashFonte, trabalho.Linhas.Count, trabalho.Candidatos.Count);
        }
        catch (OperationCanceledException)
        {
            return ResultadoPreparacaoOriginalPlanilha.Falha("operacao-cancelada");
        }
        catch (IOException)
        {
            return ResultadoPreparacaoOriginalPlanilha.Falha("armazenamento-indisponivel-ou-colisao");
        }
        catch (UnauthorizedAccessException)
        {
            return ResultadoPreparacaoOriginalPlanilha.Falha("armazenamento-indisponivel");
        }
        catch (Exception excecao) when (excecao is ArgumentException or InvalidOperationException or OpenXmlPackageException)
        {
            return ResultadoPreparacaoOriginalPlanilha.Falha("falha-preparacao-local");
        }
        finally
        {
            if (Directory.Exists(temporario))
            {
                Directory.Delete(temporario, recursive: true);
            }
        }
    }

    private static (TrabalhoRevisaoPlanilhaV1 Trabalho, IReadOnlyList<LinhaRevisaoExportacao> Linhas) CriarTrabalho(
        ResultadoLeituraOriginalPlanilha leitura,
        string hashFonte,
        DateOnly dataReferencia,
        string pacoteId)
    {
        var candidatos = new List<CandidatoRevisaoPlanilhaV1>();
        var linhasManifesto = new List<LinhaManifestoSelecaoPlanilhaV1>();
        var linhasExportacao = new List<LinhaRevisaoExportacao>();

        foreach (var aba in leitura.Abas)
        {
            foreach (var linha in aba.Linhas)
            {
                var candidatoId = CriarIdentificador("cand", hashFonte, aba.Nome, linha.Numero.ToString(System.Globalization.CultureInfo.InvariantCulture));
                candidatos.Add(new CandidatoRevisaoPlanilhaV1(candidatoId, "Revisar", null, null));
                linhasManifesto.Add(new LinhaManifestoSelecaoPlanilhaV1(
                    aba.Nome, linha.Numero, "Revisar", candidatoId, null));
                var conteudo = JsonSerializer.Serialize(linha.Celulas.Select(celula => new
                {
                    celula.Referencia,
                    celula.TipoOpenXml,
                    celula.ValorBruto,
                    celula.IndiceEstilo
                }), OpcoesJson);
                linhasExportacao.Add(new LinhaRevisaoExportacao(aba.Nome, linha.Numero, candidatoId, conteudo));
            }
        }

        var trabalho = new TrabalhoRevisaoPlanilhaV1(
            "trabalho-v1",
            hashFonte,
            dataReferencia,
            pacoteId,
            Array.AsReadOnly(candidatos.ToArray()),
            Array.AsReadOnly(linhasManifesto.ToArray()),
            Array.Empty<VinculoOrigemPlanilhaV1>());
        return (trabalho, Array.AsReadOnly(linhasExportacao.ToArray()));
    }

    private static void GerarPlanilhaTrabalho(
        string caminho,
        TrabalhoRevisaoPlanilhaV1 trabalho,
        IReadOnlyList<LinhaRevisaoExportacao> linhas)
    {
        using var documento = SpreadsheetDocument.Create(caminho, SpreadsheetDocumentType.Workbook);
        var workbookPart = documento.AddWorkbookPart();
        workbookPart.Workbook = new Workbook();
        var sheets = workbookPart.Workbook.AppendChild(new Sheets());

        AdicionarAba(workbookPart, sheets, 1, "Controle",
            ["versaoTrabalho", "hashFonteSha256", "dataReferencia", "pacoteId"],
            [[trabalho.VersaoTrabalho, trabalho.HashFonteSha256, trabalho.DataReferencia.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), trabalho.PacoteId]]);
        AdicionarAba(workbookPart, sheets, 2, "Candidatos",
            ["candidatoId", "decisao", "motivoCodigo", "vendaOrigemId"],
            trabalho.Candidatos.Select(candidato => new string?[]
            {
                candidato.CandidatoId, candidato.Decisao, candidato.MotivoCodigo, candidato.VendaOrigemId
            }).ToArray());
        AdicionarAba(workbookPart, sheets, 3, "Vendas", ["vendaOrigemId", "cliente", "dataVenda", "statusRevisao"], []);
        AdicionarAba(workbookPart, sheets, 4, "Parcelas", ["parcelaOrigemId", "vendaOrigemId", "numero", "valorCentavos", "vencimento", "statusRevisao"], []);
        AdicionarAba(workbookPart, sheets, 5, "Recebimentos", ["recebimentoOrigemId", "vendaOrigemId", "valorCentavos", "dataRecebimento", "statusRevisao"], []);
        AdicionarAba(workbookPart, sheets, 6, "Alocacoes", ["recebimentoOrigemId", "parcelaOrigemId", "valorCentavos"], []);
        AdicionarAba(workbookPart, sheets, 7, "Linhas",
            ["abaOriginal", "linhaOriginal", "classificacao", "candidatoId", "motivoCodigo", "conteudoOriginalJson"],
            linhas.Select(linha => new string?[]
            {
                linha.AbaOriginal,
                linha.LinhaOriginal.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "Revisar",
                linha.CandidatoId,
                null,
                linha.ConteudoOriginalJson
            }).ToArray());
        AdicionarAba(workbookPart, sheets, 8, "Vinculos",
            ["abaOriginal", "linhaOriginal", "tipoRegistro", "entidadeOrigemId", "papel", "abaCanonica", "linhaCanonica"], []);

        workbookPart.Workbook.Save();
    }

    private static void AdicionarAba(
        WorkbookPart workbookPart,
        Sheets sheets,
        uint sheetId,
        string nome,
        IReadOnlyList<string> cabecalhos,
        IReadOnlyList<string?[]> dados)
    {
        var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
        var sheetData = new SheetData();
        sheetData.AppendChild(CriarLinha(1, cabecalhos.Cast<string?>().ToArray()));
        for (var indice = 0; indice < dados.Count; indice++)
        {
            sheetData.AppendChild(CriarLinha((uint)indice + 2, dados[indice]));
        }

        worksheetPart.Worksheet = new Worksheet(sheetData);
        worksheetPart.Worksheet.Save();
        sheets.AppendChild(new Sheet
        {
            Name = nome,
            SheetId = sheetId,
            Id = workbookPart.GetIdOfPart(worksheetPart)
        });
    }

    private static Row CriarLinha(uint numero, IReadOnlyList<string?> valores)
    {
        var row = new Row { RowIndex = numero };
        for (var indice = 0; indice < valores.Count; indice++)
        {
            var valor = valores[indice];
            if (valor is null)
            {
                continue;
            }

            row.AppendChild(new Cell
            {
                CellReference = $"{NomeColuna(indice)}{numero}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(valor) { Space = SpaceProcessingModeValues.Preserve })
            });
        }

        return row;
    }

    private static string CriarIdentificador(string prefixo, params string[] partes)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(string.Join('\n', partes));
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes)[..12]);
        return $"{prefixo}-{hash}";
    }

    private static bool CaminhoAbsolutoValido(string? caminho) =>
        !string.IsNullOrWhiteSpace(caminho) && Path.IsPathFullyQualified(caminho);

    private static bool CaminhosIguais(string primeiro, string segundo)
    {
        var comparacao = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(Path.GetFullPath(primeiro), Path.GetFullPath(segundo), comparacao);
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

    private sealed record LinhaRevisaoExportacao(
        string AbaOriginal,
        int LinhaOriginal,
        string CandidatoId,
        string ConteudoOriginalJson);
}

public sealed record ResultadoPreparacaoOriginalPlanilha(
    bool Preparado,
    string? HashFonteSha256,
    int QuantidadeLinhas,
    int QuantidadeCandidatos,
    IReadOnlyList<string> Erros)
{
    internal static ResultadoPreparacaoOriginalPlanilha Sucesso(string hash, int linhas, int candidatos) =>
        new(true, hash, linhas, candidatos, Array.Empty<string>());

    internal static ResultadoPreparacaoOriginalPlanilha Falha(params string[] erros) =>
        new(false, null, 0, 0, Array.AsReadOnly(erros));
}
