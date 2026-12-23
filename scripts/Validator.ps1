$ErrorActionPreference = "Stop"

git fetch origin
git switch feature/free-will-combat
git pull --ff-only

if ($LASTEXITCODE -ne 0) {
    throw "Git synchronisation failed."
}

$Project = (Get-Location).Path

$Version = (
    Get-Content "$Project\ProjectSettings\ProjectVersion.txt" |
    Select-String "^m_EditorVersion:"
).ToString().Split(":")[1].Trim()

$Unity = "C:\Program Files\Unity\Hub\Editor\$Version\Editor\Unity.exe"

if (!(Test-Path $Unity)) {
    throw "Unity $Version not found."
}

$Logs = "$Project\Validation"
New-Item -ItemType Directory -Force -Path $Logs | Out-Null

$Arguments = @(
    "-batchmode"
    "-nographics"
    "-projectPath `"$Project`""
    "-runTests"
    "-testPlatform EditMode"
    "-testResults `"$Logs\TestResults.xml`""
    "-logFile `"$Logs\Unity.log`""
)

$Process = Start-Process `
    -FilePath $Unity `
    -ArgumentList $Arguments `
    -Wait `
    -PassThru

$Errors = Select-String `
    -Path "$Logs\Unity.log" `
    -Pattern "error CS\d+", "Compilation failed"

if ($Errors) {
    $Errors | ForEach-Object {
        Write-Host $_.Line -ForegroundColor Red
    }
    throw "Compilation failed."
}

if ($Process.ExitCode -ne 0) {
    throw "Unity validation failed: $($Process.ExitCode)"
}

if (!(Test-Path "$Logs\TestResults.xml")) {
    throw "Test results missing."
}

[xml]$Results = Get-Content "$Logs\TestResults.xml"

if ($Results.'test-run'.result -ne "Passed") {
    throw "Edit Mode tests did not pass."
}

Write-Host "VALIDATION PASSED" -ForegroundColor Green