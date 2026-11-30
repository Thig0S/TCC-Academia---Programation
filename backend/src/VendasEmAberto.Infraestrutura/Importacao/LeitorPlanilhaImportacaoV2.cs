namespace VendasEmAberto.Infraestrutura.Importacao;

/// <summary>Leitura estrutural versionada que não altera nem reutiliza o contrato v1.</summary>
public static class LeitorPlanilhaImportacaoV2
{
    public static ResultadoLeituraPlanilhaImportacaoV2 Ler(string caminhoAbsoluto)
        => Ler(caminhoAbsoluto, LimitesLeituraPlanilhaImportacaoV1.Padrao);

    internal static ResultadoLeituraPlanilhaImportacaoV2 Ler(
        string caminhoAbsoluto,
        LimitesLeituraPlanilhaImportacaoV1 limites)
    {
        var resultado = LeitorPlanilhaImportacaoV1.Ler(
            caminhoAbsoluto,
            limites,
            ContratoPlanilhaImportacaoV2.Abas,
            ContratoPlanilhaImportacaoV2.Versao);
        return resultado.Sucesso && resultado.Planilha is not null
            ? ResultadoLeituraPlanilhaImportacaoV2.CriarSucesso(resultado.Planilha.Abas)
            : ResultadoLeituraPlanilhaImportacaoV2.CriarFalha(resultado.Erros);
    }
}

public sealed class ResultadoLeituraPlanilhaImportacaoV2
{
    private ResultadoLeituraPlanilhaImportacaoV2(
        PlanilhaImportacaoV2? planilha,
        IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> erros)
    {
        Planilha = planilha;
        Erros = erros;
    }

    public PlanilhaImportacaoV2? Planilha { get; }

    public IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> Erros { get; }

    public bool Sucesso => Planilha is not null && Erros.Count == 0;

    internal static ResultadoLeituraPlanilhaImportacaoV2 CriarSucesso(
        IReadOnlyDictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>> abas) =>
        new(new PlanilhaImportacaoV2(abas), Array.Empty<DiagnosticoPlanilhaImportacaoV1>());

    internal static ResultadoLeituraPlanilhaImportacaoV2 CriarFalha(
        IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> erros) => new(null, erros);
}

public sealed class PlanilhaImportacaoV2
{
    internal PlanilhaImportacaoV2(
        IReadOnlyDictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>> abas)
    {
        Abas = new System.Collections.ObjectModel.ReadOnlyDictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(
            abas.ToDictionary(par => par.Key, par => par.Value, StringComparer.Ordinal));
    }

    public IReadOnlyDictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>> Abas { get; }
}
