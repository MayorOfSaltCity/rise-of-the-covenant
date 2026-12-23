<# Read-only check; works even if Unity is stuck importing. Run with Unity closed for a stable snapshot. #>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Assets = Join-Path $Root 'Assets'
$Generated = Join-Path $Assets 'World/Generated'
$Buildings = Join-Path $Generated 'Buildings'
if (-not (Test-Path -LiteralPath $Buildings -PathType Container)) {
    throw "Missing committed prefab library: $Buildings"
}
$byGuid = @{}
$problems = New-Object 'System.Collections.Generic.List[string]'
$duplicates = New-Object 'System.Collections.Generic.List[string]'
foreach ($meta in Get-ChildItem -LiteralPath $Assets -Recurse -File -Filter '*.meta') {
    $content = [IO.File]::ReadAllText($meta.FullName)
    $match = [regex]::Match($content, '(?m)^guid:\s*([0-9a-fA-F]{32})\s*$')
    if (-not $match.Success) { $problems.Add("Invalid .meta GUID: $($meta.FullName)"); continue }
    $guid = $match.Groups[1].Value
    $assetPath = $meta.FullName.Substring(0, $meta.FullName.Length - 5)
    if ($byGuid.ContainsKey($guid)) {
        $duplicates.Add("Duplicate GUID $guid : $($byGuid[$guid]) AND $assetPath")
        continue
    }
    $byGuid[$guid] = $assetPath
}
function Test-References([string]$Path, [string]$Content) {
    foreach ($m in [regex]::Matches($Content, 'guid:\s*([0-9a-fA-F]{32})')) {
        $guid = $m.Groups[1].Value
        # Unity built-in references are not project asset GUIDs.
        if ($guid -match '^0{16}') { continue }
        if (-not $byGuid.ContainsKey($guid) -or -not (Test-Path -LiteralPath $byGuid[$guid])) {
            $problems.Add("Unresolved GUID $guid in $Path")
        }
    }
}
$prefabs = @(Get-ChildItem -LiteralPath $Buildings -Recurse -File -Filter '*.prefab')
if ($prefabs.Count -eq 0) { throw 'No generated building prefabs found.' }
foreach ($prefab in $prefabs) {
    $content = [IO.File]::ReadAllText($prefab.FullName)
    if (-not (Test-Path -LiteralPath ($prefab.FullName + '.meta'))) { $problems.Add("Missing prefab metadata: $($prefab.FullName)") }
    if ($content -match '(?m)^--- !u!(114|1001) &') { $problems.Add("Unexpected script or nested prefab: $($prefab.FullName)") }
    $mesh = [IO.Path]::ChangeExtension($prefab.FullName, '.asset')
    $meshRefs = @([regex]::Matches($content, 'm_Mesh:\s*\{fileID:\s*4300000, guid:\s*([0-9a-fA-F]{32})'))
    if ($meshRefs.Count -ne 2) { $problems.Add("Expected two mesh references: $($prefab.FullName)") }
    foreach ($ref in $meshRefs) {
        if ($byGuid[$ref.Groups[1].Value] -ne $mesh) { $problems.Add("Wrong mesh reference: $($prefab.FullName)") }
    }
    Test-References $prefab.FullName $content
}
foreach ($mat in Get-ChildItem -LiteralPath (Join-Path $Generated 'Materials') -Recurse -File -Filter '*.mat') {
    Test-References $mat.FullName ([IO.File]::ReadAllText($mat.FullName))
}
Write-Host "Checked $($prefabs.Count) generated building prefabs and $($byGuid.Count) unique local asset GUIDs."
foreach ($duplicate in $duplicates) { Write-Warning $duplicate }
foreach ($problem in $problems) { Write-Warning $problem }
if ($duplicates.Count -gt 0 -or $problems.Count -gt 0) {
    throw "Verification failed: $($duplicates.Count) duplicate GUIDs, $($problems.Count) reference/metadata problems. No assets changed."
}
Write-Host 'PASS: prefab references and local GUIDs. No assets changed.' -ForegroundColor Green
