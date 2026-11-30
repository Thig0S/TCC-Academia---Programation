namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

public enum CodigoResultadoBackupSqlite
{
    Criado,
    Verificado,
    CaminhoInvalido,
    OrigemAusente,
    DestinoExistente,
    BancoOcupado,
    SchemaIncompativel,
    OrigemInvalida,
    BackupInvalido,
    AcessoNegado,
    FalhaArmazenamento
}

public sealed record ResultadoBackupSqlite(CodigoResultadoBackupSqlite Codigo)
{
    public bool Sucesso => Codigo is CodigoResultadoBackupSqlite.Criado or CodigoResultadoBackupSqlite.Verificado;
}
