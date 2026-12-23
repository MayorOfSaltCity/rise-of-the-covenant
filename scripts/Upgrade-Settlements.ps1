<# Apply only the additive decoration pass to the existing, authored GameWorld scene.
   Close Unity first. No changes are committed or pushed; review the scene and generated materials. #>
[CmdletBinding()]
param(
  [string]$UnityPath,
  [switch]$VerifyOnly,
  [ValidateRange(5,120)][int]$TimeoutMinutes = 45
)
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$version = (Get-Content (Join-Path $Root 'ProjectSettings/ProjectVersion.txt') |
  Where-Object { $_ -match '^m_EditorVersion:\s*(\S+)' } | Select-Object -First 1)
if ($version -notmatch '^m_EditorVersion:\s*(\S+)') { throw 'Unity editor version missing.' }
if (-not $UnityPath) { $UnityPath = $env:UNITY_EDITOR }
if (-not $UnityPath) { $UnityPath = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$($Matches[1])/Editor/Unity.exe" }
$UnityPath = (Resolve-Path -LiteralPath $UnityPath).Path
if (Get-Process Unity -ErrorAction SilentlyContinue) { throw 'Close Unity before upgrading the authored scene.' }
$Scene = Join-Path $Root 'Assets/Scenes/GameWorld.unity'
if (-not (Test-Path $Scene)) { throw 'GameWorld does not exist. Do not run the destructive world assembler.' }
$Logs = Join-Path $Root ('Logs/SettlementUpgrade/' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Force -Path $Logs | Out-Null
if (-not $VerifyOnly) { Copy-Item -LiteralPath $Scene -Destination (Join-Path $Logs 'GameWorld.before.unity') }
function Invoke-Unity([string]$Name, [string[]]$Extra) {
  $log = Join-Path $Logs "$Name.log"
  $argsList = @('-batchmode','-projectPath',$Root,'-logFile',$log) + $Extra
  $quoted = foreach ($arg in $argsList) {
    if ($arg.Contains('"') -or $arg.EndsWith('\')) { throw "Unsupported Unity argument: $arg" }
    '"' + $arg + '"'
  }
  $p = Start-Process -FilePath $UnityPath -ArgumentList ($quoted -join ' ') -WorkingDirectory $Root -PassThru
  if (-not $p.WaitForExit($TimeoutMinutes * 60000)) { $p.Kill(); $p.WaitForExit(); throw "Unity timed out: $log" }
  $p.Refresh()
  if ($p.ExitCode -ne 0 -or -not (Test-Path $log)) { throw "Unity failed: $log (exit $($p.ExitCode))" }
  if (Select-String -LiteralPath $log -Pattern 'error CS\d{4}:','Shader error','Scripts have compiler errors','Compilation failed' -Quiet) {
    throw "Compilation errors: $log"
  }
  return $log
}
function Assert-Tests([string]$File, [string[]]$Required = @()) {
  if (-not (Test-Path $File)) { throw "Missing NUnit XML: $File" }
  [xml]$xml = Get-Content -LiteralPath $File -Raw
  $run = $xml.SelectSingleNode('/test-run')
  if ($null -eq $run -or $run.GetAttribute('result') -cne 'Passed' -or $run.GetAttribute('failed') -ne '0') {
    throw "Failing/incomplete tests: $File"
  }
  $cases = @($run.SelectNodes('.//test-case'))
  if ($cases.Count -eq 0) { throw "No tests found: $File" }
  foreach ($name in $Required) {
    if (@($cases | Where-Object { $_.GetAttribute('fullname') -eq $name -and $_.GetAttribute('result') -eq 'Passed' }).Count -ne 1) {
      throw "Required test did not pass: $name"
    }
  }
}
try {
  $method = if ($VerifyOnly) { 'CovenantSettlementDressing.Verify' } else { 'CovenantSettlementDressing.Apply' }
  $receipt = Invoke-Unity 'settlement' @('-executeMethod',$method,'-quit')
  if (-not (Select-String -LiteralPath $receipt -Pattern 'COVENANT_SETTLEMENT_DRESSING_VERIFIED' -Quiet)) {
    throw "Scene verification receipt missing: $receipt"
  }
  $edit = Join-Path $Logs 'editmode.xml'
  Invoke-Unity 'editmode' @('-runTests','-testPlatform','editmode','-assemblyNames','Covenant.Weathering.Tests','-testResults',$edit) | Out-Null
  Assert-Tests $edit @('WorldWearTests.ForgeAtmosphereScalesWithoutBypassingLowTier')
  $play = Join-Path $Logs 'playmode.xml'
  Invoke-Unity 'playmode' @('-runTests','-testPlatform','playmode','-assemblyNames','Covenant.Weathering.PlayModeTests','-testResults',$play) | Out-Null
  Assert-Tests $play @('WorldWeatheringSmokeTests.AssembledWorldInstallsWeatheringAndKeepsLowTierCleanOfAirborneDust','WorldWeatheringSmokeTests.HearthspirePopulationWalksOnNavigableGroundAndLightingHasContrast')
  Write-Host "PASS: settlement and weathering verification. Open GameWorld and visually review before committing." -ForegroundColor Green
  Write-Host "Logs and backup: $Logs"
} catch {
  Write-Host "Upgrade stopped. Review logs and backup (if created): $Logs" -ForegroundColor Red
  throw
}
