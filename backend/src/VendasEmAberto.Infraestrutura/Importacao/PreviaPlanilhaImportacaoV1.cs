namespace VendasEmAberto.Infraestrutura.Importacao;

public sealed record TotaisPreviaPlanilhaImportacaoV1(
    long QuantidadeVendas,
    long QuantidadeParcelas,
    long QuantidadeRecebimentos,
    decimal TotalBaseCentavos,
    decimal TotalRecebidoDatadoCentavos,
    decimal TotalRecebidoSemDataCentavos,
    decimal TotalAcrescimosCentavos);

public sealed record ResumoEscopoPreviaPlanilhaImportacaoV1(
    string Escopo,
    string CodigoEscopo,
    TotaisPreviaPlanilhaImportacaoV1 Totais);

public sealed class PreviaPlanilhaImportacaoV1
{
    internal PreviaPlanilhaImportacaoV1(
        string? loteId,
        DateOnly? dataReferencia,
        string digestSha256,
        IEnumerable<ResumoEscopoPreviaPlanilhaImportacaoV1> resumos,
        IEnumerable<DiagnosticoPlanilhaImportacaoV1> erros,
        IEnumerable<DiagnosticoPlanilhaImportacaoV1> avisos)
    {
        LoteId = loteId;
        DataReferencia = dataReferencia;
        DigestSha256 = digestSha256;
        Resumos = Array.AsReadOnly(resumos.ToArray());
        Totais = Resumos.First(resumo => resumo.Escopo == "Global").Totais;
        Erros = Array.AsReadOnly(erros.ToArray());
        Avisos = Array.AsReadOnly(avisos.ToArray());
    }

    public string? LoteId { get; }

    public DateOnly? DataReferencia { get; }

    public string DigestSha256 { get; }

    public IReadOnlyList<ResumoEscopoPreviaPlanilhaImportacaoV1> Resumos { get; }

    public TotaisPreviaPlanilhaImportacaoV1 Totais { get; }

    public IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> Erros { get; }

    public IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> Avisos { get; }

    public bool PodeAplicar => Erros.Count == 0;
}
