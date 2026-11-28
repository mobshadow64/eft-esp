$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectFile = Join-Path $projectRoot 'src\TarkovEsp\TarkovEsp.csproj'
$stagingRoot = Join-Path $projectRoot '.build\release'

New-Item -ItemType Directory -Force -Path $stagingRoot | Out-Null

Write-Host 'Publishing TarkovEsp Release (win-x64)...'
dotnet publish $projectFile `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    --property:PublishSingleFile=true `
    --property:IncludeNativeLibrariesForSelfExtract=true `
    --output $stagingRoot

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

Copy-Item -LiteralPath (Join-Path $stagingRoot 'TarkovEsp.exe') -Destination (Join-Path $projectRoot 'TarkovEsp.exe') -Force
$pdb = Join-Path $stagingRoot 'TarkovEsp.pdb'
if (Test-Path -LiteralPath $pdb) {
    Copy-Item -LiteralPath $pdb -Destination (Join-Path $projectRoot 'TarkovEsp.pdb') -Force
}

$rootData = Join-Path $projectRoot 'data'
New-Item -ItemType Directory -Force -Path $rootData | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $projectRoot 'logs') | Out-Null
Copy-Item -LiteralPath (Join-Path $stagingRoot 'data\config.json') -Destination (Join-Path $rootData 'config.json') -Force
Copy-Item -LiteralPath (Join-Path $stagingRoot 'data\offsets.json') -Destination (Join-Path $rootData 'offsets.json') -Force

Write-Host "Build ready: $(Join-Path $projectRoot 'TarkovEsp.exe')"
Write-Host "Launch with: $(Join-Path $projectRoot 'Loader.ps1')"
