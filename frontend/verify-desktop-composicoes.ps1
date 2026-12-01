$ErrorActionPreference = 'Stop'

Push-Location $PSScriptRoot
try {
    $builds = @(
        @{ Script = 'build'; Output = 'dist/vendas-em-aberto'; EsperaDeteccaoTauri = $false },
        @{ Script = 'build:local'; Output = 'dist/vendas-em-aberto'; EsperaDeteccaoTauri = $false },
        @{ Script = 'build:desktop'; Output = 'dist/vendas-em-aberto-desktop'; EsperaDeteccaoTauri = $true }
    )

    foreach ($build in $builds) {
        Write-Host "Executando npm run $($build.Script)..."
        & npm run $build.Script
        if ($LASTEXITCODE -ne 0) {
            throw "npm run $($build.Script) falhou com código $LASTEXITCODE."
        }

        $outputPath = Join-Path $PSScriptRoot $build.Output
        $browserOutputPath = Join-Path $outputPath 'browser'
        if (-not (Test-Path (Join-Path $browserOutputPath 'index.html'))) {
            throw "Build $($build.Script) não gerou index.html em $browserOutputPath."
        }

        $scripts = Get-ChildItem $browserOutputPath -Filter '*.js' -File -Recurse
        $hasTauriDetection = $false
        $hasIpcBridge = $false
        foreach ($script in $scripts) {
            $content = [IO.File]::ReadAllText($script.FullName)
            $hasTauriDetection = $hasTauriDetection -or $content.Contains('.isTauri')
            $hasIpcBridge = $hasIpcBridge -or $content.Contains('__TAURI_INTERNALS__')
        }

        if ($hasTauriDetection -ne $build.EsperaDeteccaoTauri) {
            throw "Composição incorreta em $($build.Script): detecção Tauri presente=$hasTauriDetection."
        }
        if ($hasIpcBridge) {
            throw "Composição incorreta em $($build.Script): bundle contém acesso ao bridge IPC."
        }

        Write-Host "OK: $($build.Script), saída $($build.Output), detecção Tauri=$hasTauriDetection, bridge IPC=$hasIpcBridge."
    }
}
finally {
    Pop-Location
}
