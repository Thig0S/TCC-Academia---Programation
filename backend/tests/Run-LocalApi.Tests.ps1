$ErrorActionPreference = 'Stop'

$script:RunnerPath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\Run-LocalApi.ps1'))
$global:RunLocalApiDotnetCalls = [System.Collections.Generic.List[object]]::new()
$global:RunLocalApiProcesses = [System.Collections.Generic.List[object]]::new()
$global:RunLocalApiKilledProcessIds = [System.Collections.Generic.List[int]]::new()
$global:RunLocalApiExitProcess = 'api'
$global:RunLocalApiExitCode = 0
$global:RunLocalApiFailStartNumber = 0
$global:RunLocalApiInterrupt = $false
$global:RunLocalApiPassed = 0

function dotnet {
    $global:RunLocalApiDotnetCalls.Add([pscustomobject]@{
        Arguments = @($args)
        DatabasePath = [Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process')
        LocalSecret = [Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process')
        EvaluationMode = [Environment]::GetEnvironmentVariable('Backend__ModoAvaliacao', 'Process')
        WorkingDirectory = (Get-Location).Path
    }) | Out-Null
    $global:LASTEXITCODE = 0
}

function New-RunLocalApiFakeProcess {
    param([int]$Id)

    $process = [pscustomobject]@{
        Id = $Id
        State = [pscustomobject]@{
            HasExited = $false
            ExitCode = 0
        }
    }
    Add-Member -InputObject $process -MemberType ScriptProperty -Name HasExited -Value { $this.State.HasExited }
    Add-Member -InputObject $process -MemberType ScriptProperty -Name ExitCode -Value { $this.State.ExitCode }
    Add-Member -InputObject $process -MemberType ScriptMethod -Name Refresh -Value { }
    Add-Member -InputObject $process -MemberType ScriptMethod -Name WaitForExit -Value {
        param([int]$Milliseconds)
        $this.State.HasExited = $true
        return $true
    }
    Add-Member -InputObject $process -MemberType ScriptMethod -Name Kill -Value {
        $this.State.HasExited = $true
    }
    return $process
}

function Start-Process {
    param(
        [string]$FilePath,
        [string[]]$ArgumentList,
        [string]$WorkingDirectory,
        [switch]$NoNewWindow,
        [switch]$PassThru
    )

    if ($global:RunLocalApiFailStartNumber -eq ($global:RunLocalApiProcesses.Count + 1)) {
        throw 'Falha sintética ao iniciar processo.'
    }

    $fakeProcess = New-RunLocalApiFakeProcess -Id (97000 + $global:RunLocalApiProcesses.Count)
    $global:RunLocalApiProcesses.Add([pscustomobject]@{
        FilePath = $FilePath
        ArgumentList = @($ArgumentList)
        WorkingDirectory = $WorkingDirectory
        NoNewWindow = $NoNewWindow.IsPresent
        PassThru = $PassThru.IsPresent
        Secret = [Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process')
        EvaluationMode = [Environment]::GetEnvironmentVariable('Backend__ModoAvaliacao', 'Process')
        FrontendPort = [Environment]::GetEnvironmentVariable('VendasLocal__PortaInterface', 'Process')
        Process = $fakeProcess
    }) | Out-Null
    return $fakeProcess
}

function Start-Sleep {
    param([int]$Milliseconds)

    if ($global:RunLocalApiInterrupt) {
        throw 'Interrupção sintética do iniciador.'
    }

    $processIndex = if ($global:RunLocalApiExitProcess -eq 'frontend') { 0 } else { 1 }
    if ($global:RunLocalApiProcesses.Count -gt $processIndex) {
        $process = $global:RunLocalApiProcesses[$processIndex].Process
        $process.State.HasExited = $true
        $process.State.ExitCode = $global:RunLocalApiExitCode
    }
}

function taskkill.exe {
    $processId = [int]$args[1]
    $processRecord = $global:RunLocalApiProcesses | Where-Object { $_.Process.Id -eq $processId } | Select-Object -First 1
    if ($null -ne $processRecord) {
        $processRecord.Process.State.HasExited = $true
        $global:RunLocalApiKilledProcessIds.Add($processId) | Out-Null
    }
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
$previousEvaluationMode = [Environment]::GetEnvironmentVariable('Backend__ModoAvaliacao', 'Process')
$previousFrontendPort = [Environment]::GetEnvironmentVariable('VendasLocal__PortaInterface', 'Process')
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
    [Environment]::SetEnvironmentVariable('VendasLocal__PortaInterface', '4317', 'Process')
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

    $global:RunLocalApiDotnetCalls.Clear()
    [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $databasePath, 'Process')
    $failureMessage = ''
    try {
        $null = & $script:RunnerPath -StartFrontend -Evaluation 2>&1
    }
    catch {
        $failureMessage = $_.Exception.Message
    }
    Assert-True ($failureMessage -match 'DatabasePath explícito') 'A avaliação aceitou caminho apenas herdado do ambiente.'
    Assert-True ($global:RunLocalApiDotnetCalls.Count -eq 0) 'A avaliação sem caminho explícito iniciou o backend.'

    $failureMessage = ''
    try {
        $null = & $script:RunnerPath -DatabasePath $databasePath -Evaluation 2>&1
    }
    catch {
        $failureMessage = $_.Exception.Message
    }
    Assert-True ($failureMessage -match 'StartFrontend') 'A avaliação iniciou sem o frontend.'
    Assert-True ($global:RunLocalApiProcesses.Count -eq 0) 'A avaliação inválida iniciou processos.'

    $providedSecretBytes = New-Object byte[] 32
    for ($index = 0; $index -lt $providedSecretBytes.Length; $index++) {
        $providedSecretBytes[$index] = [byte]($index + 1)
    }
    $providedSecret = [Convert]::ToBase64String($providedSecretBytes)
    [Array]::Clear($providedSecretBytes, 0, $providedSecretBytes.Length)
    [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $databasePath, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $providedSecret, 'Process')
    $global:RunLocalApiProcesses.Clear()
    $global:RunLocalApiKilledProcessIds.Clear()
    $global:RunLocalApiExitProcess = 'api'
    $global:RunLocalApiExitCode = 0

    $stackOutput = (& $script:RunnerPath -DatabasePath $databasePath -StartFrontend 2>&1 | Out-String)
    Assert-True ([string]::IsNullOrWhiteSpace($stackOutput)) 'O iniciador da stack imprimiu saída inesperada ou revelou credencial.'
    Assert-True ($global:RunLocalApiProcesses.Count -eq 2) 'A stack não iniciou exatamente frontend e API.'
    $frontendCall = $global:RunLocalApiProcesses[0]
    $apiCall = $global:RunLocalApiProcesses[1]
    Assert-True ($frontendCall.FilePath -eq $env:ComSpec) 'O frontend não foi iniciado pelo shell local esperado.'
    Assert-True ($frontendCall.WorkingDirectory -eq [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\frontend'))) 'O frontend foi iniciado no diretório incorreto.'
    Assert-True (($frontendCall.ArgumentList -join ' ') -match 'npm\.cmd run start:local -- --port 4317') 'O launcher não selecionou o perfil Angular local ou a porta configurada.'
    Assert-True ($frontendCall.FrontendPort -eq '4317') 'O gate do proxy não recebeu a porta configurada da interface.'
    Assert-True ($apiCall.FilePath -eq 'dotnet.exe' -and ($apiCall.ArgumentList -join ' ') -match 'dotnet|run') 'A API não foi iniciada por dotnet run.'
    Assert-True ($frontendCall.Secret -ceq $apiCall.Secret) 'API e proxy receberam segredos diferentes.'
    Assert-True ($frontendCall.Secret -cne $providedSecret) 'O modo stack reutilizou segredo herdado em vez de gerar um novo.'
    Assert-True (($frontendCall.ArgumentList -join ' ') -notmatch [regex]::Escape($frontendCall.Secret)) 'O segredo foi passado em argumentos do frontend.'
    Assert-True (($apiCall.ArgumentList -join ' ') -notmatch [regex]::Escape($apiCall.Secret)) 'O segredo foi passado em argumentos da API.'
    $stackSecretBytes = [Convert]::FromBase64String($apiCall.Secret)
    try {
        Assert-True ($stackSecretBytes.Length -eq 32) 'O segredo da stack não contém 32 bytes.'
        Assert-True ([Convert]::ToBase64String($stackSecretBytes) -ceq $apiCall.Secret) 'O segredo da stack não é Base64 canônico.'
    }
    finally {
        [Array]::Clear($stackSecretBytes, 0, $stackSecretBytes.Length)
    }
    Assert-True ($global:RunLocalApiKilledProcessIds.Contains($frontendCall.Process.Id)) 'O frontend/árvore não foi encerrado após a saída da API.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process') -eq $databasePath) 'O caminho original não foi restaurado após a stack.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process') -ceq $providedSecret) 'O segredo anterior não foi restaurado após a stack.'

    $global:RunLocalApiProcesses.Clear()
    $global:RunLocalApiKilledProcessIds.Clear()
    $global:RunLocalApiExitProcess = 'api'
    $global:RunLocalApiExitCode = 0
    [Environment]::SetEnvironmentVariable('Backend__ModoAvaliacao', 'herdado-sintetico', 'Process')
    $stackOutput = (& $script:RunnerPath -DatabasePath $databasePath -StartFrontend -Evaluation 2>&1 | Out-String)
    Assert-True ([string]::IsNullOrWhiteSpace($stackOutput)) 'A avaliação produziu saída inesperada.'
    Assert-True ($global:RunLocalApiProcesses.Count -eq 2) 'A avaliação não iniciou frontend e API.'
    Assert-True ($global:RunLocalApiProcesses[0].EvaluationMode -ceq 'true' -and $global:RunLocalApiProcesses[1].EvaluationMode -ceq 'true') 'O sinal temporário de avaliação não chegou a frontend/API.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__ModoAvaliacao', 'Process') -ceq 'herdado-sintetico') 'O modo anterior não foi restaurado após a avaliação.'

    $global:RunLocalApiProcesses.Clear()
    [Environment]::SetEnvironmentVariable('VendasLocal__PortaInterface', '70000', 'Process')
    $failureMessage = ''
    try {
        $null = & $script:RunnerPath -DatabasePath $databasePath -StartFrontend 2>&1
    }
    catch {
        $failureMessage = $_.Exception.Message
    }
    Assert-True ($failureMessage -match 'VendasLocal__PortaInterface') 'O iniciador aceitou porta de interface inválida.'
    Assert-True ($global:RunLocalApiProcesses.Count -eq 0) 'A stack iniciou processos com porta inválida.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process') -ceq $providedSecret) 'O segredo foi alterado antes da rejeição da porta inválida.'
    [Environment]::SetEnvironmentVariable('VendasLocal__PortaInterface', '4317', 'Process')

    $global:RunLocalApiProcesses.Clear()
    $global:RunLocalApiKilledProcessIds.Clear()
    $global:RunLocalApiExitProcess = 'frontend'
    $global:RunLocalApiExitCode = 9
    $failureMessage = ''
    try {
        $null = & $script:RunnerPath -DatabasePath $databasePath -StartFrontend 2>&1
    }
    catch {
        $failureMessage = $_.Exception.Message
    }
    Assert-True ($failureMessage -match 'stack local terminou com código 9') 'A falha do frontend não foi propagada com diagnóstico seguro.'
    Assert-True ($global:RunLocalApiKilledProcessIds.Contains($global:RunLocalApiProcesses[1].Process.Id)) 'A API/árvore não foi encerrada após falha do frontend.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process') -eq $databasePath) 'O caminho não foi restaurado após falha da stack.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process') -ceq $providedSecret) 'O segredo não foi restaurado após falha da stack.'

    $global:RunLocalApiProcesses.Clear()
    $global:RunLocalApiKilledProcessIds.Clear()
    $global:RunLocalApiFailStartNumber = 2
    $failureMessage = ''
    try {
        $null = & $script:RunnerPath -DatabasePath $databasePath -StartFrontend 2>&1
    }
    catch {
        $failureMessage = $_.Exception.Message
    }
    Assert-True ($failureMessage -match 'Falha sintética ao iniciar processo') 'A falha ao iniciar a API não foi propagada.'
    Assert-True ($global:RunLocalApiProcesses.Count -eq 1) 'O teste de falha de startup iniciou processo além do frontend.'
    Assert-True ($global:RunLocalApiKilledProcessIds.Contains($global:RunLocalApiProcesses[0].Process.Id)) 'O frontend não foi encerrado após falha ao iniciar a API.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process') -eq $databasePath) 'O caminho não foi restaurado após falha de startup.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process') -ceq $providedSecret) 'O segredo não foi restaurado após falha de startup.'

    $global:RunLocalApiProcesses.Clear()
    $global:RunLocalApiKilledProcessIds.Clear()
    $global:RunLocalApiFailStartNumber = 0
    $global:RunLocalApiInterrupt = $true
    $failureMessage = ''
    try {
        $null = & $script:RunnerPath -DatabasePath $databasePath -StartFrontend 2>&1
    }
    catch {
        $failureMessage = $_.Exception.Message
    }
    Assert-True ($failureMessage -match 'Interrupção sintética do iniciador') 'A interrupção não encerrou o laço da stack.'
    Assert-True ($global:RunLocalApiKilledProcessIds.Count -eq 2) 'A interrupção não encerrou as duas árvores da stack.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process') -eq $databasePath) 'O caminho não foi restaurado após interrupção.'
    Assert-True ([Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process') -ceq $providedSecret) 'O segredo não foi restaurado após interrupção.'

    Write-Output "Run-LocalApi.Tests: $global:RunLocalApiPassed verificações aprovadas."
}
finally {
    [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $previousDatabasePath, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $previousLocalSecret, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__ModoAvaliacao', $previousEvaluationMode, 'Process')
    [Environment]::SetEnvironmentVariable('VendasLocal__PortaInterface', $previousFrontendPort, 'Process')
    if ([IO.Directory]::Exists($temporaryDirectory)) {
        [IO.Directory]::Delete($temporaryDirectory, $true)
    }
    Remove-Variable -Name RunLocalApiDotnetCalls -Scope Global -ErrorAction SilentlyContinue
    Remove-Variable -Name RunLocalApiProcesses -Scope Global -ErrorAction SilentlyContinue
    Remove-Variable -Name RunLocalApiKilledProcessIds -Scope Global -ErrorAction SilentlyContinue
    Remove-Variable -Name RunLocalApiExitProcess -Scope Global -ErrorAction SilentlyContinue
    Remove-Variable -Name RunLocalApiExitCode -Scope Global -ErrorAction SilentlyContinue
    Remove-Variable -Name RunLocalApiFailStartNumber -Scope Global -ErrorAction SilentlyContinue
    Remove-Variable -Name RunLocalApiInterrupt -Scope Global -ErrorAction SilentlyContinue
    Remove-Variable -Name RunLocalApiPassed -Scope Global -ErrorAction SilentlyContinue
}
