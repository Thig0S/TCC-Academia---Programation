[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$DatabasePath,

    [switch]$StartFrontend,

    [switch]$Evaluation
)

$ErrorActionPreference = 'Stop'

if ($Evaluation -and [string]::IsNullOrWhiteSpace($DatabasePath)) {
    throw 'A avaliação exige -DatabasePath explícito e absoluto.'
}

if ($Evaluation -and -not $StartFrontend) {
    throw 'A avaliação exige -StartFrontend.'
}

if ([string]::IsNullOrWhiteSpace($DatabasePath)) {
    $DatabasePath = [Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process')
}

$usarCaminhoPadrao = [string]::IsNullOrWhiteSpace($DatabasePath)
$databasePathFull = $null

if (-not $usarCaminhoPadrao) {
    $isWindows = [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
    $isFullyQualified = if ($isWindows) {
        $DatabasePath -match '^(?:[A-Za-z]:[\\/]|[\\/]{2}[^\\/]+[\\/][^\\/]+(?:[\\/]|$))'
    }
    else {
        [IO.Path]::IsPathRooted($DatabasePath)
    }

    if (-not $isFullyQualified) {
        throw 'O caminho do banco deve ser absoluto.'
    }

    try {
        $databasePathFull = [IO.Path]::GetFullPath($DatabasePath)
    }
    catch {
        throw 'O caminho do banco informado é inválido.'
    }

    $databaseDirectory = [IO.Path]::GetDirectoryName($databasePathFull)
    if ([string]::IsNullOrEmpty($databaseDirectory) -or -not (Test-Path -LiteralPath $databaseDirectory -PathType Container)) {
        throw 'O diretório pai do banco deve existir antes de iniciar a API.'
    }

    if (Test-Path -LiteralPath $databasePathFull -PathType Container) {
        throw 'O destino do banco deve ser um arquivo, não um diretório.'
    }
}

$frontendDirectory = Join-Path (Split-Path -Parent $PSScriptRoot) 'frontend'
$frontendPort = 4200
if ($StartFrontend) {
    if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
        throw 'A inicialização conjunta está disponível somente no Windows.'
    }

    if (-not (Get-Command 'npm.cmd' -ErrorAction SilentlyContinue)) {
        throw 'Node.js e npm devem estar instalados para iniciar o frontend local.'
    }

    $frontendEntryPoint = Join-Path $frontendDirectory 'node_modules/@angular/cli/bin/ng.js'
    if (-not (Test-Path -LiteralPath $frontendEntryPoint -PathType Leaf)) {
        throw 'As dependências do frontend não estão instaladas; execute npm ci em frontend/.'
    }

    $configuredFrontendPort = [Environment]::GetEnvironmentVariable('VendasLocal__PortaInterface', 'Process')
    if (-not [string]::IsNullOrEmpty($configuredFrontendPort)) {
        $parsedFrontendPort = 0
        $portIsDigitsOnly = $configuredFrontendPort -match '^\d+$'
        $portParsed = [int]::TryParse($configuredFrontendPort, [ref]$parsedFrontendPort)
        $portOutOfRange = $parsedFrontendPort -lt 1024 -or $parsedFrontendPort -gt 65535
        if (-not $portIsDigitsOnly -or -not $portParsed -or $portOutOfRange) {
            throw 'VendasLocal__PortaInterface deve ser inteiro entre 1024 e 65535.'
        }

        $frontendPort = $parsedFrontendPort
    }
}

$previousDatabasePath = [Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process')
$previousLocalSecret = [Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process')
$previousEvaluationMode = [Environment]::GetEnvironmentVariable('Backend__ModoAvaliacao', 'Process')
$randomGenerator = $null
$secretBytes = $null
$locationPushed = $false
$exitCode = 0
$apiProcess = $null
$frontendProcess = $null

function Stop-LocalProcessTree {
    param([object]$Process)

    if ($null -eq $Process) {
        return
    }

    try {
        $Process.Refresh()
        if (-not $Process.HasExited) {
            & taskkill.exe /PID $Process.Id /T /F 2>$null | Out-Null
            if ($LASTEXITCODE -ne 0) {
                $Process.Kill()
            }
            $null = $Process.WaitForExit(10000)
        }
    }
    catch {
        # Cleanup is best effort; never print process environment or secret values.
    }
}

try {
    if ($usarCaminhoPadrao) {
        [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $null, 'Process')
    }
    else {
        [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $databasePathFull, 'Process')
    }

    [Environment]::SetEnvironmentVariable(
        'Backend__ModoAvaliacao',
        $(if ($Evaluation) { 'true' } else { $null }),
        'Process')

    if ($StartFrontend -or [string]::IsNullOrEmpty($previousLocalSecret)) {
        $secretBytes = New-Object byte[] 32
        $randomGenerator = [Security.Cryptography.RandomNumberGenerator]::Create()
        $randomGenerator.GetBytes($secretBytes)
        $localSecret = [Convert]::ToBase64String($secretBytes)
        [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $localSecret, 'Process')
    }

    if ($StartFrontend) {
        $frontendCommand = "npm.cmd run start:local -- --port $frontendPort"
        $frontendProcess = Start-Process `
            -FilePath $env:ComSpec `
            -ArgumentList @('/d', '/s', '/c', $frontendCommand) `
            -WorkingDirectory $frontendDirectory `
            -NoNewWindow `
            -PassThru
        $apiProcess = Start-Process `
            -FilePath 'dotnet.exe' `
            -ArgumentList @('run', '--project', 'src/VendasEmAberto.Api/VendasEmAberto.Api.csproj', '-c', 'Release') `
            -WorkingDirectory $PSScriptRoot `
            -NoNewWindow `
            -PassThru

        while (-not $apiProcess.HasExited -and -not $frontendProcess.HasExited) {
            Start-Sleep -Milliseconds 250
            $apiProcess.Refresh()
            $frontendProcess.Refresh()
        }

        if ($apiProcess.HasExited) {
            $exitCode = $apiProcess.ExitCode
        }
        elseif ($frontendProcess.HasExited) {
            $exitCode = $frontendProcess.ExitCode
        }
    }
    else {
        Push-Location -LiteralPath $PSScriptRoot
        $locationPushed = $true
        & dotnet run --project 'src/VendasEmAberto.Api/VendasEmAberto.Api.csproj' -c Release
        $exitCode = $LASTEXITCODE
    }
}
finally {
    if ($StartFrontend) {
        Stop-LocalProcessTree -Process $apiProcess
        Stop-LocalProcessTree -Process $frontendProcess
    }

    if ($locationPushed) {
        Pop-Location
    }

    [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $previousDatabasePath, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $previousLocalSecret, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__ModoAvaliacao', $previousEvaluationMode, 'Process')

    if ($randomGenerator) {
        $randomGenerator.Dispose()
    }

    if ($secretBytes) {
        [Array]::Clear($secretBytes, 0, $secretBytes.Length)
    }

    $localSecret = $null
}

if ($exitCode -ne 0) {
    if ($StartFrontend) {
        throw "A stack local terminou com código $exitCode."
    }

    throw "dotnet run terminou com código $exitCode."
}
