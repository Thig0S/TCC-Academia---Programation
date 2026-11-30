using VendasEmAberto.Dominio.Recebimentos;
using VendasEmAberto.Dominio.Valores;
using VendasEmAberto.Dominio.Vendas;

namespace VendasEmAberto.UnitTests.Dominio.Vendas;

internal static class FixtureRelatorioSemData
{
    private static readonly DateOnly DataVenda = new(2027, 1, 15);

    public static ConjuntoVendas Criar(DateOnly referencia)
    {
        var ativa = CriarVenda(
            "relatorio-sem-data-ativa",
            StatusAdministrativoVenda.Ativo,
            [5_000, 7_000, 3_000],
            [
                new DadosReconstrucaoRecebimento(
                    "entrada-sem-data",
                    null,
                    null,
                    DinheiroValido(5_000),
                    OrigemRecebimento.Entrada,
                    DinheiroValido(0),
                    null,
                    [new("relatorio-sem-data-ativa-p1", DinheiroValido(5_000))]),
                new DadosReconstrucaoRecebimento(
                    "datado-forma-desconhecida",
                    new DateOnly(2027, 3, 10),
                    null,
                    DinheiroValido(7_000),
                    OrigemRecebimento.HistoricoImportado,
                    DinheiroValido(0),
                    null,
                    [new("relatorio-sem-data-ativa-p2", DinheiroValido(7_000))])
            ],
            referencia);

        var inativaAtiva = CriarVenda(
            "relatorio-sem-data-inativa",
            StatusAdministrativoVenda.Ativo,
            [3_000, 2_000],
            [new DadosReconstrucaoRecebimento(
                "historico-inativo-sem-data",
                null,
                null,
                DinheiroValido(3_000),
                OrigemRecebimento.HistoricoImportado,
                DinheiroValido(0),
                null,
                [new("relatorio-sem-data-inativa-p1", DinheiroValido(3_000))])],
            referencia);
        var inativa = Sucesso(inativaAtiva.AlterarStatusAdministrativo(StatusAdministrativoVenda.Inativo));

        var prejuizoAtiva = CriarVenda(
            "relatorio-sem-data-prejuizo",
            StatusAdministrativoVenda.Ativo,
            [3_000, 2_000],
            [new DadosReconstrucaoRecebimento(
                "historico-prejuizo-sem-data",
                null,
                null,
                DinheiroValido(3_000),
                OrigemRecebimento.HistoricoImportado,
                DinheiroValido(0),
                null,
                [new("relatorio-sem-data-prejuizo-p1", DinheiroValido(3_000))])],
            referencia);
        var prejuizo = Sucesso(prejuizoAtiva.AlterarStatusAdministrativo(StatusAdministrativoVenda.Prejuizo));

        return Sucesso(ConjuntoVendas.Criar([ativa, inativa, prejuizo]));
    }

    public static Venda CriarVendaPagaSemData(string id, long valor, DateOnly referencia)
    {
        var parcelaId = $"{id}-parcela";
        var dados = new DadosReconstrucaoVenda(
            id,
            StatusAdministrativoVenda.Ativo,
            Sucesso(DadosClienteVenda.CriarImportado($"Cliente {id}", null, null, null)),
            DataVenda,
            DinheiroValido(valor),
            [new(parcelaId, 1, DinheiroValido(valor), DataVenda)],
            [new(
                $"{id}-recebimento",
                null,
                null,
                DinheiroValido(valor),
                OrigemRecebimento.HistoricoImportado,
                DinheiroValido(0),
                null,
                [new(parcelaId, DinheiroValido(valor))])]);

        return Sucesso(Venda.ReconstruirLegado(dados, referencia));
    }

    private static Venda CriarVenda(
        string id,
        StatusAdministrativoVenda status,
        long[] basesParcelas,
        IReadOnlyList<DadosReconstrucaoRecebimento> recebimentos,
        DateOnly referencia)
    {
        var parcelas = basesParcelas.Select((valor, indice) => new DadosReconstrucaoParcela(
            $"{id}-p{indice + 1}",
            indice + 1,
            DinheiroValido(valor),
            indice == 0 ? DataVenda : DataVenda.AddMonths(indice))).ToArray();
        var dados = new DadosReconstrucaoVenda(
            id,
            status,
            Sucesso(DadosClienteVenda.CriarImportado($"Cliente {id}", null, null, null)),
            DataVenda,
            DinheiroValido(basesParcelas.Sum()),
            parcelas,
            recebimentos);

        return Sucesso(Venda.ReconstruirLegado(dados, referencia));
    }

    private static Dinheiro DinheiroValido(long centavos) => Sucesso(Dinheiro.Criar(centavos));

    private static T Sucesso<T>(ResultadoDominio<T> resultado) =>
        resultado is ResultadoDominio<T>.Sucesso sucesso
            ? sucesso.Valor
            : throw new InvalidOperationException("A fixture de relatório sem data deve ser válida.");
}
