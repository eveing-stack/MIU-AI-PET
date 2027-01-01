using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using MiuStudio;

namespace Miu;

// Only the current GPU output is shared. Each cell gets a fresh 3D draw with its own pose and material.
internal sealed class StickerSurface
{
    internal readonly int size,cols;
    internal readonly D3DImage shared=new();
    readonly DrawingImage[] images;
    IntPtr surface;
    internal StickerSurface(Optics gpu,int pixels,int columns){
        size=pixels;cols=columns;
        surface=gpu.NewSurface(size*cols,out var back);
        if(surface==IntPtr.Zero)return;
        try{
            shared.Lock();
            try{shared.SetBackBuffer(D3DResourceType.IDirect3DSurface9,back,true);}
            finally{shared.Unlock();}
            images=new DrawingImage[cols*cols];
        }catch{Optics.ReleaseLive(surface);surface=IntPtr.Zero;throw;}
    }
    internal bool Valid=>surface!=IntPtr.Zero;
    internal void Release(){
        if(!Valid)return;
        try{
            shared.Lock();
            try{shared.SetBackBuffer(D3DResourceType.IDirect3DSurface9,IntPtr.Zero);}
            finally{shared.Unlock();}
        }catch(Exception ex)when(Optics.DeviceError(ex)){}
        finally{Optics.ReleaseLive(surface);surface=IntPtr.Zero;}
    }
    internal ImageSource Paint(Optics gpu,int index,Look look,Pose pose){
        gpu.Tile(surface,size,index,look,pose);
        if(images[index]!=null)return images[index];
        var rect=new Rect(index%cols*size,index/cols*size,size,size);
        var fill=new ImageBrush(shared){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=rect,Stretch=Stretch.Fill};
        return images[index]=new DrawingImage(new GeometryDrawing(fill,null,new RectangleGeometry(new Rect(0,0,size,size))));
    }
}
internal sealed class StickerStage
{
    readonly StickerEngine engine;
    readonly HashSet<StickerPlayer> active=new();
    readonly List<StickerPlayer> frame=new();
    StickerSurface sheet,standby;
    void ReleaseSheets(){
        sheet?.Release();sheet=null;
        standby?.Release();standby=null;
    }
    Optics gpu;
    double last=-1,retry;
    bool background,membershipChanged;
    bool? enabled;
    internal int Count=>active.Count;
    internal StickerStage(StickerEngine engine){this.engine=engine;}
    internal void Add(StickerPlayer view){
        if(!active.Add(view))return;
        membershipChanged=true;
        if(active.Count==1)CompositionTarget.Rendering+=Tick;
    }
    internal void Remove(StickerPlayer view){
        if(!active.Remove(view))return;
        membershipChanged=true;
        view.Disconnect();
        if(active.Count!=0)return;
        CompositionTarget.Rendering-=Tick;
        ReleaseSheets();
        gpu?.Dispose();gpu=null;
        last=-1;retry=0;background=false;
    }
    void Recover(double time){
        foreach(var player in active)player.Still();
        ReleaseSheets();
        gpu?.Dispose();gpu=null;
        retry=time+5;
    }
    void Tick(object sender,EventArgs args){
        double time=((RenderingEventArgs)args).RenderingTime.TotalSeconds;
        if(DisplayPower.Paused){last=-1;return;}
        int rate=engine.TargetHz;
        if(background&&engine.LimitBackground)rate=Math.Min(30,rate);
        // A newly visible row needs a first image even if the previous row just rendered.
        if(!membershipChanged&&last>=0&&time>=last&&time-last+.0005<1d/rate)return;
        double delta=last<0?0:Math.Clamp(time-last,0,.1);
        last=time;
        bool use=engine.Realtime;
        if(enabled!=use){enabled=use;retry=0;if(!use)Recover(time);}
        if(!use||gpu==null&&time<retry){
            membershipChanged=false;
            foreach(var p in active)if(!p.HasFrame)p.Still();
            return;
        }
        try{
            if(gpu==null){
                gpu=Optics.TryOpen();
                if(gpu==null){Recover(time);return;}
                gpu.Uniform.LightSlots=new string[8];
            }
            var book=engine.Appearance;
            gpu.Uniform.Book=book;
            gpu.Uniform.Dark=book.Dark;
            // Multiple players have unrelated histories. Never reproject another player's frame.
            gpu.Uniform.Plan=book.Plan with{Temporal=false};
            frame.AddRange(active);
            frame.RemoveAll(view=>!view.CheckVisibility());
            if(frame.Count==0)return;
            // Nearby sizes can share the two buffers at the largest cell resolution.
            // Keep exports separate and cap each sheet at 2K per side.
            int pixels=0,smallest=int.MaxValue;
            bool batch=frame.Count>=3&&frame.Count<=64&&BubbleMotion.Animate&&!book.Plan.Reduce;
            background=true;
            foreach(var view in frame){
                int cell=view.Pixels(book);
                pixels=Math.Max(pixels,cell);
                smallest=Math.Min(smallest,cell);
                if(view.Shot!=null)batch=false;
                if(view.InForeground)background=false;
            }
            batch&=pixels<=smallest*1.5&&Math.Ceiling(Math.Sqrt(frame.Count))*pixels<=2048;
            // Cloth state belongs to a surface tile. Never reuse another message's simulation after scrolling.
            if(sheet!=null&&(membershipChanged||!batch||pixels!=sheet.size||frame.Count>sheet.cols*sheet.cols))ReleaseSheets();
            membershipChanged=false;
            if(batch&&sheet==null){
                int cols=(int)Math.Ceiling(Math.Sqrt(frame.Count));
                sheet=new StickerSurface(gpu,pixels,cols);
                if(sheet.Valid)standby=new StickerSurface(gpu,pixels,cols);
            }
            if(sheet?.Valid==true){
                var image=sheet.shared;
                bool locked=image.TryLock(new Duration(TimeSpan.Zero));
                try{
                    int index=0;
                    foreach(var view in frame)view.RenderLive(gpu,book,delta,sheet,locked?index++:-1);
                    if(locked){
                        gpu.Submit();
                        image.AddDirtyRect(new Int32Rect(0,0,image.PixelWidth,image.PixelHeight));
                    }
                }finally{image.Unlock();}
                if(locked&&standby.Valid)(sheet,standby)=(standby,sheet);
            }else foreach(var view in frame)view.RenderLive(gpu,book,delta);
        }catch(Exception ex)when(Optics.DeviceError(ex)){Recover(time);}
        finally{frame.Clear();}
    }
}
