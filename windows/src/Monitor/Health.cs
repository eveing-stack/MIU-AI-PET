using System;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
namespace Miu {
 sealed class Health : IDisposable {
  volatile bool stop; readonly ManualResetEvent tick=new ManualResetEvent(false); readonly Thread worker;
  internal static volatile bool BlenderBusy;
  internal static volatile string SystemGpu="—",SystemCpu="—";
  internal volatile string Snapshot="CPU —     GPU —     内存 —     Codex 进程采样中…";
  [StructLayout(LayoutKind.Sequential)] struct Mem {public uint length,load;public ulong total,avail,pt,pv,vt,vv,ext;}
  [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Mem mem);
  [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
  [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhOpenQueryW(string src,IntPtr user,out IntPtr query);
  [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query,string path,IntPtr user,out IntPtr ctr);
  [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr q);
  [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhGetFormattedCounterArrayW(IntPtr c,uint fmt,ref uint size,out uint n,IntPtr b);
  [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr q);
  [StructLayout(LayoutKind.Sequential)] struct Counter {public IntPtr name;public uint state;public double value;}
  static double? Gpu(IntPtr ctr){if(ctr==IntPtr.Zero)return null;uint size=0,n;PdhGetFormattedCounterArrayW(ctr,0x200,ref size,out n,IntPtr.Zero);if(size==0||size>32*1024*1024)return null;var b=Marshal.AllocHGlobal((int)size);try{if(PdhGetFormattedCounterArrayW(ctr,0x200,ref size,out n,b)!=0)return null;var sums=new Dictionary<string,double>();int sz=Marshal.SizeOf(typeof(Counter));for(int i=0;i<n;i++){var x=(Counter)Marshal.PtrToStructure(IntPtr.Add(b,i*sz),typeof(Counter));if(x.state>1||x.value<0||double.IsNaN(x.value))continue;var s=Marshal.PtrToStringUni(x.name)??"";int j=s.IndexOf("luid_");if(j<0)continue;s=s.Substring(j);double old;sums.TryGetValue(s,out old);sums[s]=old+x.value;}return sums.Count>0?Math.Min(100,sums.Values.Max()):0;}finally{Marshal.FreeHGlobal(b);}}
  internal Health(){worker=new Thread(Run){IsBackground=true,Name="MIU metrics"};worker.Start();}
  void Run(){IntPtr q=IntPtr.Zero,ctr=IntPtr.Zero;try{if(PdhOpenQueryW(null,IntPtr.Zero,out q)==0&&PdhAddEnglishCounterW(q,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out ctr)==0)PdhCollectQueryData(q);else ctr=IntPtr.Zero;long i0=0,t0=0;var prev=new Dictionary<int,double>();var sw=Stopwatch.StartNew();double p0=0;
   while(!stop){var m=new Mem{length=(uint)Marshal.SizeOf(typeof(Mem))};double busiest=-1;string mem="—",cpu="—",gpu="—";if(GlobalMemoryStatusEx(ref m))mem=string.Format("{0:0.#}/{1:0.#} GB",(m.total-m.avail)/1073741824.0,m.total/1073741824.0);
    long i,k,u;if(GetSystemTimes(out i,out k,out u)){long t=k+u;if(t>t0&&t0!=0)cpu=Math.Max(0,Math.Min(100,100.0*(1-(i-i0)/(double)(t-t0)))).ToString("0")+"%";i0=i;t0=t;}
    if(ctr!=IntPtr.Zero&&PdhCollectQueryData(q)==0){var g=Gpu(ctr);if(g.HasValue){busiest=g.Value;gpu=g.Value.ToString("0")+"%";}}
    var next=new Dictionary<int,double>();double now=sw.Elapsed.TotalMilliseconds,delta=0;long rss=0;int count=0;bool blender=false;
    foreach(var p in Process.GetProcesses()){using(p)try{string processName=p.ProcessName;if(processName.Equals("blender",StringComparison.OrdinalIgnoreCase))blender=true;if(!processName.StartsWith("codex",StringComparison.OrdinalIgnoreCase))continue;rss+=p.WorkingSet64;double t=p.TotalProcessorTime.TotalMilliseconds,before;if(prev.TryGetValue(p.Id,out before)&&t>=before)delta+=t-before;next[p.Id]=t;count++;}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
    using(var p=Process.GetCurrentProcess()) Snapshot="CPU "+cpu+"     GPU "+gpu+"     内存 "+mem+"     Codex ×"+count+" · "+(p0==0?"—":(100*delta/Math.Max(1,now-p0)/Environment.ProcessorCount).ToString("0.0")+"% CPU")+" · "+(rss/1048576.0).ToString("0")+" MB     MIU "+(p.WorkingSet64/1048576.0).ToString("0")+" MB";
    SystemGpu=gpu;SystemCpu=cpu;BlenderBusy=blender&&(busiest>=65||busiest<0);
    prev=next;p0=now;tick.WaitOne(2300);}}catch(Exception){Snapshot="系统性能计数器暂不可用";}finally{if(q!=IntPtr.Zero)PdhCloseQuery(q);}}
  public void Dispose(){stop=true;tick.Set();worker.Join(1200);}
 }
}
