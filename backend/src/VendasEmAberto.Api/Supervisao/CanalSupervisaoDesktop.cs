using System.Text.Json;
using Microsoft.Extensions.Hosting;

namespace VendasEmAberto.Api.Supervisao;

/// <summary>Protocolo privado entre o processo Tauri e a API desktop iniciada por ele.</summary>
public sealed class CanalSupervisaoDesktop(string nonce)
{
    public const int VersaoProtocolo = 1;

    public static async Task<CanalSupervisaoDesktop> LerInicioAsync(TextReader entrada)
    {
        var linha = await entrada.ReadLineAsync();
        if (linha is null)
        {
            throw new InvalidOperationException("O canal privado de supervisão foi fechado antes do início.");
        }

        try
        {
            using var documento = JsonDocument.Parse(linha);
            var raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object
                || !raiz.TryGetProperty("version", out var versao)
                || !versao.TryGetInt32(out var numeroVersao)
                || numeroVersao != VersaoProtocolo
                || !raiz.TryGetProperty("type", out var tipo)
                || tipo.ValueKind != JsonValueKind.String
                || tipo.GetString() != "start"
                || !raiz.TryGetProperty("nonce", out var valorNonce)
                || valorNonce.ValueKind != JsonValueKind.String)
            {
                throw new InvalidOperationException("A mensagem de início do protocolo de supervisão é inválida.");
            }

            var nonce = valorNonce.GetString();
            if (!NonceValido(nonce))
            {
                throw new InvalidOperationException("O nonce do protocolo de supervisão é inválido.");
            }

            return new CanalSupervisaoDesktop(nonce!);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("A mensagem de início do protocolo de supervisão é inválida.");
        }
    }

    public async Task PublicarProntidaoAsync(TextWriter saida)
    {
        var mensagem = JsonSerializer.Serialize(new
        {
            version = VersaoProtocolo,
            type = "ready",
            nonce
        });
        await saida.WriteLineAsync(mensagem);
        await saida.FlushAsync();
    }

    public async Task AguardarEncerramentoAsync(
        TextReader entrada,
        IHostApplicationLifetime tempoDeVida)
    {
        using var cancelamento = new CancellationTokenSource();
        using var registro = tempoDeVida.ApplicationStopping.Register(cancelamento.Cancel);

        try
        {
            var linha = await entrada.ReadLineAsync(cancelamento.Token);
            if (linha is null || MensagemEncerramentoValida(linha))
            {
                tempoDeVida.StopApplication();
                return;
            }

            // Mensagens inválidas ou de outra versão falham fechadas e nunca são ecoadas.
            tempoDeVida.StopApplication();
        }
        catch (OperationCanceledException) when (cancelamento.IsCancellationRequested)
        {
            // O host já está encerrando por outro motivo.
        }
    }

    private bool MensagemEncerramentoValida(string linha)
    {
        try
        {
            using var documento = JsonDocument.Parse(linha);
            var raiz = documento.RootElement;
            return raiz.ValueKind == JsonValueKind.Object
                && raiz.TryGetProperty("version", out var versao)
                && versao.TryGetInt32(out var numeroVersao)
                && numeroVersao == VersaoProtocolo
                && raiz.TryGetProperty("type", out var tipo)
                && tipo.ValueKind == JsonValueKind.String
                && tipo.GetString() == "shutdown"
                && raiz.TryGetProperty("nonce", out var valorNonce)
                && valorNonce.ValueKind == JsonValueKind.String
                && string.Equals(valorNonce.GetString(), nonce, StringComparison.Ordinal);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool NonceValido(string? valor)
    {
        if (valor is null || valor.Length != 44 || valor[^1] != '=')
        {
            return false;
        }

        try
        {
            var bytes = Convert.FromBase64String(valor);
            return bytes.Length == 32
                && string.Equals(Convert.ToBase64String(bytes), valor, StringComparison.Ordinal);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
