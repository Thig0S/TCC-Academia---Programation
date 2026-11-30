using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using VendasEmAberto.Aplicacao.Persistencia;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

namespace VendasEmAberto.IntegrationTests.Endpoints;

[TestClass]
public sealed class SessaoEndpointTests
{
    private static readonly string Segredo = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [TestMethod]
    public async Task GetSessao_ExigeBearerERespostaNaoPodeSerArmazenada()
    {
        await using var host = await HostApiFixture.CriarAsync(segredoLocal: Segredo);

        using var anonima = await host.Cliente.GetAsync("/api/v1/sessao");
        Assert.AreEqual(HttpStatusCode.Unauthorized, anonima.StatusCode);
        StringAssert.Contains(anonima.Headers.CacheControl?.ToString() ?? string.Empty, "no-store");

        using var autorizada = await EnviarAutorizadaAsync(host, Segredo);
        Assert.AreEqual(HttpStatusCode.OK, autorizada.StatusCode);
        StringAssert.Contains(autorizada.Headers.CacheControl?.ToString() ?? string.Empty, "no-store");
        using var json = JsonDocument.Parse(await autorizada.Content.ReadAsStringAsync());
        var raiz = json.RootElement;
        Assert.AreEqual("Local", raiz.GetProperty("modo").GetString());
        Assert.AreEqual(1, raiz.EnumerateObject().Count());
        Assert.IsFalse(raiz.ToString().Contains("caminho", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(raiz.ToString().Contains("manifesto", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(raiz.ToString().Contains("segredo", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task GetSessao_AvaliacaoRetornaApenasModoLoteOpacoEEscopo()
    {
        var caminhoBanco = Path.Combine(Path.GetTempPath(), $"sessao-api-sintetica-{Guid.NewGuid():N}.sqlite");
        try
        {
            Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(
                await new InicializadorSqlite().InicializarAsync(caminhoBanco));
            await InserirLoteAvaliacaoSinteticoAsync(caminhoBanco);
            await using var host = await HostApiFixture.CriarAsync(
                caminhoBanco: caminhoBanco,
                segredoLocal: Segredo,
                modoAvaliacao: true);

            using var resposta = await EnviarAutorizadaAsync(host, Segredo);
            Assert.AreEqual(HttpStatusCode.OK, resposta.StatusCode);
            StringAssert.Contains(resposta.Headers.CacheControl?.ToString() ?? string.Empty, "no-store");
            var corpo = await resposta.Content.ReadAsStringAsync();
            using var json = JsonDocument.Parse(corpo);
            var raiz = json.RootElement;
            Assert.AreEqual("Avaliacao", raiz.GetProperty("modo").GetString());
            Assert.AreEqual("lote-sessao-endpoint-sintetico", raiz.GetProperty("loteId").GetString());
            Assert.AreEqual("Parcial", raiz.GetProperty("escopoSelecao").GetString());
            Assert.AreEqual(3, raiz.EnumerateObject().Count());
            foreach (var propriedadePrivada in new[] { "caminho", "manifesto", "segredo", "hash", "origens" })
            {
                Assert.IsFalse(corpo.Contains(propriedadePrivada, StringComparison.OrdinalIgnoreCase));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(caminhoBanco)) File.Delete(caminhoBanco);
        }
    }

    private static async Task<HttpResponseMessage> EnviarAutorizadaAsync(HostApiFixture host, string segredo)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, "/api/v1/sessao");
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", segredo);
        return await host.Cliente.SendAsync(requisicao);
    }

    private static async Task InserirLoteAvaliacaoSinteticoAsync(string caminho)
    {
        await using var conexao = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = caminho,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false
        }.ToString());
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = """
            INSERT INTO LotesImportacao
                (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem,
                 RevisaoConfirmada, Finalidade, EscopoSelecao, HashFonteSha256, DigestManifestoSha256)
            VALUES
                ('lote-sessao-endpoint-sintetico', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',
                 2, '2027-04-30', 'pacote-sintetico-v2', 1, 'Avaliacao', 'Parcial',
                 'bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb',
                 'cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc');
            INSERT INTO OrigensFisicasImportacaoV2
                (LoteId, AbaOriginal, LinhaOriginal, Decisao, JustificativaCodigo)
            VALUES ('lote-sessao-endpoint-sintetico', 'ControlePorFora', 2, 'Incluir', NULL);
            INSERT INTO VinculosOrigensImportacaoV2
                (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, EntidadeOrigemId, Papel, AbaCanonica, LinhaCanonica)
            VALUES ('lote-sessao-endpoint-sintetico', 'ControlePorFora', 2, 'Venda', 'venda-origem-sintetica', 'Canonica', 'ControlePorFora', 2);
            INSERT INTO TotaisLoteImportacaoV2
                (LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                 QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                 TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
            VALUES
                ('lote-sessao-endpoint-sintetico', 'Global', 'GLOBAL', NULL, 1, 1, 0, 10000, 0, 0, 0),
                ('lote-sessao-endpoint-sintetico', 'Aba', 'ControlePorFora', 1, 1, 1, 0, 10000, 0, 0, 0),
                ('lote-sessao-endpoint-sintetico', 'Aba', 'PrejuizosParaLancamento2026', 0, 0, 0, 0, 0, 0, 0, 0),
                ('lote-sessao-endpoint-sintetico', 'Aba', 'PrejuizosJaLancados', 0, 0, 0, 0, 0, 0, 0, 0),
                ('lote-sessao-endpoint-sintetico', 'Aba', 'JaEncerrados', 0, 0, 0, 0, 0, 0, 0, 0),
                ('lote-sessao-endpoint-sintetico', 'Status', 'Ativo', NULL, 1, 1, 0, 10000, 0, 0, 0),
                ('lote-sessao-endpoint-sintetico', 'Status', 'Prejuizo', NULL, 0, 0, 0, 0, 0, 0, 0);
            """;
        await comando.ExecuteNonQueryAsync();
    }
}
