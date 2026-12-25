[CmdletBinding()]
param([string]$UnityPath,[ValidateRange(5,120)][int]$TimeoutMinutes=60,[switch]$VerifyOnly)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if(Get-Process Unity -ErrorAction SilentlyContinue){throw 'Close Unity before the contour settlement refit.'}
$version=(Get-Content (Join-Path $root 'ProjectSettings/ProjectVersion.txt') | Select-String '^m_EditorVersion:\s*(\S+)' | Select-Object -First 1)
if(-not $version){throw 'Missing Unity version.'}
if(-not $UnityPath){$UnityPath=$env:UNITY_EDITOR}
if(-not $UnityPath){$UnityPath=Join-Path $env:ProgramFiles "Unity/Hub/Editor/$($version.Matches[0].Groups[1].Value)/Editor/Unity.exe"}
$UnityPath=(Resolve-Path -LiteralPath $UnityPath).Path
$logs=Join-Path $root ('Logs/ContourSettlementBatch/'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $logs -Force | Out-Null
function Run-Unity([string]$method,[string]$receipt){
    $log=Join-Path $logs (($method -replace '\.','-')+'.log')
    $arguments=@('-batchmode','-projectPath',$root,'-executeMethod',$method,'-logFile',$log,'-quit')
    $quoted=foreach($a in $arguments){if($a.Contains('"') -or $a.EndsWith('\')){throw "Unsupported argument: $a"};'"'+$a+'"'}
    $p=Start-Process -FilePath $UnityPath -ArgumentList ($quoted -join ' ') -WorkingDirectory $root -PassThru
    if(-not $p.WaitForExit($TimeoutMinutes*60000)){$p.Kill();$p.WaitForExit();throw "Unity timed out: $log"}
    $p.Refresh()
    if($p.ExitCode -ne 0 -or -not(Test-Path $log)){throw "Unity failed: $log"}
    if(Select-String -LiteralPath $log -Pattern 'error CS\d{4}:','Scripts have compiler errors','Compilation failed' -Quiet){throw "Compilation failed: $log"}
    if(-not(Select-String -LiteralPath $log -Pattern $receipt -Quiet)){throw "Missing verification receipt: $log"}
    Write-Host "Completed $method : $log"
}
Run-Unity 'CovenantWorldAssembly.VerifyContourPlanner' 'COVENANT_CONTOUR_PLANNER_VERIFIED'
if(-not $VerifyOnly){Run-Unity 'CovenantWorldAssembly.RefitSettlements' 'COVENANT_SETTLEMENT_CONTOURS_APPLIED'}
Write-Host 'Review logs for unresolved routes, stair intervals, spawn warnings and in-editor scene verification. No automatic commit or push.'
