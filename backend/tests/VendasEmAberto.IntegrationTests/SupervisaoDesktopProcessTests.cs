using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

namespace VendasEmAberto.IntegrationTests;

[TestClass]
public sealed class SupervisaoDesktopProcessTests
{
    [TestMethod]
    [DataRow("{\"version\":2,\"type\":\"start\",\"nonce\":\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=\"}")]
    [DataRow("{\"version\":1,\"type\":\"start\",\"nonce\":\"invalido\"}")]
    public async Task AtivacaoDesktopComVersaoOuNonceInvalido_NaoPublicaProntidaoNemMantemLease(string inicioInvalido)
    {
        var diretorio = Path.Combine(Path.GetTempPath(), $"vendas-desktop-invalid-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diretorio);
        var caminhoBanco = Path.Combine(diretorio, "vendas.sqlite");
        using var processo = IniciarApiDesktop(caminhoBanco);

        try
        {
            await processo.StandardInput.WriteLineAsync(inicioInvalido);
            await processo.StandardInput.FlushAsync();
            await processo.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
            var saida = await processo.StandardOutput.ReadToEndAsync();

            Assert.AreNotEqual(0, processo.ExitCode);
            Assert.IsFalse(saida.Contains("\"type\":\"ready\"", StringComparison.Ordinal));
            Assert.IsFalse(File.Exists(caminhoBanco));
            using var leaseLiberado = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
            Assert.IsNotNull(leaseLiberado);
        }
        finally
        {
            await EncerrarProcessoAsync(processo);
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(diretorio))
            {
                Directory.Delete(diretorio, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task Desktop_NaoPublicaProntidaoAntesDoHandshakeEApplicationStarted_EofEncerraELiberaLease()
    {
        var diretorio = Path.Combine(Path.GetTempPath(), $"vendas-desktop-ready-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diretorio);
        var caminhoBanco = Path.Combine(diretorio, "vendas.sqlite");
        var porta = ObterPortaLivre();
        using var processo = IniciarApiDesktop(caminhoBanco, porta);
        var tarefaProntidao = LerProntidaoAsync(processo.StandardOutput);

        try
        {
            await Task.Delay(400);
            Assert.IsFalse(processo.HasExited);
            Assert.IsFalse(File.Exists(caminhoBanco));
            Assert.IsFalse(tarefaProntidao.IsCompleted, "A API não deve publicar ready antes do handshake e do startup.");

            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            await processo.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new
            {
                version = 1,
                type = "start",
                nonce
            }));
            await processo.StandardInput.FlushAsync();

            var marcador = await tarefaProntidao
                .WaitAsync(TimeSpan.FromSeconds(20));
            Assert.AreEqual(1, marcador.GetProperty("version").GetInt32());
            Assert.AreEqual("ready", marcador.GetProperty("type").GetString());
            Assert.AreEqual(nonce, marcador.GetProperty("nonce").GetString());
            Assert.IsTrue(File.Exists(caminhoBanco));

            using (var cliente = new HttpClient { Timeout = TimeSpan.FromSeconds(2) })
            using (var resposta = await cliente.GetAsync($"http://127.0.0.1:{porta}/health"))
            {
                Assert.AreEqual(HttpStatusCode.OK, resposta.StatusCode);
            }

            processo.StandardInput.Close();
            await processo.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            Assert.AreEqual(0, processo.ExitCode);

            using var leaseLiberado = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
            Assert.IsNotNull(leaseLiberado);
        }
        finally
        {
            await EncerrarProcessoAsync(processo);
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(diretorio))
            {
                Directory.Delete(diretorio, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task Desktop_ShutdownValidoEncerraELiberaLease()
    {
        var diretorio = Path.Combine(Path.GetTempPath(), $"vendas-desktop-shutdown-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diretorio);
        var caminhoBanco = Path.Combine(diretorio, "vendas.sqlite");
        using var processo = IniciarApiDesktop(caminhoBanco);

        try
        {
            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            await processo.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new
            {
                version = 1,
                type = "start",
                nonce
            }));
            await processo.StandardInput.FlushAsync();
            var marcador = await LerProntidaoAsync(processo.StandardOutput)
                .WaitAsync(TimeSpan.FromSeconds(20));
            Assert.AreEqual(nonce, marcador.GetProperty("nonce").GetString());

            await processo.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new
            {
                version = 1,
                type = "shutdown",
                nonce
            }));
            await processo.StandardInput.FlushAsync();
            await processo.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));

            Assert.AreEqual(0, processo.ExitCode);
            using var leaseLiberado = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
            Assert.IsNotNull(leaseLiberado);
        }
        finally
        {
            await EncerrarProcessoAsync(processo);
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(diretorio))
            {
                Directory.Delete(diretorio, recursive: true);
            }
        }
    }

    private static Process IniciarApiDesktop(string caminhoBanco, int? porta = null)
    {
        var caminhoApi = Path.Combine(AppContext.BaseDirectory, "VendasEmAberto.Api.dll");
        if (!File.Exists(caminhoApi))
        {
            throw new FileNotFoundException("O assembly da API não foi encontrado no diretório dos testes.");
        }

        var inicio = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory
        };
        inicio.ArgumentList.Add(caminhoApi);
        inicio.Environment["Backend__CaminhoBanco"] = caminhoBanco;
        inicio.Environment["Backend__SegredoLocal"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        inicio.Environment["Backend__Porta"] = (porta ?? ObterPortaLivre()).ToString(System.Globalization.CultureInfo.InvariantCulture);
        inicio.Environment["Backend__ModoDesktop"] = "true";
        inicio.Environment.Remove("Backend__ModoAvaliacao");

        var processo = new Process { StartInfo = inicio };
        if (!processo.Start())
        {
            processo.Dispose();
            throw new InvalidOperationException("Não foi possível iniciar a API desktop sintética.");
        }

        _ = processo.StandardError.ReadToEndAsync();
        return processo;
    }

    private static async Task<JsonElement> LerProntidaoAsync(StreamReader saida)
    {
        while (true)
        {
            var linha = await saida.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(20));
            if (linha is null)
            {
                throw new InvalidOperationException("A API encerrou antes do marcador de prontidão.");
            }

            try
            {
                using var documento = JsonDocument.Parse(linha);
                var raiz = documento.RootElement;
                if (raiz.ValueKind == JsonValueKind.Object
                    && raiz.TryGetProperty("type", out var tipo)
                    && tipo.GetString() == "ready")
                {
                    return raiz.Clone();
                }
            }
            catch (JsonException)
            {
                // Linhas de diagnóstico do host não fazem parte do protocolo privado.
            }
        }
    }

    private static int ObterPortaLivre()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task EncerrarProcessoAsync(Process processo)
    {
        try
        {
            if (!processo.HasExited)
            {
                processo.Kill(entireProcessTree: true);
                await processo.WaitForExitAsync();
            }
        }
        catch (InvalidOperationException)
        {
        }
    }
}
