#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows;

namespace MiuStudio;

internal sealed class Optics : IDisposable
{
    public const int Samples=8;
    internal const string Dll="MIU.Renderer.dll";
    const DllImportSearchPath Local=DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32;
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern IntPtr OpenOptics(IntPtr hwnd);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern int OpticsLighting(IntPtr p,byte[] texture,int length);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern int PaintMiu90(IntPtr p,IntPtr hwnd,int size,int width,int height,[In] float[] data);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern IntPtr WpfBridge(IntPtr p,int w,int h);
    public IntPtr Surface(int w,int h)=>WpfBridge(handle,w,h);
    internal readonly ActorFrame Uniform=new();
    public double Jitter {get=>Uniform.Jitter;set=>Uniform.Jitter=value;}
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern void CloseOptics(IntPtr p);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern double LocalMB(IntPtr p);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern int DrawOptics(IntPtr p,int w,int h,float[] input,IntPtr output,int stride);

    public double OffsetY {get=>Uniform.OffsetY;set=>Uniform.OffsetY=value;}
    public int Solo {get=>Uniform.Solo;set=>Uniform.Solo=value;}
    IntPtr handle;
    public double VideoMB=>Ready?LocalMB(handle):-1;
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern double LocalPressure(IntPtr p);
    internal double Pressure=>Ready?LocalPressure(handle):-1;
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern IntPtr CreateLive(IntPtr p,int size,out IntPtr back);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern int DrawLive(IntPtr p,IntPtr target,float[] input);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] internal static extern void ReleaseLive(IntPtr target);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] internal static extern int OpticsMapSlot(IntPtr p,int index,int save);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern int SubmitLive(IntPtr p);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern int DrawTile(IntPtr p,IntPtr target,int size,int index,float[] input);
    internal void Submit(){
        if(SubmitLive(handle)<0)throw new InvalidOperationException("D3D11 submission failed");
    }
    internal void Tile(IntPtr slot,int size,int index,Look look,Pose pose){
        Uniform.Pack(handle,OpticsLighting,size,size,look,pose,-1,1,Uniform.Plan.Samples);
        if(DrawTile(handle,slot,size,index,Uniform.Values)<0)throw new InvalidOperationException("D3D11 playback unavailable");
    }
    internal IntPtr NewSurface(int size,out IntPtr back)=>CreateLive(handle,size,out back);
    internal void Animate(IntPtr slot,int size,Look look,Pose pose){
        Uniform.Pack(handle,OpticsLighting,size,size,look,pose,-1,1,Uniform.Plan.Samples);
        if(DrawLive(handle,slot,Uniform.Values)<0)throw new InvalidOperationException("D3D11 playback unavailable");
    }
#if VERIFY
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern int PresentStats(IntPtr p,[Out] uint[] values);
    internal int DisplayCounters(uint[] counters)=>PresentStats(handle,counters);
#endif
    internal static readonly string BuiltIn=ActorFrame.BuiltIn;
    public Optics(IntPtr hwnd=default)
    {
        handle=OpenOptics(hwnd);
        if(handle==IntPtr.Zero)throw new InvalidOperationException("无法创建 Direct3D 11 硬件设备。请检查显卡驱动和 assets/appearance/Studio.ibl 文件。GPU preview unavailable.");
    }
    public void Dispose(){if(handle!=IntPtr.Zero)CloseOptics(handle);handle=IntPtr.Zero;}
    internal bool Ready=>handle!=IntPtr.Zero;
    internal static bool DeviceError(Exception ex)=>ex is InvalidOperationException or DllNotFoundException or BadImageFormatException
        or EntryPointNotFoundException or COMException or System.IO.IOException or UnauthorizedAccessException;
    internal static Optics? TryOpen(){
        try{return new Optics();}
        catch(Exception ex)when(DeviceError(ex)){return null;}
    }
    internal void PrepareDesktop(int size,Look look,Pose pose,int samples)=>
        Uniform.Pack(handle,OpticsLighting,size,size,look,pose,-1,1,samples);
    internal int PresentDesktop(IntPtr hwnd,int size,int width,int height)=>
        PaintMiu90(handle,hwnd,size,width,height,Uniform.Values);
    [DllImport(Dll),DefaultDllImportSearchPaths(Local)] static extern int MirrorMiu92(IntPtr p,int size,IntPtr pixels,int stride);
    internal int Mirror(int size,IntPtr pixels,int stride)=>MirrorMiu92(handle,size,pixels,stride);
    public int Draw(int w,int h,Look l,Pose m,int bg,double zoom,IntPtr output=default,int stride=0,int samples=Samples)
    {
        if(!Ready)throw new ObjectDisposedException(nameof(Optics));
        Uniform.Pack(handle,OpticsLighting,w,h,l,m,bg,zoom,samples);
        int result=DrawOptics(handle,bg==-2?1:w,bg==-2?1:h,Uniform.Values,output,stride);
        if(result<0)throw new InvalidOperationException("D3D11 frame failed / 无法绘制预览");
        return result;
    }

    public int Pick(int w,int h,double x,double y,Look look,Pose pose,double zoom){
        Uniform.Values[76]=(float)x;Uniform.Values[77]=(float)y;
        var pixel=Marshal.AllocHGlobal(4);
        try {
            Draw(w,h,look,pose,-2,zoom,pixel,4,1);
            return Marshal.ReadByte(pixel,2)-1;
        } finally {Marshal.FreeHGlobal(pixel);}
    }

    public WriteableBitmap Frame(int w,int h,Look look,Pose pose,int bg,double zoom=1,WriteableBitmap? reuse=null,int samples=Samples)
    {
        var frame=reuse!=null && reuse.PixelWidth==w && reuse.PixelHeight==h ? reuse :
            new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);
        frame.Lock();
        try{
            Draw(w,h,look,pose,bg,zoom,frame.BackBuffer,frame.BackBufferStride,samples);
            frame.AddDirtyRect(new Int32Rect(0,0,w,h));
        }finally{frame.Unlock();}
        return frame;
    }
}