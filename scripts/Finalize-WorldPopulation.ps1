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
    [switch] $SkipCoreSpecs,
    [ValidateRange(5,120)][int] $UnityTimeoutMinutes = 45,
    [ValidateRange(1,60)][int] $DotNetTimeoutMinutes = 10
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

# Follow the actual on-disk logs without blocking the child process or keeping
# a PowerShell job alive. Suitable for both Windows PowerShell 5.1 and pwsh.
function Show-NewLogText {
    param([hashtable]$Cursor)
    if (-not (Test-Path -LiteralPath $Cursor.Path -PathType Leaf)) { return }
    $stream = $null
    $reader = $null
    try {
        $share = [System.IO.FileShare]::ReadWrite -bor [System.IO.FileShare]::Delete
        $stream = [System.IO.File]::Open($Cursor.Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, $share)
        if ($stream.Length -lt $Cursor.Offset) { $Cursor.Offset = 0L }
        $null = $stream.Seek($Cursor.Offset, [System.IO.SeekOrigin]::Begin)
        $reader = [System.IO.StreamReader]::new($stream, [System.Text.Encoding]::UTF8, $true, 4096, $true)
        $chunk = $reader.ReadToEnd()
        $Cursor.Offset = $stream.Position
        if ($chunk.Length -gt 0) { Write-Host -NoNewline $chunk }
    }
    catch [System.IO.IOException] {
        # Unity may temporarily lock its log; retry on the next heartbeat.
    }
    finally {
        if ($null -ne $reader) { $reader.Dispose() }
        if ($null -ne $stream) { $stream.Dispose() }
    }
}

function Stop-ObservedProcess {
    param([System.Diagnostics.Process]$Process)
    if ($Process.HasExited) { return }
    try {
        # Legacy Windows PowerShell has no Process.Kill(entireProcessTree).
        # Stop only the process tree launched by this script, never all dotnet/Unity processes.
        $taskkill = Join-Path $env:SystemRoot 'System32/taskkill.exe'
        if (Test-Path -LiteralPath $taskkill) {
            & $taskkill /PID $Process.Id /T /F 2>&1 | Out-Host
        }
        if (-not $Process.HasExited) { $Process.Kill() }
        $null = $Process.WaitForExit(5000)
    }
    catch { Write-Warning "Unable to stop process $($Process.Id): $_" }
}

function Wait-ObservedProcess {
    param(
        [System.Diagnostics.Process]$Process,
        [string]$Name,
        [string[]]$Logs,
        [int]$TimeoutMinutes
    )
    $cursors = @($Logs | ForEach-Object { @{ Path = $_; Offset = 0L } })
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $nextHeartbeat = 10
    Write-Host "Started $Name (PID $($Process.Id)); timeout ${TimeoutMinutes}m." -ForegroundColor DarkCyan
    try {
        while ($true) {
            $finished = $Process.WaitForExit(1000)
            foreach ($cursor in $cursors) { Show-NewLogText -Cursor $cursor }
            if ($finished) { break }
            if ($timer.Elapsed.TotalSeconds -ge $nextHeartbeat) {
                Write-Host ("[still running] {0} | {1:mm\:ss} elapsed | PID {2}" -f $Name, $timer.Elapsed, $Process.Id) -ForegroundColor DarkCyan
                $nextHeartbeat = [int]$timer.Elapsed.TotalSeconds + 10
            }
            if ($timer.Elapsed.TotalMinutes -ge $TimeoutMinutes) {
                throw "$Name timed out after $TimeoutMinutes minutes. Inspect: $($Logs -join ', ')"
            }
        }
        $Process.Refresh()
        if ($Process.ExitCode -ne 0) { throw "$Name failed (exit $($Process.ExitCode)). Inspect: $($Logs -join ', ')" }
        Write-Host "$Name completed successfully." -ForegroundColor Green
    }
    finally {
        if (-not $Process.HasExited) { Stop-ObservedProcess -Process $Process }
    }
}

function Invoke-DotNetStage {
    param([string]$Name,[string[]]$Arguments)
    $stdout = Join-Path $LogRoot "$Name.log"
    $stderr = Join-Path $LogRoot "$Name.stderr.log"
    $quoted = foreach ($arg in $Arguments) {
        if ($arg.Contains('"') -or $arg.EndsWith('\')) { throw "Unsupported dotnet argument: $arg" }
        '"' + $arg + '"'
    }
    Write-Host "dotnet: $Name (logs: $stdout, $stderr)" -ForegroundColor Cyan
    $proc = Start-Process -FilePath $dotnet -ArgumentList ($quoted -join ' ') -WorkingDirectory $Root -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru -NoNewWindow
    Wait-ObservedProcess -Process $proc -Name $Name -Logs @($stdout,$stderr) -TimeoutMinutes $DotNetTimeoutMinutes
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
    Wait-ObservedProcess -Process $proc -Name "Unity $Name" -Logs @($log) -TimeoutMinutes $UnityTimeoutMinutes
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
    New-Item -ItemType Directory -Path $LogRoot -Force | Out-Null

    if (-not $VerifyOnly) {
        Copy-Item -LiteralPath $Scene -Destination (Join-Path $LogRoot 'GameWorld.before.unity')
        Write-Host "Scene backup: $LogRoot\GameWorld.before.unity" -ForegroundColor Cyan
    }

    if ($SkipCoreSpecs) {
        Write-Warning 'Local .NET core specifications explicitly skipped; Unity verification still runs. This is not a full local verification pass.'
    } else {
        $dotnet = (Get-Command dotnet -ErrorAction Stop).Source
        Invoke-DotNetStage -Name 'dotnet-info' -Arguments @('--info')
        foreach ($spec in @('WorldMemory','Emotion','Mind','Reasoning','Integration','Dialogue')) {
            $project = Join-Path $Root "tests/$spec.Specs/$spec.Specs.csproj"
            if (-not (Test-Path -LiteralPath $project -PathType Leaf)) { throw "Spec project missing: $project" }
            # Separate restore from build/test so a network or NuGet stall is unambiguous.
            Invoke-DotNetStage -Name "$spec.Specs.restore" -Arguments @('restore',$project,'--verbosity','normal')
            Invoke-DotNetStage -Name "$spec.Specs" -Arguments @('run','--project',$project,'--no-restore','--verbosity','normal')
        }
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

    if ($SkipCoreSpecs) {
        Write-Host 'PASS: Unity population finalisation/verification and Unity tests only (local .NET core specs skipped).' -ForegroundColor Green
    } else {
        Write-Host 'PASS: population finalisation/verification and all tests.' -ForegroundColor Green
    }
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
