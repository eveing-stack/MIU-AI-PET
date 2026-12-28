using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;

internal sealed class WelcomeRenderer:IDisposable {
    const string Library="MIU.Renderer.dll";
    const DllImportSearchPath Local=DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32;
    [DllImport(Library),DefaultDllImportSearchPaths(Local)] static extern IntPtr CreateWelcome48(IntPtr hwnd);
    [DllImport(Library),DefaultDllImportSearchPaths(Local)] static extern void AttachWelcome(IntPtr device,IntPtr hwnd);
    [DllImport(Library),DefaultDllImportSearchPaths(Local)] static extern int SizeWelcome(IntPtr device,int w,int h,out IntPtr buffer);
    [DllImport(Library),DefaultDllImportSearchPaths(Local)] static extern int DrawWelcome48(IntPtr device,[In] float[] pose,IntPtr pixels,int stride);
    [DllImport(Library),DefaultDllImportSearchPaths(Local)] static extern void ReleaseWelcome(IntPtr device);
    IntPtr device;
    D3DImage shared;
    WriteableBitmap bitmap;
    readonly float[] pose=new float[48];
    internal ImageSource Source=>(ImageSource)shared??bitmap;
    internal int Width{get;private set;}
    internal int Height{get;private set;}
    internal bool Direct=>shared!=null;

    // Pay the driver's first shader compilation cost before starting the clock.
    internal static WelcomeRenderer Prepare(){
        var film=new WelcomeRenderer();
        try{
            film.device=CreateWelcome48(IntPtr.Zero);
            if(film.device!=IntPtr.Zero&&SizeWelcome(film.device,64,64,out _)!=0){
                WelcomeMotion.Sample(film.pose,18,64,64,false);
                var pixels=Marshal.AllocHGlobal(64*64*4);
                try{
                    if(DrawWelcome48(film.device,film.pose,pixels,256)!=0)return film;
                }finally{Marshal.FreeHGlobal(pixels);}
            }
        }catch(Exception ex)when(ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException){}
        film.Dispose();return null;
    }
    internal void Attach(Window parent)=>AttachWelcome(device,new WindowInteropHelper(parent).Handle);
    void Disconnect(){
        if(shared==null)return;
        shared.Lock();
        try{shared.SetBackBuffer(D3DResourceType.IDirect3DSurface9,IntPtr.Zero);}
        finally{shared.Unlock();}
        shared=null;
    }
    internal void Resize(int width,int height){
        Disconnect();bitmap=null;
        Width=width;Height=height;
        if(SizeWelcome(device,width,height,out var back)==0)throw new InvalidOperationException("D3D11 target");
        if(back!=IntPtr.Zero){
            var image=new D3DImage();
            image.Lock();
            try{image.SetBackBuffer(D3DResourceType.IDirect3DSurface9,back,true);shared=image;}
            catch(COMException){}
            finally{image.Unlock();}
        }
        if(shared==null)bitmap=new WriteableBitmap(width,height,96,96,PixelFormats.Pbgra32,null);
    }
    internal bool Draw(double seconds,bool dark,double x,double y,double size,RealtimePet actor){
        WelcomeMotion.Sample(pose,seconds,Width,Height,dark,x,y,size);
        if(actor!=null&&pose[47]>.001f)actor.BlendInto(pose,pose[47]);
        if(shared==null)return Blit(bitmap,pose);
        // D3DImage increments its lock count even on timeout. Always balance it.
        bool writable=shared.TryLock(new Duration(TimeSpan.FromMilliseconds(12)));
        try{
            if(!writable)return false;
            if(DrawWelcome48(device,pose,IntPtr.Zero,0)==0)throw new InvalidOperationException("D3D11 unavailable");
            shared.AddDirtyRect(new Int32Rect(0,0,Width,Height));
        }finally{shared.Unlock();}
        return true;
    }
    bool Blit(WriteableBitmap target,float[] frame){
        if(!target.TryLock(new Duration(TimeSpan.Zero)))return false;
        try{
            if(DrawWelcome48(device,frame,target.BackBuffer,target.BackBufferStride)==0)throw new InvalidOperationException("D3D11 readback");
            target.AddDirtyRect(new Int32Rect(0,0,Width,Height));
        }finally{target.Unlock();}
        return true;
    }
    internal BitmapSource Snapshot(){
        var image=new WriteableBitmap(Width,Height,96,96,PixelFormats.Pbgra32,null);
        if(!Blit(image,null))return null;
        image.Freeze();return image;
    }
    public void Dispose(){
        Disconnect();
        if(device!=IntPtr.Zero){ReleaseWelcome(device);device=IntPtr.Zero;}
        bitmap=null;
    }
}