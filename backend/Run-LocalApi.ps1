[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$DatabasePath
)

$ErrorActionPreference = 'Stop'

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

$previousDatabasePath = [Environment]::GetEnvironmentVariable('Backend__CaminhoBanco', 'Process')
$previousLocalSecret = [Environment]::GetEnvironmentVariable('Backend__SegredoLocal', 'Process')
$randomGenerator = $null
$secretBytes = $null
$locationPushed = $false
$exitCode = 0

try {
    if ($usarCaminhoPadrao) {
        [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $null, 'Process')
    }
    else {
        [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $databasePathFull, 'Process')
    }

    if ([string]::IsNullOrEmpty($previousLocalSecret)) {
        $secretBytes = New-Object byte[] 32
        $randomGenerator = [Security.Cryptography.RandomNumberGenerator]::Create()
        $randomGenerator.GetBytes($secretBytes)
        $localSecret = [Convert]::ToBase64String($secretBytes)
        [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $localSecret, 'Process')
    }

    Push-Location -LiteralPath $PSScriptRoot
    $locationPushed = $true
    & dotnet run --project 'src/VendasEmAberto.Api/VendasEmAberto.Api.csproj' -c Release
    $exitCode = $LASTEXITCODE
}
finally {
    if ($locationPushed) {
        Pop-Location
    }

    [Environment]::SetEnvironmentVariable('Backend__CaminhoBanco', $previousDatabasePath, 'Process')
    [Environment]::SetEnvironmentVariable('Backend__SegredoLocal', $previousLocalSecret, 'Process')

    if ($randomGenerator) {
        $randomGenerator.Dispose()
    }

    if ($secretBytes) {
        [Array]::Clear($secretBytes, 0, $secretBytes.Length)
    }

    $localSecret = $null
}

if ($exitCode -ne 0) {
    throw "dotnet run terminou com código $exitCode."
}
