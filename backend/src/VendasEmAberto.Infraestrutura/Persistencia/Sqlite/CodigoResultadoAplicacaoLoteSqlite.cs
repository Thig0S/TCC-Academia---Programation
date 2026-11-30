namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

public enum CodigoResultadoAplicacaoLoteSqlite
{
    Aplicado,
    JaAplicado,
    ConfirmacaoInvalida,
    PreviaInvalida,
    CaminhoInvalido,
    BancoAusente,
    BackupInvalido,
    BackupNaoCorrespondeAoDestino,
    BancoOcupado,
    SchemaIncompativel,
    RevisaoDivergente,
    ConflitoLote,
    DestinoNaoVazio,
    LimiteRevisaoExcedido,
    CandidatoInvalido,
    ConfirmacaoIndeterminada,
    Cancelado,
    AcessoNegado,
    FalhaArmazenamento
}

public sealed record ResultadoAplicacaoLoteSqlite(
    CodigoResultadoAplicacaoLoteSqlite Codigo,
    long? RevisaoConfirmada = null)
{
    public bool Sucesso => (Codigo is CodigoResultadoAplicacaoLoteSqlite.Aplicado or
                               CodigoResultadoAplicacaoLoteSqlite.JaAplicado) &&
                           RevisaoConfirmada.HasValue;
}
