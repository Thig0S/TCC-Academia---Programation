using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Storage;
using VendasEmAberto.Aplicacao.Comum.Identificadores;
using VendasEmAberto.Aplicacao.Persistencia;
using VendasEmAberto.Dominio.Projecoes;
using VendasEmAberto.Dominio.Recebimentos;
using VendasEmAberto.Dominio.Valores;
using VendasEmAberto.Dominio.Vendas;
using VendasEmAberto.Infraestrutura.Importacao;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

namespace VendasEmAberto.IntegrationTests.Persistencia;

[TestClass]
public sealed class AplicadorLoteImportacaoSqliteTests
{
    private static readonly DateOnly Referencia = new(2027, 4, 30);
    private readonly InicializadorSqlite _inicializador = new();
    private readonly BackupBancoSqlite _backup = new();
    private readonly ArmazenamentoVendasSqlite _armazenamento = new();
    private string _diretorioTemporario = string.Empty;
    private string _caminhoBanco = string.Empty;
    private string _caminhoBackup = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-em-aberto-importacao-lote-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_diretorioTemporario);
        _caminhoBanco = Path.Combine(_diretorioTemporario, "destino.sqlite");
        _caminhoBackup = Path.Combine(_diretorioTemporario, "antes.sqlite");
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
    public async Task AplicarAsync_GravaSnapshotProvenienciaMapeamentosTotaisELoteNaMesmaRevisaoEReabre()
    {
        await PrepararBancoVazioAsync(_caminhoBanco);
        await CriarBackupAsync(_caminhoBanco, _caminhoBackup);
        var planilha = CriarPlanilhaSintetica();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        Assert.IsTrue(previa.PodeAplicar, Descrever(previa.Erros));

        var aplicador = new AplicadorLoteImportacaoSqlite(
            _backup,
            new GeradorIdentificadoresSequencial());
        var resultado = await aplicador.AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.Aplicado, resultado.Codigo);
        Assert.AreEqual(1L, resultado.RevisaoConfirmada);
        Assert.IsTrue(resultado.Sucesso);

        // A carga é consultada por uma nova sessão/contexto SQLite, não pelo contexto que confirmou.
        var snapshot = ExigirSnapshot(await _armazenamento.CarregarAsync(_caminhoBanco, Referencia));
        Assert.AreEqual(1L, snapshot.Revisao);
        Assert.AreEqual(4, snapshot.Conjunto.Vendas.Count);
        Assert.AreEqual(2, snapshot.Conjunto.Vendas.Count(venda =>
            venda.StatusAdministrativo == StatusAdministrativoVenda.Ativo));
        Assert.AreEqual(2, snapshot.Conjunto.Vendas.Count(venda =>
            venda.StatusAdministrativo == StatusAdministrativoVenda.Prejuizo));
        Assert.IsTrue(snapshot.Conjunto.Vendas.All(venda => venda.Proveniencia == ProvenienciaVenda.Importada));

        var porNome = snapshot.Conjunto.Vendas.ToDictionary(venda => venda.Cliente.Nome, StringComparer.Ordinal);
        var controle = porNome["Sintetica Controle"];
        Assert.IsNull(controle.Cliente.Cpf);
        Assert.AreEqual("11987654321", controle.Cliente.Telefone);
        Assert.AreEqual(2, controle.Parcelas.Count);
        Assert.AreEqual(OrigemRecebimento.Entrada, controle.Recebimentos.Single().Origem);
        Assert.AreEqual(ProvenienciaRecebimento.Importado, controle.Recebimentos.Single().Proveniencia);

        var prejuizoComRecebimento = porNome["Sintetica Prejuizo 1"];
        Assert.IsNull(prejuizoComRecebimento.Cliente.Cpf);
        Assert.IsNull(prejuizoComRecebimento.Cliente.Telefone);
        Assert.AreEqual(StatusAdministrativoVenda.Prejuizo, prejuizoComRecebimento.StatusAdministrativo);
        Assert.IsNull(prejuizoComRecebimento.Recebimentos.Single().Data);
        Assert.IsNull(prejuizoComRecebimento.Recebimentos.Single().Forma);
        Assert.AreEqual(6_000L, prejuizoComRecebimento.Recebimentos.Single().Valor.Centavos);
        Assert.AreEqual(1_000L, prejuizoComRecebimento.Recebimentos.Single().Acrescimo.Centavos);
        var projecaoPrejuizo = Assert.IsInstanceOfType<ResultadoDominio<ProjecaoVenda>.Sucesso>(
            prejuizoComRecebimento.Projetar(Referencia)).Valor;
        Assert.AreEqual(5_000L, projecaoPrejuizo.Saldo.Centavos);

        var prejuizoSemRecebimento = porNome["Sintetica Prejuizo 2"];
        Assert.AreEqual(0, prejuizoSemRecebimento.Recebimentos.Count);
        Assert.AreEqual(StatusAdministrativoVenda.Prejuizo, prejuizoSemRecebimento.StatusAdministrativo);

        var encerrada = porNome["Sintetica Encerrada"];
        Assert.AreEqual(StatusAdministrativoVenda.Ativo, encerrada.StatusAdministrativo);
        var projecaoEncerrada = Assert.IsInstanceOfType<ResultadoDominio<ProjecaoVenda>.Sucesso>(
            encerrada.Projetar(Referencia)).Valor;
        Assert.AreEqual(0L, projecaoEncerrada.Saldo.Centavos);
        Assert.AreEqual(2, encerrada.Recebimentos.Count);
        Assert.IsTrue(encerrada.Recebimentos.All(recebimento =>
            recebimento.Origem == OrigemRecebimento.HistoricoImportado &&
            recebimento.Proveniencia == ProvenienciaRecebimento.Importado));

        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT RevisaoConfirmada FROM LotesImportacao WHERE LoteId = 'lote-sintetico-quatro-origens';"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Vendas;"));
        Assert.AreEqual(8L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Parcelas;"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Recebimentos;"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Alocacoes;"));
        Assert.AreEqual(16L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Identificadores;"));
        Assert.AreEqual(16L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM MapeamentosOrigem;"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT COUNT(*) FROM MapeamentosOrigem WHERE TipoRegistro = 0;"));
        Assert.AreEqual(8L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT COUNT(*) FROM MapeamentosOrigem WHERE TipoRegistro = 1;"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT COUNT(*) FROM MapeamentosOrigem WHERE TipoRegistro = 2;"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT COUNT(*) FROM MapeamentosOrigem m JOIN Vendas v ON v.Id = m.IdInterno WHERE m.TipoRegistro = 0;"));
        Assert.AreEqual(8L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT COUNT(*) FROM MapeamentosOrigem m JOIN Parcelas p ON p.Id = m.IdInterno WHERE m.TipoRegistro = 1;"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT COUNT(*) FROM MapeamentosOrigem m JOIN Recebimentos r ON r.Id = m.IdInterno WHERE m.TipoRegistro = 2;"));
        Assert.AreEqual(16L, await ConsultarEscalarAsync(
            _caminhoBanco,
            """
            SELECT COUNT(*) FROM MapeamentosOrigem m
            WHERE EXISTS (
                SELECT 1 FROM OrigensImportacao o
                WHERE o.LoteId = m.LoteId AND o.Decisao = 'Incluir'
                  AND ((m.TipoRegistro = 0 AND o.VendaOrigemId = m.IdOrigem)
                    OR (m.TipoRegistro = 1 AND o.ParcelaOrigemId = m.IdOrigem)
                    OR (m.TipoRegistro = 2 AND o.RecebimentoOrigemId = m.IdOrigem)));
            """));
        Assert.AreEqual(16L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM OrigensImportacao;"));
        Assert.AreEqual(7L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM TotaisLoteImportacao;"));
        var totaisGravados = await ConsultarTotaisAsync(_caminhoBanco);
        CollectionAssert.AreEquivalent(
            new[]
            {
                new TotalPersistido("Global", "GLOBAL", null, 4, 8, 4, 49_000, 13_000, 6_000, 1_000),
                new TotalPersistido("Aba", "ControlePorFora", 4, 1, 2, 1, 30_000, 10_000, 0, 0),
                new TotalPersistido("Aba", "PrejuizosParaLancamento2026", 4, 1, 2, 1, 10_000, 0, 6_000, 1_000),
                new TotalPersistido("Aba", "PrejuizosJaLancados", 3, 1, 2, 0, 6_000, 0, 0, 0),
                new TotalPersistido("Aba", "JaEncerrados", 5, 1, 2, 2, 3_000, 3_000, 0, 0),
                new TotalPersistido("Status", "Ativo", null, 2, 4, 3, 33_000, 13_000, 0, 0),
                new TotalPersistido("Status", "Prejuizo", null, 2, 4, 1, 16_000, 0, 6_000, 1_000)
            },
            totaisGravados.ToArray());
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado, (await _backup.VerificarAsync(_caminhoBackup)).Codigo);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBackup, "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBackup, "SELECT COUNT(*) FROM Vendas;"));
    }

    [TestMethod]
    public async Task AplicarAsync_BackupInvalidoImpedeMutacaoDoDestino()
    {
        await PrepararBancoVazioAsync(_caminhoBanco);
        await File.WriteAllTextAsync(_caminhoBackup, "backup sintético corrompido");
        var planilha = CriarPlanilhaSintetica();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);

        var resultado = await new AplicadorLoteImportacaoSqlite().AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.BackupInvalido, resultado.Codigo);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Vendas;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM LotesImportacao;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM MapeamentosOrigem;"));
    }

    [TestMethod]
    public async Task AplicarAsync_BackupVerificadoDeOutroEstadoImpedeMutacaoDoDestino()
    {
        var caminhoOrigemDivergente = Path.Combine(_diretorioTemporario, "origem-divergente.sqlite");
        await PrepararBancoVazioAsync(_caminhoBanco);
        await PrepararBancoVazioAsync(caminhoOrigemDivergente);
        await ExecutarAsync(
            caminhoOrigemDivergente,
            "UPDATE EstadoArmazenamento SET Revisao = 1 WHERE Id = 1;");
        await CriarBackupAsync(caminhoOrigemDivergente, _caminhoBackup);
        var planilha = CriarPlanilhaSintetica();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);

        var resultado = await new AplicadorLoteImportacaoSqlite().AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0);

        Assert.AreEqual(
            CodigoResultadoAplicacaoLoteSqlite.BackupNaoCorrespondeAoDestino,
            resultado.Codigo);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Vendas;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM LotesImportacao;"));
    }

    [TestMethod]
    public async Task AplicarAsync_LeaseOcupadoImpedeAberturaEGravacaoDoDestino()
    {
        await PrepararBancoVazioAsync(_caminhoBanco);
        await CriarBackupAsync(_caminhoBanco, _caminhoBackup);
        var planilha = CriarPlanilhaSintetica();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        using var lease = LeaseBancoSqlite.TentarAdquirir(_caminhoBanco);
        Assert.IsNotNull(lease);

        var resultado = await new AplicadorLoteImportacaoSqlite().AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.BancoOcupado, resultado.Codigo);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Vendas;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM LotesImportacao;"));
    }

    [TestMethod]
    public async Task AplicarAsync_ReconheceLoteReempacotadoAposPagamentoSemReverterNemAvancarRevisao()
    {
        var planilha = await AplicarCargaInicialSinteticaAsync();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        var planilhaReempacotada = Reempacotar(planilha);
        var previaReempacotada = CriadorPreviaPlanilhaImportacaoV1.Criar(planilhaReempacotada);
        Assert.AreEqual(previa.DigestSha256, previaReempacotada.DigestSha256);

        var snapshotAntesPagamento = ExigirSnapshot(
            await _armazenamento.CarregarAsync(_caminhoBanco, Referencia));
        var vendaControle = snapshotAntesPagamento.Conjunto.Vendas.Single(venda =>
            venda.Cliente.Nome == "Sintetica Controle");
        var valorPagamento = Assert.IsInstanceOfType<ResultadoDominio<Dinheiro>.Sucesso>(
            Dinheiro.Criar(20_000)).Valor;
        var vendaComPagamento = Assert.IsInstanceOfType<ResultadoDominio<Venda>.Sucesso>(
            vendaControle.RegistrarPagamento(
                "recebimento-nativo-posterior",
                vendaControle.Parcelas[1].Id,
                valorPagamento,
                Referencia,
                FormaPagamento.Pix,
                Referencia)).Valor;
        var candidato = snapshotAntesPagamento.Conjunto.Vendas
            .Select(venda => venda.Id == vendaControle.Id ? vendaComPagamento : venda)
            .ToArray();
        var resultadoPagamento = Assert.IsInstanceOfType<ResultadoArmazenamento<long>.Sucesso>(
            await _armazenamento.SalvarAsync(
                _caminhoBanco,
                candidato,
                snapshotAntesPagamento.Revisao,
                Referencia)).Valor;
        Assert.AreEqual(2L, resultadoPagamento);

        var consulta = await new ConsultorLoteImportacaoSqlite().ConsultarAsync(
            _caminhoBanco,
            previa.LoteId!);
        Assert.AreEqual(CodigoResultadoConsultaLoteImportacaoSqlite.Encontrado, consulta.Codigo);
        Assert.IsNotNull(consulta.Lote);
        Assert.AreEqual(previa.DigestSha256, consulta.Lote.DigestSha256);
        Assert.AreEqual(1L, consulta.Lote.RevisaoConfirmada);
        Assert.AreEqual(7, consulta.Lote.Totais.Count);
        var totaisSqlite = await ConsultarTotaisAsync(_caminhoBanco);
        var totaisConsultados = consulta.Lote.Totais
            .Select(total => new TotalPersistido(
                total.Escopo,
                total.CodigoEscopo,
                total.LinhasOriginaisConferidas,
                total.QuantidadeVendas,
                total.QuantidadeParcelas,
                total.QuantidadeRecebimentos,
                total.TotalBaseCentavos,
                total.TotalRecebidoDatadoCentavos,
                total.TotalRecebidoSemDataCentavos,
                total.TotalAcrescimosCentavos))
            .ToArray();
        CollectionAssert.AreEquivalent(totaisSqlite.ToArray(), totaisConsultados);

        // O backup continua válido, mas representa o estado vazio anterior; replay não o usa
        // para sobrescrever o pagamento comercial confirmado depois da carga.
        var replay = await new AplicadorLoteImportacaoSqlite().AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilhaReempacotada,
            previaReempacotada.LoteId!,
            previaReempacotada.DigestSha256,
            revisaoEsperada: 0);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.JaAplicado, replay.Codigo);
        Assert.AreEqual(1L, replay.RevisaoConfirmada);
        Assert.IsTrue(replay.Sucesso);
        var snapshotDepoisReplay = ExigirSnapshot(
            await _armazenamento.CarregarAsync(_caminhoBanco, Referencia));
        Assert.AreEqual(2L, snapshotDepoisReplay.Revisao);
        var vendaDepoisReplay = snapshotDepoisReplay.Conjunto.Vendas.Single(venda =>
            venda.Cliente.Nome == "Sintetica Controle");
        Assert.AreEqual(2, vendaDepoisReplay.Recebimentos.Count);
        Assert.AreEqual(
            "recebimento-nativo-posterior",
            vendaDepoisReplay.Recebimentos.Single(recebimento =>
                recebimento.Origem == OrigemRecebimento.Individual).Id);
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT RevisaoConfirmada FROM LotesImportacao WHERE LoteId = 'lote-sintetico-quatro-origens';"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT COUNT(*) FROM LotesImportacao WHERE LoteId = 'lote-sintetico-quatro-origens';"));
    }

    [TestMethod]
    public async Task AplicarAsync_MesmoLoteComDigestAlteradoConflitaSemEscrita()
    {
        var planilha = await AplicarCargaInicialSinteticaAsync();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        var alterada = AlterarCampo(
            planilha,
            "Vendas",
            "vendaOrigemId",
            "v-controle",
            "nome",
            "Cliente sintetico alterado");
        var previaAlterada = CriadorPreviaPlanilhaImportacaoV1.Criar(alterada);
        Assert.IsTrue(previaAlterada.PodeAplicar, Descrever(previaAlterada.Erros));
        Assert.AreNotEqual(previa.DigestSha256, previaAlterada.DigestSha256);

        var resultado = await new AplicadorLoteImportacaoSqlite().AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            alterada,
            previaAlterada.LoteId!,
            previaAlterada.DigestSha256,
            revisaoEsperada: 0);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.ConflitoLote, resultado.Codigo);
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Vendas;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM LotesImportacao;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT COUNT(*) FROM Vendas WHERE ClienteNome = 'Sintetica Controle';"));
    }

    [TestMethod]
    public async Task AplicarAsync_OutroLoteEmBancoPopuladoConflitaSemEscrita()
    {
        var planilha = await AplicarCargaInicialSinteticaAsync();
        var segundoLote = AlterarCampo(planilha, "Lote", null, null, "loteId", "outro-lote-sintetico");
        var previaSegundoLote = CriadorPreviaPlanilhaImportacaoV1.Criar(segundoLote);
        Assert.IsTrue(previaSegundoLote.PodeAplicar, Descrever(previaSegundoLote.Erros));

        var resultado = await new AplicadorLoteImportacaoSqlite().AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            segundoLote,
            previaSegundoLote.LoteId!,
            previaSegundoLote.DigestSha256,
            revisaoEsperada: 1);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.ConflitoLote, resultado.Codigo);
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Vendas;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM LotesImportacao;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT COUNT(*) FROM LotesImportacao WHERE LoteId = 'outro-lote-sintetico';"));
    }

    [TestMethod]
    public async Task ConsultarAsync_LoteAusenteNaoMutaBancoVazio()
    {
        await PrepararBancoVazioAsync(_caminhoBanco);

        var resultado = await new ConsultorLoteImportacaoSqlite().ConsultarAsync(
            _caminhoBanco,
            "lote-sintetico-ausente");

        Assert.AreEqual(CodigoResultadoConsultaLoteImportacaoSqlite.NaoEncontrado, resultado.Codigo);
        Assert.IsNull(resultado.Lote);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            _caminhoBanco,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM LotesImportacao;"));
    }

    [TestMethod]
    public async Task AplicarAsync_RevisaoObsoletaPreservaGravacaoComercialERecusaLote()
    {
        var planilha = await PrepararCenarioCargaAsync();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        var vendaNativa = CriarVendaNativaSintetica();
        var resultadoComercial = await _armazenamento.SalvarAsync(
            _caminhoBanco,
            [vendaNativa],
            revisaoEsperada: 0,
            Referencia);
        Assert.AreEqual(1L, Assert.IsInstanceOfType<ResultadoArmazenamento<long>.Sucesso>(resultadoComercial).Valor);

        var resultado = await new AplicadorLoteImportacaoSqlite().AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.RevisaoDivergente, resultado.Codigo);
        var snapshotFinal = ExigirSnapshot(await _armazenamento.CarregarAsync(_caminhoBanco, Referencia));
        Assert.AreEqual(1L, snapshotFinal.Revisao);
        Assert.AreEqual(1, snapshotFinal.Conjunto.Vendas.Count);
        Assert.AreEqual(vendaNativa.Id, snapshotFinal.Conjunto.Vendas.Single().Id);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM LotesImportacao;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM OrigensImportacao;"));
    }

    [TestMethod]
    public async Task AplicarAsync_ConsumidoresConcorrentesNaoConfirmamDuasCargas()
    {
        var planilha = await PrepararCenarioCargaAsync();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        var chegouAposGravacao = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var liberarTransacao = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var intervencao = new IntervencaoTransacionalAplicacaoLoteSqlite(
            depoisDeGravarVendas: async cancellationToken =>
            {
                chegouAposGravacao.TrySetResult();
                await liberarTransacao.Task.WaitAsync(cancellationToken);
            });
        var aplicadorPausado = new AplicadorLoteImportacaoSqlite(
            _backup,
            new GeradorIdentificadoresSequencial(),
            intervencao);
        var primeiraTarefa = aplicadorPausado.AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0);

        ResultadoAplicacaoLoteSqlite segunda;
        try
        {
            await chegouAposGravacao.Task.WaitAsync(TimeSpan.FromSeconds(20));
            segunda = await new AplicadorLoteImportacaoSqlite().AplicarAsync(
                _caminhoBanco,
                _caminhoBackup,
                planilha,
                previa.LoteId!,
                previa.DigestSha256,
                revisaoEsperada: 0);
        }
        finally
        {
            liberarTransacao.TrySetResult();
        }

        var primeira = await primeiraTarefa;
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.Aplicado, primeira.Codigo);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.BancoOcupado, segunda.Codigo);
        Assert.AreEqual(1, intervencao.QuantidadeConfirmacoes);
        Assert.AreEqual(1L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM LotesImportacao;"));
        Assert.AreEqual(4L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM Vendas;"));
    }

    [TestMethod]
    public async Task AplicarAsync_FalhaIntermediariaReverteLoteSnapshotERevisaoSemRetry()
    {
        var planilha = await PrepararCenarioCargaAsync();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        var falhaSintetica = new IOException("falha intermediária sintética");
        var intervencao = new IntervencaoTransacionalAplicacaoLoteSqlite(
            depoisDeGravarVendas: _ => Task.FromException(falhaSintetica));
        var aplicador = new AplicadorLoteImportacaoSqlite(
            _backup,
            new GeradorIdentificadoresSequencial(),
            intervencao);

        var resultado = await aplicador.AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.FalhaArmazenamento, resultado.Codigo);
        Assert.AreEqual(1, intervencao.QuantidadePontosAposGravarVendas);
        await AssertBancoSemCargaAsync(previa.LoteId!);
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado, (await _backup.VerificarAsync(_caminhoBackup)).Codigo);
    }

    [TestMethod]
    public async Task AplicarAsync_CancelamentoAntesDoCommitReverteCargaParcial()
    {
        var planilha = await PrepararCenarioCargaAsync();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        using var cancelamento = new CancellationTokenSource();
        var intervencao = new IntervencaoTransacionalAplicacaoLoteSqlite(
            depoisDeGravarVendas: _ =>
            {
                cancelamento.Cancel();
                return Task.FromCanceled(cancelamento.Token);
            });
        var aplicador = new AplicadorLoteImportacaoSqlite(
            _backup,
            new GeradorIdentificadoresSequencial(),
            intervencao);

        var resultado = await aplicador.AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0,
            cancelamento.Token);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.Cancelado, resultado.Codigo);
        Assert.AreEqual(1, intervencao.QuantidadePontosAposGravarVendas);
        Assert.AreEqual(0, intervencao.QuantidadeConfirmacoes);
        await AssertBancoSemCargaAsync(previa.LoteId!);
    }

    [TestMethod]
    public async Task AplicarAsync_ConfirmacaoIndeterminadaConsultaLoteSemRepetirCarga()
    {
        var planilha = await PrepararCenarioCargaAsync();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        var intervencao = new IntervencaoTransacionalAplicacaoLoteSqlite(
            confirmar: async (transacao, cancellationToken) =>
            {
                await transacao.CommitAsync(cancellationToken);
                throw new IOException("resposta de confirmação perdida em fixture sintética");
            });
        var aplicador = new AplicadorLoteImportacaoSqlite(
            _backup,
            new GeradorIdentificadoresSequencial(),
            intervencao);

        var resultado = await aplicador.AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0);

        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoIndeterminada, resultado.Codigo);
        Assert.IsFalse(resultado.Sucesso);
        Assert.AreEqual(1, intervencao.QuantidadeConfirmacoes);

        var consulta = await new ConsultorLoteImportacaoSqlite().ConsultarAsync(
            _caminhoBanco,
            previa.LoteId!);
        Assert.AreEqual(CodigoResultadoConsultaLoteImportacaoSqlite.Encontrado, consulta.Codigo);
        Assert.IsNotNull(consulta.Lote);
        Assert.AreEqual(previa.DigestSha256, consulta.Lote.DigestSha256);
        Assert.AreEqual(1L, consulta.Lote.RevisaoConfirmada);
        Assert.AreEqual(7, consulta.Lote.Totais.Count);
        var snapshotFinal = ExigirSnapshot(await _armazenamento.CarregarAsync(_caminhoBanco, Referencia));
        Assert.AreEqual(1L, snapshotFinal.Revisao);
        Assert.AreEqual(4, snapshotFinal.Conjunto.Vendas.Count);
        Assert.AreEqual(1L, await ConsultarEscalarAsync(_caminhoBanco, "SELECT COUNT(*) FROM LotesImportacao;"));
    }

    private async Task PrepararBancoVazioAsync(string caminho)
    {
        var resultado = await _inicializador.InicializarAsync(caminho);
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(resultado);
    }

    private async Task CriarBackupAsync(string origem, string destino)
    {
        var resultado = await _backup.CriarAsync(origem, destino);
        Assert.AreEqual(CodigoResultadoBackupSqlite.Criado, resultado.Codigo);
    }

    private async Task<PlanilhaImportacaoV1> AplicarCargaInicialSinteticaAsync()
    {
        var planilha = await PrepararCenarioCargaAsync();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);

        var resultado = await new AplicadorLoteImportacaoSqlite().AplicarAsync(
            _caminhoBanco,
            _caminhoBackup,
            planilha,
            previa.LoteId!,
            previa.DigestSha256,
            revisaoEsperada: 0);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.Aplicado, resultado.Codigo);

        return planilha;
    }

    private async Task<PlanilhaImportacaoV1> PrepararCenarioCargaAsync()
    {
        await PrepararBancoVazioAsync(_caminhoBanco);
        await CriarBackupAsync(_caminhoBanco, _caminhoBackup);
        var planilha = CriarPlanilhaSintetica();
        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        Assert.IsTrue(previa.PodeAplicar, Descrever(previa.Erros));
        return planilha;
    }

    private async Task AssertBancoSemCargaAsync(string loteId)
    {
        var snapshot = ExigirSnapshot(await _armazenamento.CarregarAsync(_caminhoBanco, Referencia));
        Assert.AreEqual(0L, snapshot.Revisao);
        Assert.AreEqual(0, snapshot.Conjunto.Vendas.Count);
        foreach (var tabela in new[]
        {
            "Identificadores",
            "Vendas",
            "Parcelas",
            "Recebimentos",
            "Alocacoes",
            "LotesImportacao",
            "TotaisLoteImportacao",
            "OrigensImportacao",
            "MapeamentosOrigem"
        })
        {
            Assert.AreEqual(0L, await ConsultarEscalarAsync(_caminhoBanco, $"SELECT COUNT(*) FROM \"{tabela}\";"), tabela);
        }

        var consulta = await new ConsultorLoteImportacaoSqlite().ConsultarAsync(_caminhoBanco, loteId);
        Assert.AreEqual(CodigoResultadoConsultaLoteImportacaoSqlite.NaoEncontrado, consulta.Codigo);
    }

    private static Venda CriarVendaNativaSintetica()
    {
        var cliente = Assert.IsInstanceOfType<ResultadoDominio<DadosClienteVenda>.Sucesso>(
            DadosClienteVenda.Criar("Cliente nativo sintético", "52998224725", "11987654321", null)).Valor;
        var valor = Assert.IsInstanceOfType<ResultadoDominio<Dinheiro>.Sucesso>(Dinheiro.Criar(10_000)).Valor;
        return Assert.IsInstanceOfType<ResultadoDominio<Venda>.Sucesso>(Venda.Cadastrar(
            "venda-nativa-concorrente",
            cliente,
            new DateOnly(2027, 1, 15),
            valor,
            1,
            ["parcela-nativa-concorrente"],
            Referencia)).Valor;
    }

    private static PlanilhaImportacaoV1 Reempacotar(PlanilhaImportacaoV1 planilha)
    {
        var abas = planilha.Abas.ToDictionary(
            par => par.Key,
            par => (IReadOnlyList<LinhaPlanilhaImportacaoV1>)par.Value
                .Reverse()
                .Select((linha, indice) => new LinhaPlanilhaImportacaoV1(indice + 2, linha.Campos))
                .ToArray(),
            StringComparer.Ordinal);
        return new PlanilhaImportacaoV1(abas);
    }

    private static PlanilhaImportacaoV1 AlterarCampo(
        PlanilhaImportacaoV1 planilha,
        string abaAlterada,
        string? campoChave,
        string? valorChave,
        string campoAlterado,
        string novoValor)
    {
        var abas = planilha.Abas.ToDictionary(
            par => par.Key,
            par =>
            {
                if (!string.Equals(par.Key, abaAlterada, StringComparison.Ordinal))
                {
                    return par.Value;
                }

                return (IReadOnlyList<LinhaPlanilhaImportacaoV1>)par.Value.Select(linha =>
                {
                    if (campoChave is not null &&
                        !string.Equals(linha.Campos.GetValueOrDefault(campoChave) as string, valorChave, StringComparison.Ordinal))
                    {
                        return new LinhaPlanilhaImportacaoV1(linha.NumeroLinha, linha.Campos);
                    }

                    var campos = linha.Campos.ToDictionary(
                        campo => campo.Key,
                        campo => campo.Value,
                        StringComparer.Ordinal);
                    campos[campoAlterado] = novoValor;
                    return new LinhaPlanilhaImportacaoV1(linha.NumeroLinha, campos);
                }).ToArray();
            },
            StringComparer.Ordinal);
        return new PlanilhaImportacaoV1(abas);
    }

    private static async Task<long> ConsultarEscalarAsync(string caminho, string sql)
    {
        await using var conexao = CriarConexao(caminho, SqliteOpenMode.ReadOnly);
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return Convert.ToInt64(await comando.ExecuteScalarAsync());
    }

    private static async Task<IReadOnlyList<TotalPersistido>> ConsultarTotaisAsync(string caminho)
    {
        await using var conexao = CriarConexao(caminho, SqliteOpenMode.ReadOnly);
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = """
            SELECT Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                   QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                   TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos
            FROM TotaisLoteImportacao
            ORDER BY Escopo, CodigoEscopo;
            """;
        await using var leitor = await comando.ExecuteReaderAsync();
        var totais = new List<TotalPersistido>();
        while (await leitor.ReadAsync())
        {
            totais.Add(new TotalPersistido(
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

        return totais;
    }

    private static async Task ExecutarAsync(string caminho, string sql)
    {
        await using var conexao = CriarConexao(caminho, SqliteOpenMode.ReadWrite);
        await conexao.OpenAsync();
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

    private static SnapshotVendas ExigirSnapshot(ResultadoArmazenamento<SnapshotVendas> resultado)
    {
        Assert.IsInstanceOfType<ResultadoArmazenamento<SnapshotVendas>.Sucesso>(resultado);
        return ((ResultadoArmazenamento<SnapshotVendas>.Sucesso)resultado).Valor;
    }

    internal static PlanilhaImportacaoV1 CriarPlanilhaSintetica()
    {
        var linhasLote = new List<LinhaPlanilhaImportacaoV1>();
        var linhaLote = 2;
        linhasLote.Add(Resumo("Global", "GLOBAL", null, 4, 8, 4, 49_000, 13_000, 6_000, 1_000, linhaLote++));
        linhasLote.Add(Resumo("Aba", "ControlePorFora", 4, 1, 2, 1, 30_000, 10_000, 0, 0, linhaLote++));
        linhasLote.Add(Resumo("Aba", "PrejuizosParaLancamento2026", 4, 1, 2, 1, 10_000, 0, 6_000, 1_000, linhaLote++));
        linhasLote.Add(Resumo("Aba", "PrejuizosJaLancados", 3, 1, 2, 0, 6_000, 0, 0, 0, linhaLote++));
        linhasLote.Add(Resumo("Aba", "JaEncerrados", 5, 1, 2, 2, 3_000, 3_000, 0, 0, linhaLote++));
        linhasLote.Add(Resumo("Status", "Ativo", null, 2, 4, 3, 33_000, 13_000, 0, 0, linhaLote++));
        linhasLote.Add(Resumo("Status", "Prejuizo", null, 2, 4, 1, 16_000, 0, 6_000, 1_000, linhaLote));

        var vendas = new LinhaPlanilhaImportacaoV1[]
        {
            Linha("Vendas",
                ("vendaOrigemId", "v-controle"), ("nome", "Sintetica Controle"), ("cpf", null),
                ("telefone", "11987654321"), ("descricao", "Cliente legado"),
                ("dataVenda", new DateOnly(2027, 4, 1)), ("temEntrada", true),
                ("origemAdministrativa", "ControlePorFora")),
            Linha("Vendas",
                ("vendaOrigemId", "v-prejuizo-a"), ("nome", "Sintetica Prejuizo 1"), ("cpf", null),
                ("telefone", null), ("descricao", null), ("dataVenda", new DateOnly(2027, 4, 2)),
                ("temEntrada", false), ("origemAdministrativa", "PrejuizosParaLancamento2026")),
            Linha("Vendas",
                ("vendaOrigemId", "v-prejuizo-b"), ("nome", "Sintetica Prejuizo 2"), ("cpf", null),
                ("telefone", null), ("descricao", "Sem recebimento"),
                ("dataVenda", new DateOnly(2027, 4, 3)), ("temEntrada", false),
                ("origemAdministrativa", "PrejuizosJaLancados")),
            Linha("Vendas",
                ("vendaOrigemId", "v-encerrada"), ("nome", "Sintetica Encerrada"), ("cpf", null),
                ("telefone", null), ("descricao", null), ("dataVenda", new DateOnly(2027, 4, 4)),
                ("temEntrada", false), ("origemAdministrativa", "JaEncerrados"))
        };

        var parcelas = new LinhaPlanilhaImportacaoV1[]
        {
            Parcela("p-controle-1", "v-controle", 1, 10_000, new(2027, 4, 1), "Paga"),
            Parcela("p-controle-2", "v-controle", 2, 20_000, new(2027, 5, 1), "Pendente"),
            Parcela("p-prejuizo-a-1", "v-prejuizo-a", 1, 5_000, new(2027, 4, 15), "Paga"),
            Parcela("p-prejuizo-a-2", "v-prejuizo-a", 2, 5_000, new(2027, 5, 15), "Pendente"),
            Parcela("p-prejuizo-b-1", "v-prejuizo-b", 1, 3_000, new(2027, 4, 20), "Atrasada"),
            Parcela("p-prejuizo-b-2", "v-prejuizo-b", 2, 3_000, new(2027, 5, 20), "Pendente"),
            Parcela("p-encerrada-1", "v-encerrada", 1, 1_000, new(2027, 4, 4), "Paga"),
            Parcela("p-encerrada-2", "v-encerrada", 2, 2_000, new(2027, 5, 4), "Paga")
        };

        var recebimentos = new LinhaPlanilhaImportacaoV1[]
        {
            Recebimento("r-controle-entrada", "v-controle", 1, "Entrada", 10_000,
                new DateOnly(2027, 4, 1), "Pix"),
            Recebimento("r-prejuizo-a-historico", "v-prejuizo-a", 1, "Historico", 6_000, null, null),
            Recebimento("r-encerrada-1", "v-encerrada", 1, "Historico", 1_000,
                new DateOnly(2027, 4, 5), "Dinheiro"),
            Recebimento("r-encerrada-2", "v-encerrada", 2, "Historico", 2_000,
                new DateOnly(2027, 4, 6), "CartaoDebito")
        };

        var alocacoes = new LinhaPlanilhaImportacaoV1[]
        {
            Alocacao("r-controle-entrada", "p-controle-1", 10_000, 1),
            Alocacao("r-prejuizo-a-historico", "p-prejuizo-a-1", 6_000, 1),
            Alocacao("r-encerrada-1", "p-encerrada-1", 1_000, 1),
            Alocacao("r-encerrada-2", "p-encerrada-2", 2_000, 1)
        };

        var origens = new List<LinhaPlanilhaImportacaoV1>();
        var linhaOrigemPlanilha = 2;
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "ControlePorFora", 2, "Venda", "v-controle", null, null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "ControlePorFora", 3, "Parcela", "v-controle", "p-controle-1", null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "ControlePorFora", 4, "Parcela", "v-controle", "p-controle-2", null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "ControlePorFora", 5, "Recebimento", "v-controle", null, "r-controle-entrada");
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "PrejuizosParaLancamento2026", 2, "Venda", "v-prejuizo-a", null, null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "PrejuizosParaLancamento2026", 3, "Parcela", "v-prejuizo-a", "p-prejuizo-a-1", null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "PrejuizosParaLancamento2026", 4, "Parcela", "v-prejuizo-a", "p-prejuizo-a-2", null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "PrejuizosParaLancamento2026", 5, "Recebimento", "v-prejuizo-a", null, "r-prejuizo-a-historico");
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "PrejuizosJaLancados", 2, "Venda", "v-prejuizo-b", null, null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "PrejuizosJaLancados", 3, "Parcela", "v-prejuizo-b", "p-prejuizo-b-1", null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "PrejuizosJaLancados", 4, "Parcela", "v-prejuizo-b", "p-prejuizo-b-2", null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "JaEncerrados", 2, "Venda", "v-encerrada", null, null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "JaEncerrados", 3, "Parcela", "v-encerrada", "p-encerrada-1", null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "JaEncerrados", 4, "Parcela", "v-encerrada", "p-encerrada-2", null);
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "JaEncerrados", 5, "Recebimento", "v-encerrada", null, "r-encerrada-1");
        AdicionarOrigem(origens, ref linhaOrigemPlanilha, "JaEncerrados", 6, "Recebimento", "v-encerrada", null, "r-encerrada-2");

        IReadOnlyDictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>> abas =
            new Dictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(StringComparer.Ordinal)
            {
                ["Lote"] = linhasLote,
                ["Vendas"] = vendas,
                ["Parcelas"] = parcelas,
                ["Recebimentos"] = recebimentos,
                ["Alocacoes"] = alocacoes,
                ["Origens"] = origens
            };
        return new PlanilhaImportacaoV1(abas);
    }

    private static LinhaPlanilhaImportacaoV1 Resumo(
        string escopo,
        string codigo,
        long? linhasOriginais,
        long vendas,
        long parcelas,
        long recebimentos,
        long baseCentavos,
        long recebidosDatados,
        long recebidosSemData,
        long acrescimos,
        int numeroLinha) =>
        new(numeroLinha, new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["versaoFormato"] = ContratoPlanilhaImportacaoV1.Versao,
            ["loteId"] = "lote-sintetico-quatro-origens",
            ["dataReferencia"] = Referencia,
            ["identificadorVersaoOrigem"] = "fixture-sintetica-v1",
            ["escopoConferencia"] = escopo,
            ["codigoEscopo"] = codigo,
            ["linhasOriginaisConferidas"] = linhasOriginais,
            ["quantidadeVendas"] = vendas,
            ["quantidadeParcelas"] = parcelas,
            ["quantidadeRecebimentos"] = recebimentos,
            ["totalBaseCentavos"] = baseCentavos,
            ["totalRecebidoDatadoCentavos"] = recebidosDatados,
            ["totalRecebidoSemDataCentavos"] = recebidosSemData,
            ["totalAcrescimosCentavos"] = acrescimos
        });

    private static LinhaPlanilhaImportacaoV1 Parcela(
        string id,
        string vendaId,
        long numero,
        long baseCentavos,
        DateOnly vencimento,
        string situacao) =>
        Linha("Parcelas",
            ("parcelaOrigemId", id), ("vendaOrigemId", vendaId), ("numero", numero),
            ("valorBaseCentavos", baseCentavos), ("vencimento", vencimento),
            ("situacaoConferidaOrigem", situacao));

    private static LinhaPlanilhaImportacaoV1 Recebimento(
        string id,
        string vendaId,
        long ordem,
        string tipo,
        long valor,
        DateOnly? data,
        string? forma) =>
        Linha("Recebimentos",
            ("recebimentoOrigemId", id), ("vendaOrigemId", vendaId), ("ordemRegistro", ordem),
            ("tipo", tipo), ("valorRecebidoCentavos", valor), ("data", data), ("forma", forma));

    private static LinhaPlanilhaImportacaoV1 Alocacao(
        string recebimentoId,
        string parcelaId,
        long valor,
        long ordem) =>
        Linha("Alocacoes",
            ("recebimentoOrigemId", recebimentoId), ("parcelaOrigemId", parcelaId),
            ("valorRecebidoAlocadoCentavos", valor), ("ordem", ordem));

    private static void AdicionarOrigem(
        ICollection<LinhaPlanilhaImportacaoV1> linhas,
        ref int linhaPlanilha,
        string abaOriginal,
        long linhaOriginal,
        string tipo,
        string vendaId,
        string? parcelaId,
        string? recebimentoId) =>
        linhas.Add(Linha("Origens", linhaPlanilha++,
            ("abaOriginal", abaOriginal), ("linhaOriginal", linhaOriginal), ("tipoRegistro", tipo),
            ("vendaOrigemId", vendaId), ("parcelaOrigemId", parcelaId),
            ("recebimentoOrigemId", recebimentoId), ("decisao", "Incluir"),
            ("abaCanonica", null), ("linhaCanonica", null), ("justificativaCodigo", null)));

    private static LinhaPlanilhaImportacaoV1 Linha(
        string aba,
        params (string Nome, object? Valor)[] campos)
    {
        var numeroLinha = 2 + campos.Length;
        return Linha(aba, campos, numeroLinha);
    }

    private static LinhaPlanilhaImportacaoV1 Linha(
        string aba,
        int numeroLinha,
        params (string Nome, object? Valor)[] campos) =>
        Linha(aba, campos, numeroLinha);

    private static LinhaPlanilhaImportacaoV1 Linha(
        string aba,
        (string Nome, object? Valor)[] campos,
        int numeroLinha) =>
        new(numeroLinha, campos.ToDictionary(campo => campo.Nome, campo => campo.Valor, StringComparer.Ordinal));

    private static string Descrever(IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> erros) =>
        string.Join(", ", erros.Select(erro => erro.Codigo));

    private sealed class GeradorIdentificadoresSequencial : IGeradorIdentificadores
    {
        private int _proximo;

        public string Gerar() => $"id-interno-{Interlocked.Increment(ref _proximo):D4}";
    }

    private sealed class IntervencaoTransacionalAplicacaoLoteSqlite : IIntervencaoTransacionalAplicacaoLoteSqlite
    {
        private readonly Func<CancellationToken, Task>? _depoisDeGravarVendas;
        private readonly Func<IDbContextTransaction, CancellationToken, Task>? _confirmar;

        public int QuantidadePontosAposGravarVendas { get; private set; }

        public int QuantidadeConfirmacoes { get; private set; }

        public IntervencaoTransacionalAplicacaoLoteSqlite(
            Func<CancellationToken, Task>? depoisDeGravarVendas = null,
            Func<IDbContextTransaction, CancellationToken, Task>? confirmar = null)
        {
            _depoisDeGravarVendas = depoisDeGravarVendas;
            _confirmar = confirmar;
        }

        public Task DepoisDeGravarVendasAsync(CancellationToken cancellationToken)
        {
            QuantidadePontosAposGravarVendas++;
            return _depoisDeGravarVendas?.Invoke(cancellationToken) ?? Task.CompletedTask;
        }

        public Task ConfirmarAsync(IDbContextTransaction transacao, CancellationToken cancellationToken)
        {
            QuantidadeConfirmacoes++;
            return _confirmar?.Invoke(transacao, cancellationToken) ?? transacao.CommitAsync(cancellationToken);
        }
    }

    private sealed record TotalPersistido(
        string Escopo,
        string CodigoEscopo,
        long? LinhasOriginaisConferidas,
        long QuantidadeVendas,
        long QuantidadeParcelas,
        long QuantidadeRecebimentos,
        long TotalBaseCentavos,
        long TotalRecebidoDatadoCentavos,
        long TotalRecebidoSemDataCentavos,
        long TotalAcrescimosCentavos);
}
