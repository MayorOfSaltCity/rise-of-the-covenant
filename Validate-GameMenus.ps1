param([string]$Unity)
$ErrorActionPreference = "Stop"
$Project = $PSScriptRoot
if (!$Unity) {
    $Version = ((Get-Content "$Project\ProjectSettings\ProjectVersion.txt" | Select-String '^m_EditorVersion:').Line -split ':',2)[1].Trim()
    $Unity = "C:\Program Files\Unity\Hub\Editor\$Version\Editor\Unity.exe"
}
if (!(Test-Path $Unity)) { throw "Unity executable not found: $Unity" }
$Logs = Join-Path $env:TEMP ("CovenantMenus-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $Logs | Out-Null
$Arguments = @("-batchmode","-nographics","-projectPath `"$Project`"","-runTests","-testPlatform EditMode","-testResults `"$Logs\Results.xml`"","-logFile `"$Logs\Unity.log`"")
$p = Start-Process -FilePath $Unity -ArgumentList $Arguments -Wait -PassThru
if (Select-String -Path "$Logs\Unity.log" -Pattern 'error CS\d+','Compilation failed') { throw "Compilation failed. See $Logs" }
if ($p.ExitCode -ne 0) { throw "Unity exited $($p.ExitCode). See $Logs" }
if (!(Test-Path "$Logs\Results.xml")) { throw "Missing test results. See $Logs" }
[xml]$Results = Get-Content "$Logs\Results.xml"
if ($Results.'test-run'.result -ne 'Passed') { throw "Tests failed. See $Logs" }
Write-Host "VALIDATION PASSED. Logs: $Logs" -ForegroundColor Green
