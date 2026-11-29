namespace VendasEmAberto.Infraestrutura.Importacao;

public static class ContratoPlanilhaImportacaoV1
{
    public const string Versao = "1";

    public static IReadOnlyList<AbaPlanilhaImportacao> Abas { get; } = Array.AsReadOnly(
    [
        new AbaPlanilhaImportacao(
            "Lote",
            [
                new("versaoFormato", "texto", true),
                new("loteId", "texto", true),
                new("dataReferencia", "data ISO yyyy-MM-dd", true, TipoValorPlanilhaImportacaoV1.DataIso),
                new("identificadorVersaoOrigem", "texto", true),
                new("escopoConferencia", "codigo: Global|Aba|Status", true),
                new("codigoEscopo", "codigo", true),
                new("linhasOriginaisConferidas", "inteiro positivo ou vazio", false, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("quantidadeVendas", "inteiro nao negativo", true, TipoValorPlanilhaImportacaoV1.Inteiro),
                new("quantidadeParcelas", "inteiro nao negativo", true, TipoValorPlanilhaImportacaoV1.Inteiro),
                new("quantidadeRecebimentos", "inteiro nao negativo", true, TipoValorPlanilhaImportacaoV1.Inteiro),
                new("totalBaseCentavos", "inteiro nao negativo em centavos", true, TipoValorPlanilhaImportacaoV1.Inteiro),
                new("totalRecebidoDatadoCentavos", "inteiro nao negativo em centavos", true, TipoValorPlanilhaImportacaoV1.Inteiro),
                new("totalRecebidoSemDataCentavos", "inteiro nao negativo em centavos", true, TipoValorPlanilhaImportacaoV1.Inteiro),
                new("totalAcrescimosCentavos", "inteiro nao negativo em centavos", true, TipoValorPlanilhaImportacaoV1.Inteiro)
            ]),
        new AbaPlanilhaImportacao(
            "Vendas",
            [
                new("vendaOrigemId", "texto opaco unico", true),
                new("nome", "texto", true),
                new("cpf", "texto ou vazio se desconhecido no legado", false),
                new("telefone", "texto ou vazio se desconhecido no legado", false),
                new("descricao", "texto ou vazio", false),
                new("dataVenda", "data ISO yyyy-MM-dd", true, TipoValorPlanilhaImportacaoV1.DataIso),
                new("temEntrada", "booleano true|false", true, TipoValorPlanilhaImportacaoV1.Booleano),
                new("origemAdministrativa", "codigo de aba original", true)
            ]),
        new AbaPlanilhaImportacao(
            "Parcelas",
            [
                new("parcelaOrigemId", "texto opaco unico", true),
                new("vendaOrigemId", "texto opaco", true),
                new("numero", "inteiro positivo", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("valorBaseCentavos", "inteiro positivo em centavos", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("vencimento", "data ISO yyyy-MM-dd", true, TipoValorPlanilhaImportacaoV1.DataIso),
                new("situacaoConferidaOrigem", "codigo: Paga|Atrasada|Pendente", true)
            ]),
        new AbaPlanilhaImportacao(
            "Recebimentos",
            [
                new("recebimentoOrigemId", "texto opaco unico", true),
                new("vendaOrigemId", "texto opaco", true),
                new("ordemRegistro", "inteiro positivo", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("tipo", "codigo: Entrada|Historico", true),
                new("valorRecebidoCentavos", "inteiro positivo em centavos", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("data", "data ISO yyyy-MM-dd ou vazio se desconhecida", false, TipoValorPlanilhaImportacaoV1.DataIso),
                new("forma", "Dinheiro|Pix|CartaoDebito|CartaoCredito ou vazio se desconhecida", false)
            ]),
        new AbaPlanilhaImportacao(
            "Alocacoes",
            [
                new("recebimentoOrigemId", "texto opaco", true),
                new("parcelaOrigemId", "texto opaco", true),
                new("valorRecebidoAlocadoCentavos", "inteiro positivo em centavos", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("ordem", "inteiro positivo", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1)
            ]),
        new AbaPlanilhaImportacao(
            "Origens",
            [
                new("abaOriginal", "codigo de aba original", true),
                new("linhaOriginal", "inteiro positivo", true, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("tipoRegistro", "codigo: Venda|Parcela|Recebimento|Outro", true),
                new("vendaOrigemId", "texto opaco ou vazio", false),
                new("parcelaOrigemId", "texto opaco ou vazio", false),
                new("recebimentoOrigemId", "texto opaco ou vazio", false),
                new("decisao", "codigo: Incluir|DuplicataConferida|NaoFinanceira", true),
                new("abaCanonica", "codigo de aba original ou vazio", false),
                new("linhaCanonica", "inteiro positivo ou vazio", false, TipoValorPlanilhaImportacaoV1.Inteiro, 1),
                new("justificativaCodigo", "Cabecalho|Anotacao|LinhaAuxiliar|LinhaVazia|Outro ou vazio", false)
            ])
    ]);

    public static IReadOnlyList<string> AbasOriginais { get; } = Array.AsReadOnly(
    [
        "ControlePorFora",
        "PrejuizosParaLancamento2026",
        "PrejuizosJaLancados",
        "JaEncerrados"
    ]);
}

public sealed record AbaPlanilhaImportacao(
    string Nome,
    IReadOnlyList<ColunaPlanilhaImportacao> Colunas);

public sealed record ColunaPlanilhaImportacao(
    string Nome,
    string Tipo,
    bool Obrigatoria,
    TipoValorPlanilhaImportacaoV1 TipoValor = TipoValorPlanilhaImportacaoV1.Texto,
    long ValorMinimo = 0);

public enum TipoValorPlanilhaImportacaoV1
{
    Texto,
    Inteiro,
    DataIso,
    Booleano
}
