using System.Text;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using VendasEmAberto.Aplicacao.Funcionalidades.Vendas.CadastrarVenda;
using VendasEmAberto.Aplicacao.Funcionalidades.Vendas.ConsultarColecaoVendas;
using VendasEmAberto.Aplicacao.Persistencia;
using VendasEmAberto.Dominio.Vendas;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

namespace VendasEmAberto.IntegrationTests.Persistencia;

[TestClass]
public sealed class RestauradorBancoSqliteTests
{
    private readonly InicializadorSqlite _inicializador = new();
    private readonly BackupBancoSqlite _backup = new();
    private string _diretorioTemporario = string.Empty;
    private string _caminhoBackup = string.Empty;
    private string _caminhoDestino = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-em-aberto-restore-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_diretorioTemporario);
        _caminhoBackup = Path.Combine(_diretorioTemporario, "backup.sqlite");
        _caminhoDestino = Path.Combine(_diretorioTemporario, "destino.sqlite");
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
    public async Task RestaurarAsync_PublicaBackupVerificadoEPreservaDestinoAnteriorComIdentificadorReconhecivel()
    {
        var caminhoOrigem = Path.Combine(_diretorioTemporario, "origem.sqlite");
        await CriarBancoAsync(caminhoOrigem, revisao: 41, incluirLote: true);
        await CriarBancoAsync(_caminhoDestino, revisao: 90, incluirLote: false);
        await CriarBackupAsync(caminhoOrigem);
        var bytesBackupAntes = await File.ReadAllBytesAsync(_caminhoBackup);

        var resultado = await new RestauradorBancoSqlite().RestaurarAsync(
            _caminhoBackup,
            _caminhoDestino,
            confirmarSubstituicao: true);

        Assert.AreEqual(CodigoResultadoRestauracaoSqlite.Restaurado, resultado.Codigo);
        Assert.IsTrue(resultado.Sucesso);
        Assert.IsNotNull(resultado.NomeSalvaguarda);
        Assert.IsFalse(Path.IsPathRooted(resultado.NomeSalvaguarda));
        var caminhoSalvaguarda = Path.Combine(_diretorioTemporario, resultado.NomeSalvaguarda);
        Assert.IsTrue(File.Exists(caminhoSalvaguarda));
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(_caminhoDestino)).Codigo);
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(caminhoSalvaguarda)).Codigo);

        Assert.AreEqual(41L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM Identificadores WHERE Id = 'id-interno-restore' AND Tipo = 0;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM LotesImportacao WHERE LoteId = 'lote-restore-sintetico';"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM MapeamentosOrigem WHERE LoteId = 'lote-restore-sintetico' AND IdOrigem = 'id-origem-restore' AND IdInterno = 'id-interno-restore';"));
        Assert.AreEqual(2L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM LotesImportacao WHERE LoteId IN ('lote-restore-sintetico', 'lote-v2-restore-sintetico');"));
        Assert.AreEqual(2L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT VersaoFormato FROM LotesImportacao WHERE LoteId = 'lote-v2-restore-sintetico' AND Finalidade = 'Avaliacao' AND EscopoSelecao = 'Parcial' AND HashFonteSha256 = 'ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff' AND DigestManifestoSha256 = '9999999999999999999999999999999999999999999999999999999999999999';"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM OrigensFisicasImportacaoV2 WHERE LoteId = 'lote-v2-restore-sintetico' AND AbaOriginal = 'ControlePorFora' AND LinhaOriginal = 2 AND Decisao = 'Incluir';"));
        Assert.AreEqual(3L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM VinculosOrigensImportacaoV2 WHERE LoteId = 'lote-v2-restore-sintetico';"));
        Assert.AreEqual(7L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM TotaisLoteImportacaoV2 WHERE LoteId = 'lote-v2-restore-sintetico';"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT COUNT(*) FROM TotaisLoteImportacaoV2 WHERE LoteId = 'lote-v2-restore-sintetico' AND CodigoEscopo = 'PrejuizosParaLancamento2026' AND LinhasOriginaisConferidas = 0;"));
        Assert.AreEqual(90L, await ConsultarEscalarAsync(
            caminhoSalvaguarda,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            caminhoSalvaguarda,
            "SELECT COUNT(*) FROM LotesImportacao;"));
        CollectionAssert.AreEqual(bytesBackupAntes, await File.ReadAllBytesAsync(_caminhoBackup));
        Assert.IsFalse(File.Exists($"{_caminhoDestino}-wal"));
        Assert.IsFalse(File.Exists($"{_caminhoDestino}-shm"));
        Assert.IsFalse(File.Exists($"{_caminhoDestino}-journal"));
    }

    [TestMethod]
    public async Task RestaurarAsync_ReaberturaPreservaIdValorERevisaoDaVendaSintetica()
    {
        var caminhoOrigem = Path.Combine(_diretorioTemporario, "origem-venda.sqlite");
        await CriarBancoAsync(caminhoOrigem, revisao: 0, incluirLote: false);
        await CriarBancoAsync(_caminhoDestino, revisao: 90, incluirLote: false);
        var referencia = new DateOnly(2027, 2, 1);
        string vendaId;

        await using (var origem = await HostApiFixture.CriarAsync(caminhoBanco: caminhoOrigem))
        {
            var cadastro = await origem.Servicos.GetRequiredService<ISender>().Send(new CadastrarVendaCommand(
                "Cliente Sintético Restauração",
                "52998224725",
                "11987654321",
                null,
                new DateOnly(2027, 1, 10),
                12_345,
                2,
                referencia,
                0));

            Assert.IsTrue(cadastro.IsSuccess);
            Assert.AreEqual(1L, cadastro.Value.Resumo.Revisao);
            vendaId = cadastro.Value.Resumo.Id;
        }

        await CriarBackupAsync(caminhoOrigem);
        var restauracao = await new RestauradorBancoSqlite().RestaurarAsync(
            _caminhoBackup,
            _caminhoDestino,
            confirmarSubstituicao: true);
        Assert.AreEqual(CodigoResultadoRestauracaoSqlite.Restaurado, restauracao.Codigo);

        await using var reaberta = await HostApiFixture.CriarAsync(caminhoBanco: _caminhoDestino);
        var consulta = await reaberta.Servicos.GetRequiredService<ISender>().Send(
            new ConsultarColecaoVendasQuery(ColecaoVendas.Abertas, referencia));

        Assert.IsTrue(consulta.IsSuccess);
        Assert.AreEqual(1L, consulta.Value.Revisao);
        var venda = consulta.Value.Vendas.Single();
        Assert.AreEqual(vendaId, venda.Id);
        Assert.AreEqual(12_345L, venda.ValorTotalBaseCentavos);
        Assert.AreEqual("Cliente Sintético Restauração", venda.Cliente.Nome);
    }

    [TestMethod]
    public async Task RestaurarAsync_ExigeConfirmacaoAntesDeQualquerAlteracao()
    {
        var caminhoOrigem = Path.Combine(_diretorioTemporario, "origem.sqlite");
        await CriarBancoAsync(caminhoOrigem, revisao: 41, incluirLote: true);
        await CriarBancoAsync(_caminhoDestino, revisao: 90, incluirLote: false);
        await CriarBackupAsync(caminhoOrigem);
        var bytesDestinoAntes = await File.ReadAllBytesAsync(_caminhoDestino);

        var resultado = await new RestauradorBancoSqlite().RestaurarAsync(
            _caminhoBackup,
            _caminhoDestino,
            confirmarSubstituicao: false);

        Assert.AreEqual(CodigoResultadoRestauracaoSqlite.ConfirmacaoObrigatoria, resultado.Codigo);
        Assert.AreEqual(90L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        CollectionAssert.AreEqual(bytesDestinoAntes, await File.ReadAllBytesAsync(_caminhoDestino));
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.salvaguarda-*.sqlite").Any());
    }

    [TestMethod]
    public async Task RestaurarAsync_RecusaLeaseOcupadoSemTocarNoDestinoOuBackup()
    {
        var caminhoOrigem = Path.Combine(_diretorioTemporario, "origem.sqlite");
        await CriarBancoAsync(caminhoOrigem, revisao: 41, incluirLote: true);
        await CriarBancoAsync(_caminhoDestino, revisao: 90, incluirLote: false);
        await CriarBackupAsync(caminhoOrigem);
        var bytesDestinoAntes = await File.ReadAllBytesAsync(_caminhoDestino);
        var bytesBackupAntes = await File.ReadAllBytesAsync(_caminhoBackup);
        using var lease = LeaseBancoSqlite.TentarAdquirir(_caminhoDestino);
        Assert.IsNotNull(lease);

        var resultado = await new RestauradorBancoSqlite().RestaurarAsync(
            _caminhoBackup,
            _caminhoDestino,
            confirmarSubstituicao: true);

        Assert.AreEqual(CodigoResultadoRestauracaoSqlite.BancoOcupado, resultado.Codigo);
        CollectionAssert.AreEqual(bytesDestinoAntes, await File.ReadAllBytesAsync(_caminhoDestino));
        CollectionAssert.AreEqual(bytesBackupAntes, await File.ReadAllBytesAsync(_caminhoBackup));
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.salvaguarda-*.sqlite").Any());
    }

    [TestMethod]
    public async Task RestaurarAsync_RecusaConexaoAtivaComWALSemApagarAuxiliaresEDeixaSalvaguarda()
    {
        var caminhoOrigem = Path.Combine(_diretorioTemporario, "origem.sqlite");
        await CriarBancoAsync(caminhoOrigem, revisao: 41, incluirLote: true);
        await CriarBancoAsync(_caminhoDestino, revisao: 90, incluirLote: false);
        await CriarBackupAsync(caminhoOrigem);

        await using var conexaoAtiva = CriarConexao(_caminhoDestino, SqliteOpenMode.ReadWrite);
        await conexaoAtiva.OpenAsync();
        await ExecutarAsync(conexaoAtiva, "PRAGMA journal_mode=WAL; PRAGMA wal_autocheckpoint=0;");
        await ExecutarAsync(conexaoAtiva, "UPDATE EstadoArmazenamento SET Revisao = 91 WHERE Id = 1;");
        await ExecutarAsync(conexaoAtiva, "BEGIN; SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;");
        Assert.IsTrue(File.Exists($"{_caminhoDestino}-wal"));
        Assert.IsTrue(File.Exists($"{_caminhoDestino}-shm"));
        Assert.IsGreaterThan(0L, new FileInfo($"{_caminhoDestino}-wal").Length);

        var resultado = await new RestauradorBancoSqlite().RestaurarAsync(
            _caminhoBackup,
            _caminhoDestino,
            confirmarSubstituicao: true);

        Assert.AreEqual(
            CodigoResultadoRestauracaoSqlite.ConexoesOuArquivosAuxiliaresAtivos,
            resultado.Codigo);
        Assert.IsNotNull(resultado.NomeSalvaguarda);
        Assert.AreEqual(91L, await ConsultarEscalarAsync(
            Path.Combine(_diretorioTemporario, resultado.NomeSalvaguarda),
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.IsTrue(File.Exists($"{_caminhoDestino}-wal"));
        Assert.IsTrue(File.Exists($"{_caminhoDestino}-shm"));
        await ExecutarAsync(conexaoAtiva, "ROLLBACK;");
    }

    [TestMethod]
    public async Task RestaurarAsync_RecusaDestinoIncompativelSemAlterarOuSubstituirArquivo()
    {
        var caminhoOrigem = Path.Combine(_diretorioTemporario, "origem.sqlite");
        await CriarBancoAsync(caminhoOrigem, revisao: 41, incluirLote: true);
        await CriarBackupAsync(caminhoOrigem);
        var conteudoIncompativel = Encoding.UTF8.GetBytes("banco alheio sintético");
        await File.WriteAllBytesAsync(_caminhoDestino, conteudoIncompativel);

        var resultado = await new RestauradorBancoSqlite().RestaurarAsync(
            _caminhoBackup,
            _caminhoDestino,
            confirmarSubstituicao: true);

        Assert.AreEqual(CodigoResultadoRestauracaoSqlite.DestinoIncompativel, resultado.Codigo);
        CollectionAssert.AreEqual(conteudoIncompativel, await File.ReadAllBytesAsync(_caminhoDestino));
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.salvaguarda-*.sqlite").Any());
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(_caminhoBackup)).Codigo);
    }

    [TestMethod]
    public async Task RestaurarAsync_RecusaBackupCorrompidoSemAlterarDestinoOuProduzirSalvaguarda()
    {
        await CriarBancoAsync(_caminhoDestino, revisao: 90, incluirLote: false);
        var bytesDestinoAntes = await File.ReadAllBytesAsync(_caminhoDestino);
        await File.WriteAllBytesAsync(_caminhoBackup, Encoding.UTF8.GetBytes("backup sintético inválido"));

        var resultado = await new RestauradorBancoSqlite().RestaurarAsync(
            _caminhoBackup,
            _caminhoDestino,
            confirmarSubstituicao: true);

        Assert.AreEqual(CodigoResultadoRestauracaoSqlite.BackupInvalido, resultado.Codigo);
        CollectionAssert.AreEqual(bytesDestinoAntes, await File.ReadAllBytesAsync(_caminhoDestino));
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.salvaguarda-*.sqlite").Any());
    }

    [TestMethod]
    public async Task RestaurarAsync_FalhaAntesDaSubstituicaoMantemDestinoBackupESalvaguardaVerificaveis()
    {
        var caminhoOrigem = Path.Combine(_diretorioTemporario, "origem.sqlite");
        await CriarBancoAsync(caminhoOrigem, revisao: 41, incluirLote: true);
        await CriarBancoAsync(_caminhoDestino, revisao: 90, incluirLote: false);
        await CriarBackupAsync(caminhoOrigem);

        var restaurador = new RestauradorBancoSqlite(_backup, new PublicadorQueFalha());
        var resultado = await restaurador.RestaurarAsync(
            _caminhoBackup,
            _caminhoDestino,
            confirmarSubstituicao: true);

        Assert.AreEqual(CodigoResultadoRestauracaoSqlite.FalhaPublicacao, resultado.Codigo);
        Assert.IsNotNull(resultado.NomeSalvaguarda);
        var caminhoSalvaguarda = Path.Combine(_diretorioTemporario, resultado.NomeSalvaguarda);
        Assert.AreEqual(90L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(90L, await ConsultarEscalarAsync(
            caminhoSalvaguarda,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(caminhoSalvaguarda)).Codigo);
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(_caminhoBackup)).Codigo);
        Assert.IsFalse(File.Exists($"{_caminhoDestino}-wal"));
        Assert.IsFalse(File.Exists($"{_caminhoDestino}-shm"));
        Assert.IsFalse(File.Exists($"{_caminhoDestino}-journal"));
    }

    [TestMethod]
    public async Task RestaurarAsync_FalhaDeRespostaAposPublicacaoRetornaIndeterminadoSemDescartarSalvaguarda()
    {
        var caminhoOrigem = Path.Combine(_diretorioTemporario, "origem.sqlite");
        await CriarBancoAsync(caminhoOrigem, revisao: 41, incluirLote: true);
        await CriarBancoAsync(_caminhoDestino, revisao: 90, incluirLote: false);
        await CriarBackupAsync(caminhoOrigem);

        var restaurador = new RestauradorBancoSqlite(_backup, new PublicadorQuePublicaEDepoisFalha());
        var resultado = await restaurador.RestaurarAsync(
            _caminhoBackup,
            _caminhoDestino,
            confirmarSubstituicao: true);

        Assert.AreEqual(CodigoResultadoRestauracaoSqlite.ConfirmacaoIndeterminada, resultado.Codigo);
        Assert.IsNotNull(resultado.NomeSalvaguarda);
        var caminhoSalvaguarda = Path.Combine(_diretorioTemporario, resultado.NomeSalvaguarda);
        Assert.AreEqual(41L, await ConsultarEscalarAsync(
            _caminhoDestino,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(90L, await ConsultarEscalarAsync(
            caminhoSalvaguarda,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(_caminhoBackup)).Codigo);
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(caminhoSalvaguarda)).Codigo);
    }

    private async Task CriarBancoAsync(string caminho, long revisao, bool incluirLote)
    {
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(
            await _inicializador.InicializarAsync(caminho));
        var sql = $"UPDATE EstadoArmazenamento SET Revisao = {revisao} WHERE Id = 1;";
        if (incluirLote)
        {
            sql += """
                INSERT INTO Identificadores (Id, Tipo) VALUES ('id-interno-restore', 0);
                INSERT INTO LotesImportacao
                    (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada)
                VALUES
                    ('lote-restore-sintetico', 'dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd',
                     1, '2027-04-30', 'xlsx-sintetico-v1', 7);
                INSERT INTO TotaisLoteImportacao
                    (LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                     QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                     TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
                VALUES
                    ('lote-restore-sintetico', 'Global', 'GLOBAL', NULL, 0, 0, 0, 0, 0, 0, 0),
                    ('lote-restore-sintetico', 'Aba', 'ControlePorFora', 1, 0, 0, 0, 0, 0, 0, 0),
                    ('lote-restore-sintetico', 'Aba', 'PrejuizosParaLancamento2026', 1, 0, 0, 0, 0, 0, 0, 0),
                    ('lote-restore-sintetico', 'Aba', 'PrejuizosJaLancados', 1, 0, 0, 0, 0, 0, 0, 0),
                    ('lote-restore-sintetico', 'Aba', 'JaEncerrados', 1, 0, 0, 0, 0, 0, 0, 0),
                    ('lote-restore-sintetico', 'Status', 'Ativo', NULL, 0, 0, 0, 0, 0, 0, 0),
                    ('lote-restore-sintetico', 'Status', 'Prejuizo', NULL, 0, 0, 0, 0, 0, 0, 0);
                INSERT INTO OrigensImportacao
                    (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, VendaOrigemId, ParcelaOrigemId,
                     RecebimentoOrigemId, Decisao, AbaCanonica, LinhaCanonica, JustificativaCodigo)
                VALUES
                    ('lote-restore-sintetico', 'ControlePorFora', 2, 'Outro', NULL, NULL, NULL,
                     'NaoFinanceira', NULL, NULL, NULL);
                INSERT INTO MapeamentosOrigem (LoteId, IdOrigem, TipoRegistro, IdInterno)
                VALUES ('lote-restore-sintetico', 'id-origem-restore', 0, 'id-interno-restore');
                INSERT INTO LotesImportacao
                    (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem,
                     RevisaoConfirmada, Finalidade, EscopoSelecao, HashFonteSha256, DigestManifestoSha256)
                VALUES
                    ('lote-v2-restore-sintetico', 'eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee',
                     2, '2027-04-30', 'pacote-sintetico-v2', 8, 'Avaliacao', 'Parcial',
                     'ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff',
                     '9999999999999999999999999999999999999999999999999999999999999999');
                INSERT INTO OrigensFisicasImportacaoV2
                    (LoteId, AbaOriginal, LinhaOriginal, Decisao, JustificativaCodigo)
                VALUES ('lote-v2-restore-sintetico', 'ControlePorFora', 2, 'Incluir', NULL);
                INSERT INTO VinculosOrigensImportacaoV2
                    (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, EntidadeOrigemId, Papel, AbaCanonica, LinhaCanonica)
                VALUES
                    ('lote-v2-restore-sintetico', 'ControlePorFora', 2, 'Venda', 'v-origem-v2-restore', 'Canonica', 'ControlePorFora', 2),
                    ('lote-v2-restore-sintetico', 'ControlePorFora', 2, 'Parcela', 'p-origem-v2-restore', 'Canonica', 'ControlePorFora', 2),
                    ('lote-v2-restore-sintetico', 'ControlePorFora', 2, 'Recebimento', 'r-origem-v2-restore', 'Canonica', 'ControlePorFora', 2);
                INSERT INTO TotaisLoteImportacaoV2
                    (LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                     QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                     TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
                VALUES
                    ('lote-v2-restore-sintetico', 'Global', 'GLOBAL', NULL, 1, 1, 1, 10000, 0, 0, 0),
                    ('lote-v2-restore-sintetico', 'Aba', 'ControlePorFora', 1, 1, 1, 1, 10000, 0, 0, 0),
                    ('lote-v2-restore-sintetico', 'Aba', 'PrejuizosParaLancamento2026', 0, 0, 0, 0, 0, 0, 0, 0),
                    ('lote-v2-restore-sintetico', 'Aba', 'PrejuizosJaLancados', 0, 0, 0, 0, 0, 0, 0, 0),
                    ('lote-v2-restore-sintetico', 'Aba', 'JaEncerrados', 0, 0, 0, 0, 0, 0, 0, 0),
                    ('lote-v2-restore-sintetico', 'Status', 'Ativo', NULL, 1, 1, 1, 10000, 0, 0, 0),
                    ('lote-v2-restore-sintetico', 'Status', 'Prejuizo', NULL, 0, 0, 0, 0, 0, 0, 0);
                """;
        }

        await ExecutarAsync(caminho, sql);
    }

    private async Task CriarBackupAsync(string caminhoOrigem)
    {
        var resultado = await _backup.CriarAsync(caminhoOrigem, _caminhoBackup);
        Assert.AreEqual(CodigoResultadoBackupSqlite.Criado, resultado.Codigo);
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
        await using var conexao = CriarConexao(caminho, SqliteOpenMode.ReadWrite);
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

    private sealed class PublicadorQueFalha : IPublicadorRestauracaoSqlite
    {
        public void SubstituirAtomico(string candidato, string destino) =>
            throw new IOException("Falha sintética antes da publicação.");
    }

    private sealed class PublicadorQuePublicaEDepoisFalha : IPublicadorRestauracaoSqlite
    {
        public void SubstituirAtomico(string candidato, string destino)
        {
            File.Replace(candidato, destino, destinationBackupFileName: null);
            throw new IOException("Falha sintética após publicação, antes da resposta.");
        }
    }
}
