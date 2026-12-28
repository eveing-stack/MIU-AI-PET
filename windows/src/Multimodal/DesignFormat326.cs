using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;

// Reads Photoshop's file-format structures only. Does not open linked smart objects,
// execute actions, render layer effects, or send any of the file to another process.
internal static class DesignFormat326 {
    static InvalidDataException Bad(string m) => new(m);
    static void Check(bool ok, string m) { if (!ok) throw Bad(m); }
    sealed class Reader {
        public readonly Stream S;
        public readonly CancellationToken Ct;
        public bool Psb;
        public int Blocks;
        public long Pos => S.Position;
        public Reader(Stream s, CancellationToken ct) { S=s; Ct=ct; }
        public long End(long n,long limit) { Check(n>=0 && Pos<=limit && n<=limit-Pos,"区段长度超过边界");return Pos+n; }
        public void Skip(long n,long limit) => S.Position=End(n,limit);
        public void Read(Span<byte> b,long limit) { End(b.Length,limit); S.ReadExactly(b); }
        public byte B(long limit) { End(1,limit);return (byte)S.ReadByte(); }
        public ushort W(long limit) {Span<byte> b=stackalloc byte[2];Read(b,limit);return BinaryPrimitives.ReadUInt16BigEndian(b);}
        public uint D(long limit) {Span<byte> b=stackalloc byte[4];Read(b,limit);return BinaryPrimitives.ReadUInt32BigEndian(b);}
        public long Len(bool big,long limit) {if(!big)return D(limit);Span<byte> b=stackalloc byte[8];Read(b,limit);long n=BinaryPrimitives.ReadInt64BigEndian(b);Check(n>=0,"无效的 64 位区段长度");return n;}
        public string Key(long limit) {Span<byte> b=stackalloc byte[4];Read(b,limit);return Encoding.ASCII.GetString(b);}
        public void Step(){Ct.ThrowIfCancellationRequested();Check(++Blocks<=120000,"区块数量超过安全上限");}
    }
    sealed record Layers(int Count,bool Alpha,List<MediaChunk326> Names);
    static readonly HashSet<string> BigKeys=new("LMsk Lr16 Lr32 Layr Mt16 Mt32 Mtrn Alph FMsk lnk2 FEid FXid PxSD FELS lnks artd cinf".Split(' '));
    static string Mode(int m)=>m switch {0=>"位图",1=>"灰度",2=>"索引颜色",3=>"RGB",4=>"CMYK",7=>"多通道",8=>"双色调",9=>"Lab",_=>"未知模式 "+m};
    static string Clean(string s)=>new string(s.TrimEnd('\0').Select(c=>char.IsControl(c)||c is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069'?' ':c).Take(512).ToArray());
    static void Tags(Reader r,long end,Action<string,long> visit) {
        while(r.Pos<end){
            r.Step(); int pads=0;
            while(r.Pos<end){byte b=r.B(end);if(b!=0){r.S.Position--;break;}Check(++pads<=3,"额外图层区块填充异常");}
            if(r.Pos==end)break;
            var sig=r.Key(end);Check(sig is "8BIM" or "8B64","额外图层签名不正确");var key=r.Key(end);
            long e=r.End(r.Len(r.Psb && BigKeys.Contains(key),end),end); visit(key,e);r.S.Position=e;
        }
    }
    static Layers ReadLayers(Reader r,long end){
        int signed=(short)r.W(end),n=Math.Abs(signed);Check(n<=12000,"图层记录数超过本地读取上限");var names=new List<MediaChunk326>();long images=0;
        for(int i=0;i<n;i++){
            r.Step();r.Skip(16,end);int channels=r.W(end);Check(channels<=56,"图层通道数异常");
            for(int c=0;c<channels;c++){r.Skip(2,end);long bytes=r.Len(r.Psb,end);Check(bytes<=end-images,"图层通道长度异常");images+=bytes;}
            Check(r.Key(end)=="8BIM","图层混合签名无效");string blend=r.Key(end);r.Skip(4,end);
            long e=r.End(r.D(end),end);r.Skip(r.D(e),e);r.Skip(r.D(e),e);int len=r.B(e);var legacy=new byte[len];r.Read(legacy,e);r.Skip((4-(len+1)%4)%4,e);
            // Non-ASCII Pascal names have no reliable locale indicator. Prefer luni.
            string name=legacy.All(b=>b is >=32 and <127)?Encoding.ASCII.GetString(legacy):null;
            Tags(r,e,(k,be)=>{if(k!="luni")return;long count=r.D(be);Check(count<=(be-r.Pos)/2,"Unicode 图层名截断");int take=(int)Math.Min(count,513);var buf=new byte[take*2];r.Read(buf,be);name=Clean(Encoding.BigEndianUnicode.GetString(buf));if(count>512)name+="…";});
            if(i<1000)names.Add(new($"图层记录 {i+1}", $"{(name==null?"（旧式名称编码不明）":name.Length==0?"（空名）":name)} · 混合键 {Clean(blend)}"));
        }
        Check(images<=end-r.Pos,"图层像素数据截断");return new(n,signed<0,names);
    }
    static Layers ReadLayerSection(Reader r,long end,int depth){
        Layers main=null,extra=null;
        if(r.Pos<end){long len=r.Len(r.Psb,end);long e=r.End(len,end);if(len!=0)main=ReadLayers(r,e);r.S.Position=e;
            if(r.Pos<end)r.Skip(r.D(end),end);
            Tags(r,end,(key,be)=>{if(key==(depth==16?"Lr16":depth==32?"Lr32":"Layr")){Check(extra==null,"多个同类型图层区段");extra=ReadLayers(r,be);}});
        }
        return extra??main??new(0,false,new());
    }
    static bool? ReadResources(Reader r,long end,out bool icc){
        icc=false;bool? merged=null;
        while(r.Pos<end){r.Step();Check(r.Key(end)=="8BIM","资源区块签名不正确");int id=r.W(end);int n=r.B(end);r.Skip(n+((n+1)&1),end);long len=r.D(end);long e=r.End(len,end);
            if(id==1057){Check(r.D(e)==1,"不支持此版本的合成资源标记");var b=r.B(e);Check(b<2 && !merged.HasValue,"合成资源标记不明确");merged=b==1;}
            if(id==1039)icc=true;r.S.Position=e;r.Skip(len&1,end);
        }return merged;
    }
    static void Unpack(ReadOnlySpan<byte> input,Span<byte> row){
        int p=0,d=0;while(p<input.Length){int op=(sbyte)input[p++];if(op==-128)continue;int n=op<0?1-op:op+1;
            Check(n<=row.Length-d,"RLE 输出行越界");if(op<0){Check(p<input.Length,"RLE 缺少重复值");row.Slice(d,n).Fill(input[p++]);}else{Check(n<=input.Length-p,"RLE 字面值截断");input.Slice(p,n).CopyTo(row[d..]);p+=n;}d+=n;
        }Check(d==row.Length,"RLE 输出行长度不符");
    }
    static void Composite(Reader r,int w,int h,int channels,int depth,int mode,string thumb){
        int bytes=depth/8,rowSize=checked(w*bytes);long end=r.S.Length, decoded=(long)rowSize*h*channels;
        Check(decoded<=192L*1024*1024 && (long)channels*h<=1000000,"合成尺寸超过预览预算");int compression=r.W(end);Check(compression<=1,$"合成压缩 {compression} 未启用安全解码");
        int[] lengths=null;int max=0;if(compression==1){lengths=new int[channels*h];long total=0;for(int i=0;i<lengths.Length;i++){if((i&1023)==0)r.Ct.ThrowIfCancellationRequested();long n=r.Psb?r.D(end):r.W(end);
            Check(n>0&&n<=rowSize*2L+512,"RLE 输入行超过预算");lengths[i]=(int)n;max=Math.Max(max,(int)n);total+=n;}Check(total==end-r.Pos,"RLE 合成数据长度不符");}
        else Check(end-r.Pos==decoded,"原始合成数据长度不符");
        int step=Math.Max(1,(Math.Max(w,h)+1023)/1024),ow=(w+step-1)/step,oh=(h+step-1)/step;
        var rgb=new byte[ow*oh*3];var row=new byte[rowSize];var packed=new byte[max];
        for(int c=0;c<channels;c++)for(int y=0;y<h;y++){
            r.Ct.ThrowIfCancellationRequested();if(lengths!=null){int n=lengths[c*h+y];r.Read(packed.AsSpan(0,n),end);Unpack(packed.AsSpan(0,n),row);}else r.Read(row,end);
            if(c>=(mode==3?3:1)||y%step!=0)continue;
            for(int x=0,at=(y/step)*ow*3;x<w;x+=step,at+=3){byte value=row[x*bytes];if(mode==3)rgb[at+c]=value;else rgb[at]=rgb[at+1]=rgb[at+2]=value;}
        }
        r.Ct.ThrowIfCancellationRequested();var image=BitmapSource.Create(ow,oh,96,96,PixelFormats.Rgb24,null,rgb,ow*3);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
        string dest=Path.GetFullPath(thumb);Check(Path.GetExtension(dest).Equals(".png",StringComparison.OrdinalIgnoreCase),"预览目标必须是 PNG");Directory.CreateDirectory(Path.GetDirectoryName(dest));string tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))enc.Save(f);r.Ct.ThrowIfCancellationRequested();File.Move(tmp,dest,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public static LocalResult326 Extract(string path,string thumb,CancellationToken ct){
        ct.ThrowIfCancellationRequested();var result=new LocalResult326();
        try{using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);var r=new Reader(f,ct);long end=f.Length;Check(r.Key(end)=="8BPS","没有 Photoshop 文件头");int v=r.W(end);Check(v is 1 or 2,"未知 Photoshop 文件版本");r.Psb=v==2;for(int i=0;i<6;i++)Check(r.B(end)==0,"文件头保留位非零");
            int ch=r.W(end);long h=r.D(end),w=r.D(end);int dep=r.W(end),mode=r.W(end),limit=r.Psb?300000:30000;
            Check(w>0&&h>0&&w<=limit&&h<=limit&&ch is >=1 and <=56 && dep is 1 or 8 or 16 or 32,"无效的画布或通道参数");
            result.Summary=$"{(r.Psb?"PSB":"PSD")} · {w}×{h} · {Mode(mode)} · {dep} 位/通道 · {ch} 通道";
            r.Skip(r.D(end),end);long re=r.End(r.D(end),end);bool? merged=ReadResources(r,re,out bool icc);long le=r.End(r.Len(r.Psb,end),end);var layers=ReadLayerSection(r,le,dep);r.S.Position=le;
            result.Chunks.AddRange(layers.Names);result.Summary+=$" · 图层记录 {layers.Count}（含组标记）";
            if(layers.Count>layers.Names.Count){result.Limited=true;result.Summary+="；仅索引前 1000 条";}
            if(!string.IsNullOrWhiteSpace(thumb)){
                Check(!string.Equals(Path.GetFullPath(path),Path.GetFullPath(thumb),StringComparison.OrdinalIgnoreCase),"预览不能覆盖源文件");Check(merged!=false,"文件明确未保存真实合成图");Check((mode==3&&ch>=3||mode==1)&&dep is 8 or 16,"此颜色模式或位深仅提取元数据");
                Composite(r,(int)w,(int)h,ch,dep,mode,thumb);result.Preview=Path.GetFullPath(thumb);result.Summary+="；预览来自文件内合成颜色通道";
                if(ch>(mode==3?3:1))result.Summary+="（不解释额外通道或重建透明度）";if(icc)result.Summary+="；未作 ICC 色彩转换";
            }
        }catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException or OverflowException){result.Limited=true;result.Summary+=(result.Summary.Length==0?"Photoshop 文件：":"；")+ex.Message;}
        return result;
    }
}
