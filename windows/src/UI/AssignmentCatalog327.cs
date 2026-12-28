using System;using System.Collections.Generic;using System.Linq;using System.Windows;using System.Windows.Controls;using System.Windows.Input;using System.Windows.Automation;using System.Threading.Tasks;using System.Threading;
namespace Miu;
sealed partial class Desk {
 sealed class AssignmentCatalog {
  readonly Desk d;readonly Dictionary<string,(ComboBox box,string label)> boxes=new();readonly Func<bool> matching;readonly TextBlock status;string[] ids=Array.Empty<string>();bool loading;static string Same=>Words.T("跟随默认聊天模型");
  internal AssignmentCatalog(Desk owner,Func<bool> match){d=owner;matching=match;status=d.Ink("读取当前服务的目录后，可为每个用途独立选择模型。",12,"muted");}
  internal void Header(){var line=new DockPanel{Margin=new Thickness(0,2,0,7)};var refresh=d.Btn("刷新模型目录",()=>d.Run(()=>Fetch(true)));DockPanel.SetDock(refresh,Dock.Right);line.Children.Add(refresh);line.Children.Add(status);d.body.Children.Add(line);}
  string[] Stored(){try{var row=d.e.AI.History.Get(ProviderCheck.Target(d.s,"目录"),d.s.Get("api"));return row["ids"] is System.Text.Json.Nodes.JsonArray a?a.Select(n=>n?.ToString()).Where(t=>!string.IsNullOrWhiteSpace(t)).Distinct().ToArray():Array.Empty<string>();}catch(Exception){return Array.Empty<string>();}}
  internal void Initialize(){if(matching()){var cached=Stored();if(cached.Length>0)Set(cached,Words.English?$"Last catalog · {cached.Length} models":"上次目录 · "+cached.Length+" 个模型");else if(d.e.AI.Access.DirectCatalogAvailable(new GrantScope(d.s.Get("provider").Trim(),Models.Normalize(d.s.Get("base")).AbsoluteUri,"","catalog")))d.Run(()=>Fetch(false));else status.Text=Words.T("尚未获取目录。点“刷新模型目录”，或直接打开下拉框。");}}
  internal void Invalidate(){var saved=boxes.Keys.ToDictionary(k=>k,Value);ids=Array.Empty<string>();foreach(var pair in saved)Populate(pair.Key,pair.Value);status.Text=Words.T("连接信息已更改。保存后刷新此服务的目录。");}
  internal string Value(string key){string value=boxes[key].box.Text.Trim();return value==Same?"":value;}
  internal void Put(string key,string value){if(boxes.TryGetValue(key,out var row))row.box.Text=value??"";}
  internal IEnumerable<string> Keys=>boxes.Keys;
  internal void Add(string key,string label){string val=d.s.Get(key);var box=new ComboBox{IsEditable=true,IsTextSearchEnabled=true,StaysOpenOnEdit=true,MinHeight=36,MaxDropDownHeight=290,Style=(Style)d.FindResource("catalogCombo327"),Margin=new Thickness(0,2,0,5)};AutomationProperties.SetName(box,Words.T(label)+(Words.English?", search models":"，可搜索模型目录"));boxes[key]=(box,label);var panel=new DockPanel();
    string title=Words.T(label);
    var find=WorkView.Command(WorkView.L("搜索或收藏模型","Find or favorite models")+" · "+title,"\uE721",null,"auxBtn",true);
    DockPanel.SetDock(find,Dock.Right);panel.Children.Add(find);panel.Children.Add(box);d.SettingRowR(label,panel);
    find.Click+=async(_,_)=>{
        try{
            if(!matching()){status.Text=WorkView.L("请先保存连接配置。","Save the connection settings first.");return;}
            if(ids.Length==0)await Fetch(false);
            if(!matching()||!panel.IsLoaded)return;
            var options=ids.Concat(d.Favorites082()).Append(Value(key)).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct().ToArray();
            var chosen=d.ChooseModel(options,Value(key),title);
            if(chosen!=null)Put(key,chosen);
            Set(ids);
        }catch(Exception ex){status.Text=Engine.Friendly082(ex);}
    };
    Populate(key,val);box.DropDownOpened+=async (o,k)=>{if(ids.Length==0&&!loading&&matching())await Fetch(false);};box.ToolTip=Words.English?(key=="chat"?"Choose a model or enter an exact model ID.":"Use the chat model or assign one for this task. Listing does not confirm compatibility."):key=="chat"?"从服务商返回的目录选择，也可输入准确的模型 ID。":"可跟随默认，也可按任务单独选择。目录不代表能力验证。";}
  void Populate(string key,string value){var box=boxes[key].box;var stars=d.Favorites082();IEnumerable<string> all=ids.OrderByDescending(stars.Contains);if(key!="chat")all=new[]{Same}.Concat(all);if(!string.IsNullOrWhiteSpace(value)&&value!=Same&&!all.Contains(value))all=new[]{value}.Concat(all);box.ItemsSource=all.Distinct().ToArray();string display=value==""&&key!="chat"?Same:value;box.SelectedItem=display;box.Text=display;}
  internal void Set(string[] results,string message=null){var values=boxes.Keys.ToDictionary(k=>k,Value);ids=results.Where(v=>!string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.Ordinal).ToArray();foreach(var kv in values)Populate(kv.Key,kv.Value);status.Text=message??(Words.English?$"{ids.Length} models · Type to filter":"服务商返回 "+ids.Length+" 个模型 · 输入名称定位");}
  async Task Fetch(bool refresh){if(loading)return;if(!matching()){status.Text=Words.English?"Save your changes before refreshing models.":"服务商或地址有未保存修改，请先保存本机配置。";return;}if(!refresh&&ids.Length>0)return;loading=true;var oldBase=d.s.Get("base");var oldProvider=d.s.Get("provider");status.Text=Words.English?"Loading models…":"正在读取服务商模型目录…";try{var list=await ProviderCheck.Probe(d.s,d.e.AI,"目录",d.jobs.Token);if(oldBase!=d.s.Get("base")||oldProvider!=d.s.Get("provider")||!matching())return;Set(list);d.DrawEvidence();}catch(Exception ex){status.Text=(ids.Length>0?(Words.English?"Kept previous catalog · ":"保留上次目录 · "):"")+Engine.Friendly082(ex);}finally{loading=false;}}
 }
}
