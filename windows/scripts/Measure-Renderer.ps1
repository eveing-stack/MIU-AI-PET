# Run with x64 pwsh 7.6+ against a local build. No monitor mode or user settings are changed.
param([Parameter(Mandatory)][string]$App,[Parameter(Mandatory)][string]$Report,
      [int[]]$Sizes=@(496,744,992,1488),[ValidateRange(1,60)][int]$Seconds=5)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore
Add-Type @'
using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Collections.Generic;
public static class MiuFrameTest {
    delegate void Pose(string state,double phase,double dt,double speed,double rise,double x,double y,bool drag,double left,bool animate);
    public static object Run(Assembly asm,int size,int fps,int seconds){
        var t=asm.GetType("Miu.RealtimePet",true);
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        using var pet=(IDisposable)Activator.CreateInstance(t,true);
        if(!(bool)t.GetProperty("Ready",flags).GetValue(pet))throw new Exception("No D3D11 hardware device");
        var motion=t.GetMethod("Motion",flags).CreateDelegate<Pose>(pet);
        var draw=t.GetMethod("Draw",flags,new[]{typeof(int)}).CreateDelegate<Func<int,bool>>(pet);
        string[] states={"Idle","Speaking","Thinking","Happy","Excited","Listening","Sad","Wink","Sleep","Surprised","Working"};
        double hz=Stopwatch.Frequency,period=hz/fps;
        long cold=Stopwatch.GetTimestamp();
        motion("Idle",0,1d/fps,1,3,0,0,false,100,true);
        draw(size);
        long start=Stopwatch.GetTimestamp();
        double firstSubmitMs=Math.Round((start-cold)*1000/hz,3);
        int end=(seconds+1)*fps;
        int complete=0,attempts=0,skipped=0;
        double worst=0;
        var costs=new List<double>();
        for(int i=0;i<end;i++){
            long due=start+(long)(i*period);
            while(Stopwatch.GetTimestamp()<due)Thread.SpinWait(192);
            long tick=Stopwatch.GetTimestamp();
            int skip=(int)((tick-due)/period);
            if(skip>0){
                // Count only time slots within the measurement window, excluding warm-up.
                int next=Math.Min(end,i+skip);
                skipped+=Math.Max(0,next-Math.Max(fps,i));
                i=next;
                if(i==end)break;
            }
            double now=i/(double)fps;
            motion(states[(int)(now*2)%states.Length],now%.5,1d/fps,1,3,Math.Sin(now*4),Math.Cos(now*3),false,100,true);
            bool ready=draw(size);
            double cpu=(Stopwatch.GetTimestamp()-tick)*1000/hz;
            if(i<fps)continue; // warm up the GPU, the JIT and the readback ring
            if(ready)complete++;
            attempts++;costs.Add(cpu);worst=Math.Max(cpu,worst);
        }
        double elapsed=(Stopwatch.GetTimestamp()-start)/hz-1+1d/fps;
        if(attempts==0)throw new InvalidOperationException("No frames measured");
        costs.Sort();
        return new {size,target=fps,seconds,firstSubmitMs,attempts,complete,skipped,notReady=attempts-complete,
            framesPerSecond=Math.Round(complete/elapsed,2),
            callbackP95Ms=Math.Round(costs[(int)(costs.Count*.95)],3),worstCallbackMs=Math.Round(worst,3)};
    }
}
'@
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath "$App/MIU-AI-PET.dll").Path)
$samples=foreach($size in $Sizes){[MiuFrameTest]::Run($asm,$size,144,$Seconds)}
$result=[ordered]@{
    scope="Paced offscreen test of Motion, D3D11 shader, staging copy and WPF WriteableBitmap. Excludes display scanout and DWM."
    version=$asm.GetName().Version.ToString()
    assembly=(Get-FileHash -LiteralPath "$App/MIU-AI-PET.dll").Hash
    renderer=(Get-FileHash -LiteralPath "$App/MIU.Renderer.dll").Hash
    samples=@($samples)
}
$result|ConvertTo-Json -Depth 4|Set-Content -LiteralPath $Report -Encoding utf8
$samples|Format-Table -AutoSize