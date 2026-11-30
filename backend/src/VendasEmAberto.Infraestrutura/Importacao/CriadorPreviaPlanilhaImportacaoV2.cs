namespace VendasEmAberto.Infraestrutura.Importacao;

public static class CriadorPreviaPlanilhaImportacaoV2
{
    public static PreviaPlanilhaImportacaoV2 Criar(PlanilhaImportacaoV2 planilha, ManifestoSelecaoPlanilhaV1 manifesto)
    {
        ArgumentNullException.ThrowIfNull(planilha);
        ArgumentNullException.ThrowIfNull(manifesto);
        var erros = ValidadorSemanticoPlanilhaImportacaoV2.Validar(planilha, manifesto);
        var normalizada = ValidadorSemanticoPlanilhaImportacaoV2.CriarModeloFinanceiroV1(
            planilha,
            (planilha.Abas.GetValueOrDefault("Origens") ?? []).Where(linha =>
                    linha.Campos.GetValueOrDefault("abaOriginal") is string && linha.Campos.GetValueOrDefault("linhaOriginal") is long)
                .ToDictionary(linha => ((string)linha.Campos["abaOriginal"]!, (long)linha.Campos["linhaOriginal"]!),
                    linha => linha),
            planilha.Abas.GetValueOrDefault("VinculosOrigens") ?? []);
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(normalizada);
        var lote = planilha.Abas.GetValueOrDefault("Lote")?.FirstOrDefault();
        return new PreviaPlanilhaImportacaoV2(
            lote?.Campos.GetValueOrDefault("loteId") as string,
            lote?.Campos.GetValueOrDefault("dataReferencia") is DateOnly data ? data : null,
            CanonicalizadorPlanilhaImportacaoV2.CalcularDigest(planilha),
            previa.Resumos,
            erros,
            previa.Avisos);
    }
}

public sealed record PreviaPlanilhaImportacaoV2(
    string? LoteId,
    DateOnly? DataReferencia,
    string DigestSha256,
    IReadOnlyList<ResumoEscopoPreviaPlanilhaImportacaoV1> Resumos,
    IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> Erros,
    IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> Avisos)
{
    public bool PodeAplicar => Erros.Count == 0 && LoteId is not null && DataReferencia.HasValue;
}
