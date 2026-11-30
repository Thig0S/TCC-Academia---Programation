using System.Globalization;
using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using VendasEmAberto.Infraestrutura.Importacao;

namespace VendasEmAberto.IntegrationTests.Importacao;

[TestClass]
public sealed class PreviaPlanilhaImportacaoV1Tests
{
    private static readonly DateOnly DataVenda = new(2026, 11, 20);
    private string _diretorioTemporario = string.Empty;

    [TestInitialize]
    public void InicializarFixture()
    {
        _diretorioTemporario = Path.Combine(
            Path.GetTempPath(),
            $"vendas-previa-importacao-{Guid.NewGuid():N}");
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
    public void CriarPrevia_DigestNaoMudaAoReempacotarOuReordenarLinhas()
    {
        var caminho = CriarXlsxSintetico("planilha.xlsx");
        var caminhoReempacotado = Path.Combine(_diretorioTemporario, "planilha-reempacotada.xlsx");
        Reempacotar(caminho, caminhoReempacotado);
        CollectionAssert.AreNotEqual(File.ReadAllBytes(caminho), File.ReadAllBytes(caminhoReempacotado));

        var planilhaOriginal = LerPlanilha(caminho);
        var planilhaReempacotada = LerPlanilha(caminhoReempacotado);
        var previaOriginal = CriadorPreviaPlanilhaImportacaoV1.Criar(planilhaOriginal);
        var previaReempacotada = CriadorPreviaPlanilhaImportacaoV1.Criar(planilhaReempacotada);

        Assert.AreEqual(previaOriginal.DigestSha256, previaReempacotada.DigestSha256);
        Assert.AreEqual(64, previaOriginal.DigestSha256.Length);
        Assert.IsTrue(previaOriginal.DigestSha256.All(caractere =>
            caractere is >= '0' and <= '9' or >= 'a' and <= 'f'));
        Assert.AreEqual("lote-sintetico-001", previaOriginal.LoteId);
        Assert.AreEqual("927d5235af831ae2755d1c33e72cc2a1f788de26dc348fd2c8b6e72bcfb2f17e", previaOriginal.DigestSha256);
        Assert.AreEqual(new DateOnly(2026, 11, 29), previaOriginal.DataReferencia);
        Assert.AreEqual(1, previaOriginal.Totais.QuantidadeVendas);
        Assert.AreEqual(1, previaOriginal.Totais.QuantidadeParcelas);
        Assert.AreEqual(1, previaOriginal.Totais.QuantidadeRecebimentos);
        Assert.AreEqual(10_000m, previaOriginal.Totais.TotalBaseCentavos);
        Assert.AreEqual(10_000m, previaOriginal.Totais.TotalRecebidoDatadoCentavos);
        Assert.AreEqual(0m, previaOriginal.Totais.TotalRecebidoSemDataCentavos);
        Assert.AreEqual(0m, previaOriginal.Totais.TotalAcrescimosCentavos);
        Assert.AreEqual(7, previaOriginal.Resumos.Count);
        AssertResumo(previaOriginal, "Global", "GLOBAL", 1, 1, 1, 10_000, 10_000);
        AssertResumo(previaOriginal, "Aba", "ControlePorFora", 1, 1, 1, 10_000, 10_000);
        AssertResumo(previaOriginal, "Aba", "PrejuizosParaLancamento2026", 0, 0, 0, 0, 0);
        AssertResumo(previaOriginal, "Aba", "PrejuizosJaLancados", 0, 0, 0, 0, 0);
        AssertResumo(previaOriginal, "Aba", "JaEncerrados", 0, 0, 0, 0, 0);
        AssertResumo(previaOriginal, "Status", "Ativo", 1, 1, 1, 10_000, 10_000);
        AssertResumo(previaOriginal, "Status", "Prejuizo", 0, 0, 0, 0, 0);
        Assert.AreEqual(0, previaOriginal.Erros.Count, DescreverErros(previaOriginal.Erros));
        Assert.AreEqual(1, previaOriginal.Avisos.Count);
        Assert.AreEqual("completude-original-depende-de-conferencia-humana", previaOriginal.Avisos[0].Codigo);
        Assert.IsTrue(previaOriginal.PodeAplicar);

        var linhasReordenadas = ReordenarLinhas(planilhaOriginal);
        Assert.AreEqual(
            previaOriginal.DigestSha256,
            CanonicalizadorPlanilhaImportacaoV1.CalcularDigest(linhasReordenadas));
    }

    [TestMethod]
    public void Canonicalizar_AlterarQualquerCampoContratualMudaDigest()
    {
        var planilha = LerPlanilha(CriarXlsxSintetico("alteracoes.xlsx"));
        var digestOriginal = CanonicalizadorPlanilhaImportacaoV1.CalcularDigest(planilha);
        var camposAlterados = 0;

        foreach (var definicao in ContratoPlanilhaImportacaoV1.Abas)
        {
            foreach (var linha in planilha.Abas[definicao.Nome])
            {
                foreach (var coluna in definicao.Colunas)
                {
                    var alterada = AlterarCampo(planilha, definicao.Nome, linha, coluna);
                    var digestAlterado = CanonicalizadorPlanilhaImportacaoV1.CalcularDigest(alterada);

                    Assert.AreNotEqual(
                        digestOriginal,
                        digestAlterado,
                        $"Alterar {definicao.Nome}.{coluna.Nome} não modificou o digest.");
                    camposAlterados++;
                }
            }
        }

        Assert.IsTrue(camposAlterados > 0);

        var campoNulo = AlterarCampoNuloParaVazio(planilha);
        Assert.AreNotEqual(
            digestOriginal,
            CanonicalizadorPlanilhaImportacaoV1.CalcularDigest(campoNulo),
            "Null e string vazia devem ter representações canônicas distintas.");
    }

    [TestMethod]
    public void CriarPrevia_ExpõeSnapshotImutavelESemAcessoAoBanco()
    {
        var caminho = CriarXlsxSintetico("sem-banco.xlsx");
        var planilha = LerPlanilha(caminho);
        var caminhoBancoExistente = Path.Combine(_diretorioTemporario, "sentinela.db");
        var caminhoBancoAusente = Path.Combine(_diretorioTemporario, "nao-criar.db");
        var bytesBanco = Encoding.UTF8.GetBytes("somente-fixture-sintetica");
        File.WriteAllBytes(caminhoBancoExistente, bytesBanco);
        var bytesFonte = File.ReadAllBytes(caminho);

        var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);

        CollectionAssert.AreEqual(bytesBanco, File.ReadAllBytes(caminhoBancoExistente));
        Assert.IsFalse(File.Exists(caminhoBancoAusente));
        CollectionAssert.AreEqual(bytesFonte, File.ReadAllBytes(caminho));
        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IList<DiagnosticoPlanilhaImportacaoV1>)previa.Avisos).Add(
                new DiagnosticoPlanilhaImportacaoV1("aviso-sintetico")));
        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IList<DiagnosticoPlanilhaImportacaoV1>)previa.Erros).Clear());

        var planilhaInvalida = AlterarCampoTexto(planilha, "Parcelas", "situacaoConferidaOrigem", "Pendente");
        var previaInvalida = CriadorPreviaPlanilhaImportacaoV1.Criar(planilhaInvalida);
        Assert.IsFalse(previaInvalida.PodeAplicar);
        Assert.IsTrue(previaInvalida.Erros.Any(erro => erro.Codigo == "situacao-conferida-divergente"));
        CollectionAssert.AreEqual(bytesBanco, File.ReadAllBytes(caminhoBancoExistente));
        Assert.IsFalse(File.Exists(caminhoBancoAusente));
    }

    private string CriarXlsxSintetico(string nomeArquivo)
    {
        var caminho = Path.Combine(_diretorioTemporario, nomeArquivo);
        GeradorModeloPlanilhaImportacao.Gerar(caminho);
        var linhas = CriarLinhasSinteticas();

        using var documento = SpreadsheetDocument.Open(caminho, isEditable: true);
        var workbook = documento.WorkbookPart?.Workbook
            ?? throw new AssertFailedException("Workbook ausente na fixture.");

        foreach (var definicao in ContratoPlanilhaImportacaoV1.Abas)
        {
            var aba = workbook.Sheets!.Elements<Sheet>().Single(item => item.Name == definicao.Nome);
            var idParte = aba.Id?.Value ?? throw new AssertFailedException("Worksheet sem relacionamento.");
            var parte = (WorksheetPart)documento.WorkbookPart!.GetPartById(idParte);
            var worksheet = parte.Worksheet ?? throw new AssertFailedException("Worksheet ausente.");
            var sheetData = worksheet.GetFirstChild<SheetData>()
                ?? throw new AssertFailedException("SheetData ausente.");
            var numeroLinha = 2;

            foreach (var valores in linhas[definicao.Nome])
            {
                Assert.AreEqual(definicao.Colunas.Count, valores.Length);
                var linha = new Row { RowIndex = (uint)numeroLinha };
                for (var indice = 0; indice < valores.Length; indice++)
                {
                    if (valores[indice] is null)
                    {
                        continue;
                    }

                    linha.AppendChild(CriarCelula(definicao.Colunas[indice], indice, numeroLinha, valores[indice]!));
                }

                sheetData.AppendChild(linha);
                numeroLinha++;
            }

            worksheet.Save();
        }

        workbook.Save();
        return caminho;
    }

    private static Dictionary<string, object?[][]> CriarLinhasSinteticas()
    {
        const string vendaId = "venda-sintetica-001";
        const string parcelaId = "parcela-sintetica-001";
        const string recebimentoId = "recebimento-sintetico-001";
        const string abaControle = "ControlePorFora";
        var resumoGlobal = CriarResumo("Global", "GLOBAL", null, 1, 1, 1, 10_000, 10_000, 0, 0);
        var resumoControle = CriarResumo("Aba", abaControle, 4, 1, 1, 1, 10_000, 10_000, 0, 0);
        var resumoVazio = new object?[]
        {
            ContratoPlanilhaImportacaoV1.Versao,
            "lote-sintetico-001",
            new DateOnly(2026, 11, 29),
            "fixture-sintetica-v1",
            "Aba",
            "PrejuizosParaLancamento2026",
            1L,
            0L,
            0L,
            0L,
            0L,
            0L,
            0L,
            0L
        };
        var resumoPrejuizosJaLancados = resumoVazio.ToArray();
        resumoPrejuizosJaLancados[5] = "PrejuizosJaLancados";
        var resumoEncerrados = resumoVazio.ToArray();
        resumoEncerrados[5] = "JaEncerrados";

        object?[][] origens =
        [
            CriarOrigem("ControlePorFora", 1, "Outro", null, null, null, "NaoFinanceira", "Cabecalho"),
            CriarOrigem("PrejuizosParaLancamento2026", 1, "Outro", null, null, null, "NaoFinanceira", "Cabecalho"),
            CriarOrigem("PrejuizosJaLancados", 1, "Outro", null, null, null, "NaoFinanceira", "Cabecalho"),
            CriarOrigem("JaEncerrados", 1, "Outro", null, null, null, "NaoFinanceira", "Cabecalho"),
            CriarOrigem(abaControle, 2, "Venda", vendaId, null, null, "Incluir", null),
            CriarOrigem(abaControle, 3, "Parcela", vendaId, parcelaId, null, "Incluir", null),
            CriarOrigem(abaControle, 4, "Recebimento", vendaId, parcelaId, recebimentoId, "Incluir", null)
        ];

        return new Dictionary<string, object?[][]>(StringComparer.Ordinal)
        {
            ["Lote"] =
            [
                resumoGlobal,
                resumoControle,
                resumoVazio,
                resumoPrejuizosJaLancados,
                resumoEncerrados,
                CriarResumo("Status", "Ativo", null, 1, 1, 1, 10_000, 10_000, 0, 0),
                CriarResumo("Status", "Prejuizo", null, 0, 0, 0, 0, 0, 0, 0)
            ],
            ["Vendas"] =
            [
                [vendaId, "Cliente Sintético", null, null, null, DataVenda, true, abaControle]
            ],
            ["Parcelas"] =
            [
                [parcelaId, vendaId, 1L, 10_000L, DataVenda, "Paga"]
            ],
            ["Recebimentos"] =
            [
                [recebimentoId, vendaId, 1L, "Entrada", 10_000L, DataVenda, null]
            ],
            ["Alocacoes"] =
            [
                [recebimentoId, parcelaId, 10_000L, 1L]
            ],
            ["Origens"] = origens
        };
    }

    private static object?[] CriarResumo(
        string escopo,
        string codigo,
        long? linhasOriginais,
        long vendas,
        long parcelas,
        long recebimentos,
        long baseCentavos,
        long recebidoDatado,
        long recebidoSemData,
        long acrescimos) =>
    [
        ContratoPlanilhaImportacaoV1.Versao,
        "lote-sintetico-001",
        new DateOnly(2026, 11, 29),
        "fixture-sintetica-v1",
        escopo,
        codigo,
        linhasOriginais,
        vendas,
        parcelas,
        recebimentos,
        baseCentavos,
        recebidoDatado,
        recebidoSemData,
        acrescimos
    ];

    private static object?[] CriarOrigem(
        string aba,
        long linha,
        string tipo,
        string? vendaId,
        string? parcelaId,
        string? recebimentoId,
        string decisao,
        string? justificativa) =>
    [
        aba,
        linha,
        tipo,
        vendaId,
        parcelaId,
        recebimentoId,
        decisao,
        null,
        null,
        justificativa
    ];

    private static Cell CriarCelula(ColunaPlanilhaImportacao coluna, int indiceColuna, int linha, object valor)
    {
        var referencia = $"{NomeColuna(indiceColuna)}{linha}";
        if (coluna.TipoValor == TipoValorPlanilhaImportacaoV1.Inteiro)
        {
            return new Cell
            {
                CellReference = referencia,
                DataType = CellValues.Number,
                CellValue = new CellValue(((long)valor).ToString(CultureInfo.InvariantCulture))
            };
        }

        var texto = coluna.TipoValor switch
        {
            TipoValorPlanilhaImportacaoV1.DataIso => ((DateOnly)valor).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TipoValorPlanilhaImportacaoV1.Booleano => (bool)valor ? "true" : "false",
            _ => (string)valor
        };
        return new Cell
        {
            CellReference = referencia,
            DataType = CellValues.InlineString,
            InlineString = new InlineString(new Text(texto) { Space = SpaceProcessingModeValues.Preserve })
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

    private static void Reempacotar(string origem, string destino)
    {
        var entradas = new List<(string Nome, byte[] Dados)>();
        using (var arquivo = File.OpenRead(origem))
        using (var pacote = new ZipArchive(arquivo, ZipArchiveMode.Read))
        {
            foreach (var entrada in pacote.Entries)
            {
                using var conteudo = entrada.Open();
                using var bytes = new MemoryStream();
                conteudo.CopyTo(bytes);
                entradas.Add((entrada.FullName, bytes.ToArray()));
            }
        }

        using var arquivoDestino = new FileStream(destino, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using var pacoteDestino = new ZipArchive(arquivoDestino, ZipArchiveMode.Create);
        foreach (var item in entradas.AsEnumerable().Reverse())
        {
            var entrada = pacoteDestino.CreateEntry(item.Nome, CompressionLevel.NoCompression);
            using var conteudo = entrada.Open();
            conteudo.Write(item.Dados);
        }
    }

    private static PlanilhaImportacaoV1 LerPlanilha(string caminho)
    {
        var resultado = LeitorPlanilhaImportacaoV1.Ler(caminho);
        Assert.IsTrue(resultado.Sucesso, DescreverErros(resultado.Erros));
        return resultado.Planilha!;
    }

    private static PlanilhaImportacaoV1 ReordenarLinhas(PlanilhaImportacaoV1 planilha)
    {
        var abas = planilha.Abas.ToDictionary(
            par => par.Key,
            par => (IReadOnlyList<LinhaPlanilhaImportacaoV1>)par.Value.Reverse().ToArray(),
            StringComparer.Ordinal);
        return new PlanilhaImportacaoV1(abas);
    }

    private static PlanilhaImportacaoV1 AlterarCampo(
        PlanilhaImportacaoV1 planilha,
        string abaAlterada,
        LinhaPlanilhaImportacaoV1 linhaAlterada,
        ColunaPlanilhaImportacao coluna)
    {
        var abas = new Dictionary<string, IReadOnlyList<LinhaPlanilhaImportacaoV1>>(StringComparer.Ordinal);
        foreach (var (nomeAba, linhas) in planilha.Abas)
        {
            var novasLinhas = new List<LinhaPlanilhaImportacaoV1>(linhas.Count);
            foreach (var linha in linhas)
            {
                if (!string.Equals(nomeAba, abaAlterada, StringComparison.Ordinal) || !ReferenceEquals(linha, linhaAlterada))
                {
                    novasLinhas.Add(linha);
                    continue;
                }

                var campos = linha.Campos.ToDictionary(par => par.Key, par => par.Value, StringComparer.Ordinal);
                campos[coluna.Nome] = AlterarValor(coluna, campos.GetValueOrDefault(coluna.Nome));
                novasLinhas.Add(new LinhaPlanilhaImportacaoV1(linha.NumeroLinha, campos));
            }

            abas[nomeAba] = novasLinhas.AsReadOnly();
        }

        return new PlanilhaImportacaoV1(abas);
    }

    private static object AlterarValor(ColunaPlanilhaImportacao coluna, object? valor) => valor switch
    {
        string texto => $"{texto}-alterado",
        long inteiro => inteiro + 1,
        bool booleano => !booleano,
        DateOnly data => data.AddDays(1),
        null => coluna.TipoValor switch
        {
            TipoValorPlanilhaImportacaoV1.Inteiro => 1L,
            TipoValorPlanilhaImportacaoV1.DataIso => DataVenda.AddDays(1),
            TipoValorPlanilhaImportacaoV1.Booleano => true,
            _ => "valor-sintetico"
        },
        _ => throw new AssertFailedException("Tipo inesperado na fixture semântica.")
    };

    private static PlanilhaImportacaoV1 AlterarCampoNuloParaVazio(PlanilhaImportacaoV1 planilha)
    {
        var linha = planilha.Abas["Vendas"].Single();
        var campos = linha.Campos.ToDictionary(par => par.Key, par => par.Value, StringComparer.Ordinal);
        campos["descricao"] = string.Empty;
        var abas = planilha.Abas.ToDictionary(
            par => par.Key,
            par => par.Key == "Vendas"
                ? (IReadOnlyList<LinhaPlanilhaImportacaoV1>)[new LinhaPlanilhaImportacaoV1(linha.NumeroLinha, campos)]
                : par.Value,
            StringComparer.Ordinal);
        return new PlanilhaImportacaoV1(abas);
    }

    private static PlanilhaImportacaoV1 AlterarCampoTexto(
        PlanilhaImportacaoV1 planilha,
        string abaAlterada,
        string colunaAlterada,
        string valor)
    {
        var linhaAlterada = planilha.Abas[abaAlterada].Single();
        var campos = linhaAlterada.Campos.ToDictionary(par => par.Key, par => par.Value, StringComparer.Ordinal);
        campos[colunaAlterada] = valor;
        var abas = planilha.Abas.ToDictionary(
            par => par.Key,
            par => par.Key == abaAlterada
                ? (IReadOnlyList<LinhaPlanilhaImportacaoV1>)[new LinhaPlanilhaImportacaoV1(linhaAlterada.NumeroLinha, campos)]
                : par.Value,
            StringComparer.Ordinal);
        return new PlanilhaImportacaoV1(abas);
    }

    private static string DescreverErros(IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> erros) =>
        string.Join(", ", erros.Select(erro => $"{erro.Codigo}:{erro.Aba}:{erro.Linha}:{erro.Coluna}"));

    private static void AssertResumo(
        PreviaPlanilhaImportacaoV1 previa,
        string escopo,
        string codigo,
        long quantidadeVendas,
        long quantidadeParcelas,
        long quantidadeRecebimentos,
        decimal totalBaseCentavos,
        decimal totalRecebidoDatadoCentavos)
    {
        var resumo = previa.Resumos.Single(item => item.Escopo == escopo && item.CodigoEscopo == codigo);
        Assert.AreEqual(quantidadeVendas, resumo.Totais.QuantidadeVendas, $"{escopo}/{codigo}: vendas");
        Assert.AreEqual(quantidadeParcelas, resumo.Totais.QuantidadeParcelas, $"{escopo}/{codigo}: parcelas");
        Assert.AreEqual(quantidadeRecebimentos, resumo.Totais.QuantidadeRecebimentos, $"{escopo}/{codigo}: recebimentos");
        Assert.AreEqual(totalBaseCentavos, resumo.Totais.TotalBaseCentavos, $"{escopo}/{codigo}: base");
        Assert.AreEqual(totalRecebidoDatadoCentavos, resumo.Totais.TotalRecebidoDatadoCentavos, $"{escopo}/{codigo}: recebido datado");
        Assert.AreEqual(0m, resumo.Totais.TotalRecebidoSemDataCentavos, $"{escopo}/{codigo}: recebido sem data");
        Assert.AreEqual(0m, resumo.Totais.TotalAcrescimosCentavos, $"{escopo}/{codigo}: acréscimos");
    }
}
