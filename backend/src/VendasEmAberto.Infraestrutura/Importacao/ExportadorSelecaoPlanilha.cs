using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VendasEmAberto.Infraestrutura.Importacao;

/// <summary>Fecha a seleção revisada e exporta v2 sem abrir ou criar banco.</summary>
public static class ExportadorSelecaoPlanilha
{
    private static readonly JsonSerializerOptions OpcoesJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static ResultadoExportacaoSelecaoPlanilha Exportar(string pacoteAbsoluto, string destinoAbsoluto)
    {
        if (string.IsNullOrWhiteSpace(pacoteAbsoluto) || !Path.IsPathFullyQualified(pacoteAbsoluto) ||
            string.IsNullOrWhiteSpace(destinoAbsoluto) || !Path.IsPathFullyQualified(destinoAbsoluto))
        {
            return Falha("caminho-invalido");
        }

        string pacote;
        string destino;
        try
        {
            pacote = Path.GetFullPath(pacoteAbsoluto);
            destino = Path.GetFullPath(destinoAbsoluto);
        }
        catch (Exception excecao) when (excecao is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Falha("caminho-invalido");
        }

        var diretorioPai = Path.GetDirectoryName(destino);
        if (string.IsNullOrEmpty(diretorioPai) || !Directory.Exists(diretorioPai))
        {
            return Falha("diretorio-destino-indisponivel");
        }

        if (Directory.Exists(destino) || File.Exists(destino) || CaminhosIguais(pacote, destino))
        {
            return Falha("destino-existente-ou-invalido");
        }

        var validacao = ValidadorTrabalhoRevisaoPlanilha.Validar(pacote);
        if (!validacao.Valido || validacao.Trabalho is null)
        {
            return Falha(validacao.Erros.ToArray());
        }

        var trabalho = validacao.Trabalho;
        if (trabalho.Candidatos.Any(candidato => candidato.Decisao == "Revisar"))
        {
            return Falha("candidatos-pendentes-de-decisao");
        }

        var temporario = Path.Combine(diretorioPai, $".{Path.GetFileName(destino)}.{Guid.NewGuid():N}.tmp");
        var etapa = "ler-trabalho";
        try
        {
            var tabelas = LerAbasTrabalho(Path.Combine(pacote, "trabalho.xlsx"));
            etapa = "resolver-selecao";
            var idsVendaSelecionados = trabalho.Candidatos
                .Where(candidato => candidato.Decisao == "Incluir")
                .Select(candidato => candidato.VendaOrigemId)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id!)
                .ToHashSet(StringComparer.Ordinal);
            if (idsVendaSelecionados.Count == 0)
            {
                return Falha("selecao-sem-vendas");
            }

            if (trabalho.Candidatos.Any(candidato => candidato.Decisao == "Incluir" &&
                string.IsNullOrWhiteSpace(candidato.VendaOrigemId)))
            {
                return Falha("venda-origem-ausente-no-candidato-incluido");
            }

            var linhasVendaSelecionadas = tabelas["Vendas"]
                .Where(linha => linha.GetValueOrDefault("vendaOrigemId") is { } id && idsVendaSelecionados.Contains(id))
                .ToArray();
            etapa = "converter-entidades-financeiras";
            var vendas = ConverterLinhasFinanceiras("Vendas", linhasVendaSelecionadas);
            if (vendas.Count != idsVendaSelecionados.Count)
            {
                return Falha("venda-selecionada-ausente-ou-duplicada");
            }

            var parcelas = ConverterLinhasFinanceiras("Parcelas", tabelas["Parcelas"]
                .Where(linha => linha.GetValueOrDefault("vendaOrigemId") is { } id && idsVendaSelecionados.Contains(id)).ToArray());
            var recebimentos = ConverterLinhasFinanceiras("Recebimentos", tabelas["Recebimentos"]
                .Where(linha => linha.GetValueOrDefault("vendaOrigemId") is { } id && idsVendaSelecionados.Contains(id)).ToArray());
            var idsRecebimentos = recebimentos.Select(linha => Texto(linha, "recebimentoOrigemId")!).ToHashSet(StringComparer.Ordinal);
            var idsParcelas = parcelas.Select(linha => Texto(linha, "parcelaOrigemId")!).ToHashSet(StringComparer.Ordinal);
            var alocacoes = ConverterLinhasFinanceiras("Alocacoes", tabelas["Alocacoes"]
                .Where(linha =>
                    (linha.GetValueOrDefault("recebimentoOrigemId") is { } recebimentoId && idsRecebimentos.Contains(recebimentoId)) ||
                    (linha.GetValueOrDefault("parcelaOrigemId") is { } parcelaId && idsParcelas.Contains(parcelaId))).ToArray());

            var vendasPorId = vendas.ToDictionary(linha => Texto(linha, "vendaOrigemId")!, StringComparer.Ordinal);
            var idsEntidades = new HashSet<(string Tipo, string Id)>(
                vendas.Select(linha => ("Venda", Texto(linha, "vendaOrigemId")!))
                    .Concat(parcelas.Select(linha => ("Parcela", Texto(linha, "parcelaOrigemId")!)))
                    .Concat(recebimentos.Select(linha => ("Recebimento", Texto(linha, "recebimentoOrigemId")!))));
            var vinculosSelecionados = trabalho.Vinculos
                .Where(vinculo => idsEntidades.Contains((vinculo.TipoRegistro, vinculo.EntidadeOrigemId)))
                .ToArray();
            if (!CoberturaVinculos(idsEntidades, vinculosSelecionados))
            {
                return Falha("vinculo-canonico-incompleto-ou-divergente");
            }

            etapa = "calcular-manifesto";
            var linhasSelecionadas = trabalho.Linhas
                .Where(linha => linha.Classificacao is "Incluir" or "DuplicataConferida" or "NaoFinanceira")
                .OrderBy(linha => linha.AbaOriginal, StringComparer.Ordinal)
                .ThenBy(linha => linha.LinhaOriginal)
                .ToArray();
            var origens = linhasSelecionadas.Select(linha => new OrigemFisicaPlanilhaV2(linha.AbaOriginal, linha.LinhaOriginal)).ToArray();
            var linhasResumo = CriarResumos(trabalho, vendas, parcelas, recebimentos, alocacoes, linhasSelecionadas, vinculosSelecionados);
            var resumoGlobal = linhasResumo.Single(resumo => resumo.EscopoConferencia == "Global");
            if (!ContratoPlanilhaImportacaoV2.PermiteAvaliar(resumoGlobal.QuantidadeVendas))
            {
                return Falha("selecao-sem-vendas");
            }

            var digestFinanceiro = CalcularDigestFinanceiro(vendas, parcelas, recebimentos, alocacoes);
            var escopoSelecao = trabalho.Linhas.All(linha =>
                linha.Classificacao is "Incluir" or "DuplicataConferida" or "NaoFinanceira")
                ? "Integral"
                : "Parcial";
            var manifestoSemDigest = new ManifestoSelecaoPlanilhaV1(
                "manifesto-selecao-v1",
                trabalho.PacoteId,
                escopoSelecao,
                trabalho.HashFonteSha256,
                trabalho.DataReferencia,
                digestFinanceiro,
                Array.AsReadOnly(trabalho.Candidatos
                    .OrderBy(candidato => candidato.CandidatoId, StringComparer.Ordinal)
                    .Select(candidato => new CandidatoManifestoSelecaoPlanilhaV1(
                        candidato.CandidatoId, candidato.Decisao, candidato.MotivoCodigo, candidato.VendaOrigemId))
                    .ToArray()),
                Array.AsReadOnly(trabalho.Linhas
                    .OrderBy(linha => linha.AbaOriginal, StringComparer.Ordinal)
                    .ThenBy(linha => linha.LinhaOriginal)
                    .Select(linha => linha with { AbaOriginal = CodigoAbaOriginal(linha.AbaOriginal) })
                    .ToArray()),
                Array.AsReadOnly(trabalho.Vinculos
                    .OrderBy(vinculo => CodigoAbaOriginal(vinculo.AbaOriginal), StringComparer.Ordinal)
                    .ThenBy(vinculo => vinculo.LinhaOriginal)
                    .ThenBy(vinculo => vinculo.TipoRegistro, StringComparer.Ordinal)
                    .ThenBy(vinculo => vinculo.EntidadeOrigemId, StringComparer.Ordinal)
                    .ThenBy(vinculo => vinculo.Papel, StringComparer.Ordinal)
                    .Select(vinculo => vinculo with
                    {
                        AbaOriginal = CodigoAbaOriginal(vinculo.AbaOriginal),
                        AbaCanonica = vinculo.AbaCanonica is null ? null : CodigoAbaOriginal(vinculo.AbaCanonica)
                    })
                    .ToArray()),
                Array.AsReadOnly(linhasResumo.ToArray()),
                string.Empty);
            var manifesto = manifestoSemDigest with
            {
                DigestManifestoSha256 = CalcularDigestManifesto(manifestoSemDigest)
            };

            etapa = "validar-regras-financeiras";
            var erroFinanceiro = ValidarFinanceiro(vendas, parcelas, recebimentos, alocacoes, trabalho.DataReferencia, trabalho.PacoteId);
            if (erroFinanceiro.Count > 0)
            {
                return Falha(erroFinanceiro.ToArray());
            }

            Directory.CreateDirectory(temporario);
            etapa = "gerar-arquivos-v2";
            var caminhoXlsx = Path.Combine(temporario, "lote-v2.xlsx");
            GerarXlsxV2(caminhoXlsx, trabalho, manifesto, linhasResumo, vendas, parcelas, recebimentos, alocacoes, linhasSelecionadas, vinculosSelecionados);
            File.WriteAllText(Path.Combine(temporario, "manifesto.json"), JsonSerializer.Serialize(manifesto, OpcoesJson));
            Directory.Move(temporario, destino);
            return new ResultadoExportacaoSelecaoPlanilha(
                true,
                manifesto.DigestManifestoSha256,
                manifesto.EscopoSelecao,
                origens.Select(origem => (origem.AbaOriginal, origem.LinhaOriginal)).Distinct().Count(),
                Array.Empty<string>());
        }
        catch (InvalidOperationException)
        {
            return Falha($"falha-{etapa}");
        }
        catch (IOException)
        {
            return Falha("armazenamento-indisponivel-ou-colisao");
        }
        catch (UnauthorizedAccessException)
        {
            return Falha("armazenamento-indisponivel");
        }
        catch (Exception excecao) when (excecao is ArgumentException or OpenXmlPackageException or InvalidDataException or KeyNotFoundException or OverflowException)
        {
            return Falha("trabalho-financeiro-invalido");
        }
        finally
        {
            if (Directory.Exists(temporario))
            {
                Directory.Delete(temporario, recursive: true);
            }
        }
    }

    public static string CalcularDigestManifesto(ManifestoSelecaoPlanilhaV1 manifesto)
    {
        using var fluxo = new MemoryStream();
        using (var json = new Utf8JsonWriter(fluxo))
        {
            json.WriteStartObject();
            json.WriteString("versaoManifesto", manifesto.VersaoManifesto);
            json.WriteString("pacoteId", manifesto.PacoteId);
            json.WriteString("escopoSelecao", manifesto.EscopoSelecao);
            json.WriteString("hashFonteSha256", manifesto.HashFonteSha256);
            json.WriteString("dataReferencia", manifesto.DataReferencia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            json.WriteString("digestDadosFinanceirosSha256", manifesto.DigestDadosFinanceirosSha256);
            json.WriteStartArray("candidatos");
            foreach (var candidato in manifesto.Candidatos.OrderBy(item => item.CandidatoId, StringComparer.Ordinal))
            {
                json.WriteStartObject();
                json.WriteString("candidatoId", candidato.CandidatoId);
                json.WriteString("decisao", candidato.Decisao);
                EscreverOpcional(json, "motivoCodigo", candidato.MotivoCodigo);
                EscreverOpcional(json, "vendaOrigemId", candidato.VendaOrigemId);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("linhas");
            foreach (var linha in manifesto.Linhas.OrderBy(item => item.AbaOriginal, StringComparer.Ordinal).ThenBy(item => item.LinhaOriginal))
            {
                json.WriteStartObject();
                json.WriteString("abaOriginal", linha.AbaOriginal);
                json.WriteNumber("linhaOriginal", linha.LinhaOriginal);
                json.WriteString("classificacao", linha.Classificacao);
                EscreverOpcional(json, "candidatoId", linha.CandidatoId);
                EscreverOpcional(json, "motivoCodigo", linha.MotivoCodigo);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("vinculos");
            foreach (var vinculo in manifesto.Vinculos
                         .OrderBy(item => item.AbaOriginal, StringComparer.Ordinal)
                         .ThenBy(item => item.LinhaOriginal)
                         .ThenBy(item => item.TipoRegistro, StringComparer.Ordinal)
                         .ThenBy(item => item.EntidadeOrigemId, StringComparer.Ordinal)
                         .ThenBy(item => item.Papel, StringComparer.Ordinal))
            {
                json.WriteStartObject();
                json.WriteString("abaOriginal", vinculo.AbaOriginal);
                json.WriteNumber("linhaOriginal", vinculo.LinhaOriginal);
                json.WriteString("tipoRegistro", vinculo.TipoRegistro);
                json.WriteString("entidadeOrigemId", vinculo.EntidadeOrigemId);
                json.WriteString("papel", vinculo.Papel);
                EscreverOpcional(json, "abaCanonica", vinculo.AbaCanonica);
                if (vinculo.LinhaCanonica.HasValue) json.WriteNumber("linhaCanonica", vinculo.LinhaCanonica.Value);
                else json.WriteNull("linhaCanonica");
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("resumos");
            foreach (var resumo in manifesto.Resumos.OrderBy(item => OrdemResumo(item.EscopoConferencia, item.CodigoEscopo)))
            {
                json.WriteStartObject();
                json.WriteString("escopoConferencia", resumo.EscopoConferencia);
                json.WriteString("codigoEscopo", resumo.CodigoEscopo);
                if (resumo.LinhasOriginaisConferidas.HasValue) json.WriteNumber("linhasOriginaisConferidas", resumo.LinhasOriginaisConferidas.Value);
                else json.WriteNull("linhasOriginaisConferidas");
                json.WriteNumber("quantidadeVendas", resumo.QuantidadeVendas);
                json.WriteNumber("quantidadeParcelas", resumo.QuantidadeParcelas);
                json.WriteNumber("quantidadeRecebimentos", resumo.QuantidadeRecebimentos);
                json.WriteNumber("totalBaseCentavos", resumo.TotalBaseCentavos);
                json.WriteNumber("totalRecebidoDatadoCentavos", resumo.TotalRecebidoDatadoCentavos);
                json.WriteNumber("totalRecebidoSemDataCentavos", resumo.TotalRecebidoSemDataCentavos);
                json.WriteNumber("totalAcrescimosCentavos", resumo.TotalAcrescimosCentavos);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Convert.ToHexStringLower(SHA256.HashData(fluxo.ToArray()));
    }

    private static Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string?>>> LerAbasTrabalho(string caminho)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: false);
        var workbookPart = documento.WorkbookPart ?? throw new InvalidOperationException();
        var nomesAbas = new[] { "Vendas", "Parcelas", "Recebimentos", "Alocacoes" };
        var resultado = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string?>>>(StringComparer.Ordinal);
        var sharedStrings = workbookPart.SharedStringTablePart?.SharedStringTable?
            .Elements<SharedStringItem>().Select(item => item.InnerText).ToArray() ?? [];
        foreach (var nome in nomesAbas)
        {
            var definicao = ContratoPlanilhaImportacaoV1.Abas.Single(aba => aba.Nome == nome);
            var sheet = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == nome);
            var worksheet = ((WorksheetPart)workbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
            if (worksheet.Descendants<Cell>().Any(cell => cell.CellFormula is not null) || worksheet.Descendants<MergeCell>().Any())
            {
                throw new InvalidOperationException();
            }

            var rows = worksheet.GetFirstChild<SheetData>()?.Elements<Row>().ToArray() ?? [];
            var cabecalho = LerLinha(rows.FirstOrDefault() ?? throw new InvalidOperationException(), definicao.Colunas.Count, sharedStrings);
            if (!cabecalho.SequenceEqual(definicao.Colunas.Select(coluna => coluna.Nome), StringComparer.Ordinal))
            {
                throw new InvalidOperationException();
            }

            var linhas = new List<IReadOnlyDictionary<string, string?>>();
            foreach (var row in rows.Skip(1))
            {
                var valores = LerLinha(row, definicao.Colunas.Count, sharedStrings);
                if (valores.All(string.IsNullOrWhiteSpace)) continue;
                linhas.Add(definicao.Colunas.Select((coluna, indice) => (coluna.Nome, Valor: valores[indice]))
                    .ToDictionary(par => par.Nome, par => string.IsNullOrWhiteSpace(par.Valor) ? null : par.Valor, StringComparer.Ordinal));
            }

            resultado.Add(nome, linhas.AsReadOnly());
        }

        return resultado;
    }

    private static string[] LerLinha(Row row, int quantidadeColunas, IReadOnlyList<string> sharedStrings)
    {
        var valores = new string[quantidadeColunas];
        foreach (var cell in row.Elements<Cell>())
        {
            var indice = NumeroColuna(cell.CellReference?.Value) - 1;
            if (indice < 0 || indice >= quantidadeColunas || cell.CellFormula is not null ||
                cell.DataType?.Value == CellValues.Boolean)
            {
                throw new InvalidOperationException();
            }

            valores[indice] = cell.DataType?.Value switch
            {
                var tipo when tipo == CellValues.InlineString => cell.InlineString?.InnerText ?? string.Empty,
                var tipo when tipo == CellValues.SharedString => LerTextoCompartilhado(cell, sharedStrings),
                _ => cell.CellValue?.Text ?? string.Empty
            };
        }

        return valores;
    }

    private static string LerTextoCompartilhado(Cell cell, IReadOnlyList<string> sharedStrings)
    {
        var referencia = cell.CellValue?.Text;
        if (!int.TryParse(referencia, NumberStyles.None, CultureInfo.InvariantCulture, out var indice) ||
            indice < 0 || indice >= sharedStrings.Count)
        {
            throw new InvalidOperationException();
        }

        return sharedStrings[indice];
    }

    private static IReadOnlyList<LinhaPlanilhaImportacaoV1> ConverterLinhasFinanceiras(
        string nomeAba,
        IReadOnlyList<IReadOnlyDictionary<string, string?>> linhas)
    {
        var definicao = ContratoPlanilhaImportacaoV1.Abas.Single(aba => aba.Nome == nomeAba);
        var resultado = new List<LinhaPlanilhaImportacaoV1>();
        for (var indice = 0; indice < linhas.Count; indice++)
        {
            var campos = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var coluna in definicao.Colunas)
            {
                var valor = linhas[indice].GetValueOrDefault(coluna.Nome);
                if (valor is null)
                {
                    campos.Add(coluna.Nome, null);
                    continue;
                }

                object? convertido = coluna.TipoValor switch
                {
                    TipoValorPlanilhaImportacaoV1.Texto => valor,
                    TipoValorPlanilhaImportacaoV1.Inteiro when long.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var inteiro) => inteiro,
                    TipoValorPlanilhaImportacaoV1.DataIso when DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data) => data,
                    TipoValorPlanilhaImportacaoV1.Booleano when valor is "true" or "false" => valor == "true",
                    _ => throw new InvalidOperationException()
                };
                campos.Add(coluna.Nome, convertido);
            }

            resultado.Add(new LinhaPlanilhaImportacaoV1(indice + 2, campos));
        }

        return resultado.AsReadOnly();
    }

    private static IReadOnlyList<string> ValidarFinanceiro(
        IReadOnlyList<LinhaPlanilhaImportacaoV1> vendas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> parcelas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> recebimentos,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> alocacoes,
        DateOnly dataReferencia,
        string pacoteId)
    {
        var abasBase = new Dictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(StringComparer.Ordinal)
        {
            ["Lote"] = [],
            ["Vendas"] = vendas,
            ["Parcelas"] = parcelas,
            ["Recebimentos"] = recebimentos,
            ["Alocacoes"] = alocacoes,
            ["Origens"] = []
        };
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(new PlanilhaImportacaoV1(abasBase));
        var origens = CriarOrigensSemanticas(vendas, parcelas, recebimentos);
        var contagensAba = origens.GroupBy(origem => Texto(origem, "abaOriginal")!, StringComparer.Ordinal)
            .ToDictionary(grupo => grupo.Key, grupo => grupo.Count(), StringComparer.Ordinal);
        var linhasLote = new List<LinhaPlanilhaImportacaoV1>();
        var numeroLinha = 2;
        foreach (var resumo in previa.Resumos)
        {
            var totais = resumo.Totais;
            var contagem = resumo.Escopo == "Aba" ? contagensAba.GetValueOrDefault(resumo.CodigoEscopo) : (int?)null;
            if (resumo.Escopo == "Aba" && contagem == 0)
            {
                return ["aba-selecionada-sem-origem-financeira"];
            }

            linhasLote.Add(LinhaPlanilhaImportacaoV1Interna(numeroLinha++, new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["versaoFormato"] = "1",
                ["loteId"] = pacoteId,
                ["dataReferencia"] = dataReferencia,
                ["identificadorVersaoOrigem"] = "preparacao-assistida-sintetica",
                ["escopoConferencia"] = resumo.Escopo,
                ["codigoEscopo"] = resumo.CodigoEscopo,
                ["linhasOriginaisConferidas"] = contagem.HasValue ? (long)contagem.Value : null,
                ["quantidadeVendas"] = totais.QuantidadeVendas,
                ["quantidadeParcelas"] = totais.QuantidadeParcelas,
                ["quantidadeRecebimentos"] = totais.QuantidadeRecebimentos,
                ["totalBaseCentavos"] = decimal.ToInt64(totais.TotalBaseCentavos),
                ["totalRecebidoDatadoCentavos"] = decimal.ToInt64(totais.TotalRecebidoDatadoCentavos),
                ["totalRecebidoSemDataCentavos"] = decimal.ToInt64(totais.TotalRecebidoSemDataCentavos),
                ["totalAcrescimosCentavos"] = decimal.ToInt64(totais.TotalAcrescimosCentavos)
            }));
        }

        var abas = new Dictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(abasBase, StringComparer.Ordinal)
        {
            ["Lote"] = linhasLote,
            ["Origens"] = origens
        };
        var erros = ValidadorSemanticoPlanilhaImportacaoV1.Validar(new PlanilhaImportacaoV1(abas));
        return erros.Select(erro => erro.Codigo).Distinct(StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyList<LinhaPlanilhaImportacaoV1> CriarOrigensSemanticas(
        IReadOnlyList<LinhaPlanilhaImportacaoV1> vendas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> parcelas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> recebimentos)
    {
        var vendasPorId = vendas.ToDictionary(linha => Texto(linha, "vendaOrigemId")!, StringComparer.Ordinal);
        var origens = new List<LinhaPlanilhaImportacaoV1>();
        var sequencias = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var venda in vendas)
        {
            Adicionar("Venda", Texto(venda, "origemAdministrativa")!, Texto(venda, "vendaOrigemId")!, null, null);
        }

        foreach (var parcela in parcelas)
        {
            var vendaId = Texto(parcela, "vendaOrigemId")!;
            Adicionar("Parcela", Texto(vendasPorId[vendaId], "origemAdministrativa")!, vendaId, Texto(parcela, "parcelaOrigemId"), null);
        }

        foreach (var recebimento in recebimentos)
        {
            var vendaId = Texto(recebimento, "vendaOrigemId")!;
            Adicionar("Recebimento", Texto(vendasPorId[vendaId], "origemAdministrativa")!, vendaId, null, Texto(recebimento, "recebimentoOrigemId"));
        }

        var sequenciaLinha = origens.Count + 2;
        foreach (var aba in ContratoPlanilhaImportacaoV1.AbasOriginais)
        {
            if (sequencias.GetValueOrDefault(aba) > 0) continue;
            origens.Add(LinhaPlanilhaImportacaoV1Interna(sequenciaLinha++, new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["abaOriginal"] = aba,
                ["linhaOriginal"] = (long)(1_000_000 + sequenciaLinha),
                ["tipoRegistro"] = "Outro",
                ["vendaOrigemId"] = null,
                ["parcelaOrigemId"] = null,
                ["recebimentoOrigemId"] = null,
                ["decisao"] = "NaoFinanceira",
                ["abaCanonica"] = null,
                ["linhaCanonica"] = null,
                ["justificativaCodigo"] = "Outro"
            }));
            sequencias[aba] = 1;
        }

        return origens.AsReadOnly();

        void Adicionar(string tipo, string aba, string vendaId, string? parcelaId, string? recebimentoId)
        {
            var linhaOrigem = 1_000_000 + sequencias.GetValueOrDefault(aba) + 1;
            sequencias[aba] = sequencias.GetValueOrDefault(aba) + 1;
            var campos = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["abaOriginal"] = aba,
                ["linhaOriginal"] = (long)linhaOrigem,
                ["tipoRegistro"] = tipo,
                ["vendaOrigemId"] = vendaId,
                ["parcelaOrigemId"] = tipo == "Parcela" ? parcelaId : null,
                ["recebimentoOrigemId"] = tipo == "Recebimento" ? recebimentoId : null,
                ["decisao"] = "Incluir",
                ["abaCanonica"] = null,
                ["linhaCanonica"] = null,
                ["justificativaCodigo"] = null
            };
            origens.Add(LinhaPlanilhaImportacaoV1Interna(origens.Count + 2, campos));
        }
    }

    private static IReadOnlyList<ResumoManifestoSelecaoPlanilhaV1> CriarResumos(
        TrabalhoRevisaoPlanilhaV1 trabalho,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> vendas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> parcelas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> recebimentos,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> alocacoes,
        IReadOnlyList<LinhaManifestoSelecaoPlanilhaV1> linhas,
        IReadOnlyList<VinculoOrigemPlanilhaV1> vinculos)
    {
        var dummy = new PlanilhaImportacaoV1(new Dictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(StringComparer.Ordinal)
        {
            ["Lote"] = [], ["Vendas"] = vendas, ["Parcelas"] = parcelas,
            ["Recebimentos"] = recebimentos, ["Alocacoes"] = alocacoes, ["Origens"] = []
        });
        var financeiros = CriadorPreviaPlanilhaImportacaoV1.Criar(dummy).Resumos;
        var saleById = vendas.ToDictionary(linha => Texto(linha, "vendaOrigemId")!, StringComparer.Ordinal);
        var saleByEntity = parcelas.ToDictionary(linha => Texto(linha, "parcelaOrigemId")!, linha => Texto(linha, "vendaOrigemId")!, StringComparer.Ordinal);
        foreach (var recebimento in recebimentos) saleByEntity.Add(Texto(recebimento, "recebimentoOrigemId")!, Texto(recebimento, "vendaOrigemId")!);
        var saleIdByLine = new Dictionary<(string Aba, int Linha), HashSet<string>>();
        foreach (var vinculo in vinculos)
        {
            string? saleId = vinculo.TipoRegistro switch
            {
                "Venda" => vinculo.EntidadeOrigemId,
                "Parcela" or "Recebimento" => saleByEntity.GetValueOrDefault(vinculo.EntidadeOrigemId),
                _ => null
            };
            if (saleId is null || !saleById.ContainsKey(saleId)) continue;
            var key = (vinculo.AbaOriginal, vinculo.LinhaOriginal);
            if (!saleIdByLine.TryGetValue(key, out var ids)) saleIdByLine.Add(key, ids = new HashSet<string>(StringComparer.Ordinal));
            ids.Add(saleId);
        }

        return Array.AsReadOnly(ContratoPlanilhaImportacaoV2.EscoposResumo.Select(escopo =>
        {
            var coordinateCount = linhas.Where(linha =>
            {
                if (escopo.Escopo == "Global") return true;
                if (escopo.Escopo == "Aba") return CodigoAbaOriginal(linha.AbaOriginal) == escopo.Codigo;
                if (!saleIdByLine.TryGetValue((linha.AbaOriginal, linha.LinhaOriginal), out var ids)) return false;
                return ids.Any(id =>
                {
                    var origem = Texto(saleById[id], "origemAdministrativa");
                    return escopo.Codigo == "Ativo"
                        ? origem is "ControlePorFora" or "JaEncerrados"
                        : origem is "PrejuizosParaLancamento2026" or "PrejuizosJaLancados";
                });
            }).Select(linha => (linha.AbaOriginal, linha.LinhaOriginal)).Distinct().Count();
            var resumoFinanceiro = financeiros.Single(resumo => resumo.Escopo == escopo.Escopo && resumo.CodigoEscopo == escopo.Codigo).Totais;
            return new ResumoManifestoSelecaoPlanilhaV1(
                escopo.Escopo,
                escopo.Codigo,
                escopo.Escopo == "Aba" ? coordinateCount : null,
                checked((int)resumoFinanceiro.QuantidadeVendas),
                checked((int)resumoFinanceiro.QuantidadeParcelas),
                checked((int)resumoFinanceiro.QuantidadeRecebimentos),
                decimal.ToInt64(resumoFinanceiro.TotalBaseCentavos),
                decimal.ToInt64(resumoFinanceiro.TotalRecebidoDatadoCentavos),
                decimal.ToInt64(resumoFinanceiro.TotalRecebidoSemDataCentavos),
                decimal.ToInt64(resumoFinanceiro.TotalAcrescimosCentavos));
        }).ToArray());
    }

    internal static string CalcularDigestFinanceiro(params IReadOnlyList<LinhaPlanilhaImportacaoV1>[] abas)
    {
        using var fluxo = new MemoryStream();
        using (var json = new Utf8JsonWriter(fluxo))
        {
            json.WriteStartArray();
            var nomes = new[] { "Vendas", "Parcelas", "Recebimentos", "Alocacoes" };
            for (var indiceAba = 0; indiceAba < abas.Length; indiceAba++)
            {
                var definicao = ContratoPlanilhaImportacaoV1.Abas.Single(aba => aba.Nome == nomes[indiceAba]);
                json.WriteStartObject();
                json.WriteString("aba", nomes[indiceAba]);
                json.WriteStartArray("linhas");
                foreach (var linha in abas[indiceAba].OrderBy(linha => JsonSerializer.Serialize(linha.Campos, OpcoesJson), StringComparer.Ordinal))
                {
                    json.WriteStartObject();
                    foreach (var coluna in definicao.Colunas)
                    {
                        var valor = linha.Campos.GetValueOrDefault(coluna.Nome);
                        if (valor is null) json.WriteNull(coluna.Nome);
                        else if (valor is string texto) json.WriteString(coluna.Nome, texto);
                        else if (valor is long inteiro) json.WriteNumber(coluna.Nome, inteiro);
                        else if (valor is DateOnly data) json.WriteString(coluna.Nome, data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                        else if (valor is bool booleano) json.WriteBoolean(coluna.Nome, booleano);
                    }

                    json.WriteEndObject();
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        return Convert.ToHexStringLower(SHA256.HashData(fluxo.ToArray()));
    }

    private static bool CoberturaVinculos(
        IReadOnlySet<(string Tipo, string Id)> entidades,
        IReadOnlyList<VinculoOrigemPlanilhaV1> vinculos)
    {
        foreach (var entidade in entidades)
        {
            var vinculacoes = vinculos.Where(vinculo => vinculo.TipoRegistro == entidade.Tipo && vinculo.EntidadeOrigemId == entidade.Id).ToArray();
            if (vinculacoes.Count(vinculo => vinculo.Papel == "Canonica") != 1) return false;
            var canonica = vinculacoes.Single(vinculo => vinculo.Papel == "Canonica");
            if (canonica.AbaCanonica != canonica.AbaOriginal || canonica.LinhaCanonica != canonica.LinhaOriginal) return false;
            foreach (var vinculacao in vinculacoes.Where(vinculo => vinculo.Papel != "Canonica"))
            {
                if (vinculacao.AbaCanonica != canonica.AbaOriginal || vinculacao.LinhaCanonica != canonica.LinhaOriginal) return false;
            }
        }

        return true;
    }

    private static void GerarXlsxV2(
        string caminho,
        TrabalhoRevisaoPlanilhaV1 trabalho,
        ManifestoSelecaoPlanilhaV1 manifesto,
        IReadOnlyList<ResumoManifestoSelecaoPlanilhaV1> resumos,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> vendas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> parcelas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> recebimentos,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> alocacoes,
        IReadOnlyList<LinhaManifestoSelecaoPlanilhaV1> linhas,
        IReadOnlyList<VinculoOrigemPlanilhaV1> vinculos)
    {
        var loteId = $"avaliacao-{manifesto.DigestManifestoSha256[..24]}";
        var workbookRows = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, object?>>>(StringComparer.Ordinal);
        var loteRows = resumos.Select(resumo => new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["versaoFormato"] = ContratoPlanilhaImportacaoV2.Versao,
            ["loteId"] = loteId,
            ["dataReferencia"] = trabalho.DataReferencia,
            ["identificadorVersaoOrigem"] = trabalho.PacoteId,
            ["escopoConferencia"] = resumo.EscopoConferencia,
            ["codigoEscopo"] = resumo.CodigoEscopo,
            ["linhasOriginaisConferidas"] = resumo.LinhasOriginaisConferidas,
            ["quantidadeVendas"] = (long)resumo.QuantidadeVendas,
            ["quantidadeParcelas"] = (long)resumo.QuantidadeParcelas,
            ["quantidadeRecebimentos"] = (long)resumo.QuantidadeRecebimentos,
            ["totalBaseCentavos"] = resumo.TotalBaseCentavos,
            ["totalRecebidoDatadoCentavos"] = resumo.TotalRecebidoDatadoCentavos,
            ["totalRecebidoSemDataCentavos"] = resumo.TotalRecebidoSemDataCentavos,
            ["totalAcrescimosCentavos"] = resumo.TotalAcrescimosCentavos,
            ["finalidade"] = "Avaliacao",
            ["escopoSelecao"] = manifesto.EscopoSelecao,
            ["hashFonteSha256"] = manifesto.HashFonteSha256,
            ["digestManifestoSha256"] = manifesto.DigestManifestoSha256
        }).ToArray();
        workbookRows["Lote"] = loteRows;
        workbookRows["Vendas"] = ConverterParaDicionarios(vendas);
        workbookRows["Parcelas"] = ConverterParaDicionarios(parcelas);
        workbookRows["Recebimentos"] = ConverterParaDicionarios(recebimentos);
        workbookRows["Alocacoes"] = ConverterParaDicionarios(alocacoes);
        workbookRows["Origens"] = linhas.Select(linha => new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["abaOriginal"] = CodigoAbaOriginal(linha.AbaOriginal),
            ["linhaOriginal"] = (long)linha.LinhaOriginal,
            ["decisao"] = linha.Classificacao,
            ["justificativaCodigo"] = linha.MotivoCodigo
        }).ToArray();
        workbookRows["VinculosOrigens"] = vinculos.Select(vinculo => new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["abaOriginal"] = CodigoAbaOriginal(vinculo.AbaOriginal),
            ["linhaOriginal"] = (long)vinculo.LinhaOriginal,
            ["tipoRegistro"] = vinculo.TipoRegistro,
            ["entidadeOrigemId"] = vinculo.EntidadeOrigemId,
            ["papel"] = vinculo.Papel,
            ["abaCanonica"] = CodigoAbaOriginal(vinculo.AbaCanonica ?? vinculo.AbaOriginal),
            ["linhaCanonica"] = (long)(vinculo.LinhaCanonica ?? vinculo.LinhaOriginal)
        }).ToArray();

        using var documento = SpreadsheetDocument.Create(caminho, SpreadsheetDocumentType.Workbook);
        var workbookPart = documento.AddWorkbookPart();
        workbookPart.Workbook = new Workbook();
        var sheets = workbookPart.Workbook.AppendChild(new Sheets());
        uint sheetId = 1;
        foreach (var definicao in ContratoPlanilhaImportacaoV2.Abas)
        {
            AdicionarAba(workbookPart, sheets, sheetId++, definicao,
                workbookRows.GetValueOrDefault(definicao.Nome) ?? Array.Empty<IReadOnlyDictionary<string, object?>>());
        }

        workbookPart.Workbook.Save();
    }

    private static IReadOnlyList<IReadOnlyDictionary<string, object?>> ConverterParaDicionarios(
        IReadOnlyList<LinhaPlanilhaImportacaoV1> linhas) => linhas.Select(linha =>
        (IReadOnlyDictionary<string, object?>)linha.Campos).ToArray();

    private static void AdicionarAba(
        WorkbookPart workbookPart,
        Sheets sheets,
        uint sheetId,
        AbaPlanilhaImportacao definicao,
        IReadOnlyList<IReadOnlyDictionary<string, object?>> linhas)
    {
        var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
        var sheetData = new SheetData();
        sheetData.AppendChild(CriarLinha(1, definicao.Colunas.Select(coluna => (object?)coluna.Nome).ToArray(), definicao));
        for (var indice = 0; indice < linhas.Count; indice++)
        {
            sheetData.AppendChild(CriarLinha((uint)indice + 2, definicao.Colunas.Select(coluna => linhas[indice].GetValueOrDefault(coluna.Nome)).ToArray(), definicao));
        }

        worksheetPart.Worksheet = new Worksheet(sheetData);
        worksheetPart.Worksheet.Save();
        sheets.AppendChild(new Sheet { Name = definicao.Nome, SheetId = sheetId, Id = workbookPart.GetIdOfPart(worksheetPart) });
    }

    private static Row CriarLinha(uint numero, IReadOnlyList<object?> valores, AbaPlanilhaImportacao definicao)
    {
        var row = new Row { RowIndex = numero };
        for (var indice = 0; indice < valores.Count; indice++)
        {
            var valor = valores[indice];
            if (valor is null) continue;
            var coluna = definicao.Colunas[indice];
            var cell = new Cell { CellReference = $"{NomeColuna(indice)}{numero}" };
            switch (valor)
            {
                case string texto:
                    cell.DataType = CellValues.InlineString;
                    cell.InlineString = new InlineString(new Text(texto) { Space = SpaceProcessingModeValues.Preserve });
                    break;
                case long inteiro:
                    cell.DataType = CellValues.Number;
                    cell.CellValue = new CellValue(inteiro.ToString(CultureInfo.InvariantCulture));
                    break;
                case int inteiro:
                    cell.DataType = CellValues.Number;
                    cell.CellValue = new CellValue(inteiro.ToString(CultureInfo.InvariantCulture));
                    break;
                case DateOnly data:
                    cell.DataType = CellValues.InlineString;
                    cell.InlineString = new InlineString(new Text(data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
                    break;
                case bool booleano:
                    cell.DataType = CellValues.InlineString;
                    cell.InlineString = new InlineString(new Text(booleano ? "true" : "false"));
                    break;
                default:
                    throw new InvalidOperationException($"Valor incompatível para {coluna.Nome}.");
            }

            row.AppendChild(cell);
        }

        return row;
    }

    private static LinhaPlanilhaImportacaoV1 LinhaPlanilhaImportacaoV1Interna(int numero, IReadOnlyDictionary<string, object?> campos) =>
        new(numero, campos);

    private static string? Texto(LinhaPlanilhaImportacaoV1 linha, string campo) => linha.Campos.GetValueOrDefault(campo) as string;

    private static int OrdemResumo(string escopo, string codigo)
    {
        var indice = ContratoPlanilhaImportacaoV2.EscoposResumo.ToList().FindIndex(item => item.Escopo == escopo && item.Codigo == codigo);
        return indice < 0 ? int.MaxValue : indice;
    }

    private static void EscreverOpcional(Utf8JsonWriter json, string nome, string? valor)
    {
        if (valor is null) json.WriteNull(nome); else json.WriteString(nome, valor);
    }

    private static int NumeroColuna(string? referencia)
    {
        if (string.IsNullOrWhiteSpace(referencia)) return 0;
        var numero = 0;
        foreach (var caractere in referencia.TakeWhile(char.IsAsciiLetter))
            numero = (numero * 26) + char.ToUpperInvariant(caractere) - 'A' + 1;
        return numero;
    }

    private static string CodigoAbaOriginal(string nomeAba) => nomeAba switch
    {
        "CONTROLE POR FORA" or "ControlePorFora" => "ControlePorFora",
        "PREJUIZOS PARA LANÇAR 2026" or "PrejuizosParaLancamento2026" => "PrejuizosParaLancamento2026",
        "PREJUÍZOS JÁ LANÇADOS" or "PrejuizosJaLancados" => "PrejuizosJaLancados",
        "JÁ ENCERRADOS" or "JaEncerrados" => "JaEncerrados",
        _ => throw new InvalidOperationException()
    };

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

    private static bool CaminhosIguais(string primeiro, string segundo)
    {
        var comparacao = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(Path.GetFullPath(primeiro), Path.GetFullPath(segundo), comparacao);
    }

    private static ResultadoExportacaoSelecaoPlanilha Falha(params string[] erros) =>
        new(false, null, null, 0, Array.AsReadOnly(erros));
}

public sealed record ResultadoExportacaoSelecaoPlanilha(
    bool Exportada,
    string? DigestManifestoSha256,
    string? EscopoSelecao,
    int QuantidadeOrigensFisicas,
    IReadOnlyList<string> Erros);
