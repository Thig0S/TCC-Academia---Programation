using System.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

/// <summary>
/// Cria e verifica backups locais de SQLite sem aplicar migrations.
/// </summary>
public sealed class BackupBancoSqlite
{
    public async Task<ResultadoBackupSqlite> CriarAsync(
        string caminhoOrigemAbsoluto,
        string caminhoDestinoAbsoluto,
        CancellationToken cancellationToken = default)
    {
        if (!CaminhoBancoSqlite.TentarNormalizar(caminhoOrigemAbsoluto, out var origem, out _) ||
            !CaminhoBancoSqlite.TentarNormalizar(caminhoDestinoAbsoluto, out var destino, out _))
        {
            return Resultado(CodigoResultadoBackupSqlite.CaminhoInvalido);
        }

        if (CaminhosIguais(origem, destino))
        {
            return Resultado(CodigoResultadoBackupSqlite.DestinoExistente);
        }

        var diretorioDestino = Path.GetDirectoryName(destino);
        var nomeDestino = Path.GetFileName(destino);
        if (string.IsNullOrEmpty(diretorioDestino) ||
            string.IsNullOrEmpty(nomeDestino) ||
            !Directory.Exists(diretorioDestino))
        {
            return Resultado(CodigoResultadoBackupSqlite.CaminhoInvalido);
        }

        if (Directory.Exists(destino) || File.Exists(destino))
        {
            return Resultado(CodigoResultadoBackupSqlite.DestinoExistente);
        }

        if (!File.Exists(origem) || Directory.Exists(origem))
        {
            return Resultado(CodigoResultadoBackupSqlite.OrigemAusente);
        }

        var lease = LeaseBancoSqlite.TentarAdquirir(origem);
        if (lease is null)
        {
            return Resultado(CodigoResultadoBackupSqlite.BancoOcupado);
        }

        await using (lease)
        {
            var estadoOrigem = await VerificarArquivoSeguroAsync(origem, backup: false, cancellationToken);
            if (estadoOrigem != CodigoResultadoBackupSqlite.Verificado)
            {
                return Resultado(estadoOrigem);
            }

            var caminhoTemporario = Path.Combine(
                diretorioDestino,
                $".{nomeDestino}.{Guid.NewGuid():N}.backup-tmp");
            var temporarioProprioCriado = false;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (new FileStream(
                    caminhoTemporario,
                    FileMode.CreateNew,
                    FileAccess.ReadWrite,
                    FileShare.None))
                {
                    temporarioProprioCriado = true;
                }

                await CopiarBancoAsync(origem, caminhoTemporario, cancellationToken);

                var estadoCandidato = await VerificarArquivoSeguroAsync(
                    caminhoTemporario,
                    backup: true,
                    cancellationToken);
                if (estadoCandidato != CodigoResultadoBackupSqlite.Verificado)
                {
                    return Resultado(estadoCandidato);
                }

                if (!await ConteudoEquivalenteAsync(origem, caminhoTemporario, cancellationToken))
                {
                    return Resultado(CodigoResultadoBackupSqlite.BackupInvalido);
                }

                cancellationToken.ThrowIfCancellationRequested();
                File.Move(caminhoTemporario, destino, overwrite: false);
                return Resultado(CodigoResultadoBackupSqlite.Criado);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (SqliteException excecao) when (EhBancoOcupado(excecao))
            {
                return Resultado(CodigoResultadoBackupSqlite.BancoOcupado);
            }
            catch (SqliteException excecao) when (EhAcessoNegado(excecao))
            {
                return Resultado(CodigoResultadoBackupSqlite.AcessoNegado);
            }
            catch (SqliteException)
            {
                return Resultado(CodigoResultadoBackupSqlite.BackupInvalido);
            }
            catch (UnauthorizedAccessException)
            {
                return Resultado(CodigoResultadoBackupSqlite.AcessoNegado);
            }
            catch (IOException)
            {
                return File.Exists(destino) || Directory.Exists(destino)
                    ? Resultado(CodigoResultadoBackupSqlite.DestinoExistente)
                    : Resultado(CodigoResultadoBackupSqlite.FalhaArmazenamento);
            }
            catch (ArgumentException)
            {
                return Resultado(CodigoResultadoBackupSqlite.CaminhoInvalido);
            }
            catch (NotSupportedException)
            {
                return Resultado(CodigoResultadoBackupSqlite.CaminhoInvalido);
            }
            catch (SecurityException)
            {
                return Resultado(CodigoResultadoBackupSqlite.AcessoNegado);
            }
            finally
            {
                if (temporarioProprioCriado)
                {
                    ExcluirTemporariosProprios(caminhoTemporario);
                }
            }
        }
    }

    public async Task<ResultadoBackupSqlite> VerificarAsync(
        string caminhoBackupAbsoluto,
        CancellationToken cancellationToken = default)
    {
        if (!CaminhoBancoSqlite.TentarNormalizar(caminhoBackupAbsoluto, out var backup, out _))
        {
            return Resultado(CodigoResultadoBackupSqlite.CaminhoInvalido);
        }

        if (!File.Exists(backup) || Directory.Exists(backup))
        {
            return Resultado(CodigoResultadoBackupSqlite.OrigemAusente);
        }

        try
        {
            return Resultado(await VerificarArquivoSeguroAsync(backup, backup: true, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SqliteException excecao) when (EhBancoOcupado(excecao))
        {
            return Resultado(CodigoResultadoBackupSqlite.BancoOcupado);
        }
        catch (SqliteException excecao) when (EhAcessoNegado(excecao))
        {
            return Resultado(CodigoResultadoBackupSqlite.AcessoNegado);
        }
        catch (SqliteException)
        {
            return Resultado(CodigoResultadoBackupSqlite.BackupInvalido);
        }
        catch (UnauthorizedAccessException)
        {
            return Resultado(CodigoResultadoBackupSqlite.AcessoNegado);
        }
        catch (IOException)
        {
            return Resultado(CodigoResultadoBackupSqlite.BackupInvalido);
        }
        catch (ArgumentException)
        {
            return Resultado(CodigoResultadoBackupSqlite.CaminhoInvalido);
        }
        catch (NotSupportedException)
        {
            return Resultado(CodigoResultadoBackupSqlite.CaminhoInvalido);
        }
        catch (SecurityException)
        {
            return Resultado(CodigoResultadoBackupSqlite.AcessoNegado);
        }
    }

    internal static async Task<CodigoResultadoBackupSqlite> VerificarArquivoSeguroAsync(
        string caminho,
        bool backup,
        CancellationToken cancellationToken)
    {
        try
        {
            return await VerificarArquivoAsync(caminho, backup, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SqliteException excecao) when (EhBancoOcupado(excecao))
        {
            return CodigoResultadoBackupSqlite.BancoOcupado;
        }
        catch (SqliteException excecao) when (EhAcessoNegado(excecao))
        {
            return CodigoResultadoBackupSqlite.AcessoNegado;
        }
        catch (SqliteException)
        {
            return backup
                ? CodigoResultadoBackupSqlite.BackupInvalido
                : CodigoResultadoBackupSqlite.SchemaIncompativel;
        }
        catch (UnauthorizedAccessException)
        {
            return CodigoResultadoBackupSqlite.AcessoNegado;
        }
        catch (IOException)
        {
            return backup
                ? CodigoResultadoBackupSqlite.BackupInvalido
                : CodigoResultadoBackupSqlite.FalhaArmazenamento;
        }
        catch (ArgumentException)
        {
            return CodigoResultadoBackupSqlite.CaminhoInvalido;
        }
        catch (NotSupportedException)
        {
            return CodigoResultadoBackupSqlite.CaminhoInvalido;
        }
        catch (SecurityException)
        {
            return CodigoResultadoBackupSqlite.AcessoNegado;
        }
    }

    private static async Task<CodigoResultadoBackupSqlite> VerificarArquivoAsync(
        string caminho,
        bool backup,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(caminho) || new FileInfo(caminho).Length == 0)
        {
            return backup
                ? CodigoResultadoBackupSqlite.BackupInvalido
                : CodigoResultadoBackupSqlite.SchemaIncompativel;
        }

        await using var contexto = new VendasDbContext(
            CriarOpcoesContextoSomenteLeitura(caminho));
        var schema = await InspecionadorSchemaSqlite.InspecionarAsync(
            contexto,
            caminho,
            contexto.Database.GetMigrations().ToArray(),
            cancellationToken,
            SqliteOpenMode.ReadOnly);
        if (schema is not (EstadoSchemaSqlite.Atual or EstadoSchemaSqlite.MigracoesPendentes))
        {
            return backup
                ? CodigoResultadoBackupSqlite.BackupInvalido
                : CodigoResultadoBackupSqlite.SchemaIncompativel;
        }

        await using var conexao = new SqliteConnection(
            OpcoesVendasDbContext.CriarStringConexao(caminho, SqliteOpenMode.ReadOnly));
        await conexao.OpenAsync(cancellationToken);

        if (!await IntegridadeValidaAsync(conexao, cancellationToken) ||
            await HaViolacaoChaveEstrangeiraAsync(conexao, cancellationToken))
        {
            return backup
                ? CodigoResultadoBackupSqlite.BackupInvalido
                : CodigoResultadoBackupSqlite.OrigemInvalida;
        }

        if (!await EstadoRevisaoValidoAsync(conexao, cancellationToken))
        {
            return backup
                ? CodigoResultadoBackupSqlite.BackupInvalido
                : CodigoResultadoBackupSqlite.OrigemInvalida;
        }

        return CodigoResultadoBackupSqlite.Verificado;
    }

    internal static async Task CopiarBancoAsync(
        string origem,
        string destino,
        CancellationToken cancellationToken)
    {
        await using var conexaoOrigem = new SqliteConnection(
            OpcoesVendasDbContext.CriarStringConexao(origem, SqliteOpenMode.ReadOnly));
        await using var conexaoDestino = new SqliteConnection(
            OpcoesVendasDbContext.CriarStringConexao(destino, SqliteOpenMode.ReadWrite));
        await conexaoOrigem.OpenAsync(cancellationToken);
        await conexaoDestino.OpenAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        conexaoOrigem.BackupDatabase(conexaoDestino);
        cancellationToken.ThrowIfCancellationRequested();
    }

    internal static async Task<bool> ConteudoEquivalenteAsync(
        string origem,
        string backup,
        CancellationToken cancellationToken)
    {
        await using var conexaoOrigem = new SqliteConnection(
            OpcoesVendasDbContext.CriarStringConexao(origem, SqliteOpenMode.ReadOnly));
        await using var conexaoBackup = new SqliteConnection(
            OpcoesVendasDbContext.CriarStringConexao(backup, SqliteOpenMode.ReadOnly));
        await conexaoOrigem.OpenAsync(cancellationToken);
        await conexaoBackup.OpenAsync(cancellationToken);

        var objetosOrigem = await ConsultarObjetosAsync(conexaoOrigem, cancellationToken);
        var objetosBackup = await ConsultarObjetosAsync(conexaoBackup, cancellationToken);
        if (!objetosOrigem.SequenceEqual(objetosBackup))
        {
            return false;
        }

        foreach (var tabela in objetosOrigem
            .Where(objeto => string.Equals(objeto.Tipo, "table", StringComparison.Ordinal))
            .Select(objeto => objeto.Nome))
        {
            if (!await LinhasIguaisAsync(conexaoOrigem, conexaoBackup, tabela, cancellationToken))
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<IReadOnlyList<ObjetoSqlite>> ConsultarObjetosAsync(
        SqliteConnection conexao,
        CancellationToken cancellationToken)
    {
        await using var comando = conexao.CreateCommand();
        comando.CommandText = """
            SELECT type, name, tbl_name, sql
            FROM sqlite_master
            WHERE substr(name, 1, 7) <> 'sqlite_'
            ORDER BY type, name;
            """;
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        var objetos = new List<ObjetoSqlite>();
        while (await leitor.ReadAsync(cancellationToken))
        {
            objetos.Add(new ObjetoSqlite(
                leitor.GetString(0),
                leitor.GetString(1),
                leitor.GetString(2),
                leitor.IsDBNull(3) ? null : leitor.GetString(3)));
        }

        return objetos;
    }

    private static async Task<bool> LinhasIguaisAsync(
        SqliteConnection origem,
        SqliteConnection backup,
        string tabela,
        CancellationToken cancellationToken)
    {
        var colunas = await ConsultarColunasAsync(origem, tabela, cancellationToken);
        if (colunas.Count == 0)
        {
            return false;
        }

        var nomeTabela = DelimitarIdentificador(tabela);
        var ordenacao = string.Join(", ", colunas.Select(DelimitarIdentificador)
            .Select(coluna => $"{coluna} COLLATE BINARY"));
        await using var comandoOrigem = origem.CreateCommand();
        comandoOrigem.CommandText = $"SELECT * FROM {nomeTabela} ORDER BY {ordenacao};";
        await using var comandoBackup = backup.CreateCommand();
        comandoBackup.CommandText = $"SELECT * FROM {nomeTabela} ORDER BY {ordenacao};";
        await using var leitorOrigem = await comandoOrigem.ExecuteReaderAsync(cancellationToken);
        await using var leitorBackup = await comandoBackup.ExecuteReaderAsync(cancellationToken);

        while (await leitorOrigem.ReadAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await leitorBackup.ReadAsync(cancellationToken) ||
                leitorOrigem.FieldCount != leitorBackup.FieldCount)
            {
                return false;
            }

            for (var indice = 0; indice < leitorOrigem.FieldCount; indice++)
            {
                if (!ValoresIguais(leitorOrigem.GetValue(indice), leitorBackup.GetValue(indice)))
                {
                    return false;
                }
            }
        }

        return !await leitorBackup.ReadAsync(cancellationToken);
    }

    private static async Task<IReadOnlyList<string>> ConsultarColunasAsync(
        SqliteConnection conexao,
        string tabela,
        CancellationToken cancellationToken)
    {
        await using var comando = conexao.CreateCommand();
        comando.CommandText = $"PRAGMA table_info({DelimitarIdentificador(tabela)});";
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        var colunas = new List<string>();
        while (await leitor.ReadAsync(cancellationToken))
        {
            colunas.Add(leitor.GetString(1));
        }

        return colunas;
    }

    private static async Task<bool> IntegridadeValidaAsync(
        SqliteConnection conexao,
        CancellationToken cancellationToken)
    {
        await using var comando = conexao.CreateCommand();
        comando.CommandText = "PRAGMA integrity_check;";
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await leitor.ReadAsync(cancellationToken) ||
            !string.Equals(leitor.GetString(0), "ok", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !await leitor.ReadAsync(cancellationToken);
    }

    private static async Task<bool> HaViolacaoChaveEstrangeiraAsync(
        SqliteConnection conexao,
        CancellationToken cancellationToken)
    {
        await using var comando = conexao.CreateCommand();
        comando.CommandText = "PRAGMA foreign_key_check;";
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        return await leitor.ReadAsync(cancellationToken);
    }

    private static async Task<bool> EstadoRevisaoValidoAsync(
        SqliteConnection conexao,
        CancellationToken cancellationToken)
    {
        await using var comando = conexao.CreateCommand();
        comando.CommandText = """
            SELECT COUNT(*), MIN(Id), MIN(Revisao), typeof(MIN(Id)), typeof(MIN(Revisao))
            FROM EstadoArmazenamento;
            """;
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await leitor.ReadAsync(cancellationToken) ||
            leitor.GetInt64(0) != 1 ||
            !string.Equals(leitor.GetString(3), "integer", StringComparison.Ordinal) ||
            !string.Equals(leitor.GetString(4), "integer", StringComparison.Ordinal))
        {
            return false;
        }

        return leitor.GetInt64(1) == 1 &&
               leitor.GetInt64(2) >= 0 &&
               !await leitor.ReadAsync(cancellationToken);
    }

    private static DbContextOptions<VendasDbContext> CriarOpcoesContextoSomenteLeitura(string caminho) =>
        new DbContextOptionsBuilder<VendasDbContext>()
            .UseSqlite(OpcoesVendasDbContext.CriarStringConexao(caminho, SqliteOpenMode.ReadOnly))
            .Options;

    private static bool ValoresIguais(object origem, object backup)
    {
        if (origem is DBNull || backup is DBNull)
        {
            return origem is DBNull && backup is DBNull;
        }

        return (origem, backup) switch
        {
            (long valorOrigem, long valorBackup) => valorOrigem == valorBackup,
            (int valorOrigem, int valorBackup) => valorOrigem == valorBackup,
            (double valorOrigem, double valorBackup) =>
                BitConverter.DoubleToInt64Bits(valorOrigem) == BitConverter.DoubleToInt64Bits(valorBackup),
            (string valorOrigem, string valorBackup) =>
                string.Equals(valorOrigem, valorBackup, StringComparison.Ordinal),
            (byte[] valorOrigem, byte[] valorBackup) => valorOrigem.AsSpan().SequenceEqual(valorBackup),
            _ => false
        };
    }

    private static string DelimitarIdentificador(string valor) =>
        $"\"{valor.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static bool CaminhosIguais(string primeiro, string segundo) =>
        string.Equals(
            primeiro,
            segundo,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    internal static void ExcluirTemporariosProprios(string caminho)
    {
        foreach (var sufixo in new[] { "", "-journal", "-wal", "-shm" })
        {
            try
            {
                File.Delete(caminho + sufixo);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static bool EhBancoOcupado(SqliteException excecao) => excecao.SqliteErrorCode is 5 or 6;

    private static bool EhAcessoNegado(SqliteException excecao) => excecao.SqliteErrorCode is 3 or 8 or 13 or 14;

    private static ResultadoBackupSqlite Resultado(CodigoResultadoBackupSqlite codigo) => new(codigo);

    private sealed record ObjetoSqlite(string Tipo, string Nome, string Tabela, string? Sql);
}
