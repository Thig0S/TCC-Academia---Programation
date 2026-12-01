param(
    [Parameter(Mandatory = $false)]
    [string]$SetupPath
)

$ErrorActionPreference = 'SilentlyContinue'

function Get-CommandVersion {
    param([string]$Name)

    $command = Get-Command $Name -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $command) {
        return 'ausente'
    }

    try {
        $version = & $command.Source --version 2>$null | Select-Object -First 1
        if ($version) {
            return [string]$version
        }
    }
    catch {
        # Alguns comandos não aceitam --version; a presença ainda é informativa.
    }

    return 'presente (versão não consultada)'
}

$os = Get-CimInstance -ClassName Win32_OperatingSystem
$cpu = Get-CimInstance -ClassName Win32_Processor | Select-Object -First 1

Write-Output '=== Ambiente Windows (diagnóstico somente de leitura) ==='
Write-Output "Windows: $($os.Caption)"
Write-Output "Build: $($os.BuildNumber)"
Write-Output "Arquitetura do Windows: $($os.OSArchitecture)"
Write-Output "Arquitetura da CPU: $($cpu.AddressWidth)-bit"

$webViewRoots = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\EdgeWebView\Application'),
    (Join-Path $env:ProgramFiles 'Microsoft\EdgeWebView\Application'),
    (Join-Path $env:LOCALAPPDATA 'Microsoft\EdgeWebView\Application')
) | Where-Object { $_ }

$webViewExecutables = foreach ($root in $webViewRoots) {
    if (Test-Path -LiteralPath $root -PathType Container) {
        Get-ChildItem -LiteralPath $root -Filter 'msedgewebview2.exe' -File -Recurse |
            Where-Object { $_.Directory.Name -match '^\d+\.' }
    }
}

$webViewVersion = $webViewExecutables |
    ForEach-Object { $_.VersionInfo.FileVersion } |
    Where-Object { $_ } |
    Sort-Object -Unique |
    Select-Object -First 1

if ($webViewVersion) {
    Write-Output "Microsoft Edge WebView2 Runtime: presente (versão $webViewVersion)"
}
else {
    Write-Output 'Microsoft Edge WebView2 Runtime: não localizado nos caminhos padrão'
}

$uninstallRoots = @(
    'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall',
    'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall',
    'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall'
)

$pilotInstallations = foreach ($root in $uninstallRoots) {
    if (Test-Path -LiteralPath $root) {
        Get-ChildItem -LiteralPath $root |
            ForEach-Object { Get-ItemProperty -LiteralPath $_.PSPath } |
            Where-Object { $_.DisplayName -like '*Vendas em Aberto Piloto Desktop*' }
    }
}

$pilotVersion = $pilotInstallations |
    Select-Object -ExpandProperty DisplayVersion -Unique |
    Select-Object -First 1

if ($pilotInstallations) {
    Write-Output "Instalador do piloto registrado no Windows: sim (versão $pilotVersion)"
}
else {
    Write-Output 'Instalador do piloto registrado no Windows: não localizado'
}

Write-Output '=== Ferramentas de desenvolvimento (apenas presença/versão) ==='
foreach ($name in @('node', 'npm', 'dotnet', 'rustc', 'cargo')) {
    Write-Output ("{0}: {1}" -f $name, (Get-CommandVersion -Name $name))
}

Write-Output '=== Instalador NSIS (opcional) ==='
if ($SetupPath) {
    if (Test-Path -LiteralPath $SetupPath -PathType Leaf) {
        $setup = Get-Item -LiteralPath $SetupPath
        $hash = Get-FileHash -LiteralPath $setup.FullName -Algorithm SHA256
        Write-Output "Instalador encontrado: sim ($($setup.Length) bytes)"
        Write-Output "SHA-256: $($hash.Hash)"
    }
    else {
        Write-Output 'Instalador: caminho informado não encontrado; nenhum arquivo foi alterado.'
    }
}
else {
    Write-Output 'SHA-256 não consultado (nenhum caminho do instalador informado).'
}

Write-Output '=== Fim: nenhuma configuração ou dado do aplicativo foi alterado ==='
