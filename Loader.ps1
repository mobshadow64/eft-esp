$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$executable = Join-Path $projectRoot 'TarkovEsp.exe'

if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    Write-Error "TarkovEsp.exe was not found. Run Build-Release.ps1 first."
    exit 1
}

Start-Process -FilePath $executable -WorkingDirectory $projectRoot
