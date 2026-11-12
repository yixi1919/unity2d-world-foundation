param([string]$ProjectPath=(Join-Path $PSScriptRoot '..'))
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'PublicationPolicy.ps1')
$audit=Get-PublicationAudit ([IO.Path]::GetFullPath($ProjectPath))
if(!$audit.Passed){$audit.Findings | Format-Table Path,Rule -AutoSize;throw 'Publication audit failed. Matched values are intentionally not printed.'}
Write-Output ('Publication audit passed: '+$audit.Files.Count+' candidate files; no configured finding.')
