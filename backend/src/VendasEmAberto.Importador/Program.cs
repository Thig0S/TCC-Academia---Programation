using VendasEmAberto.Infraestrutura.Importacao;

return Executar(args);

static int Executar(string[] argumentos)
{
    if (argumentos.Length != 2 || !string.Equals(argumentos[0], "modelo", StringComparison.Ordinal))
    {
        Console.Error.WriteLine("Uso: dotnet run --project <projeto-importador> -- modelo <destino-absoluto.xlsx>");
        return 2;
    }

    try
    {
        GeradorModeloPlanilhaImportacao.Gerar(argumentos[1]);
        Console.WriteLine("Modelo XLSX v1 criado.");
        return 0;
    }
    catch (ArgumentException)
    {
        Console.Error.WriteLine("Destino invalido. Informe um caminho absoluto .xlsx em uma pasta existente.");
        return 2;
    }
    catch (DirectoryNotFoundException)
    {
        Console.Error.WriteLine("Diretorio de destino indisponivel.");
        return 4;
    }
    catch (IOException)
    {
        Console.Error.WriteLine("Conflito: o destino precisa ser um arquivo novo.");
        return 3;
    }
    catch
    {
        Console.Error.WriteLine("Falha ao gerar o modelo XLSX.");
        return 4;
    }
}
