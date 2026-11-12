param([Parameter(Mandatory=$true)][string]$Destination)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'PublicationPolicy.ps1')
$sourceRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..')).TrimEnd('\','/')
$exportRoot=[IO.Path]::GetFullPath($Destination).TrimEnd('\','/')
if($exportRoot.StartsWith($sourceRoot+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or $exportRoot -eq $sourceRoot){throw 'Choose a destination outside this project.'}
if(Test-Path -LiteralPath $exportRoot){throw 'Destination already exists. Choose a new directory.'}
$audit=Get-PublicationAudit $sourceRoot
if(!$audit.Passed){$audit.Findings | Format-Table Path,Rule -AutoSize;throw 'Export blocked by publication audit.'}
New-Item -ItemType Directory -Path $exportRoot | Out-Null
$manifest=New-Object 'Collections.Generic.List[object]'
foreach($relative in $audit.Files | Where-Object {$_ -ne 'PUBLICATION-MANIFEST.json'}){
    $sourcePath=Join-Path $sourceRoot $relative
    if(!(Test-Path -LiteralPath $sourcePath -PathType Leaf)){continue}
    Assert-PublicationRegularFile $sourceRoot $relative
    $targetPath=Join-Path $exportRoot $relative
    New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($targetPath)) | Out-Null
    Copy-Item -LiteralPath $sourcePath -Destination $targetPath
    $manifest.Add([pscustomobject]@{Path=$relative.Replace('\','/');SHA256=(Get-FileHash -LiteralPath $targetPath -Algorithm SHA256).Hash})
}
$json=$manifest.ToArray() | ConvertTo-Json -Depth 4
[IO.File]::WriteAllText((Join-Path $exportRoot 'PUBLICATION-MANIFEST.json'),$json,(New-Object Text.UTF8Encoding($false)))
Write-Output ('Exported '+$manifest.Count+' audited files and a SHA256 manifest. No Git history was copied.')
