using System;
using System.IO;
using System.Windows.Media.Imaging;
using MiuStudio;
using Miu;

// Regenerate the 16 emergency stills and the constant-buffer template used by the .NET Framework setup.
static class Assets
{
    [STAThread] static void Main(string[] args)
    {
        string folder=Path.GetFullPath(args[0]);
        if(Directory.Exists(folder))throw new IOException("Choose a new directory");
        Directory.CreateDirectory(Path.Combine(folder,"rest"));
        using var gpu=new Optics();
        var look=Look.Preset(0);
        gpu.Frame(624,624,look,default,-1,1,samples:4);
        using(var writer=new BinaryWriter(File.Create(Path.Combine(folder,"Pearl.bin"))))
            foreach(float value in gpu.Uniform.Values)writer.Write(value);
        var pose=new float[28];
        foreach(string id in "greeting wink happy success sleep thinking excited surprised working coding failed waiting wake-up angry idle deep-idle".Split(' ')){
            StickerMotion.Sample(pose,id,512,id=="wink"?.15:id=="wake-up"?.75:.22);
            var image=gpu.Frame(512,512,look,Pose.From(pose),-1,1,samples:8);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var f=File.Create(Path.Combine(folder,"rest",id+".png"));
            encoder.Save(f);
        }
    }
}
