namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

public enum CodigoResultadoRestauracaoSqlite
{
    Restaurado,
    ConfirmacaoObrigatoria,
    CaminhoInvalido,
    BackupAusente,
    DestinoAusente,
    DestinosIguais,
    BancoOcupado,
    BackupInvalido,
    DestinoIncompativel,
    ConexoesOuArquivosAuxiliaresAtivos,
    AcessoNegado,
    FalhaPublicacao,
    ConfirmacaoIndeterminada,
    Cancelado,
    FalhaArmazenamento
}

public sealed record ResultadoRestauracaoSqlite(
    CodigoResultadoRestauracaoSqlite Codigo,
    string? NomeSalvaguarda = null)
{
    public bool Sucesso => Codigo == CodigoResultadoRestauracaoSqlite.Restaurado;
}
