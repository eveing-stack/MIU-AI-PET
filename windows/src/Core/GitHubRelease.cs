using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Miu;

internal record GitHubRelease(Version Version,string Chinese,string English) {
    internal const string Repo="eveing-stack/MIU-AI-PET";
    internal const string Home="https://github.com/"+Repo;
    internal const string Feed="https://raw.githubusercontent.com/"+Repo+"/main/updates/windows.json";
    internal const string Backup="https://api.github.com/repos/"+Repo+"/contents/updates/windows.json?ref=main";
    internal bool IsNewer=>Version>System.Version.Parse(Program.Version);
    internal string NotesUrl=>Home+"/releases/tag/windows-v"+Version;
    internal string DownloadUrl(bool portable)=>Home+"/releases/download/windows-v"+Version+"/MIU-AI-PET-V"+Version+
        (portable?"-Portable-x64.zip":"-Setup-x64.exe");

    // The public file supplies text and a version only. It cannot redirect downloads to another host.
    internal static GitHubRelease Parse(string json){
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=5});
        var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("schema",out var format)||
           format.ValueKind!=JsonValueKind.Number||!format.TryGetInt32(out var id)||id!=1||
           !root.TryGetProperty("platform",out var platform)||platform.ValueKind!=JsonValueKind.String||!platform.ValueEquals("windows")||
           !root.TryGetProperty("stable",out var stable))throw new JsonException();
        if(stable.ValueKind==JsonValueKind.Null)return null;
        static string ReadText(JsonElement element){
            try{return element.GetString();}
            catch(InvalidOperationException ex){throw new JsonException("Invalid update text.",ex);}
        }
        if(stable.ValueKind!=JsonValueKind.Object||!stable.TryGetProperty("version",out var v)||
           v.ValueKind!=JsonValueKind.String||!System.Version.TryParse(ReadText(v),out var number)||
           number.Build<0||number.Revision!=-1||!v.ValueEquals(number.ToString()))throw new JsonException();
        string Note(string lang)=>stable.TryGetProperty(lang,out var note)&&note.ValueKind==JsonValueKind.String&&
            ReadText(note) is string value&&value.Length<=600?value.Trim():"";
        return new GitHubRelease(number,Note("zh-CN"),Note("en-US"));
    }

    internal static async Task<GitHubRelease> Fetch(){
        using var http=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){
            Timeout=TimeSpan.FromSeconds(7),MaxResponseContentBufferSize=32768};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MIU-AI-PET/"+Program.Version);
        return await Read(http);
    }
    internal static async Task<GitHubRelease> Read(HttpClient http){
        try{return Parse(await http.GetStringAsync(Feed));}
        catch(Exception ex)when(ex is HttpRequestException or OperationCanceledException or JsonException){
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github.raw+json");
            return Parse(await http.GetStringAsync(Backup));
        }
    }
}
