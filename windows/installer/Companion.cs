using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The installer loads the same D3D11 character shader as the desktop app.
sealed class Companion : IDisposable
{
    const string Renderer = "MIU.Renderer.dll";
    const DllImportSearchPath Local = DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32;
    [DllImport(Renderer), DefaultDllImportSearchPaths(Local)] static extern IntPtr OpenOptics(IntPtr hwnd);
    [DllImport(Renderer), DefaultDllImportSearchPaths(Local)] static extern int OpticsLighting(IntPtr device,byte[] data,int size);
    [DllImport(Renderer), DefaultDllImportSearchPaths(Local)] static extern void CloseOptics(IntPtr device);
    [DllImport(Renderer), DefaultDllImportSearchPaths(Local)] static extern int DrawOptics(IntPtr device,int width,int height,[In] float[] pose,IntPtr pixels,int stride);

    readonly Window window;
    readonly Image image;
    readonly TranslateTransform violet = new TranslateTransform(), sky = new TranslateTransform();
    readonly RotateTransform orbit;
    readonly float[] pose = new float[132];
    readonly BitmapImage still = new BitmapImage();
    WriteableBitmap frame;
    IntPtr device;
    bool closed;
    double last, time;
    public bool Working, Happy;

    public Companion(Window host)
    {
        window=host;
        image=(Image)host.FindName("Miu");
        ((UIElement)host.FindName("Violet")).RenderTransform=violet;
        ((UIElement)host.FindName("Blue")).RenderTransform=sky;
        orbit=new RotateTransform(-24);
        ((UIElement)host.FindName("Orbit")).RenderTransform=orbit;
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("Miu.png")){
            still.BeginInit();still.CacheOption=BitmapCacheOption.OnLoad;still.StreamSource=input;
            still.EndInit();still.Freeze();
        }
        image.Source=still;
        using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Pearl.bin"))
        using(var reader=new BinaryReader(source))
            for(int i=0;i<pose.Length;i++)pose[i]=reader.ReadSingle();
        // During construction there is no dispatcher synchronization context yet.
        // Subscribe on the window thread when the first layout is ready.
        if(SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast)window.Loaded+=OnLoaded;
    }
    async void OnLoaded(object sender,RoutedEventArgs args)
    {
        window.Loaded-=OnLoaded;
        IntPtr handle;
        try {
            handle=await Task.Run(delegate(){
                byte[] light;
                using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Studio.ibl"))
                using(var reader=new BinaryReader(source))light=reader.ReadBytes((int)source.Length);
                IntPtr p=OpenOptics(IntPtr.Zero);
                if(p!=IntPtr.Zero&&OpticsLighting(p,light,light.Length)==0){CloseOptics(p);return IntPtr.Zero;}
                return p;
            });
        }
        catch(DllNotFoundException){return;}
        catch(BadImageFormatException){return;}
        catch(EntryPointNotFoundException){return;}
        if(handle==IntPtr.Zero)return;
        if(closed){CloseOptics(handle);return;}
        device=handle;
        CompositionTarget.Rendering+=Tick;
    }
    void Tick(object sender, EventArgs args)
    {
        double now=((RenderingEventArgs)args).RenderingTime.TotalSeconds;
        if(window.WindowState==WindowState.Minimized||!window.IsVisible){last=0;return;}
        if(now>last&&now-last<.015)return;
        double dt=last==0?.016:Math.Min(.06,Math.Max(0,now-last)); last=now;
        time+=dt;
        var pointer=System.Windows.Input.Mouse.GetPosition(image);
        double x=window.IsMouseOver?Math.Max(-1,Math.Min(1,(pointer.X-135)/280)):0;
        double y=window.IsMouseOver?Math.Max(-1,Math.Min(1,(125-pointer.Y)/185)):0;
        double weight=1-Math.Exp(-9*dt);
        sky.X+=(32*Math.Sin(time*.29)+x*34-sky.X)*weight;
        violet.Y+=(28*Math.Cos(time*.31)+y*40-violet.Y)*weight;
        orbit.Angle=-24+Math.Sin(time*.42)*3.5;
        var source=PresentationSource.FromVisual(window);
        int size=source==null?640:Math.Min(1536,Math.Max(624,(int)(416*source.CompositionTarget.TransformToDevice.M11)));
        if(frame==null||frame.PixelWidth!=size)frame=new WriteableBitmap(size,size,96,96,PixelFormats.Pbgra32,null);
        double wink=Math.Max(0,1-Math.Abs(time%9-5.2)*3.8);
        pose[0]=pose[1]=size;pose[2]=(float)time;
        pose[4]+=(float)((x*.17+Math.Sin(time*1.1)*.04-pose[4])*weight);
        pose[5]+=(float)((y*.13+Math.Cos(time*1.48)*.024-pose[5])*weight);
        pose[6]=(float)(.043*Math.Sin(time*1.5)+pose[4]*.32-wink*.11);
        pose[7]=(float)(.007*Math.Sin(time*2.3));
        pose[9]=(float)(.030*Math.Sin(time*1.8)+.008*Math.Sin(time*2.7));
        pose[10]=(float)(.022*Math.Sin(time*2.1));pose[11]=(float)(.018*Math.Sin(time*2.1-.27));
        pose[12]=(float)Math.Max(0,.95-Math.Abs(time%5.1-3)*9);
        pose[14]=pose[4]*4;pose[15]=pose[5]*5;
        pose[84]=(float)Math.Sin(time*2.06);
        pose[112]+=(float)(((Working?1:0)-pose[112])*weight);
        pose[113]=(float)(Working||Happy?0:wink);
        pose[82]=pose[119]=pose[112];
        pose[118]+=(float)(((Happy?1:0)-pose[118])*weight);
        pose[123]=Math.Max(0,1-pose[112]);
        if(!frame.TryLock(new Duration(TimeSpan.Zero)))return;
        int status;
        try {
            status=DrawOptics(device,size,size,pose,frame.BackBuffer,frame.BackBufferStride);
            if(status>0)frame.AddDirtyRect(new Int32Rect(0,0,size,size));
        } finally {frame.Unlock();}
        if(status>0&&image.Source!=frame)image.Source=frame;
#if MIU_LAB
        if(status>0)System.Windows.Automation.AutomationProperties.SetItemStatus(image,"D3D11 "+time.ToString("F3",System.Globalization.CultureInfo.InvariantCulture));
#endif
        if(status<0){image.Source=still;Dispose();}
    }
    public void Dispose()
    {
        closed=true;
        CompositionTarget.Rendering-=Tick;
        if(device!=IntPtr.Zero){CloseOptics(device);device=IntPtr.Zero;}
    }
}
