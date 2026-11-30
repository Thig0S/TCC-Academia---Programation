using VendasEmAberto.Dominio.Recebimentos;
using VendasEmAberto.Dominio.Projecoes;
using VendasEmAberto.Dominio.Valores;
using VendasEmAberto.Dominio.Vendas;

namespace VendasEmAberto.UnitTests.Dominio.Vendas;

[TestClass]
public sealed class VendaReconstrucaoTests
{
    private static readonly DateOnly DataVenda = new(2027, 1, 15);
    private static readonly DateOnly Referencia = new(2027, 3, 15);
    private static readonly DateOnly ReferenciaLegada = new(2027, 11, 30);

    [TestMethod]
    public void Reconstruir_AceitaHistoricoEmLoteDeUmaParcela()
    {
        var dados = CriarDadosSemEntrada();

        var venda = ObterSucesso(Venda.Reconstruir(dados, Referencia));

        Assert.AreEqual(3, venda.Parcelas.Count);
        Assert.AreEqual(ProvenienciaVenda.Nativa, venda.Proveniencia);
        Assert.AreEqual(1, venda.Recebimentos.Count);
        Assert.AreEqual(OrigemRecebimento.HistoricoLote, venda.Recebimentos[0].Origem);
        Assert.AreEqual(ProvenienciaRecebimento.Nativo, venda.Recebimentos[0].Proveniencia);
        Assert.AreEqual(10_000, venda.Recebimentos[0].Valor.Centavos);
        Assert.AreEqual("parcela-1", venda.Recebimentos[0].Alocacoes[0].ParcelaId);
    }

    [TestMethod]
    public void ReconstruirLegado_PreservaBasesCalendarioEPosicaoPagaForaDoPrefixo()
    {
        var dados = CriarDadosLegados();

        var venda = ObterSucesso(Venda.ReconstruirLegado(dados, ReferenciaLegada));
        var projecao = ObterSucesso(venda.Projetar(ReferenciaLegada));

        Assert.AreEqual(ProvenienciaVenda.Importada, venda.Proveniencia);
        Assert.AreEqual(10_000, venda.ValorTotalBase.Centavos);
        CollectionAssert.AreEqual(new long[] { 2_000, 3_000, 5_000 },
            venda.Parcelas.Select(parcela => parcela.ValorBase.Centavos).ToArray());
        CollectionAssert.AreEqual(
            new[] { new DateOnly(2027, 2, 15), new DateOnly(2027, 5, 28), new DateOnly(2027, 10, 31) },
            venda.Parcelas.Select(parcela => parcela.Vencimento).ToArray());
        Assert.AreEqual("parcela-legada-3", venda.Recebimentos[0].Alocacoes.Single().ParcelaId);
        Assert.AreEqual(ProvenienciaRecebimento.Importado, venda.Recebimentos[0].Proveniencia);
        Assert.AreEqual(1, projecao.QuantidadePaga);
        Assert.AreEqual(5_000, projecao.TotalRecebido.Centavos);
        Assert.AreEqual(5_000, projecao.Saldo.Centavos);

        var comPagamentoNativo = ObterSucesso(venda.RegistrarPagamento(
            "recebimento-pc1-nativo",
            "parcela-legada-1",
            DinheiroValido(2_000),
            new DateOnly(2027, 11, 15),
            FormaPagamento.Pix,
            ReferenciaLegada));
        var pagamentoNativo = comPagamentoNativo.Recebimentos.Last();
        var projecaoAtualizada = ObterSucesso(comPagamentoNativo.Projetar(ReferenciaLegada));

        Assert.AreEqual(ProvenienciaVenda.Importada, comPagamentoNativo.Proveniencia);
        Assert.AreEqual(ProvenienciaRecebimento.Nativo, pagamentoNativo.Proveniencia);
        Assert.AreEqual(OrigemRecebimento.Individual, pagamentoNativo.Origem);
        Assert.AreEqual(2, projecaoAtualizada.QuantidadePaga);
        Assert.AreEqual(3_000, projecaoAtualizada.Saldo.Centavos);
        Assert.AreEqual("parcela-legada-2", comPagamentoNativo.Parcelas[1].Id);
    }

    [TestMethod]
    public void ReconstruirLegado_AceitaEntradaNaParcelaUmEContratoQuitado()
    {
        var dados = CriarDadosLegados(temEntrada: true, quitarTodas: true);

        var venda = ObterSucesso(Venda.ReconstruirLegado(dados, ReferenciaLegada));
        var projecao = ObterSucesso(venda.Projetar(ReferenciaLegada));

        Assert.AreEqual(ProvenienciaVenda.Importada, venda.Proveniencia);
        Assert.AreEqual(2, venda.Recebimentos.Count);
        Assert.AreEqual(OrigemRecebimento.Entrada, venda.Recebimentos[0].Origem);
        Assert.AreEqual(ProvenienciaRecebimento.Importado, venda.Recebimentos[0].Proveniencia);
        Assert.AreEqual("parcela-legada-1", venda.Recebimentos[0].Alocacoes.Single().ParcelaId);
        Assert.AreEqual(DataVenda, venda.Parcelas[0].Vencimento);
        Assert.AreEqual(SituacaoVendaProjetada.Quitada, projecao.Situacao);
        Assert.AreEqual(10_000, projecao.TotalRecebido.Centavos);
        Assert.AreEqual(0, projecao.Saldo.Centavos);
        Assert.AreEqual(3, projecao.QuantidadePaga);
    }

    [TestMethod]
    public void ReconstruirLegado_AceitaEntradaSemDataOuFormaEHistoricoComAcrescimoSemMetadados()
    {
        var dadosQuitados = CriarDadosLegados(temEntrada: true, quitarTodas: true);
        var recebimentosQuitados = dadosQuitados.Recebimentos.ToArray();
        recebimentosQuitados[0] = recebimentosQuitados[0] with { Data = null, Forma = null };
        var vendaQuitada = ObterSucesso(Venda.ReconstruirLegado(
            dadosQuitados with { Recebimentos = recebimentosQuitados }, ReferenciaLegada));
        var projecaoQuitada = ObterSucesso(vendaQuitada.Projetar(ReferenciaLegada));

        Assert.IsNull(vendaQuitada.Recebimentos[0].Data);
        Assert.IsNull(vendaQuitada.Recebimentos[0].Forma);
        Assert.IsNull(projecaoQuitada.Parcelas.Single(parcela => parcela.Numero == 1).DataPagamento);
        Assert.IsNull(projecaoQuitada.Parcelas.Single(parcela => parcela.Numero == 1).FormaPagamento);
        Assert.AreEqual(SituacaoVendaProjetada.Quitada, projecaoQuitada.Situacao);

        var parcelas = new[]
        {
            new DadosReconstrucaoParcela(
                "parcela-com-acrescimo-1", 1, DinheiroValido(10_000), new DateOnly(2027, 2, 15)),
            new DadosReconstrucaoParcela(
                "parcela-com-acrescimo-2", 2, DinheiroValido(5_000), new DateOnly(2027, 3, 15))
        };
        var recebimento = new DadosReconstrucaoRecebimento(
            "recebimento-sem-metadados",
            null,
            null,
            DinheiroValido(11_000),
            OrigemRecebimento.HistoricoImportado,
            DinheiroValido(1_000),
            null,
            [new("parcela-com-acrescimo-1", DinheiroValido(11_000))]);
        var dados = new DadosReconstrucaoVenda(
            "venda-com-acrescimo",
            StatusAdministrativoVenda.Ativo,
            ObterSucesso(DadosClienteVenda.CriarImportado("Cliente legado", null, null, null)),
            DataVenda,
            DinheiroValido(15_000),
            parcelas,
            [recebimento]);

        var venda = ObterSucesso(Venda.ReconstruirLegado(dados, ReferenciaLegada));
        var projecao = ObterSucesso(venda.Projetar(ReferenciaLegada));
        var parcelaPaga = projecao.Parcelas.Single(parcela => parcela.Numero == 1);

        Assert.AreEqual(1_000, venda.Recebimentos.Single().Acrescimo.Centavos);
        Assert.AreEqual(1_000, parcelaPaga.Acrescimo.Centavos);
        Assert.AreEqual(11_000, projecao.TotalRecebido.Centavos);
        Assert.AreEqual(5_000, projecao.Saldo.Centavos);
        Assert.AreEqual(1, projecao.QuantidadePaga);
        Assert.IsNull(parcelaPaga.DataPagamento);
        Assert.IsNull(parcelaPaga.FormaPagamento);
    }

    [TestMethod]
    public void ReconstruirLegado_RejeitaValorRecebidoDesconhecidoEAcrescimoNaoReconciliado()
    {
        var parcelas = new[]
        {
            new DadosReconstrucaoParcela(
                "parcela-valor-obrigatorio", 1, DinheiroValido(10_000), new DateOnly(2027, 2, 15)),
            new DadosReconstrucaoParcela(
                "parcela-valor-pendente", 2, DinheiroValido(5_000), new DateOnly(2027, 3, 15))
        };
        var recebimento = new DadosReconstrucaoRecebimento(
            "recebimento-valor-obrigatorio",
            null,
            null,
            DinheiroValido(11_000),
            OrigemRecebimento.HistoricoImportado,
            DinheiroValido(1_000),
            null,
            [new("parcela-valor-obrigatorio", DinheiroValido(11_000))]);
        var dados = new DadosReconstrucaoVenda(
            "venda-valor-obrigatorio",
            StatusAdministrativoVenda.Ativo,
            ObterSucesso(DadosClienteVenda.CriarImportado("Cliente legado", null, null, null)),
            DataVenda,
            DinheiroValido(15_000),
            parcelas,
            [recebimento]);

        var valorDesconhecido = ObterFalha(Venda.ReconstruirLegado(
            dados with { Recebimentos = [recebimento with { Valor = default }] }, ReferenciaLegada));
        var acrescimoDivergente = ObterFalha(Venda.ReconstruirLegado(
            dados with { Recebimentos = [recebimento with { Acrescimo = default }] }, ReferenciaLegada));

        Assert.AreEqual("dados-recebimento-invalidos", valorDesconhecido.Erro.Codigo);
        Assert.AreEqual("historico-invalido", acrescimoDivergente.Erro.Codigo);
    }

    [TestMethod]
    public void ReconstruirLegado_RejeitaBaseTotalIdsSequenciaEPrejuizoQuitado()
    {
        var dados = CriarDadosLegados();
        var totalDivergente = ObterFalha(Venda.ReconstruirLegado(
            dados with { ValorTotalBase = DinheiroValido(9_999) }, ReferenciaLegada));
        var idsDuplicados = dados.Parcelas.ToArray();
        idsDuplicados[1] = idsDuplicados[1] with { Id = idsDuplicados[0].Id };
        var falhaId = ObterFalha(Venda.ReconstruirLegado(
            dados with { Parcelas = idsDuplicados }, ReferenciaLegada));
        var sequenciaInvalida = dados.Parcelas.ToArray();
        sequenciaInvalida[1] = sequenciaInvalida[1] with { Numero = 4 };
        var falhaSequencia = ObterFalha(Venda.ReconstruirLegado(
            dados with { Parcelas = sequenciaInvalida }, ReferenciaLegada));
        var prejuizoQuitado = ObterFalha(Venda.ReconstruirLegado(
            CriarDadosLegados(temEntrada: true, quitarTodas: true) with
            {
                StatusAdministrativo = StatusAdministrativoVenda.Prejuizo
            },
            ReferenciaLegada));

        Assert.AreEqual("historico-invalido", totalDivergente.Erro.Codigo);
        Assert.AreEqual("identificador-duplicado", falhaId.Erro.Codigo);
        Assert.AreEqual("historico-invalido", falhaSequencia.Erro.Codigo);
        Assert.AreEqual("historico-invalido", prejuizoQuitado.Erro.Codigo);
    }

    [TestMethod]
    public void ReconstruirLegado_ExigeIdsUnicosEntreVendaParcelasERecebimentos()
    {
        var dados = CriarDadosLegados();
        var parcelaComIdDaVenda = dados.Parcelas.ToArray();
        parcelaComIdDaVenda[0] = parcelaComIdDaVenda[0] with { Id = dados.Id };
        var recebimentoComIdDeParcela = dados.Recebimentos.ToArray();
        recebimentoComIdDeParcela[0] = recebimentoComIdDeParcela[0] with { Id = dados.Parcelas[0].Id };

        var falhaVendaParcela = ObterFalha(Venda.ReconstruirLegado(
            dados with { Parcelas = parcelaComIdDaVenda }, ReferenciaLegada));
        var falhaParcelaRecebimento = ObterFalha(Venda.ReconstruirLegado(
            dados with { Recebimentos = recebimentoComIdDeParcela }, ReferenciaLegada));

        Assert.AreEqual("identificador-duplicado", falhaVendaParcela.Erro.Codigo);
        Assert.AreEqual("identificador-duplicado", falhaParcelaRecebimento.Erro.Codigo);
    }

    [TestMethod]
    public void ReconstruirLegado_RejeitaAlocacaoParcialDuplicadaEEntradaForaDaParcelaUm()
    {
        var dados = CriarDadosLegados();
        var historicoParcial = dados.Recebimentos.ToArray();
        historicoParcial[0] = historicoParcial[0] with
        {
            Valor = DinheiroValido(4_999),
            Alocacoes = [new("parcela-legada-3", DinheiroValido(4_999))]
        };
        var falhaParcial = ObterFalha(Venda.ReconstruirLegado(
            dados with { Recebimentos = historicoParcial }, ReferenciaLegada));

        var recebimentoDuplicado = new DadosReconstrucaoRecebimento(
            "recebimento-legado-duplicado",
            new DateOnly(2027, 11, 1),
            FormaPagamento.Dinheiro,
            DinheiroValido(5_000),
            OrigemRecebimento.HistoricoImportado,
            default,
            null,
            [new("parcela-legada-3", DinheiroValido(5_000))]);
        var falhaDuplicidade = ObterFalha(Venda.ReconstruirLegado(
            dados with { Recebimentos = [.. dados.Recebimentos, recebimentoDuplicado] }, ReferenciaLegada));

        var entradaForaDaParcelaUm = CriarDadosLegados(temEntrada: true);
        var recebimentos = entradaForaDaParcelaUm.Recebimentos.ToArray();
        recebimentos[0] = recebimentos[0] with
        {
            Valor = DinheiroValido(3_000),
            Alocacoes = [new("parcela-legada-2", DinheiroValido(3_000))]
        };
        var falhaEntrada = ObterFalha(Venda.ReconstruirLegado(
            entradaForaDaParcelaUm with { Recebimentos = recebimentos }, ReferenciaLegada));

        Assert.AreEqual("historico-invalido", falhaParcial.Erro.Codigo);
        Assert.AreEqual("historico-invalido", falhaDuplicidade.Erro.Codigo);
        Assert.AreEqual("historico-invalido", falhaEntrada.Erro.Codigo);
    }

    [TestMethod]
    public void Reconstruir_NativaRejeitaContatoAusenteMesmoQuandoValidadoComoImportado()
    {
        var clienteLegado = ObterSucesso(
            DadosClienteVenda.CriarImportado("Cliente legado", null, "11987654321", null));
        var dados = CriarDadosSemEntrada() with { Cliente = clienteLegado };

        var falha = ObterFalha(Venda.Reconstruir(dados, Referencia));

        Assert.AreEqual("historico-invalido", falha.Erro.Codigo);
        Assert.AreEqual("cliente.cpf", falha.Erro.Campo);
    }

    [TestMethod]
    public void Reconstruir_NativaContinuaExigindoDataEFormaNosRecebimentos()
    {
        var dados = CriarDadosSemEntrada();
        var dataAusente = dados.Recebimentos.ToArray();
        dataAusente[0] = dataAusente[0] with { Data = null };
        var formaAusente = dados.Recebimentos.ToArray();
        formaAusente[0] = formaAusente[0] with { Forma = null };

        var falhaData = ObterFalha(Venda.Reconstruir(
            dados with { Recebimentos = dataAusente }, Referencia));
        var falhaForma = ObterFalha(Venda.Reconstruir(
            dados with { Recebimentos = formaAusente }, Referencia));

        Assert.AreEqual("dados-recebimento-invalidos", falhaData.Erro.Codigo);
        Assert.AreEqual("dados-recebimento-invalidos", falhaForma.Erro.Codigo);
    }

    [TestMethod]
    public void Reconstruir_AceitaEntradaELoteHistoricoDeDuasParcelas()
    {
        var venda = ObterSucesso(Venda.Reconstruir(CriarDadosComEntradaELote(), Referencia));

        Assert.AreEqual(10, venda.Parcelas.Count);
        Assert.AreEqual(2, venda.Recebimentos.Count);
        Assert.AreEqual(OrigemRecebimento.Entrada, venda.Recebimentos[0].Origem);
        Assert.AreEqual(OrigemRecebimento.HistoricoLote, venda.Recebimentos[1].Origem);
        Assert.AreEqual(20_000, venda.Recebimentos[0].Valor.Centavos);
        Assert.AreEqual(40_000, venda.Recebimentos[1].Valor.Centavos);
        Assert.AreEqual(3, venda.Recebimentos.Sum(recebimento => recebimento.Alocacoes.Count));
        Assert.AreEqual(60_000, venda.Recebimentos.Sum(recebimento => recebimento.Valor.Centavos));
        Assert.AreEqual(200_000, venda.Parcelas.Sum(parcela => parcela.ValorBase.Centavos));
        Assert.AreEqual(140_000, venda.ValorTotalBase.Centavos - venda.Recebimentos.Sum(recebimento => recebimento.Valor.Centavos));
        Assert.AreEqual("parcela-4", venda.Parcelas[3].Id);
        Assert.AreEqual(new DateOnly(2027, 4, 15), venda.Parcelas[3].Vencimento);
    }

    [TestMethod]
    public void Reconstruir_RejeitaSaltoEAlocacaoSemVinculo()
    {
        var dados = CriarDadosComEntradaELote();
        var recebimentosSalto = dados.Recebimentos.ToArray();
        recebimentosSalto[1] = recebimentosSalto[1] with
        {
            Alocacoes = [new("parcela-3", DinheiroValido(20_000))],
            Valor = DinheiroValido(20_000)
        };
        var salto = ObterFalha(Venda.Reconstruir(dados with { Recebimentos = recebimentosSalto }, Referencia));

        var recebimentosSemVinculo = dados.Recebimentos.ToArray();
        recebimentosSemVinculo[1] = recebimentosSemVinculo[1] with
        {
            Alocacoes = [new("parcela-de-outra-venda", DinheiroValido(20_000))],
            Valor = DinheiroValido(20_000)
        };
        var semVinculo = ObterFalha(Venda.Reconstruir(
            dados with { Recebimentos = recebimentosSemVinculo },
            Referencia));

        Assert.AreEqual("historico-invalido", salto.Erro.Codigo);
        Assert.AreEqual("historico-invalido", semVinculo.Erro.Codigo);
    }

    [TestMethod]
    public void Reconstruir_RejeitaPagamentoDuplicadoEValorNaoReconciliado()
    {
        var dados = CriarDadosComEntradaELote();
        var recebimentoDuplicado = new DadosReconstrucaoRecebimento(
            "recebimento-duplicado",
            new DateOnly(2027, 3, 1),
            FormaPagamento.Pix,
            DinheiroValido(20_000),
            OrigemRecebimento.HistoricoLote,
            default,
            null,
            [new("parcela-2", DinheiroValido(20_000))]);
        var duplicado = ObterFalha(Venda.Reconstruir(
            dados with { Recebimentos = [.. dados.Recebimentos, recebimentoDuplicado] },
            Referencia));

        var loteInconsistente = dados.Recebimentos.ToArray();
        loteInconsistente[1] = loteInconsistente[1] with { Valor = DinheiroValido(30_000) };
        var somaInconsistente = ObterFalha(Venda.Reconstruir(
            dados with { Recebimentos = loteInconsistente },
            Referencia));

        Assert.AreEqual("historico-invalido", duplicado.Erro.Codigo);
        Assert.AreEqual("historico-invalido", somaInconsistente.Erro.Codigo);
        Assert.IsNull(typeof(ResultadoDominio<Venda>.Falha).GetProperty("Valor"));
    }

    [TestMethod]
    public void Reconstruir_RejeitaAlocacaoIndividualDiferenteDoValorEfetivo()
    {
        var individualInconsistente = new DadosReconstrucaoRecebimento(
            "individual-inconsistente",
            new DateOnly(2027, 2, 1),
            FormaPagamento.Pix,
            DinheiroValido(11_000),
            OrigemRecebimento.Individual,
            DinheiroValido(1_000),
            "nota",
            [new("parcela-1", DinheiroValido(10_000))]);
        var falha = ObterFalha(Venda.Reconstruir(
            CriarDadosSemEntrada() with { Recebimentos = [individualInconsistente] },
            Referencia));

        Assert.AreEqual("historico-invalido", falha.Erro.Codigo);
        Assert.AreEqual("recebimentos", falha.Erro.Campo);
    }

    [TestMethod]
    public void Reconstruir_RejeitaAlocacaoDeEntradaDeUmCentavo()
    {
        VerificarAlocacaoEntradaInvalida(1);
    }

    [TestMethod]
    public void Reconstruir_RejeitaAlocacaoDeEntradaAbaixoDoValorRecebido()
    {
        VerificarAlocacaoEntradaInvalida(9_999);
    }

    [TestMethod]
    public void Reconstruir_RejeitaAlocacaoDeEntradaAcimaDoValorRecebido()
    {
        VerificarAlocacaoEntradaInvalida(10_001);
    }

    private static void VerificarAlocacaoEntradaInvalida(long centavosAlocados)
    {
        var dadosOriginais = CriarDadosComEntradaDeDuasParcelas(centavosAlocados);
        var recebimentosOriginais = dadosOriginais.Recebimentos.ToArray();
        var alocacoesOriginais = dadosOriginais.Recebimentos[0].Alocacoes.ToArray();

        var resultado = Venda.Reconstruir(dadosOriginais, Referencia);

        var falha = Assert.IsInstanceOfType<ResultadoDominio<Venda>.Falha>(resultado).Erro;
        Assert.AreEqual(CategoriaErroDominio.Validacao, falha.Categoria);
        Assert.AreEqual("historico-invalido", falha.Codigo);
        Assert.AreEqual("recebimentos.alocacoes", falha.Campo);
        Assert.AreEqual("O recebimento da entrada não corresponde à primeira parcela.", falha.Mensagem);
        Assert.IsNull(typeof(ResultadoDominio<Venda>.Falha).GetProperty("Valor"));
        Assert.AreEqual(10_000, dadosOriginais.Recebimentos[0].Valor.Centavos);
        Assert.AreEqual(centavosAlocados, dadosOriginais.Recebimentos[0].Alocacoes[0].Valor.Centavos);
        CollectionAssert.AreEqual(recebimentosOriginais, dadosOriginais.Recebimentos.ToArray());
        CollectionAssert.AreEqual(alocacoesOriginais, dadosOriginais.Recebimentos[0].Alocacoes.ToArray());
    }

    [TestMethod]
    public void Reconstruir_AceitaEntradaExataEConciliaProjecaoConjuntoEPeriodo()
    {
        var dadosInvalidos = CriarDadosComEntradaDeDuasParcelas(9_999);
        var recebimentosInvalidosOriginais = dadosInvalidos.Recebimentos.ToArray();
        var alocacoesInvalidasOriginais = dadosInvalidos.Recebimentos[0].Alocacoes.ToArray();
        var dadosOriginais = CriarDadosComEntradaDeDuasParcelas(10_000);
        var recebimentosOriginais = dadosOriginais.Recebimentos.ToArray();
        var alocacoesOriginais = dadosOriginais.Recebimentos[0].Alocacoes.ToArray();
        Assert.AreEqual(dadosInvalidos.Id, dadosOriginais.Id);
        CollectionAssert.AreEqual(
            dadosInvalidos.Parcelas.Select(parcela => parcela.Id).ToArray(),
            dadosOriginais.Parcelas.Select(parcela => parcela.Id).ToArray());
        CollectionAssert.AreEqual(
            dadosInvalidos.Recebimentos.Select(recebimento => recebimento.Id).ToArray(),
            dadosOriginais.Recebimentos.Select(recebimento => recebimento.Id).ToArray());
        var vendaExistente = ObterSucesso(Venda.Reconstruir(CriarDadosSemEntrada(), Referencia));
        var conjuntoAnterior = ObterSucesso(ConjuntoVendas.Criar([vendaExistente]));

        var resultadoInvalido = Venda.Reconstruir(dadosInvalidos, Referencia);
        var falha = Assert.IsInstanceOfType<ResultadoDominio<Venda>.Falha>(resultadoInvalido).Erro;

        Assert.AreEqual(CategoriaErroDominio.Validacao, falha.Categoria);
        Assert.AreEqual("historico-invalido", falha.Codigo);
        Assert.AreEqual("recebimentos.alocacoes", falha.Campo);
        Assert.IsNull(typeof(ResultadoDominio<Venda>.Falha).GetProperty("Valor"));
        Assert.AreEqual(10_000, dadosInvalidos.Recebimentos[0].Valor.Centavos);
        Assert.AreEqual(9_999, dadosInvalidos.Recebimentos[0].Alocacoes[0].Valor.Centavos);
        CollectionAssert.AreEqual(recebimentosInvalidosOriginais, dadosInvalidos.Recebimentos.ToArray());
        CollectionAssert.AreEqual(alocacoesInvalidasOriginais, dadosInvalidos.Recebimentos[0].Alocacoes.ToArray());
        Assert.AreEqual(1, conjuntoAnterior.Vendas.Count);
        Assert.AreSame(vendaExistente, conjuntoAnterior.Vendas[0]);

        var venda = ObterSucesso(Venda.Reconstruir(dadosOriginais, Referencia));
        var projecao = ObterSucesso(venda.Projetar(Referencia));
        var conjuntoAceito = ObterSucesso(conjuntoAnterior.AceitarCandidato(
            conjuntoAnterior.Vendas.Append(venda)));
        var periodo = ObterSucesso(conjuntoAceito.ConsultarPeriodo(
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 1, 31)));

        Assert.AreEqual("venda-entrada-duas-parcelas", venda.Id);
        Assert.AreEqual(OrigemRecebimento.Entrada, venda.Recebimentos[0].Origem);
        Assert.AreEqual("recebimento-entrada-duas-parcelas", venda.Recebimentos[0].Id);
        Assert.AreEqual("parcela-entrada-duas-parcelas", venda.Recebimentos[0].Alocacoes[0].ParcelaId);
        Assert.AreEqual(10_000, venda.Recebimentos[0].Valor.Centavos);
        Assert.AreEqual(10_000, venda.Recebimentos[0].Alocacoes[0].Valor.Centavos);
        Assert.AreEqual(20_000, projecao.ValorTotalBase.Centavos);
        Assert.AreEqual(20_000, projecao.ValorTotalEfetivo.Centavos);
        Assert.AreEqual(10_000, projecao.TotalRecebido.Centavos);
        Assert.AreEqual(10_000, projecao.Saldo.Centavos);
        Assert.AreEqual(1, projecao.QuantidadePaga);
        Assert.AreEqual(2, projecao.QuantidadeParcelas);
        Assert.AreEqual(1, conjuntoAnterior.Vendas.Count);
        Assert.AreSame(vendaExistente, conjuntoAnterior.Vendas[0]);
        Assert.AreEqual(2, conjuntoAceito.Vendas.Count);
        Assert.AreEqual(10_000, periodo.Recebidos.Centavos);
        Assert.AreEqual(2, periodo.Vendas.Count);
        CollectionAssert.AreEqual(
            new[] { vendaExistente.Id, venda.Id },
            periodo.Vendas.Select(item => item.Id).ToArray());
        Assert.AreEqual(9_999, dadosInvalidos.Recebimentos[0].Alocacoes[0].Valor.Centavos);
        CollectionAssert.AreEqual(recebimentosInvalidosOriginais, dadosInvalidos.Recebimentos.ToArray());
        CollectionAssert.AreEqual(alocacoesInvalidasOriginais, dadosInvalidos.Recebimentos[0].Alocacoes.ToArray());
        CollectionAssert.AreEqual(recebimentosOriginais, dadosOriginais.Recebimentos.ToArray());
        CollectionAssert.AreEqual(alocacoesOriginais, dadosOriginais.Recebimentos[0].Alocacoes.ToArray());
    }

    [TestMethod]
    public void Reconstruir_RejeitaDataFormaEIdentificadoresInvalidos()
    {
        var dados = CriarDadosComEntradaELote();
        var dataInvalida = dados.Recebimentos.ToArray();
        dataInvalida[1] = dataInvalida[1] with { Data = new DateOnly(2027, 1, 14) };
        var falhaData = ObterFalha(Venda.Reconstruir(dados with { Recebimentos = dataInvalida }, Referencia));

        var formaInvalida = dados.Recebimentos.ToArray();
        formaInvalida[1] = formaInvalida[1] with { Forma = (FormaPagamento)999 };
        var falhaForma = ObterFalha(Venda.Reconstruir(dados with { Recebimentos = formaInvalida }, Referencia));

        var idsInvalidos = dados.Parcelas.ToArray();
        idsInvalidos[0] = idsInvalidos[0] with { Id = "" };
        var falhaIdVazio = ObterFalha(Venda.Reconstruir(dados with { Parcelas = idsInvalidos }, Referencia));

        var idsDuplicados = dados.Parcelas.ToArray();
        idsDuplicados[0] = idsDuplicados[0] with { Id = "venda-sintetica" };
        var falhaIdDuplicado = ObterFalha(Venda.Reconstruir(dados with { Parcelas = idsDuplicados }, Referencia));

        Assert.AreEqual("dados-recebimento-invalidos", falhaData.Erro.Codigo);
        Assert.AreEqual("dados-recebimento-invalidos", falhaForma.Erro.Codigo);
        Assert.AreEqual("identificador-invalido", falhaIdVazio.Erro.Codigo);
        Assert.AreEqual("identificador-duplicado", falhaIdDuplicado.Erro.Codigo);
        Assert.AreEqual(CategoriaErroDominio.Conflito, falhaIdDuplicado.Erro.Categoria);
    }

    [TestMethod]
    public void Reconstruir_CopiaEntradasEProtegeAlocacoesDeSaida()
    {
        var parcelas = CriarDadosSemEntrada().Parcelas.ToArray();
        var alocacoes = new[] { new DadosReconstrucaoAlocacao("parcela-1", DinheiroValido(10_000)) };
        var recebimento = new DadosReconstrucaoRecebimento(
            "lote-sintetico",
            new DateOnly(2027, 2, 1),
            FormaPagamento.Dinheiro,
            DinheiroValido(10_000),
            OrigemRecebimento.HistoricoLote,
            default,
            null,
            alocacoes);
        var recebimentos = new[] { recebimento };
        var dados = CriarDadosSemEntrada() with { Parcelas = parcelas, Recebimentos = recebimentos };
        var venda = ObterSucesso(Venda.Reconstruir(dados, Referencia));

        parcelas[0] = parcelas[0] with { Id = "parcela-alterada" };
        alocacoes[0] = new("parcela-alterada", DinheiroValido(1));
        recebimentos[0] = recebimentos[0] with { Id = "recebimento-alterado" };

        Assert.AreEqual("parcela-1", venda.Parcelas[0].Id);
        Assert.AreEqual("lote-sintetico", venda.Recebimentos[0].Id);
        Assert.AreEqual("parcela-1", venda.Recebimentos[0].Alocacoes[0].ParcelaId);
        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IList<AlocacaoPagamento>)venda.Recebimentos[0].Alocacoes)[0] = venda.Recebimentos[0].Alocacoes[0]);
    }

    private static DadosReconstrucaoVenda CriarDadosSemEntrada()
    {
        var parcelas = Enumerable.Range(1, 3)
            .Select(numero => new DadosReconstrucaoParcela(
                $"parcela-{numero}",
                numero,
                DinheiroValido(10_000),
                new DateOnly(2027, numero + 1, 15)))
            .ToArray();
        var recebimento = new DadosReconstrucaoRecebimento(
            "lote-uma-parcela",
            new DateOnly(2027, 2, 20),
            FormaPagamento.Dinheiro,
            DinheiroValido(10_000),
            OrigemRecebimento.HistoricoLote,
            default,
            null,
            [new("parcela-1", DinheiroValido(10_000))]);

        return new DadosReconstrucaoVenda(
            "venda-sintetica",
            StatusAdministrativoVenda.Ativo,
            ClienteValido(),
            DataVenda,
            DinheiroValido(30_000),
            parcelas,
            [recebimento]);
    }

    private static DadosReconstrucaoVenda CriarDadosLegados(
        bool temEntrada = false,
        bool quitarTodas = false)
    {
        var parcelas = new[]
        {
            new DadosReconstrucaoParcela(
                "parcela-legada-1", 1, DinheiroValido(2_000), temEntrada ? DataVenda : new DateOnly(2027, 2, 15)),
            new DadosReconstrucaoParcela("parcela-legada-2", 2, DinheiroValido(3_000), new DateOnly(2027, 5, 28)),
            new DadosReconstrucaoParcela("parcela-legada-3", 3, DinheiroValido(5_000), new DateOnly(2027, 10, 31))
        };
        var recebimentos = new List<DadosReconstrucaoRecebimento>();
        if (temEntrada)
        {
            recebimentos.Add(new DadosReconstrucaoRecebimento(
                "recebimento-legado-entrada",
                DataVenda,
                FormaPagamento.Dinheiro,
                DinheiroValido(2_000),
                OrigemRecebimento.Entrada,
                default,
                null,
                [new("parcela-legada-1", DinheiroValido(2_000))]));
        }

        DadosReconstrucaoParcela[] parcelasLiquidadas = quitarTodas
            ? parcelas.Skip(temEntrada ? 1 : 0).ToArray()
            : [parcelas[2]];
        if (parcelasLiquidadas.Length > 0)
        {
            recebimentos.Add(new DadosReconstrucaoRecebimento(
                "recebimento-legado-historico",
                new DateOnly(2027, 11, 1),
                FormaPagamento.Pix,
                DinheiroValido(parcelasLiquidadas.Sum(parcela => parcela.ValorBase.Centavos)),
                OrigemRecebimento.HistoricoImportado,
                default,
                null,
                parcelasLiquidadas.Select(parcela => new DadosReconstrucaoAlocacao(parcela.Id, parcela.ValorBase)).ToArray()));
        }

        return new DadosReconstrucaoVenda(
            "venda-legada-sintetica",
            StatusAdministrativoVenda.Ativo,
            ObterSucesso(DadosClienteVenda.CriarImportado("Cliente legado", null, null, null)),
            DataVenda,
            DinheiroValido(10_000),
            parcelas,
            recebimentos);
    }

    private static DadosReconstrucaoVenda CriarDadosComEntradaELote()
    {
        var parcelas = Enumerable.Range(1, 10)
            .Select(numero => new DadosReconstrucaoParcela(
                $"parcela-{numero}",
                numero,
                DinheiroValido(20_000),
                numero == 1 ? DataVenda : new DateOnly(2027, numero, 15)))
            .ToArray();
        var entrada = new DadosReconstrucaoRecebimento(
            "recebimento-entrada",
            DataVenda,
            FormaPagamento.Dinheiro,
            DinheiroValido(20_000),
            OrigemRecebimento.Entrada,
            default,
            null,
            [new("parcela-1", DinheiroValido(20_000))]);
        var lote = new DadosReconstrucaoRecebimento(
            "recebimento-lote",
            new DateOnly(2027, 2, 20),
            FormaPagamento.Pix,
            DinheiroValido(40_000),
            OrigemRecebimento.HistoricoLote,
            default,
            null,
            [
                new("parcela-2", DinheiroValido(20_000)),
                new("parcela-3", DinheiroValido(20_000))
            ]);

        return new DadosReconstrucaoVenda(
            "venda-sintetica",
            StatusAdministrativoVenda.Ativo,
            ClienteValido(),
            DataVenda,
            DinheiroValido(200_000),
            parcelas,
            [entrada, lote]);
    }

    private static DadosReconstrucaoVenda CriarDadosComEntradaDeDuasParcelas(long centavosAlocados)
    {
        var entrada = new DadosReconstrucaoRecebimento(
            "recebimento-entrada-duas-parcelas",
            DataVenda,
            FormaPagamento.Dinheiro,
            DinheiroValido(10_000),
            OrigemRecebimento.Entrada,
            default,
            null,
            [new("parcela-entrada-duas-parcelas", DinheiroValido(centavosAlocados))]);
        var parcelas = new[]
        {
            new DadosReconstrucaoParcela(
                "parcela-entrada-duas-parcelas",
                1,
                DinheiroValido(10_000),
                DataVenda),
            new DadosReconstrucaoParcela(
                "parcela-futura-duas-parcelas",
                2,
                DinheiroValido(10_000),
                new DateOnly(2027, 2, 15))
        };

        return new DadosReconstrucaoVenda(
            "venda-entrada-duas-parcelas",
            StatusAdministrativoVenda.Ativo,
            ClienteValido(),
            DataVenda,
            DinheiroValido(20_000),
            parcelas,
            [entrada]);
    }

    private static DadosClienteVenda ClienteValido() =>
        Assert.IsInstanceOfType<ResultadoDominio<DadosClienteVenda>.Sucesso>(
            DadosClienteVenda.Criar("Cliente Sintético", "12345678909", "1198765432", null)).Valor;

    private static Dinheiro DinheiroValido(long centavos) =>
        Assert.IsInstanceOfType<ResultadoDominio<Dinheiro>.Sucesso>(Dinheiro.Criar(centavos)).Valor;

    private static T ObterSucesso<T>(ResultadoDominio<T> resultado) =>
        Assert.IsInstanceOfType<ResultadoDominio<T>.Sucesso>(resultado).Valor;

    private static ResultadoDominio<Venda>.Falha ObterFalha(ResultadoDominio<Venda> resultado) =>
        Assert.IsInstanceOfType<ResultadoDominio<Venda>.Falha>(resultado);
}
