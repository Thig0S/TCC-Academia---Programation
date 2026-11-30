using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using MediatR;
using VendasEmAberto.Aplicacao.Composicao;
using VendasEmAberto.Aplicacao.Contratos;
using VendasEmAberto.Aplicacao.Funcionalidades.Relatorios.ConsultarPeriodo;
using VendasEmAberto.Aplicacao.Funcionalidades.Relatorios.ConsultarRelatorioMensal;
using VendasEmAberto.Aplicacao.Funcionalidades.Vendas.AlterarStatusVenda;
using VendasEmAberto.Aplicacao.Funcionalidades.Vendas.ConsultarColecaoVendas;
using VendasEmAberto.Aplicacao.Funcionalidades.Vendas.ConsultarVenda;
using VendasEmAberto.Aplicacao.Funcionalidades.VisaoGeral.ConsultarVisaoGeral;
using VendasEmAberto.Aplicacao.Persistencia;
using VendasEmAberto.Dominio.Projecoes;
using VendasEmAberto.Dominio.Recebimentos;
using VendasEmAberto.Dominio.Valores;
using VendasEmAberto.Dominio.Vendas;
using VendasEmAberto.Infraestrutura.Composicao;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

namespace VendasEmAberto.IntegrationTests.Persistencia;

[TestClass]
public sealed class LeitorHistoricoImportadoVendasSqliteTests
{
    private static readonly DateOnly Referencia = new(2027, 4, 30);
    private readonly InicializadorSqlite _inicializador = new();
    private readonly LeitorVendasSqlite _leitor = new();
    private string _diretorioTemporario = string.Empty;
    private string _caminhoBanco = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-em-aberto-imported-history-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_diretorioTemporario);
        _caminhoBanco = Path.Combine(_diretorioTemporario, "persistencia.db");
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

    public static IEnumerable<object[]> CorrupcoesPersistidas() =>
    [
        [new CasoCorrupcao(
            "contato-nulo-em-venda-nativa",
            "UPDATE Vendas SET ClienteCpf = NULL WHERE Id = 'venda-nativa';",
            IgnorarChecks: true)],
        [new CasoCorrupcao(
            "proveniencia-de-venda-desconhecida",
            "UPDATE Vendas SET Proveniencia = 99 WHERE Id = 'venda-importada';",
            IgnorarChecks: true)],
        [new CasoCorrupcao(
            "proveniencia-de-recebimento-desconhecida",
            "UPDATE Recebimentos SET Proveniencia = 99 WHERE Id = 'recebimento-importado-sem-data';",
            IgnorarChecks: true)],
        [new CasoCorrupcao(
            "origem-de-recebimento-desconhecida",
            "UPDATE Recebimentos SET Origem = 99 WHERE Id = 'recebimento-importado-sem-data';",
            IgnorarChecks: true)],
        [new CasoCorrupcao(
            "data-nula-em-baixa-nativa",
            "UPDATE Recebimentos SET Data = NULL WHERE Id = 'recebimento-nativo-individual';",
            IgnorarChecks: true)],
        [new CasoCorrupcao(
            "forma-nula-em-baixa-nativa",
            "UPDATE Recebimentos SET Forma = NULL WHERE Id = 'recebimento-nativo-individual';",
            IgnorarChecks: true)],
        [new CasoCorrupcao(
            "proveniencia-importada-em-tipo-individual",
            "UPDATE Recebimentos SET Proveniencia = 1 WHERE Id = 'recebimento-nativo-individual';",
            IgnorarChecks: true)]
    ];

    [TestMethod]
    public async Task Carregar_ReidrataVendasImportadasComNulosEConservaBaixaNativaHistoricoEMeses()
    {
        await PrepararFixtureAsync();

        var resultado = await _leitor.CarregarAsync(_caminhoBanco, Referencia);

        var snapshot = ExigirSnapshot(resultado);
        Assert.AreEqual(12L, snapshot.Revisao);
        Assert.AreEqual(2, snapshot.Conjunto.Vendas.Count);

        var vendaImportada = snapshot.Conjunto.Vendas[0];
        Assert.AreEqual("venda-importada", vendaImportada.Id);
        Assert.AreEqual(ProvenienciaVenda.Importada, vendaImportada.Proveniencia);
        Assert.AreEqual(StatusAdministrativoVenda.Prejuizo, vendaImportada.StatusAdministrativo);
        Assert.IsNull(vendaImportada.Cliente.Cpf);
        Assert.IsNull(vendaImportada.Cliente.Telefone);
        Assert.AreEqual(75_000L, vendaImportada.ValorTotalBase.Centavos);
        CollectionAssert.AreEqual(
            new[]
            {
                new DateOnly(2027, 1, 15),
                new DateOnly(2027, 2, 8),
                new DateOnly(2027, 3, 22),
                new DateOnly(2027, 4, 3),
                new DateOnly(2027, 5, 19)
            },
            vendaImportada.Parcelas.Select(parcela => parcela.Vencimento).ToArray());

        var entrada = vendaImportada.Recebimentos[0];
        Assert.AreEqual(OrigemRecebimento.Entrada, entrada.Origem);
        Assert.AreEqual(ProvenienciaRecebimento.Importado, entrada.Proveniencia);
        Assert.IsNull(entrada.Data);
        Assert.IsNull(entrada.Forma);
        Assert.AreEqual("parcela-importada-1", entrada.Alocacoes.Single().ParcelaId);

        var historicoSemData = vendaImportada.Recebimentos[1];
        Assert.AreEqual(OrigemRecebimento.HistoricoImportado, historicoSemData.Origem);
        Assert.AreEqual(ProvenienciaRecebimento.Importado, historicoSemData.Proveniencia);
        Assert.IsNull(historicoSemData.Data);
        Assert.IsNotNull(historicoSemData.Forma);
        Assert.AreEqual(13_000L, historicoSemData.Valor.Centavos);
        Assert.AreEqual(1_000L, historicoSemData.Acrescimo.Centavos);
        Assert.AreEqual("parcela-importada-2", historicoSemData.Alocacoes.Single().ParcelaId);

        var historicoFormaDesconhecida = vendaImportada.Recebimentos[2];
        Assert.AreEqual(new DateOnly(2027, 3, 20), historicoFormaDesconhecida.Data);
        Assert.IsNull(historicoFormaDesconhecida.Forma);
        Assert.AreEqual(2_000L, historicoFormaDesconhecida.Acrescimo.Centavos);
        Assert.AreEqual("parcela-importada-3", historicoFormaDesconhecida.Alocacoes.Single().ParcelaId);

        var pagamentoNativo = vendaImportada.Recebimentos[3];
        Assert.AreEqual(OrigemRecebimento.Individual, pagamentoNativo.Origem);
        Assert.AreEqual(ProvenienciaRecebimento.Nativo, pagamentoNativo.Proveniencia);
        Assert.AreEqual(new DateOnly(2027, 4, 15), pagamentoNativo.Data);
        Assert.IsNotNull(pagamentoNativo.Forma);
        Assert.AreEqual("parcela-importada-4", pagamentoNativo.Alocacoes.Single().ParcelaId);

        var vendaNativa = snapshot.Conjunto.Vendas[1];
        Assert.AreEqual(ProvenienciaVenda.Nativa, vendaNativa.Proveniencia);
        Assert.AreEqual("12345678909", vendaNativa.Cliente.Cpf);
        Assert.AreEqual("1198765432", vendaNativa.Cliente.Telefone);

        var relatorioMarco = ExigirRelatorio(snapshot.Conjunto, new DateOnly(2027, 3, 1));
        var relatorioAbril = ExigirRelatorio(snapshot.Conjunto, new DateOnly(2027, 4, 1));
        Assert.AreEqual(17_000L, relatorioMarco.TotalRecebido.Centavos);
        Assert.AreEqual(18_000L, relatorioAbril.TotalRecebido.Centavos);
        Assert.AreEqual(23_000L, relatorioMarco.TotalRecebidoSemData.Centavos);
        Assert.AreEqual(23_000L, relatorioAbril.TotalRecebidoSemData.Centavos);
        Assert.AreEqual(2, relatorioMarco.RecebimentosSemData.Count);
        Assert.AreEqual(2, relatorioAbril.RecebimentosSemData.Count);
    }

    [TestMethod]
    public async Task AplicacaoSqlite_PropagaProvenienciaENulosEmConsultasComMesmaRevisaoEReferencia()
    {
        await PrepararFixtureAsync();
        using var provider = new ServiceCollection()
            .AdicionarAplicacao()
            .AdicionarPersistenciaSqlite(_caminhoBanco)
            .BuildServiceProvider(validateScopes: true);
        var sender = provider.GetRequiredService<ISender>();

        var ativacao = await sender.Send(new AlterarStatusVendaCommand(
            "venda-importada",
            StatusAdministrativoVenda.Ativo,
            Referencia,
            12));

        Assert.IsTrue(ativacao.IsSuccess);
        Assert.AreEqual(13L, ativacao.Value.Resumo.Revisao);
        Assert.AreEqual(ProvenienciaVendaResposta.Importada, ativacao.Value.Resumo.Proveniencia);

        var detalhe = await sender.Send(new ConsultarVendaQuery("venda-importada", Referencia));
        var colecao = await sender.Send(new ConsultarColecaoVendasQuery(ColecaoVendas.Abertas, Referencia));
        var painel = await sender.Send(new ConsultarVisaoGeralQuery(Referencia));
        var periodo = await sender.Send(new ConsultarPeriodoQuery(
            new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31), Referencia));
        var mensal = await sender.Send(new ConsultarRelatorioMensalQuery(2027, 3, Referencia));

        Assert.IsTrue(detalhe.IsSuccess);
        Assert.IsTrue(colecao.IsSuccess);
        Assert.IsTrue(painel.IsSuccess);
        Assert.IsTrue(periodo.IsSuccess);
        Assert.IsTrue(mensal.IsSuccess);

        var resumoDetalhe = detalhe.Value.Resumo;
        Assert.AreEqual(ProvenienciaVendaResposta.Importada, resumoDetalhe.Proveniencia);
        Assert.IsNull(resumoDetalhe.Cliente.Cpf);
        Assert.IsNull(resumoDetalhe.Cliente.Telefone);
        Assert.AreEqual(13L, resumoDetalhe.Revisao);
        Assert.AreEqual(Referencia, resumoDetalhe.Referencia);
        Assert.AreEqual(4, detalhe.Value.Recebimentos.Count);
        Assert.AreEqual(ProvenienciaRecebimentoResposta.Importado, detalhe.Value.Recebimentos[0].Proveniencia);
        Assert.IsNull(detalhe.Value.Recebimentos[0].Data);
        Assert.IsNull(detalhe.Value.Recebimentos[0].Forma);
        Assert.AreEqual(ProvenienciaRecebimentoResposta.Importado, detalhe.Value.Recebimentos[1].Proveniencia);
        Assert.IsNull(detalhe.Value.Recebimentos[1].Data);
        Assert.AreEqual(OrigemRecebimentoResposta.HistoricoImportado, detalhe.Value.Recebimentos[1].Origem);
        Assert.AreEqual(ProvenienciaRecebimentoResposta.Importado, detalhe.Value.Recebimentos[2].Proveniencia);
        Assert.IsNotNull(detalhe.Value.Recebimentos[2].Data);
        Assert.IsNull(detalhe.Value.Recebimentos[2].Forma);
        Assert.AreEqual(ProvenienciaRecebimentoResposta.Nativo, detalhe.Value.Recebimentos[3].Proveniencia);

        var vendaColecao = colecao.Value.Vendas.Single(venda => venda.Id == "venda-importada");
        AssertResumoImportado(vendaColecao);
        var vendaPainel = painel.Value.VendasRecentes.Single(venda => venda.Id == "venda-importada");
        AssertResumoImportado(vendaPainel);
        var vendaPeriodo = periodo.Value.Vendas.Single(venda => venda.Id == "venda-importada");
        AssertResumoImportado(vendaPeriodo);

        Assert.AreEqual(13L, painel.Value.Revisao);
        Assert.AreEqual(Referencia, painel.Value.Referencia);
        AssertResumoImportado(mensal.Value.Recebimentos.Single().Venda);
        var recebimentosSemData = mensal.Value.RecebimentosSemData;
        Assert.AreEqual(2, recebimentosSemData.Count);
        Assert.AreEqual(23_000L, mensal.Value.TotalRecebidoSemDataCentavos);
        Assert.IsTrue(recebimentosSemData.All(item =>
            item.Proveniencia == ProvenienciaRecebimentoResposta.Importado &&
            item.Venda.Proveniencia == ProvenienciaVendaResposta.Importada));
        Assert.IsTrue(recebimentosSemData.All(item =>
            item.Venda.Revisao == 13L && item.Venda.Referencia == Referencia));
        Assert.AreEqual(13L, mensal.Value.Revisao);
        Assert.AreEqual(Referencia, mensal.Value.Referencia);
        var recebimentoMensal = mensal.Value.Recebimentos.Single();
        Assert.AreEqual(ProvenienciaRecebimentoResposta.Importado, recebimentoMensal.Proveniencia);
        Assert.IsNull(recebimentoMensal.Forma);
        Assert.AreEqual(13L, recebimentoMensal.Venda.Revisao);
        Assert.AreEqual(Referencia, recebimentoMensal.Venda.Referencia);

        Assert.AreEqual(13L, colecao.Value.Revisao);
        Assert.AreEqual(Referencia, colecao.Value.Referencia);
        Assert.AreEqual(13L, periodo.Value.Revisao);
        Assert.AreEqual(Referencia, periodo.Value.Referencia);
    }

    [TestMethod]
    public async Task ApiHttp_ExpoeProvenienciaNullsEHistoricoImportadoSemPerderTiposDoContrato()
    {
        const long revisaoAcimaDaPrecisaoJavaScript = 9_007_199_254_740_993;
        await PrepararFixtureAsync();
        await ExecutarSqlAsync($"UPDATE EstadoArmazenamento SET Revisao = {revisaoAcimaDaPrecisaoJavaScript} WHERE Id = 1;");

        var segredo = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        await using var fixture = await HostApiFixture.CriarAsync(
            caminhoBanco: _caminhoBanco,
            segredoLocal: segredo);

        using var detalheResposta = await EnviarApiAsync(
            fixture.Cliente,
            segredo,
            $"/api/v1/vendas/detalhe?vendaId={Uri.EscapeDataString("venda-importada")}&referencia={Referencia:yyyy-MM-dd}");
        Assert.AreEqual(HttpStatusCode.OK, detalheResposta.StatusCode);
        Assert.AreEqual("no-store", detalheResposta.Headers.CacheControl?.ToString());
        using var detalheDocumento = JsonDocument.Parse(await detalheResposta.Content.ReadAsStringAsync());
        var detalhe = detalheDocumento.RootElement;
        var resumo = detalhe.GetProperty("resumo");
        Assert.AreEqual("venda-importada", resumo.GetProperty("id").GetString());
        Assert.AreEqual("Importada", resumo.GetProperty("proveniencia").GetString());
        Assert.AreEqual("2027-01-15", resumo.GetProperty("dataVenda").GetString());
        Assert.AreEqual(revisaoAcimaDaPrecisaoJavaScript.ToString(), resumo.GetProperty("revisao").GetString());
        Assert.AreEqual(75_000L, resumo.GetProperty("valorTotalBaseCentavos").GetInt64());
        Assert.AreEqual("75000", resumo.GetProperty("valorTotalBaseCentavos").GetRawText());
        Assert.AreEqual(JsonValueKind.Null, resumo.GetProperty("cliente").GetProperty("cpf").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, resumo.GetProperty("cliente").GetProperty("telefone").ValueKind);

        var recebimentosDetalhe = detalhe.GetProperty("recebimentos").EnumerateArray().ToArray();
        Assert.AreEqual(4, recebimentosDetalhe.Length);
        Assert.AreEqual("recebimento-entrada-importada", recebimentosDetalhe[0].GetProperty("id").GetString());
        Assert.AreEqual("Entrada", recebimentosDetalhe[0].GetProperty("origem").GetString());
        Assert.AreEqual("Importado", recebimentosDetalhe[0].GetProperty("proveniencia").GetString());
        Assert.AreEqual(JsonValueKind.Null, recebimentosDetalhe[0].GetProperty("data").ValueKind);
        Assert.AreEqual(JsonValueKind.Null, recebimentosDetalhe[0].GetProperty("forma").ValueKind);
        Assert.AreEqual("parcela-importada-1",
            recebimentosDetalhe[0].GetProperty("alocacoes")[0].GetProperty("parcelaId").GetString());
        Assert.AreEqual("recebimento-importado-sem-data", recebimentosDetalhe[1].GetProperty("id").GetString());
        Assert.AreEqual("HistoricoImportado", recebimentosDetalhe[1].GetProperty("origem").GetString());
        Assert.AreEqual("Importado", recebimentosDetalhe[1].GetProperty("proveniencia").GetString());
        Assert.AreEqual(JsonValueKind.Null, recebimentosDetalhe[1].GetProperty("data").ValueKind);
        Assert.AreEqual(13_000L, recebimentosDetalhe[1].GetProperty("valorCentavos").GetInt64());
        Assert.AreEqual("recebimento-importado-forma-desconhecida", recebimentosDetalhe[2].GetProperty("id").GetString());
        Assert.AreEqual("Importado", recebimentosDetalhe[2].GetProperty("proveniencia").GetString());
        Assert.AreEqual("2027-03-20", recebimentosDetalhe[2].GetProperty("data").GetString());
        Assert.AreEqual(JsonValueKind.Null, recebimentosDetalhe[2].GetProperty("forma").ValueKind);
        Assert.AreEqual("recebimento-nativo-individual", recebimentosDetalhe[3].GetProperty("id").GetString());
        Assert.AreEqual("Individual", recebimentosDetalhe[3].GetProperty("origem").GetString());
        Assert.AreEqual("Nativo", recebimentosDetalhe[3].GetProperty("proveniencia").GetString());
        Assert.AreEqual(18_000L, recebimentosDetalhe[3].GetProperty("valorCentavos").GetInt64());

        using var mensalResposta = await EnviarApiAsync(
            fixture.Cliente,
            segredo,
            $"/api/v1/relatorios/mensal?ano=2027&mes=3&referencia={Referencia:yyyy-MM-dd}");
        Assert.AreEqual(HttpStatusCode.OK, mensalResposta.StatusCode);
        Assert.AreEqual("no-store", mensalResposta.Headers.CacheControl?.ToString());
        using var mensalDocumento = JsonDocument.Parse(await mensalResposta.Content.ReadAsStringAsync());
        var mensal = mensalDocumento.RootElement;
        Assert.AreEqual(revisaoAcimaDaPrecisaoJavaScript.ToString(), mensal.GetProperty("revisao").GetString());
        Assert.AreEqual("2027-04-30", mensal.GetProperty("referencia").GetString());
        Assert.AreEqual(17_000L, mensal.GetProperty("totalRecebidoCentavos").GetInt64());
        Assert.AreEqual(23_000L, mensal.GetProperty("totalRecebidoSemDataCentavos").GetInt64());
        Assert.AreEqual(1, mensal.GetProperty("recebimentos").GetArrayLength());
        var recebimentoMensal = mensal.GetProperty("recebimentos")[0];
        Assert.AreEqual("recebimento-importado-forma-desconhecida", recebimentoMensal.GetProperty("id").GetString());
        Assert.AreEqual("HistoricoImportado", recebimentoMensal.GetProperty("origem").GetString());
        Assert.AreEqual("Importado", recebimentoMensal.GetProperty("proveniencia").GetString());
        Assert.AreEqual("2027-03-20", recebimentoMensal.GetProperty("data").GetString());
        Assert.AreEqual(JsonValueKind.Null, recebimentoMensal.GetProperty("forma").ValueKind);
        Assert.AreEqual(revisaoAcimaDaPrecisaoJavaScript.ToString(),
            recebimentoMensal.GetProperty("venda").GetProperty("revisao").GetString());

        var semData = mensal.GetProperty("recebimentosSemData").EnumerateArray().ToArray();
        Assert.AreEqual(2, semData.Length);
        CollectionAssert.AreEqual(
            new[] { "recebimento-entrada-importada", "recebimento-importado-sem-data" },
            semData.Select(item => item.GetProperty("id").GetString()).ToArray());
        CollectionAssert.AreEqual(
            new[] { "Entrada", "HistoricoImportado" },
            semData.Select(item => item.GetProperty("origem").GetString()).ToArray());
        Assert.IsTrue(semData.All(item => item.GetProperty("proveniencia").GetString() == "Importado"));
        Assert.IsTrue(semData.All(item => item.GetProperty("venda").GetProperty("proveniencia").GetString() == "Importada"));
        Assert.IsTrue(semData.All(item =>
            item.GetProperty("venda").GetProperty("revisao").GetString() == revisaoAcimaDaPrecisaoJavaScript.ToString()));
        Assert.AreEqual(10_000L, semData[0].GetProperty("valorCentavos").GetInt64());
        Assert.AreEqual(13_000L, semData[1].GetProperty("valorCentavos").GetInt64());
        Assert.IsFalse(semData[0].TryGetProperty("data", out _));

        var jsonCompleto = detalheDocumento.RootElement.GetRawText() + mensalDocumento.RootElement.GetRawText();
        Assert.IsFalse(jsonCompleto.Contains("lote-sintetico", StringComparison.Ordinal));
        Assert.IsFalse(jsonCompleto.Contains("origem-sintetica-v1", StringComparison.Ordinal));
        Assert.IsFalse(jsonCompleto.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));

        using (var correcao = new HttpRequestMessage(HttpMethod.Put, "/api/v1/recebimentos")
        {
            Content = new StringContent("""
                {
                  "vendaId":"venda-importada",
                  "recebimentoId":"recebimento-importado-sem-data",
                  "valorRecebidoCentavos":14000,
                  "data":"2027-04-10",
                  "forma":"Pix",
                  "referencia":"2027-04-30",
                  "revisaoEsperada":"9007199254740993"
                }
                """, Encoding.UTF8, "application/json")
        })
        {
            correcao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", segredo);
            using var resposta = await fixture.Cliente.SendAsync(correcao);
            Assert.AreEqual(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
            Assert.AreEqual("no-store", resposta.Headers.CacheControl?.ToString());
            using var problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            Assert.AreEqual(
                "recebimento-historico-nao-editavel",
                problema.RootElement.GetProperty("codigo").GetString());
            Assert.AreEqual("recebimentoId", problema.RootElement.GetProperty("campo").GetString());
        }

        using (var detalheAposRecusa = await EnviarApiAsync(
            fixture.Cliente,
            segredo,
            $"/api/v1/vendas/detalhe?vendaId={Uri.EscapeDataString("venda-importada")}&referencia={Referencia:yyyy-MM-dd}"))
        {
            Assert.AreEqual(HttpStatusCode.OK, detalheAposRecusa.StatusCode);
            using var documentoAposRecusa = JsonDocument.Parse(await detalheAposRecusa.Content.ReadAsStringAsync());
            var detalheAposRecusaJson = documentoAposRecusa.RootElement;
            Assert.AreEqual(
                revisaoAcimaDaPrecisaoJavaScript.ToString(),
                detalheAposRecusaJson.GetProperty("resumo").GetProperty("revisao").GetString());
            var recebimentoImutavel = detalheAposRecusaJson.GetProperty("recebimentos")[1];
            Assert.AreEqual("recebimento-importado-sem-data", recebimentoImutavel.GetProperty("id").GetString());
            Assert.AreEqual(13_000L, recebimentoImutavel.GetProperty("valorCentavos").GetInt64());
            Assert.AreEqual(JsonValueKind.Null, recebimentoImutavel.GetProperty("data").ValueKind);
        }
    }

    [TestMethod]
    [DynamicData(nameof(CorrupcoesPersistidas))]
    public async Task Carregar_RecusaNulabilidadeProvenienciaOuEnumCorrompidoSemReparar(CasoCorrupcao caso)
    {
        await PrepararFixtureAsync();
        await ExecutarSqlAsync(caso.Sql, ignorarChecks: caso.IgnorarChecks);

        var resultado = await _leitor.CarregarAsync(_caminhoBanco, Referencia);

        var falha = Assert.IsInstanceOfType<ResultadoArmazenamento<SnapshotVendas>.Falha>(resultado);
        Assert.AreEqual(CodigosErroArmazenamento.DadosPersistidosInvalidos, falha.Erro.Codigo);
        Assert.IsFalse(string.IsNullOrWhiteSpace(falha.Erro.Mensagem));
    }

    private async Task PrepararFixtureAsync()
    {
        var inicializacao = await _inicializador.InicializarAsync(_caminhoBanco);
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(inicializacao);

        await ExecutarSqlAsync("""
            UPDATE EstadoArmazenamento SET Revisao = 12 WHERE Id = 1;

            INSERT INTO Identificadores (Id, Tipo) VALUES
                ('venda-importada', 0), ('venda-nativa', 0),
                ('parcela-importada-1', 1), ('parcela-importada-2', 1), ('parcela-importada-3', 1),
                ('parcela-importada-4', 1), ('parcela-importada-5', 1), ('parcela-nativa', 1),
                ('recebimento-entrada-importada', 2), ('recebimento-importado-sem-data', 2),
                ('recebimento-importado-forma-desconhecida', 2), ('recebimento-nativo-individual', 2);

            INSERT INTO Vendas (
                Id, Ordem, StatusAdministrativo, Proveniencia, ClienteNome, ClienteCpf, ClienteTelefone,
                ClienteDescricao, DataVenda, ValorTotalBaseCentavos)
            VALUES
                ('venda-importada', 0, 2, 1, 'Cliente Legado', NULL, NULL,
                 'Contrato sintético importado', '2027-01-15', 75000),
                ('venda-nativa', 1, 0, 0, 'Cliente Nativo', '12345678909', '1198765432',
                 NULL, '2027-01-15', 5000);

            INSERT INTO Parcelas (Id, VendaId, Numero, ValorBaseCentavos, Vencimento) VALUES
                ('parcela-importada-1', 'venda-importada', 1, 10000, '2027-01-15'),
                ('parcela-importada-2', 'venda-importada', 2, 12000, '2027-02-08'),
                ('parcela-importada-3', 'venda-importada', 3, 15000, '2027-03-22'),
                ('parcela-importada-4', 'venda-importada', 4, 18000, '2027-04-03'),
                ('parcela-importada-5', 'venda-importada', 5, 20000, '2027-05-19'),
                ('parcela-nativa', 'venda-nativa', 1, 5000, '2027-02-15');

            INSERT INTO Recebimentos (
                Id, VendaId, Ordem, Data, Forma, Origem, Proveniencia, ValorCentavos, AcrescimoCentavos, Observacao)
            VALUES
                ('recebimento-entrada-importada', 'venda-importada', 0, NULL, NULL, 0, 1, 10000, 0, ''),
                ('recebimento-importado-sem-data', 'venda-importada', 1, NULL, 1, 3, 1, 13000, 1000, ''),
                ('recebimento-importado-forma-desconhecida', 'venda-importada', 2, '2027-03-20', NULL, 3, 1, 17000, 2000, ''),
                ('recebimento-nativo-individual', 'venda-importada', 3, '2027-04-15', 2, 1, 0, 18000, 0, 'baixa nativa');

            INSERT INTO Alocacoes (RecebimentoId, Ordem, VendaId, ParcelaId, ValorCentavos) VALUES
                ('recebimento-entrada-importada', 0, 'venda-importada', 'parcela-importada-1', 10000),
                ('recebimento-importado-sem-data', 0, 'venda-importada', 'parcela-importada-2', 13000),
                ('recebimento-importado-forma-desconhecida', 0, 'venda-importada', 'parcela-importada-3', 17000),
                ('recebimento-nativo-individual', 0, 'venda-importada', 'parcela-importada-4', 18000);

            INSERT INTO LotesImportacao (
                LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada)
            VALUES ('lote-sintetico', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',
                    1, '2027-04-30', 'origem-sintetica-v1', 1);
            INSERT INTO TotaisLoteImportacao (
                LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
            VALUES ('lote-sintetico', 'Global', 'GLOBAL', NULL, 1, 5, 3, 75000, 17000, 23000, 3000);
            INSERT INTO MapeamentosOrigem (LoteId, IdOrigem, TipoRegistro, IdInterno) VALUES
                ('lote-sintetico', 'venda-origem', 0, 'venda-importada'),
                ('lote-sintetico', 'parcela-origem-1', 1, 'parcela-importada-1'),
                ('lote-sintetico', 'parcela-origem-2', 1, 'parcela-importada-2'),
                ('lote-sintetico', 'parcela-origem-3', 1, 'parcela-importada-3'),
                ('lote-sintetico', 'parcela-origem-4', 1, 'parcela-importada-4'),
                ('lote-sintetico', 'parcela-origem-5', 1, 'parcela-importada-5'),
                ('lote-sintetico', 'recebimento-origem-entrada', 2, 'recebimento-entrada-importada'),
                ('lote-sintetico', 'recebimento-origem-sem-data', 2, 'recebimento-importado-sem-data'),
                ('lote-sintetico', 'recebimento-origem-forma-desconhecida', 2, 'recebimento-importado-forma-desconhecida');
            """);
    }

    private static async Task<HttpResponseMessage> EnviarApiAsync(
        HttpClient cliente,
        string segredo,
        string caminho)
    {
        using var requisicao = new HttpRequestMessage(HttpMethod.Get, caminho);
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", segredo);
        return await cliente.SendAsync(requisicao);
    }

    private static void AssertResumoImportado(VendaResumoResposta resumo)
    {
        Assert.AreEqual(ProvenienciaVendaResposta.Importada, resumo.Proveniencia);
        Assert.IsNull(resumo.Cliente.Cpf);
        Assert.IsNull(resumo.Cliente.Telefone);
        Assert.AreEqual(13L, resumo.Revisao);
        Assert.AreEqual(Referencia, resumo.Referencia);
    }

    private async Task ExecutarSqlAsync(string sql, bool ignorarChecks = false)
    {
        await using var conexao = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _caminhoBanco,
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            DefaultTimeout = 5,
            Pooling = false
        }.ToString());
        await conexao.OpenAsync();
        if (ignorarChecks)
        {
            await using var pragma = conexao.CreateCommand();
            pragma.CommandText = "PRAGMA ignore_check_constraints = ON;";
            await pragma.ExecuteNonQueryAsync();
        }

        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        await comando.ExecuteNonQueryAsync();
    }

    private async Task<object?> ConsultarEscalarAsync(string sql)
    {
        await using var conexao = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _caminhoBanco,
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            DefaultTimeout = 5,
            Pooling = false
        }.ToString());
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return await comando.ExecuteScalarAsync();
    }

    private static SnapshotVendas ExigirSnapshot(ResultadoArmazenamento<SnapshotVendas> resultado)
    {
        if (resultado is ResultadoArmazenamento<SnapshotVendas>.Falha falha)
        {
            Assert.Fail($"{falha.Erro.Codigo}: {falha.Erro.Mensagem}");
        }

        return Assert.IsInstanceOfType<ResultadoArmazenamento<SnapshotVendas>.Sucesso>(resultado).Valor;
    }

    private RelatorioMensalVendas ExigirRelatorio(ConjuntoVendas conjunto, DateOnly mes)
    {
        var resultado = conjunto.GerarRelatorioMensal(Referencia, mes);
        if (resultado is ResultadoDominio<RelatorioMensalVendas>.Falha falha)
        {
            Assert.Fail($"{falha.Erro.Codigo}: {falha.Erro.Mensagem}");
        }

        return Assert.IsInstanceOfType<ResultadoDominio<RelatorioMensalVendas>.Sucesso>(resultado).Valor;
    }

    public sealed record CasoCorrupcao(string Nome, string Sql, bool IgnorarChecks = false)
    {
        public override string ToString() => Nome;
    }
}
