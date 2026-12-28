using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;

internal static class ClipboardPicture {
    static readonly string[] PngFormats={"PNG","image/png"};
    internal static readonly uint[] PngIds=PngFormats.Select(name=>(uint)DataFormats.GetDataFormat(name).Id).ToArray();

    internal static string Format(IDataObject data){
        if(data.GetDataPresent(DataFormats.FileDrop))return DataFormats.FileDrop;
        foreach(string name in PngFormats)if(data.GetDataPresent(name,false))return name;
        return data.GetDataPresent(DataFormats.Bitmap)?DataFormats.Bitmap:null;
    }

    internal static BitmapSource Read(IDataObject data){
        // Prefer an encoded PNG. Unlike a Win32 bitmap it explicitly defines transparency.
        foreach(string name in PngFormats){
            if(!data.GetDataPresent(name,false))continue;
            try{
                var item=data.GetData(name,false);
                if(item is BitmapSource png){CheckSize(png);return png;}
                using var bytes=item is byte[] raw?new MemoryStream(raw,false):null;
                var stream=bytes??item as Stream;
                if(stream==null||!stream.CanSeek)continue;
                long pos=stream.Position;
                try{
                    stream.Position=0;
                    var frame=new PngBitmapDecoder(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
                    CheckSize(frame);
                    var copy=new CachedBitmap(frame,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    copy.Freeze();return copy;
                }finally{stream.Position=pos;}
            }catch(Exception ex)when(ex is FileFormatException or NotSupportedException or ArgumentException or COMException or EndOfStreamException){
                // Some producers also advertise an empty or invalid PNG. Try their native bitmap.
            }
        }
        if(data.GetData(DataFormats.Bitmap) is not BitmapSource bmp)
            throw new IOException(WorkView.L("无法读取剪贴板图片，请重新截图或选择图片文件。","Could not read the clipboard image. Capture it again or choose a file."));
        CheckSize(bmp);
        if(bmp.Format!=PixelFormats.Bgra32&&bmp.Format!=PixelFormats.Pbgra32)return bmp;

        // A 32-bit BI_RGB capture can arrive as BGRA with the unused high byte zero throughout.
        // Reinterpret the bytes before premultiplication can discard their original RGB values.
        int w=bmp.PixelWidth,h=bmp.PixelHeight;
        var first=new int[1];
        bmp.CopyPixels(new Int32Rect(0,0,1,1),first,4,0);
        if((first[0]>>24)!=0)return bmp;
        var pixels=new int[w*h];
        bmp.CopyPixels(pixels,w*4,0);
        if(Array.Exists(pixels,p=>(p>>24)!=0))return bmp;
        var result=BitmapSource.Create(w,h,bmp.DpiX,bmp.DpiY,PixelFormats.Bgr32,null,pixels,w*4);
        result.Freeze();return result;
    }

    static void CheckSize(BitmapSource image){
        if((long)image.PixelWidth*image.PixelHeight>100000000)
            throw new IOException(WorkView.L("图片像素过多，请截取更小的区域。","Image too large. Capture a smaller area."));
    }
}
