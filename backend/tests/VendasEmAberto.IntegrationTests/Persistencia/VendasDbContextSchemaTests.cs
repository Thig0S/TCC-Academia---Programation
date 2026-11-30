using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite.DesignTime;

namespace VendasEmAberto.IntegrationTests.Persistencia;

[TestClass]
public sealed class VendasDbContextSchemaTests
{
    private string _diretorioTemporario = string.Empty;
    private string _caminhoBanco = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-em-aberto-schema-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_diretorioTemporario);
        _caminhoBanco = Path.Combine(_diretorioTemporario, "persistencia.db");
    }

    [TestCleanup]
    public void LimparFixture()
    {
        if (Directory.Exists(_diretorioTemporario))
        {
            Directory.Delete(_diretorioTemporario, recursive: true);
        }
    }

    [TestMethod]
    public async Task Migrations_CriamTabelasETiposEsperadosEmArquivoTemporario()
    {
        await using var contexto = CriarContexto();

        await contexto.Database.MigrateAsync();

        Assert.IsTrue(File.Exists(_caminhoBanco));
        var tabelas = await ConsultarStringsAsync(
            contexto,
            "SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name;");

        CollectionAssert.AreEquivalent(
            new[]
            {
                "Alocacoes",
                "EstadoArmazenamento",
                "Identificadores",
                "LotesImportacao",
                "MapeamentosOrigem",
                "OrigensImportacao",
                "OrigensFisicasImportacaoV2",
                "VinculosOrigensImportacaoV2",
                "Parcelas",
                "Recebimentos",
                "TotaisLoteImportacao",
                "TotaisLoteImportacaoV2",
                "Vendas"
            },
            tabelas.Where(tabela => !tabela.StartsWith("__", StringComparison.Ordinal)).ToArray());
        CollectionAssert.Contains(tabelas.ToArray(), "__EFMigrationsHistory");

        var colunasVendas = await ConsultarColunasAsync(contexto, "Vendas");
        Assert.AreEqual("TEXT", colunasVendas["DataVenda"].Tipo);
        Assert.AreEqual("INTEGER", colunasVendas["ValorTotalBaseCentavos"].Tipo);
        Assert.IsTrue(colunasVendas["ClienteDescricao"].PermiteNulo);
        Assert.IsTrue(colunasVendas["ClienteCpf"].PermiteNulo);
        Assert.IsTrue(colunasVendas["ClienteTelefone"].PermiteNulo);
        Assert.IsFalse(colunasVendas["Proveniencia"].PermiteNulo);

        var colunasRecebimentos = await ConsultarColunasAsync(contexto, "Recebimentos");
        Assert.AreEqual("TEXT", colunasRecebimentos["Data"].Tipo);
        Assert.AreEqual("INTEGER", colunasRecebimentos["ValorCentavos"].Tipo);
        Assert.IsTrue(colunasRecebimentos["Observacao"].PermiteNulo);
        Assert.IsTrue(colunasRecebimentos["Data"].PermiteNulo);
        Assert.IsTrue(colunasRecebimentos["Forma"].PermiteNulo);
        Assert.IsFalse(colunasRecebimentos["Proveniencia"].PermiteNulo);
    }

    [TestMethod]
    public async Task MigrationNova_PreservaDadosNativosIdsOrdensConstraintsEFKsDaMigrationInicial()
    {
        await using var contexto = CriarContexto();
        var migrador = contexto.GetService<IMigrator>();
        await migrador.MigrateAsync("20261126013015_Inicial");
        await ExecutarAsync(contexto, "INSERT INTO EstadoArmazenamento (Id, Revisao) VALUES (1, 37);");
        await InserirIdentificadorAsync(contexto, "venda-preservada", 0);
        await InserirIdentificadorAsync(contexto, "parcela-preservada", 1);
        await InserirIdentificadorAsync(contexto, "recebimento-preservado", 2);
        await ExecutarAsync(
            contexto,
            """
            INSERT INTO Vendas (
                Id, Ordem, StatusAdministrativo, ClienteNome, ClienteCpf, ClienteTelefone,
                ClienteDescricao, DataVenda, ValorTotalBaseCentavos)
            VALUES ('venda-preservada', 4, 0, 'Cliente Sintético', '12345678909', '1198765432',
                    'Descrição sintética', '2027-01-15', 10000);
            INSERT INTO Parcelas (Id, VendaId, Numero, ValorBaseCentavos, Vencimento)
            VALUES ('parcela-preservada', 'venda-preservada', 1, 10000, '2027-01-15');
            INSERT INTO Recebimentos (
                Id, VendaId, Ordem, Data, Forma, Origem, ValorCentavos, AcrescimoCentavos, Observacao)
            VALUES ('recebimento-preservado', 'venda-preservada', 0, '2027-01-15', 0, 0, 10000, 0, 'histórico');
            INSERT INTO Alocacoes (RecebimentoId, Ordem, VendaId, ParcelaId, ValorCentavos)
            VALUES ('recebimento-preservado', 0, 'venda-preservada', 'parcela-preservada', 10000);
            """);

        await migrador.MigrateAsync("20261130021039_ProvenienciaELoteImportacao");
        await ExecutarAsync(
            contexto,
            """
            INSERT INTO LotesImportacao
                (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada)
            VALUES ('lote-v1-preservado', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa', 1,
                    '2027-01-15', 'fonte-v1-sintetica', 19);
            INSERT INTO TotaisLoteImportacao
                (LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                 QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                 TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
            VALUES ('lote-v1-preservado', 'Global', 'GLOBAL', NULL, 1, 1, 1, 10000, 10000, 0, 0);
            INSERT INTO OrigensImportacao
                (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, VendaOrigemId, ParcelaOrigemId,
                 RecebimentoOrigemId, Decisao, AbaCanonica, LinhaCanonica, JustificativaCodigo)
            VALUES ('lote-v1-preservado', 'ControlePorFora', 2, 'Venda', 'venda-preservada', NULL,
                    NULL, 'Incluir', NULL, NULL, NULL);
            INSERT INTO MapeamentosOrigem (LoteId, IdOrigem, TipoRegistro, IdInterno)
            VALUES ('lote-v1-preservado', 'venda-preservada', 0, 'venda-preservada');
            """);

        await contexto.Database.MigrateAsync();

        Assert.AreEqual(37L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;")));
        Assert.AreEqual(4L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT Ordem FROM Vendas WHERE Id = 'venda-preservada';")));
        Assert.AreEqual("12345678909", await ConsultarEscalarAsync(
            contexto, "SELECT ClienteCpf FROM Vendas WHERE Id = 'venda-preservada';"));
        Assert.AreEqual("1198765432", await ConsultarEscalarAsync(
            contexto, "SELECT ClienteTelefone FROM Vendas WHERE Id = 'venda-preservada';"));
        Assert.AreEqual(0L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT Proveniencia FROM Vendas WHERE Id = 'venda-preservada';")));
        Assert.AreEqual(0L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT Proveniencia FROM Recebimentos WHERE Id = 'recebimento-preservado';")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT COUNT(*) FROM Parcelas WHERE Id = 'parcela-preservada' AND Numero = 1;")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT COUNT(*) FROM Recebimentos WHERE Id = 'recebimento-preservado' AND Data = '2027-01-15' AND Forma = 0;")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT COUNT(*) FROM Alocacoes WHERE RecebimentoId = 'recebimento-preservado' AND ValorCentavos = 10000;")));
        Assert.AreEqual(3L, Convert.ToInt64(await ConsultarEscalarAsync(contexto, "SELECT COUNT(*) FROM Identificadores;")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(contexto, "SELECT COUNT(*) FROM LotesImportacao;")));
        Assert.AreEqual("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", await ConsultarEscalarAsync(
            contexto, "SELECT DigestSha256 FROM LotesImportacao WHERE LoteId = 'lote-v1-preservado';"));
        Assert.AreEqual(19L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT RevisaoConfirmada FROM LotesImportacao WHERE LoteId = 'lote-v1-preservado';")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT VersaoFormato FROM LotesImportacao WHERE LoteId = 'lote-v1-preservado';")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT COUNT(*) FROM TotaisLoteImportacao WHERE LoteId = 'lote-v1-preservado';")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT COUNT(*) FROM OrigensImportacao WHERE LoteId = 'lote-v1-preservado';")));
        Assert.IsTrue(await ConsultarEscalarAsync(contexto,
            "SELECT HashFonteSha256 FROM LotesImportacao WHERE LoteId = 'lote-v1-preservado';") is DBNull);
        Assert.AreEqual(0L, Convert.ToInt64(await ConsultarEscalarAsync(contexto, "SELECT COUNT(*) FROM pragma_foreign_key_check;")));
        Assert.AreEqual(3L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT COUNT(*) FROM __EFMigrationsHistory;")));

        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(contexto, "DELETE FROM Vendas WHERE Id = 'venda-preservada';"));
        await AssertViolacaoConstraintAsync(
            () => InserirParcelaAsync(contexto, "parcela-duplicada", "venda-preservada", 1));
    }

    [TestMethod]
    public async Task Constraints_PermitemNullSomenteComProvenienciaEOrigemLegadasAutorizadas()
    {
        await using var contexto = CriarContexto();
        await contexto.Database.MigrateAsync();
        await ExecutarAsync(contexto, "INSERT INTO EstadoArmazenamento (Id, Revisao) VALUES (1, 0);");
        await InserirIdentificadorAsync(contexto, "venda-importada", 0);
        await InserirIdentificadorAsync(contexto, "venda-nativa", 0);
        await InserirIdentificadorAsync(contexto, "recebimento-importado", 2);
        await InserirIdentificadorAsync(contexto, "recebimento-invalido-nativo", 2);
        await InserirIdentificadorAsync(contexto, "recebimento-invalido-tipo", 2);
        await ExecutarAsync(
            contexto,
            """
            INSERT INTO Vendas (
                Id, Ordem, StatusAdministrativo, Proveniencia, ClienteNome, ClienteCpf, ClienteTelefone,
                ClienteDescricao, DataVenda, ValorTotalBaseCentavos)
            VALUES ('venda-importada', 0, 0, 1, 'Cliente Sintético', NULL, NULL, NULL, '2027-01-15', 10000);
            INSERT INTO Vendas (
                Id, Ordem, StatusAdministrativo, Proveniencia, ClienteNome, ClienteCpf, ClienteTelefone,
                ClienteDescricao, DataVenda, ValorTotalBaseCentavos)
            VALUES ('venda-nativa', 1, 0, 0, 'Cliente Sintético', '12345678909', '1198765432', NULL, '2027-01-15', 10000);
            INSERT INTO Recebimentos (
                Id, VendaId, Ordem, Data, Forma, Origem, Proveniencia, ValorCentavos, AcrescimoCentavos, Observacao)
            VALUES ('recebimento-importado', 'venda-importada', 0, NULL, NULL, 3, 1, 10000, 0, 'legado');
            """);

        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(
                contexto,
                "UPDATE Vendas SET ClienteCpf = NULL WHERE Id = 'venda-nativa';"));
        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(
                contexto,
                """
                INSERT INTO Recebimentos (
                    Id, VendaId, Ordem, Data, Forma, Origem, Proveniencia, ValorCentavos, AcrescimoCentavos, Observacao)
                VALUES ('recebimento-invalido-nativo', 'venda-nativa', 0, NULL, NULL, 3, 0, 10000, 0, 'inválido');
                """));
        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(
                contexto,
                """
                INSERT INTO Recebimentos (
                    Id, VendaId, Ordem, Data, Forma, Origem, Proveniencia, ValorCentavos, AcrescimoCentavos, Observacao)
                VALUES ('recebimento-invalido-tipo', 'venda-importada', 1, NULL, 0, 1, 1, 10000, 0, 'inválido');
                """));
    }

    [TestMethod]
    public async Task SchemaV2_PersisteOrigemFisicaUnicaMultiplosVinculosEContagemZeroComConstraints()
    {
        await using var contexto = CriarContexto();
        await contexto.Database.MigrateAsync();
        var hash = new string('a', 64);
        await ExecutarAsync(
            contexto,
            $"""
            INSERT INTO LotesImportacao
                (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada,
                 Finalidade, EscopoSelecao, HashFonteSha256, DigestManifestoSha256)
            VALUES ('lote-v2-sintetico', '{hash}', 2, '2027-03-31', 'pacote-sintetico-v2', 1,
                    'Avaliacao', 'Parcial', '{hash}', '{hash}');
            INSERT INTO OrigensFisicasImportacaoV2 (LoteId, AbaOriginal, LinhaOriginal, Decisao, JustificativaCodigo)
            VALUES ('lote-v2-sintetico', 'ControlePorFora', 2, 'Incluir', NULL);
            INSERT INTO VinculosOrigensImportacaoV2
                (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, EntidadeOrigemId, Papel, AbaCanonica, LinhaCanonica)
            VALUES
                ('lote-v2-sintetico', 'ControlePorFora', 2, 'Venda', 'v-origem-v2', 'Canonica', 'ControlePorFora', 2),
                ('lote-v2-sintetico', 'ControlePorFora', 2, 'Parcela', 'p-origem-v2', 'Canonica', 'ControlePorFora', 2),
                ('lote-v2-sintetico', 'ControlePorFora', 2, 'Recebimento', 'r-origem-v2', 'Canonica', 'ControlePorFora', 2);
            INSERT INTO TotaisLoteImportacaoV2
                (LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                 QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                 TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
            VALUES ('lote-v2-sintetico', 'Aba', 'PrejuizosParaLancamento2026', 0, 0, 0, 0, 0, 0, 0, 0);
            """);

        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(contexto,
            "SELECT COUNT(DISTINCT AbaOriginal || ':' || LinhaOriginal) FROM OrigensFisicasImportacaoV2 WHERE LoteId = 'lote-v2-sintetico';")));
        Assert.AreEqual(3L, Convert.ToInt64(await ConsultarEscalarAsync(contexto,
            "SELECT COUNT(*) FROM VinculosOrigensImportacaoV2 WHERE LoteId = 'lote-v2-sintetico';")));
        Assert.AreEqual(0L, Convert.ToInt64(await ConsultarEscalarAsync(contexto,
            "SELECT LinhasOriginaisConferidas FROM TotaisLoteImportacaoV2 WHERE LoteId = 'lote-v2-sintetico';")));
        Assert.AreEqual(0L, Convert.ToInt64(await ConsultarEscalarAsync(contexto, "SELECT COUNT(*) FROM pragma_foreign_key_check;")));

        await using var conexaoConsulta = new SqliteConnection($"Data Source={_caminhoBanco};Pooling=False");
        await conexaoConsulta.OpenAsync();
        var registroV2 = await LeitorRegistroLoteImportacaoSqlite.LerAsync(conexaoConsulta, null, "lote-v2-sintetico", CancellationToken.None);
        var totaisV2 = await LeitorRegistroLoteImportacaoSqlite.LerTotaisAsync(conexaoConsulta, null, "lote-v2-sintetico", registroV2!.VersaoFormato, CancellationToken.None);
        Assert.AreEqual(2, registroV2.VersaoFormato);
        Assert.AreEqual("Avaliacao", registroV2.Finalidade);
        Assert.AreEqual("Parcial", registroV2.EscopoSelecao);
        Assert.AreEqual(hash, registroV2.HashFonteSha256);
        Assert.AreEqual(hash, registroV2.DigestManifestoSha256);
        Assert.AreEqual(0L, totaisV2.Single().LinhasOriginaisConferidas);

        await AssertViolacaoConstraintAsync(() => ExecutarAsync(contexto,
            "INSERT INTO LotesImportacao (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada, Finalidade, EscopoSelecao, HashFonteSha256, DigestManifestoSha256) VALUES ('lote-v2-sem-hash', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa', 2, '2027-03-31', 'origem', 1, 'Avaliacao', 'Parcial', NULL, NULL);"));
        await AssertViolacaoConstraintAsync(() => ExecutarAsync(contexto,
            $"INSERT INTO LotesImportacao (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada, Finalidade, EscopoSelecao, HashFonteSha256, DigestManifestoSha256) VALUES ('lote-v2-versao-futura', '{hash}', 3, '2027-03-31', 'origem', 1, 'Avaliacao', 'Parcial', '{hash}', '{hash}');"));
        await AssertViolacaoConstraintAsync(() => ExecutarAsync(contexto,
            $"INSERT INTO LotesImportacao (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada, Finalidade) VALUES ('lote-v1-metadata', '{hash}', 1, '2027-03-31', 'origem', 1, 'Avaliacao');"));
        await AssertViolacaoConstraintAsync(() => ExecutarAsync(contexto,
            "INSERT INTO VinculosOrigensImportacaoV2 (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, EntidadeOrigemId, Papel, AbaCanonica, LinhaCanonica) VALUES ('lote-v2-sintetico', 'ControlePorFora', 2, 'Venda', 'inventado', 'Relacionada', 'JaEncerrados', 999);"));
        await AssertViolacaoConstraintAsync(() => ExecutarAsync(contexto,
            "INSERT INTO OrigensFisicasImportacaoV2 (LoteId, AbaOriginal, LinhaOriginal, Decisao, JustificativaCodigo) VALUES ('lote-v2-sintetico', 'JaEncerrados', 3, 'NaoFinanceira', NULL);"));
    }

    [TestMethod]
    public async Task Constraints_ValidamMetadadosCoordenadasMapeamentosETotaisDoLote()
    {
        await using var contexto = CriarContexto();
        await contexto.Database.MigrateAsync();
        await InserirIdentificadorAsync(contexto, "venda-mapeada", 0);
        await InserirVendaAsync(contexto, "venda-mapeada", 0, 10_000, "12345678909");
        await ExecutarAsync(
            contexto,
            """
            INSERT INTO LotesImportacao (
                LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada)
            VALUES ('lote-sintetico', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',
                    1, '2027-03-31', 'origem-sintetica-v1', 1);
            INSERT INTO TotaisLoteImportacao (
                LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
            VALUES ('lote-sintetico', 'Global', 'GLOBAL', NULL, 1, 1, 0, 10000, 0, 0, 0);
            INSERT INTO MapeamentosOrigem (LoteId, IdOrigem, TipoRegistro, IdInterno)
            VALUES ('lote-sintetico', 'venda-origem', 0, 'venda-mapeada');
            INSERT INTO OrigensImportacao (
                LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, VendaOrigemId, ParcelaOrigemId,
                RecebimentoOrigemId, Decisao, AbaCanonica, LinhaCanonica, JustificativaCodigo)
            VALUES ('lote-sintetico', 'ControlePorFora', 2, 'Venda', 'venda-origem', NULL,
                    NULL, 'Incluir', NULL, NULL, NULL);
            """);

        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT RevisaoConfirmada FROM LotesImportacao WHERE LoteId = 'lote-sintetico';")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT COUNT(*) FROM MapeamentosOrigem WHERE IdOrigem = 'venda-origem' AND IdInterno = 'venda-mapeada';")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT COUNT(*) FROM OrigensImportacao WHERE AbaOriginal = 'ControlePorFora' AND LinhaOriginal = 2;")));

        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(
                contexto,
                """
                INSERT INTO LotesImportacao (
                    LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada)
                VALUES ('lote-digest-invalido', 'nao-e-sha256', 1, '2027-03-31', 'origem-v1', 1);
                """));
        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(
                contexto,
                """
                INSERT INTO TotaisLoteImportacao (
                    LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                    QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                    TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
                VALUES ('lote-sintetico', 'Aba', 'ControlePorFora', NULL, 0, 0, 0, 0, 0, 0, 0);
                """));
        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(
                contexto,
                """
                INSERT INTO MapeamentosOrigem (LoteId, IdOrigem, TipoRegistro, IdInterno)
                VALUES ('lote-sintetico', 'id-interno-inexistente', 0, 'id-interno-inexistente');
                """));
        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(
                contexto,
                """
                INSERT INTO OrigensImportacao (
                    LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, VendaOrigemId, ParcelaOrigemId,
                    RecebimentoOrigemId, Decisao, AbaCanonica, LinhaCanonica, JustificativaCodigo)
                VALUES ('lote-sintetico', 'ControlePorFora', 2, 'Venda', 'venda-origem', NULL,
                        NULL, 'Incluir', NULL, NULL, NULL);
                """));
    }

    [TestMethod]
    public async Task MigrationNova_RecusaDowngradeQueDescartariaProvenienciaOuLotes()
    {
        await using var contexto = CriarContexto();
        await contexto.Database.MigrateAsync();
        var migrador = contexto.GetService<IMigrator>();

        await Assert.ThrowsExactlyAsync<NotSupportedException>(async () =>
            await migrador.MigrateAsync("20261126013015_Inicial"));

        Assert.AreEqual(3L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto, "SELECT COUNT(*) FROM __EFMigrationsHistory;")));
        Assert.AreEqual(1L, Convert.ToInt64(await ConsultarEscalarAsync(
            contexto,
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'LotesImportacao';")));
    }

    [TestMethod]
    public void FactoryDesignTime_ExigeCaminhoAbsolutoESemAbrirOuCriarArquivo()
    {
        var factory = new VendasDbContextFactory();

        using var contexto = factory.CreateDbContext(["--database", _caminhoBanco]);

        Assert.AreEqual("Microsoft.EntityFrameworkCore.Sqlite", contexto.Database.ProviderName);
        Assert.IsFalse(File.Exists(_caminhoBanco));
        Assert.ThrowsExactly<ArgumentException>(() =>
            factory.CreateDbContext(["--database", "relativo.db"]));
        Assert.IsFalse(File.Exists(_caminhoBanco));
    }

    [TestMethod]
    public async Task Constraints_RejeitamColisaoGlobalOrdemDuplicadaEValorForaDoLimite()
    {
        await using var contexto = CriarContexto();
        await contexto.Database.MigrateAsync();
        await InserirIdentificadorAsync(contexto, "venda-1", 0);
        await InserirIdentificadorAsync(contexto, "venda-2", 0);
        await InserirIdentificadorAsync(contexto, "venda-3", 0);
        await InserirVendaAsync(contexto, "venda-1", 0, 10_000, "12345678909");
        await InserirVendaAsync(contexto, "venda-2", 1, 20_000, "12345678909");

        var clientesComCpfRepetido = await ConsultarEscalarAsync(
            contexto,
            "SELECT COUNT(*) FROM Vendas WHERE ClienteCpf = '12345678909';");
        Assert.AreEqual(2L, Convert.ToInt64(clientesComCpfRepetido));

        await AssertViolacaoConstraintAsync(
            () => InserirIdentificadorAsync(contexto, "venda-1", 1));
        await AssertViolacaoConstraintAsync(
            () => InserirVendaAsync(contexto, "venda-3", 0, 30_000, "98765432100"));
        await AssertViolacaoConstraintAsync(
            () => InserirVendaAsync(contexto, "venda-3", 2, 9_007_199_254_740_992, "98765432100"));
        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(contexto, "UPDATE Vendas SET StatusAdministrativo = 99 WHERE Id = 'venda-1';"));
    }

    [TestMethod]
    public async Task Constraints_RejeitamNumeroDeParcelaEOrdemDeRecebimentoDuplicados()
    {
        await using var contexto = CriarContexto();
        await contexto.Database.MigrateAsync();
        await InserirIdentificadorAsync(contexto, "venda-1", 0);
        await InserirVendaAsync(contexto, "venda-1", 0, 10_000, "12345678909");
        await InserirIdentificadorAsync(contexto, "parcela-1", 1);
        await InserirIdentificadorAsync(contexto, "parcela-2", 1);
        await InserirParcelaAsync(contexto, "parcela-1", "venda-1", 1);
        await AssertViolacaoConstraintAsync(
            () => InserirParcelaAsync(contexto, "parcela-2", "venda-1", 1));

        await InserirIdentificadorAsync(contexto, "recebimento-1", 2);
        await InserirIdentificadorAsync(contexto, "recebimento-2", 2);
        await InserirRecebimentoAsync(contexto, "recebimento-1", "venda-1", 0);
        await AssertViolacaoConstraintAsync(
            () => InserirRecebimentoAsync(contexto, "recebimento-2", "venda-1", 0));
    }

    [TestMethod]
    public async Task ChavesCompostas_ImpedemAlocacaoDeParcelaDeOutraVenda()
    {
        await using var contexto = CriarContexto();
        await contexto.Database.MigrateAsync();
        await InserirIdentificadorAsync(contexto, "venda-1", 0);
        await InserirIdentificadorAsync(contexto, "venda-2", 0);
        await InserirVendaAsync(contexto, "venda-1", 0, 10_000, "12345678909");
        await InserirVendaAsync(contexto, "venda-2", 1, 10_000, "12345678909");
        await InserirIdentificadorAsync(contexto, "parcela-1", 1);
        await InserirIdentificadorAsync(contexto, "parcela-2", 1);
        await InserirParcelaAsync(contexto, "parcela-1", "venda-1", 1);
        await InserirParcelaAsync(contexto, "parcela-2", "venda-2", 1);
        await InserirIdentificadorAsync(contexto, "recebimento-1", 2);
        await InserirRecebimentoAsync(contexto, "recebimento-1", "venda-1", 0);

        await InserirAlocacaoAsync(contexto, "recebimento-1", "venda-1", "parcela-1", 0);

        await AssertViolacaoConstraintAsync(
            () => InserirAlocacaoAsync(contexto, "recebimento-1", "venda-1", "parcela-1", 0));
        await AssertViolacaoConstraintAsync(
            () => InserirAlocacaoAsync(contexto, "recebimento-1", "venda-1", "parcela-2", 1));
        await AssertViolacaoConstraintAsync(
            () => ExecutarAsync(contexto, "DELETE FROM Vendas WHERE Id = 'venda-1';"));
    }

    private VendasDbContext CriarContexto()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _caminhoBanco,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 5
        }.ToString();
        var options = new DbContextOptionsBuilder<VendasDbContext>()
            .UseSqlite(connectionString)
            .Options;

        return new VendasDbContext(options);
    }

    private async Task InserirIdentificadorAsync(VendasDbContext contexto, string id, int tipo) =>
        await ExecutarAsync(
            contexto,
            "INSERT INTO Identificadores (Id, Tipo) VALUES ($id, $tipo);",
            ("$id", id),
            ("$tipo", tipo));

    private async Task InserirVendaAsync(
        VendasDbContext contexto,
        string id,
        int ordem,
        long totalBaseCentavos,
        string cpf) =>
        await ExecutarAsync(
            contexto,
            """
            INSERT INTO Vendas (
                Id, Ordem, StatusAdministrativo, ClienteNome, ClienteCpf, ClienteTelefone,
                ClienteDescricao, DataVenda, ValorTotalBaseCentavos)
            VALUES ($id, $ordem, 0, 'Cliente Sintético', $cpf, '1198765432', NULL,
                    '2027-01-15', $total);
            """,
            ("$id", id),
            ("$ordem", ordem),
            ("$cpf", cpf),
            ("$total", totalBaseCentavos));

    private async Task InserirParcelaAsync(
        VendasDbContext contexto,
        string id,
        string vendaId,
        int numero) =>
        await ExecutarAsync(
            contexto,
            """
            INSERT INTO Parcelas (Id, VendaId, Numero, ValorBaseCentavos, Vencimento)
            VALUES ($id, $vendaId, $numero, 10000, '2027-02-15');
            """,
            ("$id", id),
            ("$vendaId", vendaId),
            ("$numero", numero));

    private async Task InserirRecebimentoAsync(
        VendasDbContext contexto,
        string id,
        string vendaId,
        int ordem) =>
        await ExecutarAsync(
            contexto,
            """
            INSERT INTO Recebimentos (
                Id, VendaId, Ordem, Data, Forma, Origem, ValorCentavos, AcrescimoCentavos, Observacao)
            VALUES ($id, $vendaId, $ordem, '2027-01-15', 0, 1, 10000, 0, NULL);
            """,
            ("$id", id),
            ("$vendaId", vendaId),
            ("$ordem", ordem));

    private async Task InserirAlocacaoAsync(
        VendasDbContext contexto,
        string recebimentoId,
        string vendaId,
        string parcelaId,
        int ordem) =>
        await ExecutarAsync(
            contexto,
            """
            INSERT INTO Alocacoes (RecebimentoId, Ordem, VendaId, ParcelaId, ValorCentavos)
            VALUES ($recebimentoId, $ordem, $vendaId, $parcelaId, 10000);
            """,
            ("$recebimentoId", recebimentoId),
            ("$ordem", ordem),
            ("$vendaId", vendaId),
            ("$parcelaId", parcelaId));

    private static async Task AssertViolacaoConstraintAsync(Func<Task> operacao)
    {
        try
        {
            await operacao();
            Assert.Fail("A operação deveria ter violado uma constraint SQLite.");
        }
        catch (SqliteException excecao)
        {
            Assert.AreEqual(19, excecao.SqliteErrorCode);
        }
    }

    private static async Task ExecutarAsync(
        VendasDbContext contexto,
        string sql,
        params (string Nome, object Valor)[] parametros)
    {
        var conexao = contexto.Database.GetDbConnection();
        if (conexao.State != ConnectionState.Open)
        {
            await conexao.OpenAsync();
        }

        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        foreach (var (nome, valor) in parametros)
        {
            var parametro = comando.CreateParameter();
            parametro.ParameterName = nome;
            parametro.Value = valor;
            comando.Parameters.Add(parametro);
        }

        await comando.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ConsultarEscalarAsync(VendasDbContext contexto, string sql)
    {
        var conexao = contexto.Database.GetDbConnection();
        if (conexao.State != ConnectionState.Open)
        {
            await conexao.OpenAsync();
        }

        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return await comando.ExecuteScalarAsync();
    }

    private static async Task<IReadOnlyList<string>> ConsultarStringsAsync(
        VendasDbContext contexto,
        string sql)
    {
        var conexao = contexto.Database.GetDbConnection();
        if (conexao.State != ConnectionState.Open)
        {
            await conexao.OpenAsync();
        }

        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        await using var leitor = await comando.ExecuteReaderAsync();
        var valores = new List<string>();
        while (await leitor.ReadAsync())
        {
            valores.Add(leitor.GetString(0));
        }

        return valores;
    }

    private static async Task<IReadOnlyDictionary<string, (string Tipo, bool PermiteNulo)>> ConsultarColunasAsync(
        VendasDbContext contexto,
        string tabela)
    {
        var conexao = contexto.Database.GetDbConnection();
        if (conexao.State != ConnectionState.Open)
        {
            await conexao.OpenAsync();
        }

        await using var comando = conexao.CreateCommand();
        comando.CommandText = $"PRAGMA table_info(\"{tabela}\");";
        await using var leitor = await comando.ExecuteReaderAsync();
        var colunas = new Dictionary<string, (string Tipo, bool PermiteNulo)>(StringComparer.Ordinal);
        while (await leitor.ReadAsync())
        {
            var nome = leitor.GetString(1);
            var tipo = leitor.GetString(2);
            var naoNulo = leitor.GetInt32(3) != 0;
            colunas.Add(nome, (tipo, !naoNulo));
        }

        return colunas;
    }
}
