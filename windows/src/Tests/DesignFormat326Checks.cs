using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;
internal static class DesignFormat326Checks {
    static byte[] Data(Action<MemoryStream> f){using var s=new MemoryStream();f(s);return s.ToArray();}
    static void N(Stream s,long n,int bytes){Span<byte> a=stackalloc byte[8];BinaryPrimitives.WriteInt64BigEndian(a,n);s.Write(a[(8-bytes)..]);}
    static void Key(Stream s,string k)=>s.Write(Encoding.ASCII.GetBytes(k));
    static void Blob(Stream s,byte[] a,int len=4){N(s,a.Length,len);s.Write(a);}
    static void Tag(Stream s,string key,byte[] b){Key(s,"8BIM");Key(s,key);Blob(s,b);}
    // Two actual color pixels: red and cyan, with a Chinese Unicode layer name.
    static byte[] Sample(bool large=false,bool rle=false,bool merged=true,bool badRun=false,int mode=3){int len=large?8:4;
        return Data(s=>{Key(s,"8BPS");N(s,large?2:1,2);s.Write(new byte[6]);N(s,3,2);N(s,1,4);N(s,2,4);N(s,8,2);N(s,mode,2);N(s,0,4);
            Blob(s,Data(b=>{Key(b,"8BIM");N(b,1057,2);N(b,0,2);N(b,5,4);N(b,1,4);b.WriteByte((byte)(merged?1:0));b.WriteByte(0);}));
            Blob(s,Data(b=>{Blob(b,Data(l=>{N(l,1,2);l.Write(new byte[16]);N(l,0,2);Key(l,"8BIMnorm");l.Write(new byte[4]);Blob(l,Data(e=>{e.Write(new byte[8]);e.WriteByte(3);Key(e,"old");Tag(e,"luni",Data(u=>{N(u,2,4);u.Write(Encoding.BigEndianUnicode.GetBytes("猫耳"));}));}));}),len);N(b,0,4);}),len);
            N(s,rle?1:0,2);if(rle)for(int i=0;i<3;i++)N(s,3,large?4:2);foreach(var row in new[]{new byte[]{255,0},new byte[]{0,255},new byte[]{0,255}}){if(rle)s.WriteByte((byte)(badRun?4:1));s.Write(row);}});}
    public static string[] Run(string scratch){Directory.CreateDirectory(scratch);var d=Path.Combine(scratch,"design-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(d);var log=new List<string>();var ct=CancellationToken.None;
        void Ok(bool pass,string msg){if(!pass)throw new InvalidDataException(msg);log.Add(msg);}
        foreach(var pair in new[]{(false,false),(true,true)}){string src=Path.Combine(d,pair.Item1?"源.psb":"源.psd"),png=src+".png";var b=Sample(pair.Item1,pair.Item2);File.WriteAllBytes(src,b);var r=DesignFormat326.Extract(src,png,ct);
            Ok(!r.Limited&&r.Preview==Path.GetFullPath(png)&&r.Summary.Contains("图层记录 1")&&r.Chunks.Single().Text.Contains("猫耳")&&r.Chunks[0].Text.Contains("norm"),"图层数/Unicode/混合键、"+Path.GetExtension(src));using var read=File.OpenRead(png);var frame=BitmapFrame.Create(read,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);var image=new FormatConvertedBitmap(frame,PixelFormats.Rgb24,null,0);var pixels=new byte[6];image.CopyPixels(pixels,6,0);Ok(image.PixelWidth==2&&image.PixelHeight==1&&pixels.SequenceEqual(new byte[]{255,0,0,0,255,255})&&File.ReadAllBytes(src).SequenceEqual(b),"合成像素及原件不变、"+Path.GetExtension(src));}
        void Refuse(byte[] bytes,string msg){var p=Path.Combine(d,Guid.NewGuid()+".psd");File.WriteAllBytes(p,bytes);var outp=p+".png";var r=DesignFormat326.Extract(p,outp,ct);Ok(r.Limited&&r.Preview==""&&!File.Exists(outp),msg);}
        Refuse(Sample(merged:false),"尊重未存储合成图标志");Refuse(Sample(rle:true,badRun:true),"RLE 超长行不输出");Refuse(Sample(mode:4),"CMYK 不伪作 RGB");Refuse(Sample()[..^1],"截断不输出");var corrupt=Sample();Array.Fill(corrupt,(byte)255,26,4);Refuse(corrupt,"区段越界");
        bool cancel=false;try{DesignFormat326.Extract(Path.Combine(d,"源.psd"),null,new CancellationToken(true));}catch(OperationCanceledException){cancel=true;}Ok(cancel,"传递取消");
        var a=Path.Combine(d,"甲.txt");var b2=Path.Combine(d,"成果.png");File.WriteAllText(a,"private original");File.Copy(Path.Combine(d,"源.psd.png"),b2);var zip=Path.Combine(d,"附件.zip");MediaMigration326.Export(new[]{new MediaMigration326.Pick(a,"original"),new MediaMigration326.Pick(b2,"output")},zip,ct);var list=MediaMigration326.Inspect(zip);Ok(list.Length==2 && list.All(e=>!Path.IsPathFullyQualified(e.Name)),"归档仅含自选项和叶文件名");var target=Path.Combine(d,"取回");MediaMigration326.Restore(zip,new[]{list[0].Id},target,ct);Ok(Directory.GetFiles(target,"*",SearchOption.AllDirectories).Length==1&&File.ReadAllText(Path.Combine(target,"original",list[0].Id,"甲.txt"))=="private original","按 ID 选择恢复原件");
        using(var z=ZipFile.Open(zip,ZipArchiveMode.Update)){var entry=z.GetEntry("objects/"+list[1].Id);using var edit=entry.Open();edit.Position=0;edit.WriteByte(0);}var target2=Path.Combine(d,"拒绝");bool refused=false;try{MediaMigration326.Restore(zip,new[]{list[0].Id},target2,ct);}catch(InvalidDataException){refused=true;}Ok(refused&&!Directory.Exists(target2),"未选项校验错误也拒绝、没有部分恢复");return log.ToArray();
    }
}
