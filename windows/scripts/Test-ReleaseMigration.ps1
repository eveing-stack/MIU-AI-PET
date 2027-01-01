#Requires -Version 7
# Headless check of the real Store/Books/Vault in an already compiled assembly.
# The caller owns the empty scratch directory. No GUI, installation, or personal profile.
[CmdletBinding()]param([Parameter(Mandatory)][string]$Assembly,[Parameter(Mandatory)][string]$Scratch,[string]$FullBackup)
$ErrorActionPreference='Stop';$Scratch=[IO.Path]::GetFullPath($Scratch)
if(!(Test-Path -LiteralPath $Scratch -PathType Container) -or @(Get-ChildItem -LiteralPath $Scratch -Force).Count){throw 'Pass an empty isolated scratch directory.'}
$asm=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Assembly).Path))
if($asm.GetName().Version.ToString() -ne '0.9.2.0'){throw 'Expected 0.9.2.0'}
$st=$asm.GetType('Miu.Store',$true).GetConstructors()[0].Invoke([object[]]@([string][IO.Path]::Combine($Scratch,'isolated'),[bool]$false))
$b=$asm.GetType('Miu.Books',$true).GetConstructors()[0].Invoke([object[]]@($st));$v=$asm.GetType('Miu.Vault',$true).GetConstructors()[0].Invoke([object[]]@($st,$b))
$seed=Join-Path $Scratch 'quick.zip';$ct=[Threading.CancellationToken]::None
$null=$v.Create('快速',$seed,$ct,$null,$false,$null)
foreach($pair in @(@('3.0.0','3.0.0'),@('3.0.1','3.0.1'),@('3.2.5','3.2.5'),@('3.2.6','3.2.6'),@('3.2.7','3.2.7'),@('3.2.8','3.2.8'),@('3.3.0','3.3.0'),@('0.8.0','0.8.0'),@('0.8.1','0.8.1'),@('0.8.2','0.8.2'),@('0.9.0','0.9.0'),@('0.9.1','0.9.1'),@('0.9.2','0.9.2'),@('9.9.9','9.9.9'),@('3.0.0','3.2.5'))){
    $man,$sw=$pair;$dest=Join-Path $Scratch "$man-$sw.zip";[IO.File]::Copy($seed,$dest)
    $z=[IO.Compression.ZipFile]::Open($dest,'Update')
    try{foreach($n in 'manifest.json','backup-version.json'){
        $entry=$z.GetEntry($n);$reader=[IO.StreamReader]::new($entry.Open());try{$obj=$reader.ReadToEnd()|ConvertFrom-Json}finally{$reader.Dispose()}
        if($n -eq 'manifest.json'){if($obj.version -ne '0.9.2'){throw 'Wrong manifest version'};$obj.version=$man;if($man -notin '0.9.0','0.9.1','0.9.2'){$obj.resources='MIU-V2-HD'}}else{if($obj.software -ne '0.9.2'){throw 'Wrong format version'};$obj.software=$sw}
        $entry.Delete();$writer=[IO.StreamWriter]::new($z.CreateEntry($n).Open());try{$writer.Write(($obj|ConvertTo-Json -Depth 6))}finally{$writer.Dispose()}
    }}finally{$z.Dispose()}
    $expected=$man -eq $sw -and $man -in '3.0.0','3.0.1','3.2.5','3.2.6','3.2.7','3.2.8','3.3.0','0.8.0','0.8.1','0.8.2','0.9.0','0.9.1','0.9.2';$accepted=$true
    try{$v.Restore($dest,'快速',$false,$ct,$null)}catch{if($_.Exception.GetBaseException().Message -notlike '*备份版本不兼容*'){throw};$accepted=$false}
    if($accepted -ne $expected){throw "Unexpected migration result for $man/$sw"};"$man / $sw : accepted=$accepted"
}
if($FullBackup){
    $v.Restore((Resolve-Path -LiteralPath $FullBackup).Path,'完整',$false,$ct,$null)
    'Full backup restored into isolated Store; user databases may contain records.'
}
