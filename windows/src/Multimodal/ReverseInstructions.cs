using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Miu;

internal static class ReverseInstructions {
    internal const int Limit=16384;
    static string Key(bool video)=>video?"videoReverseInstruction":"imageReverseInstruction";

    internal static string Default(bool video){
        string subject=video
            ?WorkView.L("按画面出现的顺序写清主体动作、环境、景别、镜头运动、节奏、光影与转场。只有明确要求分镜时，才按时间顺序逐镜写提示词。不要虚构时间戳或帧间动作。",
                "Describe the subject, action, setting, framing, camera movement, pacing, light and transitions in sequence. Write separate shot prompts only when requested. Do not invent timestamps or motion between frames.")
            :WorkView.L("写清可见主体、姿态、环境、构图、视角、材质、色彩、光影与画幅。保留画面中可辨认的文字和标志，不添加无关元素。",
                "Describe the visible subject, pose, setting, composition, viewpoint, materials, color, lighting and aspect ratio. Preserve legible text and logos without adding unrelated elements.");
        return (video?WorkView.L("只输出可直接用于生成视频的提示词。","Return only a ready-to-use video generation prompt."):
                      WorkView.L("只输出可直接用于生成图片的提示词。","Return only a ready-to-use image generation prompt."))+
            WorkView.L("用提问的语言写成一段纯文本，省略标题、分析、说明和 Markdown 标记。",
                " Write a single plain-text paragraph in the language of my request. Omit headings, analysis, explanations, dividers, tables and code fences.")+
            "\n\n"+subject+"\n\n"+WorkView.L("遵循我指定的模型、语言和格式。不要猜测原始参数或编造模型不支持的指令。",
                "Follow my requested model, language and format. Do not guess original settings or invent unsupported parameters.");
    }

    internal static bool Custom(Store s,bool video)=>!string.IsNullOrWhiteSpace(s.Get(Key(video)));
    internal static string Current(Store s,bool video)=>Custom(s,video)?s.Get(Key(video)):Default(video);

    internal static void Save(Store s,bool video,string value){
        value=value?.ReplaceLineEndings("\n");
        if(value!=null&&(string.IsNullOrWhiteSpace(value)||value.Length>Limit))throw new ArgumentException(nameof(value));
        string key=Key(video);
        using var lease=StorageLease.Enter(s);
        var previous=s.S[key];
        if(value==null||value==Default(video))s.S.Remove(key);else s.S[key]=value;
        try{U.Atomic(Path.Combine(s.Config,"settings.json"),s.S.ToJsonString(U.Opt));}
        catch{if(previous==null)s.S.Remove(key);else s.S[key]=previous;throw;}
    }

    // Inspect the request, never attachment text, filenames, or the template itself.
    internal static AttachmentTask326? Target(string request,IReadOnlyList<ModelFileGroup> groups){
        bool frames=groups.Any(g=>g.Type=="keyframes");
        if(!frames&&!groups.Any(g=>g.Type=="image"))return null;
        string text=request.Trim();
        bool Has(string pattern)=>Regex.IsMatch(text,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        // Workspace presets also include an output adapter and reference tags. Those are not the user's intent.
        if(Has(@"^(专业设计审查|多参考素材对比|文档方案与海报文案)。目标："))return null;
        if(text.StartsWith("图片提示词反推。目标：",StringComparison.Ordinal))return AttachmentTask326.ReversePrompt;
        if(Has(@"^视频(提示词|运镜与分镜)反推。目标："))return AttachmentTask326.VideoPrompt;
        if(Has(@"(?:不要|不用|无需|不需要|不必|别|不想)(?:给我|写|生成|输出|做|提供|帮我|任何|再|图片|视频|\s)*(?:反推|提示词|分镜|prompt)|\b(?:no|without|do not|don't)\s+(?:(?:write|give|generate|a|any|me|image|video)\s+)*(?:prompts?|storyboards?|shot lists?)\b"))return null;
        if(Has(@"分镜|\b(?:shot[ -]?lists?|storyboards?)\b"))return AttachmentTask326.VideoPrompt;
        if(!Has(@"反推|逆向提示|提示词|(?<![a-z])prompts?(?![a-z])|\breverse[ -]engineer\b"))return null;
        if(Has(@"(?:图片|图像|生图|image)\s*(?:提示词|prompt)"))return AttachmentTask326.ReversePrompt;
        return frames||Has(@"视频|运镜|转场|(?<![a-z])video(?![a-z])")?AttachmentTask326.VideoPrompt:AttachmentTask326.ReversePrompt;
    }

    internal static string Compose(Store s,string request,AttachmentTask326? target){
        if(target==null)return string.IsNullOrWhiteSpace(request)?WorkView.L("分析已选择的素材。逐项注明文件名与来源位置。","Analyze the selected materials and identify each source."):request;
        return Current(s,target==AttachmentTask326.VideoPrompt)+"\n\n"+request;
    }
}
