using System.Buffers;
using System.IO.Compression;
using System.Xml;

namespace VendasEmAberto.Infraestrutura.Importacao;

internal static class ValidadorPacoteXlsxImportacaoV1
{
    private static readonly byte[] AssinaturaPacoteOfficeCriptografado =
    [
        0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1
    ];

    public static DiagnosticoPlanilhaImportacaoV1? Validar(
        Stream arquivo,
        LimitesLeituraPlanilhaImportacaoV1 limites)
    {
        if (arquivo.Length > limites.BytesArquivoComprimido)
        {
            return new DiagnosticoPlanilhaImportacaoV1("limite-arquivo-comprimido-excedido");
        }

        if (PossuiAssinaturaCriptografada(arquivo))
        {
            return new DiagnosticoPlanilhaImportacaoV1("pacote-criptografado-nao-suportado");
        }

        arquivo.Position = 0;
        try
        {
            using var pacote = new ZipArchive(arquivo, ZipArchiveMode.Read, leaveOpen: true);
            var entradas = pacote.Entries.ToArray();
            var nomes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entrada in entradas)
            {
                if (!nomes.Add(entrada.FullName))
                {
                    return new DiagnosticoPlanilhaImportacaoV1("pacote-zip-invalido");
                }
            }

            if (!nomes.Contains("[Content_Types].xml") ||
                !nomes.Contains("_rels/.rels") ||
                !nomes.Contains("xl/workbook.xml"))
            {
                return new DiagnosticoPlanilhaImportacaoV1("pacote-xlsx-invalido");
            }

            long tamanhoDescomprimidoDeclarado = 0;
            foreach (var entrada in entradas)
            {
                if (entrada.Length > limites.BytesDescomprimidos - tamanhoDescomprimidoDeclarado)
                {
                    return new DiagnosticoPlanilhaImportacaoV1("limite-arquivo-descomprimido-excedido");
                }

                tamanhoDescomprimidoDeclarado += entrada.Length;
                if (EhParteDeMacro(entrada.FullName))
                {
                    return new DiagnosticoPlanilhaImportacaoV1("macro-nao-suportada");
                }

                if (EhParteDeLinkExterno(entrada.FullName))
                {
                    return new DiagnosticoPlanilhaImportacaoV1("link-externo-nao-suportado");
                }
            }

            var erroEntrada = ValidarTamanhoRealEntradas(entradas, limites.BytesDescomprimidos);
            if (erroEntrada is not null)
            {
                return erroEntrada;
            }

            foreach (var entrada in entradas.Where(entrada =>
                         entrada.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
                         entrada.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
            {
                var erroXml = ValidarXmlEntrada(entrada, limites.BytesDescomprimidos);
                if (erroXml is not null)
                {
                    return erroXml;
                }
            }

            return null;
        }
        catch (Exception excecao) when (
            excecao is InvalidDataException or IOException or NotSupportedException or XmlException)
        {
            return new DiagnosticoPlanilhaImportacaoV1("pacote-xlsx-invalido");
        }
        finally
        {
            arquivo.Position = 0;
        }
    }

    private static bool PossuiAssinaturaCriptografada(Stream arquivo)
    {
        Span<byte> assinatura = stackalloc byte[AssinaturaPacoteOfficeCriptografado.Length];
        arquivo.Position = 0;
        var lidos = arquivo.Read(assinatura);
        arquivo.Position = 0;
        return lidos == assinatura.Length && assinatura.SequenceEqual(AssinaturaPacoteOfficeCriptografado);
    }

    private static DiagnosticoPlanilhaImportacaoV1? ValidarTamanhoRealEntradas(
        IReadOnlyList<ZipArchiveEntry> entradas,
        long limiteBytes)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            long totalLido = 0;
            foreach (var entrada in entradas)
            {
                long bytesEntrada = 0;
                using var conteudo = entrada.Open();
                int lidos;
                while ((lidos = conteudo.Read(buffer, 0, buffer.Length)) > 0)
                {
                    bytesEntrada += lidos;
                    totalLido += lidos;
                    if (totalLido > limiteBytes || bytesEntrada > entrada.Length)
                    {
                        return new DiagnosticoPlanilhaImportacaoV1("limite-arquivo-descomprimido-excedido");
                    }
                }

                if (bytesEntrada != entrada.Length)
                {
                    return new DiagnosticoPlanilhaImportacaoV1("pacote-xlsx-invalido");
                }
            }

            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static DiagnosticoPlanilhaImportacaoV1? ValidarXmlEntrada(
        ZipArchiveEntry entrada,
        long limiteCaracteres)
    {
        using var stream = entrada.Open();
        using var leitor = XmlReader.Create(stream, CriarConfiguracoesXml(limiteCaracteres));
        while (leitor.Read())
        {
            if (string.Equals(entrada.FullName, "[Content_Types].xml", StringComparison.Ordinal) &&
                leitor.NodeType == XmlNodeType.Element &&
                leitor.GetAttribute("ContentType")?.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) == true)
            {
                return new DiagnosticoPlanilhaImportacaoV1("macro-nao-suportada");
            }

            if (!entrada.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase) ||
                leitor.NodeType != XmlNodeType.Element ||
                !string.Equals(leitor.LocalName, "Relationship", StringComparison.Ordinal))
            {
                continue;
            }

            if (string.Equals(leitor.GetAttribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase))
            {
                return new DiagnosticoPlanilhaImportacaoV1("link-externo-nao-suportado");
            }
        }

        return null;
    }

    private static XmlReaderSettings CriarConfiguracoesXml(long limiteCaracteres) => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = limiteCaracteres
    };

    private static bool EhParteDeMacro(string nome) =>
        nome.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) ||
        nome.StartsWith("xl/macrosheets/", StringComparison.OrdinalIgnoreCase);

    private static bool EhParteDeLinkExterno(string nome) =>
        nome.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase);
}
