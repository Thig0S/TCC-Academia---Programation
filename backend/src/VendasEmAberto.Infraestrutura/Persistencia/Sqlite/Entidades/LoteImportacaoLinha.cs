namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

internal sealed class LoteImportacaoLinha
{
    public string LoteId { get; set; } = string.Empty;

    public string DigestSha256 { get; set; } = string.Empty;

    public int VersaoFormato { get; set; }

    public DateOnly DataReferencia { get; set; }

    public string IdentificadorVersaoOrigem { get; set; } = string.Empty;

    public long RevisaoConfirmada { get; set; }

    public string? Finalidade { get; set; }

    public string? EscopoSelecao { get; set; }

    public string? HashFonteSha256 { get; set; }

    public string? DigestManifestoSha256 { get; set; }
}
