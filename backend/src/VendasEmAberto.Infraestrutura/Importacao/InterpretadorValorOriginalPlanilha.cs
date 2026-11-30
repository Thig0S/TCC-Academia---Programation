using System.Globalization;
using System.Text.RegularExpressions;

namespace VendasEmAberto.Infraestrutura.Importacao;

/// <summary>Interpreta tipos isolados sob demanda; nunca infere fatos financeiros de estilo/cor.</summary>
public static partial class InterpretadorValorOriginalPlanilha
{
    private static readonly DateOnly Epoca1900 = new(1899, 12, 31);
    private static readonly DateOnly Epoca1904 = new(1904, 1, 1);

    public static ResultadoInterpretacao<DateOnly> LerData(CelulaOriginalPlanilha celula, bool usaData1904)
    {
        ArgumentNullException.ThrowIfNull(celula);
        if (!string.Equals(celula.TipoOpenXml, "Number", StringComparison.Ordinal) &&
            celula.TipoOpenXml is not null)
        {
            if (DateOnly.TryParseExact(celula.ValorBruto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso) ||
                DateOnly.TryParseExact(celula.ValorBruto, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out iso))
            {
                return ResultadoInterpretacao<DateOnly>.CriarSucesso(iso);
            }

            return ResultadoInterpretacao<DateOnly>.CriarFalha("data-original-ambigua");
        }

        var epoca = usaData1904 ? Epoca1904 : Epoca1900;
        var maximoDias = (DateOnly.MaxValue.ToDateTime(TimeOnly.MinValue) - epoca.ToDateTime(TimeOnly.MinValue)).Days;
        if (!decimal.TryParse(celula.ValorBruto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var serial) ||
            decimal.Truncate(serial) != serial || serial < 0 || serial > maximoDias || (!usaData1904 && serial == 60))
        {
            return ResultadoInterpretacao<DateOnly>.CriarFalha("data-original-ambigua");
        }

        var dias = decimal.ToInt32(serial);
        if (!usaData1904 && dias > 60)
        {
            dias--;
        }

        try
        {
            var data = (usaData1904 ? Epoca1904 : Epoca1900).AddDays(dias);
            if (!usaData1904 && dias == 0)
            {
                return ResultadoInterpretacao<DateOnly>.CriarFalha("data-original-ambigua");
            }

            return ResultadoInterpretacao<DateOnly>.CriarSucesso(data);
        }
        catch (ArgumentOutOfRangeException)
        {
            return ResultadoInterpretacao<DateOnly>.CriarFalha("data-original-ambigua");
        }
    }

    public static ResultadoInterpretacao<long> LerValorCentavos(CelulaOriginalPlanilha celula)
    {
        ArgumentNullException.ThrowIfNull(celula);
        decimal valor;
        var textoLivre = celula.TipoOpenXml is "String" or "InlineString" or "SharedString";
        var analisavel = textoLivre
            ? NumeroPtBrRegex().IsMatch(celula.ValorBruto)
            : decimal.TryParse(celula.ValorBruto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);

        if (!analisavel)
        {
            return ResultadoInterpretacao<long>.CriarFalha("valor-original-ambiguo");
        }

        var convertido = textoLivre
            ? decimal.TryParse(celula.ValorBruto.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.'),
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor)
            : decimal.TryParse(celula.ValorBruto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor);

        if (!convertido || valor < 0 || decimal.Round(valor, 2, MidpointRounding.ToZero) != valor ||
            valor > (decimal)long.MaxValue / 100m)
        {
            return ResultadoInterpretacao<long>.CriarFalha("valor-original-ambiguo");
        }

        return ResultadoInterpretacao<long>.CriarSucesso(decimal.ToInt64(valor * 100m));
    }

    public static SugestaoContatoOriginal SugerirContato(string textoCliente)
    {
        ArgumentNullException.ThrowIfNull(textoCliente);
        string? cpf = null;
        string? telefone = null;
        var erros = new List<string>();
        var camposInvalidos = new HashSet<string>(StringComparer.Ordinal);
        var rotulos = RotuloContatoRegex().Matches(textoCliente).Cast<Match>().ToArray();

        for (var indice = 0; indice < rotulos.Length; indice++)
        {
            var rotulo = rotulos[indice];
            var inicioValor = rotulo.Index + rotulo.Length;
            var fimValor = indice + 1 < rotulos.Length ? rotulos[indice + 1].Index : textoCliente.Length;
            var separador = textoCliente.IndexOfAny([';', '|'], inicioValor, fimValor - inicioValor);
            if (separador >= 0)
            {
                fimValor = Math.Min(fimValor, separador);
            }

            var valorRotulado = textoCliente[inicioValor..fimValor].Trim();
            var digitos = new string(valorRotulado.Where(char.IsAsciiDigit).ToArray());
            var soFormatacao = valorRotulado.All(caractere => char.IsAsciiDigit(caractere) || caractere is ' ' or '.' or '-' or '(' or ')' or '+');
            var ehCpf = string.Equals(rotulo.Groups[1].Value, "CPF", StringComparison.OrdinalIgnoreCase);
            var nomeCampo = ehCpf ? "CPF" : "TEL";
            var valido = soFormatacao && (ehCpf ? CpfValido(digitos) : TelefoneValido(digitos));
            if (!valido)
            {
                erros.Add("contato-rotulado-invalido");
                camposInvalidos.Add(nomeCampo);
                if (ehCpf)
                {
                    cpf = null;
                }
                else
                {
                    telefone = null;
                }

                continue;
            }

            var valorNormalizado = ehCpf ? FormatarCpf(digitos) : digitos;
            if (camposInvalidos.Contains(nomeCampo))
            {
                continue;
            }

            ref var campo = ref (ehCpf ? ref cpf : ref telefone);
            if (campo is not null && !string.Equals(campo, valorNormalizado, StringComparison.Ordinal))
            {
                erros.Add("contato-rotulado-conflitante");
                camposInvalidos.Add(nomeCampo);
                campo = null;
                continue;
            }

            campo = valorNormalizado;
        }

        return new SugestaoContatoOriginal(textoCliente, cpf, telefone, cpf is not null || telefone is not null || erros.Count > 0,
            Array.AsReadOnly(erros.Distinct(StringComparer.Ordinal).ToArray()));
    }

    public static SugestoesAgrupamentoOriginal SugerirAgrupamentos(IReadOnlyList<LinhaOriginalPlanilha> linhas)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        var grupos = new List<SugestaoGrupoOriginal>();
        var pendentes = new List<int>();
        var linhasAtuais = new List<int>();
        int? pcAnterior = null;
        var linhaAnterior = 0;

        void FinalizarGrupo(string motivo)
        {
            if (linhasAtuais.Count == 0)
            {
                return;
            }

            grupos.Add(new SugestaoGrupoOriginal(
                $"grupo-sintetico-{linhasAtuais[0]:D6}",
                Array.AsReadOnly(linhasAtuais.ToArray()),
                motivo,
                RequerConfirmacaoHumana: true));
            linhasAtuais.Clear();
        }

        foreach (var linha in linhas.OrderBy(linha => linha.Numero))
        {
            var celulaPc = linha.Celulas.SingleOrDefault(celula =>
                string.Equals(celula.Referencia, $"C{linha.Numero}", StringComparison.OrdinalIgnoreCase));
            if (celulaPc is null || !int.TryParse(celulaPc.ValorBruto, NumberStyles.None, CultureInfo.InvariantCulture, out var pc) || pc <= 0)
            {
                FinalizarGrupo("fronteira-ou-parcela-ambigua");
                pendentes.Add(linha.Numero);
                pcAnterior = null;
                linhaAnterior = linha.Numero;
                continue;
            }

            var haLacuna = linhaAnterior > 0 && linha.Numero != linhaAnterior + 1;
            if (linhasAtuais.Count > 0 && (haLacuna || pc == 1 || pcAnterior is null || pc != pcAnterior + 1))
            {
                FinalizarGrupo(haLacuna ? "lacuna-de-linhas" : pc == 1 ? "reinicio-de-pc" : "sequencia-de-pc-ambigua");
            }

            linhasAtuais.Add(linha.Numero);
            pcAnterior = pc;
            linhaAnterior = linha.Numero;
        }

        FinalizarGrupo("fim-do-bloco-observado");
        return new SugestoesAgrupamentoOriginal(Array.AsReadOnly(grupos.ToArray()), Array.AsReadOnly(pendentes.ToArray()));
    }

    private static bool CpfValido(string digitos)
    {
        if (digitos.Length != 11 || digitos.All(digito => digito == digitos[0]))
        {
            return false;
        }

        var numeros = digitos.Select(digito => digito - '0').ToArray();
        var primeiro = numeros.Take(9).Select((numero, indice) => numero * (10 - indice)).Sum() % 11;
        primeiro = primeiro < 2 ? 0 : 11 - primeiro;
        if (numeros[9] != primeiro)
        {
            return false;
        }

        var segundo = numeros.Take(10).Select((numero, indice) => numero * (11 - indice)).Sum() % 11;
        segundo = segundo < 2 ? 0 : 11 - segundo;
        return numeros[10] == segundo;
    }

    private static bool TelefoneValido(string digitos) =>
        digitos.Length is 10 or 11 && digitos.Any(digito => digito != digitos[0]);

    private static string FormatarCpf(string digitos) =>
        $"{digitos[..3]}.{digitos[3..6]}.{digitos[6..9]}-{digitos[9..]}";

    [GeneratedRegex(@"^(?:\d{1,3}(?:\.\d{3})+|\d+)(?:,\d{1,2})?$", RegexOptions.CultureInvariant)]
    private static partial Regex NumeroPtBrRegex();

    [GeneratedRegex(@"(?i)(CPF|TEL(?:EFONE)?)\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex RotuloContatoRegex();
}

public sealed record ResultadoInterpretacao<T>(T? Valor, string? CodigoErro)
{
    public bool Sucesso => CodigoErro is null;

    public static ResultadoInterpretacao<T> CriarSucesso(T valor) => new(valor, null);

    public static ResultadoInterpretacao<T> CriarFalha(string codigoErro) => new(default, codigoErro);
}

public sealed record SugestaoContatoOriginal(
    string TextoClienteOriginal,
    string? CpfSugerido,
    string? TelefoneSugerido,
    bool ExigeConfirmacaoHumana,
    IReadOnlyList<string> Erros);

public sealed record SugestoesAgrupamentoOriginal(
    IReadOnlyList<SugestaoGrupoOriginal> Grupos,
    IReadOnlyList<int> LinhasPendentes);

public sealed record SugestaoGrupoOriginal(
    string GrupoId,
    IReadOnlyList<int> Linhas,
    string MotivoCodigo,
    bool RequerConfirmacaoHumana);
