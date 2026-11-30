using System.Collections.ObjectModel;
using VendasEmAberto.Infraestrutura.Importacao;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class ValidadorSemanticoPlanilhaImportacaoV1Tests
{
    private static readonly DateOnly DataReferencia = new(2026, 11, 29);
    private static readonly DateOnly DataVenda = new(2026, 11, 20);
    private static readonly DateOnly VencimentoFuturo = new(2026, 12, 1);

    [TestMethod]
    public void Validar_AceitaLoteSinteticoConciliado()
    {
        var planilha = CriarPlanilhaBasica();

        var erros = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilha);

        Assert.AreEqual(0, erros.Count, Descrever(erros));
    }

    [TestMethod]
    public void Validar_RejeitaIdDeOrigemDuplicadoEntreTiposFinanceiros()
    {
        var venda = new VendaFixture("id-origem-compartilhado", "Cliente Sintético", "ControlePorFora");
        var parcela = new ParcelaFixture(
            venda.Id,
            venda.Id,
            1,
            10_000,
            VencimentoFuturo,
            "Pendente");

        var erros = ValidadorSemanticoPlanilhaImportacaoV1.Validar(
            MontarPlanilha([venda], [parcela], [], []));

        Assert.IsTrue(erros.Any(erro => erro.Codigo == "chave-origem-duplicada"), Descrever(erros));
    }

    [TestMethod]
    public void Validar_RejeitaDuplicataSemReferenciaCanonicaCompleta()
    {
        var duplicataSemReferencia = new OrigemAdicional(
            "JaEncerrados",
            2,
            "Venda",
            "venda-sintetica-001",
            null,
            null,
            "DuplicataConferida",
            "ControlePorFora",
            null,
            null);

        var erros = ValidadorSemanticoPlanilhaImportacaoV1.Validar(
            CriarPlanilhaBasica(origensAdicionais: [duplicataSemReferencia]));

        Assert.IsTrue(erros.Any(erro => erro.Codigo == "referencia-canonica-ausente"), Descrever(erros));
    }

    [TestMethod]
    public void Validar_AceitaHomônimosComMesmaDataEReinicioDeParcela()
    {
        var vendas = new[]
        {
            new VendaFixture("venda-sintetica-001", "Cliente Homônimo", "ControlePorFora"),
            new VendaFixture("venda-sintetica-002", "Cliente Homônimo", "ControlePorFora")
        };
        var parcelas = new[]
        {
            new ParcelaFixture("parcela-sintetica-001", vendas[0].Id, 1, 10_000, VencimentoFuturo, "Pendente"),
            new ParcelaFixture("parcela-sintetica-002", vendas[1].Id, 1, 8_000, VencimentoFuturo, "Pendente")
        };

        var planilha = MontarPlanilha(vendas, parcelas, [], []);

        var erros = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilha);

        Assert.AreEqual(0, erros.Count, Descrever(erros));
    }

    [TestMethod]
    public void Validar_AceitaDuplicataConferidaEReferenciasDeOrigemFisicaEmOutraAba()
    {
        var duplicata = new OrigemAdicional(
            "JaEncerrados",
            2,
            "Venda",
            "venda-sintetica-001",
            null,
            null,
            "DuplicataConferida",
            "ControlePorFora",
            2,
            null);
        var planilha = CriarPlanilhaBasica(
            origemRecebimentoFisica: "PrejuizosJaLancados",
            referenciaNoRegistroParcela: true,
            origensAdicionais: [duplicata]);

        var erros = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilha);

        Assert.AreEqual(0, erros.Count, Descrever(erros));
    }

    [TestMethod]
    public void Validar_BloqueiaInclusaoDuplicadaERegistroSemOrigemCanonica()
    {
        var inclusaoDuplicada = new OrigemAdicional(
            "ControlePorFora",
            5,
            "Venda",
            "venda-sintetica-001",
            null,
            null,
            "Incluir",
            null,
            null,
            null);
        var planilhaDuplicada = CriarPlanilhaBasica(origensAdicionais: [inclusaoDuplicada]);
        var errosDuplicados = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilhaDuplicada);

        Assert.IsTrue(errosDuplicados.Any(erro => erro.Codigo == "origem-inclusao-duplicada"), Descrever(errosDuplicados));

        var planilhaSemOrigem = CriarPlanilhaBasica(omitirOrigemRecebimento: true);
        var errosSemOrigem = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilhaSemOrigem);

        Assert.IsTrue(errosSemOrigem.Any(erro =>
            erro.Codigo == "origem-inclusao-ausente" && erro.Aba == "Recebimentos"), Descrever(errosSemOrigem));
    }

    [TestMethod]
    public void Validar_ReconciliaContagemDeOrigensETotaisPorOrigemEstadoEGlobal()
    {
        var planilhaContagemDivergente = CriarPlanilhaBasica(contagemOrigemDeclaradaDivergente: true);
        var errosContagem = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilhaContagemDivergente);
        Assert.IsTrue(errosContagem.Any(erro => erro.Codigo == "contagem-origem-divergente"), Descrever(errosContagem));

        var planilhaTotalDivergente = CriarPlanilhaBasica(totalGlobalDeclaradoDivergente: true);
        var errosTotais = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilhaTotalDivergente);
        Assert.IsTrue(errosTotais.Any(erro =>
            erro.Codigo == "total-conferencia-divergente" && erro.Coluna == "totalBaseCentavos"), Descrever(errosTotais));

        var planilhaComAcrescimo = CriarPlanilhaBasica(valorRecebido: 11_000, valorAlocado: 11_000);
        var errosAcrescimo = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilhaComAcrescimo);
        Assert.AreEqual(0, errosAcrescimo.Count, Descrever(errosAcrescimo));

        var vendaAtiva = new VendaFixture("venda-sintetica-ativo", "Cliente A", "ControlePorFora");
        var vendaPrejuizo = new VendaFixture("venda-sintetica-prejuizo", "Cliente B", "PrejuizosParaLancamento2026");
        var parcelas = new[]
        {
            new ParcelaFixture("parcela-sintetica-ativa", vendaAtiva.Id, 1, 10_000, VencimentoFuturo, "Pendente"),
            new ParcelaFixture("parcela-sintetica-prejuizo", vendaPrejuizo.Id, 1, 8_000, VencimentoFuturo, "Pendente")
        };
        var errosAgrupados = ValidadorSemanticoPlanilhaImportacaoV1.Validar(
            MontarPlanilha([vendaAtiva, vendaPrejuizo], parcelas, [], []));
        Assert.AreEqual(0, errosAgrupados.Count, Descrever(errosAgrupados));
    }

    [TestMethod]
    public void Validar_ConfereClassificacaoDeEncerradosEPrejuizo()
    {
        var encerradoQuitado = CriarPlanilhaBasica(origemAdministrativa: "JaEncerrados");
        Assert.AreEqual(0, ValidadorSemanticoPlanilhaImportacaoV1.Validar(encerradoQuitado).Count);

        var encerradoComSaldo = CriarPlanilhaBasica(origemAdministrativa: "JaEncerrados", liquidada: false);
        var errosEncerrado = ValidadorSemanticoPlanilhaImportacaoV1.Validar(encerradoComSaldo);
        Assert.IsTrue(errosEncerrado.Any(erro => erro.Codigo == "encerrado-com-saldo"), Descrever(errosEncerrado));

        var prejuizoComSaldo = CriarPlanilhaBasica(origemAdministrativa: "PrejuizosParaLancamento2026", liquidada: false);
        Assert.AreEqual(0, ValidadorSemanticoPlanilhaImportacaoV1.Validar(prejuizoComSaldo).Count);

        var prejuizoQuitado = CriarPlanilhaBasica(origemAdministrativa: "PrejuizosJaLancados");
        var errosPrejuizo = ValidadorSemanticoPlanilhaImportacaoV1.Validar(prejuizoQuitado);
        Assert.IsTrue(errosPrejuizo.Any(erro => erro.Codigo == "prejuizo-quitado"), Descrever(errosPrejuizo));
    }

    [TestMethod]
    public void Validar_ReconciliaSituacaoTextualComAlocacaoEVencimentoNaReferencia()
    {
        var pagaSemAlocacao = CriarPlanilhaBasica(liquidada: false, situacao: "Paga");
        var errosPaga = ValidadorSemanticoPlanilhaImportacaoV1.Validar(pagaSemAlocacao);
        Assert.IsTrue(errosPaga.Any(erro => erro.Codigo == "situacao-conferida-divergente"), Descrever(errosPaga));

        var vencidaPendente = CriarPlanilhaBasica(
            liquidada: false,
            vencimento: new DateOnly(2026, 11, 28),
            situacao: "Pendente");
        var errosVencida = ValidadorSemanticoPlanilhaImportacaoV1.Validar(vencidaPendente);
        Assert.IsTrue(errosVencida.Any(erro => erro.Codigo == "situacao-conferida-divergente"), Descrever(errosVencida));

        var vencidaAtrasada = CriarPlanilhaBasica(
            liquidada: false,
            vencimento: new DateOnly(2026, 11, 28),
            situacao: "Atrasada");
        var errosAtrasada = ValidadorSemanticoPlanilhaImportacaoV1.Validar(vencidaAtrasada);
        Assert.AreEqual(0, errosAtrasada.Count, Descrever(errosAtrasada));
    }

    [TestMethod]
    public void Validar_ConfereEntradaComDeclaracaoParcelaValorEDataDaVenda()
    {
        var entradaValida = CriarPlanilhaBasica(
            temEntrada: true,
            tipoRecebimento: "Entrada",
            dataRecebimento: DataVenda);
        var errosValidos = ValidadorSemanticoPlanilhaImportacaoV1.Validar(entradaValida);
        Assert.AreEqual(0, errosValidos.Count, Descrever(errosValidos));

        var entradaComDataDesconhecida = CriarPlanilhaBasica(temEntrada: true, tipoRecebimento: "Entrada");
        var errosDataDesconhecida = ValidadorSemanticoPlanilhaImportacaoV1.Validar(entradaComDataDesconhecida);
        Assert.AreEqual(0, errosDataDesconhecida.Count, Descrever(errosDataDesconhecida));

        var entradaDeclaradaSemRecebimento = CriarPlanilhaBasica(temEntrada: true, liquidada: false);
        var errosAusente = ValidadorSemanticoPlanilhaImportacaoV1.Validar(entradaDeclaradaSemRecebimento);
        Assert.IsTrue(errosAusente.Any(erro => erro.Codigo == "entrada-recebimento-invalido"), Descrever(errosAusente));

        var entradaComDataDivergente = CriarPlanilhaBasica(
            temEntrada: true,
            tipoRecebimento: "Entrada",
            dataRecebimento: DataReferencia);
        var errosData = ValidadorSemanticoPlanilhaImportacaoV1.Validar(entradaComDataDivergente);
        Assert.IsTrue(errosData.Any(erro => erro.Codigo == "data-entrada-divergente"), Descrever(errosData));

        var entradaComExcesso = CriarPlanilhaBasica(
            temEntrada: true,
            tipoRecebimento: "Entrada",
            valorRecebido: 11_000,
            valorAlocado: 11_000);
        var errosValor = ValidadorSemanticoPlanilhaImportacaoV1.Validar(entradaComExcesso);
        Assert.IsTrue(errosValor.Any(erro => erro.Codigo == "alocacao-entrada-invalida"), Descrever(errosValor));

        var entradaNaoDeclarada = CriarPlanilhaBasica(tipoRecebimento: "Entrada");
        var errosNaoDeclarada = ValidadorSemanticoPlanilhaImportacaoV1.Validar(entradaNaoDeclarada);
        Assert.IsTrue(errosNaoDeclarada.Any(erro => erro.Codigo == "entrada-nao-declarada"), Descrever(errosNaoDeclarada));

        var venda = new VendaFixture("venda-sintetica-com-entrada", "Cliente C", "ControlePorFora", TemEntrada: true);
        var parcelas = new[]
        {
            new ParcelaFixture("parcela-sintetica-1", venda.Id, 1, 10_000, VencimentoFuturo, "Pendente"),
            new ParcelaFixture("parcela-sintetica-2", venda.Id, 2, 10_000, VencimentoFuturo.AddMonths(1), "Paga")
        };
        var recebimento = new RecebimentoFixture(
            "recebimento-sintetico-entrada", venda.Id, 1, 10_000, DataVenda, null, null, "Entrada");
        var alocacaoNaParcelaErrada = new AlocacaoFixture(recebimento.Id, parcelas[1].Id, 10_000, 1);
        var planilhaParcelaErrada = MontarPlanilha([venda], parcelas, [recebimento], [alocacaoNaParcelaErrada]);
        var errosParcela = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilhaParcelaErrada);
        Assert.IsTrue(errosParcela.Any(erro => erro.Codigo == "alocacao-entrada-invalida"), Descrever(errosParcela));
    }

    [TestMethod]
    public void Validar_RecusaDataDeRecebimentoForaDoPeriodoHistorico()
    {
        var anteriorAVenda = ValidadorSemanticoPlanilhaImportacaoV1.Validar(
            CriarPlanilhaBasica(dataRecebimento: new DateOnly(2026, 11, 19)));
        Assert.IsTrue(anteriorAVenda.Any(erro => erro.Codigo == "data-recebimento-anterior-venda"), Descrever(anteriorAVenda));

        var posteriorAReferencia = ValidadorSemanticoPlanilhaImportacaoV1.Validar(
            CriarPlanilhaBasica(dataRecebimento: new DateOnly(2026, 11, 30)));
        Assert.IsTrue(posteriorAReferencia.Any(erro => erro.Codigo == "data-recebimento-posterior-referencia"), Descrever(posteriorAReferencia));
    }

    [TestMethod]
    public void Validar_BloqueiaVinculosInexistentesParciaisEDuplos()
    {
        var parcelaSemVenda = CriarPlanilhaBasica(vendaDaParcela: "venda-inexistente");
        var errosVenda = ValidadorSemanticoPlanilhaImportacaoV1.Validar(parcelaSemVenda);
        Assert.IsTrue(errosVenda.Any(erro => erro.Codigo == "venda-origem-inexistente"), Descrever(errosVenda));

        var alocacaoParcial = CriarPlanilhaBasica(valorAlocado: 9_999);
        var errosParcial = ValidadorSemanticoPlanilhaImportacaoV1.Validar(alocacaoParcial);
        Assert.IsTrue(errosParcial.Any(erro => erro.Codigo == "alocacao-parcial"), Descrever(errosParcial));

        var segundaAlocacao = new AlocacaoFixture("recebimento-sintetico-001", "parcela-sintetica-001", 1, 2);
        var venda = new VendaFixture("venda-sintetica-001", "Cliente Sintético", "ControlePorFora");
        var parcela = new ParcelaFixture("parcela-sintetica-001", venda.Id, 1, 10_000, VencimentoFuturo, "Paga");
        var recebimento = new RecebimentoFixture("recebimento-sintetico-001", venda.Id, 1, 10_000, null, null);
        var planilhaDupla = MontarPlanilha([venda], [parcela], [recebimento],
        [
            new AlocacaoFixture(recebimento.Id, parcela.Id, 10_000, 1),
            segundaAlocacao
        ]);
        var errosDupla = ValidadorSemanticoPlanilhaImportacaoV1.Validar(planilhaDupla);
        Assert.IsTrue(errosDupla.Any(erro => erro.Codigo == "parcela-liquidada-mais-de-uma-vez"), Descrever(errosDupla));
    }

    private static PlanilhaImportacaoV1 MontarPlanilha(
        IReadOnlyList<VendaFixture> vendas,
        IReadOnlyList<ParcelaFixture> parcelas,
        IReadOnlyList<RecebimentoFixture> recebimentos,
        IReadOnlyList<AlocacaoFixture> alocacoes,
        IReadOnlyList<OrigemAdicional>? origensAdicionais = null,
        bool omitirOrigemRecebimento = false,
        bool totalGlobalDeclaradoDivergente = false,
        bool contagemOrigemDeclaradaDivergente = false)
    {
        var origens = ContratoPlanilhaImportacaoV1.AbasOriginais
            .Select(aba => new OrigemFixture(aba, 1, "Outro", null, null, null, "NaoFinanceira", null, null, "Cabecalho"))
            .ToList();
        var proximasLinhas = ContratoPlanilhaImportacaoV1.AbasOriginais
            .ToDictionary(aba => aba, _ => 2L, StringComparer.Ordinal);
        var linhasCanonicas = new Dictionary<string, (string Aba, long Linha)>(StringComparer.Ordinal);
        var origemDasVendas = vendas.ToDictionary(venda => venda.Id, venda => venda.Origem, StringComparer.Ordinal);

        foreach (var venda in vendas)
        {
            var origem = new OrigemFixture(
                venda.Origem,
                ProximaLinha(proximasLinhas, venda.Origem),
                "Venda",
                venda.Id,
                null,
                null,
                "Incluir",
                null,
                null,
                null);
            origens.Add(origem);
            linhasCanonicas[Chave("Venda", venda.Id)] = (origem.Aba, origem.Linha);
        }

        foreach (var parcela in parcelas)
        {
            var abaFisica = origemDasVendas.GetValueOrDefault(parcela.VendaId) ?? "ControlePorFora";
            var origem = new OrigemFixture(
                abaFisica,
                ProximaLinha(proximasLinhas, abaFisica),
                "Parcela",
                parcela.VendaId,
                parcela.Id,
                parcela.RecebimentoRelacionadoId,
                "Incluir",
                null,
                null,
                null);
            origens.Add(origem);
            linhasCanonicas[Chave("Parcela", parcela.Id)] = (origem.Aba, origem.Linha);
        }

        foreach (var recebimento in recebimentos)
        {
            if (omitirOrigemRecebimento)
            {
                continue;
            }

            var abaFisica = recebimento.OrigemFisica ?? origemDasVendas.GetValueOrDefault(recebimento.VendaId) ?? "ControlePorFora";
            var origem = new OrigemFixture(
                abaFisica,
                ProximaLinha(proximasLinhas, abaFisica),
                "Recebimento",
                recebimento.VendaId,
                null,
                recebimento.Id,
                "Incluir",
                null,
                null,
                null);
            origens.Add(origem);
            linhasCanonicas[Chave("Recebimento", recebimento.Id)] = (origem.Aba, origem.Linha);
        }

        foreach (var adicional in origensAdicionais ?? [])
        {
            origens.Add(new OrigemFixture(
                adicional.Aba,
                adicional.Linha,
                adicional.Tipo,
                adicional.VendaId,
                adicional.ParcelaId,
                adicional.RecebimentoId,
                adicional.Decisao,
                adicional.AbaCanonica,
                adicional.LinhaCanonica,
                adicional.Justificativa));
        }

        var resumos = new List<LinhaPlanilhaImportacaoV1>();
        resumos.Add(CriarResumo("Global", "GLOBAL", null, vendas, parcelas, recebimentos, alocacoes, origens, totalGlobalDeclaradoDivergente, false));
        foreach (var aba in ContratoPlanilhaImportacaoV1.AbasOriginais)
        {
            var divergirContagem = contagemOrigemDeclaradaDivergente && aba == "ControlePorFora";
            resumos.Add(CriarResumo("Aba", aba, null, vendas, parcelas, recebimentos, alocacoes, origens, false, divergirContagem));
        }

        foreach (var status in new[] { "Ativo", "Prejuizo" })
        {
            resumos.Add(CriarResumo("Status", status, null, vendas, parcelas, recebimentos, alocacoes, origens, false, false));
        }

        var abas = new Dictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(StringComparer.Ordinal)
        {
            ["Lote"] = resumos,
            ["Vendas"] = vendas.Select((venda, indice) => CriarLinha(indice + 2,
            [
                ("vendaOrigemId", (object?)venda.Id),
                ("nome", venda.Nome),
                ("cpf", null),
                ("telefone", null),
                ("descricao", null),
                ("dataVenda", DataVenda),
                ("temEntrada", venda.TemEntrada),
                ("origemAdministrativa", venda.Origem)
            ])).ToArray(),
            ["Parcelas"] = parcelas.Select((parcela, indice) => CriarLinha(indice + 2,
            [
                ("parcelaOrigemId", (object?)parcela.Id),
                ("vendaOrigemId", parcela.VendaId),
                ("numero", parcela.Numero),
                ("valorBaseCentavos", parcela.ValorBase),
                ("vencimento", parcela.Vencimento),
                ("situacaoConferidaOrigem", parcela.Situacao)
            ])).ToArray(),
            ["Recebimentos"] = recebimentos.Select((recebimento, indice) => CriarLinha(indice + 2,
            [
                ("recebimentoOrigemId", (object?)recebimento.Id),
                ("vendaOrigemId", recebimento.VendaId),
                ("ordemRegistro", recebimento.Ordem),
                ("tipo", recebimento.Tipo),
                ("valorRecebidoCentavos", recebimento.Valor),
                ("data", recebimento.Data),
                ("forma", recebimento.Forma)
            ])).ToArray(),
            ["Alocacoes"] = alocacoes.Select((alocacao, indice) => CriarLinha(indice + 2,
            [
                ("recebimentoOrigemId", (object?)alocacao.RecebimentoId),
                ("parcelaOrigemId", alocacao.ParcelaId),
                ("valorRecebidoAlocadoCentavos", alocacao.Valor),
                ("ordem", alocacao.Ordem)
            ])).ToArray(),
            ["Origens"] = origens.Select((origem, indice) => CriarLinha(indice + 2,
            [
                ("abaOriginal", (object?)origem.Aba),
                ("linhaOriginal", origem.Linha),
                ("tipoRegistro", origem.Tipo),
                ("vendaOrigemId", origem.VendaId),
                ("parcelaOrigemId", origem.ParcelaId),
                ("recebimentoOrigemId", origem.RecebimentoId),
                ("decisao", origem.Decisao),
                ("abaCanonica", origem.AbaCanonica),
                ("linhaCanonica", origem.LinhaCanonica),
                ("justificativaCodigo", origem.Justificativa)
            ])).ToArray()
        };

        return new PlanilhaImportacaoV1(abas);
    }

    private static LinhaPlanilhaImportacaoV1 CriarResumo(
        string escopo,
        string codigo,
        long? linhasOriginais,
        IReadOnlyList<VendaFixture> vendas,
        IReadOnlyList<ParcelaFixture> parcelas,
        IReadOnlyList<RecebimentoFixture> recebimentos,
        IReadOnlyList<AlocacaoFixture> alocacoes,
        IReadOnlyList<OrigemFixture> origens,
        bool totalGlobalDeclaradoDivergente,
        bool contagemOrigemDeclaradaDivergente)
    {
        var vendasSelecionadas = escopo switch
        {
            "Global" => vendas.ToArray(),
            "Aba" => vendas.Where(venda => venda.Origem == codigo).ToArray(),
            "Status" => vendas.Where(venda => codigo == "Ativo"
                ? venda.Origem is "ControlePorFora" or "JaEncerrados"
                : venda.Origem is "PrejuizosParaLancamento2026" or "PrejuizosJaLancados").ToArray(),
            _ => []
        };
        var idsVenda = vendasSelecionadas.Select(venda => venda.Id).ToHashSet(StringComparer.Ordinal);
        var parcelasSelecionadas = parcelas.Where(parcela => idsVenda.Contains(parcela.VendaId)).ToArray();
        var idsParcela = parcelasSelecionadas.Select(parcela => parcela.Id).ToHashSet(StringComparer.Ordinal);
        var recebimentosSelecionados = recebimentos.Where(recebimento => idsVenda.Contains(recebimento.VendaId)).ToArray();
        var alocacoesSelecionadas = alocacoes.Where(alocacao => idsParcela.Contains(alocacao.ParcelaId)).ToArray();
        var acrescimos = parcelasSelecionadas.Sum(parcela => Math.Max(
            0,
            alocacoesSelecionadas.Where(alocacao => alocacao.ParcelaId == parcela.Id).Sum(alocacao => alocacao.Valor) - parcela.ValorBase));
        var linhasAba = escopo == "Aba"
            ? origens.Where(origem => origem.Aba == codigo).Select(origem => origem.Linha).Distinct().LongCount()
            : (long?)null;
        if (contagemOrigemDeclaradaDivergente)
        {
            linhasAba++;
        }

        var baseCentavos = parcelasSelecionadas.Sum(parcela => parcela.ValorBase);
        if (totalGlobalDeclaradoDivergente && escopo == "Global")
        {
            baseCentavos++;
        }

        var linha = new LinhaPlanilhaImportacaoV1(1,
            new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["versaoFormato"] = ContratoPlanilhaImportacaoV1.Versao,
                ["loteId"] = "lote-sintetico-001",
                ["dataReferencia"] = DataReferencia,
                ["identificadorVersaoOrigem"] = "fixture-sintetica-v1",
                ["escopoConferencia"] = escopo,
                ["codigoEscopo"] = codigo,
                ["linhasOriginaisConferidas"] = linhasAba,
                ["quantidadeVendas"] = (long)vendasSelecionadas.Length,
                ["quantidadeParcelas"] = (long)parcelasSelecionadas.Length,
                ["quantidadeRecebimentos"] = (long)recebimentosSelecionados.Length,
                ["totalBaseCentavos"] = baseCentavos,
                ["totalRecebidoDatadoCentavos"] = recebimentosSelecionados
                    .Where(recebimento => recebimento.Data.HasValue)
                    .Sum(recebimento => recebimento.Valor),
                ["totalRecebidoSemDataCentavos"] = recebimentosSelecionados
                    .Where(recebimento => !recebimento.Data.HasValue)
                    .Sum(recebimento => recebimento.Valor),
                ["totalAcrescimosCentavos"] = acrescimos
            });
        return linha;
    }

    private static LinhaPlanilhaImportacaoV1 CriarLinha(
        int numero,
        IEnumerable<(string Campo, object? Valor)> campos) =>
        new(numero, new ReadOnlyDictionary<string, object?>(
            campos.ToDictionary(campo => campo.Campo, campo => campo.Valor, StringComparer.Ordinal)));

    private static PlanilhaImportacaoV1 CriarPlanilhaBasica(
        string origemAdministrativa = "ControlePorFora",
        bool temEntrada = false,
        bool liquidada = true,
        DateOnly? vencimento = null,
        string? situacao = null,
        string? origemRecebimentoFisica = null,
        bool referenciaNoRegistroParcela = false,
        bool omitirOrigemRecebimento = false,
        bool totalGlobalDeclaradoDivergente = false,
        bool contagemOrigemDeclaradaDivergente = false,
        long valorRecebido = 10_000,
        long? valorAlocado = null,
        string? vendaDaParcela = null,
        string tipoRecebimento = "Historico",
        DateOnly? dataRecebimento = null,
        IReadOnlyList<OrigemAdicional>? origensAdicionais = null)
    {
        var venda = new VendaFixture("venda-sintetica-001", "Cliente Sintético", origemAdministrativa, temEntrada);
        var parcela = new ParcelaFixture(
            "parcela-sintetica-001",
            vendaDaParcela ?? venda.Id,
            1,
            10_000,
            vencimento ?? VencimentoFuturo,
            situacao ?? (liquidada ? "Paga" : "Pendente"),
            referenciaNoRegistroParcela ? "recebimento-sintetico-001" : null);
        var recebimentos = liquidada
            ? new[]
            {
                new RecebimentoFixture(
                    "recebimento-sintetico-001",
                    venda.Id,
                    1,
                    valorRecebido,
                    dataRecebimento,
                    null,
                    origemRecebimentoFisica,
                    tipoRecebimento)
            }
            : [];
        var alocacoes = liquidada
            ? new[]
            {
                new AlocacaoFixture(
                    "recebimento-sintetico-001",
                    "parcela-sintetica-001",
                    valorAlocado ?? valorRecebido,
                    1)
            }
            : [];

        return MontarPlanilha(
            [venda],
            [parcela],
            recebimentos,
            alocacoes,
            origensAdicionais,
            omitirOrigemRecebimento,
            totalGlobalDeclaradoDivergente,
            contagemOrigemDeclaradaDivergente);
    }

    private static long ProximaLinha(IDictionary<string, long> proximasLinhas, string aba)
    {
        var proxima = proximasLinhas[aba];
        proximasLinhas[aba]++;
        return proxima;
    }

    private static string Chave(string tipo, string id) => $"{tipo}\0{id}";

    private static string Descrever(IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> erros) =>
        string.Join(", ", erros.Select(erro => $"{erro.Codigo}:{erro.Aba}:{erro.Linha}:{erro.Coluna}"));

    private sealed record VendaFixture(string Id, string Nome, string Origem, bool TemEntrada = false);

    private sealed record ParcelaFixture(
        string Id,
        string VendaId,
        long Numero,
        long ValorBase,
        DateOnly Vencimento,
        string Situacao,
        string? RecebimentoRelacionadoId = null);

    private sealed record RecebimentoFixture(
        string Id,
        string VendaId,
        long Ordem,
        long Valor,
        DateOnly? Data,
        string? Forma,
        string? OrigemFisica = null,
        string Tipo = "Historico");

    private sealed record AlocacaoFixture(string RecebimentoId, string ParcelaId, long Valor, long Ordem);

    private sealed record OrigemFixture(
        string Aba,
        long Linha,
        string Tipo,
        string? VendaId,
        string? ParcelaId,
        string? RecebimentoId,
        string Decisao,
        string? AbaCanonica,
        long? LinhaCanonica,
        string? Justificativa);

    private sealed record OrigemAdicional(
        string Aba,
        long Linha,
        string Tipo,
        string? VendaId,
        string? ParcelaId,
        string? RecebimentoId,
        string Decisao,
        string? AbaCanonica,
        long? LinhaCanonica,
        string? Justificativa);
}
