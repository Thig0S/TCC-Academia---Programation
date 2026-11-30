using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace VendasEmAberto.Infraestrutura.Importacao;

public static class CanonicalizadorPlanilhaImportacaoV2
{
    public static string CalcularDigest(PlanilhaImportacaoV2 planilha)
    {
        ArgumentNullException.ThrowIfNull(planilha);
        using var fluxo = new MemoryStream();
        using (var json = new Utf8JsonWriter(fluxo))
        {
            json.WriteStartObject();
            json.WriteString("versaoCanonicalizacao", "1");
            json.WriteString("versaoFormato", ContratoPlanilhaImportacaoV2.Versao);
            json.WriteStartArray("abas");
            foreach (var definicao in ContratoPlanilhaImportacaoV2.Abas)
            {
                json.WriteStartObject();
                json.WriteString("nome", definicao.Nome);
                json.WriteStartArray("linhas");
                var linhas = planilha.Abas.GetValueOrDefault(definicao.Nome) ?? [];
                foreach (var linha in linhas.Select(item => (Linha: item, Canonica: SerializarLinha(item, definicao)))
                             .OrderBy(item => item.Canonica, StringComparer.Ordinal))
                {
                    json.WriteRawValue(linha.Canonica, skipInputValidation: false);
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Convert.ToHexStringLower(SHA256.HashData(fluxo.ToArray()));
    }

    private static string SerializarLinha(LinhaPlanilhaImportacaoV1 linha, AbaPlanilhaImportacao definicao)
    {
        using var fluxo = new MemoryStream();
        using (var json = new Utf8JsonWriter(fluxo))
        {
            json.WriteStartObject();
            foreach (var coluna in definicao.Colunas)
            {
                json.WritePropertyName(coluna.Nome);
                var valor = linha.Campos.GetValueOrDefault(coluna.Nome);
                switch (valor)
                {
                    case null: json.WriteNullValue(); break;
                    case string texto: json.WriteStringValue(texto); break;
                    case long inteiro: json.WriteNumberValue(inteiro); break;
                    case int inteiro: json.WriteNumberValue(inteiro); break;
                    case bool booleano: json.WriteBooleanValue(booleano); break;
                    case DateOnly data: json.WriteStringValue(data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); break;
                    default: throw new InvalidOperationException("Valor fora do domínio canônico v2.");
                }
            }

            json.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(fluxo.ToArray());
    }
}
