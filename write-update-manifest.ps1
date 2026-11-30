#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference='Stop'
$releaseFolder=[IO.Path]::GetFullPath($Folder)
$version=[version](Get-Item -LiteralPath (Join-Path $releaseFolder 'TimersApp.exe')).VersionInfo.FileVersion
$files=[ordered]@{}
Get-ChildItem -LiteralPath $releaseFolder -File -Recurse | Sort-Object FullName | ForEach-Object {
    if($_.Name -eq 'update-files.json'){return}
    $relative=[IO.Path]::GetRelativePath($releaseFolder,$_.FullName).Replace([char]92,[char]47)
    $files[$relative]=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
}
@{Version=$version.ToString(3);Files=$files} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $releaseFolder 'update-files.json') -Encoding utf8
