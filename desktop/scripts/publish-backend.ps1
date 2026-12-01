$ErrorActionPreference = 'Stop'

$desktopRoot = Split-Path -Parent $PSScriptRoot
$repositoryRoot = Split-Path -Parent $desktopRoot
$publishRoot = Join-Path $desktopRoot 'publish'

$apiProject = Join-Path $repositoryRoot 'backend/src/VendasEmAberto.Api/VendasEmAberto.Api.csproj'
$importerProject = Join-Path $repositoryRoot 'backend/src/VendasEmAberto.Importador/VendasEmAberto.Importador.csproj'
$commonArguments = @(
    '--configuration', 'Release',
    '--runtime', 'win-x64',
    '--self-contained', 'true',
    '-p:PublishTrimmed=false',
    '-p:PublishSingleFile=false',
    '-p:PublishAot=false',
    '-p:RestoreLockedMode=true',
    '-p:DeleteExistingFiles=true'
)

foreach ($publish in @(
    @{ Name = 'API'; Project = $apiProject; Output = (Join-Path $publishRoot 'api') },
    @{ Name = 'Importador'; Project = $importerProject; Output = (Join-Path $publishRoot 'importador') }
)) {
    Write-Host "Publicando $($publish.Name) autocontido para win-x64..."
    & dotnet publish $publish.Project @commonArguments '--output' $publish.Output
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish falhou para $($publish.Name), código $LASTEXITCODE."
    }
}

Write-Host "Publicações prontas em $publishRoot."
