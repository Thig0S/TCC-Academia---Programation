using VendasEmAberto.Infraestrutura.Importacao;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class ContratoPlanilhaImportacaoV2Tests
{
    [TestMethod]
    public void ContratoV2_MantemV1EDeclaraAbasEColunasVersionadas()
    {
        Assert.AreEqual("1", ContratoPlanilhaImportacaoV1.Versao);
        Assert.AreEqual("2", ContratoPlanilhaImportacaoV2.Versao);

        CollectionAssert.AreEqual(
            new[] { "Lote", "Vendas", "Parcelas", "Recebimentos", "Alocacoes", "Origens", "VinculosOrigens" },
            ContratoPlanilhaImportacaoV2.Abas.Select(aba => aba.Nome).ToArray());

        CollectionAssert.AreEqual(
            ContratoPlanilhaImportacaoV1.Abas[0].Colunas.Select(coluna => coluna.Nome).Concat(
            new[] { "finalidade", "escopoSelecao", "hashFonteSha256", "digestManifestoSha256" }).ToArray(),
            ContratoPlanilhaImportacaoV2.Abas[0].Colunas.Select(coluna => coluna.Nome).ToArray());

        for (var indice = 1; indice <= 4; indice++)
        {
            CollectionAssert.AreEqual(
                ContratoPlanilhaImportacaoV1.Abas[indice].Colunas.ToArray(),
                ContratoPlanilhaImportacaoV2.Abas[indice].Colunas.ToArray());
        }

        CollectionAssert.AreEqual(
            new[] { "abaOriginal", "linhaOriginal", "decisao", "justificativaCodigo" },
            ContratoPlanilhaImportacaoV2.Abas[5].Colunas.Select(coluna => coluna.Nome).ToArray());
        CollectionAssert.AreEqual(
            new[] { "abaOriginal", "linhaOriginal", "tipoRegistro", "entidadeOrigemId", "papel", "abaCanonica", "linhaCanonica" },
            ContratoPlanilhaImportacaoV2.Abas[6].Colunas.Select(coluna => coluna.Nome).ToArray());
    }

    [TestMethod]
    public void ContratoV2_DeclaraSeteResumosInclusiveAbasVazias()
    {
        CollectionAssert.AreEqual(
        new (string Escopo, string Codigo)[]
        {
            ("Global", "GLOBAL"),
            ("Aba", "ControlePorFora"),
            ("Aba", "PrejuizosParaLancamento2026"),
            ("Aba", "PrejuizosJaLancados"),
            ("Aba", "JaEncerrados"),
            ("Status", "Ativo"),
            ("Status", "Prejuizo")
        },
            ContratoPlanilhaImportacaoV2.EscoposResumo.ToArray());

        Assert.IsTrue(ContratoPlanilhaImportacaoV2.EscopoValido("Parcial"));
        Assert.IsTrue(ContratoPlanilhaImportacaoV2.EscopoValido("Integral"));
        Assert.IsFalse(ContratoPlanilhaImportacaoV2.EscopoValido("Completo"));
        Assert.IsFalse(ContratoPlanilhaImportacaoV2.PermiteAvaliar(0));
        Assert.IsTrue(ContratoPlanilhaImportacaoV2.PermiteAvaliar(1));
    }

    [TestMethod]
    public void ContarOrigensFisicas_NaoDuplicaLinhaQueSuportaVariasEntidades()
    {
        OrigemFisicaPlanilhaV2[] origens =
        [
            new("ControlePorFora", 7),
            new("ControlePorFora", 7),
            new("ControlePorFora", 7),
            new("ControlePorFora", 8),
            new("JaEncerrados", 7)
        ];

        Assert.AreEqual(3, ContratoPlanilhaImportacaoV2.ContarOrigensFisicas(origens));
        Assert.AreEqual(0, ContratoPlanilhaImportacaoV2.ContarOrigensFisicas([]));
    }

    [TestMethod]
    public void ContratosDeRevisaoMantemDadosTipadosSemMisturarLinhaEVinculo()
    {
        var linha = new LinhaManifestoSelecaoPlanilhaV1(
            "ControlePorFora", 7, "Incluir", "cand-sintetico-01", null);
        var venda = new VinculoOrigemPlanilhaV1(
            "ControlePorFora", 7, "Venda", "venda-sintetica-01", "Canonica", "ControlePorFora", 7);
        var parcela = new VinculoOrigemPlanilhaV1(
            "ControlePorFora", 7, "Parcela", "parcela-sintetica-01", "Canonica", "ControlePorFora", 7);
        var recebimento = new VinculoOrigemPlanilhaV1(
            "ControlePorFora", 7, "Recebimento", "recebimento-sintetico-01", "Canonica", "ControlePorFora", 7);

        Assert.AreEqual(7, linha.LinhaOriginal);
        Assert.AreEqual(3, new[] { venda, parcela, recebimento }.Length);
        Assert.AreEqual(1, ContratoPlanilhaImportacaoV2.ContarOrigensFisicas(
            [new(venda.AbaOriginal, venda.LinhaOriginal), new(parcela.AbaOriginal, parcela.LinhaOriginal), new(recebimento.AbaOriginal, recebimento.LinhaOriginal)]));
    }
}
