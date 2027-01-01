using System;
using System.IO;
using MiuStudio;

// Regenerate emergency stills and the constant-buffer template used by setup.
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
        foreach(string id in WardrobeStills.Clips){
            using var f=File.Create(Path.Combine(folder,"rest",id+".png"));
            WardrobeStills.Encode(f,WardrobeStills.Draw(gpu,look,id));
        }
    }
}
