using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;
sealed partial class Desk
{
    internal async Task QuickConnect326(Func<string[],string> choose,Action<string> saveModel,CancellationToken ct,Action<string> progress){string baseId=e.AI.Base().AbsoluteUri,provider=s.Get("provider"),proto=s.Get("api");void Check(){ct.ThrowIfCancellationRequested();if(e.AI.Base().AbsoluteUri!=baseId||provider!=s.Get("provider")||proto!=s.Get("api"))throw new OperationCanceledException("连接配置已变化。");}
        progress("读取模型目录…");string[] list=Array.Empty<string>();try{list=await ProviderCheck.Probe(s,e.AI,"目录",ct);}catch(System.IO.IOException)when(!string.IsNullOrWhiteSpace(s.Model("chat"))){/* Some providers expose inference only. */}Check();if(string.IsNullOrWhiteSpace(s.Model("chat"))){if(list.Length==0)throw new InvalidOperationException("未发现模型，请手动填写日常聊天模型。");var model=list.Length==1?list[0]:choose(list);if(string.IsNullOrWhiteSpace(model))throw new OperationCanceledException("未选择模型。");Check();saveModel(model);}var models=new[]{s.Model("chat"),s.Model("vision"),s.Model("tools")};foreach(var what in new[]{"聊天","图像","工具"}){Check();if(!models.SequenceEqual(new[]{s.Model("chat"),s.Model("vision"),s.Model("tools")}))throw new OperationCanceledException("模型已变化。");progress("验证"+what+"…");try{await ProviderCheck.Probe(s,e.AI,what,ct);}catch(System.IO.IOException){/* Independent capabilities may be unsupported. */}}progress("验证结束，请查看各项实际结果。");}
}
