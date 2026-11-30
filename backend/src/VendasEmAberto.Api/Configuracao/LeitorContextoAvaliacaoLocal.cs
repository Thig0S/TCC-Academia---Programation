using Microsoft.Data.Sqlite;

namespace VendasEmAberto.Api.Configuracao;

public static class LeitorContextoAvaliacaoLocal
{
    public static async Task<ContextoSessaoLocal> LerAsync(
        string caminhoBancoAbsoluto,
        CancellationToken cancellationToken = default)
    {
        var conexaoString = new SqliteConnectionStringBuilder
        {
            DataSource = caminhoBancoAbsoluto,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();
        await using var conexao = new SqliteConnection(conexaoString);
        await conexao.OpenAsync(cancellationToken);
        await using var transacao = conexao.BeginTransaction(deferred: true);

        await using var comando = conexao.CreateCommand();
        comando.Transaction = transacao;
        comando.CommandText = """
            SELECT LoteId, EscopoSelecao
            FROM LotesImportacao
            WHERE VersaoFormato = 2 AND Finalidade = 'Avaliacao'
            ORDER BY LoteId;
            """;

        string? loteId = null;
        string? escopo = null;
        await using (var leitor = await comando.ExecuteReaderAsync(cancellationToken))
        {
            if (await leitor.ReadAsync(cancellationToken))
            {
                loteId = leitor.GetString(0);
                escopo = leitor.GetString(1);
                if (await leitor.ReadAsync(cancellationToken))
                {
                    throw CriarFalhaPreflight();
                }
            }
        }

        if (string.IsNullOrWhiteSpace(loteId) || escopo is not ("Parcial" or "Integral"))
        {
            throw CriarFalhaPreflight();
        }

        await using var validarTotais = conexao.CreateCommand();
        validarTotais.Transaction = transacao;
        validarTotais.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM TotaisLoteImportacaoV2 WHERE LoteId = $loteId),
                (SELECT COUNT(*) FROM OrigensFisicasImportacaoV2 WHERE LoteId = $loteId),
                (SELECT COUNT(*) FROM VinculosOrigensImportacaoV2 WHERE LoteId = $loteId),
                (SELECT COALESCE(SUM(QuantidadeVendas + QuantidadeParcelas + QuantidadeRecebimentos), 0)
                   FROM TotaisLoteImportacaoV2
                  WHERE LoteId = $loteId AND Escopo = 'Global' AND CodigoEscopo = 'GLOBAL');
            """;
        validarTotais.Parameters.AddWithValue("$loteId", loteId);
        await using var totais = await validarTotais.ExecuteReaderAsync(cancellationToken);
        if (!await totais.ReadAsync(cancellationToken)
            || totais.GetInt64(0) != 7
            || totais.GetInt64(1) < 1
            || totais.GetInt64(2) < 1
            || totais.GetInt64(3) < 1)
        {
            throw CriarFalhaPreflight();
        }

        await transacao.CommitAsync(cancellationToken);
        return new ContextoSessaoLocal("Avaliacao", loteId, escopo);
    }

    private static InvalidOperationException CriarFalhaPreflight() =>
        new("A avaliação exige exatamente um lote v2 válido, com finalidade Avaliacao e totais não vazios.");
}
