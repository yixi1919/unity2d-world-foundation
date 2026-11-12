$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'PublicationPolicy.ps1')
$fixtureRoot=Join-Path ([IO.Path]::GetTempPath()) ('FoundationPublicationTest_'+[Guid]::NewGuid().ToString('N'))
$script:checks=0
function Check([bool]$Condition,[string]$Description){$script:checks++;if(!$Condition){throw ('Publication regression failed: '+$Description)}}
function Write-Fixture([string]$Relative,[string]$Text){$p=Join-Path $fixtureRoot $Relative;New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($p)) | Out-Null;[IO.File]::WriteAllText($p,$Text)}
try {
    New-Item -ItemType Directory -Path $fixtureRoot | Out-Null
    & git -C $fixtureRoot init --quiet
    Write-Fixture 'README.md' '# Public fixture'
    Write-Fixture '.gitignore' "Assets/LocalContent/`n.env`n"
    Check (Test-PublicationPath 'Assets/Scripts/Game.cs') 'Unity source allowed'
    foreach($path in @('.env','Assets/private.key','Assets/notes.docx','Assets/LocalContent/test.asset','LocalOnly/notes.md','outputs/log.txt','Docs/DesignV01/private.md','unreviewed.txt')){Check (!(Test-PublicationPath $path)) 'private or unreviewed input rejected'}
    Check ((Get-PublicationAudit $fixtureRoot).Passed) 'clean worktree passes'
    Write-Fixture 'README.md' ('api_key = "'+('A'*28)+'"')
    Check (!((Get-PublicationAudit $fixtureRoot).Passed)) 'credential value detected'
    Write-Fixture 'README.md' ('g'+'hp_'+('a'*36))
    Check (!((Get-PublicationAudit $fixtureRoot).Passed)) 'provider token detected'
    Write-Fixture 'README.md' ('C:/Us'+'ers/'+'local-account/project')
    Check (!((Get-PublicationAudit $fixtureRoot).Passed)) 'home path detected'
    Write-Fixture 'README.md' 'password: '
    Check ((Get-PublicationAudit $fixtureRoot).Passed) 'empty password is not a secret'
    Write-Fixture '.env' 'LOCAL_FIXTURE=1'
    & git -C $fixtureRoot add -f .env
    Check (!((Get-PublicationAudit $fixtureRoot).Passed)) 'tracked secret filename rejected'
    & git -C $fixtureRoot rm --cached --quiet .env
    $guid=[Guid]::NewGuid().ToString('N')
    Write-Fixture 'Assets/LocalContent/private.asset.meta' ('guid: '+$guid)
    Write-Fixture 'Assets/Data.asset' ('Reference: {fileID: 11400000, guid: '+$guid+', type: 2}')
    Check (!((Get-PublicationAudit $fixtureRoot).Passed)) 'public reference to private asset rejected'
    Write-Fixture 'Assets/Data.asset' 'Value: 1'
    Check ((Get-PublicationAudit $fixtureRoot).Passed) 'local ignored asset can remain without public references'
    $traversalRejected=$false;try{Assert-PublicationRegularFile $fixtureRoot '../README.md'}catch{$traversalRejected=$true}
    Check $traversalRejected 'parent traversal rejected'
    Write-Output ('Publication regression passed: '+$script:checks+' checks.')
}
finally {
    $resolvedFixture=[IO.Path]::GetFullPath($fixtureRoot)
    $tempRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\','/')+[IO.Path]::DirectorySeparatorChar
    if(!$resolvedFixture.StartsWith($tempRoot,[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetFileName($resolvedFixture) -notlike 'FoundationPublicationTest_*'){throw 'Refusing to delete outside this test fixture.'}
    if(Test-Path -LiteralPath $resolvedFixture){Remove-Item -LiteralPath $resolvedFixture -Recurse -Force}
}
