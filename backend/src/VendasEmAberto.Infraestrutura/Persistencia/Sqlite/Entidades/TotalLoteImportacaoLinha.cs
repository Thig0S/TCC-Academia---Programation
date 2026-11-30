namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

internal sealed class TotalLoteImportacaoLinha
{
    public string LoteId { get; set; } = string.Empty;

    public string Escopo { get; set; } = string.Empty;

    public string CodigoEscopo { get; set; } = string.Empty;

    public int? LinhasOriginaisConferidas { get; set; }

    public long QuantidadeVendas { get; set; }

    public long QuantidadeParcelas { get; set; }

    public long QuantidadeRecebimentos { get; set; }

    public long TotalBaseCentavos { get; set; }

    public long TotalRecebidoDatadoCentavos { get; set; }

    public long TotalRecebidoSemDataCentavos { get; set; }

    public long TotalAcrescimosCentavos { get; set; }
}
