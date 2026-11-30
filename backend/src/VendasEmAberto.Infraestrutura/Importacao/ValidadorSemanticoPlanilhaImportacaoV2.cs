using System.Globalization;

namespace VendasEmAberto.Infraestrutura.Importacao;

/// <summary>Valida os contratos e vínculos v2, mantendo as regras financeiras v1.</summary>
public static class ValidadorSemanticoPlanilhaImportacaoV2
{
    public static IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> Validar(
        PlanilhaImportacaoV2 planilha,
        ManifestoSelecaoPlanilhaV1 manifesto)
    {
        ArgumentNullException.ThrowIfNull(manifesto);
        var erros = Validar(planilha).ToList();
        var lote = Linhas(planilha, "Lote");
        if (lote.Any(linha => Texto(linha, "hashFonteSha256") != manifesto.HashFonteSha256 ||
                              Texto(linha, "digestManifestoSha256") != manifesto.DigestManifestoSha256) ||
            !string.Equals(manifesto.DigestManifestoSha256,
                ExportadorSelecaoPlanilha.CalcularDigestManifesto(manifesto with { DigestManifestoSha256 = string.Empty }),
                StringComparison.Ordinal))
        {
            erros.Add(new("manifesto-divergente", "Lote"));
        }

        var digestFinanceiro = ExportadorSelecaoPlanilha.CalcularDigestFinanceiro(
            Linhas(planilha, "Vendas"), Linhas(planilha, "Parcelas"),
            Linhas(planilha, "Recebimentos"), Linhas(planilha, "Alocacoes"));
        if (!string.Equals(digestFinanceiro, manifesto.DigestDadosFinanceirosSha256, StringComparison.Ordinal))
            erros.Add(new("dados-financeiros-divergentes-do-manifesto", "Lote"));

        var coordenadasEsperadas = manifesto.Linhas
            .Where(linha => linha.Classificacao is "Incluir" or "DuplicataConferida" or "NaoFinanceira")
            .Select(linha => (linha.AbaOriginal, linha.LinhaOriginal, linha.Classificacao))
            .ToHashSet();
        var coordenadasExportadas = Linhas(planilha, "Origens")
            .Select(linha => (Aba: Texto(linha, "abaOriginal"), Linha: Inteiro(linha, "linhaOriginal"), Decisao: Texto(linha, "decisao")))
            .Where(linha => linha.Aba is not null && linha.Linha.HasValue && linha.Decisao is not null)
            .Select(linha => (linha.Aba!, checked((int)linha.Linha!.Value), linha.Decisao!))
            .ToHashSet();
        if (!coordenadasEsperadas.SetEquals(coordenadasExportadas))
            erros.Add(new("origens-divergentes-do-manifesto", "Origens"));

        var idsIncluidos = new HashSet<(string Tipo, string Id)>(StringTupleComparer.Instance);
        foreach (var entidade in new[]
                 {
                     ("Venda", "Vendas", "vendaOrigemId"), ("Parcela", "Parcelas", "parcelaOrigemId"),
                     ("Recebimento", "Recebimentos", "recebimentoOrigemId")
                 })
        {
            foreach (var linha in Linhas(planilha, entidade.Item2))
                if (Texto(linha, entidade.Item3) is { } id) idsIncluidos.Add((entidade.Item1, id));
        }

        var vinculosEsperados = manifesto.Vinculos
            .Where(vinculo => idsIncluidos.Contains((vinculo.TipoRegistro, vinculo.EntidadeOrigemId)))
            .Select(vinculo => (
                Aba: CodigoAba(vinculo.AbaOriginal), vinculo.LinhaOriginal, vinculo.TipoRegistro,
                vinculo.EntidadeOrigemId, vinculo.Papel,
                AbaCanonica: CodigoAba(vinculo.AbaCanonica ?? vinculo.AbaOriginal),
                LinhaCanonica: vinculo.LinhaCanonica ?? vinculo.LinhaOriginal))
            .ToHashSet();
        var vinculosExportados = Linhas(planilha, "VinculosOrigens")
            .Select(linha => (
                Aba: Texto(linha, "abaOriginal"), LinhaOriginal: Inteiro(linha, "linhaOriginal"),
                TipoRegistro: Texto(linha, "tipoRegistro"), EntidadeOrigemId: Texto(linha, "entidadeOrigemId"),
                Papel: Texto(linha, "papel"), AbaCanonica: Texto(linha, "abaCanonica"),
                LinhaCanonica: Inteiro(linha, "linhaCanonica")))
            .Where(vinculo => vinculo.Aba is not null && vinculo.LinhaOriginal.HasValue && vinculo.TipoRegistro is not null &&
                              vinculo.EntidadeOrigemId is not null && vinculo.Papel is not null && vinculo.AbaCanonica is not null && vinculo.LinhaCanonica.HasValue)
            .Select(vinculo => (vinculo.Aba!, checked((int)vinculo.LinhaOriginal!.Value), vinculo.TipoRegistro!, vinculo.EntidadeOrigemId!,
                vinculo.Papel!, vinculo.AbaCanonica!, checked((int)vinculo.LinhaCanonica!.Value)))
            .ToHashSet();
        if (!vinculosEsperados.SetEquals(vinculosExportados))
            erros.Add(new("vinculos-divergentes-do-manifesto", "VinculosOrigens"));

        return Array.AsReadOnly(erros.Distinct().ToArray());
    }

    public static IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> Validar(PlanilhaImportacaoV2 planilha)
    {
        ArgumentNullException.ThrowIfNull(planilha);
        var erros = new List<DiagnosticoPlanilhaImportacaoV1>();
        var lotes = Linhas(planilha, "Lote");
        if (lotes.Count != ContratoPlanilhaImportacaoV2.EscoposResumo.Count)
        {
            erros.Add(new("resumo-conferencia-incompleto", "Lote"));
        }

        foreach (var lote in lotes)
        {
            if (Texto(lote, "finalidade") != "Avaliacao" || !ContratoPlanilhaImportacaoV2.EscopoValido(Texto(lote, "escopoSelecao") ?? string.Empty))
                erros.Add(new("metadados-v2-invalidos", "Lote", lote.NumeroLinha));
            if (!Sha256Valido(Texto(lote, "hashFonteSha256")) || !Sha256Valido(Texto(lote, "digestManifestoSha256")))
                erros.Add(new("identidade-v2-invalida", "Lote", lote.NumeroLinha));
        }

        foreach (var esperado in ContratoPlanilhaImportacaoV2.EscoposResumo)
        {
            if (lotes.Count(linha => Texto(linha, "escopoConferencia") == esperado.Escopo && Texto(linha, "codigoEscopo") == esperado.Codigo) != 1)
                erros.Add(new("escopo-conferencia-invalido", "Lote"));
        }

        var origens = Linhas(planilha, "Origens");
        var vinculos = Linhas(planilha, "VinculosOrigens");
        var coordenadas = new HashSet<(string Aba, long Linha)>();
        foreach (var origem in origens)
        {
            var aba = Texto(origem, "abaOriginal");
            var linha = Inteiro(origem, "linhaOriginal");
            var decisao = Texto(origem, "decisao");
            var motivo = Texto(origem, "justificativaCodigo");
            if (aba is null || !ContratoPlanilhaImportacaoV2.AbasOriginais.Contains(aba, StringComparer.Ordinal) ||
                linha is null || linha < 1 || linha > int.MaxValue || decisao is not ("Incluir" or "DuplicataConferida" or "NaoFinanceira"))
            {
                erros.Add(new("origem-v2-invalida", "Origens", origem.NumeroLinha));
                continue;
            }

            if (!coordenadas.Add((aba, linha.Value))) erros.Add(new("origem-coordenada-duplicada", "Origens", origem.NumeroLinha));
            if (decisao == "NaoFinanceira" && motivo is null) erros.Add(new("justificativa-origem-ausente", "Origens", origem.NumeroLinha));
            if (decisao != "NaoFinanceira" && motivo is not null) erros.Add(new("justificativa-origem-incompativel", "Origens", origem.NumeroLinha));
        }

        var origensPorCoordenada = origens.Where(linha => Texto(linha, "abaOriginal") is not null && Inteiro(linha, "linhaOriginal").HasValue)
            .GroupBy(linha => (Texto(linha, "abaOriginal")!, Inteiro(linha, "linhaOriginal")!.Value))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.First());
        var entidadePorTipoId = new HashSet<(string Tipo, string Id)>(StringTupleComparer.Instance);
        var canonicas = new Dictionary<(string Tipo, string Id), (string Aba, long Linha)>(StringTupleComparer.Instance);
        var vinculosCoordenada = new HashSet<(string Aba, long Linha, string Tipo, string Id, string Papel)>();
        foreach (var vinculo in vinculos)
        {
            var aba = Texto(vinculo, "abaOriginal");
            var linha = Inteiro(vinculo, "linhaOriginal");
            var tipo = Texto(vinculo, "tipoRegistro");
            var id = Texto(vinculo, "entidadeOrigemId");
            var papel = Texto(vinculo, "papel");
            var abaCanonica = Texto(vinculo, "abaCanonica");
            var linhaCanonica = Inteiro(vinculo, "linhaCanonica");
            if (aba is null || linha is null || tipo is not ("Venda" or "Parcela" or "Recebimento") ||
                string.IsNullOrWhiteSpace(id) || papel is not ("Canonica" or "Relacionada" or "Duplicata") ||
                !origensPorCoordenada.ContainsKey((aba, linha.Value)) || abaCanonica is null || linhaCanonica is null ||
                !origensPorCoordenada.ContainsKey((abaCanonica, linhaCanonica.Value)))
            {
                erros.Add(new("vinculo-origem-invalido", "VinculosOrigens", vinculo.NumeroLinha));
                continue;
            }

            if (!vinculosCoordenada.Add((aba, linha.Value, tipo, id!, papel!)))
                erros.Add(new("vinculo-origem-duplicado", "VinculosOrigens", vinculo.NumeroLinha));
            entidadePorTipoId.Add((tipo!, id!));
            var idsFinanceiros = LinhasFinanceirasPorTipo(planilha, tipo!).Select(linha => Texto(linha, ColunaId(tipo!)))
                .Where(valor => valor is not null).ToHashSet(StringComparer.Ordinal);
            if (!idsFinanceiros.Contains(id))
                erros.Add(new("origem-entidade-inexistente", "VinculosOrigens", vinculo.NumeroLinha));
            if (papel == "Canonica")
            {
                if (!canonicas.TryAdd((tipo!, id!), (aba!, linha.Value)))
                    erros.Add(new("vinculo-canonico-duplicado", "VinculosOrigens", vinculo.NumeroLinha));
                if (aba != abaCanonica || linha != linhaCanonica)
                    erros.Add(new("vinculo-canonico-divergente", "VinculosOrigens", vinculo.NumeroLinha));
            }
        }

        foreach (var vinculo in vinculos)
        {
            var tipo = Texto(vinculo, "tipoRegistro");
            var id = Texto(vinculo, "entidadeOrigemId");
            var papel = Texto(vinculo, "papel");
            if (tipo is null || id is null || papel is null) continue;
            if (!canonicas.TryGetValue((tipo, id), out var canonica))
            {
                erros.Add(new("vinculo-canonico-ausente", "VinculosOrigens", vinculo.NumeroLinha));
                continue;
            }

            if (papel != "Canonica" &&
                (Texto(vinculo, "abaCanonica") != canonica.Aba || Inteiro(vinculo, "linhaCanonica") != canonica.Linha))
                erros.Add(new("vinculo-canonico-divergente", "VinculosOrigens", vinculo.NumeroLinha));
        }

        ValidarCoberturaFinanceira(planilha, origensPorCoordenada, vinculos, entidadePorTipoId, erros);
        ValidarContagensFisicas(origens, lotes, erros);

        var errosFinanceiros = ValidadorSemanticoPlanilhaImportacaoV1.Validar(CriarModeloFinanceiroV1(planilha, origensPorCoordenada, vinculos));
        erros.AddRange(errosFinanceiros.Where(erro =>
            erro.Aba != "Origens" && erro.Codigo is not ("contagem-origem-ausente" or "contagem-origem-divergente")));
        return Array.AsReadOnly(erros.Distinct().ToArray());
    }

    internal static PlanilhaImportacaoV1 CriarModeloFinanceiroV1(
        PlanilhaImportacaoV2 planilha,
        IReadOnlyDictionary<(string Aba, long Linha), LinhaPlanilhaImportacaoV1> origens,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> vinculos)
    {
        var camposPorAba = new Dictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(StringComparer.Ordinal);
        var lotes = Linhas(planilha, "Lote").Select((linha, indice) =>
        {
            var campos = ContratoPlanilhaImportacaoV1.Abas[0].Colunas.ToDictionary(
                coluna => coluna.Nome,
                coluna => coluna.Nome == "versaoFormato" ? "1" : linha.Campos.GetValueOrDefault(coluna.Nome),
                StringComparer.Ordinal);
            return new LinhaPlanilhaImportacaoV1(indice + 2, campos);
        }).ToArray();
        camposPorAba["Lote"] = lotes;
        foreach (var aba in new[] { "Vendas", "Parcelas", "Recebimentos", "Alocacoes" })
            camposPorAba[aba] = Linhas(planilha, aba);

        var entities = new List<LinhaPlanilhaImportacaoV1>();
        var ordem = 0;
        foreach (var vinculo in vinculos.Where(item => Texto(item, "papel") == "Canonica"))
        {
            var aba = Texto(vinculo, "abaOriginal")!;
            var linha = Inteiro(vinculo, "linhaOriginal")!.Value;
            var entidade = (Texto(vinculo, "tipoRegistro")!, Texto(vinculo, "entidadeOrigemId")!);
            if (!origens.TryGetValue((aba, linha), out var origem)) continue;
            ordem++;
            entities.Add(new LinhaPlanilhaImportacaoV1(ordem + 2, new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["abaOriginal"] = aba,
                ["linhaOriginal"] = (long)(1_000_000 + ordem),
                ["tipoRegistro"] = entidade.Item1,
                ["vendaOrigemId"] = entidade.Item1 == "Venda" ? entidade.Item2 : EncontrarVendaId(planilha, entidade.Item1, entidade.Item2),
                ["parcelaOrigemId"] = entidade.Item1 == "Parcela" ? entidade.Item2 : null,
                ["recebimentoOrigemId"] = entidade.Item1 == "Recebimento" ? entidade.Item2 : null,
                ["decisao"] = "Incluir",
                ["abaCanonica"] = null,
                ["linhaCanonica"] = null,
                ["justificativaCodigo"] = null
            }));
        }

        foreach (var origem in origens.Values.Where(item => Texto(item, "decisao") == "NaoFinanceira"))
        {
            ordem++;
            entities.Add(new LinhaPlanilhaImportacaoV1(ordem + 2, new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["abaOriginal"] = Texto(origem, "abaOriginal"), ["linhaOriginal"] = (long)(1_000_000 + ordem),
                ["tipoRegistro"] = "Outro", ["vendaOrigemId"] = null, ["parcelaOrigemId"] = null,
                ["recebimentoOrigemId"] = null, ["decisao"] = "NaoFinanceira", ["abaCanonica"] = null,
                ["linhaCanonica"] = null, ["justificativaCodigo"] = Texto(origem, "justificativaCodigo") ?? "Outro"
            }));
        }

        var normalizedLotes = lotes.Select(linha =>
        {
            var escopo = Texto(linha, "escopoConferencia");
            var codigo = Texto(linha, "codigoEscopo");
            object? contagem = escopo == "Aba"
                // O modelo v1 interno exige contagem positiva em toda aba. O total
                // autoritativo v2 preserva zero; o sentinela não é persistido.
                ? Math.Max(1L, entities.LongCount(item => Texto(item, "abaOriginal") == codigo))
                : linha.Campos.GetValueOrDefault("linhasOriginaisConferidas");
            var campos = linha.Campos.ToDictionary(par => par.Key, par => par.Value, StringComparer.Ordinal);
            campos["linhasOriginaisConferidas"] = contagem;
            return new LinhaPlanilhaImportacaoV1(linha.NumeroLinha, campos);
        }).ToArray();
        camposPorAba["Lote"] = normalizedLotes;
        camposPorAba["Origens"] = entities;
        return new PlanilhaImportacaoV1(camposPorAba);
    }

    private static void ValidarCoberturaFinanceira(
        PlanilhaImportacaoV2 planilha,
        IReadOnlyDictionary<(string Aba, long Linha), LinhaPlanilhaImportacaoV1> origens,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> vinculos,
        IReadOnlySet<(string Tipo, string Id)> entidades,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        var financial = new[]
        {
            ("Venda", "Vendas", "vendaOrigemId"),
            ("Parcela", "Parcelas", "parcelaOrigemId"),
            ("Recebimento", "Recebimentos", "recebimentoOrigemId")
        };
        foreach (var (tipo, aba, idColuna) in financial)
        {
            foreach (var linha in Linhas(planilha, aba))
            {
                var id = Texto(linha, idColuna);
                if (id is null || !entidades.Contains((tipo, id)))
                    erros.Add(new("origem-inclusao-ausente", aba, linha.NumeroLinha, idColuna));
            }
        }

        foreach (var origem in origens.Values)
        {
            var chave = (Texto(origem, "abaOriginal")!, Inteiro(origem, "linhaOriginal")!.Value);
            var associados = vinculos.Where(vinculo => Texto(vinculo, "abaOriginal") == chave.Item1 && Inteiro(vinculo, "linhaOriginal") == chave.Item2).ToArray();
            var decisao = Texto(origem, "decisao");
            if (decisao == "Incluir" && associados.Length == 0)
                erros.Add(new("origem-inclusao-ausente", "Origens", origem.NumeroLinha));
            if (decisao == "NaoFinanceira" && associados.Length != 0)
                erros.Add(new("origem-nao-financeira-com-vinculo", "Origens", origem.NumeroLinha));
            if (decisao == "DuplicataConferida" && !associados.Any(item => Texto(item, "papel") == "Duplicata"))
                erros.Add(new("origem-duplicata-sem-vinculo", "Origens", origem.NumeroLinha));
            if (associados.Any(item => Texto(item, "papel") == "Duplicata") && decisao != "DuplicataConferida")
                erros.Add(new("origem-decisao-vinculo-divergente", "Origens", origem.NumeroLinha));
            if (associados.Any(item => Texto(item, "papel") == "Canonica") && decisao == "DuplicataConferida")
                erros.Add(new("origem-decisao-vinculo-divergente", "Origens", origem.NumeroLinha));
        }
    }

    private static void ValidarContagensFisicas(
        IReadOnlyList<LinhaPlanilhaImportacaoV1> origens,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> lotes,
        ICollection<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        foreach (var lote in lotes.Where(linha => Texto(linha, "escopoConferencia") == "Aba"))
        {
            var aba = Texto(lote, "codigoEscopo");
            var declarada = Inteiro(lote, "linhasOriginaisConferidas");
            var contada = origens.Where(origem => Texto(origem, "abaOriginal") == aba)
                .Select(origem => Inteiro(origem, "linhaOriginal")).Where(linha => linha.HasValue).Distinct().Count();
            if (declarada != contada) erros.Add(new("contagem-origem-divergente", "Lote", lote.NumeroLinha, "linhasOriginaisConferidas"));
        }
    }

    private static string? EncontrarVendaId(PlanilhaImportacaoV2 planilha, string tipo, string id)
    {
        var aba = tipo == "Parcela" ? "Parcelas" : "Recebimentos";
        var coluna = tipo == "Parcela" ? "parcelaOrigemId" : "recebimentoOrigemId";
        return Linhas(planilha, aba).SingleOrDefault(linha => Texto(linha, coluna) == id) is { } entidade
            ? Texto(entidade, "vendaOrigemId")
            : null;
    }

    private static IReadOnlyList<LinhaPlanilhaImportacaoV1> LinhasFinanceirasPorTipo(PlanilhaImportacaoV2 planilha, string tipo) =>
        Linhas(planilha, tipo switch
        {
            "Venda" => "Vendas",
            "Parcela" => "Parcelas",
            "Recebimento" => "Recebimentos",
            _ => throw new ArgumentOutOfRangeException(nameof(tipo))
        });

    private static string ColunaId(string tipo) => tipo switch
    {
        "Venda" => "vendaOrigemId",
        "Parcela" => "parcelaOrigemId",
        "Recebimento" => "recebimentoOrigemId",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo))
    };

    private static string CodigoAba(string nome) => nome switch
    {
        "CONTROLE POR FORA" => "ControlePorFora",
        "PREJUIZOS PARA LANÇAR 2026" => "PrejuizosParaLancamento2026",
        "PREJUÍZOS JÁ LANÇADOS" => "PrejuizosJaLancados",
        "JÁ ENCERRADOS" => "JaEncerrados",
        _ => nome
    };

    private static bool Sha256Valido(string? valor) => valueIsHex(valor) && valor!.Length == 64;
    private static bool valueIsHex(string? value) => value is not null && value.All(Uri.IsHexDigit);
    private static string? Texto(LinhaPlanilhaImportacaoV1 linha, string campo) => linha.Campos.GetValueOrDefault(campo) as string;
    private static long? Inteiro(LinhaPlanilhaImportacaoV1 linha, string campo) => linha.Campos.GetValueOrDefault(campo) is long value ? value : null;
    private static IReadOnlyList<LinhaPlanilhaImportacaoV1> Linhas(PlanilhaImportacaoV2 planilha, string aba) => planilha.Abas.GetValueOrDefault(aba) ?? [];

    private sealed class StringTupleComparer : IEqualityComparer<(string Tipo, string Id)>
    {
        public static StringTupleComparer Instance { get; } = new();
        public bool Equals((string Tipo, string Id) x, (string Tipo, string Id) y) => x.Tipo == y.Tipo && x.Id == y.Id;
        public int GetHashCode((string Tipo, string Id) obj) => HashCode.Combine(StringComparer.Ordinal.GetHashCode(obj.Tipo), StringComparer.Ordinal.GetHashCode(obj.Id));
    }
}
