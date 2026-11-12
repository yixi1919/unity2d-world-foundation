param(
    [Parameter(Mandatory=$true)][string]$SourcePath,
    [Parameter(Mandatory=$true)][string]$ArchivePath
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'PublicationPolicy.ps1')
$snapshotRoot=[IO.Path]::GetFullPath($SourcePath)
$archiveFile=[IO.Path]::GetFullPath($ArchivePath)
if(Test-Path -LiteralPath $archiveFile){throw 'Archive already exists. Choose a new filename.'}
$audit=Get-PublicationAudit $snapshotRoot
if(!$audit.Passed){throw 'Snapshot publication audit failed.'}
$manifestFile=Join-Path $snapshotRoot 'PUBLICATION-MANIFEST.json'
$manifest=@(Get-Content -LiteralPath $manifestFile -Raw | ConvertFrom-Json)
$paths=New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($record in $manifest){
    if(!(Test-PublicationPath $record.Path) -or $record.Path -eq 'PUBLICATION-MANIFEST.json' -or !$paths.Add($record.Path)){throw 'Invalid or duplicate manifest path.'}
    Assert-PublicationRegularFile $snapshotRoot $record.Path
    if((Get-FileHash -LiteralPath (Join-Path $snapshotRoot $record.Path) -Algorithm SHA256).Hash -ne $record.SHA256){throw ('Snapshot hash mismatch: '+$record.Path)}
}
$expected=@($audit.Files | Where-Object {$_ -ne 'PUBLICATION-MANIFEST.json'})
if($paths.Count -ne $expected.Count){throw 'Snapshot manifest does not cover the current public file set.'}
foreach($path in $expected){if(!$paths.Contains($path.Replace('\','/'))){throw 'Snapshot contains an unlisted public file.'}}
Add-Type -AssemblyName System.IO.Compression
New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($archiveFile)) | Out-Null
$stream=[IO.File]::Open($archiveFile,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
$zip=New-Object IO.Compression.ZipArchive($stream,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach($relative in @($manifest | ForEach-Object Path)+@('PUBLICATION-MANIFEST.json')){
        $entry=$zip.CreateEntry($relative.Replace('\','/'),[IO.Compression.CompressionLevel]::Optimal)
        $inputStream=[IO.File]::OpenRead((Join-Path $snapshotRoot $relative));$outputStream=$entry.Open()
        try{$inputStream.CopyTo($outputStream)}finally{$inputStream.Dispose();$outputStream.Dispose()}
    }
} finally {$zip.Dispose();$stream.Dispose()}
Write-Output ('Created public archive with '+($manifest.Count+1)+' verified entries. Git history, caches and logs were not packed.')
