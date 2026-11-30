namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

public enum CodigoResultadoAplicacaoLoteSqlite
{
    Aplicado,
    ConfirmacaoInvalida,
    PreviaInvalida,
    CaminhoInvalido,
    BancoAusente,
    BackupInvalido,
    BackupNaoCorrespondeAoDestino,
    BancoOcupado,
    SchemaIncompativel,
    RevisaoDivergente,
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
    public bool Sucesso => Codigo == CodigoResultadoAplicacaoLoteSqlite.Aplicado &&
                           RevisaoConfirmada.HasValue;
}
