using System;
using System.Linq;
using System.Text.Json.Nodes;
using static Miu.WorkView;

namespace Miu;

internal sealed record ToolMenu(string Id,int Group,string Chinese,string English,params string[] Fields) {
    internal string Name=>L(Chinese,English);
    internal bool NeedsWindow=>Group==1||Group==2&&!Id.StartsWith("clipboard_");
    internal static readonly ToolMenu[] All={
        new("active_window",0,"查看当前窗口","Identify the active window"),
        new("windows",0,"列出打开的窗口","List open windows"),
        new("launch",0,"打开应用","Launch an app","app"),
        new("open_url",0,"用独立浏览器打开网址","Open a website in a separate profile","url"),
        new("system",0,"查看电脑配置","View system information"),
        new("disk",0,"查看磁盘剩余空间","Check free disk space"),
        new("processes",0,"查看正在运行的程序","List running processes"),
        new("codex_status",0,"查看 Codex 状态","Check Codex status"),
        new("powershell_info",0,"查看 PowerShell 版本","Check PowerShell version"),
        new("focus",1,"切换到这个窗口","Bring the window to the front"),
        new("minimize",1,"最小化窗口","Minimize the window"),
        new("maximize",1,"最大化窗口","Maximize the window"),
        new("restore",1,"还原窗口","Restore the window"),
        new("move_window",1,"移动窗口并调整大小","Move and resize the window","x","y","width","height"),
        new("controls",1,"查看窗口内的按钮和输入框","List buttons and input fields"),
        new("invoke_control",1,"按编号触发按钮","Activate a button by its ID","id"),
        new("close",1,"关闭窗口","Close the window"),
        new("click",2,"单击指定位置","Click at a point","x","y"),
        new("double_click",2,"双击指定位置","Double-click at a point","x","y"),
        new("move_mouse",2,"移动鼠标","Move the pointer","x","y"),
        new("drag",2,"按住鼠标拖动","Drag between two points","x","y","toX","toY"),
        new("scroll",2,"滚动鼠标滚轮","Scroll the mouse wheel","x","y","delta"),
        new("type",2,"在窗口中输入文字","Type text in the window","text"),
        new("shortcut",2,"按下快捷键","Press a shortcut","keys"),
        new("clipboard_read",2,"查看剪贴板文字","Read clipboard text"),
        new("clipboard_write",2,"将文字复制到剪贴板","Copy text to the clipboard","text"),
        new("file_search",3,"按条件查找文件","Search for files","name","extensions","minBytes","modifiedSince","createdSince"),
        new("file_size",3,"统计文件数量和大小","Measure file count and size","name","extensions","minBytes","modifiedSince","createdSince"),
        new("file_duplicates",3,"查找重复文件","Find duplicate files"),
        new("file_read",3,"读取文件内容","Read a file","path"),
        new("file_hash",3,"计算文件校验值","Calculate a file checksum","path"),
        new("open_folder",3,"打开已选文件夹","Open the selected folder"),
        new("open_file",3,"打开文件","Open a file","path"),
        new("file_copy",3,"复制文件","Copy a file","path","to"),
        new("file_move",3,"移动文件","Move a file","path","to"),
        new("file_rename",3,"重命名文件","Rename a file","path","to"),
        new("file_trash",3,"将文件移入回收站","Move a file to the Recycle Bin","path")
    };
    internal static string Display(string id)=>All.FirstOrDefault(t=>t.Id==id)?.Name??id;
    internal string Hint=>Id switch {
        "active_window"=>L("查看当前正在使用的应用和窗口标题。","See which app and window currently have focus."),
        "launch"=>L("选择一个应用。已打开的应用会尝试切换到前台。","Choose an app. MIU will switch to it if it is already open."),
        "open_url"=>L("使用单独的 Edge 或 Chrome 资料访问网页。","Open the page in a separate Edge or Chrome profile."),
        "invoke_control"=>L("先用「查看窗口内的按钮和输入框」找到按钮编号。","Find the button ID with “List buttons and input fields” first."),
        "file_size" or "file_search"=>L("条件可以留空，默认查找所选文件夹和子文件夹。","Leave filters empty to include all eligible files and subfolders."),
        "file_trash"=>L("请核对文件名。执行后会移入 Windows 回收站。","Check the file name. This moves the file to the Windows Recycle Bin."),
        "scroll"=>L("填写屏幕像素坐标。滚动量为正向上，负值向下。","Use screen pixels. Positive scrolls up, negative scrolls down."),
        "move_window"=>L("用屏幕像素设置窗口左上角和尺寸。","Set the top-left corner and size in screen pixels."),
        "clipboard_write"=>L("这会替换剪贴板中的现有内容。","This replaces the current clipboard contents."),
        "clipboard_read"=>L("仅显示当前剪贴板里的文字。","Show the text currently on the clipboard."),
        "close"=>L("请先保存工作，目标应用可能提示确认。","Save your work first. The app may ask for confirmation."),
        _ when Group==3=>L("仅在所选文件夹内操作。文件名可以包含子文件夹。","Enter a path inside the chosen folder, including subfolders if needed."),
        _ when Group==2&&Fields.Contains("x")=>L("按屏幕像素填写位置，坐标必须在已绑定窗口内。","Use screen pixels. All points must be inside the linked window."),
        _ when NeedsWindow=>L("只对已绑定的窗口生效。","Applies only to the linked window."),
        _=>L("仅读取本机信息，无需填写参数。","Read-only. No extra details needed.")
    };
    internal static string FieldName(string id)=>id switch {
        "app"=>L("应用","App"),"url"=>L("网页地址","Web address"),"path"=>L("文件名或相对路径","File name or relative path"),
        "to"=>L("目标路径（含文件名）","Destination including file name"),"name"=>L("文件名包含","Name contains"),
        "extensions"=>L("文件类型","File types"),"minBytes"=>L("最小字节数","Minimum bytes"),
        "modifiedSince"=>L("修改日期不早于","Modified on or after"),"createdSince"=>L("创建日期不早于","Created on or after"),
        "keys"=>L("快捷键","Shortcut"),"id"=>L("按钮编号","Button ID"),"text"=>L("输入文字","Text"),
        "x"=>L("横坐标 X","X position"),"y"=>L("纵坐标 Y","Y position"),"toX"=>L("终点 X","End X"),"toY"=>L("终点 Y","End Y"),
        "width"=>L("宽度","Width"),"height"=>L("高度","Height"),"delta"=>L("滚动量","Scroll amount"),_=>id
    };
    internal static string Details(JsonObject values)=>string.Join("\n",values.Select(pair=>FieldName(pair.Key)+"   "+pair.Value));
}
