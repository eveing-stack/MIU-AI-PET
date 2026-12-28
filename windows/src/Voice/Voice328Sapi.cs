using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Miu;

// SAPI automation lives on the same STA as the controls. Post native events: a COM
// callback can arrive before Speak returns its stream number or while purging.
internal sealed class Voice328Sapi : IDisposable
{
    static readonly Guid EventsId = new("A372ACD1-3BEF-4BBD-8FFB-CB3E2B416AF8");
    readonly Action<int,object> start,end; readonly Dispatcher owner;
    dynamic sp,fileInput; object defaultOutput,defaultVoice; bool wiredStart,wiredEnd,closed;
    internal string VoiceName {get;private set;} internal string OutputName {get;private set;}
    internal int Volume {get;private set;} internal int Rate {get;private set;}
    internal Voice328Sapi(Dispatcher dispatcher,Action<Voice328Sapi,int,bool> receive)
    {
        owner=dispatcher;start=(id,_)=>Post(id,true);end=(id,_)=>Post(id,false);
        void Post(int id,bool begin){if(!closed&&!owner.HasShutdownStarted)owner.BeginInvoke(DispatcherPriority.Normal,new Action(()=>{if(!closed)receive(this,id,begin);}));}
        try{
            sp=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice")??throw new InvalidOperationException("未安装 Windows SAPI 语音组件。"));
            defaultOutput=sp.AudioOutput;defaultVoice=sp.Voice;
            sp.EventInterests=6; // SVEStartInputStream | SVEEndInputStream
            ComEventsHelper.Combine((object)sp,EventsId,1,start);wiredStart=true;
            ComEventsHelper.Combine((object)sp,EventsId,2,end);wiredEnd=true;
        }catch{Dispose();throw;}
    }
    static void Release(object value){if(value!=null&&Marshal.IsComObject(value))Marshal.ReleaseComObject(value);}
    List<string> Tokens(bool output,string selected,bool apply)
    {
        var list=new List<string>();dynamic coll=output?sp.GetAudioOutputs():sp.GetVoices(); bool matched=false;
        try{int count=coll.Count;for(int i=0;i<count;i++){dynamic token=coll.Item(i);try{string name=token.GetDescription();list.Add(name);if(apply&&!matched&&name==selected){if(output)sp.AudioOutput=token;else sp.Voice=token;matched=true;}}finally{Release((object)token);}}}
        finally{Release((object)coll);}
        if(apply&&!matched){if(output)sp.AudioOutput=defaultOutput;else sp.Voice=defaultVoice;}
        return list;
    }
    internal List<string> Voices()=>Tokens(false,null,false);
    internal List<string> Outputs(){var r=Tokens(true,null,false);r.Insert(0,"系统默认");return r;}
    void Configure(string voice,string output,int rate,int volume)
    {
        Tokens(false,voice,true);Tokens(true,output,true);sp.Rate=rate;sp.Volume=volume;
        dynamic v=sp.Voice,o=sp.AudioOutput;try{VoiceName=v.GetDescription();OutputName=o.GetDescription();}finally{Release((object)v);Release((object)o);}
        Rate=sp.Rate;Volume=sp.Volume;
    }
    internal int Speak(string text,string voice,string output,int rate,int volume){Configure(voice,output,rate,volume);return (int)sp.Speak(text,17);} // async | IsNotXML
    internal int PlayWave(string path,string voice,string output,int volume)
    {
        Configure(voice,output,0,volume);fileInput=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpFileStream")??throw new InvalidOperationException("本机缺少 SAPI 音频流组件。"));
        try{fileInput.Open(path,0,false);return (int)sp.SpeakStream(fileInput,1);}catch{CloseWave();throw;}
    }
    internal void CloseWave(){if(fileInput==null)return;try{fileInput.Close();}finally{Release((object)fileInput);fileInput=null;}}
    internal (int state,int stream,int last,int hresult,bool done) Read()
    {
        dynamic st=sp.Status;try{return ((int)st.RunningState,(int)st.CurrentStreamNumber,(int)st.LastStreamNumberQueued,(int)st.LastHResult,(bool)sp.WaitUntilDone(0));}finally{Release((object)st);}
    }
    internal void Pause()=>sp.Pause(); internal void Resume()=>sp.Resume();
    internal void Purge(){sp.Speak("",3);if(!(bool)sp.WaitUntilDone(400))throw new InvalidOperationException("Windows 语音未确认停止。");}
    public void Dispose(){if(closed)return;closed=true;try{CloseWave();if(wiredStart)ComEventsHelper.Remove((object)sp,EventsId,1,start);}finally{try{if(wiredEnd)ComEventsHelper.Remove((object)sp,EventsId,2,end);}finally{Release(defaultVoice);Release(defaultOutput);Release((object)sp);sp=null;defaultVoice=defaultOutput=null;}}}
}
