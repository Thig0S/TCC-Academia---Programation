namespace VendasEmAberto.Infraestrutura.Importacao;

internal sealed record LimitesLeituraPlanilhaImportacaoV1(
    long BytesArquivoComprimido,
    long BytesDescomprimidos,
    int LinhasDeDados,
    int CaracteresPorCelula)
{
    public static LimitesLeituraPlanilhaImportacaoV1 Padrao { get; } = new(
        20L * 1024 * 1024,
        200L * 1024 * 1024,
        100_000,
        32_000);
}
