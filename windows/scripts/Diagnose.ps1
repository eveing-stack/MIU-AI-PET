#Requires -Version 7
. (Join-Path $PSScriptRoot 'Common.ps1');$f=Join-Path ([IO.Path]::GetTempPath()) ('miu-diagnose-'+[guid]::NewGuid()+'.json');try{Run-Pet @('--diagnose','--out',$f);Get-Content $f -Raw}finally{if(Test-Path $f){Remove-Item -LiteralPath $f}}
