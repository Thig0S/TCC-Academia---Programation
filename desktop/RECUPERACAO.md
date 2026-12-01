# Recuperação offline do piloto desktop

Use somente quando o aplicativo estiver fechado e com cópias de dados sintéticos.
Este procedimento usa o Importador autocontido empacotado; não exige .NET SDK, `dotnet`
ou alteração de configuração. Não use em dados reais nem restaure uma base de origem
desconhecida.

## 1. Confirme que o aplicativo e a API estão parados

Feche o piloto pela janela. Em PowerShell, confira:

```powershell
Get-Process -Name 'vendas-em-aberto-desktop','VendasEmAberto.Api' -ErrorAction SilentlyContinue
Get-NetTCPConnection -LocalPort 5070 -State Listen -ErrorAction SilentlyContinue
```

Ambos os comandos devem retornar vazio. Se houver processo/listener, **não o encerre**
nem prossiga: identifique a aplicação responsável e peça orientação. A CLI recusa
restauração quando o lease ou arquivos auxiliares do destino estão em uso.

## 2. Localize o Importador instalado e escolha os caminhos absolutos

O instalador NSIS é por usuário e empacota o executável sob `resources\backend\importador`.
A busca abaixo é somente leitura e exige encontrar exatamente um binário instalado;
se houver zero ou vários resultados, não escolha uma versão arbitrariamente.

```powershell
$instalacoes = Join-Path $env:LOCALAPPDATA 'Programs'
$encontrados = @(
    Get-ChildItem -LiteralPath $instalacoes -Filter 'VendasEmAberto.Importador.exe' -File -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\resources\\backend\\importador\\' }
)
if ($encontrados.Count -ne 1) {
    throw "Esperado exatamente um Importador instalado; encontrados $($encontrados.Count). Não prossiga."
}
$importador = $encontrados[0].FullName

$dados = Join-Path $env:LOCALAPPDATA 'VendasEmAberto-PilotoDesktop'
$banco = Join-Path $dados 'vendas.sqlite'
$backup = 'C:\CAMINHO\ABSOLUTO\PARA\BACKUP-COMPATIVEL.sqlite'
if (-not (Test-Path -LiteralPath $banco -PathType Leaf)) { throw 'O destino fixo não existe; não restaure sobre um destino presumido.' }
if (-not (Test-Path -LiteralPath $backup -PathType Leaf)) { throw 'Backup não encontrado; não prossiga.' }
```

Substitua `$backup` pelo caminho absoluto do backup escolhido e confira visualmente
os caminhos antes de continuar. O destino é sempre o banco fixo do piloto; não escolha
outro banco. O destino e o backup devem ser arquivos distintos já existentes.

## 3. Faça uma salvaguarda do estado atual

A restauração cria sua própria salvaguarda verificada antes de substituir o destino.
Como proteção adicional, crie também uma cópia de destino novo e inexistente. O comando
abaixo cria o nome e falha sem sobrescrever caso haja colisão:

```powershell
$diretorioBackups = Join-Path $dados 'backups'
if (Test-Path -LiteralPath $diretorioBackups -PathType Leaf) { throw 'O caminho backups está ocupado por arquivo.' }
if (-not (Test-Path -LiteralPath $diretorioBackups -PathType Container)) {
    New-Item -ItemType Directory -Path $diretorioBackups | Out-Null
}
$copiaAtual = Join-Path $diretorioBackups ("antes-restauracao-{0}-{1}.sqlite" -f [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ'), [guid]::NewGuid().ToString('N'))
& $importador backup $banco $copiaAtual
if ($LASTEXITCODE -ne 0) { throw "Backup atual falhou (código $LASTEXITCODE); não restaure." }
```

O backup passa por verificação de integridade/schema e respeita o lease. Não copie o
arquivo SQLite, `-wal` ou `-shm` manualmente.

## 4. Restaure com confirmação explícita do destino

Confirme que o caminho impresso em `$banco` é exatamente o destino pretendido. A CLI
exige que o caminho de confirmação seja idêntico ao destino:

```powershell
& $importador restaurar $backup $banco --confirmar-destino $banco
$codigo = $LASTEXITCODE
if ($codigo -ne 0) {
    throw "Restauração recusada ou indeterminada (código $codigo). Preserve todos os arquivos e não repita automaticamente."
}
```

Em sucesso, a saída identifica o arquivo `Salvaguarda:` criado ao lado do banco. Não
remova esse arquivo nem o backup de origem. Código não zero, inclusive resultado
indeterminado, exige conferir o destino e as salvaguardas antes de qualquer nova ação.
Nunca tente “corrigir” schema futuro, renomear/apagar o banco ou repetir uma operação
com resultado incerto.

## 5. Reabra e confira

Somente após sucesso, abra o piloto normalmente. Confira no aplicativo IDs, valores,
revisão e a presença esperada dos registros sintéticos. Se a conferência divergir ou
falhar, feche o aplicativo, preserve banco/backup/salvaguarda e peça orientação; não
importe, recrie ou restaure novamente por tentativa.

Backups automáticos de startup e salvaguardas de restauração não são apagados
automaticamente. O consumo pode crescer aproximadamente pelo tamanho de um SQLite por
backup. Limpeza, se necessária, é manual, com o aplicativo fechado, depois de conferir
que outra salvaguarda íntegra e necessária foi preservada.
