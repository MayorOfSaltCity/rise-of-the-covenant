$unity = "C:\Program Files\Unity\Hub\Editor\6000.0.85f2\Editor\Unity.exe"

$p = Start-Process -FilePath $unity -ArgumentList @(
    "-batchmode",
    "-nographics",
    "-quit",
    "-projectPath", "`"$($PWD.Path)`"",
    "-logFile", "`"$($PWD.Path)\build.log`""
) -Wait -PassThru

Write-Host "Exit code: $($p.ExitCode)"

Select-String -Path build.log -Pattern "error CS|error |Exception"