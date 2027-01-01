#Requires -Version 7.6
# Check the published binary without starting the desktop window or loading a profile.
param([Parameter(Mandatory)][string]$App)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$path=(Resolve-Path -LiteralPath (Join-Path $App 'MIU-AI-PET.dll')).Path
$asm=[Reflection.Assembly]::LoadFrom($path)
$type=$asm.GetType('Miu.RealtimePet',$true)
$all=[Reflection.BindingFlags]'Public,NonPublic,Instance'
$motion=$type.GetMethod('Motion',$all)
$pose=$type.GetField('pose',$all)
$frame=$type.GetField('current',$all)
foreach($hz in 60,144){
    foreach($sign in 1,-1){
        $pet=[Activator]::CreateInstance($type,$all,$null,@($false,$null),$null)
        try{
            $dt=1.0/$hz
            $x=0.0
            $y=0.0
            $p=$pose.GetValue($pet)
            for($i=0;$i -lt $hz;$i++){
                $x+=$sign*970.0*$dt
                $y-=580.0*$dt
                $null=$motion.Invoke($pet,@('Relaxed',10.0,$dt,1.0,0.0,0.0,0.0,$true,$x,$true,$y))
            }
            $start=$frame.GetValue($pet)
            $r=[ordered]@{hz=$hz;direction=$sign;roll=[double]$p[4];curl=[double]$p[16];left=$start.TipL.X;right=$start.TipR.X}
            for($i=0;$i -lt 2*$hz;$i++){
                $null=$motion.Invoke($pet,@('Relaxed',10.0,$dt,1.0,0.0,0.0,0.0,$false,$x,$true,$y))
            }
            $end=$frame.GetValue($pet)
            $r.settledTilt=[Math]::Abs($p[4])
            $r.settledCurl=[Math]::Abs($p[16])
            $r.settledTip=$end.TipL.Length+$end.TipR.Length
            $null=$motion.Invoke($pet,@('Relaxed',10.0,$dt,1.0,0.0,0.0,0.0,$true,($x+970.0*$dt),$false,$y))
            $off=$frame.GetValue($pet)
            $r.reduced=[Math]::Abs($p[4])+[Math]::Abs($p[16])+$off.TipL.Length+$off.TipR.Length
            # Positive roll tips the ears right. Left and right tips use opposite local axes.
            $r.ok=($sign*$r.roll -gt .08 -and $r.curl -gt .06 -and
                $sign*$r.left -gt 0 -and $sign*$r.right -lt 0 -and
                $r.settledTilt -lt .06 -and $r.settledCurl -lt .01 -and
                $r.settledTip -lt .01 -and $r.reduced -lt .001)
            [pscustomobject]$r
            if(!$r.ok){throw "Unexpected drag response ($hz Hz, direction $sign)"}
        }finally{$pet.Dispose()}
    }
}
