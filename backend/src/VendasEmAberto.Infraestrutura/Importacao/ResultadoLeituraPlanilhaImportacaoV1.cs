using System.Collections.ObjectModel;

namespace VendasEmAberto.Infraestrutura.Importacao;

public sealed class ResultadoLeituraPlanilhaImportacaoV1
{
    private ResultadoLeituraPlanilhaImportacaoV1(
        PlanilhaImportacaoV1? planilha,
        IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        Planilha = planilha;
        Erros = erros;
    }

    public PlanilhaImportacaoV1? Planilha { get; }

    public IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> Erros { get; }

    public bool Sucesso => Planilha is not null && Erros.Count == 0;

    internal static ResultadoLeituraPlanilhaImportacaoV1 CriarSucesso(
        IReadOnlyDictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>> abas) =>
        new(new PlanilhaImportacaoV1(abas), Array.Empty<DiagnosticoPlanilhaImportacaoV1>());

    internal static ResultadoLeituraPlanilhaImportacaoV1 CriarFalha(
        IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> erros) => new(null, erros);
}

public sealed class PlanilhaImportacaoV1
{
    internal PlanilhaImportacaoV1(
        IReadOnlyDictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>> abas)
    {
        Abas = new ReadOnlyDictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(
            abas.ToDictionary(par => par.Key, par => par.Value, StringComparer.Ordinal));
    }

    public IReadOnlyDictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>> Abas { get; }
}

public sealed class LinhaPlanilhaImportacaoV1
{
    internal LinhaPlanilhaImportacaoV1(int numeroLinha, IReadOnlyDictionary<string, object?> campos)
    {
        NumeroLinha = numeroLinha;
        Campos = new ReadOnlyDictionary<string, object?>(
            campos.ToDictionary(par => par.Key, par => par.Value, StringComparer.Ordinal));
    }

    public int NumeroLinha { get; }

    public IReadOnlyDictionary<string, object?> Campos { get; }
}

public sealed record DiagnosticoPlanilhaImportacaoV1(
    string Codigo,
    string? Aba = null,
    int? Linha = null,
    string? Coluna = null);
