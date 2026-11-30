using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using VendasEmAberto.Aplicacao.Persistencia;
using VendasEmAberto.Aplicacao.Comum.Identificadores;
using VendasEmAberto.Dominio.Recebimentos;
using VendasEmAberto.Dominio.Valores;
using VendasEmAberto.Dominio.Vendas;
using Microsoft.EntityFrameworkCore.Storage;
using VendasEmAberto.Infraestrutura.Importacao;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class ExportadorSelecaoPlanilhaTests
{
    private string _diretorioTemporario = string.Empty;
    private string _pacote = string.Empty;
    private string _idCandidatoSelecionado = string.Empty;
    private uint _linhaCandidatoSelecionado;
    private uint _linhaOrigemSelecionada;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(Path.GetTempPath(), $"exportar-selecao-sintetica-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_diretorioTemporario);
        var fonte = FixturePlanilhaOriginalSintetica.Criar(Path.Combine(_diretorioTemporario, "fonte.xlsx"));
        _pacote = Path.Combine(_diretorioTemporario, "pacote");
        var preparado = PreparadorOriginalPlanilha.Preparar(fonte, _pacote, new DateOnly(2026, 11, 30));
        Assert.IsTrue(preparado.Preparado, string.Join(',', preparado.Erros));
        PrepararSelecaoValida();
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
    public void Exportar_CriaV2ManifestoFechadoComSeteResumosEOrigemFisicaUnica()
    {
        var destino = Path.Combine(_diretorioTemporario, "exportacao");
        var resultado = ExportadorSelecaoPlanilha.Exportar(_pacote, destino);

        Assert.IsTrue(resultado.Exportada, string.Join(',', resultado.Erros));
        Assert.AreEqual("Parcial", resultado.EscopoSelecao);
        Assert.AreEqual(1, resultado.QuantidadeOrigensFisicas);
        Assert.IsTrue(File.Exists(Path.Combine(destino, "lote-v2.xlsx")));
        Assert.IsTrue(File.Exists(Path.Combine(destino, "manifesto.json")));
        Assert.IsFalse(Directory.EnumerateFiles(destino, "*.sqlite", SearchOption.AllDirectories).Any());

        var json = File.ReadAllText(Path.Combine(destino, "manifesto.json"));
        using var manifesto = JsonDocument.Parse(json);
        var raiz = manifesto.RootElement;
        Assert.AreEqual("manifesto-selecao-v1", raiz.GetProperty("versaoManifesto").GetString());
        Assert.AreEqual("Parcial", raiz.GetProperty("escopoSelecao").GetString());
        Assert.AreEqual(7, raiz.GetProperty("resumos").GetArrayLength());
        Assert.AreEqual(resultado.DigestManifestoSha256, raiz.GetProperty("digestManifestoSha256").GetString());
        Assert.AreEqual(64, resultado.DigestManifestoSha256!.Length);
        var manifestoTipado = JsonSerializer.Deserialize<ManifestoSelecaoPlanilhaV1>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.IsNotNull(manifestoTipado);
        Assert.AreEqual(resultado.DigestManifestoSha256,
            ExportadorSelecaoPlanilha.CalcularDigestManifesto(manifestoTipado! with { DigestManifestoSha256 = string.Empty }));
        Assert.AreEqual(3, raiz.GetProperty("vinculos").GetArrayLength());

        using var xlsx = SpreadsheetDocument.Open(Path.Combine(destino, "lote-v2.xlsx"), isEditable: false);
        var workbook = xlsx.WorkbookPart!.Workbook!;
        CollectionAssert.AreEqual(
            new[] { "Lote", "Vendas", "Parcelas", "Recebimentos", "Alocacoes", "Origens", "VinculosOrigens" },
            workbook.Sheets!.Elements<Sheet>().Select(sheet => sheet.Name!.Value).ToArray());
        var sheets = workbook.Sheets.Elements<Sheet>().ToDictionary(sheet => sheet.Name!.Value!, sheet => sheet.Id!.Value!);
        var loteRows = LerTabela(xlsx, sheets["Lote"]);
        Assert.AreEqual(7, loteRows.Count);
        Assert.IsTrue(loteRows.All(row => row["versaoFormato"] == "2" && row["finalidade"] == "Avaliacao"));
        Assert.IsTrue(loteRows.All(row => row["digestManifestoSha256"] == resultado.DigestManifestoSha256));
        var global = loteRows.Single(row => row["escopoConferencia"] == "Global");
        Assert.AreEqual("1", global["quantidadeVendas"]);
        Assert.AreEqual("10000", global["totalBaseCentavos"]);
        Assert.AreEqual("11000", global["totalRecebidoDatadoCentavos"]);
        Assert.AreEqual("1000", global["totalAcrescimosCentavos"]);

        AdicionarContratoExcluidoComValorDesconhecido();
        var semDesconhecido = Exportar("exportacao-com-excluido-desconhecido");
        using var xlsxComDesconhecido = SpreadsheetDocument.Open(Path.Combine(
            _diretorioTemporario, "exportacao-com-excluido-desconhecido", "lote-v2.xlsx"), isEditable: false);
        var workbookComDesconhecido = xlsxComDesconhecido.WorkbookPart!.Workbook!;
        var loteIdComDesconhecido = workbookComDesconhecido.Sheets!.Elements<Sheet>().Single(sheet => sheet.Name == "Lote").Id!.Value!;
        var globalComDesconhecido = LerTabela(xlsxComDesconhecido, loteIdComDesconhecido)
            .Single(row => row["escopoConferencia"] == "Global");
        Assert.AreEqual("10000", globalComDesconhecido["totalBaseCentavos"]);
        Assert.AreEqual(semDesconhecido.DigestManifestoSha256, resultado.DigestManifestoSha256);

        var abaControle = loteRows.Single(row => row["codigoEscopo"] == "ControlePorFora");
        Assert.AreEqual("1", abaControle["linhasOriginaisConferidas"]);
        Assert.AreEqual("0", loteRows.Single(row => row["codigoEscopo"] == "PrejuizosParaLancamento2026")["linhasOriginaisConferidas"]);
        var origemRows = LerTabela(xlsx, sheets["Origens"]);
        Assert.AreEqual(1, origemRows.Count);
        Assert.AreEqual("2", origemRows.Single()["linhaOriginal"]);
        var vinculos = LerTabela(xlsx, sheets["VinculosOrigens"]);
        Assert.AreEqual(3, vinculos.Count);
        Assert.AreEqual(1, vinculos.Select(row => (row["abaOriginal"], row["linhaOriginal"])).Distinct().Count());

        var leituraV2 = LeitorPlanilhaImportacaoV2.Ler(Path.Combine(destino, "lote-v2.xlsx"));
        Assert.IsTrue(leituraV2.Sucesso, string.Join(',', leituraV2.Erros.Select(erro => $"{erro.Codigo}:{erro.Aba}:{erro.Linha}:{erro.Coluna}")));
        var manifestoV2 = JsonSerializer.Deserialize<ManifestoSelecaoPlanilhaV1>(
            File.ReadAllText(Path.Combine(destino, "manifesto.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.IsNotNull(manifestoV2);
        var previaV2 = CriadorPreviaPlanilhaImportacaoV2.Criar(leituraV2.Planilha!, manifestoV2!);
        Assert.IsTrue(previaV2.PodeAplicar, string.Join(',', previaV2.Erros.Select(erro => erro.Codigo)));
        Assert.AreEqual(resultado.DigestManifestoSha256,
            leituraV2.Planilha!.Abas["Lote"][0].Campos["digestManifestoSha256"]);
        Assert.AreEqual(CanonicalizadorPlanilhaImportacaoV2.CalcularDigest(leituraV2.Planilha),
            previaV2.DigestSha256);
    }

    [TestMethod]
    public void Exportar_DigestVinculaValoresDecisoesFonteEPermaneceEstavelAoReempacotar()
    {
        var primeiro = Exportar("exportacao-1");
        ReempacotarWorkbookTrabalho();
        var segundo = Exportar("exportacao-2");
        Assert.AreEqual(primeiro.DigestManifestoSha256, segundo.DigestManifestoSha256);

        DefinirCelula("Parcelas", "D2", "10001", numero: true);
        var aposValor = Exportar("exportacao-valor");
        Assert.AreNotEqual(segundo.DigestManifestoSha256, aposValor.DigestManifestoSha256);

        PrepararSelecaoValida();
        DefinirCelula("Candidatos", $"C{_linhaCandidatoSelecionado}", "motivo-sintetico-alterado");
        var aposMotivo = Exportar("exportacao-motivo");
        Assert.AreNotEqual(segundo.DigestManifestoSha256, aposMotivo.DigestManifestoSha256);

        PrepararSelecaoValida();
        var fonte = Path.Combine(_pacote, "fonte.xlsx");
        File.AppendAllText(fonte, "alteracao sintetica");
        var destino = Path.Combine(_diretorioTemporario, "exportacao-fonte-alterada");
        var fonteAlterada = ExportadorSelecaoPlanilha.Exportar(_pacote, destino);
        Assert.IsFalse(fonteAlterada.Exportada);
        Assert.IsFalse(Directory.Exists(destino));
    }

    [TestMethod]
    public void Exportar_RecusaSelecaoPendenteSemVendasEColisaoSemCriarBanco()
    {
        var destino = Path.Combine(_diretorioTemporario, "exportacao-pendente");
        DefinirCelula("Candidatos", $"B{_linhaCandidatoSelecionado}", "Revisar");
        DefinirCelula("Linhas", $"C{_linhaOrigemSelecionada}", "Revisar");
        DefinirCelula("Linhas", $"E{_linhaOrigemSelecionada}", "");
        var pendente = ExportadorSelecaoPlanilha.Exportar(_pacote, destino);
        Assert.IsFalse(pendente.Exportada);
        CollectionAssert.Contains(pendente.Erros.ToArray(), "candidatos-pendentes-de-decisao");
        Assert.IsFalse(Directory.Exists(destino));

        PrepararSelecaoValida();
        var colisao = Path.Combine(_diretorioTemporario, "destino-existente");
        Directory.CreateDirectory(colisao);
        File.WriteAllText(Path.Combine(colisao, "preservar.txt"), "sintético");
        var resultadoColisao = ExportadorSelecaoPlanilha.Exportar(_pacote, colisao);
        Assert.IsFalse(resultadoColisao.Exportada);
        Assert.AreEqual("sintético", File.ReadAllText(Path.Combine(colisao, "preservar.txt")));
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.sqlite", SearchOption.AllDirectories).Any());
    }

    [TestMethod]
    public void LeitorV2_RejeitaVinculoInventadoEVersaoMistaContraManifesto()
    {
        var destino = Path.Combine(_diretorioTemporario, "exportacao-validacao-v2");
        Assert.IsTrue(ExportadorSelecaoPlanilha.Exportar(_pacote, destino).Exportada);
        var xlsx = Path.Combine(destino, "lote-v2.xlsx");
        var manifesto = JsonSerializer.Deserialize<ManifestoSelecaoPlanilhaV1>(
            File.ReadAllText(Path.Combine(destino, "manifesto.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.IsNotNull(manifesto);

        DefinirCelulaXlsx(xlsx, "VinculosOrigens", "D2", "id-inventado-sintetico");
        var leitura = LeitorPlanilhaImportacaoV2.Ler(xlsx);
        Assert.IsTrue(leitura.Sucesso, string.Join(',', leitura.Erros.Select(erro => erro.Codigo)));
        var erros = ValidadorSemanticoPlanilhaImportacaoV2.Validar(leitura.Planilha!, manifesto!);
        CollectionAssert.Contains(erros.Select(erro => erro.Codigo).ToArray(), "origem-entidade-inexistente");
        CollectionAssert.Contains(erros.Select(erro => erro.Codigo).ToArray(), "vinculos-divergentes-do-manifesto");

        DefinirCelulaXlsx(xlsx, "VinculosOrigens", "D2", "v-sintetica-1");
        DefinirCelulaXlsx(xlsx, "VinculosOrigens", "E2", "Duplicata");
        var papelDuplicataIncompativel = LeitorPlanilhaImportacaoV2.Ler(xlsx);
        Assert.IsTrue(papelDuplicataIncompativel.Sucesso);
        var errosDuplicata = ValidadorSemanticoPlanilhaImportacaoV2.Validar(papelDuplicataIncompativel.Planilha!, manifesto!);
        CollectionAssert.Contains(errosDuplicata.Select(erro => erro.Codigo).ToArray(), "origem-decisao-vinculo-divergente");

        DefinirCelulaXlsx(xlsx, "Lote", "A3", "1");
        var versaoMistaV2 = LeitorPlanilhaImportacaoV2.Ler(xlsx);
        Assert.IsFalse(versaoMistaV2.Sucesso);
        CollectionAssert.Contains(versaoMistaV2.Erros.Select(erro => erro.Codigo).ToArray(), "versao-incompativel");
        Assert.IsFalse(LeitorPlanilhaImportacaoV1.Ler(xlsx).Sucesso);
    }

    [TestMethod]
    public void CanonicalizadorV2_PermaneceEstavelAoReempacotarXlsx()
    {
        var destino = Path.Combine(_diretorioTemporario, "exportacao-reempacotamento-v2");
        Assert.IsTrue(ExportadorSelecaoPlanilha.Exportar(_pacote, destino).Exportada);
        var caminho = Path.Combine(destino, "lote-v2.xlsx");
        var primeiraLeitura = LeitorPlanilhaImportacaoV2.Ler(caminho);
        Assert.IsTrue(primeiraLeitura.Sucesso);
        var primeiroDigest = CanonicalizadorPlanilhaImportacaoV2.CalcularDigest(primeiraLeitura.Planilha!);

        using (var documento = SpreadsheetDocument.Open(caminho, isEditable: true))
            documento.WorkbookPart!.Workbook!.Save();

        var segundaLeitura = LeitorPlanilhaImportacaoV2.Ler(caminho);
        Assert.IsTrue(segundaLeitura.Sucesso);
        Assert.AreEqual(primeiroDigest, CanonicalizadorPlanilhaImportacaoV2.CalcularDigest(segundaLeitura.Planilha!));
    }

    [TestMethod]
    public async Task AplicarV2_GravaSnapshotManifestoOrigensEVinculosAtomicamenteEReconheceReplay()
    {
        DefinirCelula("Parcelas", "D2", "11000", numero: true);
        var destino = Path.Combine(_diretorioTemporario, "exportacao-para-aplicar");
        var exportacao = ExportadorSelecaoPlanilha.Exportar(_pacote, destino);
        Assert.IsTrue(exportacao.Exportada, string.Join(',', exportacao.Erros));
        var xlsx = Path.Combine(destino, "lote-v2.xlsx");
        var leitura = LeitorPlanilhaImportacaoV2.Ler(xlsx);
        var manifesto = JsonSerializer.Deserialize<ManifestoSelecaoPlanilhaV1>(
            File.ReadAllText(Path.Combine(destino, "manifesto.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.IsTrue(leitura.Sucesso);
        Assert.IsNotNull(manifesto);
        var previa = CriadorPreviaPlanilhaImportacaoV2.Criar(leitura.Planilha!, manifesto!);
        Assert.IsTrue(previa.PodeAplicar, string.Join(',', previa.Erros.Select(erro => $"{erro.Codigo}:{erro.Aba}:{erro.Linha}:{erro.Coluna}")) +
            " Lote=" + string.Join(';', leitura.Planilha!.Abas["Lote"].Where(l => (string?)l.Campos["escopoConferencia"] == "Aba").Select(l => $"{l.Campos["codigoEscopo"]}:{l.Campos["linhasOriginaisConferidas"]}")) +
            " Origens=" + string.Join(';', leitura.Planilha.Abas["Origens"].Select(l => $"{l.Campos["abaOriginal"]}:{l.Campos["linhaOriginal"]}")));
        var banco = Path.Combine(_diretorioTemporario, "banco-v2-sintetico.sqlite");
        var backup = Path.Combine(_diretorioTemporario, "backup-v2-sintetico.sqlite");
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(await new InicializadorSqlite().InicializarAsync(banco));
        Assert.AreEqual(CodigoResultadoBackupSqlite.Criado, (await new BackupBancoSqlite().CriarAsync(banco, backup)).Codigo);

        var revisaoDivergente = await new AplicadorLoteImportacaoSqlite().AplicarV2Async(
            banco, backup, leitura.Planilha!, manifesto!, previa.LoteId!, previa.DigestSha256, 1);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.RevisaoDivergente, revisaoDivergente.Codigo);
        var manifestoDivergenteAntes = manifesto! with { HashFonteSha256 = new string('b', 64) };
        var rejeitadaAntes = await new AplicadorLoteImportacaoSqlite().AplicarV2Async(
            banco, backup, leitura.Planilha!, manifestoDivergenteAntes, previa.LoteId!, previa.DigestSha256, 0);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.PreviaInvalida, rejeitadaAntes.Codigo);
        var manifestoAusente = await new AplicadorLoteImportacaoSqlite().AplicarV2Async(
            banco, backup, leitura.Planilha!, null!, previa.LoteId!, previa.DigestSha256, 0);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoInvalida, manifestoAusente.Codigo);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM LotesImportacao;"));
        using (var lease = LeaseBancoSqlite.TentarAdquirir(banco))
        {
            Assert.IsNotNull(lease);
            var ocupado = await new AplicadorLoteImportacaoSqlite().AplicarV2Async(
                banco, backup, leitura.Planilha!, manifesto!, previa.LoteId!, previa.DigestSha256, 0);
            Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.BancoOcupado, ocupado.Codigo);
        }

        var cancelada = await new AplicadorLoteImportacaoSqlite(
            new BackupBancoSqlite(), new GeradorIdAplicacaoV2(), new IntervencaoCancelamentoDepoisDasVendas())
            .AplicarV2Async(banco, backup, leitura.Planilha!, manifesto!, previa.LoteId!, previa.DigestSha256, 0);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.Cancelado, cancelada.Codigo);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM LotesImportacao;"));

        var falhaIntermediaria = new IntervencaoFalhaDepoisDasVendas();
        var aplicador = new AplicadorLoteImportacaoSqlite(new BackupBancoSqlite(), new GeradorIdAplicacaoV2(), falhaIntermediaria);
        var comFalha = await aplicador.AplicarV2Async(banco, backup, leitura.Planilha!, manifesto!, previa.LoteId!, previa.DigestSha256, 0);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.FalhaArmazenamento, comFalha.Codigo);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(banco, "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM LotesImportacao;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM Vendas;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM OrigensFisicasImportacaoV2;"));

        aplicador = new AplicadorLoteImportacaoSqlite(new BackupBancoSqlite(), new GeradorIdAplicacaoV2(), new IntervencaoRespostaPerdida());
        var respostaPerdida = await aplicador.AplicarV2Async(banco, backup, leitura.Planilha!, manifesto!, previa.LoteId!, previa.DigestSha256, 0);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoIndeterminada, respostaPerdida.Codigo);
        aplicador = new AplicadorLoteImportacaoSqlite();
        var aplicada = await aplicador.AplicarV2Async(banco, backup, leitura.Planilha!, manifesto!, previa.LoteId!, previa.DigestSha256, 0);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.JaAplicado, aplicada.Codigo);
        Assert.AreEqual(1L, aplicada.RevisaoConfirmada);

        Assert.AreEqual(1L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM LotesImportacao WHERE VersaoFormato = 2 AND Finalidade = 'Avaliacao';"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM OrigensImportacao;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM OrigensFisicasImportacaoV2;"));
        Assert.AreEqual(3L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM VinculosOrigensImportacaoV2;"));
        Assert.AreEqual(7L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM TotaisLoteImportacaoV2;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(banco, "SELECT COUNT(*) FROM TotaisLoteImportacao;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(banco, "SELECT LinhasOriginaisConferidas FROM TotaisLoteImportacaoV2 WHERE Escopo = 'Aba' AND CodigoEscopo = 'PrejuizosParaLancamento2026';"));

        var consulta = await new ConsultorLoteImportacaoSqlite().ConsultarAsync(banco, previa.LoteId!);
        Assert.AreEqual(CodigoResultadoConsultaLoteImportacaoSqlite.Encontrado, consulta.Codigo);
        Assert.AreEqual(2, consulta.Lote!.VersaoFormato);
        Assert.AreEqual(manifesto!.DigestManifestoSha256, consulta.Lote.DigestManifestoSha256);
        Assert.AreEqual(previa.DigestSha256, consulta.Lote.DigestSha256);
        Assert.AreEqual(7, consulta.Lote.Totais.Count);

        var replay = await aplicador.AplicarV2Async(banco, backup, leitura.Planilha!, manifesto!, previa.LoteId!, previa.DigestSha256, 0);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.JaAplicado, replay.Codigo);
        Assert.AreEqual(1L, await ConsultarEscalarAsync(banco, "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));

        var armazenamento = new ArmazenamentoVendasSqlite();
        var carregamento = await armazenamento.CarregarAsync(banco, new DateOnly(2026, 11, 30));
        var snapshotComercial = Assert.IsInstanceOfType<ResultadoArmazenamento<SnapshotVendas>.Sucesso>(carregamento).Valor;
        var vendaImportada = snapshotComercial.Conjunto.Vendas.First();
        var vendaEditada = Assert.IsInstanceOfType<ResultadoDominio<Venda>.Sucesso>(
            vendaImportada.EditarCliente(
                $"{vendaImportada.Cliente.Nome} revisada",
                cpf: null,
                telefone: null,
                "edição comercial sintética após importação v2")).Valor;
        var clienteNativo = Assert.IsInstanceOfType<ResultadoDominio<DadosClienteVenda>.Sucesso>(
            DadosClienteVenda.Criar("Cliente nativo sintético", "52998224725", "11987654321", null)).Valor;
        var vendaNativa = Assert.IsInstanceOfType<ResultadoDominio<Venda>.Sucesso>(Venda.Cadastrar(
            "venda-nativa-v2-comercial-sintetica",
            clienteNativo,
            new DateOnly(2026, 11, 1),
            Assert.IsInstanceOfType<ResultadoDominio<Dinheiro>.Sucesso>(Dinheiro.Criar(10_000)).Valor,
            1,
            ["parcela-nativa-v2-comercial-sintetica"],
            new DateOnly(2026, 11, 30))).Valor;
        var vendasEditadas = snapshotComercial.Conjunto.Vendas
            .Select(venda => venda.Id == vendaImportada.Id ? vendaEditada : venda)
            .Append(vendaNativa)
            .ToArray();
        Assert.IsInstanceOfType<ResultadoArmazenamento<long>.Sucesso>(await armazenamento.SalvarAsync(
            banco,
            vendasEditadas,
            snapshotComercial.Revisao,
            new DateOnly(2026, 11, 30)));
        var aposEdicao = Assert.IsInstanceOfType<ResultadoArmazenamento<SnapshotVendas>.Sucesso>(
            await armazenamento.CarregarAsync(banco, new DateOnly(2026, 11, 30))).Valor;
        var vendaAposEdicao = aposEdicao.Conjunto.Vendas.Single(venda => venda.Id == vendaImportada.Id);
        var inativada = Assert.IsInstanceOfType<ResultadoDominio<Venda>.Sucesso>(
            vendaAposEdicao.AlterarStatusAdministrativo(StatusAdministrativoVenda.Inativo)).Valor;
        var aposStatus = Assert.IsInstanceOfType<ResultadoArmazenamento<long>.Sucesso>(await armazenamento.SalvarAsync(
            banco,
            aposEdicao.Conjunto.Vendas.Select(venda => venda.Id == vendaImportada.Id ? inativada : venda).ToArray(),
            aposEdicao.Revisao,
            new DateOnly(2026, 11, 30))).Valor;
        Assert.AreEqual(3L, aposStatus);

        var snapshotInativado = Assert.IsInstanceOfType<ResultadoArmazenamento<SnapshotVendas>.Sucesso>(
            await armazenamento.CarregarAsync(banco, new DateOnly(2026, 11, 30))).Valor;
        var reativada = Assert.IsInstanceOfType<ResultadoDominio<Venda>.Sucesso>(
            snapshotInativado.Conjunto.Vendas.Single(venda => venda.Id == vendaImportada.Id)
                .AlterarStatusAdministrativo(StatusAdministrativoVenda.Ativo)).Valor;
        var reativacao = Assert.IsInstanceOfType<ResultadoArmazenamento<long>.Sucesso>(await armazenamento.SalvarAsync(
            banco,
            snapshotInativado.Conjunto.Vendas.Select(venda => venda.Id == vendaImportada.Id ? reativada : venda).ToArray(),
            snapshotInativado.Revisao,
            new DateOnly(2026, 11, 30))).Valor;
        Assert.AreEqual(4L, reativacao);

        var snapshotReativado = Assert.IsInstanceOfType<ResultadoArmazenamento<SnapshotVendas>.Sucesso>(
            await armazenamento.CarregarAsync(banco, new DateOnly(2026, 11, 30))).Valor;
        var nativaAposReativacao = snapshotReativado.Conjunto.Vendas.Single(venda => venda.Id == vendaNativa.Id);
        var pagamentoNativo = Assert.IsInstanceOfType<ResultadoDominio<Venda>.Sucesso>(nativaAposReativacao.RegistrarPagamento(
            "recebimento-nativo-v2-comercial-sintetico",
            "parcela-nativa-v2-comercial-sintetica",
            Assert.IsInstanceOfType<ResultadoDominio<Dinheiro>.Sucesso>(Dinheiro.Criar(10_000)).Valor,
            new DateOnly(2026, 11, 1),
            FormaPagamento.Pix,
            new DateOnly(2026, 11, 30))).Valor;
        var baixaNativa = Assert.IsInstanceOfType<ResultadoArmazenamento<long>.Sucesso>(await armazenamento.SalvarAsync(
            banco,
            snapshotReativado.Conjunto.Vendas.Select(venda => venda.Id == vendaNativa.Id ? pagamentoNativo : venda).ToArray(),
            snapshotReativado.Revisao,
            new DateOnly(2026, 11, 30))).Valor;
        Assert.AreEqual(5L, baixaNativa);

        var snapshotPago = Assert.IsInstanceOfType<ResultadoArmazenamento<SnapshotVendas>.Sucesso>(
            await armazenamento.CarregarAsync(banco, new DateOnly(2026, 11, 30))).Valor;
        var nativaPaga = snapshotPago.Conjunto.Vendas.Single(venda => venda.Id == vendaNativa.Id);
        var pagamentoCorrigido = Assert.IsInstanceOfType<ResultadoDominio<Venda>.Sucesso>(nativaPaga.CorrigirPagamento(
            "recebimento-nativo-v2-comercial-sintetico",
            Assert.IsInstanceOfType<ResultadoDominio<Dinheiro>.Sucesso>(Dinheiro.Criar(10_500)).Valor,
            new DateOnly(2026, 11, 2),
            FormaPagamento.Dinheiro,
            new DateOnly(2026, 11, 30),
            snapshotPago.Conjunto.Vendas,
            "correção sintética")).Valor;
        var correcaoNativa = Assert.IsInstanceOfType<ResultadoArmazenamento<long>.Sucesso>(await armazenamento.SalvarAsync(
            banco,
            snapshotPago.Conjunto.Vendas.Select(venda => venda.Id == vendaNativa.Id ? pagamentoCorrigido : venda).ToArray(),
            snapshotPago.Revisao,
            new DateOnly(2026, 11, 30))).Valor;
        Assert.AreEqual(6L, correcaoNativa);

        Assert.AreEqual(6L, await ConsultarEscalarAsync(banco, "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            banco,
            $"SELECT COUNT(*) FROM LotesImportacao WHERE LoteId = '{previa.LoteId}' AND VersaoFormato = 2 AND DigestSha256 = '{previa.DigestSha256}' AND DigestManifestoSha256 = '{manifesto!.DigestManifestoSha256}' AND RevisaoConfirmada = 1;"));
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            banco,
            $"SELECT COUNT(*) FROM OrigensFisicasImportacaoV2 WHERE LoteId = '{previa.LoteId}';"));
        Assert.AreEqual(3L, await ConsultarEscalarAsync(
            banco,
            $"SELECT COUNT(*) FROM VinculosOrigensImportacaoV2 WHERE LoteId = '{previa.LoteId}';"));
        Assert.AreEqual(7L, await ConsultarEscalarAsync(
            banco,
            $"SELECT COUNT(*) FROM TotaisLoteImportacaoV2 WHERE LoteId = '{previa.LoteId}';"));

        var manifestoAlterado = manifesto with { HashFonteSha256 = new string('b', 64) };
        var divergente = await aplicador.AplicarV2Async(banco, backup, leitura.Planilha!, manifestoAlterado, previa.LoteId!, previa.DigestSha256, 0);
        Assert.AreEqual(CodigoResultadoAplicacaoLoteSqlite.PreviaInvalida, divergente.Codigo);
        Assert.AreEqual(6L, await ConsultarEscalarAsync(banco, "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
    }

    private ResultadoExportacaoSelecaoPlanilha Exportar(string nome)
    {
        var destino = Path.Combine(_diretorioTemporario, nome);
        var resultado = ExportadorSelecaoPlanilha.Exportar(_pacote, destino);
        Assert.IsTrue(resultado.Exportada, string.Join(',', resultado.Erros));
        return resultado;
    }

    private void PrepararSelecaoValida()
    {
        if (Directory.Exists(_pacote)) Directory.Delete(_pacote, recursive: true);
        var fonte = Path.Combine(_diretorioTemporario, "fonte.xlsx");
        var preparado = PreparadorOriginalPlanilha.Preparar(fonte, _pacote, new DateOnly(2026, 11, 30));
        Assert.IsTrue(preparado.Preparado, string.Join(',', preparado.Erros));
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: true);
        var workbook = documento.WorkbookPart!.Workbook!;
        var candidatos = ObterWorksheet(documento, "Candidatos");
        foreach (var row in candidatos.GetFirstChild<SheetData>()!.Elements<Row>().Skip(1))
        {
            DefinirValor(row, "B", "Excluir");
            DefinirValor(row, "C", "fora-da-selecao-sintetica");
        }

        var linhas = ObterWorksheet(documento, "Linhas");
        foreach (var row in linhas.GetFirstChild<SheetData>()!.Elements<Row>().Skip(1))
        {
            DefinirValor(row, "C", "ExcluirPendente");
            DefinirValor(row, "E", "fora-da-selecao-sintetica");
        }

        var linhaSelecionada = linhas.GetFirstChild<SheetData>()!.Elements<Row>().Skip(1).Single(row =>
            LerValor(row, "A") == "CONTROLE POR FORA" && LerValor(row, "B") == "2");
        _linhaOrigemSelecionada = linhaSelecionada.RowIndex!.Value;
        _idCandidatoSelecionado = LerValor(linhaSelecionada, "D")!;
        var candidatoSelecionado = candidatos.GetFirstChild<SheetData>()!.Elements<Row>().Skip(1).Single(row => LerValor(row, "A") == _idCandidatoSelecionado);
        _linhaCandidatoSelecionado = candidatoSelecionado.RowIndex!.Value;
        DefinirValor(candidatoSelecionado, "B", "Incluir");
        DefinirValor(candidatoSelecionado, "C", "");
        DefinirValor(candidatoSelecionado, "D", "v-sintetica-1");
        DefinirValor(linhaSelecionada, "C", "Incluir");
        DefinirValor(linhaSelecionada, "E", "");

        var vendas = ObterWorksheet(documento, "Vendas");
        AdicionarLinhaFinanceira(vendas, new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["vendaOrigemId"] = "v-sintetica-1", ["nome"] = "Cliente Sintético Exportação", ["cpf"] = null,
            ["telefone"] = null, ["descricao"] = null, ["dataVenda"] = "2026-01-10", ["temEntrada"] = "false",
            ["origemAdministrativa"] = "ControlePorFora"
        });
        AdicionarLinhaFinanceira(ObterWorksheet(documento, "Parcelas"), new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["parcelaOrigemId"] = "p-sintetica-1", ["vendaOrigemId"] = "v-sintetica-1", ["numero"] = "1",
            ["valorBaseCentavos"] = "10000", ["vencimento"] = "2026-02-10", ["situacaoConferidaOrigem"] = "Paga"
        });
        AdicionarLinhaFinanceira(ObterWorksheet(documento, "Recebimentos"), new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["recebimentoOrigemId"] = "r-sintetica-1", ["vendaOrigemId"] = "v-sintetica-1", ["ordemRegistro"] = "1",
            ["tipo"] = "Historico", ["valorRecebidoCentavos"] = "11000", ["data"] = "2026-02-10", ["forma"] = "Pix"
        });
        AdicionarLinhaFinanceira(ObterWorksheet(documento, "Alocacoes"), new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["recebimentoOrigemId"] = "r-sintetica-1", ["parcelaOrigemId"] = "p-sintetica-1",
            ["valorRecebidoAlocadoCentavos"] = "11000", ["ordem"] = "1"
        });

        var vinculos = ObterWorksheet(documento, "Vinculos");
        AdicionarLinhaVinculo(vinculos, "CONTROLE POR FORA", 2, "Venda", "v-sintetica-1");
        AdicionarLinhaVinculo(vinculos, "CONTROLE POR FORA", 2, "Parcela", "p-sintetica-1");
        AdicionarLinhaVinculo(vinculos, "CONTROLE POR FORA", 2, "Recebimento", "r-sintetica-1");
        workbook.Save();
    }

    private void DefinirCelula(string aba, string referencia, string valor, bool numero = false)
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: true);
        var worksheet = ObterWorksheet(documento, aba);
        var rowNumber = uint.Parse(new string(referencia.Where(char.IsAsciiDigit).ToArray()), CultureInfo.InvariantCulture);
        var row = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().Single(item => item.RowIndex?.Value == rowNumber);
        var coluna = new string(referencia.TakeWhile(char.IsAsciiLetter).ToArray());
        DefinirValor(row, coluna, valor, numero);
        worksheet.Save();
    }

    private static void DefinirCelulaXlsx(string caminho, string aba, string referencia, string valor)
    {
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var worksheet = ObterWorksheet(documento, aba);
        var rowNumber = uint.Parse(new string(referencia.Where(char.IsAsciiDigit).ToArray()), CultureInfo.InvariantCulture);
        var row = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().Single(item => item.RowIndex?.Value == rowNumber);
        var coluna = new string(referencia.TakeWhile(char.IsAsciiLetter).ToArray());
        DefinirValor(row, coluna, valor);
        worksheet.Save();
    }

    private static void DefinirValor(Row row, string coluna, string valor, bool numero = false)
    {
        var cell = row.Elements<Cell>().SingleOrDefault(item => item.CellReference!.Value!.StartsWith(coluna, StringComparison.Ordinal));
        if (cell is null)
        {
            cell = new Cell { CellReference = $"{coluna}{row.RowIndex!.Value}" };
            row.AppendChild(cell);
        }

        cell.InlineString = null;
        if (numero)
        {
            cell.DataType = CellValues.Number;
            cell.CellValue = new CellValue(valor);
        }
        else
        {
            cell.DataType = CellValues.InlineString;
            cell.CellValue = null;
            cell.InlineString = new InlineString(new Text(valor) { Space = SpaceProcessingModeValues.Preserve });
        }
    }

    private static void AdicionarLinhaFinanceira(Worksheet worksheet, IReadOnlyDictionary<string, string?> campos)
    {
        var rowIndex = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().Max(row => row.RowIndex?.Value ?? 0U) + 1;
        var cabecalhos = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().First().Elements<Cell>()
            .ToDictionary(cell => LerValor(cell)!, cell => ColunaReferencia(cell.CellReference!.Value!), StringComparer.Ordinal);
        var row = new Row { RowIndex = rowIndex };
        foreach (var campo in campos)
        {
            if (campo.Value is null) continue;
            var coluna = cabecalhos[campo.Key];
            var indiceColuna = NumeroColuna(coluna);
            var cell = new Cell { CellReference = $"{NomeColuna(indiceColuna)}{rowIndex}" };
            if (campo.Key is "numero" or "valorBaseCentavos" or "ordemRegistro" or "valorRecebidoCentavos" or "valorRecebidoAlocadoCentavos" or "ordem")
            {
                cell.DataType = CellValues.Number;
                cell.CellValue = new CellValue(campo.Value);
            }
            else
            {
                cell.DataType = CellValues.InlineString;
                cell.InlineString = new InlineString(new Text(campo.Value));
            }

            row.AppendChild(cell);
        }

        worksheet.GetFirstChild<SheetData>()!.AppendChild(row);
    }

    private static void AdicionarLinhaVinculo(Worksheet worksheet, string aba, int linha, string tipo, string id)
    {
        var rowIndex = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().Max(row => row.RowIndex?.Value ?? 0U) + 1;
        var valores = new[] { aba, linha.ToString(CultureInfo.InvariantCulture), tipo, id, "Canonica", aba, linha.ToString(CultureInfo.InvariantCulture) };
        var row = new Row { RowIndex = rowIndex };
        for (var indice = 0; indice < valores.Length; indice++)
        {
            row.AppendChild(new Cell
            {
                CellReference = $"{NomeColuna(indice)}{rowIndex}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(valores[indice]))
            });
        }

        worksheet.GetFirstChild<SheetData>()!.AppendChild(row);
    }

    private void ReempacotarWorkbookTrabalho()
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: true);
        documento.WorkbookPart!.Workbook!.Save();
    }

    private void AdicionarContratoExcluidoComValorDesconhecido()
    {
        using var documento = SpreadsheetDocument.Open(Path.Combine(_pacote, "trabalho.xlsx"), isEditable: true);
        AdicionarLinhaFinanceira(ObterWorksheet(documento, "Vendas"), new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["vendaOrigemId"] = "v-excluida-desconhecida", ["nome"] = "Cliente Excluído Sintético", ["cpf"] = null,
            ["telefone"] = null, ["descricao"] = null, ["dataVenda"] = "2026-01-10", ["temEntrada"] = "false",
            ["origemAdministrativa"] = "PrejuizosParaLancamento2026"
        });
        AdicionarLinhaFinanceira(ObterWorksheet(documento, "Parcelas"), new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["parcelaOrigemId"] = "p-excluida-desconhecida", ["vendaOrigemId"] = "v-excluida-desconhecida",
            ["numero"] = "1", ["valorBaseCentavos"] = "VALOR DESCONHECIDO", ["vencimento"] = "2026-02-10",
            ["situacaoConferidaOrigem"] = "Pendente"
        });
        documento.WorkbookPart!.Workbook!.Save();
    }

    private static Worksheet ObterWorksheet(SpreadsheetDocument documento, string nome)
    {
        var workbookPart = documento.WorkbookPart!;
        var sheet = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(item => item.Name == nome);
        return ((WorksheetPart)workbookPart.GetPartById(sheet.Id!.Value!)).Worksheet!;
    }

    private static IReadOnlyList<Dictionary<string, string?>> LerTabela(SpreadsheetDocument documento, string relationshipId)
    {
        var worksheet = ((WorksheetPart)documento.WorkbookPart!.GetPartById(relationshipId)).Worksheet!;
        var rows = worksheet.GetFirstChild<SheetData>()!.Elements<Row>().ToArray();
        var cabecalhos = rows[0].Elements<Cell>().ToDictionary(
            cell => ColunaReferencia(cell.CellReference!.Value!),
            cell => LerValor(cell)!,
            StringComparer.Ordinal);
        return rows.Skip(1).Select(row => row.Elements<Cell>().ToDictionary(
            cell => cabecalhos[ColunaReferencia(cell.CellReference!.Value!)],
            cell => LerValor(cell),
            StringComparer.Ordinal)).ToArray();
    }

    private static string? LerValor(Row row, string coluna) =>
        row.Elements<Cell>().SingleOrDefault(cell => cell.CellReference?.Value?.StartsWith(coluna, StringComparison.Ordinal) == true) is { } cell
            ? LerValor(cell)
            : null;

    private static string? LerValor(Cell cell) =>
        cell.DataType?.Value == CellValues.InlineString ? cell.InlineString?.InnerText : cell.CellValue?.Text;

    private static string ColunaReferencia(string referencia) => new(referencia.TakeWhile(char.IsAsciiLetter).ToArray());

    private static int NumeroColuna(string coluna)
    {
        var numero = 0;
        foreach (var caractere in coluna) numero = (numero * 26) + char.ToUpperInvariant(caractere) - 'A' + 1;
        return numero - 1;
    }

    private static string NomeColuna(int indiceZeroBased)
    {
        var numero = indiceZeroBased + 1;
        var nome = string.Empty;
        while (numero > 0)
        {
            var resto = (numero - 1) % 26;
            nome = (char)('A' + resto) + nome;
            numero = (numero - 1) / 26;
        }
        return nome;
    }

    private static async Task<long> ConsultarEscalarAsync(string caminhoBanco, string sql)
    {
        await using var conexao = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={caminhoBanco};Pooling=False");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return Convert.ToInt64(await comando.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private sealed class GeradorIdAplicacaoV2 : IGeradorIdentificadores
    {
        private int _proximo;
        public string Gerar() => $"v2-interno-{Interlocked.Increment(ref _proximo):D4}";
    }

    private sealed class IntervencaoFalhaDepoisDasVendas : IIntervencaoTransacionalAplicacaoLoteSqlite
    {
        public Task DepoisDeGravarVendasAsync(CancellationToken cancellationToken) =>
            throw new IOException("Falha sintética durante a transação.");

        public Task ConfirmarAsync(IDbContextTransaction transacao, CancellationToken cancellationToken) =>
            transacao.CommitAsync(cancellationToken);
    }

    private sealed class IntervencaoRespostaPerdida : IIntervencaoTransacionalAplicacaoLoteSqlite
    {
        public Task DepoisDeGravarVendasAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public async Task ConfirmarAsync(IDbContextTransaction transacao, CancellationToken cancellationToken)
        {
            await transacao.CommitAsync(cancellationToken);
            throw new IOException("Resposta sintética perdida após commit.");
        }
    }

    private sealed class IntervencaoCancelamentoDepoisDasVendas : IIntervencaoTransacionalAplicacaoLoteSqlite
    {
        public Task DepoisDeGravarVendasAsync(CancellationToken cancellationToken) =>
            throw new OperationCanceledException(cancellationToken);

        public Task ConfirmarAsync(IDbContextTransaction transacao, CancellationToken cancellationToken) =>
            transacao.CommitAsync(cancellationToken);
    }
}
