using VendasEmAberto.Dominio.Recebimentos;
using VendasEmAberto.Dominio.Valores;
using VendasEmAberto.Dominio.Vendas;

namespace VendasEmAberto.UnitTests.Dominio.Vendas;

internal static class FixtureVendaImportada
{
    public static readonly DateOnly DataVenda = new(2027, 1, 15);

    public static readonly DateOnly Referencia = new(2027, 3, 20);

    public static Venda CriarComEntradaEPagamentoForaDeOrdem()
    {
        var parcelas = new[]
        {
            new DadosReconstrucaoParcela("venda-importada-p1", 1, DinheiroValido(2_000), DataVenda),
            new DadosReconstrucaoParcela("venda-importada-p2", 2, DinheiroValido(3_000), new DateOnly(2027, 2, 15)),
            new DadosReconstrucaoParcela("venda-importada-p3", 3, DinheiroValido(5_000), new DateOnly(2027, 3, 15))
        };
        var recebimentos = new[]
        {
            new DadosReconstrucaoRecebimento(
                "recebimento-importado-entrada",
                DataVenda,
                FormaPagamento.Dinheiro,
                DinheiroValido(2_000),
                OrigemRecebimento.Entrada,
                DinheiroValido(0),
                null,
                [new("venda-importada-p1", DinheiroValido(2_000))]),
            new DadosReconstrucaoRecebimento(
                "recebimento-importado-historico",
                null,
                null,
                DinheiroValido(5_000),
                OrigemRecebimento.HistoricoImportado,
                DinheiroValido(0),
                null,
                [new("venda-importada-p3", DinheiroValido(5_000))])
        };
        var dados = new DadosReconstrucaoVenda(
            "venda-importada-sintetica",
            StatusAdministrativoVenda.Ativo,
            Sucesso(DadosClienteVenda.CriarImportado("Cliente legado sintético", null, null, null)),
            DataVenda,
            DinheiroValido(10_000),
            parcelas,
            recebimentos);

        return Sucesso(Venda.ReconstruirLegado(dados, Referencia));
    }

    public static Dinheiro DinheiroValido(long centavos) => Sucesso(Dinheiro.Criar(centavos));

    private static T Sucesso<T>(ResultadoDominio<T> resultado) =>
        resultado is ResultadoDominio<T>.Sucesso sucesso
            ? sucesso.Valor
            : throw new InvalidOperationException("A fixture da venda importada deve ser válida.");
}
