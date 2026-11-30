using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.Data.Sqlite;
using VendasEmAberto.Aplicacao.Persistencia;
using VendasEmAberto.Infraestrutura.Importacao;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;
using VendasEmAberto.IntegrationTests.Persistencia;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
[DoNotParallelize]
public sealed class ExecutorImportadorProcessTests
{
    private readonly ArmazenamentoVendasSqlite _armazenamento = new();
    private readonly BackupBancoSqlite _backup = new();
    private string _diretorioTemporario = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-importador-cli-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_diretorioTemporario);
    }

    [TestCleanup]
    public void LimparFixture()
    {
        if (Directory.Exists(_diretorioTemporario))
        {
            Directory.Delete(_diretorioTemporario, recursive: true);
        }
    }

    [TestMethod]
    public void CriarPlanilhaSinteticaParaE2eLocal()
    {
        var caminhoConfigurado = Environment.GetEnvironmentVariable("VENDAS_E2E_FIXTURE_PATH");
        var caminho = string.IsNullOrWhiteSpace(caminhoConfigurado)
            ? Path.Combine(_diretorioTemporario, "fixture-e2e-sintetica.xlsx")
            : caminhoConfigurado;
        Assert.IsTrue(Path.IsPathFullyQualified(caminho));
        Assert.IsFalse(File.Exists(caminho));

        CriarPlanilhaAplicavelNoCaminho(caminho);

        Assert.IsTrue(File.Exists(caminho));
        Assert.IsTrue(new FileInfo(caminho).Length > 0);
    }

    [TestMethod]
    public async Task Cli_ModeloValidarPreviaBackupERespostasDeErroSaoSeguras()
    {
        var modelo = Path.Combine(_diretorioTemporario, "modelo-sintetico.xlsx");
        var resultadoModelo = await ExecutarCliAsync("modelo", modelo);
        Assert.AreEqual(0, resultadoModelo.CodigoSaida, resultadoModelo.SaidaCompleta);
        Assert.IsTrue(File.Exists(modelo));
        Assert.IsFalse(resultadoModelo.SaidaCompleta.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));

        var sobrescrita = await ExecutarCliAsync("modelo", modelo);
        Assert.AreEqual(3, sobrescrita.CodigoSaida, sobrescrita.SaidaCompleta);

        var planilha = CriarPlanilhaSintetica("planilha-valida.xlsx");
        var validacao = await ExecutarCliAsync("validar", planilha);
        Assert.AreEqual(0, validacao.CodigoSaida, validacao.SaidaCompleta);
        StringAssert.Contains(validacao.Saida, "válida");

        var previa = await ExecutarCliAsync("previa", planilha);
        Assert.AreEqual(0, previa.CodigoSaida, previa.SaidaCompleta);
        StringAssert.Contains(previa.Saida, "LoteId: lote-sintetico-001");
        StringAssert.Contains(previa.Saida, "Digest SHA-256:");
        StringAssert.Contains(previa.Saida, "Status/Ativo");
        StringAssert.Contains(previa.Saida, "Aviso: completude-original-depende-de-conferencia-humana");
        Assert.AreEqual(7, Regex.Matches(previa.Saida, @"(?m)^(Global|Aba|Status)/.*: vendas=").Count);
        Assert.IsFalse(previa.SaidaCompleta.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(0, Directory.GetFiles(_diretorioTemporario, "*.sqlite").Length);

        var arquivoInvalido = Path.Combine(_diretorioTemporario, "invalido.xlsx");
        const string marcadorPrivadoSintetico = "NAO-EXIBIR-MARCADOR-SINTETICO";
        await File.WriteAllTextAsync(arquivoInvalido, marcadorPrivadoSintetico);
        var erroValidacao = await ExecutarCliAsync("validar", arquivoInvalido);
        Assert.AreEqual(2, erroValidacao.CodigoSaida, erroValidacao.SaidaCompleta);
        Assert.IsFalse(erroValidacao.SaidaCompleta.Contains(marcadorPrivadoSintetico, StringComparison.Ordinal));
        Assert.IsFalse(erroValidacao.SaidaCompleta.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));

        var banco = Path.Combine(_diretorioTemporario, "origem.sqlite");
        await InicializarBancoAsync(banco);
        var destinoBackup = Path.Combine(_diretorioTemporario, "backup-cli.sqlite");
        var backupCli = await ExecutarCliAsync("backup", banco, destinoBackup);
        Assert.AreEqual(0, backupCli.CodigoSaida, backupCli.SaidaCompleta);
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado, (await _backup.VerificarAsync(destinoBackup)).Codigo);
        Assert.IsFalse(backupCli.SaidaCompleta.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task Cli_PrepararOriginalCriaPacotePrivadoCompletoSemAprovarOuAbrirBanco()
    {
        var fonte = FixturePlanilhaOriginalSintetica.Criar(Path.Combine(_diretorioTemporario, "fonte-original-sintetica.xlsx"));
        var bytesFonte = await File.ReadAllBytesAsync(fonte);
        var hashFonte = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytesFonte));
        var destino = Path.Combine(_diretorioTemporario, "pacote-sintetico");

        var resultado = await ExecutarCliAsync("preparar-original", fonte, destino, "2026-11-30");

        Assert.AreEqual(0, resultado.CodigoSaida, resultado.SaidaCompleta);
        StringAssert.Contains(resultado.Saida, "nenhuma seleção foi aprovada");
        StringAssert.Contains(resultado.Saida, $"Hash SHA-256 da cópia: {hashFonte}");
        Assert.IsFalse(resultado.SaidaCompleta.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(resultado.SaidaCompleta.Contains("Cliente Sintético", StringComparison.Ordinal));
        CollectionAssert.AreEqual(bytesFonte, await File.ReadAllBytesAsync(fonte));
        CollectionAssert.AreEqual(bytesFonte, await File.ReadAllBytesAsync(Path.Combine(destino, "fonte.xlsx")));
        Assert.IsTrue(File.Exists(Path.Combine(destino, "trabalho.xlsx")));
        Assert.IsTrue(File.Exists(Path.Combine(destino, "manifesto.json")));
        Assert.IsFalse(Directory.EnumerateFiles(destino, "*.sqlite", SearchOption.AllDirectories).Any());
        Assert.IsFalse(Directory.EnumerateFiles(destino, "*.db", SearchOption.AllDirectories).Any());

        using (var documento = SpreadsheetDocument.Open(Path.Combine(destino, "trabalho.xlsx"), isEditable: false))
        {
            var workbook = documento.WorkbookPart!.Workbook!;
            CollectionAssert.AreEqual(
                new[] { "Controle", "Candidatos", "Vendas", "Parcelas", "Recebimentos", "Alocacoes", "Linhas", "Vinculos" },
                workbook.Sheets!.Elements<Sheet>().Select(sheet => sheet.Name!.Value).ToArray());
            Assert.IsFalse(documento.WorkbookPart.WorksheetParts.SelectMany(part => part.Worksheet!.Descendants<Cell>())
                .Any(cell => cell.CellFormula is not null));
            var nomes = workbook.Sheets.Elements<Sheet>().ToDictionary(sheet => sheet.Name!.Value!, sheet => sheet.Id!.Value!);
            var linhas = ((WorksheetPart)documento.WorkbookPart.GetPartById(nomes["Linhas"])).Worksheet!.GetFirstChild<SheetData>()!;
            Assert.IsTrue(linhas.Elements<Row>().Any(row => row.Elements<Cell>().Any(cell => cell.InlineString?.InnerText.Contains("PAGO 100,00", StringComparison.Ordinal) == true)));
        }

        var manifesto = await File.ReadAllTextAsync(Path.Combine(destino, "manifesto.json"));
        StringAssert.Contains(manifesto, "trabalho-v1");
        StringAssert.Contains(manifesto, hashFonte);
        StringAssert.Contains(manifesto, "Revisar");
        Assert.IsFalse(manifesto.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(0, Directory.GetFiles(_diretorioTemporario, "*.sqlite").Length);
        Assert.AreEqual(0, Directory.GetFiles(_diretorioTemporario, ".pacote-sintetico.*.tmp", SearchOption.TopDirectoryOnly).Length);
    }

    [TestMethod]
    public async Task Cli_PrepararOriginalRecusaDataCaminhosColisaoEArquivoInvalidoSemPacoteParcial()
    {
        var fonte = FixturePlanilhaOriginalSintetica.Criar(Path.Combine(_diretorioTemporario, "fonte-sintetica.xlsx"));
        var destino = Path.Combine(_diretorioTemporario, "pacote-colisao");
        Directory.CreateDirectory(destino);
        await File.WriteAllTextAsync(Path.Combine(destino, "nao-apagar.txt"), "sintético preservado");

        var dataInvalida = await ExecutarCliAsync("preparar-original", fonte, Path.Combine(_diretorioTemporario, "pacote-data"), "30/11/2026");
        Assert.AreEqual(2, dataInvalida.CodigoSaida, dataInvalida.SaidaCompleta);
        Assert.IsFalse(Directory.Exists(Path.Combine(_diretorioTemporario, "pacote-data")));

        var caminhoRelativo = await ExecutarCliAsync("preparar-original", "fonte-sintetica.xlsx", Path.Combine(_diretorioTemporario, "pacote-relativo"), "2026-11-30");
        Assert.AreEqual(2, caminhoRelativo.CodigoSaida, caminhoRelativo.SaidaCompleta);
        Assert.IsFalse(Directory.Exists(Path.Combine(_diretorioTemporario, "pacote-relativo")));

        var colisao = await ExecutarCliAsync("preparar-original", fonte, destino, "2026-11-30");
        Assert.AreEqual(3, colisao.CodigoSaida, colisao.SaidaCompleta);
        Assert.AreEqual("sintético preservado", await File.ReadAllTextAsync(Path.Combine(destino, "nao-apagar.txt")));

        var fonteInvalida = Path.Combine(_diretorioTemporario, "fonte-invalida.xlsx");
        await File.WriteAllTextAsync(fonteInvalida, "CANARIO PRIVADO SINTETICO");
        var rejeitada = await ExecutarCliAsync("preparar-original", fonteInvalida, Path.Combine(_diretorioTemporario, "pacote-invalido"), "2026-11-30");
        Assert.AreEqual(4, rejeitada.CodigoSaida, rejeitada.SaidaCompleta);
        Assert.IsFalse(rejeitada.SaidaCompleta.Contains("CANARIO PRIVADO SINTETICO", StringComparison.Ordinal));
        Assert.IsFalse(Directory.Exists(Path.Combine(_diretorioTemporario, "pacote-invalido")));
        Assert.AreEqual(0, Directory.GetFiles(_diretorioTemporario, ".pacote-*.*.tmp", SearchOption.TopDirectoryOnly).Length);
    }

    [TestMethod]
    public async Task Cli_ExportarSelecaoExigeRevisaoEContinuaSemAcessoAoBanco()
    {
        var fonte = FixturePlanilhaOriginalSintetica.Criar(Path.Combine(_diretorioTemporario, "fonte-exportacao-sintetica.xlsx"));
        var pacote = Path.Combine(_diretorioTemporario, "pacote-exportacao");
        var preparar = await ExecutarCliAsync("preparar-original", fonte, pacote, "2026-11-30");
        Assert.AreEqual(0, preparar.CodigoSaida, preparar.SaidaCompleta);

        var destino = Path.Combine(_diretorioTemporario, "exportacao-pendente");
        var exportar = await ExecutarCliAsync("exportar-selecao", pacote, destino);

        Assert.AreEqual(2, exportar.CodigoSaida, exportar.SaidaCompleta);
        StringAssert.Contains(exportar.SaidaCompleta, "Seleção incompleta");
        Assert.IsFalse(Directory.Exists(destino));
        Assert.IsFalse(exportar.SaidaCompleta.Contains("Cliente Sintético", StringComparison.Ordinal));
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.sqlite", SearchOption.AllDirectories).Any());
        Assert.IsFalse(Directory.EnumerateFiles(_diretorioTemporario, "*.db", SearchOption.AllDirectories).Any());
    }

    [TestMethod]
    public async Task Cli_ModeloV2EPreviaVersionadaRecusamModeloSemVersaoDeLote()
    {
        var modelo = Path.Combine(_diretorioTemporario, "modelo-v2-sintetico.xlsx");
        var gerar = await ExecutarCliAsync("modelo-v2", modelo);
        Assert.AreEqual(0, gerar.CodigoSaida, gerar.SaidaCompleta);
        var leitura = LeitorPlanilhaImportacaoV2.Ler(modelo);
        Assert.IsFalse(leitura.Sucesso);
        CollectionAssert.Contains(leitura.Erros.Select(erro => erro.Codigo).ToArray(), "versao-ausente");

        var previa = await ExecutarCliAsync("previa", modelo);
        Assert.AreEqual(2, previa.CodigoSaida);
        StringAssert.Contains(previa.SaidaCompleta, "versao-ausente");
        Assert.IsFalse(previa.SaidaCompleta.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task Cli_AplicarRejeitaManifestoRelativoAntesDeAcessarArquivos()
    {
        var banco = Path.Combine(_diretorioTemporario, "banco-nao-criado.sqlite");
        var resultado = await ExecutarCliAsync(
            "aplicar", Path.Combine(_diretorioTemporario, "planilha-ausente.xlsx"), banco,
            Path.Combine(_diretorioTemporario, "backup-ausente.sqlite"), "lote-sintetico", new string('a', 64), "0",
            "--manifesto", "manifesto.json");

        Assert.AreEqual(2, resultado.CodigoSaida, resultado.SaidaCompleta);
        StringAssert.Contains(resultado.SaidaCompleta, "--manifesto seguido de caminho absoluto");
        Assert.IsFalse(File.Exists(banco));
        Assert.IsFalse(resultado.SaidaCompleta.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task Cli_AplicarExigeCaminhosAbsolutosERecusaConteudoAlteradoAposPrevia()
    {
        var planilha = CriarPlanilhaAplicavel("planilha-alterada.xlsx");
        var digest = LerDigest(await ExecutarCliAsync("previa", planilha));
        Assert.AreEqual(
            CriadorPreviaPlanilhaImportacaoV1.Criar(LeitorPlanilhaImportacaoV1.Ler(planilha).Planilha!).DigestSha256,
            digest,
            "Digest obtido pelo processo CLI deve corresponder à prévia calculada no teste.");
        const string loteId = "lote-sintetico-quatro-origens";
        var backup = Path.Combine(_diretorioTemporario, "backup-inexistente.sqlite");
        var bancoAusente = Path.Combine(_diretorioTemporario, "banco-ainda-ausente.sqlite");

        var destinoAusente = await ExecutarCliAsync(
            "aplicar", planilha, bancoAusente, backup, loteId, digest, "0");
        Assert.AreEqual(4, destinoAusente.CodigoSaida, destinoAusente.SaidaCompleta);

        var destinoRelativo = await ExecutarCliAsync(
            "aplicar", planilha, "banco-relativo.sqlite", backup, loteId, digest, "0");
        Assert.AreEqual(2, destinoRelativo.CodigoSaida, destinoRelativo.SaidaCompleta);

        await InicializarBancoAsync(bancoAusente);
        await CriarBackupAsync(bancoAusente, backup);
        LeitorPlanilhaImportacaoV1Tests.AtualizarCelulaTexto(
            planilha,
            "Vendas",
            "B2",
            "Cliente alterado sintético depois da prévia");

        var conteudoAlterado = await ExecutarCliAsync(
            "aplicar", planilha, bancoAusente, backup, loteId, digest, "0");
        Assert.AreEqual(2, conteudoAlterado.CodigoSaida, conteudoAlterado.SaidaCompleta);
        Assert.IsFalse(conteudoAlterado.SaidaCompleta.Contains("Cliente alterado", StringComparison.Ordinal));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            bancoAusente,
            "SELECT COUNT(*) FROM Vendas;"));
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            bancoAusente,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
    }

    [TestMethod]
    public async Task Cli_AplicarJaAplicadoConsultarLoteEIndeterminadoSemRepetirCarga()
    {
        var planilha = CriarPlanilhaAplicavel("planilha-aplicar.xlsx");
        var digest = LerDigest(await ExecutarCliAsync("previa", planilha));
        Assert.AreEqual(
            CriadorPreviaPlanilhaImportacaoV1.Criar(LeitorPlanilhaImportacaoV1.Ler(planilha).Planilha!).DigestSha256,
            digest,
            "Digest obtido pelo processo CLI deve corresponder à prévia calculada no teste.");
        const string loteId = "lote-sintetico-quatro-origens";
        var banco = Path.Combine(_diretorioTemporario, "banco-aplicar.sqlite");
        var backup = Path.Combine(_diretorioTemporario, "backup-aplicar.sqlite");
        await InicializarBancoAsync(banco);
        await CriarBackupAsync(banco, backup);

        var argumentos = new[] { "aplicar", planilha, banco, backup, loteId, digest, "0" };
        var revisaoObsoleta = await ExecutarCliAsync(
            "aplicar", planilha, banco, backup, loteId, digest, "1");
        Assert.AreEqual(3, revisaoObsoleta.CodigoSaida, revisaoObsoleta.SaidaCompleta);
        Assert.AreEqual(0L, await ConsultarEscalarAsync(
            banco,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));

        var aplicacao = await ExecutarCliAsync(argumentos);
        Assert.AreEqual(0, aplicacao.CodigoSaida, aplicacao.SaidaCompleta);
        StringAssert.Contains(aplicacao.Saida, "Lote aplicado");
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            banco,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));

        File.Delete(backup);
        var replay = await ExecutarCliAsync(argumentos);
        Assert.AreEqual(0, replay.CodigoSaida, replay.SaidaCompleta);
        StringAssert.Contains(replay.Saida, "Lote já aplicado");
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            banco,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));

        var consulta = await ExecutarCliAsync("consultar-lote", banco, loteId);
        Assert.AreEqual(0, consulta.CodigoSaida, consulta.SaidaCompleta);
        StringAssert.Contains(consulta.Saida, $"Digest SHA-256: {digest}");
        StringAssert.Contains(consulta.Saida, "Revisão confirmada: 1");
        StringAssert.Contains(consulta.Saida, "Global/GLOBAL");
        Assert.IsFalse(consulta.SaidaCompleta.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));

        var naoEncontrado = await ExecutarCliAsync("consultar-lote", banco, "lote-sintetico-ausente");
        Assert.AreEqual(2, naoEncontrado.CodigoSaida, naoEncontrado.SaidaCompleta);

        var bancoIndeterminado = Path.Combine(_diretorioTemporario, "banco-indeterminado.sqlite");
        var backupIndeterminado = Path.Combine(_diretorioTemporario, "backup-indeterminado.sqlite");
        await InicializarBancoAsync(bancoIndeterminado);
        await CriarBackupAsync(bancoIndeterminado, backupIndeterminado);
        var resultadoIncerto = await ExecutarCliAsync(
            argumentos,
            usarHarnessConfirmacaoIndeterminada: true,
            bancoIndeterminado,
            backupIndeterminado);
        Assert.AreEqual(5, resultadoIncerto.CodigoSaida, resultadoIncerto.SaidaCompleta);
        StringAssert.Contains(resultadoIncerto.Erro, "Resultado indeterminado");
        StringAssert.Contains(resultadoIncerto.Erro, "não repita");

        var consultaAposPerda = await ExecutarCliAsync("consultar-lote", bancoIndeterminado, loteId);
        Assert.AreEqual(0, consultaAposPerda.CodigoSaida, consultaAposPerda.SaidaCompleta);
        StringAssert.Contains(consultaAposPerda.Saida, $"Digest SHA-256: {digest}");
        Assert.AreEqual(1L, await ConsultarEscalarAsync(
            bancoIndeterminado,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));
    }

    [TestMethod]
    public async Task Cli_RestaurarExigeConfirmacaoDoDestinoEConservaSalvaguarda()
    {
        var origem = Path.Combine(_diretorioTemporario, "origem-restaurar.sqlite");
        var destino = Path.Combine(_diretorioTemporario, "destino-restaurar.sqlite");
        var backup = Path.Combine(_diretorioTemporario, "backup-restaurar.sqlite");
        await InicializarBancoAsync(origem);
        await InicializarBancoAsync(destino);
        await ExecutarAsync(
            destino,
            "UPDATE EstadoArmazenamento SET Revisao = 7 WHERE Id = 1;");
        await CriarBackupAsync(origem, backup);

        var semConfirmacaoExata = await ExecutarCliAsync(
            "restaurar", backup, destino, "--confirmar-destino", Path.Combine(_diretorioTemporario, "outro.sqlite"));
        Assert.AreEqual(2, semConfirmacaoExata.CodigoSaida, semConfirmacaoExata.SaidaCompleta);
        Assert.AreEqual(7L, await ConsultarEscalarAsync(
            destino,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;"));

        var restauracao = await ExecutarCliAsync(
            "restaurar", backup, destino, "--confirmar-destino", destino);
        Assert.AreEqual(0, restauracao.CodigoSaida, restauracao.SaidaCompleta);
        StringAssert.Contains(restauracao.Saida, "salvaguarda");
        var revisaoRestaurada = await ConsultarEscalarAsync(
            destino,
            "SELECT Revisao FROM EstadoArmazenamento WHERE Id = 1;");
        Assert.AreEqual(0L, revisaoRestaurada);
        var nomeSalvaguarda = Regex.Match(restauracao.Saida, @"Salvaguarda: ([^\r\n]+)");
        Assert.IsTrue(nomeSalvaguarda.Success, restauracao.Saida);
        Assert.IsTrue(File.Exists(Path.Combine(_diretorioTemporario, nomeSalvaguarda.Groups[1].Value)));
        Assert.AreEqual(CodigoResultadoBackupSqlite.Verificado,
            (await _backup.VerificarAsync(Path.Combine(_diretorioTemporario, nomeSalvaguarda.Groups[1].Value))).Codigo);
        Assert.IsFalse(restauracao.SaidaCompleta.Contains(_diretorioTemporario, StringComparison.OrdinalIgnoreCase));
    }

    private string CriarPlanilhaSintetica(string nome) =>
        LeitorPlanilhaImportacaoV1Tests.CriarArquivoSinteticoNoCaminho(
            Path.Combine(_diretorioTemporario, nome));

    private string CriarPlanilhaAplicavel(string nome)
    {
        var caminho = Path.Combine(_diretorioTemporario, nome);
        CriarPlanilhaAplicavelNoCaminho(caminho);
        return caminho;
    }

    private static void CriarPlanilhaAplicavelNoCaminho(string caminho)
    {
        GeradorModeloPlanilhaImportacao.Gerar(caminho);
        var planilha = AplicadorLoteImportacaoSqliteTests.CriarPlanilhaSintetica();
        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbook = documento.WorkbookPart!.Workbook!;

        foreach (var definicao in ContratoPlanilhaImportacaoV1.Abas)
        {
            var aba = workbook.Sheets!.Elements<Sheet>().Single(sheet => sheet.Name == definicao.Nome);
            var idParte = aba.Id?.Value ?? throw new AssertFailedException("Parte da planilha sem identificador.");
            var parte = (WorksheetPart)documento.WorkbookPart.GetPartById(idParte);
            var worksheet = parte.Worksheet!;
            var dados = worksheet.GetFirstChild<SheetData>()!;
            var indiceLinha = 2U;

            foreach (var linhaFonte in planilha.Abas[definicao.Nome])
            {
                var linha = new Row { RowIndex = indiceLinha };
                for (var indiceColuna = 0; indiceColuna < definicao.Colunas.Count; indiceColuna++)
                {
                    var coluna = definicao.Colunas[indiceColuna];
                    var valor = linhaFonte.Campos[coluna.Nome];
                    if (valor is null)
                    {
                        continue;
                    }

                    linha.AppendChild(CriarCelula(indiceLinha, indiceColuna, coluna.TipoValor, valor));
                }

                dados.AppendChild(linha);
                indiceLinha++;
            }

            worksheet.Save();
        }

        workbook.Save();
    }

    private static Cell CriarCelula(
        uint indiceLinha,
        int indiceColuna,
        TipoValorPlanilhaImportacaoV1 tipo,
        object valor)
    {
        var texto = tipo switch
        {
            TipoValorPlanilhaImportacaoV1.Inteiro => Convert.ToString(valor, CultureInfo.InvariantCulture)!,
            TipoValorPlanilhaImportacaoV1.Booleano => (bool)valor ? "true" : "false",
            TipoValorPlanilhaImportacaoV1.DataIso => ((DateOnly)valor).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => (string)valor
        };
        var referencia = $"{NomeColuna(indiceColuna)}{indiceLinha.ToString(CultureInfo.InvariantCulture)}";
        return tipo == TipoValorPlanilhaImportacaoV1.Inteiro
            ? new Cell
            {
                CellReference = referencia,
                DataType = CellValues.Number,
                CellValue = new CellValue(texto)
            }
            : new Cell
            {
                CellReference = referencia,
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(texto))
            };
    }

    private static string NomeColuna(int indiceZeroBased)
    {
        var numero = indiceZeroBased + 1;
        var nome = string.Empty;
        while (numero > 0)
        {
            var resto = (numero - 1) % 26;
            nome = (char)('A' + resto) + nome;
            numero = (numero - 1) / 26;
        }

        return nome;
    }

    private async Task InicializarBancoAsync(string caminho)
    {
        var resultado = await _armazenamento.InicializarAsync(caminho);
        Assert.IsInstanceOfType<ResultadoOperacaoArmazenamento.Sucesso>(resultado);
    }

    private async Task CriarBackupAsync(string origem, string destino)
    {
        var resultado = await _backup.CriarAsync(origem, destino);
        Assert.AreEqual(CodigoResultadoBackupSqlite.Criado, resultado.Codigo);
    }

    private static async Task<long> ConsultarEscalarAsync(string banco, string sql)
    {
        await using var conexao = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = banco,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return Convert.ToInt64(await comando.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private static async Task ExecutarAsync(string banco, string sql)
    {
        await using var conexao = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = banco,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false
        }.ToString());
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        await comando.ExecuteNonQueryAsync();
    }

    private static string LerDigest(ProcessResult resultado)
    {
        Assert.AreEqual(0, resultado.CodigoSaida, resultado.SaidaCompleta);
        var correspondencia = Regex.Match(resultado.Saida, @"Digest SHA-256: ([A-Fa-f0-9]{64})");
        Assert.IsTrue(correspondencia.Success, resultado.SaidaCompleta);
        return correspondencia.Groups[1].Value;
    }

    private async Task<ProcessResult> ExecutarCliAsync(
        params string[] argumentos) =>
        await ExecutarCliAsync(argumentos, usarHarnessConfirmacaoIndeterminada: false);

    private async Task<ProcessResult> ExecutarCliAsync(
        string[] argumentos,
        bool usarHarnessConfirmacaoIndeterminada,
        string? bancoSubstituto = null,
        string? backupSubstituto = null)
    {
        var raiz = ObterRaizRepositorio();
        var projeto = usarHarnessConfirmacaoIndeterminada
            ? Path.Combine(
                raiz,
                "backend",
                "tests",
                "VendasEmAberto.Importador.ProcessHarness",
                "VendasEmAberto.Importador.ProcessHarness.csproj")
            : Path.Combine(
                raiz,
                "backend",
                "src",
                "VendasEmAberto.Importador",
                "VendasEmAberto.Importador.csproj");

        var argumentosExecutaveis = argumentos.ToArray();
        if (bancoSubstituto is not null)
        {
            argumentosExecutaveis[2] = bancoSubstituto;
        }

        if (backupSubstituto is not null)
        {
            argumentosExecutaveis[3] = backupSubstituto;
        }

        var inicio = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = _diretorioTemporario
        };
        inicio.ArgumentList.Add("run");
        inicio.ArgumentList.Add("--project");
        inicio.ArgumentList.Add(projeto);
        inicio.ArgumentList.Add("--configuration");
        inicio.ArgumentList.Add("Release");
        inicio.ArgumentList.Add("--no-restore");
        inicio.ArgumentList.Add("--");
        foreach (var argumento in argumentosExecutaveis)
        {
            inicio.ArgumentList.Add(argumento);
        }

        using var processo = new Process { StartInfo = inicio };
        Assert.IsTrue(processo.Start(), "Não foi possível iniciar o processo local do Importador.");
        var saida = processo.StandardOutput.ReadToEndAsync();
        var erro = processo.StandardError.ReadToEndAsync();
        try
        {
            await processo.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(2));
        }
        catch (TimeoutException)
        {
            processo.Kill(entireProcessTree: true);
            throw new AssertFailedException("O processo CLI excedeu o limite de dois minutos.");
        }

        return new ProcessResult(processo.ExitCode, await saida, await erro);
    }

    private static string ObterRaizRepositorio([CallerFilePath] string arquivoOrigem = "")
    {
        var diretorio = new DirectoryInfo(Path.GetDirectoryName(arquivoOrigem)!);
        while (diretorio is not null)
        {
            if (File.Exists(Path.Combine(
                    diretorio.FullName,
                    "backend",
                    "src",
                    "VendasEmAberto.Importador",
                    "VendasEmAberto.Importador.csproj")))
            {
                return diretorio.FullName;
            }

            diretorio = diretorio.Parent;
        }

        throw new DirectoryNotFoundException("Raiz do repositório não localizada a partir do arquivo de teste.");
    }

    private sealed record ProcessResult(int CodigoSaida, string Saida, string Erro)
    {
        public string SaidaCompleta => Saida + Erro;
    }
}
