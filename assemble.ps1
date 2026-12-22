$ErrorActionPreference = "Stop"

$unity = "C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe"
$project = $PSScriptRoot
$log = Join-Path $project "assembly.log"

if (Get-Process Unity -ErrorAction SilentlyContinue) {
    Write-Host "Close Unity before assembling scenes." -ForegroundColor Red
    exit 1
}

Write-Host "Assembling game scenes..." -ForegroundColor Cyan

$p = Start-Process -FilePath $unity -ArgumentList @(
    "-batchmode",
    "-nographics",
    "-quit",
    "-projectPath", "`"$project`"",
    "-executeMethod", "CovenantSceneAssembly.Assemble",
    "-logFile", "`"$log`""
) -Wait -PassThru

if ($p.ExitCode -eq 0) {
    Write-Host "Scene assembly successful." -ForegroundColor Green
}
else {
    Write-Host "Scene assembly failed." -ForegroundColor Red

    Get-Content $log |
    Where-Object { $_ -match "error|Exception" } |
    Sort-Object -Unique
}

Write-Host "Exit code: $($p.ExitCode)"
Write-Host "Log: $log"

exit $p.ExitCode