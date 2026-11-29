$ErrorActionPreference = 'Stop'

$script:RunnerPath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\Run-LocalApi.ps1'))
$global:RunLocalApiDotnetCalls = [System.Collections.Generic.List[object]]::new()
$global:RunLocalApiPassed = 0

function dotnet {
    $global:RunLocalApiDotnetCalls.Add([pscustomobject]@{
        Arguments = @($args)
        DatabasePath = [Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process')
        LocalSecret = [Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process')
        WorkingDirectory = (Get-Location).Path
    }) | Out-Null
    $global:LASTEXITCODE = 0
}

function Assert-True {
    param(
        [bool]$Condition,
        [string]$Message
    )

    if (-not $Condition) {
        throw $Message
    }

    $global:RunLocalApiPassed++
}

function Invoke-Runner {
    param(
        [string]$Path,
        [switch]$PassPath
    )

    if ($PassPath) {
        return (& $script:RunnerPath -DatabasePath $Path 2>&1 | Out-String)
    }

    return (& $script:RunnerPath 2>&1 | Out-String)
}

$previousDatabasePath = [Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process')
$previousLocalSecret = [Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process')
$temporaryDirectory = Join-Path ([IO.Path]::GetTempPath()) "run-local-api-test-$([guid]::NewGuid().ToString('N'))"
[void][IO.Directory]::CreateDirectory($temporaryDirectory)

try {
    $databasePath = Join-Path $temporaryDirectory 'vendas.sqlite'
    [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $null, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $null, 'Process')
    $global:RunLocalApiDotnetCalls.Clear()

    $output = Invoke-Runner -Path $databasePath -PassPath
    Assert-True ([string]::IsNullOrWhiteSpace($output)) 'O iniciador produziu saída inesperada ou revelou o segredo.'
    Assert-True ($global:RunLocalApiDotnetCalls.Count -eq 1) 'O iniciador não chamou dotnet exatamente uma vez.'

    $call = $global:RunLocalApiDotnetCalls[0]
    Assert-True ($call.DatabasePath -eq [IO.Path]::GetFullPath($databasePath)) 'O caminho absoluto não foi fornecido ao processo.'
    Assert-True ($call.WorkingDirectory -eq [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))) 'O dotnet não foi iniciado no diretório backend.'
    Assert-True ($call.Arguments -contains 'run' -and $call.Arguments -contains '-c' -and $call.Arguments -contains 'Release') 'Os argumentos de execução não correspondem ao perfil Release.'

    $generatedSecretBytes = [Convert]::FromBase64String($call.LocalSecret)
    try {
        Assert-True ($generatedSecretBytes.Length -eq 32) 'O segredo gerado não contém 32 bytes.'
        Assert-True ([Convert]::ToBase64String($generatedSecretBytes) -ceq $call.LocalSecret) 'O segredo gerado não é Base64 canônico.'
    }
    finally {
        [Array]::Clear($generatedSecretBytes, 0, $generatedSecretBytes.Length)
    }

    Assert-True ($null -eq [Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process')) 'O caminho anterior não foi restaurado após a execução.'
    Assert-True ($null -eq [Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process')) 'O segredo anterior não foi restaurado após a execução.'
    Assert-True (-not [IO.File]::Exists($databasePath)) 'O iniciador criou o arquivo de banco.'

    $providedSecretBytes = New-Object byte[] 32
    for ($index = 0; $index -lt $providedSecretBytes.Length; $index++) {
        $providedSecretBytes[$index] = 42
    }
    $providedSecret = [Convert]::ToBase64String($providedSecretBytes)
    [Array]::Clear($providedSecretBytes, 0, $providedSecretBytes.Length)
    [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $databasePath, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $providedSecret, 'Process')
    $global:RunLocalApiDotnetCalls.Clear()

    $output = Invoke-Runner
    Assert-True ([string]::IsNullOrWhiteSpace($output)) 'O iniciador imprimiu saída ao reutilizar segredo.'
    Assert-True ($global:RunLocalApiDotnetCalls.Count -eq 1) 'O caminho por ambiente não iniciou exatamente um processo.'
    Assert-True ($global:RunLocalApiDotnetCalls[0].DatabasePath -eq [IO.Path]::GetFullPath($databasePath)) 'O caminho configurado no ambiente não foi usado.'
    Assert-True ($global:RunLocalApiDotnetCalls[0].LocalSecret -ceq $providedSecret) 'O segredo fornecido não foi reutilizado.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process') -eq $databasePath) 'O caminho do operador não foi restaurado.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process') -ceq $providedSecret) 'O segredo do operador não foi restaurado.'

    [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $null, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $null, 'Process')

    $global:RunLocalApiDotnetCalls.Clear()
    $output = Invoke-Runner
    Assert-True ([string]::IsNullOrWhiteSpace($output)) 'O iniciador imprimiu saída inesperada ao usar o caminho padrão.'
    Assert-True ($global:RunLocalApiDotnetCalls.Count -eq 1) 'O iniciador não executou dotnet sem caminho explícito.'
    Assert-True ($null -eq $global:RunLocalApiDotnetCalls[0].DatabasePath) 'O iniciador definiu caminho do banco ao delegar o fallback ao host.'
    Assert-True (-not [string]::IsNullOrWhiteSpace($global:RunLocalApiDotnetCalls[0].LocalSecret)) 'O iniciador não gerou segredo para o host.'

    $defaultSecretBytes = [Convert]::FromBase64String($global:RunLocalApiDotnetCalls[0].LocalSecret)
    try {
        Assert-True ($defaultSecretBytes.Length -eq 32) 'O segredo do fluxo padrão não contém 32 bytes.'
    }
    finally {
        [Array]::Clear($defaultSecretBytes, 0, $defaultSecretBytes.Length)
    }

    Assert-True ($null -eq [Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process')) 'O caminho foi alterado no ambiente após o fluxo padrão.'
    Assert-True ($null -eq [Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process')) 'O segredo não foi restaurado após o fluxo padrão.'

    $global:RunLocalApiDotnetCalls.Clear()
    $relativePath = 'vendas-relativo.sqlite'
    $failureMessage = ''
    try {
        $null = Invoke-Runner -Path $relativePath -PassPath
    }
    catch {
        $failureMessage = $_.Exception.Message
    }
    Assert-True ([string]::IsNullOrWhiteSpace($failureMessage) -eq $false) 'O iniciador aceitou caminho relativo.'
    Assert-True ($failureMessage.IndexOf($relativePath, [StringComparison]::Ordinal) -lt 0) 'O erro ecoou o caminho relativo.'
    Assert-True ($global:RunLocalApiDotnetCalls.Count -eq 0) 'dotnet foi chamado com caminho relativo.'

    $global:RunLocalApiDotnetCalls.Clear()
    $missingParent = Join-Path $temporaryDirectory 'pai-inexistente'
    $invalidDatabasePath = Join-Path $missingParent 'vendas.sqlite'
    $failureMessage = ''
    try {
        $null = Invoke-Runner -Path $invalidDatabasePath -PassPath
    }
    catch {
        $failureMessage = $_.Exception.Message
    }
    Assert-True ([string]::IsNullOrWhiteSpace($failureMessage) -eq $false) 'O iniciador aceitou diretório pai ausente.'
    Assert-True ($failureMessage.IndexOf($invalidDatabasePath, [StringComparison]::Ordinal) -lt 0) 'O erro ecoou o caminho inválido.'
    Assert-True ($global:RunLocalApiDotnetCalls.Count -eq 0) 'dotnet foi chamado com diretório pai ausente.'
    Assert-True (-not [IO.Directory]::Exists($missingParent)) 'O iniciador criou o diretório pai.'

    Write-Output "Run-LocalApi.Tests: $global:RunLocalApiPassed verificações aprovadas."
}
finally {
    [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $previousDatabasePath, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $previousLocalSecret, 'Process')
    if ([IO.Directory]::Exists($temporaryDirectory)) {
        [IO.Directory]::Delete($temporaryDirectory, $true)
    }
    Remove-Variable -Name RunLocalApiDotnetCalls -Scope Global -ErrorAction SilentlyContinue
    Remove-Variable -Name RunLocalApiPassed -Scope Global -ErrorAction SilentlyContinue
}
