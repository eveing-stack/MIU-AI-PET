#nullable enable
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MiuStudio;

public partial class Studio
{
    int stylePage,wearSlot;
    string[] Themes=>english?["Cherry winter","Stargazer","Blue beats","Strawberry","Lilac ballet","Blackberry","Mint scout","Woolly bell","Lion dance"]:
        ["暖冬樱桃","星夜学者","蓝调耳机","草莓奶糖","紫芋芭蕾","黑莓甜心","薄荷探险家","绒羊暖铃","瑞狮迎春"];

    void StyleOptions()
    {
        string[] pages=english?["Colors","Eyes","Ears","Outfits"]:["材质","眼睛","耳朵","穿搭"];
        if(pro&&stylePage==0)stylePage=3;
        var menu=Segment(pro?pages[1..]:pages,stylePage-(pro?1:0),i=>{stylePage=i+(pro?1:0);RefreshPanel();});
        foreach(Button b in ((UniformGrid)menu.Child).Children){b.FontSize=13;b.Padding=Zero;b.Height=29;}
        Add(menu,5);
        if(stylePage==0){Simple();return;}
        if(stylePage==1){
            var names=english?new[]{"Classic","LED dots","Pixels","Halo iris","Crescent","Light bar"}:
                new[]{"经典光瞳","LED 点阵","方格像素","星环虹膜","柔弧眼","极简光条"};
            Styles(names,Draft.EyeStyle,(l,i)=>{l.EyeStyle=i;l.EyeMood=0;});
            if(Draft.EyeStyle is 1 or 2){
                Add(Segment(english?["Natural","Smile","Heart"]:["自然","笑眼","爱心"],Draft.EyeMood,
                    i=>{Adjust(l=>l.EyeMood=i);RefreshPanel(true);}),7);
                Parameter(L("点距","Pitch"),()=>Draft.DotSpacing,x=>Draft.DotSpacing=x,100,80,140);
                Parameter(L("单元大小","Cell size"),()=>Draft.DotSize,x=>Draft.DotSize=x,100,60,130);
            }
            Parameter(L("眼睛大小","Eye size"),()=>Draft.EyeSize,x=>Draft.EyeSize=x,100,75,125);
            Parameter(L("眼距","Spacing"),()=>Draft.EyeSpacing,x=>Draft.EyeSpacing=x,100,80,120);
            PartParams(3);
        }else if(stylePage==2){
            Styles(english?["Classic","Round","Fold","Bunny","Elf","Mech wing"]:
                ["尖猫耳","短圆耳","侧折耳","长兔耳","精灵长耳","机械翼耳"],Draft.EarStyle,(l,i)=>l.EarStyle=i);
            Parameter(L("长度","Length"),()=>Draft.EarLength,x=>Draft.EarLength=x,100,70,130);
            Parameter(L("张角","Spread"),()=>Draft.EarSpread,x=>Draft.EarSpread=x,0,-100,100);
            Parameter(L("俯仰","Pitch"),()=>Draft.EarPitch,x=>Draft.EarPitch=x,0,-100,100);
            Parameter(L("弹性","Spring"),()=>Draft.EarSpring,x=>Draft.EarSpring=x,65);
            PartParams(2);
        }else Wear();
        if(book.Plan.Enabled){
            // Once visible tiles are ready, prepare the adjacent tabs for this exact draft.
            if(stylePage!=2)Prepare(6,(l,i)=>l.EarStyle=i);
            if(stylePage!=1)Prepare(6,(l,i)=>{l.EyeStyle=i;l.EyeMood=0;});
            if(stylePage!=3||wearSlot!=0)Prepare(Themes.Length,(l,i)=>l.Dress(i+1));
        }
        ScheduleThumbnails();
    }
    void Styles(string[] names,int current,Action<Look,int> change,int[]? ids=null)
    {
        var tiles=new UniformGrid{Columns=3};
        foreach(int id in ids??Enumerable.Range(0,names.Length).ToArray()){
            var look=!book.Plan.Enabled&&stylePage==3&&wearSlot!=0?Look.Preset(0):Draft.Copy();
            change(look,id);
            // Only the tile removes outer layers. Applying a top preserves the complete outfit.
            if(stylePage==3&&wearSlot==3)look.Cape=look.CapeStyle=look.Neck=0;
            var image=new Image{Height=low?55:72,Stretch=Stretch.Uniform};
            if(!book.Plan.Enabled&&stylePage is 1 or 2)image.Source=Emergency.FaceOption(look);
            else Thumbnail(image,look);
            var name=Text(names[id],12.5,current==id,B(current==id?"brand":"ink"));
            name.HorizontalAlignment=HorizontalAlignment.Center;
            var button=ButtonFor(new StackPanel{Children={image,name}},()=>{
                Adjust(l=>change(l,id));RefreshPanel(true);
            },names[id]);
            button.Margin=new Thickness(2);button.Padding=new Thickness(1,0,1,5);
            if(id==current){button.Background=B("selected");button.Tag="active";}
            tiles.Children.Add(button);
        }
        Add(tiles,8);
    }
    static void WearSet(Look l,int i)
    {
        if(i==0)l.Glasses=l.Cape=l.Garment=l.Hat=l.Neck=l.CapeStyle=l.GarmentStyle=l.EyeMood=0;
        else l.Dress(i);
    }
    void Wear()
    {
        var parts=english?new[]{"Sets","Glasses","Capes","Tops","Head","Neck"}:
            new[]{"套装","眼镜","披风","上衣","头饰","颈饰"};
        var slots=new UniformGrid{Columns=3};
        for(int i=0;i<parts.Length;i++){
            int index=i;
            var btn=ButtonFor(parts[i],()=>{wearSlot=index;RefreshPanel();});
            btn.FontSize=13;btn.Padding=Zero;btn.Height=30;
            if(wearSlot==i){btn.Foreground=B("brand");btn.Background=B("selected");btn.FontWeight=FontWeights.SemiBold;}
            slots.Children.Add(btn);
        }
        Add(slots,6);
        if(!book.Plan.Enabled&&wearSlot!=0)
            Add(Text(L("静态缩略图展示单品","Single-item previews"),12.5,false,B("muted")),5);
        else if(wearSlot==3&&(Draft.Cape!=0||Draft.Neck!=0))
            Add(Text(L("缩略图单独展示上衣","Tops shown without outer layers"),12.5,false,B("muted")),5);
        var none=L("卸下","Remove");
        void Tint(string zh,string en,Func<string> get,Action<string> set)=>ColorInput(L(zh,en),get,set);
        void Remove(string text,bool enabled,Action<Look> change){
            var button=ButtonFor(text,()=>{Adjust(change);RefreshPanel(true);},none);
            Outline(button);button.IsEnabled=enabled;button.Height=32;button.FontSize=13;
            Add(button,6);
        }
        if(wearSlot==0){
            var chosen=Enumerable.Range(1,Themes.Length).FirstOrDefault(i=>{var l=Draft.Copy();l.Dress(i);return Same(l,Draft);},-1);
            Styles([none,..Themes],chosen,WearSet,[4,8,9,1,2,3,5,6,7]);
            Remove(L("卸下全部穿搭","Remove outfit"),Draft.Glasses+Draft.Cape+Draft.Garment+Draft.Hat+Draft.Neck>0,l=>WearSet(l,0));
        }else if(wearSlot==1){
            Styles(english?[none,"Round","Clear","Half rim","Sport"]:[none,"细圆框","透明方框","半框","运动护目镜"],Draft.Glasses,(l,i)=>l.Glasses=i);
            if(Draft.Glasses==0)return;
            Tint("镜框","Frame",()=>Draft.FrameColor,v=>Draft.FrameColor=v);
            var name=L("镜绳","Cord");var row=new DockPanel();
            DockIn(row,Switch(name,()=>Draft.Cord,v=>Draft.Cord=v),Dock.Right);row.Children.Add(Text(name,14));Add(row,6);
        }else if(wearSlot==2){
            Styles(english?[none,"Star cape","Traveler","Sheer","Lion cape"]:[none,"星夜短披风","双层斗篷","轻纱长披风","瑞狮披肩"],
                Draft.CapeStyle==9?4:Draft.Cape,(l,i)=>{l.Cape=i==4?1:i;l.CapeStyle=i==4?9:0;});
            Tint("披风","Cape",()=>Draft.CapeColor,v=>Draft.CapeColor=v);
        }else if(wearSlot==3){
            Styles(english?[none,"Hoodie","Knit","Bomber","Academy"]:[none,"连帽卫衣","针织衫","飞行夹克","学院外套"],Draft.Garment,(l,i)=>{l.Garment=i;l.GarmentStyle=0;});
            Tint("上衣","Top",()=>Draft.GarmentColor,v=>Draft.GarmentColor=v);
        }else{
            Styles([none,..Themes],wearSlot==4?Draft.Hat:Draft.Neck,(l,i)=>{
                if(wearSlot==4)l.Hat=i;else l.Neck=i;
            },wearSlot==4?[0,1,3,4,5,6,7,8,9]:[1,2,3,4,5,6,7,8,9]);
            if(wearSlot==4)Tint("头饰","Headwear",()=>Draft.HatColor,v=>Draft.HatColor=v);
            else Remove(L("卸下颈饰","Remove neckwear"),Draft.Neck!=0,l=>l.Neck=0);
        }
        Tint("配饰色","Trim",()=>Draft.TrimColor,v=>Draft.TrimColor=v);
    }
}
