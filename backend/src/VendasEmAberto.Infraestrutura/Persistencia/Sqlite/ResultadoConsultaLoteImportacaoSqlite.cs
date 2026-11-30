namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

public enum CodigoResultadoConsultaLoteImportacaoSqlite
{
    Encontrado,
    NaoEncontrado,
    CaminhoInvalido,
    LoteIdInvalido,
    BancoAusente,
    BancoOcupado,
    SchemaIncompativel,
    DadosPersistidosInvalidos,
    AcessoNegado,
    Cancelado,
    FalhaArmazenamento
}

public sealed record TotalResumoLoteImportacaoSqlite(
    string Escopo,
    string CodigoEscopo,
    long? LinhasOriginaisConferidas,
    long QuantidadeVendas,
    long QuantidadeParcelas,
    long QuantidadeRecebimentos,
    long TotalBaseCentavos,
    long TotalRecebidoDatadoCentavos,
    long TotalRecebidoSemDataCentavos,
    long TotalAcrescimosCentavos);

public sealed record LoteImportacaoConsultadoSqlite(
    string LoteId,
    string DigestSha256,
    int VersaoFormato,
    DateOnly DataReferencia,
    string IdentificadorVersaoOrigem,
    long RevisaoConfirmada,
    IReadOnlyList<TotalResumoLoteImportacaoSqlite> Totais,
    string? Finalidade = null,
    string? EscopoSelecao = null,
    string? HashFonteSha256 = null,
    string? DigestManifestoSha256 = null);

public sealed record ResultadoConsultaLoteImportacaoSqlite(
    CodigoResultadoConsultaLoteImportacaoSqlite Codigo,
    LoteImportacaoConsultadoSqlite? Lote = null)
{
    public bool Concluida => Codigo is CodigoResultadoConsultaLoteImportacaoSqlite.Encontrado or
        CodigoResultadoConsultaLoteImportacaoSqlite.NaoEncontrado;
}
