namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

internal sealed class VinculoOrigemImportacaoV2Linha
{
    public string LoteId { get; set; } = string.Empty;
    public string AbaOriginal { get; set; } = string.Empty;
    public int LinhaOriginal { get; set; }
    public string TipoRegistro { get; set; } = string.Empty;
    public string EntidadeOrigemId { get; set; } = string.Empty;
    public string Papel { get; set; } = string.Empty;
    public string AbaCanonica { get; set; } = string.Empty;
    public int LinhaCanonica { get; set; }
}
