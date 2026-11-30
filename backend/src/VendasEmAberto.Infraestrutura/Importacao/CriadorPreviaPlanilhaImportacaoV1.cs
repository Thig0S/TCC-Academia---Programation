namespace VendasEmAberto.Infraestrutura.Importacao;

public static class CriadorPreviaPlanilhaImportacaoV1
{
    private static readonly IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> AvisosPadrao =
        Array.AsReadOnly(
        [
            new DiagnosticoPlanilhaImportacaoV1("completude-original-depende-de-conferencia-humana")
        ]);

    public static PreviaPlanilhaImportacaoV1 Criar(PlanilhaImportacaoV1 planilha)
    {
        ArgumentNullException.ThrowIfNull(planilha);
        var erros = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilha);
        var resumos = CalcularResumos(planilha);
        var metadados = LerMetadados(planilha);

        return new PreviaPlanilhaImportacaoV1(
            metadados.LoteId,
            metadados.DataReferencia,
            CanonicalizadorPlanilhaImportacaoV1.CalcularDigest(planilha),
            resumos,
            erros,
            AvisosPadrao);
    }

    private static IReadOnlyList<ResumoEscopoPreviaPlanilhaImportacaoV1> CalcularResumos(PlanilhaImportacaoV1 planilha)
    {
        var vendas = Linhas(planilha, "Vendas");
        var parcelas = Linhas(planilha, "Parcelas");
        var recebimentos = Linhas(planilha, "Recebimentos");
        var alocacoes = Linhas(planilha, "Alocacoes");
        (string Escopo, string Codigo, Func<LinhaPlanilhaImportacaoV1, bool> IncluirVenda)[] especificacoes =
        [
            ("Global", "GLOBAL", _ => true),
            .. ContratoPlanilhaImportacaoV1.AbasOriginais.Select(aba =>
                (Escopo: "Aba", Codigo: aba, IncluirVenda: new Func<LinhaPlanilhaImportacaoV1, bool>(
                    venda => string.Equals(Texto(venda, "origemAdministrativa"), aba, StringComparison.Ordinal)))),
            ("Status", "Ativo", venda => Texto(venda, "origemAdministrativa") is "ControlePorFora" or "JaEncerrados"),
            ("Status", "Prejuizo", venda => Texto(venda, "origemAdministrativa") is "PrejuizosParaLancamento2026" or "PrejuizosJaLancados")
        ];

        var resumos = especificacoes.Select(especificacao =>
        {
            var vendasEscopo = vendas.Where(especificacao.IncluirVenda).ToArray();
            var idsVenda = vendasEscopo
                .Select(venda => Texto(venda, "vendaOrigemId"))
                .Where(id => id is not null)
                .ToHashSet(StringComparer.Ordinal);
            var parcelasEscopo = especificacao.Escopo == "Global"
                ? parcelas
                : parcelas.Where(linha => Texto(linha, "vendaOrigemId") is { } id && idsVenda.Contains(id)).ToArray();
            var idsParcela = parcelasEscopo
                .Select(parcela => Texto(parcela, "parcelaOrigemId"))
                .Where(id => id is not null)
                .ToHashSet(StringComparer.Ordinal);
            var recebimentosEscopo = especificacao.Escopo == "Global"
                ? recebimentos
                : recebimentos.Where(linha => Texto(linha, "vendaOrigemId") is { } id && idsVenda.Contains(id)).ToArray();
            var alocacoesEscopo = alocacoes
                .Where(linha => Texto(linha, "parcelaOrigemId") is { } id && idsParcela.Contains(id))
                .ToArray();

            return new ResumoEscopoPreviaPlanilhaImportacaoV1(
                especificacao.Escopo,
                especificacao.Codigo,
                CalcularTotais(
                    vendasEscopo.Length,
                    parcelasEscopo,
                    recebimentosEscopo,
                    alocacoesEscopo));
        }).ToArray();

        return Array.AsReadOnly(resumos);
    }

    private static TotaisPreviaPlanilhaImportacaoV1 CalcularTotais(
        int quantidadeVendas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> parcelas,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> recebimentos,
        IReadOnlyList<LinhaPlanilhaImportacaoV1> alocacoes)
    {
        var valoresBasePorParcela = parcelas
            .Where(linha => Texto(linha, "parcelaOrigemId") is not null)
            .GroupBy(linha => Texto(linha, "parcelaOrigemId")!, StringComparer.Ordinal)
            .ToDictionary(
                grupo => grupo.Key,
                grupo => Decimal(grupo.First(), "valorBaseCentavos"),
                StringComparer.Ordinal);
        var acrescimos = 0m;

        foreach (var grupo in alocacoes
                     .Where(linha => Texto(linha, "parcelaOrigemId") is not null)
                     .GroupBy(linha => Texto(linha, "parcelaOrigemId")!, StringComparer.Ordinal))
        {
            if (valoresBasePorParcela.TryGetValue(grupo.Key, out var valorBase))
            {
                var totalAlocado = Somar(grupo.Select(linha => Decimal(linha, "valorRecebidoAlocadoCentavos")));
                acrescimos += Math.Max(0m, totalAlocado - valorBase);
            }
        }

        return new TotaisPreviaPlanilhaImportacaoV1(
            quantidadeVendas,
            (long)parcelas.Count,
            (long)recebimentos.Count,
            Somar(parcelas.Select(linha => Decimal(linha, "valorBaseCentavos"))),
            Somar(recebimentos
                .Where(linha => linha.Campos.GetValueOrDefault("data") is DateOnly)
                .Select(linha => Decimal(linha, "valorRecebidoCentavos"))),
            Somar(recebimentos
                .Where(linha => linha.Campos.GetValueOrDefault("data") is null)
                .Select(linha => Decimal(linha, "valorRecebidoCentavos"))),
            acrescimos);
    }

    private static (string? LoteId, DateOnly? DataReferencia) LerMetadados(PlanilhaImportacaoV1 planilha)
    {
        var primeiraLinha = Linhas(planilha, "Lote").FirstOrDefault();
        if (primeiraLinha is null)
        {
            return (null, null);
        }

        return (
            Texto(primeiraLinha, "loteId"),
            primeiraLinha.Campos.GetValueOrDefault("dataReferencia") is DateOnly data ? data : null);
    }

    private static IReadOnlyList<LinhaPlanilhaImportacaoV1> Linhas(PlanilhaImportacaoV1 planilha, string aba) =>
        planilha.Abas.TryGetValue(aba, out var linhas) ? linhas : [];

    private static string? Texto(LinhaPlanilhaImportacaoV1 linha, string coluna) =>
        linha.Campos.GetValueOrDefault(coluna) as string;

    private static decimal Decimal(LinhaPlanilhaImportacaoV1 linha, string coluna) =>
        linha.Campos.GetValueOrDefault(coluna) is long valor ? valor : 0m;

    private static decimal Somar(IEnumerable<decimal> valores) =>
        valores.Aggregate(0m, (total, valor) => total + valor);
}
