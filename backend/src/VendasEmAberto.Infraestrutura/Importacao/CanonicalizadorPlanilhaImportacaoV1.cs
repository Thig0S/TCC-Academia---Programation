using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace VendasEmAberto.Infraestrutura.Importacao;

public static class CanonicalizadorPlanilhaImportacaoV1
{
    private const string VersaoCanonicalizacao = "1";

    public static string CalcularDigest(PlanilhaImportacaoV1 planilha)
    {
        ArgumentNullException.ThrowIfNull(planilha);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using (var fluxoHash = new FluxoHashIncremental(hash))
        using (var json = new Utf8JsonWriter(fluxoHash))
        {
            json.WriteStartObject();
            json.WriteString("versaoCanonicalizacao", VersaoCanonicalizacao);
            json.WriteString("versaoFormato", ContratoPlanilhaImportacaoV1.Versao);
            json.WriteStartArray("abas");

            foreach (var definicao in ContratoPlanilhaImportacaoV1.Abas)
            {
                json.WriteStartObject();
                json.WriteString("nome", definicao.Nome);
                json.WriteStartArray("linhas");

                var linhas = planilha.Abas.TryGetValue(definicao.Nome, out var existentes)
                    ? existentes
                    : Array.Empty<LinhaPlanilhaImportacaoV1>();
                foreach (var linha in linhas.OrderBy(item => item, new ComparadorLinha(definicao)))
                {
                    json.WriteStartObject();
                    foreach (var coluna in definicao.Colunas)
                    {
                        json.WritePropertyName(coluna.Nome);
                        EscreverValor(json, linha.Campos.GetValueOrDefault(coluna.Nome));
                    }

                    json.WriteEndObject();
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static void EscreverValor(Utf8JsonWriter json, object? valor)
    {
        switch (valor)
        {
            case null:
                json.WriteNullValue();
                break;
            case string texto:
                json.WriteStringValue(texto);
                break;
            case long inteiro:
                json.WriteNumberValue(inteiro);
                break;
            case bool booleano:
                json.WriteBooleanValue(booleano);
                break;
            case DateOnly data:
                json.WriteStringValue(data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                break;
            default:
                throw new InvalidOperationException("A planilha contém um tipo de valor não canônico.");
        }
    }

    private sealed class ComparadorLinha(AbaPlanilhaImportacao definicao) : IComparer<LinhaPlanilhaImportacaoV1>
    {
        private static readonly IReadOnlyDictionary<string, string[]> ChavesOrdenacao =
            new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["Lote"] = ["escopoConferencia", "codigoEscopo"],
                ["Vendas"] = ["vendaOrigemId"],
                ["Parcelas"] = ["vendaOrigemId", "numero", "parcelaOrigemId"],
                ["Recebimentos"] = ["vendaOrigemId", "ordemRegistro", "recebimentoOrigemId"],
                ["Alocacoes"] = ["recebimentoOrigemId", "ordem", "parcelaOrigemId"],
                ["Origens"] = ["abaOriginal", "linhaOriginal", "tipoRegistro"]
            };

        private readonly string[] _chaves = ChavesOrdenacao[definicao.Nome];

        public int Compare(LinhaPlanilhaImportacaoV1? x, LinhaPlanilhaImportacaoV1? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            foreach (var chave in _chaves)
            {
                var comparacao = CompararValores(
                    x.Campos.GetValueOrDefault(chave),
                    y.Campos.GetValueOrDefault(chave));
                if (comparacao != 0)
                {
                    return comparacao;
                }
            }

            foreach (var coluna in definicao.Colunas)
            {
                var comparacao = CompararValores(
                    x.Campos.GetValueOrDefault(coluna.Nome),
                    y.Campos.GetValueOrDefault(coluna.Nome));
                if (comparacao != 0)
                {
                    return comparacao;
                }
            }

            return 0;
        }

        private static int CompararValores(object? x, object? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            return (x, y) switch
            {
                (string textoX, string textoY) => StringComparer.Ordinal.Compare(textoX, textoY),
                (long inteiroX, long inteiroY) => inteiroX.CompareTo(inteiroY),
                (bool booleanoX, bool booleanoY) => booleanoX.CompareTo(booleanoY),
                (DateOnly dataX, DateOnly dataY) => dataX.CompareTo(dataY),
                _ => StringComparer.Ordinal.Compare(x.GetType().FullName, y.GetType().FullName)
            };
        }
    }

    private sealed class FluxoHashIncremental(IncrementalHash hash) : Stream
    {
        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => hash.AppendData(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer) => hash.AppendData(buffer);
    }
}
