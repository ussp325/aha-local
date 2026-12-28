using System;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Globalization;
using System.Linq;

[assembly: AssemblyTitle("aha")]
[assembly: AssemblyDescription("双端游玩时长统计 · 离线版")]
[assembly: AssemblyProduct("aha Local")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]
[assembly: ComVisible(false)]

namespace Aha
{
    public static class Program
    {
        public static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"aha-LocalClock");}}
        [STAThread]
        public static int Main(string[] args)
        {
            Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
            Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("zh-CN");
            bool demo=args.Any(a=>String.Equals(a,"--demo",StringComparison.OrdinalIgnoreCase));
            string key=@"Local\aha.LocalClock.v1"+(demo?".demo":"");
            bool first;
            using(var single=new Mutex(true,key,out first))
            using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset,key+".show"))
            {
                if(!first){restore.Set();return 0;}
                IStore store=null;Recorder engine=null;RegisteredWaitHandle waiter=null;
                try
                {
                    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                    UI.Init();
                    store=demo?(IStore)new MemoryStore{Data=DemoData.Create(TimeZoneInfo.Local)}:new LocalStore(Folder);
                    engine=new Recorder(store);
                    var main=new Dashboard(engine,demo,demo?null:Folder,true);
                    app.MainWindow=main;
                    waiter=ThreadPool.RegisterWaitForSingleObject(restore,(obj,expired)=>{
                        if(!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(new Action(main.RestoreWindow));
                    },null,Timeout.Infinite,false);
                    return app.Run(main);
                }
                catch(Exception ex)
                {
                    MessageBox.Show("aha 未能继续运行。\n"+ex.Message+(demo?"":"\n\n数据目录："+Folder),"aha",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return 1;
                }
                finally
                {
                    if(waiter!=null)waiter.Unregister(null);
                    try{if(engine!=null)engine.Dispose();else if(store!=null)store.Dispose();}
                    catch(Exception ex){MessageBox.Show("请保留 running.json，重新打开后可尝试恢复。\n"+ex.Message,"aha · 写入失败");}
                    single.ReleaseMutex();
                }
            }
        }
    }
}
