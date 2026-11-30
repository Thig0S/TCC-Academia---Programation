using VendasEmAberto.Dominio.Recebimentos;
using VendasEmAberto.Dominio.Valores;

namespace VendasEmAberto.Dominio.Vendas;

public sealed partial class Venda
{
    public static ResultadoDominio<Venda> ReconstruirLegado(
        DadosReconstrucaoVenda dados,
        DateOnly referencia)
    {
        if (dados is null || string.IsNullOrEmpty(dados.Id))
        {
            return FalhaReconstrucao(
                "historico-invalido",
                "Informe os dados e o identificador da venda importada.",
                "id");
        }

        if (dados.Cliente is null)
        {
            return FalhaReconstrucao(
                "identificacao-obrigatoria",
                "Informe os dados do cliente importado.",
                "cliente");
        }

        if (dados.StatusAdministrativo is not (StatusAdministrativoVenda.Ativo or
            StatusAdministrativoVenda.Inativo or StatusAdministrativoVenda.Prejuizo))
        {
            return FalhaReconstrucao("status-invalido", "O status administrativo não é válido.", "statusAdministrativo");
        }

        if (dados.ValorTotalBase.Centavos <= 0)
        {
            return FalhaReconstrucao("valor-invalido", "O total-base deve ser positivo.", "valorTotalBase");
        }

        if (dados.DataVenda > referencia)
        {
            return FalhaReconstrucao("data-invalida", "A data da venda não pode ser futura.", "dataVenda");
        }

        if (dados.Parcelas is null || dados.Parcelas.Count == 0 || dados.Recebimentos is null)
        {
            return FalhaReconstrucao("historico-invalido", "Informe parcelas e recebimentos válidos.", "historico");
        }

        var parcelasInformadas = dados.Parcelas.ToArray();
        var recebimentosInformados = dados.Recebimentos.ToArray();
        if (parcelasInformadas.Any(parcela => parcela is null) ||
            recebimentosInformados.Any(recebimento => recebimento is null))
        {
            return FalhaReconstrucao("historico-invalido", "O histórico contém um registro ausente.", "historico");
        }

        var entradas = recebimentosInformados
            .Where(recebimento => recebimento.Origem == OrigemRecebimento.Entrada)
            .ToArray();
        if (entradas.Length > 1 || (entradas.Length == 1 && recebimentosInformados[0].Origem != OrigemRecebimento.Entrada))
        {
            return FalhaReconstrucao("historico-invalido", "A entrada deve aparecer uma única vez e iniciar o histórico.", "recebimentos");
        }

        var temEntrada = entradas.Length == 1;
        var quantidadeFutura = parcelasInformadas.Length - (temEntrada ? 1 : 0);
        if (quantidadeFutura < 1)
        {
            return FalhaReconstrucao("historico-invalido", "A venda deve conter ao menos uma parcela futura.", "parcelas");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal) { dados.Id };
        var parcelas = new ParcelaVenda[parcelasInformadas.Length];
        var parcelasPorId = new Dictionary<string, ParcelaVenda>(StringComparer.Ordinal);
        long somaBaseParcelas = 0;
        for (var indice = 0; indice < parcelasInformadas.Length; indice++)
        {
            var parcela = parcelasInformadas[indice];
            if (string.IsNullOrEmpty(parcela.Id))
            {
                return FalhaReconstrucao("identificador-invalido", "O identificador da parcela é obrigatório.", "parcelas.id");
            }

            if (!ids.Add(parcela.Id))
            {
                return FalhaReconstrucao(
                    "identificador-duplicado",
                    "Os identificadores da venda e de seus registros devem ser únicos.",
                    "parcelas.id",
                    CategoriaErroDominio.Conflito);
            }

            if (parcela.Numero != indice + 1 || parcela.ValorBase.Centavos <= 0)
            {
                return FalhaReconstrucao(
                    "historico-invalido",
                    "As parcelas devem ter numeração contínua e bases positivas comprovadas.",
                    "parcelas");
            }

            if (temEntrada && indice == 0 && parcela.Vencimento != dados.DataVenda)
            {
                return FalhaReconstrucao("historico-invalido", "A entrada deve vencer na data da venda.", "parcelas.vencimento");
            }

            if (!TentarSomar(somaBaseParcelas, parcela.ValorBase.Centavos, out somaBaseParcelas))
            {
                return FalhaLimite("A soma das parcelas excede o limite seguro de centavos.");
            }

            var parcelaReconstruida = new ParcelaVenda(parcela.Id, parcela.Numero, parcela.ValorBase, parcela.Vencimento);
            parcelas[indice] = parcelaReconstruida;
            parcelasPorId.Add(parcela.Id, parcelaReconstruida);
        }

        if (somaBaseParcelas != dados.ValorTotalBase.Centavos)
        {
            return FalhaReconstrucao(
                "historico-invalido",
                "A soma das bases históricas deve corresponder ao total-base da venda.",
                "parcelas");
        }

        var parcelasPagas = new HashSet<string>(StringComparer.Ordinal);
        long totalPago = 0;
        long totalAcrescimos = 0;
        var recebimentos = new RecebimentoVenda[recebimentosInformados.Length];
        for (var indiceRecebimento = 0; indiceRecebimento < recebimentosInformados.Length; indiceRecebimento++)
        {
            var recebimento = recebimentosInformados[indiceRecebimento];
            if (string.IsNullOrEmpty(recebimento.Id))
            {
                return FalhaReconstrucao("identificador-invalido", "O identificador do recebimento é obrigatório.", "recebimentos.id");
            }

            if (!ids.Add(recebimento.Id))
            {
                return FalhaReconstrucao(
                    "identificador-duplicado",
                    "Os identificadores da venda e de seus registros devem ser únicos.",
                    "recebimentos.id",
                    CategoriaErroDominio.Conflito);
            }

            if (recebimento.Valor.Centavos <= 0 ||
                recebimento.Data is { } data && (data < dados.DataVenda || data > referencia) ||
                recebimento.Forma is { } forma && !FormasPagamento.EhValida(forma) ||
                recebimento.Origem == OrigemRecebimento.Individual &&
                    (recebimento.Data is null || recebimento.Forma is null))
            {
                return FalhaReconstrucao(
                    "dados-recebimento-invalidos",
                    "Data, forma ou valor do recebimento não é válido para a venda importada.",
                    "recebimentos");
            }

            if (recebimento.Alocacoes is null || recebimento.Alocacoes.Count == 0 ||
                recebimento.Alocacoes.Any(alocacao => alocacao is null))
            {
                return FalhaReconstrucao("historico-invalido", "O recebimento deve conter alocações válidas.", "recebimentos.alocacoes");
            }

            var alocacoesInformadas = recebimento.Alocacoes.ToArray();
            var alocacoes = new AlocacaoPagamento[alocacoesInformadas.Length];
            var observacao = recebimento.Observacao ?? "";
            var origemImportada = false;

            switch (recebimento.Origem)
            {
                case OrigemRecebimento.Entrada:
                    if (indiceRecebimento != 0 || !temEntrada || alocacoesInformadas.Length != 1 ||
                        recebimento.Data is { } dataEntrada && dataEntrada != dados.DataVenda ||
                        recebimento.Acrescimo.Centavos != 0 ||
                        !string.IsNullOrEmpty(observacao))
                    {
                        return FalhaReconstrucao(
                            "historico-invalido",
                            "A entrada deve iniciar o histórico e liquidar somente a primeira parcela na data da venda.",
                            "recebimentos");
                    }

                    if (!TentarValidarAlocacaoIntegral(
                            alocacoesInformadas[0],
                            parcelasPorId,
                            parcelasPagas,
                            out var parcelaEntrada) ||
                        parcelaEntrada.Numero != 1 ||
                        alocacoesInformadas[0].Valor.Centavos != parcelaEntrada.ValorBase.Centavos ||
                        alocacoesInformadas[0].Valor.Centavos != recebimento.Valor.Centavos)
                    {
                        return FalhaReconstrucao(
                            "historico-invalido",
                            "O recebimento da entrada não corresponde à base da parcela 1.",
                            "recebimentos.alocacoes");
                    }

                    alocacoes[0] = new AlocacaoPagamento(parcelaEntrada.Id, alocacoesInformadas[0].Valor);
                    origemImportada = true;
                    break;

                case OrigemRecebimento.HistoricoImportado:
                    if (!string.IsNullOrEmpty(observacao))
                    {
                        return FalhaReconstrucao(
                            "historico-invalido",
                            "Histórico importado não pode conter observação individual.",
                            "recebimentos");
                    }

                    if (!TentarValidarAlocacoesImportadas(
                            alocacoesInformadas,
                            parcelasPorId,
                            parcelasPagas,
                            alocacoes,
                            out var totalAlocado,
                            out var totalAcrescimo))
                    {
                        return FalhaReconstrucao(
                            "historico-invalido",
                            "O recebimento importado deve liquidar integralmente bases comprovadas sem duplicidade.",
                            "recebimentos.alocacoes");
                    }

                    if (totalAlocado != recebimento.Valor.Centavos ||
                        totalAcrescimo != recebimento.Acrescimo.Centavos)
                    {
                        return FalhaReconstrucao(
                            "historico-invalido",
                            "Valor e acréscimo recebidos devem reconciliar com as alocações integrais.",
                            "recebimentos.valor");
                    }

                    if (!TentarSomar(totalAcrescimos, totalAcrescimo, out totalAcrescimos))
                    {
                        return FalhaLimite("A soma dos acréscimos excede o limite seguro de centavos.");
                    }

                    origemImportada = true;
                    break;

                case OrigemRecebimento.Individual:
                    var primeiraPendente = parcelas.FirstOrDefault(parcela => !parcelasPagas.Contains(parcela.Id));
                    if (alocacoesInformadas.Length != 1 || primeiraPendente is null ||
                        !string.Equals(alocacoesInformadas[0].ParcelaId, primeiraPendente.Id, StringComparison.Ordinal) ||
                        alocacoesInformadas[0].Valor.Centavos != recebimento.Valor.Centavos ||
                        recebimento.Valor.Centavos < primeiraPendente.ValorBase.Centavos ||
                        recebimento.Acrescimo.Centavos != recebimento.Valor.Centavos - primeiraPendente.ValorBase.Centavos ||
                        observacao.EnumerateRunes().Count() > 20 ||
                        !parcelasPagas.Add(primeiraPendente.Id))
                    {
                        return FalhaReconstrucao(
                            "historico-invalido",
                            "O recebimento Individual deve ser uma baixa nativa válida da primeira parcela pendente.",
                            "recebimentos");
                    }

                    alocacoes[0] = new AlocacaoPagamento(primeiraPendente.Id, alocacoesInformadas[0].Valor);
                    if (!TentarSomar(totalAcrescimos, recebimento.Acrescimo.Centavos, out totalAcrescimos))
                    {
                        return FalhaLimite("A soma dos acréscimos excede o limite seguro de centavos.");
                    }

                    break;

                default:
                    return FalhaReconstrucao(
                        "historico-invalido",
                        "A origem do recebimento não é permitida na reconstrução legada.",
                        "recebimentos.origem");
            }

            if (recebimento.Origem != OrigemRecebimento.Individual)
            {
                foreach (var alocacao in alocacoes)
                {
                    if (!parcelasPagas.Add(alocacao.ParcelaId))
                    {
                        return FalhaReconstrucao(
                            "historico-invalido",
                            "Uma parcela não pode ser liquidada mais de uma vez.",
                            "recebimentos.alocacoes");
                    }
                }
            }

            if (!TentarSomar(totalPago, recebimento.Valor.Centavos, out totalPago))
            {
                return FalhaLimite("A soma dos recebimentos excede o limite seguro de centavos.");
            }

            recebimentos[indiceRecebimento] = new RecebimentoVenda(
                recebimento.Id,
                recebimento.Data,
                recebimento.Forma,
                recebimento.Valor,
                recebimento.Origem,
                origemImportada ? ProvenienciaRecebimento.Importado : ProvenienciaRecebimento.Nativo,
                recebimento.Acrescimo,
                observacao,
                alocacoes);
        }

        long saldoPendente = 0;
        foreach (var parcela in parcelas)
        {
            if (!parcelasPagas.Contains(parcela.Id) &&
                !TentarSomar(saldoPendente, parcela.ValorBase.Centavos, out saldoPendente))
            {
                return FalhaLimite("A soma das parcelas pendentes excede o limite seguro de centavos.");
            }
        }

        if (!TentarSomar(dados.ValorTotalBase.Centavos, totalAcrescimos, out var totalEfetivo) ||
            totalPago > totalEfetivo ||
            totalEfetivo - totalPago != saldoPendente ||
            (dados.StatusAdministrativo == StatusAdministrativoVenda.Prejuizo && saldoPendente == 0))
        {
            return FalhaReconstrucao(
                "historico-invalido",
                "O saldo ou a elegibilidade do status não reconcilia com o histórico importado.",
                "historico");
        }

        return ResultadoDominio<Venda>.CriarSucesso(new Venda(
            dados.Id,
            dados.StatusAdministrativo,
            ProvenienciaVenda.Importada,
            dados.Cliente,
            dados.DataVenda,
            dados.ValorTotalBase,
            parcelas,
            recebimentos));
    }

    private static bool TentarValidarAlocacaoIntegral(
        DadosReconstrucaoAlocacao alocacao,
        IReadOnlyDictionary<string, ParcelaVenda> parcelasPorId,
        IReadOnlySet<string> parcelasPagas,
        out ParcelaVenda parcela)
    {
        parcela = null!;
        if (alocacao is null || string.IsNullOrEmpty(alocacao.ParcelaId) || alocacao.Valor.Centavos <= 0 ||
            !parcelasPorId.TryGetValue(alocacao.ParcelaId, out var encontrada) ||
            alocacao.Valor.Centavos < encontrada.ValorBase.Centavos || parcelasPagas.Contains(encontrada.Id))
        {
            return false;
        }

        parcela = encontrada;
        return true;
    }

    private static bool TentarValidarAlocacoesImportadas(
        IReadOnlyList<DadosReconstrucaoAlocacao> alocacoesInformadas,
        IReadOnlyDictionary<string, ParcelaVenda> parcelasPorId,
        IReadOnlySet<string> parcelasPagas,
        AlocacaoPagamento[] alocacoes,
        out long totalAlocado,
        out long totalAcrescimo)
    {
        totalAlocado = 0;
        totalAcrescimo = 0;
        for (var indice = 0; indice < alocacoesInformadas.Count; indice++)
        {
            var alocacao = alocacoesInformadas[indice];
            if (!TentarValidarAlocacaoIntegral(alocacao, parcelasPorId, parcelasPagas, out var parcela) ||
                alocacoesInformadas.Take(indice).Any(anterior => anterior.ParcelaId == parcela.Id) ||
                alocacao.Valor.Centavos < parcela.ValorBase.Centavos ||
                !TentarSomar(totalAlocado, alocacao.Valor.Centavos, out totalAlocado) ||
                !TentarSomar(
                    totalAcrescimo,
                    alocacao.Valor.Centavos - parcela.ValorBase.Centavos,
                    out totalAcrescimo))
            {
                return false;
            }

            alocacoes[indice] = new AlocacaoPagamento(parcela.Id, alocacao.Valor);
        }

        return true;
    }
}
