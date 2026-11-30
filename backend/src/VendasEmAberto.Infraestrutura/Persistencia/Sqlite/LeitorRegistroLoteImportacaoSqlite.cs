using System.Globalization;
using Microsoft.Data.Sqlite;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

internal sealed record RegistroLoteImportacaoSqlite(
    string LoteId,
    string DigestSha256,
    int VersaoFormato,
    DateOnly DataReferencia,
    string IdentificadorVersaoOrigem,
    long RevisaoConfirmada,
    string? Finalidade,
    string? EscopoSelecao,
    string? HashFonteSha256,
    string? DigestManifestoSha256);

internal static class LeitorRegistroLoteImportacaoSqlite
{
    public static async Task<RegistroLoteImportacaoSqlite?> LerAsync(
        SqliteConnection conexao,
        SqliteTransaction? transacao,
        string loteId,
        CancellationToken cancellationToken)
    {
        await using var comando = conexao.CreateCommand();
        comando.Transaction = transacao;
        comando.CommandText = """
            SELECT LoteId, DigestSha256, VersaoFormato, DataReferencia,
                   IdentificadorVersaoOrigem, RevisaoConfirmada, Finalidade,
                   EscopoSelecao, HashFonteSha256, DigestManifestoSha256
            FROM LotesImportacao
            WHERE LoteId = $loteId COLLATE BINARY;
            """;
        comando.Parameters.AddWithValue("$loteId", loteId);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await leitor.ReadAsync(cancellationToken))
        {
            return null;
        }

        var registro = new RegistroLoteImportacaoSqlite(
            leitor.GetString(0),
            leitor.GetString(1),
            leitor.GetInt32(2),
            DateOnly.ParseExact(leitor.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            leitor.GetString(4),
            leitor.GetInt64(5),
            leitor.IsDBNull(6) ? null : leitor.GetString(6),
            leitor.IsDBNull(7) ? null : leitor.GetString(7),
            leitor.IsDBNull(8) ? null : leitor.GetString(8),
            leitor.IsDBNull(9) ? null : leitor.GetString(9));
        if (await leitor.ReadAsync(cancellationToken))
        {
            throw new InvalidDataException("O banco contém mais de um registro para o lote consultado.");
        }

        return registro;
    }

    public static async Task<IReadOnlyList<TotalResumoLoteImportacaoSqlite>> LerTotaisAsync(
        SqliteConnection conexao,
        SqliteTransaction? transacao,
        string loteId,
        int versaoFormato,
        CancellationToken cancellationToken)
    {
        var tabela = versaoFormato switch
        {
            1 => "TotaisLoteImportacao",
            2 => "TotaisLoteImportacaoV2",
            _ => throw new InvalidDataException("Versão de lote não suportada.")
        };
        await using var comando = conexao.CreateCommand();
        comando.Transaction = transacao;
        comando.CommandText = $"""
            SELECT Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                   QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                   TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos
            FROM "{tabela}"
            WHERE LoteId = $loteId COLLATE BINARY
            ORDER BY Escopo COLLATE BINARY, CodigoEscopo COLLATE BINARY;
            """;
        comando.Parameters.AddWithValue("$loteId", loteId);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        var totais = new List<TotalResumoLoteImportacaoSqlite>();
        while (await leitor.ReadAsync(cancellationToken))
        {
            totais.Add(new TotalResumoLoteImportacaoSqlite(
                leitor.GetString(0),
                leitor.GetString(1),
                leitor.IsDBNull(2) ? null : leitor.GetInt64(2),
                leitor.GetInt64(3),
                leitor.GetInt64(4),
                leitor.GetInt64(5),
                leitor.GetInt64(6),
                leitor.GetInt64(7),
                leitor.GetInt64(8),
                leitor.GetInt64(9)));
        }

        return Array.AsReadOnly(totais.ToArray());
    }
}
