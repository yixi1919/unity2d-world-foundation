# Shared publication policy. Dot-source this file; it performs no filesystem writes.
Set-StrictMode -Version Latest

function Get-PublicationCandidates([string]$Root) {
    $items=@(& git -C $Root -c core.quotepath=false ls-files --cached --others --exclude-standard)
    if($LASTEXITCODE -ne 0){throw 'Unable to enumerate Git worktree files.'}
    @($items | Sort-Object -Unique)
}

function Test-PublicationPath([string]$Relative) {
    $p=$Relative.Replace('\','/')
    if($p -match '(^|/)(\.\.?|\.git|\.claude|\.codex|\.vscode|\.idea|node_modules|Library|Temp|Logs|UserSettings|LocalOnly|LocalContent|outputs|Captures|DesignV01)(/|$)'){return $false}
    if($p -match '(^|/)\.env($|\.)|\.(pem|key|pfx|p12|jks|keystore|mobileprovision|log|user|userprefs|docx|xlsx|pdf|zip|7z|db|sqlite)(\.meta)?$'){return $false}
    if($p -match '^["/]' -or $p -match '[\r\n]' -or $p.Contains(':')){return $false}
    if($p -match '^(README\.md|CHANGELOG\.md|LICENSE(\.md|\.txt)?|ThirdPartyNotices\.md|PUBLICATION-MANIFEST\.json|\.gitignore|\.gitattributes|\.editorconfig)$'){return $true}
    if($p -match '^Assets/.*\.(meta|cs|asmdef|asmref|asset|unity|prefab|mat|shader|compute|cginc|hlsl|shadergraph|shadersubgraph|shadervariants|png|jpg|jpeg|tga|psd|exr|hdr|gif|wav|ogg|mp3|fbx|obj|blend|ttf|otf|anim|controller|overrideController|mask|playable|spriteatlas|preset|renderTexture|lighting|cubemap|guiskin|physicMaterial|physicsMaterial2D|uxml|uss|inputactions|rsp|json|txt|md)$'){return $true}
    if($p -match '^Packages/(manifest|packages-lock)\.json$'){return $true}
    if($p -match '^ProjectSettings/[^/]+\.(asset|json|txt)$'){return $true}
    if($p -match '^Docs/[^/]+\.md$|^Docs/Images/[^/]+\.(png|jpg|svg)$'){return $true}
    if($p -match '^Tools/[^/]+\.(ps1|json)$'){return $true}
    if($p -match '^\.github/(workflows/[^/]+\.ya?ml|[^/]+\.md)$'){return $true}
    return $false
}

function Assert-PublicationRegularFile([string]$Root,[string]$Relative) {
    $rootPath=[IO.Path]::GetFullPath($Root).TrimEnd('\','/')
    $candidate=[IO.Path]::GetFullPath((Join-Path $rootPath $Relative))
    if(!$candidate.StartsWith($rootPath+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw 'Export path escapes the project.'}
    if((Get-Item -LiteralPath $candidate -Force).PSIsContainer){throw 'Expected a regular file.'}
    $cursorPath=$candidate
    while($cursorPath -ne $rootPath){
        $cursor=Get-Item -LiteralPath $cursorPath -Force
        if(($cursor.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw 'Symbolic links and junctions are not public export inputs.'}
        $cursorPath=[IO.Path]::GetDirectoryName($cursorPath)
    }
}

function Get-PublicationAudit([string]$Root) {
    $rootPath=[IO.Path]::GetFullPath($Root)
    $candidates=@(Get-PublicationCandidates $rootPath)
    $files=@($candidates | Where-Object {Test-PublicationPath $_})
    $findings=New-Object 'Collections.Generic.List[object]'
    $tracked=@(& git -C $rootPath -c core.quotepath=false ls-files)
    foreach($p in $tracked){if(!(Test-PublicationPath $p)){$findings.Add([pscustomobject]@{Path=$p;Rule='Tracked file outside publication policy'})}}
    $privateGuids=New-Object 'Collections.Generic.HashSet[string]'
    $privateRoot=Join-Path $rootPath 'Assets/LocalContent'
    if(Test-Path -LiteralPath $privateRoot){foreach($m in Get-ChildItem -LiteralPath $privateRoot -Filter '*.meta' -Recurse -File){
        $match=[regex]::Match([IO.File]::ReadAllText($m.FullName),'(?m)^guid:\s*([a-f0-9]{32})')
        if($match.Success){[void]$privateGuids.Add($match.Groups[1].Value)}
    }}
    $textExtensions=@('.cs','.json','.asset','.unity','.prefab','.mat','.shader','.md','.ps1','.asmdef','.meta','.txt','.yaml','.yml')
    $rules=@{
        'Credential-shaped value'='(?im)(api[_-]?key|access[_-]?token|client[_-]?secret|password)[ \t]*[=:][ \t]*["'']?[A-Za-z0-9_+/=-]{20,}'
        'Provider token'='\b(gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,}|AKIA[A-Z0-9]{16}|glpat-[A-Za-z0-9_-]{20,})\b'
        'Private key block'='-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----'
        'User home absolute path'='(?i)[a-z]:[\\/]+Users[\\/]+[a-z0-9][a-z0-9._-]+|/Users/[a-z0-9][a-z0-9._-]+|/home/[a-z0-9][a-z0-9._-]+'
    }
    foreach($p in $files){
        $full=Join-Path $rootPath $p
        if(!(Test-Path -LiteralPath $full -PathType Leaf)){continue}
        try{Assert-PublicationRegularFile $rootPath $p}catch{$findings.Add([pscustomobject]@{Path=$p;Rule='Unsafe file or link'});continue}
        if(([IO.Path]::GetExtension($p) -notin $textExtensions) -and $p -notmatch '^\.git'){continue}
        $text=[IO.File]::ReadAllText($full)
        foreach($rule in $rules.Keys){if($text -match $rules[$rule]){$findings.Add([pscustomobject]@{Path=$p;Rule=$rule})}}
        if($env:USERNAME -and $env:USERNAME.Length -ge 4 -and $text -match ('(?i)\b'+[regex]::Escape($env:USERNAME)+'\b')){$findings.Add([pscustomobject]@{Path=$p;Rule='Local account name'})}
        if($text.IndexOf($rootPath,[StringComparison]::OrdinalIgnoreCase) -ge 0){$findings.Add([pscustomobject]@{Path=$p;Rule='Absolute worktree path'})}
        if($p -match '^Assets/.*\.(asset|unity|prefab|mat)$'){
            foreach($match in [regex]::Matches($text,'guid:\s*([a-f0-9]{32})')){if($privateGuids.Contains($match.Groups[1].Value)){$findings.Add([pscustomobject]@{Path=$p;Rule='Reference to local-only asset'});break}}
        }
    }
    [pscustomobject]@{Files=$files;Findings=@($findings.ToArray());Passed=($findings.Count -eq 0);Excluded=@($candidates | Where-Object {!(Test-PublicationPath $_)})}
}
