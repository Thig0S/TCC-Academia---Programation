using System.Globalization;
using System.Security.Cryptography;

namespace VendasEmAberto.Api.Configuracao;

public static class ConfiguracaoBackend
{
    public const string ChavePorta = "Backend:Porta";
    public const string ChaveCaminhoBanco = "Backend:CaminhoBanco";
    public const string VariavelSegredoLocal = "Backend__SegredoLocal";
    public const string VariavelModoAvaliacao = "Backend__ModoAvaliacao";
    public const string VariavelModoDesktop = "Backend__ModoDesktop";
    public const int PortaPadrao = 5070;
    public const int PortaMinima = 1024;
    public const int PortaMaxima = 65535;

    public static string ObterCaminhoBanco(string? valor)
    {
        return ObterCaminhoBanco(valor, out _);
    }

    public static string ObterCaminhoBanco(string? valor, out bool caminhoPadrao)
    {
        const string mensagem = "A configuração Backend:CaminhoBanco deve ser um caminho absoluto com diretório pai existente.";
        caminhoPadrao = false;

        if (string.IsNullOrWhiteSpace(valor))
        {
            var localApplicationData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localApplicationData)
                || !Path.IsPathFullyQualified(localApplicationData)
                || !Directory.Exists(localApplicationData))
            {
                throw new InvalidOperationException(
                    "Não foi possível determinar o diretório local padrão do banco.");
            }

            try
            {
                var caminhoPadraoResolvido = Path.GetFullPath(Path.Combine(
                    localApplicationData,
                    "VendasEmAberto",
                    "vendas.sqlite"));

                if (Directory.Exists(caminhoPadraoResolvido))
                {
                    throw new InvalidOperationException(
                        "O destino padrão do banco deve apontar para um arquivo.");
                }

                caminhoPadrao = true;
                return caminhoPadraoResolvido;
            }
            catch (Exception excecao) when (excecao is ArgumentException or NotSupportedException or PathTooLongException)
            {
                throw new InvalidOperationException(
                    "Não foi possível determinar o diretório local padrão do banco.");
            }
        }

        if (!Path.IsPathFullyQualified(valor))
        {
            throw new InvalidOperationException(mensagem);
        }

        string caminho;
        try
        {
            caminho = Path.GetFullPath(valor);
        }
        catch (Exception excecao) when (excecao is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new InvalidOperationException(mensagem);
        }

        var diretorioPai = Path.GetDirectoryName(caminho);
        if (string.IsNullOrEmpty(diretorioPai)
            || !Directory.Exists(diretorioPai)
            || Directory.Exists(caminho))
        {
            throw new InvalidOperationException(mensagem);
        }

        return caminho;
    }

    public static void ValidarSegredoLocal(string? valor)
    {
        var segredo = ObterSegredoLocal(valor);
        CryptographicOperations.ZeroMemory(segredo);
    }

    public static byte[] ObterSegredoLocal(string? valor)
    {
        const string mensagem = "A variável de ambiente Backend__SegredoLocal deve conter Base64 canônico de 32 bytes.";

        if (string.IsNullOrEmpty(valor) || valor.Length != 44 || valor[^1] != '=')
        {
            throw new InvalidOperationException(mensagem);
        }

        byte[] segredo;
        try
        {
            segredo = Convert.FromBase64String(valor);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(mensagem);
        }

        if (segredo.Length != 32
            || !string.Equals(Convert.ToBase64String(segredo), valor, StringComparison.Ordinal))
        {
            CryptographicOperations.ZeroMemory(segredo);
            throw new InvalidOperationException(mensagem);
        }

        return segredo;
    }

    public static int ObterPorta(string? valor)
    {
        if (valor is null)
        {
            return PortaPadrao;
        }

        if (!int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var porta)
            || porta is < PortaMinima or > PortaMaxima)
        {
            throw new FormatException(
                $"A configuração {ChavePorta} deve ser um número inteiro entre {PortaMinima} e {PortaMaxima}.");
        }

        return porta;
    }

    public static void ValidarAusenciaDeSobrescritaDeEndpoints(
        IConfiguration configuracao,
        IEnumerable<string> argumentos,
        IEnumerable<KeyValuePair<string, string?>> variaveisAmbiente)
    {
        var argumentosConcorrentes = argumentos.Any(ArgumentoConfiguraEndpointKestrel);
        var secaoEndpointsKestrel = configuracao.GetSection("Kestrel:Endpoints");
        var configuracaoConcorrente = TemValor(configuracao, "Kestrel:Endpoints")
            || secaoEndpointsKestrel.GetChildren().Any();
        var ambienteConcorrente = variaveisAmbiente.Any(VariavelConfiguraEndpointKestrel);

        if (argumentosConcorrentes || configuracaoConcorrente || ambienteConcorrente)
        {
            throw new InvalidOperationException(
                $"Não configure endpoints adicionais em Kestrel:Endpoints. Use somente {ChavePorta} (variável Backend__Porta). O backend aceita apenas loopback.");
        }
    }

    private static bool ArgumentoConfiguraEndpointKestrel(string argumento)
    {
        var chave = argumento.TrimStart('-').Split('=', 2)[0];

        return EhChaveEndpointKestrel(chave);
    }

    private static bool VariavelConfiguraEndpointKestrel(KeyValuePair<string, string?> variavel)
    {
        if (string.IsNullOrWhiteSpace(variavel.Value))
        {
            return false;
        }

        return EhChaveEndpointKestrel(variavel.Key.Replace("__", ":", StringComparison.Ordinal));
    }

    private static bool EhChaveEndpointKestrel(string chave)
    {
        return chave.Equals("Kestrel:Endpoints", StringComparison.OrdinalIgnoreCase)
            || chave.StartsWith("Kestrel:Endpoints:", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TemValor(IConfiguration configuracao, string chave)
    {
        return !string.IsNullOrWhiteSpace(configuracao[chave]);
    }

    public static bool ObterModoAvaliacao(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return false;
        }

        if (bool.TryParse(valor, out var avaliacao))
        {
            return avaliacao;
        }

        throw new InvalidOperationException(
            "A configuração Backend__ModoAvaliacao deve ser booleana.");
    }

    public static bool ObterModoDesktop(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return false;
        }

        if (bool.TryParse(valor, out var desktop))
        {
            return desktop;
        }

        throw new InvalidOperationException(
            "A configuração Backend__ModoDesktop deve ser booleana.");
    }
}
