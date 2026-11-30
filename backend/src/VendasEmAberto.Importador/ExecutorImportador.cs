using System.Globalization;
using System.Security;
using System.Text.Json;
using VendasEmAberto.Infraestrutura.Importacao;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

internal sealed class ExecutorImportador
{
    private readonly Func<AplicadorLoteImportacaoSqlite> _criarAplicador;

    public ExecutorImportador()
        : this(static () => new AplicadorLoteImportacaoSqlite())
    {
    }

    internal ExecutorImportador(Func<AplicadorLoteImportacaoSqlite> criarAplicador)
    {
        _criarAplicador = criarAplicador ?? throw new ArgumentNullException(nameof(criarAplicador));
    }

    public static Task<int> ExecutarAsync(string[] argumentos) =>
        new ExecutorImportador().ExecutarComProtecaoAsync(argumentos);

    public async Task<int> ExecutarComProtecaoAsync(string[] argumentos)
    {
        try
        {
            return await ExecutarInternoAsync(argumentos);
        }
        catch (OperationCanceledException)
        {
            return Erro("Operação cancelada.", 4);
        }
        catch (UnauthorizedAccessException)
        {
            return Erro("Acesso ao armazenamento negado.", 4);
        }
        catch (SecurityException)
        {
            return Erro("Operação local não autorizada pelo sistema de arquivos.", 4);
        }
        catch
        {
            return Erro("Falha local. Nenhum detalhe do arquivo ou banco será exibido.", 4);
        }
    }

    private async Task<int> ExecutarInternoAsync(string[] argumentos)
    {
        if (argumentos.Length == 2 && Igual(argumentos[0], "modelo"))
        {
            return GerarModelo(argumentos[1], v2: false);
        }

        if (argumentos.Length == 2 && Igual(argumentos[0], "modelo-v2"))
        {
            return GerarModelo(argumentos[1], v2: true);
        }

        if (argumentos.Length == 4 && Igual(argumentos[0], "preparar-original"))
        {
            return PrepararOriginal(argumentos[1], argumentos[2], argumentos[3]);
        }

        if (argumentos.Length == 3 && Igual(argumentos[0], "exportar-selecao"))
        {
            return ExportarSelecao(argumentos[1], argumentos[2]);
        }

        if (argumentos.Length == 2 && Igual(argumentos[0], "validar"))
        {
            return ValidarPlanilha(argumentos[1]);
        }

        if (argumentos.Length == 2 && Igual(argumentos[0], "previa"))
        {
            return MostrarPrevia(argumentos[1]);
        }

        if ((argumentos.Length == 7 || argumentos.Length == 9) && Igual(argumentos[0], "aplicar"))
        {
            return await AplicarAsync(argumentos);
        }

        if (argumentos.Length == 3 && Igual(argumentos[0], "consultar-lote"))
        {
            return await ConsultarLoteAsync(argumentos[1], argumentos[2]);
        }

        if (argumentos.Length == 3 && Igual(argumentos[0], "backup"))
        {
            return await CriarBackupAsync(argumentos[1], argumentos[2]);
        }

        if (argumentos.Length == 5 && Igual(argumentos[0], "restaurar") &&
            string.Equals(argumentos[3], "--confirmar-destino", StringComparison.Ordinal))
        {
            return await RestaurarAsync(argumentos[1], argumentos[2], argumentos[4]);
        }

        EscreverUso();
        return 2;
    }

    private static int GerarModelo(string destino)
        => GerarModelo(destino, v2: false);

    private static int GerarModelo(string destino, bool v2)
    {
        try
        {
            if (v2) GeradorModeloPlanilhaImportacao.GerarV2(destino);
            else GeradorModeloPlanilhaImportacao.Gerar(destino);
            Console.WriteLine($"Modelo XLSX v{(v2 ? "2" : "1")} criado.");
            return 0;
        }
        catch (ArgumentException)
        {
            return Erro("Destino inválido. Informe um caminho absoluto .xlsx em uma pasta existente.", 2);
        }
        catch (DirectoryNotFoundException)
        {
            return Erro("Diretório de destino indisponível.", 4);
        }
        catch (IOException)
        {
            return Erro("Conflito: o destino precisa ser um arquivo novo.", 3);
        }
    }

    private static int PrepararOriginal(string origem, string destino, string referencia)
    {
        if (!DateOnly.TryParseExact(
                referencia,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var dataReferencia))
        {
            return Erro("Referência inválida. Informe uma data civil no formato yyyy-MM-dd.", 2);
        }

        var resultado = PreparadorOriginalPlanilha.Preparar(origem, destino, dataReferencia);
        if (!resultado.Preparado)
        {
            var codigo = resultado.Erros.FirstOrDefault() ?? "falha-preparacao-local";
            return codigo switch
            {
                "caminho-invalido" or "fonte-indisponivel" or "extensao-arquivo-incompativel" =>
                    Erro("Fonte ou destino inválidos. Informe uma fonte .xlsx e um destino absoluto novo em pasta existente.", 2),
                "destino-existente-ou-invalido" or "armazenamento-indisponivel-ou-colisao" =>
                    Erro("Conflito: o destino do pacote precisa ser um diretório novo.", 3),
                "operacao-cancelada" => Erro("Operação cancelada; o diretório temporário próprio foi removido.", 4),
                _ => Erro("Fonte recusada ou preparação indisponível; nenhum pacote parcial foi publicado.", 4)
            };
        }

        Console.WriteLine("Pacote privado de revisão criado; nenhuma seleção foi aprovada e nenhum banco foi aberto.");
        Console.WriteLine($"Hash SHA-256 da cópia: {resultado.HashFonteSha256}");
        Console.WriteLine($"Linhas estruturais: {resultado.QuantidadeLinhas.ToString(CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Candidatos para revisão: {resultado.QuantidadeCandidatos.ToString(CultureInfo.InvariantCulture)}");
        return 0;
    }

    private static int ExportarSelecao(string diretorioTrabalho, string destino)
    {
        var resultado = ExportadorSelecaoPlanilha.Exportar(diretorioTrabalho, destino);
        if (!resultado.Exportada)
        {
            return resultado.Erros.FirstOrDefault() switch
            {
                "caminho-invalido" or "pacote-trabalho-incompleto" => Erro("Pacote de revisão ou caminho inválido.", 2),
                "destino-existente-ou-invalido" or "armazenamento-indisponivel-ou-colisao" => Erro("Conflito: o destino da exportação precisa ser novo.", 3),
                "candidatos-pendentes-de-decisao" or "selecao-sem-vendas" or "pendencia-em-candidato-incluido" => Erro("Seleção incompleta ou sem venda avaliável; nenhuma exportação foi publicada.", 2),
                _ => Erro("Trabalho ou dados selecionados inválidos; nenhum banco foi aberto e nenhuma exportação foi publicada.", 2)
            };
        }

        Console.WriteLine("Seleção exportada para formato v2; exportação não representa aprovação ou carga.");
        Console.WriteLine($"Escopo: {resultado.EscopoSelecao}");
        Console.WriteLine($"Origens físicas selecionadas: {resultado.QuantidadeOrigensFisicas.ToString(CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Digest do manifesto: {resultado.DigestManifestoSha256}");
        return 0;
    }

    private static int ValidarPlanilha(string caminho)
    {
        if (!TentarCriarPreviaVersionada(caminho, out _, out _, out _))
        {
            return 2;
        }

        Console.WriteLine("Planilha XLSX v1 válida; nenhum banco foi aberto ou alterado.");
        return 0;
    }

    private static int MostrarPrevia(string caminho)
    {
        if (!TentarCriarPreviaVersionada(caminho, out var previa, out var previaV2, out var versao))
        {
            return 2;
        }

        Console.WriteLine("Prévia válida; confirme estes dados antes de aplicar:");
        var loteId = versao == "2" ? previaV2!.LoteId : previa!.LoteId;
        var dataReferencia = versao == "2" ? previaV2!.DataReferencia : previa!.DataReferencia;
        var digest = versao == "2" ? previaV2!.DigestSha256 : previa!.DigestSha256;
        var resumos = versao == "2" ? previaV2!.Resumos : previa!.Resumos;
        Console.WriteLine($"Versão: {versao}");
        Console.WriteLine($"LoteId: {loteId}");
        Console.WriteLine($"Referência: {dataReferencia!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Digest SHA-256: {digest}");
        foreach (var resumo in resumos)
        {
            var totais = resumo.Totais;
            Console.WriteLine(
                $"{resumo.Escopo}/{resumo.CodigoEscopo}: vendas={totais.QuantidadeVendas}; " +
                $"parcelas={totais.QuantidadeParcelas}; recebimentos={totais.QuantidadeRecebimentos}; " +
                $"base-centavos={Formatar(totais.TotalBaseCentavos)}; " +
                $"recebido-datado-centavos={Formatar(totais.TotalRecebidoDatadoCentavos)}; " +
                $"recebido-sem-data-centavos={Formatar(totais.TotalRecebidoSemDataCentavos)}; " +
                $"acrescimos-centavos={Formatar(totais.TotalAcrescimosCentavos)}");
        }

        foreach (var aviso in versao == "2" ? previaV2!.Avisos : previa!.Avisos)
        {
            Console.WriteLine($"Aviso: {aviso.Codigo}");
        }

        return 0;
    }

    private async Task<int> AplicarAsync(string[] argumentos)
    {
        if (argumentos.Length == 9 && (!Igual(argumentos[7], "--manifesto") || !Path.IsPathFullyQualified(argumentos[8])))
            return Erro("Confirmação inválida: informe --manifesto seguido de caminho absoluto.", 2);

        if (!long.TryParse(argumentos[6], NumberStyles.None, CultureInfo.InvariantCulture, out var revisao) ||
            revisao < 0)
        {
            return Erro("Revisão inválida; informe um inteiro não negativo.", 2);
        }

        var leituraV2 = LeitorPlanilhaImportacaoV2.Ler(argumentos[1]);
        if (leituraV2.Sucesso && leituraV2.Planilha is not null)
        {
            if (!TentarLerManifestoV2(argumentos[1], out var manifesto, argumentos.Length == 9 ? argumentos[8] : null))
                return Erro("Manifesto da seleção ausente ou inválido; nenhuma carga foi iniciada.", 2);
            var previaV2 = CriadorPreviaPlanilhaImportacaoV2.Criar(leituraV2.Planilha, manifesto!);
            if (!previaV2.PodeAplicar)
            {
                EscreverDiagnosticos(previaV2.Erros);
                return 2;
            }

            var resultadoV2 = await _criarAplicador().AplicarV2Async(
                argumentos[2], argumentos[3], leituraV2.Planilha, manifesto!, argumentos[4], argumentos[5], revisao);
            return MapearResultadoAplicacao(resultadoV2);
        }

        if (!TentarCriarPrevia(argumentos[1], out var previa, out var planilha)) return 2;
        var resultado = await _criarAplicador().AplicarAsync(
            argumentos[2],
            argumentos[3],
            planilha!,
            argumentos[4],
            argumentos[5],
            revisao);

        return MapearResultadoAplicacao(resultado);
    }

    private static int MapearResultadoAplicacao(ResultadoAplicacaoLoteSqlite resultado) =>
        resultado.Codigo switch
        {
            CodigoResultadoAplicacaoLoteSqlite.Aplicado => SucessoAplicacao("Lote aplicado", resultado.RevisaoConfirmada),
            CodigoResultadoAplicacaoLoteSqlite.JaAplicado => SucessoAplicacao("Lote já aplicado; nenhuma alteração realizada", resultado.RevisaoConfirmada),
            CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoIndeterminada => Erro(
                "Resultado indeterminado. Consulte o lote antes de qualquer nova decisão; não repita a carga.", 5),
            CodigoResultadoAplicacaoLoteSqlite.BancoOcupado or
            CodigoResultadoAplicacaoLoteSqlite.BackupNaoCorrespondeAoDestino or
            CodigoResultadoAplicacaoLoteSqlite.RevisaoDivergente or
            CodigoResultadoAplicacaoLoteSqlite.ConflitoLote or
            CodigoResultadoAplicacaoLoteSqlite.DestinoNaoVazio => Erro(
                "Conflito: destino, revisão, backup ou lote não corresponde à confirmação.", 3),
            CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoInvalida => Erro(
                "Confirmação inválida: loteId ou digest não corresponde à planilha atual.", 2),
            CodigoResultadoAplicacaoLoteSqlite.PreviaInvalida => Erro(
                "Prévia semanticamente inválida; gere uma nova prévia após corrigir os diagnósticos.", 2),
            CodigoResultadoAplicacaoLoteSqlite.CandidatoInvalido => Erro(
                "O candidato reconstruído não passou na validação financeira persistente.", 2),
            CodigoResultadoAplicacaoLoteSqlite.CaminhoInvalido => Erro(
                "Caminho inválido. Informe banco e backup absolutos e distintos.", 2),
            CodigoResultadoAplicacaoLoteSqlite.BackupInvalido or
            CodigoResultadoAplicacaoLoteSqlite.SchemaIncompativel => Erro(
                "Backup ou schema inválido; nenhuma carga foi aplicada.", 2),
            CodigoResultadoAplicacaoLoteSqlite.LimiteRevisaoExcedido => Erro(
                "A revisão do banco atingiu o limite suportado.", 2),
            _ => Erro("Banco ou armazenamento indisponível; nenhuma repetição foi tentada.", 4)
        };

    private static async Task<int> ConsultarLoteAsync(string caminhoBanco, string loteId)
    {
        var resultado = await new ConsultorLoteImportacaoSqlite().ConsultarAsync(caminhoBanco, loteId);
        if (resultado.Codigo == CodigoResultadoConsultaLoteImportacaoSqlite.NaoEncontrado)
        {
            return Erro("Lote não encontrado no banco consultado.", 2);
        }

        if (resultado.Codigo != CodigoResultadoConsultaLoteImportacaoSqlite.Encontrado || resultado.Lote is null)
        {
            return resultado.Codigo switch
            {
                CodigoResultadoConsultaLoteImportacaoSqlite.BancoOcupado => Erro("Conflito: banco ocupado.", 3),
                CodigoResultadoConsultaLoteImportacaoSqlite.CaminhoInvalido or
                CodigoResultadoConsultaLoteImportacaoSqlite.LoteIdInvalido or
                CodigoResultadoConsultaLoteImportacaoSqlite.SchemaIncompativel or
                CodigoResultadoConsultaLoteImportacaoSqlite.DadosPersistidosInvalidos => Erro(
                    "Banco, schema ou identificação do lote inválidos.", 2),
                _ => Erro("Banco ou armazenamento indisponível.", 4)
            };
        }

        var lote = resultado.Lote;
        Console.WriteLine("Lote confirmado encontrado.");
        Console.WriteLine($"LoteId: {lote.LoteId}");
        Console.WriteLine($"Digest SHA-256: {lote.DigestSha256}");
        Console.WriteLine($"Versão do formato: {lote.VersaoFormato}");
        Console.WriteLine($"Referência: {lote.DataReferencia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        Console.WriteLine($"Revisão confirmada: {lote.RevisaoConfirmada.ToString(CultureInfo.InvariantCulture)}");
        foreach (var total in lote.Totais)
        {
            Console.WriteLine(
                $"{total.Escopo}/{total.CodigoEscopo}: vendas={total.QuantidadeVendas}; " +
                $"parcelas={total.QuantidadeParcelas}; recebimentos={total.QuantidadeRecebimentos}; " +
                $"base-centavos={total.TotalBaseCentavos}; recebido-datado-centavos={total.TotalRecebidoDatadoCentavos}; " +
                $"recebido-sem-data-centavos={total.TotalRecebidoSemDataCentavos}; acrescimos-centavos={total.TotalAcrescimosCentavos}");
        }

        return 0;
    }

    private static async Task<int> CriarBackupAsync(string origem, string destino)
    {
        var resultado = await new BackupBancoSqlite().CriarAsync(origem, destino);
        return resultado.Codigo switch
        {
            CodigoResultadoBackupSqlite.Criado => MensagemSucesso("Backup local criado e verificado."),
            CodigoResultadoBackupSqlite.CaminhoInvalido => Erro(
                "Caminho inválido. Informe origem e destino absolutos em pastas existentes.", 2),
            CodigoResultadoBackupSqlite.DestinoExistente => Erro(
                "Conflito: origem e destino devem ser diferentes e o destino não pode existir.", 3),
            CodigoResultadoBackupSqlite.BancoOcupado => Erro(
                "Conflito: encerre a API e os consumidores do banco antes do backup.", 3),
            CodigoResultadoBackupSqlite.SchemaIncompativel => Erro(
                "O banco de origem não possui schema de vendas reconhecido; nenhuma migration foi aplicada.", 2),
            CodigoResultadoBackupSqlite.OrigemInvalida or CodigoResultadoBackupSqlite.BackupInvalido => Erro(
                "A origem ou o backup não passou na verificação; a origem foi preservada.", 4),
            _ => Erro("Banco ou armazenamento indisponível.", 4)
        };
    }

    private static async Task<int> RestaurarAsync(string backup, string destino, string destinoConfirmado)
    {
        if (!CaminhosAbsolutosIguais(destino, destinoConfirmado))
        {
            return Erro("Confirmação inválida: repita exatamente o caminho absoluto do destino.", 2);
        }

        var resultado = await new RestauradorBancoSqlite().RestaurarAsync(
            backup,
            destino,
            confirmarSubstituicao: true);
        if (resultado.Codigo == CodigoResultadoRestauracaoSqlite.Restaurado)
        {
            Console.WriteLine("Restauração concluída; a salvaguarda do estado anterior foi preservada.");
            Console.WriteLine($"Salvaguarda: {resultado.NomeSalvaguarda}");
            return 0;
        }

        return resultado.Codigo switch
        {
            CodigoResultadoRestauracaoSqlite.ConfirmacaoIndeterminada => Erro(
                "Resultado da restauração indeterminado. Confira destino e salvaguarda antes de decidir.", 5),
            CodigoResultadoRestauracaoSqlite.DestinosIguais or
            CodigoResultadoRestauracaoSqlite.BancoOcupado or
            CodigoResultadoRestauracaoSqlite.ConexoesOuArquivosAuxiliaresAtivos => Erro(
                "Conflito: destino ocupado, em uso ou igual ao backup.", 3),
            CodigoResultadoRestauracaoSqlite.CaminhoInvalido or
            CodigoResultadoRestauracaoSqlite.BackupInvalido or
            CodigoResultadoRestauracaoSqlite.DestinoIncompativel or
            CodigoResultadoRestauracaoSqlite.ConfirmacaoObrigatoria => Erro(
                "Backup, destino ou confirmação inválidos; nenhum dado foi presumido.", 2),
            _ => Erro("Backup, destino ou armazenamento indisponível.", 4)
        };
    }

    private static bool TentarCriarPrevia(
        string caminho,
        out PreviaPlanilhaImportacaoV1? previa,
        out PlanilhaImportacaoV1? planilha)
    {
        previa = null;
        planilha = null;
        var leitura = LeitorPlanilhaImportacaoV1.Ler(caminho);
        if (!leitura.Sucesso || leitura.Planilha is null)
        {
            EscreverDiagnosticos(leitura.Erros);
            return false;
        }

        planilha = leitura.Planilha;
        previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
        if (!previa.PodeAplicar)
        {
            EscreverDiagnosticos(previa.Erros);
            return false;
        }

        return true;
    }

    private static bool TentarCriarPreviaVersionada(
        string caminho,
        out PreviaPlanilhaImportacaoV1? previaV1,
        out PreviaPlanilhaImportacaoV2? previaV2,
        out string? versao)
    {
        previaV1 = null;
        previaV2 = null;
        versao = null;
        var leituraV2 = LeitorPlanilhaImportacaoV2.Ler(caminho);
        if (leituraV2.Sucesso && leituraV2.Planilha is not null)
        {
            versao = ContratoPlanilhaImportacaoV2.Versao;
            if (!TentarLerManifestoV2(caminho, out var manifesto))
            {
                EscreverDiagnosticos([new DiagnosticoPlanilhaImportacaoV1("manifesto-selecao-ausente")]);
                return false;
            }

            previaV2 = CriadorPreviaPlanilhaImportacaoV2.Criar(leituraV2.Planilha, manifesto!);
            if (!previaV2.PodeAplicar)
            {
                EscreverDiagnosticos(previaV2.Erros);
                return false;
            }

            return true;
        }

        if (leituraV2.Erros.Any(erro => erro.Codigo == "versao-ausente"))
        {
            versao = ContratoPlanilhaImportacaoV2.Versao;
            EscreverDiagnosticos(leituraV2.Erros);
            return false;
        }

        var leituraV1 = LeitorPlanilhaImportacaoV1.Ler(caminho);
        if (!leituraV1.Sucesso || leituraV1.Planilha is null)
        {
            EscreverDiagnosticos(leituraV1.Erros.Count > 0 ? leituraV1.Erros : leituraV2.Erros);
            return false;
        }

        versao = ContratoPlanilhaImportacaoV1.Versao;
        previaV1 = CriadorPreviaPlanilhaImportacaoV1.Criar(leituraV1.Planilha);
        if (!previaV1.PodeAplicar)
        {
            EscreverDiagnosticos(previaV1.Erros);
            return false;
        }

        return true;
    }

    private static bool TentarLerManifestoV2(
        string caminhoPlanilha,
        out ManifestoSelecaoPlanilhaV1? manifesto,
        string? caminhoManifesto = null)
    {
        manifesto = null;
        try
        {
            var arquivo = caminhoManifesto is null
                ? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(caminhoPlanilha))!, "manifesto.json")
                : Path.GetFullPath(caminhoManifesto);
            if (!File.Exists(arquivo)) return false;
            manifesto = JsonSerializer.Deserialize<ManifestoSelecaoPlanilhaV1>(File.ReadAllText(arquivo), new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return manifesto is not null;
        }
        catch (Exception excecao) when (excecao is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private static void EscreverDiagnosticos(IEnumerable<DiagnosticoPlanilhaImportacaoV1> diagnosticos)
    {
        foreach (var diagnostico in diagnosticos)
        {
            var localizacao = string.Join(", ", new[]
            {
                diagnostico.Aba is null ? null : $"aba={diagnostico.Aba}",
                diagnostico.Linha is null ? null : $"linha={diagnostico.Linha.Value.ToString(CultureInfo.InvariantCulture)}",
                diagnostico.Coluna is null ? null : $"coluna={diagnostico.Coluna}"
            }.Where(parte => parte is not null));
            Console.Error.WriteLine(localizacao.Length == 0
                ? $"Erro: {diagnostico.Codigo}"
                : $"Erro: {diagnostico.Codigo} ({localizacao})");
        }
    }

    private static bool CaminhosAbsolutosIguais(string primeiro, string segundo)
    {
        if (!Path.IsPathFullyQualified(primeiro) || !Path.IsPathFullyQualified(segundo))
        {
            return false;
        }

        try
        {
            var comparacao = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            return string.Equals(Path.GetFullPath(primeiro), Path.GetFullPath(segundo), comparacao);
        }
        catch (Exception excecao) when (excecao is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static int SucessoAplicacao(string mensagem, long? revisao)
    {
        Console.WriteLine(revisao.HasValue
            ? $"{mensagem}. Revisão confirmada: {revisao.Value.ToString(CultureInfo.InvariantCulture)}."
            : $"{mensagem}.");
        return 0;
    }

    private static int MensagemSucesso(string mensagem)
    {
        Console.WriteLine(mensagem);
        return 0;
    }

    private static int Erro(string mensagem, int codigoSaida)
    {
        Console.Error.WriteLine(mensagem);
        return codigoSaida;
    }

    private static string Formatar(decimal valor) => valor.ToString(CultureInfo.InvariantCulture);

    private static bool Igual(string primeiro, string segundo) =>
        string.Equals(primeiro, segundo, StringComparison.Ordinal);

    private static void EscreverUso() => Console.Error.WriteLine(
        "Uso: modelo <xlsx-absoluto> | modelo-v2 <xlsx-absoluto> | preparar-original <origem.xlsx-absoluto> <diretorio-novo-absoluto> <referencia-ISO> | exportar-selecao <diretorio-trabalho> <diretorio-novo> | validar <xlsx-absoluto> | previa <xlsx-absoluto> | " +
        "aplicar <xlsx-absoluto> <banco-absoluto> <backup-absoluto> <loteId> <digest-SHA256> <revisao> [--manifesto <json-absoluto>] | " +
        "consultar-lote <banco-absoluto> <loteId> | backup <origem-absoluta> <destino-novo-absoluto> | " +
        "restaurar <backup-absoluto> <destino-absoluto> --confirmar-destino <mesmo-destino-absoluto>");
}
