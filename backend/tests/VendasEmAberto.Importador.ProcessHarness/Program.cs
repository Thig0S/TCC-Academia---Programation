using Microsoft.EntityFrameworkCore.Storage;
using VendasEmAberto.Infraestrutura.Composicao;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

return await new ExecutorImportador(
        static () => new AplicadorLoteImportacaoSqlite(
            new BackupBancoSqlite(),
            new GeradorIdentificadoresGuid(),
            new ConfirmacaoIndeterminadaSintetica()))
    .ExecutarComProtecaoAsync(args);

internal sealed class ConfirmacaoIndeterminadaSintetica : IIntervencaoTransacionalAplicacaoLoteSqlite
{
    public Task DepoisDeGravarVendasAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task ConfirmarAsync(
        IDbContextTransaction transacao,
        CancellationToken cancellationToken)
    {
        await transacao.CommitAsync(cancellationToken);
        throw new IOException("Resposta de confirmação perdida em teste sintético.");
    }
}
