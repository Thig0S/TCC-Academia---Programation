using VendasEmAberto.Infraestrutura.Importacao;
using VendasEmAberto.Infraestrutura.Persistencia.Sqlite;

return await ExecutarAsync(args);

static async Task<int> ExecutarAsync(string[] argumentos)
{
    if (argumentos.Length == 2 && string.Equals(argumentos[0], "modelo", StringComparison.Ordinal))
    {
        return GerarModelo(argumentos[1]);
    }

    if (argumentos.Length == 3 && string.Equals(argumentos[0], "backup", StringComparison.Ordinal))
    {
        var resultado = await new BackupBancoSqlite().CriarAsync(argumentos[1], argumentos[2]);
        return resultado.Codigo switch
        {
            CodigoResultadoBackupSqlite.Criado => MensagemSucessoBackup(),
            CodigoResultadoBackupSqlite.CaminhoInvalido => MensagemErroBackup(
                "Caminho inválido. Informe origem e destino absolutos em pastas existentes.", 2),
            CodigoResultadoBackupSqlite.DestinoExistente => MensagemErroBackup(
                "Conflito: origem e destino devem ser diferentes e o destino não pode existir.", 3),
            CodigoResultadoBackupSqlite.BancoOcupado => MensagemErroBackup(
                "Conflito: encerre a API e os consumidores do banco antes do backup.", 3),
            CodigoResultadoBackupSqlite.SchemaIncompativel => MensagemErroBackup(
                "O banco de origem não possui schema de vendas reconhecido; nenhuma migration foi aplicada.", 2),
            CodigoResultadoBackupSqlite.OrigemInvalida => MensagemErroBackup(
                "A origem não passou na verificação de integridade ou relações; nenhum backup foi publicado.", 4),
            CodigoResultadoBackupSqlite.OrigemAusente => MensagemErroBackup(
                "O banco de origem não está disponível.", 4),
            CodigoResultadoBackupSqlite.BackupInvalido => MensagemErroBackup(
                "O backup não passou na verificação; a origem foi preservada.", 4),
            CodigoResultadoBackupSqlite.AcessoNegado => MensagemErroBackup(
                "Acesso ao armazenamento negado.", 4),
            _ => MensagemErroBackup("Não foi possível criar o backup.", 4)
        };
    }

    Console.Error.WriteLine(
        "Uso: dotnet run --project <projeto-importador> -- modelo <destino-absoluto.xlsx> | " +
        "backup <origem-absoluta.sqlite> <destino-novo-absoluto.sqlite>");
    return 2;
}

static int GerarModelo(string destino)
{
    try
    {
        GeradorModeloPlanilhaImportacao.Gerar(destino);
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

static int MensagemSucessoBackup()
{
    Console.WriteLine("Backup local criado e verificado.");
    return 0;
}

static int MensagemErroBackup(string mensagem, int codigoSaida)
{
    Console.Error.WriteLine(mensagem);
    return codigoSaida;
}
