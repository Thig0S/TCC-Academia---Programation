namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

internal sealed class MapeamentoOrigemLinha
{
    public string LoteId { get; set; } = string.Empty;

    public string IdOrigem { get; set; } = string.Empty;

    public TipoIdentificadorPersistido TipoRegistro { get; set; }

    public string IdInterno { get; set; } = string.Empty;
}
