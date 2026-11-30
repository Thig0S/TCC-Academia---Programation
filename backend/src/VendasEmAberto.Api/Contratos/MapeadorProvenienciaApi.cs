using VendasEmAberto.Aplicacao.Contratos;

namespace VendasEmAberto.Api.Contratos;

internal static class MapeadorProvenienciaApi
{
    public static ProvenienciaVendaApi Mapear(ProvenienciaVendaResposta proveniencia) => proveniencia switch
    {
        ProvenienciaVendaResposta.Nativa => ProvenienciaVendaApi.Nativa,
        ProvenienciaVendaResposta.Importada => ProvenienciaVendaApi.Importada,
        _ => throw new InvalidOperationException("Proveniência da venda na resposta não reconhecida.")
    };

    public static ProvenienciaRecebimentoApi Mapear(ProvenienciaRecebimentoResposta proveniencia) => proveniencia switch
    {
        ProvenienciaRecebimentoResposta.Nativo => ProvenienciaRecebimentoApi.Nativo,
        ProvenienciaRecebimentoResposta.Importado => ProvenienciaRecebimentoApi.Importado,
        _ => throw new InvalidOperationException("Proveniência do recebimento na resposta não reconhecida.")
    };
}
