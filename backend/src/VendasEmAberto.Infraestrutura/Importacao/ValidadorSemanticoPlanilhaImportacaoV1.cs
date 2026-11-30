namespace VendasEmAberto.Infraestrutura.Importacao;

public static class ValidadorSemanticoPlanilhaImportacaoV1
{
    private static readonly string[] EscoposEsperados =
    [
        "Global\0GLOBAL",
        "Aba\0ControlePorFora",
        "Aba\0PrejuizosParaLancamento2026",
        "Aba\0PrejuizosJaLancados",
        "Aba\0JaEncerrados",
        "Status\0Ativo",
        "Status\0Prejuizo"
    ];

    private static readonly HashSet<string> TiposRecebimento = new(StringComparer.Ordinal)
    {
        "Entrada",
        "Historico"
    };

    private static readonly HashSet<string> FormasRecebimento = new(StringComparer.Ordinal)
    {
        "Dinheiro",
        "Pix",
        "CartaoDebito",
        "CartaoCredito"
    };

    private static readonly HashSet<string> TiposOrigem = new(StringComparer.Ordinal)
    {
        "Venda",
        "Parcela",
        "Recebimento",
        "Outro"
    };

    private static readonly HashSet<string> DecisoesOrigem = new(StringComparer.Ordinal)
    {
        "Incluir",
        "DuplicataConferida",
        "NaoFinanceira"
    };

    private static readonly HashSet<string> JustificativasOrigem = new(StringComparer.Ordinal)
    {
        "Cabecalho",
        "Anotacao",
        "LinhaAuxiliar",
        "LinhaVazia",
        "Outro"
    };

    public static IReadOnlyList<DiagnosticoPlanilhaImportacaoV1> Validar(PlanilhaImportacaoV1 planilha)
    {
        ArgumentNullException.ThrowIfNull(planilha);
        var validador = new Validador(planilha);
        validador.Executar();
        return validador.Erros.AsReadOnly();
    }

    private sealed class Validador
    {
        private readonly PlanilhaImportacaoV1 _planilha;
        private readonly List<DiagnosticoPlanilhaImportacaoV1> _erros = [];
        private readonly Dictionary<string, VendaImportacao> _vendasPorId = new(StringComparer.Ordinal);
        private readonly Dictionary<string, ParcelaImportacao> _parcelasPorId = new(StringComparer.Ordinal);
        private readonly Dictionary<string, RecebimentoImportacao> _recebimentosPorId = new(StringComparer.Ordinal);
        private readonly HashSet<string> _idsFinanceiros = new(StringComparer.Ordinal);
        private readonly Dictionary<string, OrigemImportacao> _origensCanonicas = new(StringComparer.Ordinal);
        private readonly Dictionary<string, ResumoImportacao> _resumos = new(StringComparer.Ordinal);
        private readonly List<VendaImportacao> _vendas = [];
        private readonly List<ParcelaImportacao> _parcelas = [];
        private readonly List<RecebimentoImportacao> _recebimentos = [];
        private readonly List<AlocacaoImportacao> _alocacoes = [];
        private readonly List<OrigemImportacao> _origens = [];
        private DateOnly? _dataReferencia;

        public Validador(PlanilhaImportacaoV1 planilha)
        {
            _planilha = planilha;
        }

        public List<DiagnosticoPlanilhaImportacaoV1> Erros => _erros;

        public void Executar()
        {
            LerResumos();
            LerEntidadesFinanceiras();
            ValidarParcelasPorVenda();
            var alocacoesPorParcela = ValidarAlocacoes();
            ValidarEntradas();
            ValidarSituacoesEClassificacoes(alocacoesPorParcela);
            LerEValidarOrigens();
            ValidarResumosDeclarados();
        }

        private IReadOnlyList<LinhaPlanilhaImportacaoV1> Linhas(string aba) =>
            _planilha.Abas.TryGetValue(aba, out var linhas) ? linhas : [];

        private void LerResumos()
        {
            var linhas = Linhas("Lote");
            if (linhas.Count != EscoposEsperados.Length)
            {
                AdicionarErro("resumo-conferencia-incompleto", "Lote");
            }

            string? loteIdBase = null;
            string? versaoOrigemBase = null;
            DateOnly? referenciaBase = null;

            foreach (var linha in linhas)
            {
                var loteId = TextoObrigatorio(linha, "loteId", "Lote");
                var versaoOrigem = TextoObrigatorio(linha, "identificadorVersaoOrigem", "Lote");
                var referencia = DataObrigatoria(linha, "dataReferencia", "Lote");
                var escopo = TextoObrigatorio(linha, "escopoConferencia", "Lote");
                var codigo = TextoObrigatorio(linha, "codigoEscopo", "Lote");
                var linhasOriginais = InteiroOpcional(linha, "linhasOriginaisConferidas", "Lote");

                if (loteIdBase is null && loteId is not null)
                {
                    loteIdBase = loteId;
                }
                else if (loteId is not null && !string.Equals(loteIdBase, loteId, StringComparison.Ordinal))
                {
                    AdicionarErro("metadados-lote-divergentes", "Lote", linha.NumeroLinha, "loteId");
                }

                if (versaoOrigemBase is null && versaoOrigem is not null)
                {
                    versaoOrigemBase = versaoOrigem;
                }
                else if (versaoOrigem is not null &&
                         !string.Equals(versaoOrigemBase, versaoOrigem, StringComparison.Ordinal))
                {
                    AdicionarErro("metadados-lote-divergentes", "Lote", linha.NumeroLinha, "identificadorVersaoOrigem");
                }

                if (referenciaBase is null && referencia.HasValue)
                {
                    referenciaBase = referencia;
                }
                else if (referencia.HasValue && referenciaBase != referencia)
                {
                    AdicionarErro("metadados-lote-divergentes", "Lote", linha.NumeroLinha, "dataReferencia");
                }

                if (escopo is null || codigo is null)
                {
                    continue;
                }

                var chave = CriarChaveResumo(escopo, codigo);
                if (!EscoposEsperados.Contains(chave, StringComparer.Ordinal))
                {
                    AdicionarErro("escopo-conferencia-invalido", "Lote", linha.NumeroLinha, "escopoConferencia");
                    continue;
                }

                if (string.Equals(escopo, "Aba", StringComparison.Ordinal))
                {
                    if (!linhasOriginais.HasValue || linhasOriginais.Value < 1)
                    {
                        AdicionarErro("contagem-origem-ausente", "Lote", linha.NumeroLinha, "linhasOriginaisConferidas");
                    }
                }
                else if (linhasOriginais.HasValue)
                {
                    AdicionarErro("contagem-origem-incompativel", "Lote", linha.NumeroLinha, "linhasOriginaisConferidas");
                }

                var resumo = new ResumoImportacao(linha, escopo, codigo, linhasOriginais);
                if (!_resumos.TryAdd(chave, resumo))
                {
                    AdicionarErro("resumo-conferencia-duplicado", "Lote", linha.NumeroLinha, "codigoEscopo");
                }
            }

            foreach (var esperado in EscoposEsperados)
            {
                if (!_resumos.ContainsKey(esperado))
                {
                    AdicionarErro("resumo-conferencia-ausente", "Lote");
                }
            }

            _dataReferencia = referenciaBase;
        }

        private void LerEntidadesFinanceiras()
        {
            foreach (var linha in Linhas("Vendas"))
            {
                var id = TextoObrigatorio(linha, "vendaOrigemId", "Vendas");
                var nome = TextoObrigatorio(linha, "nome", "Vendas");
                var dataVenda = DataObrigatoria(linha, "dataVenda", "Vendas");
                var origem = TextoObrigatorio(linha, "origemAdministrativa", "Vendas");
                var temEntrada = BooleanoObrigatorio(linha, "temEntrada", "Vendas");
                if (id is null || nome is null || !dataVenda.HasValue || origem is null || !temEntrada.HasValue)
                {
                    continue;
                }

                if (!ContratoPlanilhaImportacaoV1.AbasOriginais.Contains(origem, StringComparer.Ordinal))
                {
                    AdicionarErro("origem-administrativa-invalida", "Vendas", linha.NumeroLinha, "origemAdministrativa");
                }

                var venda = new VendaImportacao(linha, id, nome, dataVenda.Value, temEntrada.Value, origem);
                _vendas.Add(venda);
                if (!_vendasPorId.TryAdd(id, venda) || !_idsFinanceiros.Add(id))
                {
                    AdicionarErro("chave-origem-duplicada", "Vendas", linha.NumeroLinha, "vendaOrigemId");
                }
            }

            foreach (var linha in Linhas("Parcelas"))
            {
                var id = TextoObrigatorio(linha, "parcelaOrigemId", "Parcelas");
                var vendaId = TextoObrigatorio(linha, "vendaOrigemId", "Parcelas");
                var numero = InteiroObrigatorio(linha, "numero", "Parcelas");
                var valorBase = InteiroObrigatorio(linha, "valorBaseCentavos", "Parcelas");
                var vencimento = DataObrigatoria(linha, "vencimento", "Parcelas");
                var situacao = TextoObrigatorio(linha, "situacaoConferidaOrigem", "Parcelas");
                if (id is null || vendaId is null || !numero.HasValue || !valorBase.HasValue ||
                    !vencimento.HasValue || situacao is null)
                {
                    continue;
                }

                var parcela = new ParcelaImportacao(
                    linha,
                    id,
                    vendaId,
                    numero.Value,
                    valorBase.Value,
                    vencimento.Value,
                    situacao);
                _parcelas.Add(parcela);
                if (!_parcelasPorId.TryAdd(id, parcela) || !_idsFinanceiros.Add(id))
                {
                    AdicionarErro("chave-origem-duplicada", "Parcelas", linha.NumeroLinha, "parcelaOrigemId");
                }
            }

            foreach (var linha in Linhas("Recebimentos"))
            {
                var id = TextoObrigatorio(linha, "recebimentoOrigemId", "Recebimentos");
                var vendaId = TextoObrigatorio(linha, "vendaOrigemId", "Recebimentos");
                var ordem = InteiroObrigatorio(linha, "ordemRegistro", "Recebimentos");
                var tipo = TextoObrigatorio(linha, "tipo", "Recebimentos");
                var valor = InteiroObrigatorio(linha, "valorRecebidoCentavos", "Recebimentos");
                var data = DataOpcional(linha, "data", "Recebimentos");
                var forma = TextoOpcional(linha, "forma", "Recebimentos");
                if (id is null || vendaId is null || !ordem.HasValue || tipo is null ||
                    !valor.HasValue || (linha.Campos.GetValueOrDefault("data") is not null && !data.HasValue))
                {
                    continue;
                }

                if (!TiposRecebimento.Contains(tipo))
                {
                    AdicionarErro("tipo-recebimento-invalido", "Recebimentos", linha.NumeroLinha, "tipo");
                }

                if (forma is not null && !FormasRecebimento.Contains(forma))
                {
                    AdicionarErro("forma-recebimento-invalida", "Recebimentos", linha.NumeroLinha, "forma");
                }

                var recebimento = new RecebimentoImportacao(linha, id, vendaId, ordem.Value, tipo, valor.Value, data, forma);
                _recebimentos.Add(recebimento);
                if (!_recebimentosPorId.TryAdd(id, recebimento) || !_idsFinanceiros.Add(id))
                {
                    AdicionarErro("chave-origem-duplicada", "Recebimentos", linha.NumeroLinha, "recebimentoOrigemId");
                }
            }

            foreach (var linha in Linhas("Alocacoes"))
            {
                var recebimentoId = TextoObrigatorio(linha, "recebimentoOrigemId", "Alocacoes");
                var parcelaId = TextoObrigatorio(linha, "parcelaOrigemId", "Alocacoes");
                var valor = InteiroObrigatorio(linha, "valorRecebidoAlocadoCentavos", "Alocacoes");
                var ordem = InteiroObrigatorio(linha, "ordem", "Alocacoes");
                if (recebimentoId is null || parcelaId is null || !valor.HasValue || !ordem.HasValue)
                {
                    continue;
                }

                _alocacoes.Add(new AlocacaoImportacao(linha, recebimentoId, parcelaId, valor.Value, ordem.Value));
            }
        }

        private void ValidarParcelasPorVenda()
        {
            foreach (var parcela in _parcelas)
            {
                if (!_vendasPorId.ContainsKey(parcela.VendaId))
                {
                    AdicionarErro("venda-origem-inexistente", "Parcelas", parcela.Linha.NumeroLinha, "vendaOrigemId");
                }
            }

            var parcelasPorVenda = _parcelas
                .GroupBy(parcela => parcela.VendaId, StringComparer.Ordinal)
                .ToDictionary(grupo => grupo.Key, grupo => grupo.ToArray(), StringComparer.Ordinal);
            foreach (var parcelasVenda in parcelasPorVenda.Values)
            {
                var numeros = new HashSet<long>();
                foreach (var parcela in parcelasVenda)
                {
                    if (!numeros.Add(parcela.Numero))
                    {
                        AdicionarErro("numero-parcela-duplicado", "Parcelas", parcela.Linha.NumeroLinha, "numero");
                    }
                }

                var esperado = 1L;
                foreach (var parcela in parcelasVenda.OrderBy(item => item.Numero))
                {
                    if (parcela.Numero != esperado)
                    {
                        AdicionarErro("sequencia-parcela-invalida", "Parcelas", parcela.Linha.NumeroLinha, "numero");
                        esperado = parcela.Numero;
                    }

                    esperado++;
                }
            }

            foreach (var venda in _vendas)
            {
                if (!parcelasPorVenda.ContainsKey(venda.Id))
                {
                    AdicionarErro("venda-sem-parcelas", "Vendas", venda.Linha.NumeroLinha, "vendaOrigemId");
                }
            }
        }

        private Dictionary<string, List<AlocacaoImportacao>> ValidarAlocacoes()
        {
            var porRecebimento = new Dictionary<string, List<AlocacaoImportacao>>(StringComparer.Ordinal);
            var porParcela = new Dictionary<string, List<AlocacaoImportacao>>(StringComparer.Ordinal);
            var ordensPorRecebimento = new Dictionary<string, HashSet<long>>(StringComparer.Ordinal);

            foreach (var recebimento in _recebimentos)
            {
                if (!_vendasPorId.TryGetValue(recebimento.VendaId, out var venda))
                {
                    AdicionarErro("venda-origem-inexistente", "Recebimentos", recebimento.Linha.NumeroLinha, "vendaOrigemId");
                }
                else if (recebimento.Data.HasValue)
                {
                    if (recebimento.Data.Value < venda.DataVenda)
                    {
                        AdicionarErro("data-recebimento-anterior-venda", "Recebimentos", recebimento.Linha.NumeroLinha, "data");
                    }

                    if (_dataReferencia.HasValue && recebimento.Data.Value > _dataReferencia.Value)
                    {
                        AdicionarErro("data-recebimento-posterior-referencia", "Recebimentos", recebimento.Linha.NumeroLinha, "data");
                    }
                }

                if (!ordensPorRecebimento.TryGetValue(recebimento.VendaId, out var ordens))
                {
                    ordens = [];
                    ordensPorRecebimento.Add(recebimento.VendaId, ordens);
                }

                if (!ordens.Add(recebimento.Ordem))
                {
                    AdicionarErro("ordem-recebimento-duplicada", "Recebimentos", recebimento.Linha.NumeroLinha, "ordemRegistro");
                }
            }

            var ordemAlocacaoPorRecebimento = new Dictionary<string, HashSet<long>>(StringComparer.Ordinal);
            foreach (var alocacao in _alocacoes)
            {
                var temRecebimento = _recebimentosPorId.TryGetValue(alocacao.RecebimentoId, out var recebimento);
                var temParcela = _parcelasPorId.TryGetValue(alocacao.ParcelaId, out var parcela);
                if (!temRecebimento)
                {
                    AdicionarErro("recebimento-origem-inexistente", "Alocacoes", alocacao.Linha.NumeroLinha, "recebimentoOrigemId");
                }

                if (!temParcela)
                {
                    AdicionarErro("parcela-origem-inexistente", "Alocacoes", alocacao.Linha.NumeroLinha, "parcelaOrigemId");
                }

                if (temRecebimento && temParcela &&
                    !string.Equals(recebimento!.VendaId, parcela!.VendaId, StringComparison.Ordinal))
                {
                    AdicionarErro("vinculo-financeiro-inconsistente", "Alocacoes", alocacao.Linha.NumeroLinha, "parcelaOrigemId");
                }

                if (!ordemAlocacaoPorRecebimento.TryGetValue(alocacao.RecebimentoId, out var ordens))
                {
                    ordens = [];
                    ordemAlocacaoPorRecebimento.Add(alocacao.RecebimentoId, ordens);
                }

                if (!ordens.Add(alocacao.Ordem))
                {
                    AdicionarErro("ordem-alocacao-duplicada", "Alocacoes", alocacao.Linha.NumeroLinha, "ordem");
                }

                if (temRecebimento)
                {
                    AdicionarEmGrupo(porRecebimento, alocacao.RecebimentoId, alocacao);
                }

                if (temParcela)
                {
                    AdicionarEmGrupo(porParcela, alocacao.ParcelaId, alocacao);
                }
            }

            foreach (var recebimento in _recebimentos)
            {
                if (!porRecebimento.TryGetValue(recebimento.Id, out var alocacoes) || alocacoes.Count == 0)
                {
                    AdicionarErro("recebimento-sem-alocacao", "Recebimentos", recebimento.Linha.NumeroLinha, "recebimentoOrigemId");
                    continue;
                }

                if (Somar(alocacoes.Select(alocacao => alocacao.Valor)) != recebimento.Valor)
                {
                    AdicionarErro("alocacao-recebimento-divergente", "Recebimentos", recebimento.Linha.NumeroLinha, "valorRecebidoCentavos");
                }
            }

            foreach (var grupo in porParcela)
            {
                var parcela = _parcelasPorId[grupo.Key];
                if (grupo.Value.Count > 1)
                {
                    AdicionarErro("parcela-liquidada-mais-de-uma-vez", "Parcelas", parcela.Linha.NumeroLinha, "parcelaOrigemId");
                }

                if (Somar(grupo.Value.Select(alocacao => alocacao.Valor)) < parcela.ValorBase)
                {
                    AdicionarErro("alocacao-parcial", "Parcelas", parcela.Linha.NumeroLinha, "valorBaseCentavos");
                }
            }

            return porParcela;
        }

        private void ValidarSituacoesEClassificacoes(
            IReadOnlyDictionary<string, List<AlocacaoImportacao>> alocacoesPorParcela)
        {
            var parcelasPorVenda = _parcelas
                .GroupBy(parcela => parcela.VendaId, StringComparer.Ordinal)
                .ToDictionary(grupo => grupo.Key, grupo => grupo.ToArray(), StringComparer.Ordinal);

            foreach (var parcela in _parcelas)
            {
                if (!new[] { "Paga", "Atrasada", "Pendente" }.Contains(parcela.Situacao, StringComparer.Ordinal))
                {
                    AdicionarErro("situacao-conferida-invalida", "Parcelas", parcela.Linha.NumeroLinha, "situacaoConferidaOrigem");
                    continue;
                }

                var alocada = alocacoesPorParcela.TryGetValue(parcela.Id, out var alocacoes)
                    ? Somar(alocacoes.Select(alocacao => alocacao.Valor))
                    : 0m;
                var liquidada = alocada >= parcela.ValorBase;
                string? esperada = liquidada
                    ? "Paga"
                    : _dataReferencia.HasValue
                        ? parcela.Vencimento < _dataReferencia.Value ? "Atrasada" : "Pendente"
                        : null;

                if (esperada is not null && !string.Equals(parcela.Situacao, esperada, StringComparison.Ordinal))
                {
                    AdicionarErro("situacao-conferida-divergente", "Parcelas", parcela.Linha.NumeroLinha, "situacaoConferidaOrigem");
                }
            }

            foreach (var venda in _vendas)
            {
                if (!parcelasPorVenda.TryGetValue(venda.Id, out var parcelasVenda))
                {
                    continue;
                }

                var saldo = parcelasVenda.Any(parcela =>
                    !alocacoesPorParcela.TryGetValue(parcela.Id, out var alocacoes) ||
                    Somar(alocacoes.Select(alocacao => alocacao.Valor)) < parcela.ValorBase);

                if (string.Equals(venda.Origem, "JaEncerrados", StringComparison.Ordinal) && saldo)
                {
                    AdicionarErro("encerrado-com-saldo", "Vendas", venda.Linha.NumeroLinha, "origemAdministrativa");
                }

                if ((string.Equals(venda.Origem, "PrejuizosParaLancamento2026", StringComparison.Ordinal) ||
                     string.Equals(venda.Origem, "PrejuizosJaLancados", StringComparison.Ordinal)) && !saldo)
                {
                    AdicionarErro("prejuizo-quitado", "Vendas", venda.Linha.NumeroLinha, "origemAdministrativa");
                }
            }
        }

        private void ValidarEntradas()
        {
            var entradasPorVenda = _recebimentos
                .Where(recebimento => string.Equals(recebimento.Tipo, "Entrada", StringComparison.Ordinal))
                .GroupBy(recebimento => recebimento.VendaId, StringComparer.Ordinal)
                .ToDictionary(grupo => grupo.Key, grupo => grupo.ToArray(), StringComparer.Ordinal);
            var alocacoesPorRecebimento = _alocacoes
                .GroupBy(alocacao => alocacao.RecebimentoId, StringComparer.Ordinal)
                .ToDictionary(grupo => grupo.Key, grupo => grupo.ToArray(), StringComparer.Ordinal);

            foreach (var venda in _vendas)
            {
                var entradas = entradasPorVenda.GetValueOrDefault(venda.Id) ?? [];

                if (venda.TemEntrada && entradas.Length != 1)
                {
                    AdicionarErro("entrada-recebimento-invalido", "Vendas", venda.Linha.NumeroLinha, "temEntrada");
                }

                if (!venda.TemEntrada && entradas.Length > 0)
                {
                    AdicionarErro("entrada-nao-declarada", "Recebimentos", entradas[0].Linha.NumeroLinha, "tipo");
                }
            }

            foreach (var recebimento in _recebimentos.Where(item => item.Tipo == "Entrada"))
            {
                if (!_vendasPorId.TryGetValue(recebimento.VendaId, out var venda))
                {
                    continue;
                }

                if (recebimento.Data.HasValue && recebimento.Data.Value != venda.DataVenda)
                {
                    AdicionarErro("data-entrada-divergente", "Recebimentos", recebimento.Linha.NumeroLinha, "data");
                }

                var alocacoes = alocacoesPorRecebimento.GetValueOrDefault(recebimento.Id) ?? [];
                if (alocacoes.Length != 1 || !_parcelasPorId.TryGetValue(alocacoes.FirstOrDefault()?.ParcelaId ?? string.Empty, out var parcela))
                {
                    AdicionarErro("alocacao-entrada-invalida", "Recebimentos", recebimento.Linha.NumeroLinha, "recebimentoOrigemId");
                    continue;
                }

                if (!string.Equals(parcela.VendaId, venda.Id, StringComparison.Ordinal) ||
                    parcela.Numero != 1 ||
                    alocacoes[0].Valor != parcela.ValorBase)
                {
                    AdicionarErro("alocacao-entrada-invalida", "Recebimentos", recebimento.Linha.NumeroLinha, "valorRecebidoCentavos");
                }
            }
        }

        private void LerEValidarOrigens()
        {
            var coordenadas = new HashSet<string>(StringComparer.Ordinal);
            foreach (var linha in Linhas("Origens"))
            {
                var aba = TextoObrigatorio(linha, "abaOriginal", "Origens");
                var numeroLinha = InteiroObrigatorio(linha, "linhaOriginal", "Origens");
                var tipo = TextoObrigatorio(linha, "tipoRegistro", "Origens");
                var vendaId = TextoOpcional(linha, "vendaOrigemId", "Origens");
                var parcelaId = TextoOpcional(linha, "parcelaOrigemId", "Origens");
                var recebimentoId = TextoOpcional(linha, "recebimentoOrigemId", "Origens");
                var decisao = TextoObrigatorio(linha, "decisao", "Origens");
                var abaCanonica = TextoOpcional(linha, "abaCanonica", "Origens");
                var linhaCanonica = InteiroOpcional(linha, "linhaCanonica", "Origens");
                var justificativa = TextoOpcional(linha, "justificativaCodigo", "Origens");

                if (aba is null || !numeroLinha.HasValue || tipo is null || decisao is null)
                {
                    continue;
                }

                if (!ContratoPlanilhaImportacaoV1.AbasOriginais.Contains(aba, StringComparer.Ordinal))
                {
                    AdicionarErro("aba-origem-invalida", "Origens", linha.NumeroLinha, "abaOriginal");
                    continue;
                }

                var coordenada = CriarChaveCoordenada(aba, numeroLinha.Value);
                if (!coordenadas.Add(coordenada))
                {
                    AdicionarErro("origem-coordenada-duplicada", "Origens", linha.NumeroLinha, "linhaOriginal");
                }

                var origem = new OrigemImportacao(
                    linha,
                    aba,
                    numeroLinha.Value,
                    tipo,
                    vendaId,
                    parcelaId,
                    recebimentoId,
                    decisao,
                    abaCanonica,
                    linhaCanonica,
                    justificativa);
                _origens.Add(origem);

                if (!TiposOrigem.Contains(tipo))
                {
                    AdicionarErro("tipo-origem-invalido", "Origens", linha.NumeroLinha, "tipoRegistro");
                }

                if (!DecisoesOrigem.Contains(decisao))
                {
                    AdicionarErro("decisao-origem-invalida", "Origens", linha.NumeroLinha, "decisao");
                    continue;
                }

                ValidarReferenciasDaOrigem(origem);
                ValidarDecisaoDaOrigem(origem);
            }

            ValidarDuplicatasDeOrigem();
            ValidarCoberturaCanonica();
        }

        private void ValidarReferenciasDaOrigem(OrigemImportacao origem)
        {
            var principalId = ObterIdPrincipal(origem);
            if (!TiposOrigem.Contains(origem.Tipo) || string.Equals(origem.Tipo, "Outro", StringComparison.Ordinal))
            {
                return;
            }

            var requerVenda = !string.Equals(origem.Tipo, "Venda", StringComparison.Ordinal);
            if (requerVenda && origem.VendaId is null)
            {
                AdicionarErro("origem-venda-ausente", "Origens", origem.LinhaPlanilha.NumeroLinha, "vendaOrigemId");
            }

            if (principalId is null)
            {
                var colunaPrincipal = origem.Tipo switch
                {
                    "Venda" => "vendaOrigemId",
                    "Parcela" => "parcelaOrigemId",
                    "Recebimento" => "recebimentoOrigemId",
                    _ => "tipoRegistro"
                };
                AdicionarErro("origem-registro-ausente", "Origens", origem.LinhaPlanilha.NumeroLinha, colunaPrincipal);
            }

            VendaImportacao? venda = null;
            if (origem.VendaId is not null && !_vendasPorId.TryGetValue(origem.VendaId, out venda))
            {
                AdicionarErro("venda-origem-inexistente", "Origens", origem.LinhaPlanilha.NumeroLinha, "vendaOrigemId");
            }

            ParcelaImportacao? parcela = null;
            if (origem.ParcelaId is not null && !_parcelasPorId.TryGetValue(origem.ParcelaId, out parcela))
            {
                AdicionarErro("parcela-origem-inexistente", "Origens", origem.LinhaPlanilha.NumeroLinha, "parcelaOrigemId");
            }

            RecebimentoImportacao? recebimento = null;
            if (origem.RecebimentoId is not null && !_recebimentosPorId.TryGetValue(origem.RecebimentoId, out recebimento))
            {
                AdicionarErro("recebimento-origem-inexistente", "Origens", origem.LinhaPlanilha.NumeroLinha, "recebimentoOrigemId");
            }

            if (venda is not null && parcela is not null &&
                !string.Equals(venda.Id, parcela.VendaId, StringComparison.Ordinal))
            {
                AdicionarErro("referencia-origem-inconsistente", "Origens", origem.LinhaPlanilha.NumeroLinha, "parcelaOrigemId");
            }

            if (venda is not null && recebimento is not null &&
                !string.Equals(venda.Id, recebimento.VendaId, StringComparison.Ordinal))
            {
                AdicionarErro("referencia-origem-inconsistente", "Origens", origem.LinhaPlanilha.NumeroLinha, "recebimentoOrigemId");
            }

            if (origem.Tipo == "Parcela" && origem.ParcelaId is not null && parcela is null)
            {
                AdicionarErro("parcela-origem-inexistente", "Origens", origem.LinhaPlanilha.NumeroLinha, "parcelaOrigemId");
            }

            if (origem.Tipo == "Recebimento" && origem.RecebimentoId is not null && recebimento is null)
            {
                AdicionarErro("recebimento-origem-inexistente", "Origens", origem.LinhaPlanilha.NumeroLinha, "recebimentoOrigemId");
            }
        }

        private void ValidarDecisaoDaOrigem(OrigemImportacao origem)
        {
            var possuiIds = origem.VendaId is not null || origem.ParcelaId is not null || origem.RecebimentoId is not null;
            var possuiCanonica = origem.AbaCanonica is not null || origem.LinhaCanonica.HasValue;
            if (origem.Decisao == "NaoFinanceira")
            {
                if (origem.Tipo != "Outro" || possuiIds || possuiCanonica ||
                    origem.Justificativa is null || !JustificativasOrigem.Contains(origem.Justificativa))
                {
                    AdicionarErro("origem-nao-financeira-invalida", "Origens", origem.LinhaPlanilha.NumeroLinha, "decisao");
                }

                return;
            }

            if (origem.Tipo == "Outro")
            {
                AdicionarErro("origem-financeira-sem-tipo", "Origens", origem.LinhaPlanilha.NumeroLinha, "tipoRegistro");
                return;
            }

            if (origem.Decisao == "Incluir")
            {
                if (possuiCanonica)
                {
                    AdicionarErro("referencia-canonica-incompativel", "Origens", origem.LinhaPlanilha.NumeroLinha, "abaCanonica");
                }

                RegistrarInclusaoCanonica(origem);
                return;
            }

            if (origem.Decisao == "DuplicataConferida" &&
                (origem.AbaCanonica is null || !origem.LinhaCanonica.HasValue))
            {
                AdicionarErro("referencia-canonica-ausente", "Origens", origem.LinhaPlanilha.NumeroLinha, "abaCanonica");
            }
        }

        private void RegistrarInclusaoCanonica(OrigemImportacao origem)
        {
            var id = ObterIdPrincipal(origem);
            if (id is null)
            {
                return;
            }

            var chave = CriarChaveEntidade(origem.Tipo, id);
            if (!_origensCanonicas.TryAdd(chave, origem))
            {
                AdicionarErro("origem-inclusao-duplicada", "Origens", origem.LinhaPlanilha.NumeroLinha, ColunaIdPrincipal(origem.Tipo));
            }

            if (origem.Tipo == "Venda" && _vendasPorId.TryGetValue(id, out var venda) &&
                !string.Equals(venda.Origem, origem.Aba, StringComparison.Ordinal))
            {
                AdicionarErro("origem-venda-aba-divergente", "Origens", origem.LinhaPlanilha.NumeroLinha, "abaOriginal");
            }
        }

        private void ValidarDuplicatasDeOrigem()
        {
            var origensPorCoordenada = _origens
                .GroupBy(origem => CriarChaveCoordenada(origem.Aba, origem.LinhaOriginal), StringComparer.Ordinal)
                .ToDictionary(grupo => grupo.Key, grupo => grupo.ToArray(), StringComparer.Ordinal);

            foreach (var origem in _origens.Where(item => item.Decisao == "DuplicataConferida"))
            {
                if (origem.AbaCanonica is null || !origem.LinhaCanonica.HasValue)
                {
                    continue;
                }

                var chaveCoordenadaCanonica = CriarChaveCoordenada(origem.AbaCanonica, origem.LinhaCanonica.Value);
                if (!origensPorCoordenada.TryGetValue(chaveCoordenadaCanonica, out var candidatas) || candidatas.Length != 1)
                {
                    AdicionarErro("origem-duplicata-canonica-invalida", "Origens", origem.LinhaPlanilha.NumeroLinha, "abaCanonica");
                    continue;
                }

                var canonica = candidatas[0];
                var mesmoTipo = string.Equals(canonica.Tipo, origem.Tipo, StringComparison.Ordinal);
                var mesmoId = string.Equals(ObterIdPrincipal(canonica), ObterIdPrincipal(origem), StringComparison.Ordinal);
                if (canonica.Decisao != "Incluir" || !mesmoTipo || !mesmoId)
                {
                    AdicionarErro("origem-duplicata-canonica-invalida", "Origens", origem.LinhaPlanilha.NumeroLinha, "linhaCanonica");
                }
            }
        }

        private void ValidarCoberturaCanonica()
        {
            foreach (var venda in _vendas)
            {
                ExigirInclusaoCanonica("Venda", venda.Id, "Vendas", venda.Linha.NumeroLinha, "vendaOrigemId");
            }

            foreach (var parcela in _parcelas)
            {
                ExigirInclusaoCanonica("Parcela", parcela.Id, "Parcelas", parcela.Linha.NumeroLinha, "parcelaOrigemId");
            }

            foreach (var recebimento in _recebimentos)
            {
                ExigirInclusaoCanonica("Recebimento", recebimento.Id, "Recebimentos", recebimento.Linha.NumeroLinha, "recebimentoOrigemId");
            }
        }

        private void ExigirInclusaoCanonica(
            string tipo,
            string id,
            string aba,
            int linha,
            string coluna)
        {
            if (!_origensCanonicas.ContainsKey(CriarChaveEntidade(tipo, id)))
            {
                AdicionarErro("origem-inclusao-ausente", aba, linha, coluna);
            }
        }

        private void ValidarResumosDeclarados()
        {
            var contagemOrigens = _origens
                .Where(origem => ContratoPlanilhaImportacaoV1.AbasOriginais.Contains(origem.Aba, StringComparer.Ordinal))
                .GroupBy(origem => origem.Aba, StringComparer.Ordinal)
                .ToDictionary(
                    grupo => grupo.Key,
                    grupo => grupo.Select(origem => CriarChaveCoordenada(origem.Aba, origem.LinhaOriginal))
                        .Distinct(StringComparer.Ordinal)
                        .LongCount(),
                    StringComparer.Ordinal);

            foreach (var resumo in _resumos.Values)
            {
                if (resumo.Escopo == "Aba" && resumo.LinhasOriginais.HasValue)
                {
                    var contagem = contagemOrigens.GetValueOrDefault(resumo.Codigo);
                    if (contagem != resumo.LinhasOriginais.Value)
                    {
                        AdicionarErro("contagem-origem-divergente", "Lote", resumo.Linha.NumeroLinha, "linhasOriginaisConferidas");
                    }
                }

                var total = resumo.Escopo switch
                {
                    "Global" => CalcularTotais(_vendas),
                    "Aba" => CalcularTotais(_vendas.Where(venda => venda.Origem == resumo.Codigo)),
                    "Status" => CalcularTotais(_vendas.Where(venda =>
                        resumo.Codigo == "Ativo"
                            ? venda.Origem is "ControlePorFora" or "JaEncerrados"
                            : venda.Origem is "PrejuizosParaLancamento2026" or "PrejuizosJaLancados")),
                    _ => null
                };

                if (total is not null)
                {
                    CompararResumo(resumo, total);
                }
            }
        }

        private TotaisImportacao CalcularTotais(IEnumerable<VendaImportacao> vendasSelecionadas)
        {
            var vendas = vendasSelecionadas.ToArray();
            var idsVenda = vendas.Select(venda => venda.Id).ToHashSet(StringComparer.Ordinal);
            var parcelas = _parcelas.Where(parcela => idsVenda.Contains(parcela.VendaId)).ToArray();
            var idsParcela = parcelas.Select(parcela => parcela.Id).ToHashSet(StringComparer.Ordinal);
            var recebimentos = _recebimentos.Where(recebimento => idsVenda.Contains(recebimento.VendaId)).ToArray();
            var alocacoes = _alocacoes.Where(alocacao => idsParcela.Contains(alocacao.ParcelaId)).ToArray();

            decimal acrescimos = 0;
            foreach (var grupo in alocacoes.GroupBy(alocacao => alocacao.ParcelaId, StringComparer.Ordinal))
            {
                if (_parcelasPorId.TryGetValue(grupo.Key, out var parcela))
                {
                    acrescimos += Math.Max(0m, Somar(grupo.Select(alocacao => alocacao.Valor)) - parcela.ValorBase);
                }
            }

            return new TotaisImportacao(
                vendas.LongLength,
                parcelas.LongLength,
                recebimentos.LongLength,
                Somar(parcelas.Select(parcela => parcela.ValorBase)),
                Somar(recebimentos.Where(recebimento => recebimento.Data.HasValue).Select(recebimento => recebimento.Valor)),
                Somar(recebimentos.Where(recebimento => !recebimento.Data.HasValue).Select(recebimento => recebimento.Valor)),
                acrescimos);
        }

        private void CompararResumo(ResumoImportacao resumo, TotaisImportacao total)
        {
            CompararInteiro(resumo, "quantidadeVendas", total.Vendas);
            CompararInteiro(resumo, "quantidadeParcelas", total.Parcelas);
            CompararInteiro(resumo, "quantidadeRecebimentos", total.Recebimentos);
            CompararInteiro(resumo, "totalBaseCentavos", total.BaseCentavos);
            CompararInteiro(resumo, "totalRecebidoDatadoCentavos", total.RecebidoDatadoCentavos);
            CompararInteiro(resumo, "totalRecebidoSemDataCentavos", total.RecebidoSemDataCentavos);
            CompararInteiro(resumo, "totalAcrescimosCentavos", total.AcrescimosCentavos);
        }

        private void CompararInteiro(ResumoImportacao resumo, string coluna, decimal esperado)
        {
            if (resumo.Linha.Campos.TryGetValue(coluna, out var valor) &&
                valor is long declarado && declarado == esperado)
            {
                return;
            }

            AdicionarErro("total-conferencia-divergente", "Lote", resumo.Linha.NumeroLinha, coluna);
        }

        private string? TextoObrigatorio(LinhaPlanilhaImportacaoV1 linha, string campo, string aba)
        {
            if (linha.Campos.TryGetValue(campo, out var valor) && valor is string texto && !string.IsNullOrWhiteSpace(texto))
            {
                return texto;
            }

            AdicionarErro("campo-semantico-invalido", aba, linha.NumeroLinha, campo);
            return null;
        }

        private string? TextoOpcional(LinhaPlanilhaImportacaoV1 linha, string campo, string aba)
        {
            if (!linha.Campos.TryGetValue(campo, out var valor) || valor is null)
            {
                return null;
            }

            if (valor is string texto)
            {
                return string.IsNullOrWhiteSpace(texto) ? null : texto;
            }

            AdicionarErro("campo-semantico-invalido", aba, linha.NumeroLinha, campo);
            return null;
        }

        private long? InteiroObrigatorio(LinhaPlanilhaImportacaoV1 linha, string campo, string aba)
        {
            if (linha.Campos.TryGetValue(campo, out var valor) && valor is long inteiro)
            {
                return inteiro;
            }

            AdicionarErro("campo-semantico-invalido", aba, linha.NumeroLinha, campo);
            return null;
        }

        private long? InteiroOpcional(LinhaPlanilhaImportacaoV1 linha, string campo, string aba)
        {
            if (!linha.Campos.TryGetValue(campo, out var valor) || valor is null)
            {
                return null;
            }

            if (valor is long inteiro)
            {
                return inteiro;
            }

            AdicionarErro("campo-semantico-invalido", aba, linha.NumeroLinha, campo);
            return null;
        }

        private DateOnly? DataObrigatoria(LinhaPlanilhaImportacaoV1 linha, string campo, string aba)
        {
            if (linha.Campos.TryGetValue(campo, out var valor) && valor is DateOnly data)
            {
                return data;
            }

            AdicionarErro("campo-semantico-invalido", aba, linha.NumeroLinha, campo);
            return null;
        }

        private DateOnly? DataOpcional(LinhaPlanilhaImportacaoV1 linha, string campo, string aba)
        {
            if (!linha.Campos.TryGetValue(campo, out var valor) || valor is null)
            {
                return null;
            }

            if (valor is DateOnly data)
            {
                return data;
            }

            AdicionarErro("campo-semantico-invalido", aba, linha.NumeroLinha, campo);
            return null;
        }

        private bool? BooleanoObrigatorio(LinhaPlanilhaImportacaoV1 linha, string campo, string aba)
        {
            if (linha.Campos.TryGetValue(campo, out var valor) && valor is bool booleano)
            {
                return booleano;
            }

            AdicionarErro("campo-semantico-invalido", aba, linha.NumeroLinha, campo);
            return null;
        }

        private void AdicionarErro(string codigo, string? aba = null, int? linha = null, string? coluna = null) =>
            _erros.Add(new DiagnosticoPlanilhaImportacaoV1(codigo, aba, linha, coluna));
    }

    private static void AdicionarEmGrupo<T>(Dictionary<string, List<T>> grupos, string chave, T item)
    {
        if (!grupos.TryGetValue(chave, out var itens))
        {
            itens = [];
            grupos.Add(chave, itens);
        }

        itens.Add(item);
    }

    private static decimal Somar(IEnumerable<long> valores) => valores.Aggregate(0m, (total, valor) => total + valor);

    private static string CriarChaveResumo(string escopo, string codigo) => $"{escopo}\0{codigo}";

    private static string CriarChaveCoordenada(string aba, long linha) => $"{aba}\0{linha}";

    private static string CriarChaveEntidade(string tipo, string id) => $"{tipo}\0{id}";

    private static string? ObterIdPrincipal(OrigemImportacao origem) => origem.Tipo switch
    {
        "Venda" => origem.VendaId,
        "Parcela" => origem.ParcelaId,
        "Recebimento" => origem.RecebimentoId,
        _ => null
    };

    private static string ColunaIdPrincipal(string tipo) => tipo switch
    {
        "Venda" => "vendaOrigemId",
        "Parcela" => "parcelaOrigemId",
        "Recebimento" => "recebimentoOrigemId",
        _ => "tipoRegistro"
    };

    private sealed record VendaImportacao(
        LinhaPlanilhaImportacaoV1 Linha,
        string Id,
        string Nome,
        DateOnly DataVenda,
        bool TemEntrada,
        string Origem);

    private sealed record ParcelaImportacao(
        LinhaPlanilhaImportacaoV1 Linha,
        string Id,
        string VendaId,
        long Numero,
        long ValorBase,
        DateOnly Vencimento,
        string Situacao);

    private sealed record RecebimentoImportacao(
        LinhaPlanilhaImportacaoV1 Linha,
        string Id,
        string VendaId,
        long Ordem,
        string Tipo,
        long Valor,
        DateOnly? Data,
        string? Forma);

    private sealed record AlocacaoImportacao(
        LinhaPlanilhaImportacaoV1 Linha,
        string RecebimentoId,
        string ParcelaId,
        long Valor,
        long Ordem);

    private sealed record OrigemImportacao(
        LinhaPlanilhaImportacaoV1 LinhaPlanilha,
        string Aba,
        long LinhaOriginal,
        string Tipo,
        string? VendaId,
        string? ParcelaId,
        string? RecebimentoId,
        string Decisao,
        string? AbaCanonica,
        long? LinhaCanonica,
        string? Justificativa);

    private sealed record ResumoImportacao(
        LinhaPlanilhaImportacaoV1 Linha,
        string Escopo,
        string Codigo,
        long? LinhasOriginais);

    private sealed record TotaisImportacao(
        long Vendas,
        long Parcelas,
        long Recebimentos,
        decimal BaseCentavos,
        decimal RecebidoDatadoCentavos,
        decimal RecebidoSemDataCentavos,
        decimal AcrescimosCentavos);
}
