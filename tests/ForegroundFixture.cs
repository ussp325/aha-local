using System;
using System.Globalization;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using Aha;

// 可选 Windows 交互测试：只构建在专用临时文件夹，窗口明确标注 aha 测试。
// 测试程序自身成为前台，验证真实的进程文件名判断。不会查找或操作其他软件窗口。
public static class ForegroundFixture
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    static readonly StringBuilder report=new StringBuilder();
    static int result=1;
    static void Log(string text){report.AppendLine(text);}
    static void Assert(bool value,string name)
    {
        if(!value)throw new Exception(name);
        Log("[通过] "+name);
    }
    static async Task Check(Window win,TextBlock message)
    {
        string own=Path.GetFileName(typeof(ForegroundFixture).Assembly.Location);
        bool positive=own.Equals("StarRail.exe",StringComparison.OrdinalIgnoreCase);
        Log("aha 的自建测试窗口  "+own+"  "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
        Log("用极简窗口验证 Windows 前台 API，并非游戏实机测试。所有时段保存在独立内存。");
        IntPtr h=new WindowInteropHelper(win).Handle;
        win.Activate();await Task.Delay(400);
        if(GetForegroundWindow()!=h){Log("[未验证] 当前前台窗口已改变，不强制抢占焦点。");result=3;return;}
        Assert(Foreground.CurrentGate()==Gate.Open,"当前 Windows 会话可采样");
        Assert(Foreground.IsGame()==positive,positive?"恰好名为 StarRail.exe 的前台窗口识别成功":"同名启动器后缀未被误判");
        using(var store=new MemoryStore())
        using(var engine=new Recorder(store))
        using(var p=new WindowsProbe(engine,h))
        {
            await Task.Delay(2400);
            if(GetForegroundWindow()!=h){Log("[未验证] 测试期间切走了窗口。");result=3;return;}
            if(!positive)
            {
                Assert(engine.Get().Live==null && engine.Get().Data.Periods.Count==0,"保持前台 2.4 秒，启动器累计 0 秒");
                result=0;return;
            }
            var current=engine.Get().Live;
            Assert(current!=null&&current.B-current.A>=1,"真实一秒采样计时，前台不操作仍计入");
            message.Text="aha · 测试最小化与恢复";
            win.WindowState=WindowState.Minimized;await Task.Delay(1600);
            Assert(!Foreground.IsGame()&&engine.Get().Live==null && engine.Get().Data.Periods.Count==1,"最小化后停止计时并入账");
            long cut=engine.Get().Data.Periods.First().B;
            await Task.Delay(1200);
            Assert(engine.Get().Data.Periods.First().B==cut && engine.Get().Live==null,"保持最小化不增长");
            win.WindowState=WindowState.Normal;win.Activate();await Task.Delay(2400);
            if(GetForegroundWindow()!=h){Log("[未验证] 用户正在使用其他窗口，不抢占焦点。");result=3;return;}
            engine.Pause(true);
            Assert(engine.Get().Data.Periods.Count==2 && engine.Get().Data.Periods[1].A>cut,"重新切入开始第二段，中间间隔不计");
        }
        result=0;
    }
    [STAThread] public static int Main(string[] args)
    {
        var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var msg=new TextBlock{Text="aha · 正在验证前台计时（非游戏）",VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,FontSize=15};
        var w=new Window{Title="aha · 临时测试窗口",WindowStartupLocation=WindowStartupLocation.CenterScreen,Width=345,Height=116,ResizeMode=ResizeMode.NoResize,Content=msg,ShowInTaskbar=true};
        w.ContentRendered+=async (s,e)=>{
            try{await Check(w,msg);}
            catch(Exception ex){Log("[失败] "+ex.Message);result=1;}
            finally{a.Shutdown();}
        };
        w.Closed+=(s,e)=>{if(!a.Dispatcher.HasShutdownStarted && result!=0)a.Shutdown();};
        a.Run(w);
        File.WriteAllText(args[0],report.ToString(),new UTF8Encoding(true));return result;
    }
}

