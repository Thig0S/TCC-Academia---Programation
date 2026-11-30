namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

internal sealed class OrigemFisicaImportacaoV2Linha
{
    public string LoteId { get; set; } = string.Empty;
    public string AbaOriginal { get; set; } = string.Empty;
    public int LinhaOriginal { get; set; }
    public string Decisao { get; set; } = string.Empty;
    public string? JustificativaCodigo { get; set; }
}
