using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using MiuStudio;

namespace Miu;

internal sealed record VideoAdapter(string Name,long DedicatedMB,int Recommended)
{
    [DllImport(Optics.Dll,CharSet=CharSet.Unicode,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32)]
    static extern long MiuAdapter(StringBuilder name,int length);
    static readonly Lazy<VideoAdapter> info=new(Detect);
    internal static VideoAdapter Current=>info.Value;
    static VideoAdapter Detect(){
        var name=new StringBuilder(128);
        long mb=-1;
        try{mb=MiuAdapter(name,name.Capacity);}
        catch(Exception ex)when(Optics.DeviceError(ex)){}
        int grade=mb switch {>=11000=>4,>=5800=>3,>=3000=>2,>=900=>1,_=>0};
        return new(name.Length>0?name.ToString():"—",mb,grade);
    }
}

sealed partial class Store
{
    LookBook appearance;
    internal LookBook Appearance{
        get{
            if(appearance==null||!string.Equals(appearance.Folder,Path.Combine(Config,"appearance"),StringComparison.OrdinalIgnoreCase))
                RefreshAppearance();
            return appearance;
        }
    }
    void RefreshAppearance(){
        var p=Path.Combine(Config,"appearance");
        appearance=new LookBook(p){Plan=ReadPlan(),Dark=Material.Dark,MaximumHz=Int("fps",0),Paused=()=>DisplayPower.Paused};
    }
    internal void UpdatePlan(){
        bool wasEnabled=Appearance.Plan.Enabled;
        Appearance.Plan=ReadPlan();
        if(!wasEnabled&&Appearance.Plan.Enabled)Appearance.RefreshStill();
        Appearance.Dark=Material.Dark;
        Appearance.MaximumHz=Int("fps",0);
    }
    internal RenderPlan ReadPlan(){
        int level=Int("renderQuality",-1);
        var plan=RenderPlan.At(level is <0 or >4?VideoAdapter.Current.Recommended:level);
        int aa=Int("renderAA",-1);
        int Detail(string key,int value)=>Math.Clamp(Int(key,value),0,2);
        return plan with{
            Samples=aa is 1 or 2 or 4 or 8 or 16?aa:aa==0?4:plan.Samples,
            Temporal=aa==0,Enabled=Bool("realtime3d"),
            Scale=Math.Clamp(Int("renderScale",(int)Math.Round(plan.Scale*100)),50,200)*.01,
            Physics=Math.Clamp(Int("renderPhysics",100),0,150)*.01,
            Shadows=Detail("renderShadow",plan.Shadows),
            Reflections=Detail("renderReflect",plan.Reflections),
            Refraction=Detail("renderRefract",plan.Refraction),
            Glow=Detail("renderGlow",plan.Glow),
            Particles=Detail("renderEffects",plan.Particles),
            Reduce=Bool("reduceMotion")||!System.Windows.SystemParameters.ClientAreaAnimation
        };
    }
    internal int TargetHz(int displayHz){
        int requested=Int("fps",0);
        return requested==0?Math.Clamp(displayHz>1?displayHz:60,24,500):Math.Clamp(requested,15,240);
    }
    internal static readonly string[] DetailKeys={"renderAA","renderScale","renderShadow","renderReflect","renderRefract","renderGlow","renderEffects"};
    internal void ChooseQuality(int grade){
        S["renderQuality"]=grade;
        foreach(string key in DetailKeys)S.Remove(key);
        UpdatePlan();
    }
}
internal readonly record struct FrameBudget(int Rate,string Reason,double Size)
{
    internal static FrameBudget Select(int preferred,double idle,bool interactive,bool asleep,bool reduced,
                                      bool power,bool load,bool busy,bool memory,bool variableResolution){
        if(reduced)return new(Math.Min(10,preferred),"reduce",1);
        if(interactive)return new(preferred,"",1);
        if(power&&(asleep||idle>=120))return new(Math.Min(15,preferred),"rest",1);
        if(load&&(busy||memory))return new(Math.Min(30,preferred),memory?"vram":"load",variableResolution?.8:1);
        if(power&&idle>15)return new(Math.Min(45,preferred),"idle",1);
        return new(preferred,"",1);
    }
}
