using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

namespace VendasEmAberto.IntegrationTests.Persistencia;

[TestClass]
public sealed class LeaseBancoSqliteTests
{
    [TestMethod]
    public void TentarAdquirir_NormalizaCaminhoELeaseFicaExclusivoAteLiberacao()
    {
        var diretorio = Path.Combine(Path.GetTempPath(), $"vendas-lease-path-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diretorio);
        var caminhoBanco = Path.Combine(diretorio, "vendas.sqlite");

        try
        {
            using var primeiro = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
            Assert.IsNotNull(primeiro);

            var aliasNormalizado = Path.Combine(diretorio, "pasta-inexistente", "..", "vendas.sqlite");
            Assert.IsNull(LeaseBancoSqlite.TentarAdquirir(aliasNormalizado));

            primeiro.Dispose();
            using var segundo = LeaseBancoSqlite.TentarAdquirir(aliasNormalizado);
            Assert.IsNotNull(segundo);
            Assert.IsFalse(File.Exists(caminhoBanco));
        }
        finally
        {
            Directory.Delete(diretorio, recursive: true);
        }
    }

    [TestMethod]
    public async Task HostAoEncerrarLiberacaoGracefulLiberaLease()
    {
        var diretorio = Path.Combine(Path.GetTempPath(), $"vendas-lease-host-shutdown-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diretorio);
        var caminhoBanco = Path.Combine(diretorio, "vendas.sqlite");
        HostApiFixture? fixture = null;

        try
        {
            fixture = await HostApiFixture.CriarAsync(caminhoBanco: caminhoBanco);
            Assert.IsNull(LeaseBancoSqlite.TentarAdquirir(caminhoBanco));

            await fixture.DisposeAsync();
            fixture = null;

            using var leaseLiberado = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
            Assert.IsNotNull(leaseLiberado);
        }
        finally
        {
            if (fixture is not null)
            {
                await fixture.DisposeAsync();
            }

            SqliteConnection.ClearAllPools();
            if (Directory.Exists(diretorio))
            {
                Directory.Delete(diretorio, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task ApiEmOutroProcesso_OcupaLeaseAteEncerrarELeasePodeSerReadquirido()
    {
        var diretorio = Path.Combine(Path.GetTempPath(), $"vendas-lease-process-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diretorio);
        var caminhoBanco = Path.Combine(diretorio, "vendas.sqlite");
        Process? processo = null;

        try
        {
            processo = await IniciarApiAteSaudeAsync(caminhoBanco);

            Assert.IsNull(LeaseBancoSqlite.TentarAdquirir(caminhoBanco));
            Assert.IsTrue(File.Exists(caminhoBanco));

            await EncerrarProcessoAsync(processo);
            processo = null;

            using var leaseLiberado = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
            Assert.IsNotNull(leaseLiberado);
        }
        finally
        {
            if (processo is not null)
            {
                await EncerrarProcessoAsync(processo);
            }

            SqliteConnection.ClearAllPools();
            if (Directory.Exists(diretorio))
            {
                Directory.Delete(diretorio, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task ApiComLeaseOcupado_EncerraSemCriarBanco()
    {
        var diretorio = Path.Combine(Path.GetTempPath(), $"vendas-lease-blocked-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diretorio);
        var caminhoBanco = Path.Combine(diretorio, "ainda-nao-criado.sqlite");
        Process? processo = null;

        try
        {
            using var leaseProprietario = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
            Assert.IsNotNull(leaseProprietario);

            processo = IniciarApi(caminhoBanco);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await processo.WaitForExitAsync(timeout.Token);

            Assert.AreNotEqual(0, processo.ExitCode);
            Assert.IsFalse(File.Exists(caminhoBanco));
        }
        finally
        {
            if (processo is not null)
            {
                await EncerrarProcessoAsync(processo);
            }

            SqliteConnection.ClearAllPools();
            if (Directory.Exists(diretorio))
            {
                Directory.Delete(diretorio, recursive: true);
            }
        }
    }

    [TestMethod]
    public async Task FalhaNoStartupDaApi_EncerraProcessoELiberaLeaseSemAlterarBancoAlheio()
    {
        var diretorio = Path.Combine(Path.GetTempPath(), $"vendas-lease-startup-failure-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diretorio);
        var caminhoBanco = Path.Combine(diretorio, "banco-alheio.sqlite");
        await CriarBancoAlheioAsync(caminhoBanco);
        var bytesOriginais = await File.ReadAllBytesAsync(caminhoBanco);
        Process? processo = null;

        try
        {
            processo = IniciarApi(caminhoBanco);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await processo.WaitForExitAsync(timeout.Token);

            Assert.AreNotEqual(0, processo.ExitCode);
            CollectionAssert.AreEqual(bytesOriginais, await File.ReadAllBytesAsync(caminhoBanco));
            using var leaseLiberado = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
            Assert.IsNotNull(leaseLiberado);
        }
        finally
        {
            if (processo is not null)
            {
                await EncerrarProcessoAsync(processo);
            }

            SqliteConnection.ClearAllPools();
            if (Directory.Exists(diretorio))
            {
                Directory.Delete(diretorio, recursive: true);
            }
        }
    }

    private static async Task<Process> IniciarApiAteSaudeAsync(string caminhoBanco)
    {
        var porta = ObterPortaLivre();
        var processo = IniciarApi(caminhoBanco, porta);
        using var cliente = new HttpClient { Timeout = TimeSpan.FromMilliseconds(500) };
        var url = $"http://127.0.0.1:{porta}/health";

        var limite = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < limite)
        {
            if (processo.HasExited)
            {
                var codigoSaida = processo.ExitCode;
                processo.Dispose();
                throw new InvalidOperationException(
                    $"A API de teste encerrou antes de ficar saudável (código {codigoSaida}).");
            }

            try
            {
                using var resposta = await cliente.GetAsync(url);
                if (resposta.IsSuccessStatusCode)
                {
                    return processo;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException)
            {
            }

            await Task.Delay(100);
        }

        await EncerrarProcessoAsync(processo);
        throw new TimeoutException("A API de teste não ficou saudável no tempo esperado.");
    }

    private static Process IniciarApi(string caminhoBanco, int? porta = null)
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
            WorkingDirectory = AppContext.BaseDirectory
        };
        inicio.ArgumentList.Add(caminhoApi);
        inicio.Environment["Backend__CaminhoBanco"] = caminhoBanco;
        inicio.Environment["Backend__SegredoLocal"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        inicio.Environment["Backend__Porta"] = (porta ?? ObterPortaLivre()).ToString(System.Globalization.CultureInfo.InvariantCulture);

        var processo = new Process { StartInfo = inicio };
        if (!processo.Start())
        {
            processo.Dispose();
            throw new InvalidOperationException("Não foi possível iniciar a API sintética.");
        }

        return processo;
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
        finally
        {
            processo.Dispose();
        }
    }

    private static async Task CriarBancoAlheioAsync(string caminho)
    {
        await using var conexao = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = caminho,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString());
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = "CREATE TABLE TabelaAlheia (Id INTEGER PRIMARY KEY, Conteudo TEXT NOT NULL);";
        await comando.ExecuteNonQueryAsync();
    }
}
