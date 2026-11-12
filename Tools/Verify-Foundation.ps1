param(
    [Parameter(Mandatory=$true)][string]$UnityPath,
    [Parameter(Mandatory=$true)][string]$ProjectPath,
    [string]$LogPath
)
$ErrorActionPreference='Stop'
$verifiedProject=[IO.Path]::GetFullPath($ProjectPath)
if(!(Test-Path -LiteralPath (Join-Path $verifiedProject 'Assets'))){throw 'Not a Unity project.'}
if(!$LogPath){$LogPath=Join-Path $verifiedProject 'foundation-build.log'}
$startInfo=New-Object Diagnostics.ProcessStartInfo
$startInfo.FileName=[IO.Path]::GetFullPath($UnityPath)
$startInfo.Arguments='-batchmode -nographics -projectPath "'+$verifiedProject+'" -executeMethod RandomMap.Editor.FoundationReleaseTools.BatchVerifyAndBuild -logFile "'+[IO.Path]::GetFullPath($LogPath)+'"'
$startInfo.UseShellExecute=$false
$startInfo.CreateNoWindow=$true
# Some terminal hosts omit this Windows variable; UPM requires it for config discovery.
if(!$startInfo.EnvironmentVariables['ALLUSERSPROFILE']){$startInfo.EnvironmentVariables['ALLUSERSPROFILE']=$env:ProgramData}
$verificationProcess=[Diagnostics.Process]::Start($startInfo)
$verificationProcess.WaitForExit()
if($verificationProcess.ExitCode -ne 0){throw "Unity verification failed ($($verificationProcess.ExitCode)). See $LogPath"}
Write-Output "Verification and build passed. Log: $LogPath"
