namespace VendasEmAberto.Infraestrutura.Importacao;

/// <summary>
/// Contrato estrutural do XLSX padronizado v2. A semântica das linhas é validada
/// pelo validador da versão; esta descrição fixa nomes, ordem e tipos das colunas.
/// </summary>
public static class ContratoPlanilhaImportacaoV2
{
    public const string Versao = "2";

    public static IReadOnlyList<(string Escopo, string Codigo)> EscoposResumo { get; } = Array.AsReadOnly(
    [
        ("Global", "GLOBAL"),
        ("Aba", "ControlePorFora"),
        ("Aba", "PrejuizosParaLancamento2026"),
        ("Aba", "PrejuizosJaLancados"),
        ("Aba", "JaEncerrados"),
        ("Status", "Ativo"),
        ("Status", "Prejuizo")
    ]);

    public static IReadOnlyList<AbaPlanilhaImportacao> Abas { get; } = Array.AsReadOnly(
    [
        new AbaPlanilhaImportacao(
            "Lote",
            [
                ..ContratoPlanilhaImportacaoV1.Abas[0].Colunas.Select(coluna => coluna.Nome == "linhasOriginaisConferidas"
                    ? coluna with { Tipo = "inteiro nao negativo ou vazio", ValorMinimo = 0 }
                    : coluna),
                new("finalidade", "codigo: Avaliacao", true),
                new("escopoSelecao", "codigo: Parcial|Integral", true),
                new("hashFonteSha256", "texto hexadecimal SHA-256", true),
                new("digestManifestoSha256", "texto hexadecimal SHA-256", true)
            ]),
        ..ContratoPlanilhaImportacaoV1.Abas.Skip(1).Take(4),
        new AbaPlanilhaImportacao(
            "Origens",
            [
                new("abaOriginal", "codigo de aba original", true),
                new("linhaOriginal", "inteiro positivo", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("decisao", "codigo: Incluir|DuplicataConferida|NaoFinanceira", true),
                new("justificativaCodigo", "codigo ou vazio", false)
            ]),
        new AbaPlanilhaImportacao(
            "VinculosOrigens",
            [
                new("abaOriginal", "codigo de aba original", true),
                new("linhaOriginal", "inteiro positivo", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("tipoRegistro", "codigo: Venda|Parcela|Recebimento", true),
                new("entidadeOrigemId", "texto opaco", true),
                new("papel", "codigo: Canonica|Relacionada|Duplicata", true),
                new("abaCanonica", "codigo de aba original", true),
                new("linhaCanonica", "inteiro positivo", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1)
            ])
    ]);

    public static IReadOnlyList<string> AbasOriginais => ContratoPlanilhaImportacaoV1.AbasOriginais;

    public static bool EscopoValido(string escopoSelecao) =>
        escopoSelecao is "Parcial" or "Integral";

    public static bool PermiteAvaliar(int quantidadeVendas) => quantidadeVendas > 0;

    public static int ContarOrigensFisicas(IEnumerable<OrigemFisicaPlanilhaV2> origens) =>
        origens.Select(origem => (origem.AbaOriginal, origem.LinhaOriginal)).Distinct().Count();
}

public sealed record OrigemFisicaPlanilhaV2(string AbaOriginal, int LinhaOriginal);

public sealed record ManifestoSelecaoPlanilhaV1(
    string VersaoManifesto,
    string PacoteId,
    string EscopoSelecao,
    string HashFonteSha256,
    DateOnly DataReferencia,
    string DigestDadosFinanceirosSha256,
    IReadOnlyList<CandidatoManifestoSelecaoPlanilhaV1> Candidatos,
    IReadOnlyList<LinhaManifestoSelecaoPlanilhaV1> Linhas,
    IReadOnlyList<VinculoOrigemPlanilhaV1> Vinculos,
    IReadOnlyList<ResumoManifestoSelecaoPlanilhaV1> Resumos,
    string DigestManifestoSha256);

public sealed record CandidatoManifestoSelecaoPlanilhaV1(
    string CandidatoId,
    string Decisao,
    string? MotivoCodigo,
    string? VendaOrigemId);

public sealed record LinhaManifestoSelecaoPlanilhaV1(
    string AbaOriginal,
    int LinhaOriginal,
    string Classificacao,
    string? CandidatoId,
    string? MotivoCodigo);

public sealed record ResumoManifestoSelecaoPlanilhaV1(
    string EscopoConferencia,
    string CodigoEscopo,
    int? LinhasOriginaisConferidas,
    int QuantidadeVendas,
    int QuantidadeParcelas,
    int QuantidadeRecebimentos,
    long TotalBaseCentavos,
    long TotalRecebidoDatadoCentavos,
    long TotalRecebidoSemDataCentavos,
    long TotalAcrescimosCentavos);

public sealed record TrabalhoRevisaoPlanilhaV1(
    string VersaoTrabalho,
    string HashFonteSha256,
    DateOnly DataReferencia,
    string PacoteId,
    IReadOnlyList<CandidatoRevisaoPlanilhaV1> Candidatos,
    IReadOnlyList<LinhaManifestoSelecaoPlanilhaV1> Linhas,
    IReadOnlyList<VinculoOrigemPlanilhaV1> Vinculos);

public sealed record CandidatoRevisaoPlanilhaV1(
    string CandidatoId,
    string Decisao,
    string? MotivoCodigo,
    string? VendaOrigemId);

public sealed record VinculoOrigemPlanilhaV1(
    string AbaOriginal,
    int LinhaOriginal,
    string TipoRegistro,
    string EntidadeOrigemId,
    string Papel,
    string? AbaCanonica,
    int? LinhaCanonica);
