#Requires -Version 5.1
<#
.SYNOPSIS
  Verify and optionally publish the lived-in world on its existing feature branch.
.EXAMPLE
  .\scripts\Verify-LivedInWorld.ps1
.EXAMPLE
  .\scripts\Verify-LivedInWorld.ps1 -UnityPath 'C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe' -VerifyOnly
#>
[CmdletBinding()]
param(
    [string] $UnityPath,
    [ValidateRange(1, 120)] [int] $UnityTimeoutMinutes = 35,
    [switch] $VerifyOnly
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$Branch = 'feature/lived-in-world'
$Remote = 'origin'
$Root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$LogRoot = Join-Path $Root ('Logs/LivedInVerification/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$RunHead = $null
$Generated = @(
    'Assets/World/Generated/Layers/paving.terrainlayer',
    'Assets/World/Generated/Textures/ground_paving.png',
    'Assets/World/Generated/Textures/ground_paving.png.meta',
    'Assets/World/Generated/Textures/ground_paving_n.png',
    'Assets/World/Generated/Textures/ground_paving_n.png.meta'
)
$MaterialNames = @('ashlar', 'basalt', 'sandstone', 'marble', 'brick', 'ruinstone', 'cobble', 'plaster',
    'whitewash', 'ochre', 'timber', 'darktimber', 'charred', 'slate', 'blueslate', 'terracotta', 'greentile', 'thatch')
$Generated += @($MaterialNames | ForEach-Object { "Assets/World/Generated/Materials/$_.mat" })
$NewMaps = @($MaterialNames | ForEach-Object {
    "Assets/World/Generated/Textures/${_}_pbr.png"
    "Assets/World/Generated/Textures/${_}_pbr.png.meta"
})
$Generated += $NewMaps
$Generated += @($MaterialNames | ForEach-Object {
    "Assets/World/Generated/Textures/$_.png"
    "Assets/World/Generated/Textures/$_.png.meta"
    "Assets/World/Generated/Textures/${_}_n.png"
    "Assets/World/Generated/Textures/${_}_n.png.meta"
})

function Invoke-Git {
    param([Parameter(Mandatory)][string[]] $Arguments)
    $output = @(& git -C $Root @Arguments)
    if ($LASTEXITCODE -ne 0) {
        throw "Git failed (exit $LASTEXITCODE): git $($Arguments -join ' ')"
    }
    return $output
}

function Current-Branch {
    $value = @(Invoke-Git -Arguments @('branch', '--show-current'))
    if ($value.Count -ne 1 -or $value[0] -cne $Branch) {
        throw "Switch to $Branch before running verification. No automatic checkout or reset is performed."
    }
}

function Allowed-PendingChanges {
    # Accept only unstaged modifications to exact generated assets or new packed maps.
    $status = @(Invoke-Git -Arguments @('-c', 'core.quotePath=false', 'status', '--porcelain=v1', '--untracked-files=all'))
    $paths = @()
    $unexpected = @()
    foreach ($line in $status) {
        if ($line -cmatch '^ M (.+)$' -and $Generated -ccontains $Matches[1]) {
            $paths += $Matches[1]
        }
        elseif ($line -cmatch '^\?\? (.+)$' -and $NewMaps -ccontains $Matches[1]) {
            $paths += $Matches[1]
        }
        else {
            $unexpected += $line
        }
    }
    if ($unexpected.Count -gt 0) { throw ('Unexpected working tree changes: ' + ($unexpected -join '; ')) }
    return @($paths | Sort-Object)
}

function Assert-EditorClosed {
    if (Test-Path -LiteralPath (Join-Path $Root 'Temp/UnityLockfile')) {
        throw 'Unity appears to have this checkout open. Close the editor before running batch verification. Do not delete its lock file while Unity is running.'
    }
}

function Assert-RemoteAncestor {
    Invoke-Git -Arguments @('fetch', '--no-tags', $Remote, $Branch) | Out-Host
    $remoteTip = @(Invoke-Git -Arguments @('rev-parse', 'FETCH_HEAD'))[0]
    & git -C $Root merge-base --is-ancestor $remoteTip HEAD
    if ($LASTEXITCODE -ne 0) {
        throw "The remote branch has commits missing locally, or histories diverged. Integrate remote changes and rerun; this script never rebases or force-pushes."
    }
}

# Start-Process is used instead of invoking Unity.exe directly; it is a GUI
# executable on Windows and must be waited on explicitly. Quote every argument.
function Start-UnityProcess {
    param([Parameter(Mandatory)][string[]] $Arguments)
    $quoted = foreach ($argument in $Arguments) {
        if ($argument.Contains('"') -or $argument.EndsWith('\')) {
            throw "Unsupported command-line argument quoting: $argument"
        }
        '"' + $argument + '"'
    }
    return Start-Process -FilePath $UnityPath -ArgumentList ($quoted -join ' ') -WorkingDirectory $Root -PassThru
}

function Invoke-UnityBatch {
    param([Parameter(Mandatory)][string] $Name, [Parameter(Mandatory)][string[]] $Arguments)
    $log = Join-Path $LogRoot "$Name.log"
    Assert-EditorClosed
    Write-Host "Unity: $Name (log: $log)" -ForegroundColor Cyan
    $process = Start-UnityProcess -Arguments (@('-batchmode', '-projectPath', $Root, '-logFile', $log) + $Arguments)
    if (-not $process.WaitForExit($UnityTimeoutMinutes * 60 * 1000)) {
        try { $process.Kill(); $process.WaitForExit() } catch { Write-Warning "Could not stop timed-out Unity process: $_" }
        throw "Unity $Name timed out. Inspect $log. Nothing will be pushed."
    }
    $process.Refresh()
    if ($process.ExitCode -ne 0) {
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 35 | Out-Host }
        throw "Unity $Name failed (exit $($process.ExitCode)). Inspect $log."
    }
    if (-not (Test-Path -LiteralPath $log)) { throw "Unity did not produce the expected log: $log" }
    # Shader errors may be reported independently from the process exit status.
    $errors = @(Select-String -LiteralPath $log -Pattern 'error CS\d{4}:', 'Shader error', 'Scripts have compiler errors', 'Compilation failed' -CaseSensitive:$false)
    if ($errors.Count -gt 0) {
        $errors | Select-Object -First 15 | Out-Host
        throw "Compilation/shader errors in $log."
    }
}

function Assert-NUnitResults {
    param([Parameter(Mandatory)][string] $Path, [Parameter(Mandatory)][string[]] $Expected)
    if (-not (Test-Path -LiteralPath $Path)) { throw "Unity test result XML missing: $Path" }
    [xml] $result = Get-Content -LiteralPath $Path -Raw
    $run = $result.SelectSingleNode('/test-run')
    if ($null -eq $run) { throw "Invalid NUnit test result: $Path" }
    $cases = @($run.SelectNodes('.//test-case'))
    if ($cases.Count -eq 0 -or $run.GetAttribute('result') -cne 'Passed' -or
        $run.GetAttribute('failed') -ne '0') {
        throw "NUnit run failed, incomplete, or contained no tests: $Path"
    }
    foreach ($test in $Expected) {
        $match = @($cases | Where-Object { $_.GetAttribute('fullname') -ceq $test -and $_.GetAttribute('result') -ceq 'Passed' })
        if ($match.Count -ne 1) { throw "Required test did not pass exactly once: $test ($Path)" }
    }
    Write-Host "PASS: $($cases.Count) discovered test cases; every required test passed." -ForegroundColor Green
}

try {
    Get-Command git -ErrorAction Stop | Out-Null
    $DotNetPath = (Get-Command dotnet -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source

    # Validate project and checkout before Unity or Git writes anything.
    $gitRoot = @(Invoke-Git -Arguments @('rev-parse', '--show-toplevel'))[0]
    if ((Resolve-Path -LiteralPath $gitRoot).Path -ne $Root) { throw "Script must be in the Unity repository scripts directory." }
    Current-Branch
    $fetchUrl = @(Invoke-Git -Arguments @('remote', 'get-url', $Remote))[0]
    $pushUrl = @(Invoke-Git -Arguments @('remote', 'get-url', '--push', $Remote))[0]
    foreach ($url in @($fetchUrl, $pushUrl)) {
        if ($url -notmatch '(?:/|:)MayorOfSaltCity/rise-of-the-covenant(?:\.git)?/?$') {
            throw "Origin is not the expected Rise of the Covenant repository: $url"
        }
    }
    Assert-RemoteAncestor
    $RunHead = @(Invoke-Git -Arguments @('rev-parse', 'HEAD'))[0]
    $initialChanges = @(Allowed-PendingChanges)
    if ($initialChanges.Count) {
        Write-Host "Including $($initialChanges.Count) already modified, allowlisted generated assets in verification." -ForegroundColor Yellow
    }
    Assert-EditorClosed

    $versionFile = Join-Path $Root 'ProjectSettings/ProjectVersion.txt'
    $versionLine = Get-Content -LiteralPath $versionFile | Where-Object { $_ -match '^m_EditorVersion:\s*' } | Select-Object -First 1
    if ($versionLine -notmatch '^m_EditorVersion:\s*(\S+)') { throw "Could not read Unity version from $versionFile." }
    $UnityVersion = $Matches[1]
    if (-not $UnityPath -and $env:UNITY_EDITOR) { $UnityPath = $env:UNITY_EDITOR }
    if (-not $UnityPath) {
        $candidates = @()
        if ($env:ProgramFiles) { $candidates += (Join-Path $env:ProgramFiles "Unity/Hub/Editor/$UnityVersion/Editor/Unity.exe") }
        if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
            $candidates += "/Applications/Unity/Hub/Editor/$UnityVersion/Unity.app/Contents/MacOS/Unity"
            if ($HOME) { $candidates += (Join-Path $HOME "Unity/Hub/Editor/$UnityVersion/Editor/Unity") }
        }
        $UnityPath = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    }
    if (-not $UnityPath -or -not (Test-Path -LiteralPath $UnityPath -PathType Leaf)) {
        throw "Unity $UnityVersion not found. Supply -UnityPath with the actual Unity editor executable."
    }
    $UnityPath = (Resolve-Path -LiteralPath $UnityPath).Path
    foreach ($directory in @('Assets/UMA', 'Assets/FantasyGarment')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Root $directory) -PathType Container)) {
            throw "Missing local package: $directory. Restore the required UMA 2.14f6 and licensed Fantasy Garment packages first."
        }
    }

    New-Item -ItemType Directory -Path $LogRoot -Force | Out-Null
    Write-Host "Verifying $Branch at $RunHead with Unity $UnityVersion" -ForegroundColor Cyan
    Write-Host "Logs: $LogRoot"

    # Match the actual GitHub Core specifications workflow.
    $specs = @('WorldMemory', 'Emotion', 'Mind', 'Reasoning', 'Integration', 'Dialogue')
    foreach ($spec in $specs) {
        $project = Join-Path $Root "tests/$spec.Specs"
        if (-not (Test-Path -LiteralPath $project -PathType Container)) { throw "Expected core spec project missing: $project" }
        Write-Host "dotnet: $spec.Specs" -ForegroundColor Cyan
        $stdout = Join-Path $LogRoot "$spec.Specs.log"
        $stderr = Join-Path $LogRoot "$spec.Specs.stderr.log"
        $dotnet = Start-Process -FilePath $DotNetPath -ArgumentList ('run --project "' + $project + '"') -WorkingDirectory $Root -RedirectStandardOutput $stdout -RedirectStandardError $stderr -Wait -PassThru
        if (Test-Path -LiteralPath $stdout) { Get-Content -LiteralPath $stdout | Out-Host }
        if (Test-Path -LiteralPath $stderr) { Get-Content -LiteralPath $stderr | Out-Host }
        if ($dotnet.ExitCode -ne 0) { throw "Core specifications failed: $spec.Specs (exit $($dotnet.ExitCode))." } else { Write-Host "Core specifications passed: $spec.Specs" -ForegroundColor Green }
    }

    $receipt = Join-Path $LogRoot 'bake-receipt.txt'
    # Do not use -nographics; shader support/rendering needs a real graphics device.
    Invoke-UnityBatch -Name 'verify-and-bake' -Arguments @('-executeMethod', 'CovenantWeatheringVerification.VerifyAndBake', '-covenantReceipt', $receipt, '-quit')
    if (-not (Test-Path -LiteralPath $receipt)) { throw 'Unity did not produce the bake verification receipt.' }
    $receiptLines = @(Get-Content -LiteralPath $receipt)
    if ($receiptLines.Count -lt 2 -or $receiptLines[0] -cne 'COVENANT_WEATHERING_VERIFIED' -or $receiptLines[1] -cne $UnityVersion) {
        throw "Bake receipt invalid or Unity version mismatch. Expected $UnityVersion."
    }
    @(Allowed-PendingChanges) | Out-Null

    $editXml = Join-Path $LogRoot 'editmode.xml'
    Invoke-UnityBatch -Name 'editmode' -Arguments @('-runTests', '-testPlatform', 'editmode', '-testResults', $editXml)
    Assert-NUnitResults -Path $editXml -Expected @(
        'WorldWearTests.HeavyAtmosphereOnlyAtHighTier',
        'WorldWearTests.PerformancePressureAndQualityCapWin',
        'WorldWearTests.RainAndWetnessSuppressAirborneDebris',
        'WorldWearTests.FixedWorldCellSeedsAndRegionalWear',
        'WorldWearTests.BuildingShaderHasOriginalMaterialChannels'
    )
    $playXml = Join-Path $LogRoot 'playmode.xml'
    Invoke-UnityBatch -Name 'playmode' -Arguments @('-runTests', '-testPlatform', 'playmode', '-assemblyNames', 'Covenant.Weathering.PlayModeTests', '-testResults', $playXml)
    Assert-NUnitResults -Path $playXml -Expected @('WorldWeatheringSmokeTests.AssembledWorldInstallsWeatheringAndKeepsLowTierCleanOfAirborneDust', 'WorldWeatheringSmokeTests.HearthspirePopulationWalksOnNavigableGroundAndLightingHasContrast')

    Current-Branch
    if (@(Invoke-Git -Arguments @('rev-parse', 'HEAD'))[0] -cne $RunHead) { throw 'HEAD changed during verification; rerun.' }
    $verifiedChanges = @(Allowed-PendingChanges)
    if ($VerifyOnly) {
        Write-Host 'AUTOMATED VERIFICATION PASSED. VerifyOnly: no commit or push; generated changes remain locally.' -ForegroundColor Green
        Write-Host "Results: $LogRoot"
        exit 0
    }

    Write-Host ''
    Write-Host 'AUTOMATED VERIFICATION PASSED. Opening GameWorld for your visual review.' -ForegroundColor Green
    Write-Host 'In Play Mode: inspect Hearthspire and a river/harbour settlement on Low and High quality.'
    Write-Host 'Verify physical material relief, foot planting, purposeful NPC travel, forge light, shaded walls and day/night contrast.'
    Write-Host 'Verify mud, moss, grime, raised foliage, grounded leaves/pebbles, and high-only dry-wind sand/dust.'
    Write-Host 'Check there are no magenta shaders or new console errors. Rain should suppress airborne dust.'
    Write-Host 'Do not save scene/source/quality-setting changes. Close Unity when finished.'
    # Fingerprint the generated files we actually verified to detect edits during the review.
    $fingerprint = @{}
    foreach ($path in $Generated) {
        $full = Join-Path $Root $path
        if (Test-Path -LiteralPath $full -PathType Leaf) { $fingerprint[$path] = (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash }
    }
    $review = Start-UnityProcess -Arguments @('-projectPath', $Root, '-executeMethod', 'CovenantWeatheringVerification.OpenForReview', '-logFile', (Join-Path $LogRoot 'visual-review.log'))
    $review.WaitForExit()
    $review.Refresh()
    if ($review.ExitCode -ne 0) { throw 'Interactive Unity exited with an error; not pushing.' }
    $reviewLog = Join-Path $LogRoot 'visual-review.log'
    if (-not (Test-Path -LiteralPath $reviewLog)) { throw 'Visual-review log missing.' }
    $reviewErrors = @(Select-String -LiteralPath $reviewLog -Pattern 'error CS\d{4}:', 'Shader error', 'NullReferenceException:', 'MissingReferenceException:' -CaseSensitive:$false)
    if ($reviewErrors.Count -gt 0) {
        $reviewErrors | Select-Object -First 15 | Out-Host
        throw "Errors encountered during visual review. See $reviewLog."
    }
    if ((Read-Host "Type PASS only if the visual review succeeded") -cne 'PASS') {
        throw 'Visual approval not supplied. Nothing committed or pushed.'
    }

    Current-Branch
    if (@(Invoke-Git -Arguments @('rev-parse', 'HEAD'))[0] -cne $RunHead) { throw 'HEAD changed during review; rerun.' }
    $changed = @(Allowed-PendingChanges)
    foreach ($path in $Generated) {
        $full = Join-Path $Root $path
        if (-not $fingerprint.ContainsKey($path) -or -not (Test-Path -LiteralPath $full -PathType Leaf) -or
            (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash -ne $fingerprint[$path]) {
            throw "Verified asset changed during visual review: $path. Rerun verification."
        }
    }
    if (($changed -join '|') -cne ($verifiedChanges -join '|')) { throw 'Working tree changed during visual review; rerun.' }
    Assert-RemoteAncestor
    if ($changed.Count) {
        Write-Host 'Verified generated asset changes:'
        Invoke-Git -Arguments (@('diff', '--stat', '--') + $changed) | Out-Host
        Invoke-Git -Arguments (@('add', '--') + $changed) | Out-Host
        Invoke-Git -Arguments @('commit', '-m', 'Bake and locally verify lived-in world physical materials') | Out-Host
    }
    else {
        Write-Host 'No generated asset changes; publishing the verified branch head.'
    }
    if (@(Invoke-Git -Arguments @('status', '--porcelain=v1', '--untracked-files=all')).Count -ne 0) {
        throw 'Working tree is not clean after commit. Inspect it; no push performed.'
    }
    Current-Branch
    Invoke-Git -Arguments @('push', $Remote, "HEAD:refs/heads/$Branch") | Out-Host
    $published = @(Invoke-Git -Arguments @('rev-parse', 'HEAD'))[0]
    Write-Host "VERIFIED AND PUSHED $published to $Remote/$Branch" -ForegroundColor Green
    Write-Host "Logs and NUnit XML: $LogRoot"
    exit 0
}
catch {
    Write-Host "VERIFICATION STOPPED: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "No force-push, reset, or cleanup is performed. Local changes/commits are retained."
    Write-Host "Review logs (if created): $LogRoot"
    exit 1
}
