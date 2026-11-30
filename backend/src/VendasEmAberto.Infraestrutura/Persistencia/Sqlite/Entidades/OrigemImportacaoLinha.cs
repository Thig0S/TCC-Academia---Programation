namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

internal sealed class OrigemImportacaoLinha
{
    public string LoteId { get; set; } = string.Empty;

    public string AbaOriginal { get; set; } = string.Empty;

    public int LinhaOriginal { get; set; }

    public string TipoRegistro { get; set; } = string.Empty;

    public string? VendaOrigemId { get; set; }

    public string? ParcelaOrigemId { get; set; }

    public string? RecebimentoOrigemId { get; set; }

    public string Decisao { get; set; } = string.Empty;

    public string? AbaCanonica { get; set; }

    public int? LinhaCanonica { get; set; }

    public string? JustificativaCodigo { get; set; }
}
