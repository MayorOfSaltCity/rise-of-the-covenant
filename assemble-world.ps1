$ErrorActionPreference = "Stop"

$unity = "C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe"
$project = $PSScriptRoot
$log = Join-Path $project "world-assembly.log"
$heightmaps = Join-Path $project "Assets\World\Heightmaps"

if (Get-Process Unity -ErrorAction SilentlyContinue) {
    Write-Host "Close Unity before assembling the world." -ForegroundColor Red
    exit 1
}

if (!(Test-Path $heightmaps)) {
    New-Item -ItemType Directory -Path $heightmaps -Force | Out-Null
}

$tiles = @(Get-ChildItem $heightmaps -Filter "*.r16" -Recurse)

if ($tiles.Count -ne 24) {
    Write-Host "Expected 24 R16 terrain tiles. Found $($tiles.Count)." -ForegroundColor Red
    Write-Host "Place the terrain tiles in $heightmaps"
    exit 1
}

Write-Host "Assembling world terrain..." -ForegroundColor Cyan
Write-Host "Terrain tiles: $($tiles.Count)"

$p = Start-Process -FilePath $unity -ArgumentList @(
    "-batchmode",
    "-nographics",
    "-quit",
    "-projectPath", "`"$project`"",
    "-executeMethod", "CovenantWorldAssembly.Assemble",
    "-logFile", "`"$log`""
) -Wait -PassThru

if ($p.ExitCode -eq 0) {
    Write-Host "World assembly successful." -ForegroundColor Green
}
else {
    Write-Host "World assembly failed." -ForegroundColor Red

    Get-Content $log |
    Where-Object { $_ -match "error|Exception" } |
    Sort-Object -Unique
}

Write-Host "Exit code: $($p.ExitCode)"
Write-Host "Log: $log"

exit $p.ExitCode