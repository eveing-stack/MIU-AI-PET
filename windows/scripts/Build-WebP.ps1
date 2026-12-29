# Windows x64, MSVC Desktop C++ and Windows SDK
param([string]$VS)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
$pf=[Environment]::GetFolderPath('ProgramFilesX86')
if(!$VS){$VS=& "$pf\Microsoft Visual Studio\Installer\vswhere.exe" -latest -prerelease -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath}
$vc=(Get-ChildItem "$VS\VC\Tools\MSVC" -Directory | Where-Object {Test-Path "$($_.FullName)\lib\x64\libcmt.lib"} | Sort-Object Name -Descending | Select-Object -First 1).FullName
if(!$vc){throw 'Install Visual Studio Desktop C++ tools or specify -VS.'}
$sdk="$pf\Windows Kits\10"
$v=(Get-ChildItem "$sdk\Lib" -Directory | Where-Object {Test-Path "$($_.FullName)\um\x64\kernel32.lib"} | Sort-Object Name -Descending | Select-Object -First 1).Name
$tar="$PSScriptRoot\libwebp-1.6.0.tar.gz"
# github.com/webmproject/libwebp v1.6.0, SHA512 from vcpkg port 1.6.0#2
if((Get-FileHash -Algorithm SHA512 $tar).Hash -ne '298e0ad4c09392213baf5abb69d330c6203b618800073fe2df91d01d35034197c5d3e29a74573b06971473c52c74514f0e6e0f6c8162f923e2dd15cb1a692aef'){throw 'Invalid libwebp source'}
$target=(Resolve-Path "$PSScriptRoot\..\assets\webp").Path
$temp=New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid()))
Push-Location $temp.FullName
try{
    tar.exe -xf $tar
    if($LASTEXITCODE){throw 'libwebp extraction failed'}
    Set-Location libwebp-1.6.0
    $files=Get-ChildItem sharpyuv,src\enc,src\dec,src\dsp,src\utils -Filter *.c |
        ForEach-Object {([IO.Path]::GetFileName($_.DirectoryName) -replace '^(enc|dec|dsp|utils)$','src\$1')+'\'+$_.Name}
    & "$vc\bin\Hostx64\x64\cl.exe" /nologo /W2 /MT /O2 /MP4 /DNDEBUG /LD /I. /Isrc "/I$vc\include" "/I$sdk\Include\$v\ucrt" "/I$sdk\Include\$v\um" "/I$sdk\Include\$v\shared" $files "$PSScriptRoot\Encode-WebP.c" /link /Brepro "/LIBPATH:$vc\lib\x64" "/LIBPATH:$sdk\Lib\$v\ucrt\x64" "/LIBPATH:$sdk\Lib\$v\um\x64" /EXPORT:WebPFree /OUT:MIU.WebP.dll
    if($LASTEXITCODE){throw 'libwebp compilation failed'}
    Copy-Item -LiteralPath MIU.WebP.dll -Destination $target -Force
}finally{
    Pop-Location
    if($temp.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\')){Remove-Item -LiteralPath $temp.FullName -Recurse -Force}
}
