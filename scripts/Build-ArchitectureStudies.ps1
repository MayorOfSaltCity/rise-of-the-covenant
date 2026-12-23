[CmdletBinding()]
param([string]$UnityPath, [switch]$SurveyOnly, [switch]$Atlas, [ValidateRange(5,120)][int]$TimeoutMinutes=45)
$ErrorActionPreference='Stop'
if ($SurveyOnly -and $Atlas) { throw 'Choose one mode: survey, atlas, or measured studies.' }
$Root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (Get-Process Unity -ErrorAction SilentlyContinue) { throw 'Close Unity before batch review.' }
$editor=(Get-Content (Join-Path $Root 'ProjectSettings/ProjectVersion.txt') |
  Where-Object { $_ -match '^m_EditorVersion:\s*(\S+)' } | Select-Object -First 1)
if ($editor -notmatch '^m_EditorVersion:\s*(\S+)') { throw 'Project Unity version missing.' }
if (-not $UnityPath) { $UnityPath=$env:UNITY_EDITOR }
if (-not $UnityPath) { $UnityPath=Join-Path $env:ProgramFiles "Unity/Hub/Editor/$($Matches[1])/Editor/Unity.exe" }
$UnityPath=(Resolve-Path -LiteralPath $UnityPath).Path
$Logs=Join-Path $Root 'Logs/Architecture'
New-Item -ItemType Directory -Force -Path $Logs | Out-Null
$log=Join-Path $Logs ('architecture-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '.log')
$method='CovenantModularArchitect.BuildStudio';$receipt='COVENANT_ARCHITECTURE_STUDIO_CREATED'
if ($SurveyOnly) { $method='CovenantModularArchitect.Survey';$receipt='COVENANT_KIT_SURVEY' }
if ($Atlas) { $method='CovenantModularArchitect.BuildAtlas';$receipt='COVENANT_ARCHITECTURE_ATLAS_CREATED' }
$argsList=@('-batchmode','-projectPath',$Root,'-executeMethod',$method,'-logFile',$log,'-quit')
$quoted=foreach($arg in $argsList) { if ($arg.Contains('"') -or $arg.EndsWith('\')) { throw 'Unsupported Unity path.' }; '"' + $arg + '"' }
$p=Start-Process -FilePath $UnityPath -ArgumentList ($quoted -join ' ') -WorkingDirectory $Root -PassThru
if(-not $p.WaitForExit($TimeoutMinutes*60000)) { $p.Kill();$p.WaitForExit();throw "Unity timed out. See $log" }
$p.Refresh()
if($p.ExitCode -ne 0 -or -not (Test-Path $log)) {throw "Unity failed: $log"}
if(Select-String -LiteralPath $log -Pattern 'error CS\d{4}:','Shader error','Scripts have compiler errors','Compilation failed' -Quiet) {
  throw "Compilation/shader error: $log"
}
if(-not (Select-String -LiteralPath $log -Pattern $receipt -Quiet)) {throw "Operation did not complete: $log"}
Write-Host "PASS: $method. This is a study, not a production approval. Reports: $Logs" -ForegroundColor Green
