#nullable enable
using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiuStudio;

public sealed partial class Look
{
    // Accept, validate and discard retired parts when opening a previous skin or history file.
    [JsonInclude,JsonPropertyName("Form")]
    private int LegacyForm {set {if(value is <0 or >1)throw new JsonException();}}
    [JsonInclude,JsonPropertyName("Bottom")]
    private int LegacyBottom {set {if(value is <0 or >7)throw new JsonException();}}
    [JsonInclude,JsonPropertyName("Shoes")]
    private int LegacyShoes {set {if(value is <0 or >7)throw new JsonException();}}
    [JsonInclude,JsonPropertyName("ShoeColor")]
    private string LegacyDye {set {if(!ValidHex(value))throw new JsonException();}}

    public int EyeStyle {get;set;}
    public int EyeMood {get;set;}
    public int EarStyle {get;set;}
    public double EyeSize {get;set;}=100;
    public double EyeSpacing {get;set;}=100;
    public double DotSpacing {get;set;}=100;
    public double DotSize {get;set;}=100;
    public double EarLength {get;set;}=100;
    public double EarSpread {get;set;}
    public double EarPitch {get;set;}
    public double EarSpring {get;set;}=65;
    public int Glasses {get;set;}
    public int Cape {get;set;}
    public int Garment {get;set;}
    public int Hat {get;set;}
    public int Neck {get;set;}
    public bool Cord {get;set;}=true;
    public int CapeStyle {get;set;}
    public int GarmentStyle {get;set;}
    public string FrameColor {get;set;}="#BE8342";
    public string CapeColor {get;set;}="#304886";
    public string GarmentColor {get;set;}="#6496D9";
    public string HatColor {get;set;}="#F8B0BB";
    public string TrimColor {get;set;}="#F3B36D";

    internal bool ValidParts()=>EyeStyle is >=0 and <=5 && EarStyle is >=0 and <=5 &&
        EyeMood is >=0 and <=2 && EyeSize is >=75 and <=125 && EyeSpacing is >=80 and <=120 &&
        DotSpacing is >=80 and <=140 && DotSize is >=60 and <=130 && EarLength is >=70 and <=130 &&
        EarSpread is >=-100 and <=100 && EarPitch is >=-100 and <=100 && EarSpring is >=0 and <=100 &&
        Glasses is >=0 and <=4 && Cape is >=0 and <=3 && Garment is >=0 and <=4 &&
        Hat is >=0 and <=9 && Neck is >=0 and <=9 && (CapeStyle is >=0 and <=7 or 9) && GarmentStyle is >=0 and <=7 &&
        new[]{FrameColor,CapeColor,GarmentColor,HatColor,TrimColor}.All(ValidHex);

    internal void Dress(int theme)
    {
        (Glasses,Cape,Garment,EyeStyle,EyeMood,FrameColor,CapeColor,GarmentColor,HatColor,TrimColor)=theme switch{
            1=>(1,0,2,0,0,"#BD6737","#CE2033","#FDE5BE","#CC1D31","#BC1626"),
            2=>(1,1,2,0,0,"#E6AE67","#192561","#F6EBDF","#232D63","#E5B762"),
            3=>(0,0,1,2,1,"#B8CBE2","#173E9F","#1647B5","#DCE9FF","#FF7928"),
            4=>(0,1,1,0,0,"#EFBD79","#FF99B4","#FFA1B5","#F9628F","#D92755"),
            5=>(0,3,4,4,1,"#CED9FF","#C9ABFE","#AF8CE3","#BDA0F8","#F3DAFD"),
            6=>(0,1,4,2,2,"#DDD9EA","#28182D","#322139","#271A32","#CD2364"),
            7=>(0,0,3,0,0,"#AA743F","#719484","#87B293","#D8B27D","#F27D2C"),
            8=>(0,0,0,0,0,"#ECC276","#BE1126","#D7192B","#FFF0DB","#CF0A20"),
            9=>(0,1,0,0,0,"#ECC276","#DA1927","#CF0A20","#E21728","#CC111E"),
            _=>throw new ArgumentOutOfRangeException(nameof(theme))
        };
        Hat=theme==2?0:theme;
        Neck=theme;
        CapeStyle=Cape==0?0:theme;
        GarmentStyle=Garment==0?0:theme;
        Cord=theme==2;
    }
}
