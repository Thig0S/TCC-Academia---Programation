using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using VendasEmAberto.Aplicacao.Persistencia;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

namespace VendasEmAberto.IntegrationTests.Persistencia;

[TestClass]
public sealed class BackupBancoSqliteTests
{
    private readonly InicializadorSqlite _inicializador = new();
    private readonly BackupBancoSqlite _backup = new();
    private string _diretorioTemporario = string.Empty;
    private string _caminhoOrigem = string.Empty;
    private string _caminhoDestino = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-em-aberto-backup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_diretorioTemporario);
        _caminhoOrigem = Path.Combine(_diretorioTemporario, "origem.sqlite");
        _caminhoDestino = Path.Combine(_diretorioTemporario, "backup.sqlite");
    }

    [TestCleanup]
    public void LimparFixture()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_diretorioTemporario))
        {
            Directory.Delete(_diretorioTemporario, recursive: true);
        }
    }

    [TestMethod]
    public async Task CriarAsync_CopiaSnapshotConfirmadoEmWalComSchemaRevisaoELoteSemAlterarOrigem()
    {
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(
            await _inicializador.InicializarAsync(_caminhoOrigem));
        await using var conexaoOrigem = CriarConexao(_caminhoOrigem, SqliteOpenMode.ReadWrite);
        await conexaoOrigem.OpenAsync();
        await ExecutarAsync(conexaoOrigem, "PRAGMA journal_mode=WAL; PRAGMA wal_autocheckpoint=0;");
        await PrepararMetadadosSinteticosAsync(conexaoOrigem);

        var caminhoWal = $"{_caminhoOrigem}-wal";
        Assert.IsTrue(File.Exists(caminhoWal));
        Assert.IsGreaterThan(0L, new FileInfo(caminhoWal).Length);

        var resultado = await _backup.CriarAsync(_caminhoOrigem, _caminhoDestino);

        Assert.AreEqual(CodigoResultadoBackupSqlite.Criado, resultado.Codigo);
        Assert.IsTrue(File.Exists(_caminhoDestino));
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(_caminhoDestino)).Codigo);
        Assert.AreEqual(12L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM LotesImportacao WHERE LoteId = 'lote-backup-sintetico';"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM MapeamentosOrigem WHERE LoteId = 'lote-backup-sintetico';"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM OrigensFisicasImportacaoV2 WHERE LoteId = 'lote-v2-backup-sintetico' AND AbaOriginal = 'ControlePorFora' AND LinhaOriginal = 2;"));
        Assert.AreEqual(3L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM VinculosOrigensImportacaoV2 WHERE LoteId = 'lote-v2-backup-sintetico';"));
        Assert.AreEqual(7L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM TotaisLoteImportacaoV2 WHERE LoteId = 'lote-v2-backup-sintetico';"));
        Assert.AreEqual(2L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM LotesImportacao WHERE LoteId IN ('lote-backup-sintetico', 'lote-v2-backup-sintetico');"));
        Assert.AreEqual(3L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM TotaisLoteImportacaoV2 WHERE LoteId = 'lote-v2-backup-sintetico' AND LinhasOriginaisConferidas = 0;"));
        Assert.AreEqual(3L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM __EFMigrationsHistory;"));
        Assert.AreEqual(12L, await ConsultarEscalarAsync(
            _caminhoOrigem,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.IsTrue(File.Exists(caminhoWal));
        Assert.IsGreaterThan(0L, new FileInfo(caminhoWal).Length);
    }

    [TestMethod]
    public async Task CriarAsync_PreservaSchemaInicialSemAplicarMigration()
    {
        await CriarSchemaInicialSinteticoAsync();
        await ExecutarAsync(
            _caminhoOrigem,
            "INSERT INTO EstadoArmazenamento (Id, Revisao) VALUES (1, 37);");
        var bytesOrigemAntes = await File.ReadAllBytesAsync(_caminhoOrigem);

        var resultado = await _backup.CriarAsync(_caminhoOrigem, _caminhoDestino);

        Assert.AreEqual(CodigoResultadoBackupSqlite.Criado, resultado.Codigo);
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(_caminhoDestino)).Codigo);
        Assert.AreEqual(37L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoOrigem,
            "SELECT COUNT(*) FROM __EFMigrationsHistory;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM __EFMigrationsHistory;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'LotesImportacao';"));
        CollectionAssert.AreEqual(bytesOrigemAntes, await File.ReadAllBytesAsync(_caminhoOrigem));
    }

    [TestMethod]
    public async Task CriarAsync_RecusaDestinoExistenteIgualOuAliasDaOrigemSemSobrescrever()
    {
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(
            await _inicializador.InicializarAsync(_caminhoOrigem));
        var bytesOrigemAntes = await File.ReadAllBytesAsync(_caminhoOrigem);
        var conteudoDestinoExistente = new byte[] { 7, 3, 1, 9, 4 };
        await File.WriteAllBytesAsync(_caminhoDestino, conteudoDestinoExistente);

        var destinoExistente = await _backup.CriarAsync(_caminhoOrigem, _caminhoDestino);
        var mesmoCaminho = await _backup.CriarAsync(_caminhoOrigem, _caminhoOrigem);
        var alias = Path.Combine(_diretorioTemporario, "subdiretorio", "..", "origem.sqlite");
        var caminhoAlias = await _backup.CriarAsync(_caminhoOrigem, alias);

        Assert.AreEqual(CodigoResultadoBackupSqlite.DestinoExistente, destinoExistente.Codigo);
        Assert.AreEqual(CodigoResultadoBackupSqlite.DestinoExistente, mesmoCaminho.Codigo);
        Assert.AreEqual(CodigoResultadoBackupSqlite.DestinoExistente, caminhoAlias.Codigo);
        CollectionAssert.AreEqual(conteudoDestinoExistente, await File.ReadAllBytesAsync(_caminhoDestino));
        CollectionAssert.AreEqual(bytesOrigemAntes, await File.ReadAllBytesAsync(_caminhoOrigem));
    }

    [TestMethod]
    public async Task CriarAsync_RecusaSchemaDesconhecidoSemCriarBackupOuAlterarOrigem()
    {
        await ExecutarAsync(
            _caminhoOrigem,
            "CREATE TABLE TabelaAlheia (Id INTEGER PRIMARY KEY, Conteudo TEXT NOT NULL); " +
            "INSERT INTO TabelaAlheia (Id, Conteudo) VALUES (1, 'sintetico');");
        var bytesOrigemAntes = await File.ReadAllBytesAsync(_caminhoOrigem);

        var criar = await _backup.CriarAsync(_caminhoOrigem, _caminhoDestino);
        var verificar = await _backup.VerificarAsync(_caminhoOrigem);

        Assert.AreEqual(CodigoResultadoBackupSqlite.SchemaIncompativel, criar.Codigo);
        Assert.AreEqual(CodigoResultadoBackupSqlite.BackupInvalido, verificar.Codigo);
        Assert.IsFalse(File.Exists(_caminhoDestino));
        CollectionAssert.AreEqual(bytesOrigemAntes, await File.ReadAllBytesAsync(_caminhoOrigem));
    }

    [TestMethod]
    public async Task CriarAsync_RecusaHistoricoDeMigracaoFuturoSemMigrarOuAlterarOrigem()
    {
        await ExecutarAsync(
            _caminhoOrigem,
            "CREATE TABLE __EFMigrationsHistory (MigrationId TEXT NOT NULL CONSTRAINT PK_History PRIMARY KEY, " +
            "ProductVersion TEXT NOT NULL); " +
            "INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion) " +
            "VALUES ('99999999999999_Futura', '99.0.0');");
        var bytesOrigemAntes = await File.ReadAllBytesAsync(_caminhoOrigem);

        var resultado = await _backup.CriarAsync(_caminhoOrigem, _caminhoDestino);

        Assert.AreEqual(CodigoResultadoBackupSqlite.SchemaIncompativel, resultado.Codigo);
        Assert.IsFalse(File.Exists(_caminhoDestino));
        CollectionAssert.AreEqual(bytesOrigemAntes, await File.ReadAllBytesAsync(_caminhoOrigem));
    }

    [TestMethod]
    public async Task VerificarAsyncE_CriarAsync_RecusamBancoComViolacaoDeChaveEstrangeira()
    {
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(
            await _inicializador.InicializarAsync(_caminhoOrigem));
        await using (var conexao = CriarConexao(_caminhoOrigem, SqliteOpenMode.ReadWrite))
        {
            await conexao.OpenAsync();
            await ExecutarAsync(conexao, "PRAGMA foreign_keys = OFF;");
            await ExecutarAsync(conexao, """
                INSERT INTO Recebimentos
                    (Id, VendaId, Ordem, Data, Forma, Origem, Proveniencia,
                     ValorCentavos, AcrescimoCentavos, Observacao)
                VALUES
                    ('recebimento-orfao-sintetico', 'venda-ausente-sintetica', 0,
                     '2027-01-01', 0, 1, 0, 10000, 0, '');
                """);
        }

        var bytesOrigemAntes = await File.ReadAllBytesAsync(_caminhoOrigem);
        var verificar = await _backup.VerificarAsync(_caminhoOrigem);
        var criar = await _backup.CriarAsync(_caminhoOrigem, _caminhoDestino);

        Assert.AreEqual(CodigoResultadoBackupSqlite.BackupInvalido, verificar.Codigo);
        Assert.AreEqual(CodigoResultadoBackupSqlite.OrigemInvalida, criar.Codigo);
        Assert.IsFalse(File.Exists(_caminhoDestino));
        CollectionAssert.AreEqual(bytesOrigemAntes, await File.ReadAllBytesAsync(_caminhoOrigem));
    }

    [TestMethod]
    public async Task CriarAsync_RecusaQuandoLeaseCooperativoDaOrigemEstaOcupado()
    {
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(
            await _inicializador.InicializarAsync(_caminhoOrigem));
        using var lease = LeaseBancoSqlite.TentarAdquirir(_caminhoOrigem);
        Assert.IsNotNull(lease);

        var resultado = await _backup.CriarAsync(_caminhoOrigem, _caminhoDestino);

        Assert.AreEqual(CodigoResultadoBackupSqlite.BancoOcupado, resultado.Codigo);
        Assert.IsFalse(File.Exists(_caminhoDestino));
    }

    [TestMethod]
    public async Task VerificarAsync_RecusaArquivoCorrompidoSemPublicaLoComoBackupValido()
    {
        var bytesCorrompidos = System.Text.Encoding.UTF8.GetBytes("conteudo sintético que não é SQLite");
        await File.WriteAllBytesAsync(_caminhoOrigem, bytesCorrompidos);

        var resultado = await _backup.VerificarAsync(_caminhoOrigem);

        Assert.AreEqual(CodigoResultadoBackupSqlite.BackupInvalido, resultado.Codigo);
        CollectionAssert.AreEqual(bytesCorrompidos, await File.ReadAllBytesAsync(_caminhoOrigem));
        Assert.IsFalse(File.Exists(_caminhoDestino));
    }

    [TestMethod]
    public async Task CriarAsync_RecusaQuandoAcessoAoArquivoFonteEstaNegado()
    {
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(
            await _inicializador.InicializarAsync(_caminhoOrigem));
        var bytesOrigemAntes = await File.ReadAllBytesAsync(_caminhoOrigem);
        CodigoResultadoBackupSqlite codigo;

        await using (new FileStream(
            _caminhoOrigem,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None))
        {
            codigo = (await _backup.CriarAsync(_caminhoOrigem, _caminhoDestino)).Codigo;
        }

        Assert.AreEqual(CodigoResultadoBackupSqlite.AcessoNegado, codigo);
        Assert.IsFalse(File.Exists(_caminhoDestino));
        CollectionAssert.AreEqual(bytesOrigemAntes, await File.ReadAllBytesAsync(_caminhoOrigem));
    }

    private async Task CriarSchemaInicialSinteticoAsync()
    {
        var opcoes = new DbContextOptionsBuilder<VendasDbContext>()
            .UseSqlite(new SqliteConnectionStringBuilder
            {
                DataSource = _caminhoOrigem,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true,
                Pooling = false
            }.ToString())
            .Options;
        await using var contexto = new VendasDbContext(opcoes);
        await contexto.GetService<IMigrator>().MigrateAsync("20261126013015_Inicial");
    }

    private static async Task PrepararMetadadosSinteticosAsync(SqliteConnection conexao)
    {
        await ExecutarAsync(conexao, """
            UPDATE EstadoArmazenamento SET Revisao = 12 WHERE Id = 1;
            INSERT INTO Identificadores (Id, Tipo) VALUES ('id-interno-backup', 0);
            INSERT INTO LotesImportacao
                (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada)
            VALUES
                ('lote-backup-sintetico', 'cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc',
                 1, '2027-04-30', 'xlsx-sintetico-v1', 7);
            INSERT INTO TotaisLoteImportacao
                (LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                 QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                 TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
            VALUES
                ('lote-backup-sintetico', 'Global', 'GLOBAL', NULL, 0, 0, 0, 0, 0, 0, 0),
                ('lote-backup-sintetico', 'Aba', 'ControlePorFora', 1, 0, 0, 0, 0, 0, 0, 0),
                ('lote-backup-sintetico', 'Aba', 'PrejuizosParaLancamento2026', 1, 0, 0, 0, 0, 0, 0, 0),
                ('lote-backup-sintetico', 'Aba', 'PrejuizosJaLancados', 1, 0, 0, 0, 0, 0, 0, 0),
                ('lote-backup-sintetico', 'Aba', 'JaEncerrados', 1, 0, 0, 0, 0, 0, 0, 0),
                ('lote-backup-sintetico', 'Status', 'Ativo', NULL, 0, 0, 0, 0, 0, 0, 0),
                ('lote-backup-sintetico', 'Status', 'Prejuizo', NULL, 0, 0, 0, 0, 0, 0, 0);
            INSERT INTO OrigensImportacao
                (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, VendaOrigemId, ParcelaOrigemId,
                 RecebimentoOrigemId, Decisao, AbaCanonica, LinhaCanonica, JustificativaCodigo)
            VALUES
                ('lote-backup-sintetico', 'ControlePorFora', 2, 'Outro', NULL, NULL, NULL,
                 'NaoFinanceira', NULL, NULL, NULL);
            INSERT INTO MapeamentosOrigem (LoteId, IdOrigem, TipoRegistro, IdInterno)
            VALUES ('lote-backup-sintetico', 'id-origem-backup', 0, 'id-interno-backup');
            INSERT INTO LotesImportacao
                (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem,
                 RevisaoConfirmada, Finalidade, EscopoSelecao, HashFonteSha256, DigestManifestoSha256)
            VALUES
                ('lote-v2-backup-sintetico', 'eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee',
                 2, '2027-04-30', 'pacote-sintetico-v2', 8, 'Avaliacao', 'Parcial',
                 'ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff',
                 '9999999999999999999999999999999999999999999999999999999999999999');
            INSERT INTO OrigensFisicasImportacaoV2
                (LoteId, AbaOriginal, LinhaOriginal, Decisao, JustificativaCodigo)
            VALUES ('lote-v2-backup-sintetico', 'ControlePorFora', 2, 'Incluir', NULL);
            INSERT INTO VinculosOrigensImportacaoV2
                (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, EntidadeOrigemId, Papel, AbaCanonica, LinhaCanonica)
            VALUES
                ('lote-v2-backup-sintetico', 'ControlePorFora', 2, 'Venda', 'v-origem-v2-backup', 'Canonica', 'ControlePorFora', 2),
                ('lote-v2-backup-sintetico', 'ControlePorFora', 2, 'Parcela', 'p-origem-v2-backup', 'Canonica', 'ControlePorFora', 2),
                ('lote-v2-backup-sintetico', 'ControlePorFora', 2, 'Recebimento', 'r-origem-v2-backup', 'Canonica', 'ControlePorFora', 2);
            INSERT INTO TotaisLoteImportacaoV2
                (LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                 QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                 TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
            VALUES
                ('lote-v2-backup-sintetico', 'Global', 'GLOBAL', NULL, 1, 1, 1, 10000, 0, 0, 0),
                ('lote-v2-backup-sintetico', 'Aba', 'ControlePorFora', 1, 1, 1, 1, 10000, 0, 0, 0),
                ('lote-v2-backup-sintetico', 'Aba', 'PrejuizosParaLancamento2026', 0, 0, 0, 0, 0, 0, 0, 0),
                ('lote-v2-backup-sintetico', 'Aba', 'PrejuizosJaLancados', 0, 0, 0, 0, 0, 0, 0, 0),
                ('lote-v2-backup-sintetico', 'Aba', 'JaEncerrados', 0, 0, 0, 0, 0, 0, 0, 0),
                ('lote-v2-backup-sintetico', 'Status', 'Ativo', NULL, 1, 1, 1, 10000, 0, 0, 0),
                ('lote-v2-backup-sintetico', 'Status', 'Prejuizo', NULL, 0, 0, 0, 0, 0, 0, 0);
            """);
    }

    private async Task<long> ConsultarEscalarAsync(string caminho, string sql)
    {
        await using var conexao = CriarConexao(caminho, SqliteOpenMode.ReadOnly);
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return Convert.ToInt64(await comando.ExecuteScalarAsync());
    }

    private static async Task ExecutarAsync(string caminho, string sql)
    {
        await using var conexao = CriarConexao(caminho, SqliteOpenMode.ReadWriteCreate);
        await conexao.OpenAsync();
        await ExecutarAsync(conexao, sql);
    }

    private static async Task ExecutarAsync(SqliteConnection conexao, string sql)
    {
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        await comando.ExecuteNonQueryAsync();
    }

    private static SqliteConnection CriarConexao(string caminho, SqliteOpenMode modo) =>
        new(new SqliteConnectionStringBuilder
        {
            DataSource = caminho,
            Mode = modo,
            ForeignKeys = true,
            Pooling = false
        }.ToString());
}
