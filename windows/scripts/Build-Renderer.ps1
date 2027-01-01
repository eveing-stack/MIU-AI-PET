# Windows x64, MSVC Desktop C++ and Windows SDK
param([string]$VS)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
$pf=[Environment]::GetFolderPath('ProgramFilesX86')
if(!$VS){$VS=& "$pf\Microsoft Visual Studio\Installer\vswhere.exe" -latest -prerelease -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath}
$vc=(Get-ChildItem "$VS\VC\Tools\MSVC" -Directory | Where-Object {Test-Path "$($_.FullName)\lib\x64\libcmt.lib"} | Sort-Object Name -Descending | Select-Object -First 1).FullName
if(!$vc){throw 'Install Visual Studio Desktop C++ tools or specify -VS.'}
$sdk="$pf\Windows Kits\10"
$fxc=Get-ChildItem "$sdk\bin\*\x64\fxc.exe"|Sort-Object FullName -Descending|Select-Object -First 1
$v=$fxc.Directory.Parent.Name
$src=(Resolve-Path "$PSScriptRoot/../src/Rendering").Path
$temp=New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid()))
Push-Location $temp.FullName
try{
    & $fxc.FullName /nologo /O3 /T cs_5_0 /E main /Fh miu_stage.h /Vn cabinCS "$src/Stage.hlsl"
    & $fxc.FullName /nologo /O3 /T ps_5_0 /E topography /Fh miu_relief.h /Vn reliefPS "$src/Welcome.hlsl"
    & $fxc.FullName /nologo /O3 /T ps_5_0 /E environment /Fh miu_lake.h /Vn lakePS "$src/Welcome.hlsl"
    & $fxc.FullName /nologo /O3 /T ps_5_0 /E film /Fh miu_welcome.h /Vn welcomePS "$src/Welcome.hlsl"
    & $fxc.FullName /nologo /O3 /T vs_5_0 /E VS /Fh miu_vs.h /Vn petVS "$src/Cat.hlsl"
    & $fxc.FullName /nologo /O3 /T ps_5_0 /E PS /Fh miu_ps.h /Vn petPS "$src/Cat.hlsl"
    & $fxc.FullName /nologo /O3 /T ps_5_0 /E resolve /Fh resolve.h /Vn resolvePS "$src/Resolve.hlsl"
    & $fxc.FullName /nologo /O3 /T vs_5_0 /E tailor /Fh tailor.h /Vn tailorVS "$src/Wardrobe.hlsl"
    & $fxc.FullName /nologo /O3 /T ps_5_0 /E weave /Fh weave.h /Vn weavePS "$src/Wardrobe.hlsl"
    & "$vc\bin\Hostx64\x64\cl.exe" /nologo /W4 /utf-8 /MT /O2 /EHsc /LD /I. "/I$vc\include" "/I$sdk\Include\$v\ucrt" "/I$sdk\Include\$v\um" "/I$sdk\Include\$v\shared" "/I$sdk\Include\$v\winrt" "$src\Renderer.cpp" "$src\Welcome.cpp" "$src\Optics.cpp" "$src\Wardrobe.cpp" user32.lib dxgi.lib d3d9.lib d3d11.lib dcomp.lib /link "/LIBPATH:$vc\lib\x64" "/LIBPATH:$sdk\Lib\$v\ucrt\x64" "/LIBPATH:$sdk\Lib\$v\um\x64" /OUT:MIU.Renderer.dll
    Copy-Item -LiteralPath MIU.Renderer.dll -Destination $src -Force
}finally{
    Pop-Location
    if($temp.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\')){Remove-Item -LiteralPath $temp.FullName -Recurse -Force}
}

