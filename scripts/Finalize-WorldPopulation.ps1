<#
.SYNOPSIS
  Add only missing controlled-settlement personnel; verify the real world before publishing.
.EXAMPLE
  .\scripts\Finalize-WorldPopulation.ps1
.EXAMPLE
  .\scripts\Finalize-WorldPopulation.ps1 -VerifyOnly -UnityPath 'C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe'
#>
[CmdletBinding()]
param(
    [string] $UnityPath,
    [switch] $VerifyOnly,
    [ValidateRange(5,120)][int] $UnityTimeoutMinutes = 45
)

$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Scene = Join-Path $Root 'Assets/Scenes/GameWorld.unity'
$LogRoot = Join-Path $Root ('Logs/WorldPopulationFinalization/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))

function Assert-EditorClosed {
    if (Get-Process Unity -ErrorAction SilentlyContinue) {
        throw 'Close Unity before running world population finalisation.'
    }
}

function Invoke-UnityBatch {
    param([Parameter(Mandatory)][string]$Name, [Parameter(Mandatory)][string[]]$Arguments)
    Assert-EditorClosed
    $log = Join-Path $LogRoot "$Name.log"
    $argsList = @('-batchmode','-projectPath',$Root,'-logFile',$log) + $Arguments
    $quoted = foreach ($arg in $argsList) {
        if ($arg.Contains('"') -or $arg.EndsWith('\')) { throw "Unsupported Unity argument: $arg" }
        '"' + $arg + '"'
    }
    Write-Host "Unity: $Name (log: $log)" -ForegroundColor Cyan
    $proc = Start-Process -FilePath $UnityPath -ArgumentList ($quoted -join ' ') -WorkingDirectory $Root -PassThru
    if (-not $proc.WaitForExit($UnityTimeoutMinutes * 60000)) {
        try { $proc.Kill(); $proc.WaitForExit() } catch { Write-Warning "Unable to stop timed-out Unity process: $_" }
        throw "Unity $Name timed out. See $log."
    }
    $proc.Refresh()
    if ($proc.ExitCode -ne 0) {
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 40 | Out-Host }
        throw "Unity $Name failed (exit $($proc.ExitCode)). See $log."
    }
    if (-not (Test-Path -LiteralPath $log)) { throw "Missing Unity log: $log" }
    $errors = @(Select-String -LiteralPath $log -Pattern 'error CS\d{4}:','Shader error','Scripts have compiler errors','Compilation failed' -CaseSensitive:$false)
    if ($errors.Count -gt 0) {
        $errors | Select-Object -First 15 | Out-Host
        throw "Compilation/shader errors in $log."
    }
    return $log
}
function Assert-TestResults {
    param([string]$Path,[string[]]$Required=@())
    if (-not (Test-Path -LiteralPath $Path)) { throw "Missing NUnit XML: $Path" }
    [xml]$xml = Get-Content -LiteralPath $Path -Raw
    $run = $xml.SelectSingleNode('/test-run')
    if ($null -eq $run -or $run.GetAttribute('result') -cne 'Passed' -or $run.GetAttribute('failed') -ne '0') {
        throw "Failing/incomplete Unity tests: $Path"
    }
    $cases = @($run.SelectNodes('.//test-case'))
    if ($cases.Count -eq 0) { throw "No discovered Unity tests: $Path" }
    foreach ($name in $Required) {
        $passed = @($cases | Where-Object { $_.GetAttribute('fullname') -ceq $name -and $_.GetAttribute('result') -ceq 'Passed' })
        if ($passed.Count -ne 1) { throw "Required smoke test did not pass exactly once: $name" }
    }
    Write-Host "PASS: $($cases.Count) Unity test cases" -ForegroundColor Green
}

try {
    Assert-EditorClosed
    $version = (Get-Content -LiteralPath (Join-Path $Root 'ProjectSettings/ProjectVersion.txt') |
        Where-Object { $_ -match '^m_EditorVersion:\s*(\S+)' } | Select-Object -First 1)
    if ($version -notmatch '^m_EditorVersion:\s*(\S+)') { throw 'Unable to determine required Unity version.' }
    $required = $Matches[1]
    if (-not $UnityPath) { $UnityPath = $env:UNITY_EDITOR }
    if (-not $UnityPath) { $UnityPath = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$required/Editor/Unity.exe" }
    if (-not (Test-Path -LiteralPath $UnityPath -PathType Leaf)) { throw "Unity $required not found. Supply -UnityPath." }
    $UnityPath = (Resolve-Path -LiteralPath $UnityPath).Path
    foreach ($dir in @('Assets/UMA','Assets/FantasyGarment')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Root $dir) -PathType Container)) {
            throw "Missing local package: $dir. Restore the existing licensed assets before running."
        }
    }
    if (-not (Test-Path -LiteralPath $Scene -PathType Leaf)) { throw 'GameWorld scene missing. Do not rebuild without checking the checkout.' }
    $dotnet = (Get-Command dotnet -ErrorAction Stop).Source
    New-Item -ItemType Directory -Path $LogRoot -Force | Out-Null

    if (-not $VerifyOnly) {
        Copy-Item -LiteralPath $Scene -Destination (Join-Path $LogRoot 'GameWorld.before.unity')
        Write-Host "Scene backup: $LogRoot\GameWorld.before.unity" -ForegroundColor Cyan
    }

    foreach ($spec in @('WorldMemory','Emotion','Mind','Reasoning','Integration','Dialogue')) {
        $project = Join-Path $Root "tests/$spec.Specs"
        if (-not (Test-Path -LiteralPath $project -PathType Container)) { throw "Spec project missing: $project" }
        Write-Host "dotnet: $spec.Specs" -ForegroundColor Cyan
        $out = Join-Path $LogRoot "$spec.Specs.log"
        $err = Join-Path $LogRoot "$spec.Specs.stderr.log"
        $proc = Start-Process -FilePath $dotnet -ArgumentList ('run --project "' + $project + '"') -WorkingDirectory $Root -RedirectStandardOutput $out -RedirectStandardError $err -Wait -PassThru
        Get-Content -LiteralPath $out | Out-Host
        Get-Content -LiteralPath $err | Out-Host
        if ($proc.ExitCode -ne 0) { throw "Core specification failed: $spec (exit $($proc.ExitCode))" }
    }

    if ($VerifyOnly) {
        $log = Invoke-UnityBatch -Name 'population-verify' -Arguments @('-executeMethod','CovenantPopulationRoleVerification.Verify','-quit')
    } else {
        $log = Invoke-UnityBatch -Name 'population-finalize' -Arguments @('-executeMethod','CovenantPopulation.FinalizeWorldPopulation','-quit')
        if (-not (Select-String -LiteralPath $log -Pattern 'COVENANT_WORLD_POPULATION_FINALIZED' -Quiet)) { throw "Finalisation did not complete: $log" }
    }
    if (-not (Select-String -LiteralPath $log -Pattern 'Population: identity, occupation transfer, death, qualification, save round-trip, unique sheets, controlled settlement ratio and humanoid library verified' -Quiet)) {
        throw "Population verifier did not complete: $log"
    }

    $edit = Join-Path $LogRoot 'editmode.xml'
    Invoke-UnityBatch -Name 'editmode' -Arguments @('-runTests','-testPlatform','editmode','-testResults',$edit) | Out-Null
    Assert-TestResults -Path $edit
    $play = Join-Path $LogRoot 'playmode.xml'
    Invoke-UnityBatch -Name 'playmode' -Arguments @('-runTests','-testPlatform','playmode','-assemblyNames','Covenant.Weathering.PlayModeTests','-testResults',$play) | Out-Null
    Assert-TestResults -Path $play -Required @('WorldWeatheringSmokeTests.AssembledWorldInstallsWeatheringAndKeepsLowTierCleanOfAirborneDust','WorldWeatheringSmokeTests.HearthspirePopulationWalksOnNavigableGroundAndLightingHasContrast')

    Write-Host 'PASS: population finalisation/verification and tests.' -ForegroundColor Green
    Write-Host 'Open GameWorld in Unity and visually inspect the three staffed settlements before committing the updated scene.'
    Write-Host 'No git commit or push has been performed. Review git status and stage only intended scene changes.'
    Write-Host "Logs: $LogRoot"
    exit 0
}
catch {
    Write-Error -ErrorAction Continue "Finalisation stopped: $_"
    Write-Host "Logs and scene backup (if created): $LogRoot"
    Write-Host 'No automatic restore, commit, or push was performed.'
    exit 1
}
