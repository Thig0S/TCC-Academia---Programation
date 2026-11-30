using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VendasEmAberto.Aplicacao.Comum.Identificadores;
using VendasEmAberto.Aplicacao.Persistencia;
using VendasEmAberto.Dominio.Recebimentos;
using VendasEmAberto.Dominio.Valores;
using VendasEmAberto.Dominio.Vendas;
using VendasEmAberto.Infraestrutura.Composicao;
using VendasEmAberto.Infraestrutura.Importacao;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite.Entidades;

namespace VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

/// <summary>
/// Aplica um lote previamente conferido em um banco local vazio, persistindo o
/// snapshot financeiro e toda a proveniência na mesma transação SQLite imediata.
/// </summary>
public sealed class AplicadorLoteImportacaoSqlite
{
    private readonly BackupBancoSqlite _backup;
    private readonly AbridorVendasSqlite _abridor = new();
    private readonly LeitorVendasSqlite _leitor = new();
    private readonly IGeradorIdentificadores _geradorIdentificadores;
    private readonly IIntervencaoTransacionalAplicacaoLoteSqlite? _intervencaoTeste;

    public AplicadorLoteImportacaoSqlite()
        : this(new BackupBancoSqlite(), new GeradorIdentificadoresGuid())
    {
    }

    internal AplicadorLoteImportacaoSqlite(
        BackupBancoSqlite backup,
        IGeradorIdentificadores geradorIdentificadores,
        IIntervencaoTransacionalAplicacaoLoteSqlite? intervencaoTeste = null)
    {
        _backup = backup ?? throw new ArgumentNullException(nameof(backup));
        _geradorIdentificadores = geradorIdentificadores ??
                                  throw new ArgumentNullException(nameof(geradorIdentificadores));
        _intervencaoTeste = intervencaoTeste;
    }

    public async Task<ResultadoAplicacaoLoteSqlite> AplicarAsync(
        string caminhoBancoAbsoluto,
        string caminhoBackupVerificadoAbsoluto,
        PlanilhaImportacaoV1 planilha,
        string loteIdConfirmado,
        string digestSha256Confirmado,
        long revisaoEsperada,
        CancellationToken cancellationToken = default)
    {
        if (!CaminhoBancoSqlite.TentarNormalizar(caminhoBancoAbsoluto, out var caminhoBanco, out _) ||
            !CaminhoBancoSqlite.TentarNormalizar(
                caminhoBackupVerificadoAbsoluto,
                out var caminhoBackup,
                out _) ||
            CaminhosIguais(caminhoBanco, caminhoBackup))
        {
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.CaminhoInvalido);
        }

        if (revisaoEsperada < 0)
        {
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoInvalida);
        }

        var preparacao = TentarPrepararLote(
            planilha,
            loteIdConfirmado,
            digestSha256Confirmado,
            cancellationToken);
        if (preparacao.Lote is null)
        {
            return Resultado(preparacao.CodigoFalha);
        }

        return await AplicarPreparadoAsync(
            caminhoBancoAbsoluto,
            caminhoBackupVerificadoAbsoluto,
            revisaoEsperada,
            preparacao.Lote,
            cancellationToken);
    }

    public async Task<ResultadoAplicacaoLoteSqlite> AplicarV2Async(
        string caminhoBancoAbsoluto,
        string caminhoBackupVerificadoAbsoluto,
        PlanilhaImportacaoV2 planilha,
        ManifestoSelecaoPlanilhaV1 manifesto,
        string loteIdConfirmado,
        string digestSha256Confirmado,
        long revisaoEsperada,
        CancellationToken cancellationToken = default)
    {
        if (planilha is null || manifesto is null || string.IsNullOrWhiteSpace(loteIdConfirmado) ||
            string.IsNullOrWhiteSpace(digestSha256Confirmado) || revisaoEsperada < 0)
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoInvalida);

        PreviaPlanilhaImportacaoV2 previaV2;
        try
        {
            previaV2 = CriadorPreviaPlanilhaImportacaoV2.Criar(planilha, manifesto);
        }
        catch (Exception excecao) when (excecao is InvalidDataException or ArgumentException or OverflowException or InvalidOperationException)
        {
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.PreviaInvalida);
        }

        if (!previaV2.PodeAplicar)
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.PreviaInvalida);
        if (!string.Equals(previaV2.LoteId, loteIdConfirmado, StringComparison.Ordinal) ||
            !string.Equals(previaV2.DigestSha256, digestSha256Confirmado, StringComparison.Ordinal))
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoInvalida);

        var origensFisicas = Linhas(planilha, "Origens").Select(linha => new OrigemFisicaImportacaoV2Linha
        {
            LoteId = previaV2.LoteId!,
            AbaOriginal = TextoObrigatorio(linha, "abaOriginal"),
            LinhaOriginal = checked((int)InteiroObrigatorio(linha, "linhaOriginal")),
            Decisao = TextoObrigatorio(linha, "decisao"),
            JustificativaCodigo = TextoOpcional(linha, "justificativaCodigo")
        }).ToArray();
        var vinculos = Linhas(planilha, "VinculosOrigens").Select(linha => new VinculoOrigemImportacaoV2Linha
        {
            LoteId = previaV2.LoteId!,
            AbaOriginal = TextoObrigatorio(linha, "abaOriginal"),
            LinhaOriginal = checked((int)InteiroObrigatorio(linha, "linhaOriginal")),
            TipoRegistro = TextoObrigatorio(linha, "tipoRegistro"),
            EntidadeOrigemId = TextoObrigatorio(linha, "entidadeOrigemId"),
            Papel = TextoObrigatorio(linha, "papel"),
            AbaCanonica = TextoObrigatorio(linha, "abaCanonica"),
            LinhaCanonica = checked((int)InteiroObrigatorio(linha, "linhaCanonica"))
        }).ToArray();
        var totaisV2 = previaV2.Resumos.Select(resumo => new TotalLoteImportacaoV2Linha
        {
            LoteId = previaV2.LoteId!,
            Escopo = resumo.Escopo,
            CodigoEscopo = resumo.CodigoEscopo,
            LinhasOriginaisConferidas = resumo.Escopo == "Aba"
                ? checked((int)InteiroObrigatorio(Linhas(planilha, "Lote").Single(linha =>
                    TextoObrigatorio(linha, "escopoConferencia") == resumo.Escopo &&
                    TextoObrigatorio(linha, "codigoEscopo") == resumo.CodigoEscopo), "linhasOriginaisConferidas"))
                : null,
            QuantidadeVendas = resumo.Totais.QuantidadeVendas,
            QuantidadeParcelas = resumo.Totais.QuantidadeParcelas,
            QuantidadeRecebimentos = resumo.Totais.QuantidadeRecebimentos,
            TotalBaseCentavos = ConverterTotal(resumo.Totais.TotalBaseCentavos),
            TotalRecebidoDatadoCentavos = ConverterTotal(resumo.Totais.TotalRecebidoDatadoCentavos),
            TotalRecebidoSemDataCentavos = ConverterTotal(resumo.Totais.TotalRecebidoSemDataCentavos),
            TotalAcrescimosCentavos = ConverterTotal(resumo.Totais.TotalAcrescimosCentavos)
        }).ToArray();

        var loteLinha = Linhas(planilha, "Lote").First();
        var planilhaFinanceira = ValidadorSemanticoPlanilhaImportacaoV2.CriarModeloFinanceiroV1(
            planilha,
            Linhas(planilha, "Origens").ToDictionary(
                linha => (TextoObrigatorio(linha, "abaOriginal"), InteiroObrigatorio(linha, "linhaOriginal")),
                linha => linha),
            Linhas(planilha, "VinculosOrigens"));
        LotePreparado loteFinanceiro;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var previaFinanceira = CriadorPreviaPlanilhaImportacaoV1.Criar(planilhaFinanceira);
            if (previaFinanceira.LoteId != previaV2.LoteId || !previaFinanceira.DataReferencia.HasValue)
                return Resultado(CodigoResultadoAplicacaoLoteSqlite.PreviaInvalida);
            loteFinanceiro = PrepararLote(planilhaFinanceira, previaFinanceira);
        }
        catch (OperationCanceledException)
        {
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.Cancelado);
        }
        catch (Exception excecao) when (excecao is InvalidDataException or ArgumentException or OverflowException or InvalidOperationException)
        {
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.CandidatoInvalido);
        }

        var loteV2 = loteFinanceiro with
        {
            DigestSha256 = previaV2.DigestSha256,
            VersaoFormato = 2,
            Finalidade = TextoObrigatorio(loteLinha, "finalidade"),
            EscopoSelecao = TextoObrigatorio(loteLinha, "escopoSelecao"),
            HashFonteSha256 = TextoObrigatorio(loteLinha, "hashFonteSha256"),
            DigestManifestoSha256 = TextoObrigatorio(loteLinha, "digestManifestoSha256"),
            Origens = [],
            OrigemFisicaV2 = origensFisicas,
            VinculoOrigemV2 = vinculos,
            TotalLoteV2 = totaisV2
        };

        return await AplicarPreparadoAsync(
            caminhoBancoAbsoluto,
            caminhoBackupVerificadoAbsoluto,
            revisaoEsperada,
            loteV2,
            cancellationToken);
    }

    private async Task<ResultadoAplicacaoLoteSqlite> AplicarPreparadoAsync(
        string caminhoBancoAbsoluto,
        string caminhoBackupVerificadoAbsoluto,
        long revisaoEsperada,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        if (!CaminhoBancoSqlite.TentarNormalizar(caminhoBancoAbsoluto, out var caminhoBanco, out _) ||
            !CaminhoBancoSqlite.TentarNormalizar(caminhoBackupVerificadoAbsoluto, out var caminhoBackup, out _) ||
            CaminhosIguais(caminhoBanco, caminhoBackup))
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.CaminhoInvalido);
        if (revisaoEsperada < 0) return Resultado(CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoInvalida);

        if (!File.Exists(caminhoBanco) || Directory.Exists(caminhoBanco))
        {
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.BancoAusente);
        }

        var lease = LeaseBancoSqlite.TentarAdquirir(caminhoBanco);
        if (lease is null)
        {
            return Resultado(CodigoResultadoAplicacaoLoteSqlite.BancoOcupado);
        }

        await using (lease)
        {
            var resultadoAbertura = await _abridor.AbrirAsync(caminhoBanco, cancellationToken);
            if (resultadoAbertura is ResultadoArmazenamento<SessaoVendasSqlite>.Falha falhaAbertura)
            {
                return Resultado(MapearFalhaAbertura(falhaAbertura.Erro.Codigo));
            }

            await using var sessao =
                ((ResultadoArmazenamento<SessaoVendasSqlite>.Sucesso)resultadoAbertura).Valor;
            var contexto = sessao.Contexto;
            var conexao = (SqliteConnection)contexto.Database.GetDbConnection();

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var lotePreexistente = await LeitorRegistroLoteImportacaoSqlite.LerAsync(
                    conexao,
                    transacao: null,
                    lote.LoteId,
                    cancellationToken);
                var reconhecimento = ReconhecerLote(lotePreexistente, lote);
                if (reconhecimento is not null)
                {
                    return reconhecimento;
                }

                var estadoBackup = await _backup.VerificarAsync(caminhoBackup, cancellationToken);
                if (estadoBackup.Codigo != CodigoResultadoBackupSqlite.Verificado)
                {
                    return Resultado(MapearFalhaBackup(estadoBackup.Codigo));
                }

                await using var transacaoSqlite = conexao.BeginTransaction(deferred: false);
                var transacaoContexto = await contexto.Database.UseTransactionAsync(
                    transacaoSqlite,
                    cancellationToken);
                if (transacaoContexto is null)
                {
                    throw new InvalidOperationException("A transação SQLite não foi associada ao contexto.");
                }

                await using (transacaoContexto)
                {
                    var loteNaTransacao = await LeitorRegistroLoteImportacaoSqlite.LerAsync(
                        conexao,
                        transacaoSqlite,
                        lote.LoteId,
                        cancellationToken);
                    reconhecimento = ReconhecerLote(loteNaTransacao, lote);
                    if (reconhecimento is not null)
                    {
                        return reconhecimento;
                    }

                    var estadoAtual = await _leitor.CarregarNaTransacaoAtualAsync(
                        contexto,
                        lote.DataReferencia,
                        cancellationToken);
                    if (estadoAtual is ResultadoArmazenamento<SnapshotVendas>.Falha falhaEstado)
                    {
                        return Resultado(MapearFalhaAbertura(falhaEstado.Erro.Codigo));
                    }

                    var snapshotAtual = ((ResultadoArmazenamento<SnapshotVendas>.Sucesso)estadoAtual).Valor;
                    if (snapshotAtual.Revisao != revisaoEsperada)
                    {
                        return Resultado(CodigoResultadoAplicacaoLoteSqlite.RevisaoDivergente);
                    }

                    if (snapshotAtual.Revisao == long.MaxValue)
                    {
                        return Resultado(CodigoResultadoAplicacaoLoteSqlite.LimiteRevisaoExcedido);
                    }

                    if (snapshotAtual.Conjunto.Vendas.Count != 0 ||
                        await HaRegistrosPersistidosAsync(conexao, transacaoSqlite, cancellationToken))
                    {
                        var codigoDestinoPopulado = await ExisteLoteImportacaoAsync(
                            conexao,
                            transacaoSqlite,
                            cancellationToken)
                            ? CodigoResultadoAplicacaoLoteSqlite.ConflitoLote
                            : CodigoResultadoAplicacaoLoteSqlite.DestinoNaoVazio;
                        return Resultado(codigoDestinoPopulado);
                    }

                    if (!await BackupBancoSqlite.ConteudoEquivalenteAsync(
                            caminhoBanco,
                            caminhoBackup,
                            cancellationToken))
                    {
                        return Resultado(CodigoResultadoAplicacaoLoteSqlite.BackupNaoCorrespondeAoDestino);
                    }

                    var novaRevisao = snapshotAtual.Revisao + 1;
                    if (await AtualizarRevisaoAsync(
                            conexao,
                            transacaoSqlite,
                            snapshotAtual.Revisao,
                            novaRevisao,
                            cancellationToken) != 1)
                    {
                        return Resultado(CodigoResultadoAplicacaoLoteSqlite.RevisaoDivergente);
                    }

                    await GravarLoteAsync(conexao, transacaoSqlite, lote, novaRevisao, cancellationToken);
                    await GravarIdentificadoresAsync(conexao, transacaoSqlite, lote, cancellationToken);
                    await GravarVendasAsync(conexao, transacaoSqlite, lote, cancellationToken);
                    if (_intervencaoTeste is not null)
                    {
                        await _intervencaoTeste.DepoisDeGravarVendasAsync(cancellationToken);
                    }

                    await GravarParcelasAsync(conexao, transacaoSqlite, lote, cancellationToken);
                    await GravarRecebimentosAsync(conexao, transacaoSqlite, lote, cancellationToken);
                    await GravarAlocacoesAsync(conexao, transacaoSqlite, lote, cancellationToken);
                    await GravarOrigensAsync(conexao, transacaoSqlite, lote, cancellationToken);
                    await GravarMapeamentosAsync(conexao, transacaoSqlite, lote, cancellationToken);
                    await GravarTotaisAsync(conexao, transacaoSqlite, lote, cancellationToken);
                    await GravarProvenienciaV2Async(conexao, transacaoSqlite, lote, cancellationToken);

                    cancellationToken.ThrowIfCancellationRequested();
                    var reaberturaNaTransacao = await _leitor.CarregarNaTransacaoAtualAsync(
                        contexto,
                        lote.DataReferencia,
                        cancellationToken);
                    if (reaberturaNaTransacao is not ResultadoArmazenamento<SnapshotVendas>.Sucesso snapshotGravado ||
                        snapshotGravado.Valor.Revisao != novaRevisao ||
                        !ConjuntoCorrespondeAoLote(snapshotGravado.Valor.Conjunto, lote.Vendas))
                    {
                        return Resultado(CodigoResultadoAplicacaoLoteSqlite.CandidatoInvalido);
                    }

                    try
                    {
                        if (_intervencaoTeste is null)
                        {
                            await transacaoContexto.CommitAsync(cancellationToken);
                        }
                        else
                        {
                            await _intervencaoTeste.ConfirmarAsync(transacaoContexto, cancellationToken);
                        }
                    }
                    catch (Exception)
                    {
                        return Resultado(CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoIndeterminada);
                    }

                    return new ResultadoAplicacaoLoteSqlite(
                        CodigoResultadoAplicacaoLoteSqlite.Aplicado,
                        novaRevisao);
                }
            }
            catch (OperationCanceledException)
            {
                return Resultado(CodigoResultadoAplicacaoLoteSqlite.Cancelado);
            }
            catch (SqliteException excecao) when (EhBancoOcupado(excecao))
            {
                return Resultado(CodigoResultadoAplicacaoLoteSqlite.BancoOcupado);
            }
            catch (SqliteException excecao) when (EhAcessoNegado(excecao))
            {
                return Resultado(CodigoResultadoAplicacaoLoteSqlite.AcessoNegado);
            }
            catch (SqliteException excecao) when (EhSchemaIncompativel(excecao))
            {
                return Resultado(CodigoResultadoAplicacaoLoteSqlite.SchemaIncompativel);
            }
            catch (SqliteException excecao) when (EhViolacaoDeConstraint(excecao))
            {
                return Resultado(CodigoResultadoAplicacaoLoteSqlite.CandidatoInvalido);
            }
            catch (SqliteException)
            {
                return Resultado(CodigoResultadoAplicacaoLoteSqlite.FalhaArmazenamento);
            }
            catch (UnauthorizedAccessException)
            {
                return Resultado(CodigoResultadoAplicacaoLoteSqlite.AcessoNegado);
            }
            catch (IOException)
            {
                return Resultado(CodigoResultadoAplicacaoLoteSqlite.FalhaArmazenamento);
            }
        }
    }

    private (LotePreparado? Lote, CodigoResultadoAplicacaoLoteSqlite CodigoFalha) TentarPrepararLote(
        PlanilhaImportacaoV1 planilha,
        string loteIdConfirmado,
        string digestConfirmado,
        CancellationToken cancellationToken)
    {
        if (planilha is null || string.IsNullOrWhiteSpace(loteIdConfirmado) ||
            string.IsNullOrWhiteSpace(digestConfirmado))
        {
            return (null, CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoInvalida);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var previa = CriadorPreviaPlanilhaImportacaoV1.Criar(planilha);
            if (!previa.PodeAplicar || previa.LoteId is null || !previa.DataReferencia.HasValue)
            {
                return (null, CodigoResultadoAplicacaoLoteSqlite.PreviaInvalida);
            }

            if (!string.Equals(previa.LoteId, loteIdConfirmado, StringComparison.Ordinal) ||
                !string.Equals(previa.DigestSha256, digestConfirmado, StringComparison.Ordinal))
            {
                return (null, CodigoResultadoAplicacaoLoteSqlite.ConfirmacaoInvalida);
            }

            var lote = PrepararLote(planilha, previa);
            return (lote, CodigoResultadoAplicacaoLoteSqlite.Aplicado);
        }
        catch (OperationCanceledException)
        {
            return (null, CodigoResultadoAplicacaoLoteSqlite.Cancelado);
        }
        catch (Exception excecao) when (
            excecao is InvalidDataException or ArgumentException or OverflowException or InvalidOperationException)
        {
            return (null, CodigoResultadoAplicacaoLoteSqlite.CandidatoInvalido);
        }
    }

    private LotePreparado PrepararLote(
        PlanilhaImportacaoV1 planilha,
        PreviaPlanilhaImportacaoV1 previa)
    {
        var ids = CriarMapeamentosIds(planilha);
        var parcelasPorIdOrigem = Linhas(planilha, "Parcelas")
            .ToDictionary(linha => TextoObrigatorio(linha, "parcelaOrigemId"), StringComparer.Ordinal);
        var alocacoesPorRecebimento = Linhas(planilha, "Alocacoes")
            .GroupBy(linha => TextoObrigatorio(linha, "recebimentoOrigemId"), StringComparer.Ordinal)
            .ToDictionary(grupo => grupo.Key, grupo => grupo.ToArray(), StringComparer.Ordinal);
        var recebimentosPorVenda = Linhas(planilha, "Recebimentos")
            .GroupBy(linha => TextoObrigatorio(linha, "vendaOrigemId"), StringComparer.Ordinal)
            .ToDictionary(grupo => grupo.Key, grupo => grupo.ToArray(), StringComparer.Ordinal);
        var parcelasPorVenda = Linhas(planilha, "Parcelas")
            .GroupBy(linha => TextoObrigatorio(linha, "vendaOrigemId"), StringComparer.Ordinal)
            .ToDictionary(grupo => grupo.Key, grupo => grupo.ToArray(), StringComparer.Ordinal);
        var coordenadasVenda = Linhas(planilha, "Origens")
            .Where(linha => TextoObrigatorio(linha, "tipoRegistro") == "Venda" &&
                            TextoObrigatorio(linha, "decisao") == "Incluir")
            .ToDictionary(
                linha => TextoObrigatorio(linha, "vendaOrigemId"),
                linha => (Aba: TextoObrigatorio(linha, "abaOriginal"),
                    Linha: InteiroObrigatorio(linha, "linhaOriginal")),
                StringComparer.Ordinal);
        var ordemAbas = ContratoPlanilhaImportacaoV1.AbasOriginais
            .Select((aba, indice) => (aba, indice))
            .ToDictionary(item => item.aba, item => item.indice, StringComparer.Ordinal);

        var vendas = new List<Venda>();
        var linhasVendas = Linhas(planilha, "Vendas")
            .OrderBy(linha => ordemAbas[coordenadasVenda[TextoObrigatorio(linha, "vendaOrigemId")].Aba])
            .ThenBy(linha => coordenadasVenda[TextoObrigatorio(linha, "vendaOrigemId")].Linha)
            .ToArray();

        foreach (var linhaVenda in linhasVendas)
        {
            var idVendaOrigem = TextoObrigatorio(linhaVenda, "vendaOrigemId");
            var idVenda = ids[idVendaOrigem].IdInterno;
            var linhasParcelas = parcelasPorVenda[idVendaOrigem]
                .OrderBy(linha => InteiroObrigatorio(linha, "numero"))
                .ToArray();
            var parcelas = linhasParcelas.Select(linha => new DadosReconstrucaoParcela(
                ids[TextoObrigatorio(linha, "parcelaOrigemId")].IdInterno,
                checked((int)InteiroObrigatorio(linha, "numero")),
                CriarDinheiro(InteiroObrigatorio(linha, "valorBaseCentavos")),
                DataObrigatoria(linha, "vencimento"))).ToArray();

            var recebimentos = new List<DadosReconstrucaoRecebimento>();
            foreach (var linhaRecebimento in recebimentosPorVenda.GetValueOrDefault(idVendaOrigem, [])
                         .OrderBy(linha => InteiroObrigatorio(linha, "ordemRegistro")))
            {
                var idRecebimentoOrigem = TextoObrigatorio(linhaRecebimento, "recebimentoOrigemId");
                var alocacoes = alocacoesPorRecebimento[idRecebimentoOrigem]
                    .OrderBy(linha => InteiroObrigatorio(linha, "ordem"))
                    .Select(linha => new DadosReconstrucaoAlocacao(
                        ids[TextoObrigatorio(linha, "parcelaOrigemId")].IdInterno,
                        CriarDinheiro(InteiroObrigatorio(linha, "valorRecebidoAlocadoCentavos"))))
                    .ToArray();
                var acrescimo = 0L;
                foreach (var linhaAlocacao in alocacoesPorRecebimento[idRecebimentoOrigem])
                {
                    var parcelaOrigemId = TextoObrigatorio(linhaAlocacao, "parcelaOrigemId");
                    var valorAlocado = InteiroObrigatorio(linhaAlocacao, "valorRecebidoAlocadoCentavos");
                    var valorBase = InteiroObrigatorio(parcelasPorIdOrigem[parcelaOrigemId], "valorBaseCentavos");
                    acrescimo = checked(acrescimo + Math.Max(0, valorAlocado - valorBase));
                }

                var origem = TextoObrigatorio(linhaRecebimento, "tipo") switch
                {
                    "Entrada" => OrigemRecebimento.Entrada,
                    "Historico" => OrigemRecebimento.HistoricoImportado,
                    _ => throw new InvalidDataException()
                };
                var data = ValorOpcional<DateOnly>(linhaRecebimento, "data");
                var formaTexto = TextoOpcional(linhaRecebimento, "forma");
                recebimentos.Add(new DadosReconstrucaoRecebimento(
                    ids[idRecebimentoOrigem].IdInterno,
                    data,
                    formaTexto is null ? null : ConverterForma(formaTexto),
                    CriarDinheiro(InteiroObrigatorio(linhaRecebimento, "valorRecebidoCentavos")),
                    origem,
                    CriarDinheiro(acrescimo),
                    null,
                    alocacoes));
            }

            var cliente = DadosClienteVenda.CriarImportado(
                TextoObrigatorio(linhaVenda, "nome"),
                TextoOpcional(linhaVenda, "cpf"),
                TextoOpcional(linhaVenda, "telefone"),
                TextoOpcional(linhaVenda, "descricao"));
            if (cliente is not ResultadoDominio<DadosClienteVenda>.Sucesso clienteValido)
            {
                throw new InvalidDataException();
            }

            var dadosVenda = new DadosReconstrucaoVenda(
                idVenda,
                ConverterStatus(TextoObrigatorio(linhaVenda, "origemAdministrativa")),
                clienteValido.Valor,
                DataObrigatoria(linhaVenda, "dataVenda"),
                CriarDinheiro(parcelas.Sum(parcela => parcela.ValorBase.Centavos)),
                parcelas,
                recebimentos);
            if (Venda.ReconstruirLegado(dadosVenda, previa.DataReferencia!.Value) is
                not ResultadoDominio<Venda>.Sucesso vendaValida)
            {
                throw new InvalidDataException();
            }

            vendas.Add(vendaValida.Valor);
        }

        var conjunto = ConjuntoVendas.Criar(vendas);
        if (conjunto is not ResultadoDominio<ConjuntoVendas>.Sucesso conjuntoValido ||
            !TotaisCorrespondem(conjuntoValido.Valor.Vendas, previa.Totais))
        {
            throw new InvalidDataException();
        }

        var metadados = Linhas(planilha, "Lote").First();
        var identificadorVersaoOrigem = TextoObrigatorio(metadados, "identificadorVersaoOrigem");
        var origens = Linhas(planilha, "Origens")
            .Select(linha => new OrigemImportacaoLinha
            {
                LoteId = previa.LoteId!,
                AbaOriginal = TextoObrigatorio(linha, "abaOriginal"),
                LinhaOriginal = checked((int)InteiroObrigatorio(linha, "linhaOriginal")),
                TipoRegistro = TextoObrigatorio(linha, "tipoRegistro"),
                VendaOrigemId = TextoOpcional(linha, "vendaOrigemId"),
                ParcelaOrigemId = TextoOpcional(linha, "parcelaOrigemId"),
                RecebimentoOrigemId = TextoOpcional(linha, "recebimentoOrigemId"),
                Decisao = TextoObrigatorio(linha, "decisao"),
                AbaCanonica = TextoOpcional(linha, "abaCanonica"),
                LinhaCanonica = ValorOpcional<long>(linha, "linhaCanonica") is { } canonica
                    ? checked((int)canonica)
                    : null,
                JustificativaCodigo = TextoOpcional(linha, "justificativaCodigo")
            })
            .ToArray();

        var totais = previa.Resumos.Select(resumo => new TotalLoteImportacaoLinha
        {
            LoteId = previa.LoteId!,
            Escopo = resumo.Escopo,
            CodigoEscopo = resumo.CodigoEscopo,
            LinhasOriginaisConferidas = resumo.Escopo == "Aba"
                ? checked((int)InteiroObrigatorio(
                    Linhas(planilha, "Lote").Single(linha =>
                        TextoObrigatorio(linha, "escopoConferencia") == resumo.Escopo &&
                        TextoObrigatorio(linha, "codigoEscopo") == resumo.CodigoEscopo),
                    "linhasOriginaisConferidas"))
                : null,
            QuantidadeVendas = resumo.Totais.QuantidadeVendas,
            QuantidadeParcelas = resumo.Totais.QuantidadeParcelas,
            QuantidadeRecebimentos = resumo.Totais.QuantidadeRecebimentos,
            TotalBaseCentavos = ConverterTotal(resumo.Totais.TotalBaseCentavos),
            TotalRecebidoDatadoCentavos = ConverterTotal(resumo.Totais.TotalRecebidoDatadoCentavos),
            TotalRecebidoSemDataCentavos = ConverterTotal(resumo.Totais.TotalRecebidoSemDataCentavos),
            TotalAcrescimosCentavos = ConverterTotal(resumo.Totais.TotalAcrescimosCentavos)
        }).ToArray();

        return new LotePreparado(
            previa.LoteId!,
            previa.DigestSha256,
            previa.DataReferencia!.Value,
            identificadorVersaoOrigem,
            conjuntoValido.Valor.Vendas,
            ids.Values.ToArray(),
            origens,
            totais);
    }

    private IReadOnlyDictionary<string, MapeamentoOrigemLinha> CriarMapeamentosIds(
        PlanilhaImportacaoV1 planilha)
    {
        var entradas = new List<(string IdOrigem, TipoIdentificadorPersistido Tipo)>();
        entradas.AddRange(Linhas(planilha, "Vendas").Select(linha =>
            (TextoObrigatorio(linha, "vendaOrigemId"), TipoIdentificadorPersistido.Venda)));
        entradas.AddRange(Linhas(planilha, "Parcelas").Select(linha =>
            (TextoObrigatorio(linha, "parcelaOrigemId"), TipoIdentificadorPersistido.Parcela)));
        entradas.AddRange(Linhas(planilha, "Recebimentos").Select(linha =>
            (TextoObrigatorio(linha, "recebimentoOrigemId"), TipoIdentificadorPersistido.Recebimento)));

        var resultado = new Dictionary<string, MapeamentoOrigemLinha>(StringComparer.Ordinal);
        var idsInternos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entrada in entradas.OrderBy(item => item.Tipo).ThenBy(item => item.IdOrigem, StringComparer.Ordinal))
        {
            if (!resultado.TryAdd(entrada.IdOrigem, new MapeamentoOrigemLinha()))
            {
                throw new InvalidDataException();
            }

            var idInterno = _geradorIdentificadores.Gerar();
            if (string.IsNullOrWhiteSpace(idInterno) || !idsInternos.Add(idInterno))
            {
                throw new InvalidDataException();
            }

            resultado[entrada.IdOrigem] = new MapeamentoOrigemLinha
            {
                IdOrigem = entrada.IdOrigem,
                TipoRegistro = entrada.Tipo,
                IdInterno = idInterno
            };
        }

        return resultado;
    }

    private static async Task<bool> HaRegistrosPersistidosAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        CancellationToken cancellationToken)
    {
        string[] tabelas =
        [
            "Identificadores",
            "Vendas",
            "Parcelas",
            "Recebimentos",
            "Alocacoes",
            "LotesImportacao",
            "TotaisLoteImportacao",
            "OrigensFisicasImportacaoV2",
            "VinculosOrigensImportacaoV2",
            "TotaisLoteImportacaoV2",
            "OrigensImportacao",
            "MapeamentosOrigem"
        ];

        foreach (var tabela in tabelas)
        {
            await using var comando = conexao.CreateCommand();
            comando.Transaction = transacao;
            comando.CommandText = $"SELECT COUNT(*) FROM \"{tabela}\";";
            if (Convert.ToInt64(await comando.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<bool> ExisteLoteImportacaoAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        CancellationToken cancellationToken)
    {
        await using var comando = conexao.CreateCommand();
        comando.Transaction = transacao;
        comando.CommandText = "SELECT EXISTS (SELECT 1 FROM LotesImportacao LIMIT 1);";
        return Convert.ToInt64(await comando.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) != 0;
    }

    private static async Task<int> AtualizarRevisaoAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        long esperada,
        long nova,
        CancellationToken cancellationToken) =>
        await ExecutarAsync(
            conexao,
            transacao,
            "UPDATE EstadoArmazenamento SET Revisao = $nova WHERE Id = 1 AND Revisao = $esperada;",
            cancellationToken,
            ("$nova", nova),
            ("$esperada", esperada));

    private static async Task GravarLoteAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        long revisao,
        CancellationToken cancellationToken) =>
        await ExecutarAsync(
            conexao,
            transacao,
            """
            INSERT INTO LotesImportacao
                (LoteId, DigestSha256, VersaoFormato, DataReferencia, IdentificadorVersaoOrigem, RevisaoConfirmada,
                 Finalidade, EscopoSelecao, HashFonteSha256, DigestManifestoSha256)
            VALUES
                ($loteId, $digest, $versao, $referencia, $versaoOrigem, $revisao,
                 $finalidade, $escopo, $hashFonte, $digestManifesto);
            """,
            cancellationToken,
            ("$loteId", lote.LoteId),
            ("$digest", lote.DigestSha256),
            ("$versao", lote.VersaoFormato),
            ("$referencia", FormatarData(lote.DataReferencia)),
            ("$versaoOrigem", lote.IdentificadorVersaoOrigem),
            ("$revisao", revisao),
            ("$finalidade", lote.Finalidade),
            ("$escopo", lote.EscopoSelecao),
            ("$hashFonte", lote.HashFonteSha256),
            ("$digestManifesto", lote.DigestManifestoSha256));

    private static async Task GravarIdentificadoresAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        foreach (var mapeamento in lote.Mapeamentos)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ExecutarAsync(
                conexao,
                transacao,
                "INSERT INTO Identificadores (Id, Tipo) VALUES ($id, $tipo);",
                cancellationToken,
                ("$id", mapeamento.IdInterno),
                ("$tipo", (int)mapeamento.TipoRegistro));
        }
    }

    private static async Task GravarVendasAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        for (var ordem = 0; ordem < lote.Vendas.Count; ordem++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var venda = lote.Vendas[ordem];
            await ExecutarAsync(
                conexao,
                transacao,
                """
                INSERT INTO Vendas
                    (Id, Ordem, StatusAdministrativo, Proveniencia, ClienteNome, ClienteCpf, ClienteTelefone,
                     ClienteDescricao, DataVenda, ValorTotalBaseCentavos)
                VALUES
                    ($id, $ordem, $status, $proveniencia, $nome, $cpf, $telefone, $descricao, $data, $valorBase);
                """,
                cancellationToken,
                ("$id", venda.Id),
                ("$ordem", ordem),
                ("$status", (int)venda.StatusAdministrativo),
                ("$proveniencia", (int)venda.Proveniencia),
                ("$nome", venda.Cliente.Nome),
                ("$cpf", venda.Cliente.Cpf),
                ("$telefone", venda.Cliente.Telefone),
                ("$descricao", venda.Cliente.Descricao),
                ("$data", FormatarData(venda.DataVenda)),
                ("$valorBase", venda.ValorTotalBase.Centavos));
        }
    }

    private static async Task GravarParcelasAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        foreach (var venda in lote.Vendas)
        {
            for (var indice = 0; indice < venda.Parcelas.Count; indice++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var parcela = venda.Parcelas[indice];
                await ExecutarAsync(
                    conexao,
                    transacao,
                    """
                    INSERT INTO Parcelas (Id, VendaId, Numero, ValorBaseCentavos, Vencimento)
                    VALUES ($id, $vendaId, $numero, $valorBase, $vencimento);
                    """,
                    cancellationToken,
                    ("$id", parcela.Id),
                    ("$vendaId", venda.Id),
                    ("$numero", parcela.Numero),
                    ("$valorBase", parcela.ValorBase.Centavos),
                    ("$vencimento", FormatarData(parcela.Vencimento)));
            }
        }
    }

    private static async Task GravarRecebimentosAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        foreach (var venda in lote.Vendas)
        {
            for (var ordem = 0; ordem < venda.Recebimentos.Count; ordem++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var recebimento = venda.Recebimentos[ordem];
                await ExecutarAsync(
                    conexao,
                    transacao,
                    """
                    INSERT INTO Recebimentos
                        (Id, VendaId, Ordem, Data, Forma, Origem, Proveniencia,
                         ValorCentavos, AcrescimoCentavos, Observacao)
                    VALUES
                        ($id, $vendaId, $ordem, $data, $forma, $origem, $proveniencia,
                         $valor, $acrescimo, $observacao);
                    """,
                    cancellationToken,
                    ("$id", recebimento.Id),
                    ("$vendaId", venda.Id),
                    ("$ordem", ordem),
                    ("$data", recebimento.Data is { } data ? FormatarData(data) : DBNull.Value),
                    ("$forma", recebimento.Forma is { } forma ? (int)forma : DBNull.Value),
                    ("$origem", (int)recebimento.Origem),
                    ("$proveniencia", (int)recebimento.Proveniencia),
                    ("$valor", recebimento.Valor.Centavos),
                    ("$acrescimo", recebimento.Acrescimo.Centavos),
                    ("$observacao", recebimento.Observacao));
            }
        }
    }

    private static async Task GravarAlocacoesAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        foreach (var venda in lote.Vendas)
        {
            foreach (var recebimento in venda.Recebimentos)
            {
                for (var ordem = 0; ordem < recebimento.Alocacoes.Count; ordem++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var alocacao = recebimento.Alocacoes[ordem];
                    await ExecutarAsync(
                        conexao,
                        transacao,
                        """
                        INSERT INTO Alocacoes (RecebimentoId, Ordem, VendaId, ParcelaId, ValorCentavos)
                        VALUES ($recebimentoId, $ordem, $vendaId, $parcelaId, $valor);
                        """,
                        cancellationToken,
                        ("$recebimentoId", recebimento.Id),
                        ("$ordem", ordem),
                        ("$vendaId", venda.Id),
                        ("$parcelaId", alocacao.ParcelaId),
                        ("$valor", alocacao.Valor.Centavos));
                }
            }
        }
    }

    private static async Task GravarOrigensAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        foreach (var origem in lote.Origens)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ExecutarAsync(
                conexao,
                transacao,
                """
                INSERT INTO OrigensImportacao
                    (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, VendaOrigemId, ParcelaOrigemId,
                     RecebimentoOrigemId, Decisao, AbaCanonica, LinhaCanonica, JustificativaCodigo)
                VALUES
                    ($loteId, $aba, $linha, $tipo, $venda, $parcela, $recebimento, $decisao,
                     $abaCanonica, $linhaCanonica, $justificativa);
                """,
                cancellationToken,
                ("$loteId", origem.LoteId),
                ("$aba", origem.AbaOriginal),
                ("$linha", origem.LinhaOriginal),
                ("$tipo", origem.TipoRegistro),
                ("$venda", origem.VendaOrigemId),
                ("$parcela", origem.ParcelaOrigemId),
                ("$recebimento", origem.RecebimentoOrigemId),
                ("$decisao", origem.Decisao),
                ("$abaCanonica", origem.AbaCanonica),
                ("$linhaCanonica", origem.LinhaCanonica),
                ("$justificativa", origem.JustificativaCodigo));
        }
    }

    private static async Task GravarMapeamentosAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        foreach (var mapeamento in lote.Mapeamentos)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ExecutarAsync(
                conexao,
                transacao,
                """
                INSERT INTO MapeamentosOrigem (LoteId, IdOrigem, TipoRegistro, IdInterno)
                VALUES ($loteId, $idOrigem, $tipo, $idInterno);
                """,
                cancellationToken,
                ("$loteId", lote.LoteId),
                ("$idOrigem", mapeamento.IdOrigem),
                ("$tipo", (int)mapeamento.TipoRegistro),
                ("$idInterno", mapeamento.IdInterno));
        }
    }

    private static async Task GravarTotaisAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        if (lote.VersaoFormato == 2) return;
        foreach (var total in lote.Totais)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ExecutarAsync(
                conexao,
                transacao,
                """
                INSERT INTO TotaisLoteImportacao
                    (LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                     QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                     TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
                VALUES
                    ($loteId, $escopo, $codigo, $linhas, $vendas, $parcelas, $recebimentos,
                     $base, $datado, $semData, $acrescimos);
                """,
                cancellationToken,
                ("$loteId", total.LoteId),
                ("$escopo", total.Escopo),
                ("$codigo", total.CodigoEscopo),
                ("$linhas", total.LinhasOriginaisConferidas),
                ("$vendas", total.QuantidadeVendas),
                ("$parcelas", total.QuantidadeParcelas),
                ("$recebimentos", total.QuantidadeRecebimentos),
                ("$base", total.TotalBaseCentavos),
                ("$datado", total.TotalRecebidoDatadoCentavos),
                ("$semData", total.TotalRecebidoSemDataCentavos),
                ("$acrescimos", total.TotalAcrescimosCentavos));
        }
    }

    private static async Task GravarProvenienciaV2Async(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        LotePreparado lote,
        CancellationToken cancellationToken)
    {
        if (lote.VersaoFormato != 2) return;
        foreach (var origem in lote.OrigensFisicasV2)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ExecutarAsync(conexao, transacao,
                "INSERT INTO OrigensFisicasImportacaoV2 (LoteId, AbaOriginal, LinhaOriginal, Decisao, JustificativaCodigo) VALUES ($loteId, $aba, $linha, $decisao, $justificativa);",
                cancellationToken,
                ("$loteId", origem.LoteId), ("$aba", origem.AbaOriginal), ("$linha", origem.LinhaOriginal),
                ("$decisao", origem.Decisao), ("$justificativa", origem.JustificativaCodigo));
        }

        foreach (var vinculo in lote.VinculosV2)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ExecutarAsync(conexao, transacao,
                "INSERT INTO VinculosOrigensImportacaoV2 (LoteId, AbaOriginal, LinhaOriginal, TipoRegistro, EntidadeOrigemId, Papel, AbaCanonica, LinhaCanonica) VALUES ($loteId, $aba, $linha, $tipo, $entidade, $papel, $abaCanonica, $linhaCanonica);",
                cancellationToken,
                ("$loteId", vinculo.LoteId), ("$aba", vinculo.AbaOriginal), ("$linha", vinculo.LinhaOriginal),
                ("$tipo", vinculo.TipoRegistro), ("$entidade", vinculo.EntidadeOrigemId), ("$papel", vinculo.Papel),
                ("$abaCanonica", vinculo.AbaCanonica), ("$linhaCanonica", vinculo.LinhaCanonica));
        }

        foreach (var total in lote.TotaisV2)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ExecutarAsync(conexao, transacao,
                """
                INSERT INTO TotaisLoteImportacaoV2
                    (LoteId, Escopo, CodigoEscopo, LinhasOriginaisConferidas, QuantidadeVendas,
                     QuantidadeParcelas, QuantidadeRecebimentos, TotalBaseCentavos,
                     TotalRecebidoDatadoCentavos, TotalRecebidoSemDataCentavos, TotalAcrescimosCentavos)
                VALUES ($loteId, $escopo, $codigo, $linhas, $vendas, $parcelas, $recebimentos,
                        $base, $datado, $semData, $acrescimos);
                """,
                cancellationToken,
                ("$loteId", total.LoteId), ("$escopo", total.Escopo), ("$codigo", total.CodigoEscopo),
                ("$linhas", total.LinhasOriginaisConferidas), ("$vendas", total.QuantidadeVendas),
                ("$parcelas", total.QuantidadeParcelas), ("$recebimentos", total.QuantidadeRecebimentos),
                ("$base", total.TotalBaseCentavos), ("$datado", total.TotalRecebidoDatadoCentavos),
                ("$semData", total.TotalRecebidoSemDataCentavos), ("$acrescimos", total.TotalAcrescimosCentavos));
        }
    }

    private static async Task<int> ExecutarAsync(
        SqliteConnection conexao,
        SqliteTransaction transacao,
        string sql,
        CancellationToken cancellationToken,
        params (string Nome, object? Valor)[] parametros)
    {
        await using var comando = conexao.CreateCommand();
        comando.Transaction = transacao;
        comando.CommandText = sql;
        foreach (var (nome, valor) in parametros)
        {
            comando.Parameters.AddWithValue(nome, valor ?? DBNull.Value);
        }

        return await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    private static bool ConjuntoCorrespondeAoLote(ConjuntoVendas conjunto, IReadOnlyList<Venda> esperado)
    {
        if (conjunto.Vendas.Count != esperado.Count)
        {
            return false;
        }

        for (var indiceVenda = 0; indiceVenda < esperado.Count; indiceVenda++)
        {
            var atual = conjunto.Vendas[indiceVenda];
            var original = esperado[indiceVenda];
            if (!string.Equals(atual.Id, original.Id, StringComparison.Ordinal) ||
                atual.Proveniencia != ProvenienciaVenda.Importada ||
                atual.StatusAdministrativo != original.StatusAdministrativo ||
                atual.DataVenda != original.DataVenda ||
                atual.ValorTotalBase != original.ValorTotalBase ||
                !string.Equals(atual.Cliente.Nome, original.Cliente.Nome, StringComparison.Ordinal) ||
                !string.Equals(atual.Cliente.Cpf, original.Cliente.Cpf, StringComparison.Ordinal) ||
                !string.Equals(atual.Cliente.Telefone, original.Cliente.Telefone, StringComparison.Ordinal) ||
                !string.Equals(atual.Cliente.Descricao, original.Cliente.Descricao, StringComparison.Ordinal) ||
                atual.Parcelas.Count != original.Parcelas.Count ||
                atual.Recebimentos.Count != original.Recebimentos.Count)
            {
                return false;
            }

            for (var indiceParcela = 0; indiceParcela < original.Parcelas.Count; indiceParcela++)
            {
                var parcelaAtual = atual.Parcelas[indiceParcela];
                var parcelaOriginal = original.Parcelas[indiceParcela];
                if (!string.Equals(parcelaAtual.Id, parcelaOriginal.Id, StringComparison.Ordinal) ||
                    parcelaAtual.Numero != parcelaOriginal.Numero ||
                    parcelaAtual.ValorBase != parcelaOriginal.ValorBase ||
                    parcelaAtual.Vencimento != parcelaOriginal.Vencimento)
                {
                    return false;
                }
            }

            for (var indiceRecebimento = 0; indiceRecebimento < original.Recebimentos.Count; indiceRecebimento++)
            {
                var recebimentoAtual = atual.Recebimentos[indiceRecebimento];
                var recebimentoOriginal = original.Recebimentos[indiceRecebimento];
                if (!string.Equals(recebimentoAtual.Id, recebimentoOriginal.Id, StringComparison.Ordinal) ||
                    recebimentoAtual.Proveniencia != ProvenienciaRecebimento.Importado ||
                    recebimentoAtual.Origem != recebimentoOriginal.Origem ||
                    recebimentoAtual.Data != recebimentoOriginal.Data ||
                    recebimentoAtual.Forma != recebimentoOriginal.Forma ||
                    recebimentoAtual.Valor != recebimentoOriginal.Valor ||
                    recebimentoAtual.Acrescimo != recebimentoOriginal.Acrescimo ||
                    recebimentoAtual.Alocacoes.Count != recebimentoOriginal.Alocacoes.Count)
                {
                    return false;
                }

                for (var indiceAlocacao = 0; indiceAlocacao < recebimentoOriginal.Alocacoes.Count; indiceAlocacao++)
                {
                    var alocacaoAtual = recebimentoAtual.Alocacoes[indiceAlocacao];
                    var alocacaoOriginal = recebimentoOriginal.Alocacoes[indiceAlocacao];
                    if (!string.Equals(alocacaoAtual.ParcelaId, alocacaoOriginal.ParcelaId, StringComparison.Ordinal) ||
                        alocacaoAtual.Valor != alocacaoOriginal.Valor)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private static bool TotaisCorrespondem(
        IReadOnlyList<Venda> vendas,
        TotaisPreviaPlanilhaImportacaoV1 totais)
    {
        var parcelas = vendas.SelectMany(venda => venda.Parcelas).ToArray();
        var recebimentos = vendas.SelectMany(venda => venda.Recebimentos).ToArray();
        var baseCentavos = parcelas.Sum(parcela => (decimal)parcela.ValorBase.Centavos);
        var recebidoDatado = recebimentos
            .Where(recebimento => recebimento.Data.HasValue)
            .Sum(recebimento => (decimal)recebimento.Valor.Centavos);
        var recebidoSemData = recebimentos
            .Where(recebimento => !recebimento.Data.HasValue)
            .Sum(recebimento => (decimal)recebimento.Valor.Centavos);
        var acrescimos = recebimentos.Sum(recebimento => (decimal)recebimento.Acrescimo.Centavos);

        return vendas.Count == totais.QuantidadeVendas &&
               parcelas.LongLength == totais.QuantidadeParcelas &&
               recebimentos.LongLength == totais.QuantidadeRecebimentos &&
               baseCentavos == totais.TotalBaseCentavos &&
               recebidoDatado == totais.TotalRecebidoDatadoCentavos &&
               recebidoSemData == totais.TotalRecebidoSemDataCentavos &&
               acrescimos == totais.TotalAcrescimosCentavos;
    }

    private static long ConverterTotal(decimal valor)
    {
        if (valor < 0 || valor > Dinheiro.LimiteCentavos || decimal.Truncate(valor) != valor)
        {
            throw new InvalidDataException();
        }

        return decimal.ToInt64(valor);
    }

    private static Dinheiro CriarDinheiro(long centavos)
    {
        if (Dinheiro.Criar(centavos) is not ResultadoDominio<Dinheiro>.Sucesso sucesso)
        {
            throw new InvalidDataException();
        }

        return sucesso.Valor;
    }

    private static FormaPagamento ConverterForma(string forma) => forma switch
    {
        "Dinheiro" => FormaPagamento.Dinheiro,
        "Pix" => FormaPagamento.Pix,
        "CartaoDebito" => FormaPagamento.CartaoDebito,
        "CartaoCredito" => FormaPagamento.CartaoCredito,
        _ => throw new InvalidDataException()
    };

    private static StatusAdministrativoVenda ConverterStatus(string origem) => origem switch
    {
        "ControlePorFora" or "JaEncerrados" => StatusAdministrativoVenda.Ativo,
        "PrejuizosParaLancamento2026" or "PrejuizosJaLancados" => StatusAdministrativoVenda.Prejuizo,
        _ => throw new InvalidDataException()
    };

    private static IReadOnlyList<LinhaPlanilhaImportacaoV1> Linhas(
        PlanilhaImportacaoV1 planilha,
        string aba) =>
        planilha.Abas.TryGetValue(aba, out var linhas) ? linhas : [];

    private static IReadOnlyList<LinhaPlanilhaImportacaoV1> Linhas(
        PlanilhaImportacaoV2 planilha,
        string aba) =>
        planilha.Abas.TryGetValue(aba, out var linhas) ? linhas : [];

    private static string TextoObrigatorio(LinhaPlanilhaImportacaoV1 linha, string campo) =>
        linha.Campos.TryGetValue(campo, out var valor) && valor is string texto && !string.IsNullOrWhiteSpace(texto)
            ? texto
            : throw new InvalidDataException();

    private static string? TextoOpcional(LinhaPlanilhaImportacaoV1 linha, string campo) =>
        linha.Campos.TryGetValue(campo, out var valor) && valor is string texto && !string.IsNullOrWhiteSpace(texto)
            ? texto
            : null;

    private static long InteiroObrigatorio(LinhaPlanilhaImportacaoV1 linha, string campo) =>
        linha.Campos.TryGetValue(campo, out var valor) && valor is long inteiro
            ? inteiro
            : throw new InvalidDataException();

    private static T? ValorOpcional<T>(LinhaPlanilhaImportacaoV1 linha, string campo) where T : struct =>
        linha.Campos.TryGetValue(campo, out var valor) && valor is T tipado ? tipado : null;

    private static DateOnly DataObrigatoria(LinhaPlanilhaImportacaoV1 linha, string campo) =>
        ValorOpcional<DateOnly>(linha, campo) ?? throw new InvalidDataException();

    private static string FormatarData(DateOnly data) =>
        data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static bool CaminhosIguais(string primeiro, string segundo) =>
        string.Equals(
            primeiro,
            segundo,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static ResultadoAplicacaoLoteSqlite? ReconhecerLote(
        RegistroLoteImportacaoSqlite? registrado,
        LotePreparado esperado)
    {
        if (registrado is null)
        {
            return null;
        }

        var corresponde = registrado.VersaoFormato == esperado.VersaoFormato &&
                          string.Equals(registrado.DigestSha256, esperado.DigestSha256, StringComparison.Ordinal) &&
                          registrado.Finalidade == esperado.Finalidade &&
                          registrado.EscopoSelecao == esperado.EscopoSelecao &&
                          registrado.HashFonteSha256 == esperado.HashFonteSha256 &&
                          registrado.DigestManifestoSha256 == esperado.DigestManifestoSha256;
        return corresponde
            ? new ResultadoAplicacaoLoteSqlite(
                CodigoResultadoAplicacaoLoteSqlite.JaAplicado,
                registrado.RevisaoConfirmada)
            : Resultado(CodigoResultadoAplicacaoLoteSqlite.ConflitoLote);
    }

    private static CodigoResultadoAplicacaoLoteSqlite MapearFalhaBackup(CodigoResultadoBackupSqlite codigo) =>
        codigo switch
        {
            CodigoResultadoBackupSqlite.BancoOcupado => CodigoResultadoAplicacaoLoteSqlite.BancoOcupado,
            CodigoResultadoBackupSqlite.AcessoNegado => CodigoResultadoAplicacaoLoteSqlite.AcessoNegado,
            CodigoResultadoBackupSqlite.CaminhoInvalido => CodigoResultadoAplicacaoLoteSqlite.CaminhoInvalido,
            _ => CodigoResultadoAplicacaoLoteSqlite.BackupInvalido
        };

    private static CodigoResultadoAplicacaoLoteSqlite MapearFalhaAbertura(string codigo) =>
        codigo switch
        {
            CodigosErroArmazenamento.BancoAusente => CodigoResultadoAplicacaoLoteSqlite.BancoAusente,
            CodigosErroArmazenamento.BancoOcupado => CodigoResultadoAplicacaoLoteSqlite.BancoOcupado,
            CodigosErroArmazenamento.SchemaIncompativel => CodigoResultadoAplicacaoLoteSqlite.SchemaIncompativel,
            CodigosErroArmazenamento.CaminhoInvalido => CodigoResultadoAplicacaoLoteSqlite.CaminhoInvalido,
            CodigosErroArmazenamento.DadosPersistidosInvalidos => CodigoResultadoAplicacaoLoteSqlite.CandidatoInvalido,
            CodigosErroArmazenamento.ArmazenamentoIndisponivel => CodigoResultadoAplicacaoLoteSqlite.AcessoNegado,
            _ => CodigoResultadoAplicacaoLoteSqlite.FalhaArmazenamento
        };

    private static bool EhBancoOcupado(SqliteException excecao) => excecao.SqliteErrorCode is 5 or 6;

    private static bool EhAcessoNegado(SqliteException excecao) => excecao.SqliteErrorCode is 3 or 7 or 8 or 10 or 13 or 14;

    private static bool EhSchemaIncompativel(SqliteException excecao) => excecao.SqliteErrorCode is 1 or 11 or 26;

    private static bool EhViolacaoDeConstraint(SqliteException excecao) => excecao.SqliteErrorCode == 19;

    private static ResultadoAplicacaoLoteSqlite Resultado(CodigoResultadoAplicacaoLoteSqlite codigo) => new(codigo);

    private sealed record LotePreparado(
        string LoteId,
        string DigestSha256,
        DateOnly DataReferencia,
        string IdentificadorVersaoOrigem,
        IReadOnlyList<Venda> Vendas,
        IReadOnlyList<MapeamentoOrigemLinha> Mapeamentos,
        IReadOnlyList<OrigemImportacaoLinha> Origens,
        IReadOnlyList<TotalLoteImportacaoLinha> Totais,
        int VersaoFormato = 1,
        string? Finalidade = null,
        string? EscopoSelecao = null,
        string? HashFonteSha256 = null,
        string? DigestManifestoSha256 = null,
        IReadOnlyList<OrigemFisicaImportacaoV2Linha>? OrigemFisicaV2 = null,
        IReadOnlyList<VinculoOrigemImportacaoV2Linha>? VinculoOrigemV2 = null,
        IReadOnlyList<TotalLoteImportacaoV2Linha>? TotalLoteV2 = null)
    {
        public IReadOnlyList<OrigemFisicaImportacaoV2Linha> OrigensFisicasV2 => OrigemFisicaV2 ?? [];
        public IReadOnlyList<VinculoOrigemImportacaoV2Linha> VinculosV2 => VinculoOrigemV2 ?? [];
        public IReadOnlyList<TotalLoteImportacaoV2Linha> TotaisV2 => TotalLoteV2 ?? [];
    }
}
