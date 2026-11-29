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
                new("dataReferencia", "data ISO yyyy-MM-dd", true),
                new("identificadorVersaoOrigem", "texto", true),
                new("escopoConferencia", "codigo: Global|Aba|Status", true),
                new("codigoEscopo", "codigo", true),
                new("linhasOriginaisConferidas", "inteiro positivo ou vazio", false),
                new("quantidadeVendas", "inteiro nao negativo", true),
                new("quantidadeParcelas", "inteiro nao negativo", true),
                new("quantidadeRecebimentos", "inteiro nao negativo", true),
                new("totalBaseCentavos", "inteiro nao negativo em centavos", true),
                new("totalRecebidoDatadoCentavos", "inteiro nao negativo em centavos", true),
                new("totalRecebidoSemDataCentavos", "inteiro nao negativo em centavos", true),
                new("totalAcrescimosCentavos", "inteiro nao negativo em centavos", true)
            ]),
        new AbaPlanilhaImportacao(
            "Vendas",
            [
                new("vendaOrigemId", "texto opaco unico", true),
                new("nome", "texto", true),
                new("cpf", "texto ou vazio se desconhecido no legado", false),
                new("telefone", "texto ou vazio se desconhecido no legado", false),
                new("descricao", "texto ou vazio", false),
                new("dataVenda", "data ISO yyyy-MM-dd", true),
                new("temEntrada", "booleano true|false", true),
                new("origemAdministrativa", "codigo de aba original", true)
            ]),
        new AbaPlanilhaImportacao(
            "Parcelas",
            [
                new("parcelaOrigemId", "texto opaco unico", true),
                new("vendaOrigemId", "texto opaco", true),
                new("numero", "inteiro positivo", true),
                new("valorBaseCentavos", "inteiro positivo em centavos", true),
                new("vencimento", "data ISO yyyy-MM-dd", true),
                new("situacaoConferidaOrigem", "codigo: Paga|Atrasada|Pendente", true)
            ]),
        new AbaPlanilhaImportacao(
            "Recebimentos",
            [
                new("recebimentoOrigemId", "texto opaco unico", true),
                new("vendaOrigemId", "texto opaco", true),
                new("ordemRegistro", "inteiro positivo", true),
                new("tipo", "codigo: Entrada|Historico", true),
                new("valorRecebidoCentavos", "inteiro positivo em centavos", true),
                new("data", "data ISO yyyy-MM-dd ou vazio se desconhecida", false),
                new("forma", "Dinheiro|Pix|CartaoDebito|CartaoCredito ou vazio se desconhecida", false)
            ]),
        new AbaPlanilhaImportacao(
            "Alocacoes",
            [
                new("recebimentoOrigemId", "texto opaco", true),
                new("parcelaOrigemId", "texto opaco", true),
                new("valorRecebidoAlocadoCentavos", "inteiro positivo em centavos", true),
                new("ordem", "inteiro positivo", true)
            ]),
        new AbaPlanilhaImportacao(
            "Origens",
            [
                new("abaOriginal", "codigo de aba original", true),
                new("linhaOriginal", "inteiro positivo", true),
                new("tipoRegistro", "codigo: Venda|Parcela|Recebimento|Outro", true),
                new("vendaOrigemId", "texto opaco ou vazio", false),
                new("parcelaOrigemId", "texto opaco ou vazio", false),
                new("recebimentoOrigemId", "texto opaco ou vazio", false),
                new("decisao", "codigo: Incluir|DuplicataConferida|NaoFinanceira", true),
                new("abaCanonica", "codigo de aba original ou vazio", false),
                new("linhaCanonica", "inteiro positivo ou vazio", false),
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
    bool Obrigatoria);
