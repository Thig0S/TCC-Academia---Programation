using System.Security;
using Microsoft.Data.Sqlite;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

/// <summary>
/// Restaura um backup compatível sobre um banco local existente, preservando uma
/// cópia verificável do estado substituído antes da publicação atômica.
/// </summary>
public sealed class RestauradorBancoSqlite
{
    private readonly BackupBancoSqlite _backup;
    private readonly IPublicadorRestauracaoSqlite _publicador;

    public RestauradorBancoSqlite()
        : this(new BackupBancoSqlite(), new PublicadorRestauracaoSqlite())
    {
    }

    internal RestauradorBancoSqlite(
        BackupBancoSqlite backup,
        IPublicadorRestauracaoSqlite publicador)
    {
        _backup = backup;
        _publicador = publicador;
    }

    public async Task<ResultadoRestauracaoSqlite> RestaurarAsync(
        string caminhoBackupAbsoluto,
        string caminhoDestinoAbsoluto,
        bool confirmarSubstituicao,
        CancellationToken cancellationToken = default)
    {
        if (!confirmarSubstituicao)
        {
            return Resultado(CodigoResultadoRestauracaoSqlite.ConfirmacaoObrigatoria);
        }

        if (!CaminhoBancoSqlite.TentarNormalizar(caminhoBackupAbsoluto, out var backup, out _) ||
            !CaminhoBancoSqlite.TentarNormalizar(caminhoDestinoAbsoluto, out var destino, out _))
        {
            return Resultado(CodigoResultadoRestauracaoSqlite.CaminhoInvalido);
        }

        if (CaminhosIguais(backup, destino))
        {
            return Resultado(CodigoResultadoRestauracaoSqlite.DestinosIguais);
        }

        if (!File.Exists(backup) || Directory.Exists(backup))
        {
            return Resultado(CodigoResultadoRestauracaoSqlite.BackupAusente);
        }

        if (!File.Exists(destino) || Directory.Exists(destino))
        {
            return Resultado(CodigoResultadoRestauracaoSqlite.DestinoAusente);
        }

        var diretorioDestino = Path.GetDirectoryName(destino);
        var nomeDestino = Path.GetFileName(destino);
        if (string.IsNullOrEmpty(diretorioDestino) || string.IsNullOrEmpty(nomeDestino))
        {
            return Resultado(CodigoResultadoRestauracaoSqlite.CaminhoInvalido);
        }

        var lease = LeaseBancoSqlite.TentarAdquirir(destino);
        if (lease is null)
        {
            return Resultado(CodigoResultadoRestauracaoSqlite.BancoOcupado);
        }

        await using (lease)
        {
            var identificadorOperacao = Guid.NewGuid().ToString("N");
            var candidato = Path.Combine(
                diretorioDestino,
                $".{nomeDestino}.{identificadorOperacao}.restore-tmp");
            var temporarioSalvaguarda = Path.Combine(
                diretorioDestino,
                $".{nomeDestino}.{identificadorOperacao}.safety-tmp");
            var caminhoSalvaguarda = Path.Combine(
                diretorioDestino,
                $"{nomeDestino}.salvaguarda-restauracao-{identificadorOperacao}.sqlite");
            var candidatoProprioCriado = false;
            var temporarioSalvaguardaProprioCriado = false;
            var salvaguardaPublicada = false;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                var estadoBackup = await _backup.VerificarAsync(backup, cancellationToken);
                if (estadoBackup.Codigo != CodigoResultadoBackupSqlite.Verificado)
                {
                    return Resultado(MapearFalhaBackup(estadoBackup.Codigo));
                }

                var estadoDestino = await _backup.VerificarAsync(destino, cancellationToken);
                if (estadoDestino.Codigo != CodigoResultadoBackupSqlite.Verificado)
                {
                    return Resultado(MapearFalhaDestino(estadoDestino.Codigo));
                }

                CriarArquivoTemporario(candidato);
                candidatoProprioCriado = true;
                await BackupBancoSqlite.CopiarBancoAsync(backup, candidato, cancellationToken);
                if (await BackupBancoSqlite.VerificarArquivoSeguroAsync(
                        candidato,
                        backup: true,
                        cancellationToken) != CodigoResultadoBackupSqlite.Verificado ||
                    !await BackupBancoSqlite.ConteudoEquivalenteAsync(backup, candidato, cancellationToken))
                {
                    return Resultado(CodigoResultadoRestauracaoSqlite.BackupInvalido);
                }

                CriarArquivoTemporario(temporarioSalvaguarda);
                temporarioSalvaguardaProprioCriado = true;
                await BackupBancoSqlite.CopiarBancoAsync(destino, temporarioSalvaguarda, cancellationToken);
                if (await BackupBancoSqlite.VerificarArquivoSeguroAsync(
                        temporarioSalvaguarda,
                        backup: true,
                        cancellationToken) != CodigoResultadoBackupSqlite.Verificado ||
                    !await BackupBancoSqlite.ConteudoEquivalenteAsync(
                        destino,
                        temporarioSalvaguarda,
                        cancellationToken))
                {
                    return Resultado(CodigoResultadoRestauracaoSqlite.DestinoIncompativel);
                }

                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporarioSalvaguarda, caminhoSalvaguarda, overwrite: false);
                temporarioSalvaguardaProprioCriado = false;
                salvaguardaPublicada = true;

                var preparado = await PrepararDestinoParaSubstituicaoAsync(destino, cancellationToken);
                if (!preparado)
                {
                    return Resultado(
                        CodigoResultadoRestauracaoSqlite.ConexoesOuArquivosAuxiliaresAtivos,
                        Path.GetFileName(caminhoSalvaguarda));
                }

                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    _publicador.SubstituirAtomico(candidato, destino);
                    candidatoProprioCriado = false;
                }
                catch (Exception excecao) when (EhFalhaPublicacaoEsperada(excecao))
                {
                    return await ResultadoAposFalhaPublicacaoAsync(
                        backup,
                        destino,
                        caminhoSalvaguarda,
                        cancellationToken);
                }

                return Resultado(
                    CodigoResultadoRestauracaoSqlite.Restaurado,
                    Path.GetFileName(caminhoSalvaguarda));
            }
            catch (OperationCanceledException)
            {
                return Resultado(
                    CodigoResultadoRestauracaoSqlite.Cancelado,
                    salvaguardaPublicada ? Path.GetFileName(caminhoSalvaguarda) : null);
            }
            catch (SqliteException excecao) when (EhBancoOcupado(excecao))
            {
                return Resultado(
                    CodigoResultadoRestauracaoSqlite.ConexoesOuArquivosAuxiliaresAtivos,
                    salvaguardaPublicada ? Path.GetFileName(caminhoSalvaguarda) : null);
            }
            catch (SqliteException excecao) when (EhAcessoNegado(excecao))
            {
                return Resultado(
                    CodigoResultadoRestauracaoSqlite.AcessoNegado,
                    salvaguardaPublicada ? Path.GetFileName(caminhoSalvaguarda) : null);
            }
            catch (SqliteException)
            {
                return Resultado(
                    CodigoResultadoRestauracaoSqlite.BackupInvalido,
                    salvaguardaPublicada ? Path.GetFileName(caminhoSalvaguarda) : null);
            }
            catch (UnauthorizedAccessException)
            {
                return Resultado(
                    CodigoResultadoRestauracaoSqlite.AcessoNegado,
                    salvaguardaPublicada ? Path.GetFileName(caminhoSalvaguarda) : null);
            }
            catch (IOException)
            {
                return Resultado(
                    CodigoResultadoRestauracaoSqlite.FalhaArmazenamento,
                    salvaguardaPublicada ? Path.GetFileName(caminhoSalvaguarda) : null);
            }
            catch (ArgumentException)
            {
                return Resultado(
                    CodigoResultadoRestauracaoSqlite.CaminhoInvalido,
                    salvaguardaPublicada ? Path.GetFileName(caminhoSalvaguarda) : null);
            }
            catch (NotSupportedException)
            {
                return Resultado(
                    CodigoResultadoRestauracaoSqlite.FalhaPublicacao,
                    salvaguardaPublicada ? Path.GetFileName(caminhoSalvaguarda) : null);
            }
            catch (SecurityException)
            {
                return Resultado(
                    CodigoResultadoRestauracaoSqlite.AcessoNegado,
                    salvaguardaPublicada ? Path.GetFileName(caminhoSalvaguarda) : null);
            }
            finally
            {
                if (candidatoProprioCriado)
                {
                    BackupBancoSqlite.ExcluirTemporariosProprios(candidato);
                }

                if (temporarioSalvaguardaProprioCriado)
                {
                    BackupBancoSqlite.ExcluirTemporariosProprios(temporarioSalvaguarda);
                }
            }
        }
    }

    private async Task<ResultadoRestauracaoSqlite> ResultadoAposFalhaPublicacaoAsync(
        string backup,
        string destino,
        string caminhoSalvaguarda,
        CancellationToken cancellationToken)
    {
        var estadoDestino = await _backup.VerificarAsync(destino, cancellationToken);
        if (estadoDestino.Codigo == CodigoResultadoBackupSqlite.Verificado &&
            await BackupBancoSqlite.ConteudoEquivalenteAsync(backup, destino, cancellationToken))
        {
            return Resultado(
                CodigoResultadoRestauracaoSqlite.ConfirmacaoIndeterminada,
                Path.GetFileName(caminhoSalvaguarda));
        }

        return Resultado(
            CodigoResultadoRestauracaoSqlite.FalhaPublicacao,
            Path.GetFileName(caminhoSalvaguarda));
    }

    private static async Task<bool> PrepararDestinoParaSubstituicaoAsync(
        string destino,
        CancellationToken cancellationToken)
    {
        await using (var conexao = new SqliteConnection(
            OpcoesVendasDbContext.CriarStringConexao(destino, SqliteOpenMode.ReadWrite)))
        {
            await conexao.OpenAsync(cancellationToken);

            await using (var checkpoint = conexao.CreateCommand())
            {
                checkpoint.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                await using var leitor = await checkpoint.ExecuteReaderAsync(cancellationToken);
                if (!await leitor.ReadAsync(cancellationToken) || leitor.GetInt64(0) != 0)
                {
                    return false;
                }
            }

            await using var journal = conexao.CreateCommand();
            journal.CommandText = "PRAGMA journal_mode=DELETE;";
            var modo = Convert.ToString(
                await journal.ExecuteScalarAsync(cancellationToken),
                System.Globalization.CultureInfo.InvariantCulture);
            if (!string.Equals(modo, "delete", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return !File.Exists($"{destino}-wal") &&
               !File.Exists($"{destino}-shm") &&
               !File.Exists($"{destino}-journal");
    }

    private static void CriarArquivoTemporario(string caminho)
    {
        using var _ = new FileStream(
            caminho,
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None);
    }

    private static CodigoResultadoRestauracaoSqlite MapearFalhaBackup(CodigoResultadoBackupSqlite codigo) =>
        codigo switch
        {
            CodigoResultadoBackupSqlite.OrigemAusente => CodigoResultadoRestauracaoSqlite.BackupAusente,
            CodigoResultadoBackupSqlite.BancoOcupado => CodigoResultadoRestauracaoSqlite.BancoOcupado,
            CodigoResultadoBackupSqlite.AcessoNegado => CodigoResultadoRestauracaoSqlite.AcessoNegado,
            CodigoResultadoBackupSqlite.CaminhoInvalido => CodigoResultadoRestauracaoSqlite.CaminhoInvalido,
            _ => CodigoResultadoRestauracaoSqlite.BackupInvalido
        };

    private static CodigoResultadoRestauracaoSqlite MapearFalhaDestino(CodigoResultadoBackupSqlite codigo) =>
        codigo switch
        {
            CodigoResultadoBackupSqlite.BancoOcupado => CodigoResultadoRestauracaoSqlite.BancoOcupado,
            CodigoResultadoBackupSqlite.AcessoNegado => CodigoResultadoRestauracaoSqlite.AcessoNegado,
            _ => CodigoResultadoRestauracaoSqlite.DestinoIncompativel
        };

    private static bool EhFalhaPublicacaoEsperada(Exception excecao) =>
        excecao is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException
            or SecurityException;

    private static bool EhBancoOcupado(SqliteException excecao) => excecao.SqliteErrorCode is 5 or 6;

    private static bool EhAcessoNegado(SqliteException excecao) => excecao.SqliteErrorCode is 3 or 8 or 13 or 14;

    private static bool CaminhosIguais(string primeiro, string segundo) =>
        string.Equals(
            primeiro,
            segundo,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static ResultadoRestauracaoSqlite Resultado(
        CodigoResultadoRestauracaoSqlite codigo,
        string? nomeSalvaguarda = null) => new(codigo, nomeSalvaguarda);
}

internal interface IPublicadorRestauracaoSqlite
{
    void SubstituirAtomico(string candidato, string destino);
}

internal sealed class PublicadorRestauracaoSqlite : IPublicadorRestauracaoSqlite
{
    public void SubstituirAtomico(string candidato, string destino) =>
        File.Replace(candidato, destino, destinationBackupFileName: null);
}
