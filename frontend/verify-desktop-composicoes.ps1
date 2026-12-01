$ErrorActionPreference = 'Stop'

Push-Location $PSScriptRoot
try {
    $builds = @(
        @{ Script = 'build'; Output = 'dist/vendas-em-aberto'; EsperaDeteccaoTauri = $false; EsperaBridgeIpc = $false },
        @{ Script = 'build:local'; Output = 'dist/vendas-em-aberto'; EsperaDeteccaoTauri = $false; EsperaBridgeIpc = $false },
        @{ Script = 'build:desktop'; Output = 'dist/vendas-em-aberto-desktop'; EsperaDeteccaoTauri = $true; EsperaBridgeIpc = $true }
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

        $indexHtml = [IO.File]::ReadAllText((Join-Path $browserOutputPath 'index.html'))
        if ($indexHtml -notmatch '<link[^>]+rel="icon"[^>]+type="image/png"[^>]+href="favicon\.png"' -or
            -not (Test-Path (Join-Path $browserOutputPath 'favicon.png'))) {
            throw "Build $($build.Script) não referencia o favicon PNG local derivado da logo."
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
        if ($hasIpcBridge -ne $build.EsperaBridgeIpc) {
            throw "Composição incorreta em $($build.Script): bridge IPC presente=$hasIpcBridge, esperado=$($build.EsperaBridgeIpc)."
        }

        if ($build.EsperaDeteccaoTauri) {
            if ($indexHtml -match '<style\b|<script(?![^>]*\bsrc=)') {
                throw 'Build desktop contém style ou script inline incompatível com a CSP.'
            }
            if ($indexHtml -notmatch '<link[^>]+rel="stylesheet"[^>]+href="styles-[^\"]+\.css"') {
                throw 'Build desktop não referencia a folha de estilos externa esperada.'
            }
            if ($indexHtml -notmatch '<script[^>]+src="main-[^\"]+\.js"') {
                throw 'Build desktop não referencia o script principal externo esperado.'
            }
            $css = Get-ChildItem $browserOutputPath -Filter 'styles-*.css' -File
            if ($css.Count -ne 1 -or $css[0].Length -eq 0) {
                throw 'Build desktop deve conter uma folha de estilos não vazia.'
            }
            $assets = Get-ChildItem (Join-Path $browserOutputPath 'imgs') -File -Recurse
            if ($assets.Count -eq 0) {
                throw 'Build desktop não contém os assets de imagem locais esperados.'
            }
            Write-Host "OK: CSP desktop, sem style/script inline; CSS externo e $($assets.Count) assets locais."
        }

        Write-Host "OK: $($build.Script), saída $($build.Output), detecção Tauri=$hasTauriDetection, bridge IPC=$hasIpcBridge."
    }
}
finally {
    Pop-Location
}
