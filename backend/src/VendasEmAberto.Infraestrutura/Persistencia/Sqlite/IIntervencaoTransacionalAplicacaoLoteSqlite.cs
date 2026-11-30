using Microsoft.EntityFrameworkCore.Storage;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

/// <summary>
/// Seam interno para reproduzir falhas transacionais em testes com SQLite real.
/// Não faz parte do contrato de aplicação.
/// </summary>
internal interface IIntervencaoTransacionalAplicacaoLoteSqlite
{
    Task DepoisDeGravarVendasAsync(CancellationToken cancellationToken);

    Task ConfirmarAsync(
        IDbContextTransaction transacao,
        CancellationToken cancellationToken);
}
