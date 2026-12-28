#Requires -Version 5.1
[CmdletBinding()]param([string]$CodexHome=$env:CODEX_HOME,[string]$Package,[switch]$ConfirmReplace)
$ErrorActionPreference='Stop'
if(!$Package){$Package=Join-Path $PSScriptRoot 'MIU-AI-PET-Native.zip'}
if([string]::IsNullOrWhiteSpace($CodexHome)){$CodexHome=Join-Path ([Environment]::GetFolderPath('UserProfile')) '.codex'}
$CodexHome=[IO.Path]::GetFullPath($CodexHome)
$root=Join-Path $CodexHome 'pets'
$target=Join-Path $root 'miu-ai-pet'
$backupRoot=Join-Path $CodexHome 'pet-backups'

function Assert-PetLocation([string]$Path){
    if((Test-Path -LiteralPath $Path) -and ((Get-Item -Force -LiteralPath $Path).Attributes -band [IO.FileAttributes]::ReparsePoint)){throw '拒绝重解析点'}
}
# The setup host may not have the PowerShell utility module on its search path.
function Get-PetDigest([string]$Path){
    $algo=[Security.Cryptography.SHA256]::Create()
    try{
        $stream=[IO.File]::OpenRead($Path)
        try{return [BitConverter]::ToString($algo.ComputeHash($stream)).Replace('-','')}
        finally{$stream.Dispose()}
    }finally{$algo.Dispose()}
}
foreach($d in @($CodexHome,$root,$target)){Assert-PetLocation $d}
[void][IO.Directory]::CreateDirectory($root)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tmp=Join-Path $root ('.miu-stage-'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($tmp)
$hash=@{'pet.json'='1BCBA584FFB6E33C0D9D3CD60A4E38C0F192594047C09C408768AB4023AFFE9B';'spritesheet.webp'='46B417DE324891C9104DFABC07B67F53F5444472DEBC51C7B55094757C7AC257'}
$old=$null
try{
    $z=[IO.Compression.ZipFile]::OpenRead($Package)
    try{
        foreach($n in $hash.Keys){
            $e=$z.GetEntry('miu-ai-pet/'+$n)
            if(!$e -or $e.Length -gt 8MB){throw '无效资源'}
            $f=Join-Path $tmp $n
            [IO.Compression.ZipFileExtensions]::ExtractToFile($e,$f)
            if((Get-PetDigest $f) -ne $hash[$n]){throw '原生资源与已验收的图集不匹配'}
        }
    }finally{$z.Dispose()}
    if(Test-Path -LiteralPath $target){
        $same=$true
        foreach($n in $hash.Keys){
            $d=Join-Path $target $n
            Assert-PetLocation $d
            if(![IO.File]::Exists($d) -or (Get-PetDigest $d) -ne $hash[$n]){$same=$false}
        }
        if($same){Write-Output '当前宠物已为同一版本。';return}
        if(!$ConfirmReplace -and (Read-Host '备份并替换同名宠物？输入 YES') -ne 'YES'){throw '已取消'}
        Assert-PetLocation $backupRoot
        [void][IO.Directory]::CreateDirectory($backupRoot)
        $old=Join-Path $backupRoot ('miu-ai-pet-'+[guid]::NewGuid().ToString('N'))
        if((Get-Item -LiteralPath $target).FullName -ne $target -or [IO.Path]::GetDirectoryName($old) -ne $backupRoot){throw '路径不一致'}
        [IO.Directory]::Move($target,$old)
    }
    try{[IO.Directory]::Move($tmp,$target)}catch{if($old){[IO.Directory]::Move($old,$target)};throw}
    Write-Output "原生宠物已安装：$target。请在 Codex 的宠物选择器选择 MIU AI PET。"
}finally{
    foreach($n in $hash.Keys){$f=Join-Path $tmp $n;if(Test-Path -LiteralPath $f){Remove-Item -LiteralPath $f -Force}}
    if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp}
}
