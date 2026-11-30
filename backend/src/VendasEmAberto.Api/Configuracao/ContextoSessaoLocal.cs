namespace VendasEmAberto.Api.Configuracao;

/// <summary>
/// Contexto local aprovado no startup. Não contém caminho de banco nem digest da fonte.
/// </summary>
public sealed record ContextoSessaoLocal(
    string Modo,
    string? LoteId,
    string? EscopoSelecao)
{
    public static ContextoSessaoLocal Local { get; } = new("Local", null, null);
}

public sealed class AcessorContextoSessaoLocal
{
    public ContextoSessaoLocal Contexto { get; set; } = ContextoSessaoLocal.Local;
}
