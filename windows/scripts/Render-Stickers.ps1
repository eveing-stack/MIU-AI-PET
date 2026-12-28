# Rebuild the packaged HD fallback and chat reactions with the same shader as the live pet.
# Run after Build-Renderer.ps1. Review the new folder before replacing assets/character.
#Requires -Version 7
param([Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore
$dll=(Resolve-Path "$PSScriptRoot/../src/Rendering/MIU.Renderer.dll").Path
$spec=(Get-Content "$PSScriptRoot/../assets/animation-config.json" -Raw|ConvertFrom-Json).hd
if(Test-Path -LiteralPath $Output){throw 'Choose an empty output path.'}
$target=(New-Item -ItemType Directory -Path $Output).FullName
$motion=Get-Content "$PSScriptRoot/../src/Rendering/StickerMotion.cs" -Raw
Add-Type @"
using System;
using System.Runtime.InteropServices;
$motion
public static class MiuClips {
    [DllImport(@"$dll")]public static extern IntPtr CreatePet28();
    [DllImport(@"$dll")]static extern int RenderPet28(IntPtr p,int size,float[] pose,byte[] pixels,int stride);
    [DllImport(@"$dll")]public static extern void ReleasePet(IntPtr p);
    public static byte[] Pixels(IntPtr device,string mood,int size,double u){
        var pose=new float[28];
        Miu.StickerMotion.Sample(pose,mood,size,u);
        var rgba=new byte[size*size*4];
        // Two readback slots can still hold the preceding pose.
        for(int ready=0,i=0;ready<3;i++){
            int status=RenderPet28(device,size,pose,rgba,size*4);
            if(status<0||i>=1000)throw new InvalidOperationException("D3D11 readback failed");
            if(status==0)System.Threading.Thread.Sleep(1);else ready++;
        }
        return rgba;
    }
}
"@
function Save-MiuFrame([Windows.Media.Imaging.BitmapSource]$Bitmap,[IO.Stream]$Stream){
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($Bitmap))
    $encoder.Save($Stream)
}
function New-MiuBitmap([int]$W,[int]$H){
    return [Windows.Media.Imaging.WriteableBitmap]::new($W,$H,96,96,[Windows.Media.PixelFormats]::Pbgra32,$null)
}
$device=[MiuClips]::CreatePet28()
if(!$device){throw 'D3D11 hardware required'}
try{
    $atlas=New-MiuBitmap 1536 1872
    $rows='idle','working','coding','greeting','success','failed','waiting','excited','thinking'
    for($row=0;$row -lt 9;$row++){
        for($i=0;$i -lt 8;$i++){
            $rgba=[MiuClips]::Pixels($device,$rows[$row],192,$i/8.0)
            $atlas.WritePixels([Windows.Int32Rect]::new($i*192,$row*208+8,192,192),$rgba,768,0)
        }
    }
    $file=[IO.File]::Create("$target/atlas.png")
    try{Save-MiuFrame $atlas $file}finally{$file.Dispose()}
    $still=New-MiuBitmap 1650 1650
    $still.WritePixels([Windows.Int32Rect]::new(0,0,1650,1650),[MiuClips]::Pixels($device,'idle',1650,0),6600,0)
    $file=[IO.File]::Create("$target/MIU-character-master.png")
    try{Save-MiuFrame $still $file}finally{$file.Dispose()}
    $zip=[IO.Compression.ZipFile]::Open("$target/hd-frames.zip",[IO.Compression.ZipArchiveMode]::Create)
    $image=New-MiuBitmap 768 832
    $rect=[Windows.Int32Rect]::new(0,32,768,768)
    $count=0
    try{
        foreach($clip in $spec.states){
            for($i=0;$i -lt $clip.frames;$i++){
                $pixels=[MiuClips]::Pixels($device,$clip.id,768,$i/[double]$clip.frames)
                $image.WritePixels($rect,$pixels,3072,0)
                $entry=$zip.CreateEntry(('{0}/{1:D4}.png' -f $clip.id,$i),[IO.Compression.CompressionLevel]::NoCompression)
                $data=[IO.MemoryStream]::new()
                try{
                    Save-MiuFrame $image $data
                    $data.Position=0
                    $stream=$entry.Open()
                    try{$data.CopyTo($stream)}finally{$stream.Dispose()}
                }finally{$data.Dispose()}
                $count++
            }
            Write-Host "$($clip.id) $count / $($spec.totalFrames)"
        }
        if($count -ne $spec.totalFrames){throw "Frame count: $count"}
    }finally{$zip.Dispose()}
}finally{[MiuClips]::ReleasePet($device)}
