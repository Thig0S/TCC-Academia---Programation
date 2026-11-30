using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VendasEmAberto.Aplicacao.Persistencia;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

/// <summary>
/// Consulta a confirmação durável de um lote e seus totais sem alterar o banco.
/// </summary>
public sealed class ConsultorLoteImportacaoSqlite
{
    private readonly AbridorVendasSqlite _abridor = new();

    public async Task<ResultadoConsultaLoteImportacaoSqlite> ConsultarAsync(
        string caminhoBancoAbsoluto,
        string loteId,
        CancellationToken cancellationToken = default)
    {
        if (!CaminhoBancoSqlite.TentarNormalizar(caminhoBancoAbsoluto, out var caminhoBanco, out _))
        {
            return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.CaminhoInvalido);
        }

        if (string.IsNullOrWhiteSpace(loteId))
        {
            return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.LoteIdInvalido);
        }

        if (!File.Exists(caminhoBanco) || Directory.Exists(caminhoBanco))
        {
            return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.BancoAusente);
        }

        var lease = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
        if (lease is null)
        {
            return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.BancoOcupado);
        }

        await using (lease)
        {
            var resultadoAbertura = await _abridor.AbrirAsync(caminhoBanco, cancellationToken);
            if (resultadoAbertura is ResultadoArmazenamento<SessaoVendasSqlite>.Falha falhaAbertura)
            {
                return Resultado(MapearFalhaAbertura(falhaAbertura.Erro.Codigo));
            }

            await using var sessao =
                ((ResultadoArmazenamento<SessaoVendasSqlite>.Sucesso)resultadoAbertura).Valor;
            var conexao = (SqliteConnection)sessao.Contexto.Database.GetDbConnection();

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await using var transacao = conexao.BeginTransaction(deferred: true);
                var registro = await LeitorRegistroLoteImportacaoSqlite.LerAsync(
                    conexao,
                    transacao,
                    loteId,
                    cancellationToken);
                if (registro is null)
                {
                    return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.NaoEncontrado);
                }

                var totais = await LeitorRegistroLoteImportacaoSqlite.LerTotaisAsync(
                    conexao,
                    transacao,
                    loteId,
                    registro.VersaoFormato,
                    cancellationToken);
                await transacao.CommitAsync(cancellationToken);

                return new ResultadoConsultaLoteImportacaoSqlite(
                    CodigoResultadoConsultaLoteImportacaoSqlite.Encontrado,
                    new LoteImportacaoConsultadoSqlite(
                        registro.LoteId,
                        registro.DigestSha256,
                        registro.VersaoFormato,
                        registro.DataReferencia,
                        registro.IdentificadorVersaoOrigem,
                        registro.RevisaoConfirmada,
                        totais,
                        registro.Finalidade,
                        registro.EscopoSelecao,
                        registro.HashFonteSha256,
                        registro.DigestManifestoSha256));
            }
            catch (OperationCanceledException)
            {
                return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.Cancelado);
            }
            catch (SqliteException excecao) when (excecao.SqliteErrorCode is 5 or 6)
            {
                return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.BancoOcupado);
            }
            catch (SqliteException excecao) when (excecao.SqliteErrorCode is 3 or 7 or 8 or 10 or 13 or 14)
            {
                return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.AcessoNegado);
            }
            catch (SqliteException excecao) when (excecao.SqliteErrorCode is 1 or 11 or 26)
            {
                return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.SchemaIncompativel);
            }
            catch (SqliteException)
            {
                return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.DadosPersistidosInvalidos);
            }
            catch (Exception excecao) when (
                excecao is FormatException or InvalidCastException or OverflowException or InvalidDataException)
            {
                return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.DadosPersistidosInvalidos);
            }
            catch (UnauthorizedAccessException)
            {
                return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.AcessoNegado);
            }
            catch (IOException)
            {
                return Resultado(CodigoResultadoConsultaLoteImportacaoSqlite.FalhaArmazenamento);
            }
        }
    }

    private static CodigoResultadoConsultaLoteImportacaoSqlite MapearFalhaAbertura(string codigo) =>
        codigo switch
        {
            CodigosErroArmazenamento.BancoAusente => CodigoResultadoConsultaLoteImportacaoSqlite.BancoAusente,
            CodigosErroArmazenamento.BancoOcupado => CodigoResultadoConsultaLoteImportacaoSqlite.BancoOcupado,
            CodigosErroArmazenamento.SchemaIncompativel => CodigoResultadoConsultaLoteImportacaoSqlite.SchemaIncompativel,
            CodigosErroArmazenamento.CaminhoInvalido => CodigoResultadoConsultaLoteImportacaoSqlite.CaminhoInvalido,
            CodigosErroArmazenamento.DadosPersistidosInvalidos => CodigoResultadoConsultaLoteImportacaoSqlite.DadosPersistidosInvalidos,
            CodigosErroArmazenamento.ArmazenamentoIndisponivel => CodigoResultadoConsultaLoteImportacaoSqlite.AcessoNegado,
            _ => CodigoResultadoConsultaLoteImportacaoSqlite.FalhaArmazenamento
        };

    private static ResultadoConsultaLoteImportacaoSqlite Resultado(
        CodigoResultadoConsultaLoteImportacaoSqlite codigo) => new(codigo);
}
