using System.Security;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

/// <summary>
/// Lease cooperativo de processo para serializar o host e ferramentas locais
/// que alteram o mesmo banco SQLite.
/// </summary>
public sealed class LeaseBancoSqlite : IDisposable, IAsyncDisposable
{
    private FileStream? _stream;

    private LeaseBancoSqlite(FileStream stream)
    {
        _stream = stream;
    }

    /// <summary>
    /// Tenta adquirir o lease para o caminho absoluto normalizado do banco.
    /// Um retorno nulo significa que o lease está ocupado ou indisponível.
    /// </summary>
    public static LeaseBancoSqlite? TentarAdquirir(string caminhoAbsoluto)
    {
        if (!CaminhoBancoSqlite.TentarNormalizar(caminhoAbsoluto, out var caminho, out _))
        {
            return null;
        }

        var diretorio = Path.GetDirectoryName(caminho);
        var nomeArquivo = Path.GetFileName(caminho);
        if (string.IsNullOrEmpty(diretorio) || string.IsNullOrEmpty(nomeArquivo))
        {
            return null;
        }

        var caminhoLease = Path.Combine(diretorio, $".{nomeArquivo}.lease");
        try
        {
            var stream = new FileStream(
                caminhoLease,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 1,
                FileOptions.None);
            return new LeaseBancoSqlite(stream);
        }
        catch (Exception excecao) when (
            excecao is IOException
                or UnauthorizedAccessException
                or ArgumentException
                or NotSupportedException
                or SecurityException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _stream, null)?.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        var stream = Interlocked.Exchange(ref _stream, null);
        if (stream is not null)
        {
            await stream.DisposeAsync().ConfigureAwait(false);
        }
    }
}
