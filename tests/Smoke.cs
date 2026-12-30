using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Input;
using System.Diagnostics;
using Aha;

namespace AhaSmoke
{
    // 仅使用自己创建的 WPF 窗口、临时目录和测试数据。不会读写正式数据。
    public static class Smoke
    {
        static string folder;
        static readonly StringBuilder log=new StringBuilder();
        static int code,passed;
        static void Record(string text){Console.WriteLine(text);log.AppendLine(text);}
        static void Pass(string text,bool ok)
        {
            if(!ok)throw new Exception(text);passed++;Record("[通过] "+text);
        }
        static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));}
        // 仅向本测试自己创建的 HWND 查询鼠标命中，不移动用户的指针，不点击其他窗口。
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wParam,IntPtr lParam);
        static int Hit(Window win,FrameworkElement target,double x=-1,double y=-1)
        {
            Point p=target.PointToScreen(new Point(x<0?target.ActualWidth/2:x,y<0?target.ActualHeight/2:y));
            int packed=unchecked((((int)Math.Round(p.Y))<<16)|((int)Math.Round(p.X)&0xffff));
            return SendMessage(new System.Windows.Interop.WindowInteropHelper(win).Handle,0x84,IntPtr.Zero,new IntPtr(packed)).ToInt32();
        }
        static void Offscreen(Window win)
        {
            win.WindowStartupLocation=WindowStartupLocation.Manual;win.ShowActivated=false;win.Left=-20000;win.Top=-20000;win.ShowInTaskbar=false;
        }
        // 整个集成测试使用模拟清单，实际联网复核在 test-online.cmd 中单独运行。
        sealed class SampleFeed:IArtTransport
        {
            public volatile int Edition,Checks;
            public byte[] Get(string url,int max,CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                if(url==ArtFeed.Endpoint)
                {
                    ++Checks;
                    string[] files=Edition==0?new[]{"film.jpg"}:new[]{"snow.jpg","trailblazer.jpg","film.jpg","ellen.jpg"};
                    var entries=files.Select(s=>"{\"background\":{\"url\":\"https://launcher-webstatic.mihoyo.com/launcher-public/test/"+s+"\"}}");
                    return Encoding.UTF8.GetBytes("{\"retcode\":0,\"data\":{\"game_info_list\":[{\"game\":{\"biz\":\"hkrpg_cn\"},\"backgrounds\":["+String.Join(",",entries)+"]}]}}");
                }
                using(var stream=UI.Resource(new Uri(url).Segments.Last()))
                using(var buffer=new MemoryStream()){stream.CopyTo(buffer);return buffer.ToArray();}
            }
        }
        static readonly SampleFeed feed=new SampleFeed();
        static async Task Idle(ArtRefresh art)
        {
            for(int i=0;i<150&&art.Busy;i++)await Task.Delay(50);
            if(art.Busy)throw new TimeoutException("模拟图库未完成");
        }
        static async Task Check(Recorder recorder,Dashboard dash)
        {
            await Task.Delay(850);
            Pass("实际 WPF 主窗口已创建，Win32 会话通知已注册",dash.IsLoaded&&dash.ActiveProbe!=null&&dash.ActiveProbe.HasNotifications);
            await Idle(dash.Artwork);
            Pass("窗口启动自动取得模拟清单，图库变成一张，首页仍为经典图",feed.Checks==1&&dash.Artwork.LastSuccess.HasValue&&dash.CurrentPictureCount==1&&dash.BackgroundIndex==0);
            Record("当前会话状态  "+Foreground.CurrentGate());
            Pass("真实窗口的拖动区与边缘分别命中标题和缩放区域",Hit(dash,dash.Shell,dash.Shell.ActualWidth*.60,20)==2&&Hit(dash,dash.Shell,2,190)==10);
            Pass("暂停、最小化、最大化、关闭和原图键可接收点击",new[]{"Pause","Tray","Maximize","Exit","Zen"}.All(n=>Hit(dash,dash.Shell.Btn(n))==1));
            Pass("实际窗口默认显示简洁首页，统计面板不参与显示",dash.Home.V<Grid>("Summary").IsVisible&&!dash.StatsExpanded&&!dash.Home.V<Grid>("Dock").IsVisible&&!dash.Home.V<Grid>("Chart").IsVisible);
            Pass("横向导航、图库、简洁时长、连续登录、展开与导入按钮可点击",
                new[]{"HomeTab","CalendarTab","DetailTab","ReviewTab","GuideTab","QuickGallery"}.All(n=>Hit(dash,dash.Shell.Btn(n))==1)&&
                new[]{"BriefDetails","BriefCalendar","ExpandStats","BriefImport"}.All(n=>Hit(dash,dash.Home.Btn(n))==1));
            var scope=dash.Home.V<ComboBox>("ScopePicker");
            scope.IsDropDownOpen=true;await Task.Delay(120);
            var scopePopup=(System.Windows.Controls.Primitives.Popup)scope.Template.FindName("PART_Popup",scope);
            Pass("首页时间范围菜单实际打开，4 个项目均已生成并可用",scopePopup.IsOpen&&
                Enumerable.Range(0,4).All(k=>((ComboBoxItem)scope.ItemContainerGenerator.ContainerFromIndex(k)).IsVisible));
            scope.SelectedIndex=3;scope.IsDropDownOpen=false;
            Click(dash.Home.Btn("BriefDetails"));await Task.Delay(40);
            Pass("累计数字可直达全部历史，图库图标只在总览显示",dash.List.IsVisible&&dash.List.V<ComboBox>("Range").SelectedIndex==0&&!dash.Shell.Btn("QuickGallery").IsVisible);
            Click(dash.Shell.Btn("HomeTab"));scope.SelectedIndex=0;
            Click(dash.Home.Btn("BriefCalendar"));await Task.Delay(50);
            Pass("连续登录可进入同一天的完整日历",dash.CalendarView.IsVisible&&dash.ChosenDay==dash.Logins.Today);
            Click(dash.Shell.Btn("HomeTab"));Click(dash.Home.Btn("ExpandStats"));await Task.Delay(65);
            Pass("展开后可单击上下张、图库、导入、补录、时段、收起",dash.StatsExpanded&&dash.Home.V<Grid>("Chart").IsVisible&&
                new[]{"PrevCover","Wallpaper","NextCover","HomeImport","HomeAdd","TimeDetails","FoldStats"}.All(n=>Hit(dash,dash.Home.Btn(n))==1));
            Click(dash.Home.Btn("MiniKey"));
            Action esc=()=>dash.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(dash),Environment.TickCount,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});
            esc();
            Pass("小月历中按 Esc 先返回展开面板",dash.StatsExpanded&&!dash.Home.V<Grid>("MiniPage").IsVisible&&dash.Home.Btn("MiniKey").IsVisible);
            esc();await Task.Delay(65);
            Pass("展开面板中按 Esc 恢复简洁视图",!dash.StatsExpanded&&dash.Home.Btn("ExpandStats").IsVisible&&!dash.Home.Btn("HomeAdd").IsVisible);
            Click(dash.Shell.Btn("Zen"));await Task.Delay(100);
            Pass("原图模式的返回键可点击",Hit(dash,dash.Shell.Btn("LeaveZen"))==1&&dash.Shell.Btn("LeaveZen").IsVisible);
            Click(dash.Shell.Btn("LeaveZen"));
            var probe=dash.ActiveProbe;
            probe.OnSignal(0x2b1,7);probe.Poll(null);
            Pass("模拟 WTS_SESSION_LOCK 触发状态阻断",recorder.Get().State==Gate.Locked);
            probe.OnSignal(0x2b1,8);
            Pass("模拟 WTS_SESSION_UNLOCK 清除锁定状态",recorder.Get().State==Gate.Open);
            probe.OnSignal(0x218,4);probe.Poll(null);
            Pass("模拟 PBT_APMSUSPEND 切断采样",recorder.Get().State==Gate.Sleeping);
            probe.OnSignal(0x218,18);
            Pass("模拟 PBT_APMRESUMEAUTOMATIC 恢复状态",recorder.Get().State==Gate.Open);
            probe.OnSignal(0x2b1,4);probe.Poll(null);
            Pass("模拟远程会话断开，暂停计时",recorder.Get().State==Gate.Disconnected);
            probe.OnSignal(0x2b1,3);
            Click(dash.Shell.Btn("Pause"));Pass("主窗口暂停按钮与监测器联动",recorder.Get().Paused);
            Click(dash.Shell.Btn("Tray"));await Task.Delay(350);
            Pass("最小化隐藏窗口，计时组件未销毁",!dash.IsVisible&&dash.ActiveProbe!=null);
            dash.RestoreWindow();await Task.Delay(150);
            Pass("托盘还原路径重新显示窗口",dash.IsVisible&&dash.WindowState!=WindowState.Minimized);
            var picker=dash.CreateCoverDialog();Offscreen(picker);
            picker.ContentRendered+=(s,e)=>{
                var panel=(FrameworkElement)picker.Content;
                var buttons=panel.V<System.Windows.Controls.Primitives.UniformGrid>("Current");
                Click((Button)buttons.Children[1]);
            };
            Pass("真实壁纸选择器切换到第一张当期图并在临时目录单独保存",picker.ShowDialog()==true&&dash.BackgroundIndex==1&&new Covers(folder).Index==1);
            var gallery=dash.CreateCoverDialog();Offscreen(gallery);gallery.Show();await Task.Delay(120);
            var surface=(FrameworkElement)gallery.Content;
            var auto=surface.V<CheckBox>("Auto");
            var check=surface.Btn("Check");
            var thumbs=surface.V<System.Windows.Controls.Primitives.UniformGrid>("Current");
            Pass("图库打开后可用，缩略图包含默认图和模拟当期图",auto.IsChecked==true&&auto.IsEnabled&&check.IsEnabled&&thumbs.Children.Count==2);
            auto.IsChecked=false;auto.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent,auto));
            Pass("关闭自动更新会写入隔离设置，已有图片保留",!dash.Artwork.Automatic&&!new ArtStore(folder).Automatic&&thumbs.Children.Count==2);
            feed.Edition=1;var prior=dash.Artwork.Pack;
            Click(check);
            Pass("点击检查后显示检查中，按钮暂时锁定",dash.Artwork.Busy&&!check.IsEnabled);
            await Idle(dash.Artwork);
            Pass("模拟新增到四张，打开的图库、当前图和选择器立即同步",dash.CurrentPictureCount==4&&thumbs.Children.Count==5&&
                 dash.Artwork.Pack!=prior&&dash.Artwork.Pack.Urls[0].EndsWith("snow.jpg")&&dash.BackgroundIndex==1&&
                 dash.Home.Txt("PictureName").Text=="本期主视觉"&&surface.Txt("Count").Text.Contains("4 张"));
            Pass("手动检查结束，未自行开启自动更新",check.IsEnabled&&!dash.Artwork.Automatic&&feed.Checks==2);
            auto.IsChecked=true;auto.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent,auto));await Idle(dash.Artwork);
            Pass("重新开关自动更新立即检查，记录开启状态",feed.Checks==3&&new ArtStore(folder).Automatic&&dash.Artwork.Automatic);
            gallery.Close();
            Pass("图库更新后简洁页的图标提示同步当前图名",dash.Shell.Btn("QuickGallery").ToolTip.ToString().Contains("本期主视觉"));
            Click(dash.Home.Btn("ExpandStats"));
            Click(dash.Home.Btn("PrevCover"));Click(dash.Home.Btn("PrevCover"));
            Pass("首页上一张可以从经典图切换到第四张当期图",dash.BackgroundIndex==7&&dash.BackgroundTitle=="本期插画 03");
            Click(dash.Home.Btn("NextCover"));Click(dash.Home.Btn("NextCover"));
            Click(dash.Shell.Btn("CalendarTab"));
            Pass("真实窗口切换到完整登录日历",dash.CalendarView.IsVisible);
            Click(dash.Shell.Btn("HomeTab"));
            Pass("从其他页面回到总览时自动收起统计，背景选择不丢失",dash.Home.IsVisible&&!dash.StatsExpanded&&dash.Home.Btn("BriefDetails").IsVisible&&dash.BackgroundIndex==1);
            long reset=Clock.ReadLocal("2026-06-01 04:00",TimeZoneInfo.Local);
            long fake=reset-1;
            using(var gameClock=new Recorder(new MemoryStore()))
            {
                gameClock.Edit(d=>d.Periods.Add(new Period(false,reset-100,reset-1,"计时")));
                var overview=new Dashboard(gameClock,false,null,false,()=>fake);
                Offscreen(overview);overview.Show();await Task.Delay(140);
                Pass("03:59:59 首页与趋势均指向 5 月 31 日",overview.Home.Txt("Total").Text=="00:01:39"&&overview.Home.Txt("ScopeInfo").Text.Contains("5 月 31 日")&&overview.TrendEnd.Day==31);
                Pass("03:59:59 简洁页显示 99 秒、连续 1 天和今日星标",overview.Home.Txt("BriefTime").Text=="00:01:39"&&overview.Home.Txt("BriefRun").Text=="1"&&
                    overview.Home.V<System.Windows.Shapes.Path>("BriefStar").IsVisible);
                fake=reset;overview.Refresh(false);await Task.Delay(65);
                Pass("04:00 简洁页自动归零，保留截至昨日的连续天数，收起今日星标",overview.Home.Txt("BriefTime").Text=="00:00:00"&&
                    overview.Home.Txt("BriefRun").Text=="1"&&!overview.Home.V<System.Windows.Shapes.Path>("BriefStar").IsVisible&&!overview.StatsExpanded);
                Pass("04:00 首页与趋势无操作切到 6 月 1 日，今日归零，七天总数保留",overview.Home.Txt("Total").Text=="00:00:00"&&overview.TrendEnd.Day==1&&overview.TrendTotal==99);
                overview.SelectScope(1);Pass("周一 04:00 首页本周清零",overview.Home.Txt("Total").Text=="00:00:00");
                overview.SelectScope(2);Pass("月初 04:00 首页本月清零",overview.Home.Txt("Total").Text=="00:00:00");
                overview.SelectScope(3);Pass("同一时刻累计维持不变",overview.Home.Txt("Total").Text=="00:01:39");
                Click(overview.Home.Btn("ExpandStats"));overview.SelectScope(3);Click(overview.Home.Btn("FoldStats"));await Task.Delay(70);
                Pass("模拟日界之后切到累计再收起，简洁页同步 99 秒",overview.Home.Txt("BriefTime").Text=="00:01:39"&&overview.Home.V<ComboBox>("ScopePicker").SelectedIndex==3);
                fake=reset-1;overview.SelectScope(0);Click(overview.Home.Btn("BriefDetails"));
                Pass("03:59:59 今日明细含 99 秒",overview.CurrentCsv().Contains(",99,00:01:39,"));
                fake=reset;overview.Refresh(false);
                Pass("04:00 已打开的今日筛选与导出同步跨日",overview.List.V<DataGrid>("Rows").Items.Count==0&&!overview.CurrentCsv().Contains(",99,"));
                overview.Close();
            }
            fake=reset-1;
            using(var samples=new Recorder(new MemoryStore()))
            {
                samples.Edit(d=>d.Periods.Add(new Period(false,reset-900,reset-100,"隔离测试")));
                var clockView=new Dashboard(samples,false,null,false,()=>fake);
                Offscreen(clockView);clockView.Show();clockView.Navigate(4);
                await Task.Delay(100);
                Pass("模拟时钟 03:59:59，界面仍在 5 月 31 日，距刷新 1 秒",clockView.Logins.Today==new DateTime(2026,5,31)&&
                     clockView.FullGrid.Count==31&&clockView.CalendarView.Txt("Countdown").Text.EndsWith("00:00:01"));
                fake=reset;clockView.Refresh(false);
                Pass("同一可见窗口无游戏采样或用户切页，04:00 自动切到 6 月 1 日，昨日连续仍保留",
                    clockView.Logins.Today==new DateTime(2026,6,1)&&clockView.FullGrid.Count==30&&!clockView.Logins.PlayedToday&&clockView.Logins.Streak==1&&clockView.ChosenDay==new DateTime(2026,6,1));
                fake=reset+1;clockView.Refresh(false);
                Pass("主窗口一秒刷新路径更新次日倒计时",clockView.CalendarView.Txt("Countdown").Text.EndsWith("23:59:59"));
                fake=reset+86400;clockView.Refresh(false);
                Pass("完整一天没登录，下一次 04:00 当前连续清零，历史最长保留",clockView.Logins.Streak==0&&clockView.Logins.Longest==1);
                fake=reset+86460;
                samples.Edit(d=>d.Periods.Add(new Period(true,reset+300,reset+600,"后补手机")));
                samples.Edit(d=>d.Periods.Add(new Period(false,reset+86400,reset+86450,"模拟前台")));
                clockView.Refresh(false);
                Pass("后补前一日手机记录，当前窗口连续数字更新为 3 天",clockView.Logins.Streak==3&&clockView.CalendarView.Txt("Streak").Text=="3");
                Click(clockView.CalendarView.Btn("Details"));
                var dp=clockView.List.V<DatePicker>("Day");dp.IsDropDownOpen=true;await Task.Delay(120);
                var popup=(System.Windows.Controls.Primitives.Popup)dp.Template.FindName("PART_Popup",dp);
                Pass("深色日期选择器实际展开",popup!=null&&popup.IsOpen);
                dp.IsDropDownOpen=false;
                dp.SelectedDate=new DateTime(2026,6,1);clockView.Refresh(false);
                Pass("日期选择器改为前一天后，时段列表更新到手机 5 分钟",clockView.CurrentCsv().Contains(",300,00:05:00,"));
                clockView.Close();
            }
            var test=Path.Combine(folder,"StarRail.txt");
            const string Txt="1,2026-06-15 20:40:00+08:00\r\n0,2026-06-15 21:10:00+08:00\r\n";
            File.WriteAllText(test,Txt,new UTF8Encoding(false));
            for(int i=0;i<2;i++)
            {
                var box=new ImportBox(dash,recorder.Get().Data,p=>recorder.Edit(d=>p.Apply(d,Clock.Now)));
                Offscreen(box);box.LoadPath(test);
                int expected=i==0?2:0;
                Pass("同一文本第 "+(i+1)+" 次文件预览新增 "+expected+" 条",box.Plan.Add.Count==expected);
                box.ContentRendered+=(s,e)=>Click(box.View.Btn("Apply"));
                Pass("真实导入对话框确认成功 "+(i+1),box.ShowDialog()==true);
            }
            var local=recorder.Get().Data;
            Pass("原文件保持原样，导入后只有 2 条有效事件",Txt==File.ReadAllText(test)&&new FileInfo(test).Length==Encoding.UTF8.GetByteCount(Txt)&&local.Events.Count==2);
            var manual=new EditBox(dash,dash.Zone,dash.Now,12,null,p=>recorder.Edit(d=>d.Periods.Add(p)));
            Offscreen(manual);manual.View.V<TextBox>("Start").Text="2026-06-15 20:00:00+08:00";
            manual.View.V<TextBox>("Stop").Text="2026-06-15 21:00:00+08:00";
            manual.ContentRendered+=(s,e)=>Click(manual.View.Btn("Save"));
            Pass("真实补录对话框保存成功",manual.ShowDialog()==true);
            dash.Navigate(1);dash.SwitchList(1);
            Pass("可视化明细导出含 70 分钟去重总计",new Timeline(new Book(recorder.Get().Data).Items).Query(new Span(long.MinValue,long.MaxValue)).Total==4200 && dash.CurrentCsv().Contains("合计秒数"));
            var exportPath=Path.Combine(folder,"daily.csv");Exporter.Save(exportPath,dash.CurrentCsv());
            Pass("CSV 已按界面选择写入独立目录",File.ReadAllText(exportPath).Contains("游戏日（本地 04:00 起）"));
            Click(dash.Shell.Btn("Pause"));Pass("恢复按钮重新计时",!recorder.Get().Paused);
            Click(dash.Shell.Btn("Exit"));Pass("明确退出按钮释放主界面",!dash.IsVisible);
        }
        static void CrashWriter(string path)
        {
            var store=new LocalStore(path);
            var rec=new Recorder(store);
            for(int i=0;i<=7;i++)rec.Sample(1781524800000L+i*1000L,i*1000L,true,Gate.Open);
            Environment.Exit(7); // 故意跳过 Dispose 和 UI 退出逻辑
        }
        [STAThread] public static int Main(string[] args)
        {
            Console.OutputEncoding=new UTF8Encoding(false);
            if(args.Length==2 && args[0]=="--writer"){CrashWriter(args[1]);return 7;}
            Thread.CurrentThread.CurrentCulture=Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
            var root=Path.GetTempPath();folder=Path.Combine(root,"aha-smoke-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Record("aha · Windows 窗口集成验收  "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
                Record("WPF 窗口在屏幕外测试。锁屏、远程断开和休眠为模拟消息，不执行系统操作。");
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                UI.Init();
                using(var recorder=new Recorder(new LocalStore(folder)))
                {
                    var dash=new Dashboard(recorder,false,folder,true,null,feed);Offscreen(dash);
                    app.Startup+=async (s,e)=>{
                        try{dash.Show();await Check(recorder,dash);}
                        catch(Exception err){code=1;Record("[失败] "+err);}
                        finally{app.Shutdown();}
                    };
                    app.Run();
                }
                if(code!=0)return code;
                using(var read=new Recorder(new LocalStore(folder)))
                {
                    Pass("实际关窗后重新打开历史文件：2 事件、1 电脑段、总计 4200 秒",read.Get().Data.Events.Count==2&&read.Get().Data.Periods.Count==1&&
                        new Timeline(new Book(read.Get().Data).Items).Query(new Span(long.MinValue,long.MaxValue)).Total==4200);
                }
                string extra=Path.Combine(folder,"abrupt");
                var info=new ProcessStartInfo(typeof(Smoke).Assembly.Location,"--writer \""+extra+"\""){UseShellExecute=false,CreateNoWindow=true};
                using(var p=Process.Start(info))
                {Pass("独立写入子进程跳过正常关闭，留下最后一笔采样",p.WaitForExit(15000)&&p.ExitCode==7&&File.Exists(Path.Combine(extra,"running.json")));}
                using(var recovered=new Recorder(new LocalStore(extra)))
                {
                    var v=recovered.Get().Data.Periods.Single();
                    Pass("子进程退出后重开，恢复到第 7 秒，未延长到重启时刻",recovered.Recovered&&v.B-v.A==7);
                }
                Record("窗口与存储集成验证通过 "+passed+" 项。");
            }
            catch(Exception ex){Record("[失败] "+ex);code=1;}
            finally
            {
                File.WriteAllText(args.Length>0?args[0]:"smoke-results.txt",log.ToString(),new UTF8Encoding(true));
                if(Path.GetDirectoryName(folder).TrimEnd('\\')==root.TrimEnd('\\') && Path.GetFileName(folder).StartsWith("aha-smoke-"))
                    Directory.Delete(folder,true);
            }
            return code;
        }
    }
}
