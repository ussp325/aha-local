using Aha;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;
using System.Threading;

namespace AhaViews
{
    public static class Views
    {
        static string folder;
        static readonly StringBuilder log=new StringBuilder();
        static int count;
        static void Pass(string label,bool value)
        {
            if(!value)throw new Exception("界面验证失败 "+label);
            count++;string text="[通过] "+label;log.AppendLine(text);Console.WriteLine(text);
        }
        static void Flush()
        {
            Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
        }
        static void Render(Window win,string name,int width,int height)
        {
            var visual=(FrameworkElement)win.Content;
            Size desired=new Size(width,height);
            for(int k=0;k<2;k++){visual.Measure(desired);visual.Arrange(new Rect(desired));visual.UpdateLayout();Flush();}
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            image.Render(visual);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));
            using(var s=File.Create(Path.Combine(folder,name+".png")))enc.Save(s);
        }
        static void Click(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));}
        static bool Contained(FrameworkElement part,FrameworkElement parent)
        {
            var r=part.TransformToAncestor(parent).TransformBounds(new Rect(0,0,part.ActualWidth,part.ActualHeight));
            return r.Width>=9 && r.Height>=9 && r.Left>=-1 && r.Top>=-1 && r.Right<=parent.ActualWidth+1 && r.Bottom<=parent.ActualHeight+1;
        }
        static Rect Bounds(FrameworkElement part,FrameworkElement parent)
        {
            return part.TransformToAncestor(parent).TransformBounds(new Rect(0,0,part.ActualWidth,part.ActualHeight));
        }
        static bool CompactFits(Dashboard dash)
        {
            FrameworkElement brief=dash.Home.V<Grid>("Summary");
            var nodes=new FrameworkElement[]{dash.Home.V<ComboBox>("ScopePicker"),dash.Home.Btn("BriefDetails"),
                dash.Home.Btn("BriefCalendar"),dash.Home.Btn("ExpandStats"),dash.Home.Btn("BriefImport"),dash.Home.Txt("BriefPhone")};
            return !dash.StatsExpanded&&brief.Visibility==Visibility.Visible&&dash.Home.V<Grid>("Dock").Visibility==Visibility.Collapsed&&
                Bounds(brief,dash.Home).Height<=dash.Home.ActualHeight*.20&&nodes.All(x=>Contained(x,dash.Home))&&
                Bounds(nodes[1],brief).Right<Bounds(nodes[2],brief).Left&&Bounds(nodes[2],brief).Right<Bounds(nodes[3],brief).Left&&
                Bounds(nodes[3],brief).Right<Bounds(nodes[4],brief).Left&&Bounds(nodes[4],brief).Bottom<Bounds(nodes[5],brief).Top;
        }
        static void CheckWidths(Dashboard dash)
        {
            var shell=dash.Shell;
            var summary=dash.Home.V<Grid>("Summary");
            var tabs=shell.V<StackPanel>("PageTabs");
            var state=shell.V<Border>("StatePill");
            var frames=shell.V<StackPanel>("FrameButtons");
            // 用最宽的核对数量和较长的桌面状态做挤压测试，仅修改隔离视图。
            shell.V<Border>("CountBubble").See(true);shell.Txt("IssueCount").Text="99+";
            shell.Txt("StateText").Text="等待桌面";
            int[] widths={830,840,875,911,932,943,944,945,948,960,982,989,990,991,1012,1100,1240,1290,1600,1920};
            foreach(int width in widths)
            foreach(int height in new[]{510,580,750,1080})
            {
                var size=new Size(width,height);
                for(int i=0;i<2;i++){shell.Measure(size);shell.Arrange(new Rect(size));shell.UpdateLayout();Flush();}
                if(!CompactFits(dash)||!Contained(dash.Home.Btn("BriefImport"),summary)||
                   !Contained(dash.Home.Txt("BriefPhone"),summary)||!Contained(dash.Home.Txt("BriefTime"),dash.Home)||
                   !Contained(dash.Home.Txt("BriefRun"),dash.Home)||
                   Bounds(tabs,shell).Right+3>Bounds(state,shell).Left||
                   Bounds(state,shell).Right+2>Bounds(frames,shell).Left||
                   !Contained(shell.Btn("Exit"),shell)||!Contained(shell.Btn("Pause"),state)||
                   !Contained(shell.Btn("GuideTab"),tabs))
                    throw new Exception("宽度切换布局异常 "+width+" × "+height+
                        " / "+Bounds(tabs,shell)+" / "+Bounds(state,shell)+" / "+Bounds(frames,shell)+
                        " / "+Bounds(dash.Home.Btn("BriefImport"),summary)+" / "+summary.RenderSize);
            }
            Pass("80 组宽高组合下，超长累计数字、99+ 徽标、桌面状态与操作按钮均完整可见",true);
            Render(dash,"46-wide-labels",830,510);
        }
        static byte[] ReadArtwork(string screen)
        {
            using(var stream=File.OpenRead(Path.Combine(folder,screen+".png")))
            {
                var bitmap=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
                var region=new Int32Rect(0,58,1280,370);
                int stride=(region.Width*bitmap.Format.BitsPerPixel+7)/8;
                var pixels=new byte[stride*region.Height];bitmap.CopyPixels(region,pixels,stride,0);return pixels;
            }
        }
        static void Go(Dashboard main,int page,string name)
        {
            main.Navigate(page);Render(main,name,1034,706);
        }
        static void Exercise()
        {
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            UI.Init();
            var mem=new MemoryStore{Data=DemoData.Create(TimeZoneInfo.Local)};
            using(var rec=new Recorder(mem))
            {
                var dash=new Dashboard(rec,true,null,false);
                // 所有可视元素均来自发行 EXE。离屏测量，不访问正式存储或真实前台。
                Go(dash,0,"01-home");
                Pass("主窗口加载，示例今日合计 01:10:00",dash.Home.Txt("Total").Text=="01:10:00");
                Pass("设备与重叠组件",dash.Home.Txt("Pc").Text=="01:00:00" && dash.Home.Txt("Mobile").Text=="00:30:00"&&dash.Home.Txt("Overlap").Text.Contains("00:20:00"));
                var range=dash.Home.V<ComboBox>("ScopePicker");
                Pass("首页只显示简洁区，今日合计与连续登录使用真实统计结果",CompactFits(dash)&&dash.Home.Txt("BriefTime").Text=="01:10:00"&&
                    dash.Home.Txt("BriefRun").Text=="4"&&dash.Home.V<System.Windows.Shapes.Path>("BriefStar").Visibility==Visibility.Visible);
                Pass("简洁首页保留手机日志截止提示，悬停仍可查完整时刻",dash.Home.Txt("BriefPhone").Text.Contains("06.15 21:10")&&
                    dash.Home.Txt("BriefPhone").ToolTip.ToString().Contains("2026-06-15 21:10:00"));
                Pass("时间范围选择器默认为今日，提供今日、本周、本月和累计",range.SelectedIndex==0&&
                    range.Items.Cast<string>().SequenceEqual(new[]{"今日游玩","本周游玩","本月游玩","累计游玩"}));
                range.SelectedIndex=2;Render(dash,"41-month-lite",1034,706);
                Pass("简洁首页直接切换到本月，仍然收起趋势和分设备数据",CompactFits(dash)&&dash.Home.Txt("BriefTime").Text=="05:35:00");
                Click(dash.Home.Btn("BriefDetails"));
                Pass("点击简洁首页的时长可直达本月可编辑明细",dash.List.Visibility==Visibility.Visible&&dash.List.V<ComboBox>("Range").SelectedIndex==3);
                Click(dash.Shell.Btn("HomeTab"));range.SelectedIndex=0;
                Click(dash.Home.Btn("BriefCalendar"));
                Pass("点击简洁首页连续天数直达当前游戏日的完整日历",dash.CalendarView.Visibility==Visibility.Visible&&dash.ChosenDay==new DateTime(2026,6,15));
                Click(dash.Shell.Btn("HomeTab"));
                Render(dash,"02-compact",830,510);
                Pass("返回首页保持简洁，830 × 510 下时间、操作和顶部图库入口完整",CompactFits(dash)&&Contained(dash.Shell.Btn("QuickGallery"),dash.Shell)&&Contained(dash.Shell.Btn("CalendarTab"),dash.Shell));
                Click(dash.Home.Btn("ExpandStats"));Render(dash,"42-compact-details",830,510);
                Pass("窄屏一键展开统计、补录、收起按钮互不遮挡",dash.StatsExpanded&&dash.Home.V<Grid>("Summary").Visibility==Visibility.Collapsed&&
                    Contained(dash.Home.Btn("FoldStats"),dash.Home)&&Contained(dash.Home.Btn("HomeAdd"),dash.Home)&&Contained(dash.Home.V<Grid>("Chart"),dash.Home)&&
                    Bounds(dash.Home.V<Border>("Gallery"),dash.Home).Right<Bounds(dash.Home.Btn("FoldStats"),dash.Home).Left);
                Click(dash.Home.Btn("MiniKey"));Render(dash,"29-mini",830,510);
                Pass("连续登录按钮展开月历",dash.Home.V<Grid>("MiniPage").Visibility==Visibility.Visible);
                Pass("窄窗 830 × 510 时星期日和最后一行都在首页月历内",
                    Contained(dash.MiniGrid.ForDay(7),dash.Home)&&Contained(dash.MiniGrid.ForDay(30),dash.Home));
                Pass("首页显示连续 4 天，今天已登录",dash.Home.Txt("RunNumber").Text=="4"&&dash.Home.Txt("RunState").Text=="今日已登录");
                Click(dash.Home.Btn("PrevMonth"));Render(dash,"24-six-weeks",830,510);
                Pass("上月按六行排布，31 日未被挤出屏幕",dash.MiniGrid.Count==31&&Contained(dash.MiniGrid.ForDay(31),dash.Home));
                Click(dash.Home.Btn("NextMonth"));Click(dash.MiniGrid.ForDay(13));
                Pass("从首页日期进入登录日历，按游戏日显示时长",dash.CalendarView.Visibility==Visibility.Visible&&
                    dash.ChosenDay.Day==13&&dash.CalendarView.Txt("Total").Text=="00:36:00");
                Click(dash.CalendarView.Btn("Today"));
                Go(dash,4,"19-calendar");
                Pass("完整日历显示连续 4、历史最长 4、累计 6、00:30:00 后刷新",
                    dash.CalendarView.Txt("Streak").Text=="4"&&dash.CalendarView.Txt("Best").Text=="4"&&
                    dash.CalendarView.Txt("Lifetime").Text=="6"&&dash.CalendarView.Txt("Countdown").Text.Contains("00:30:00"));
                Pass("未来日期不可点击，不能从当前游戏月跳入未来月",!dash.FullGrid.ForDay(16).IsEnabled&&!dash.CalendarView.Btn("Next").IsEnabled);
                Click(dash.CalendarView.Btn("Previous"));Render(dash,"25-six-full",830,570);
                Pass("完整日历上月、下月和今天按键可用",dash.FullGrid.Count==31&&dash.ChosenDay.Month==5&&dash.CalendarView.Btn("Next").IsEnabled);
                Click(dash.CalendarView.Btn("Next"));Render(dash,"20-calendar-small",830,570);
                Pass("完整日历点击回到本月且能查看最末一日",dash.ChosenDay.Day==15&&Contained(dash.FullGrid.ForDay(30),dash.CalendarView));
                Render(dash,"21-calendar-wide",1400,790);
                Click(dash.CalendarView.Btn("Details"));Render(dash,"26-game-filter",850,534);
                Pass("游戏日时段与导出入口保留 2 个设备区间",dash.List.V<ComboBox>("Range").SelectedIndex==4&&dash.List.V<DataGrid>("Rows").Items.Count==2&&dash.CurrentCsv().Contains("3600"));
                dash.List.V<ComboBox>("Range").SelectedIndex=0;
                dash.Navigate(0);Render(dash,"22-large",1280,750);
                Pass("首页 1280 × 750 简洁区低于窗口高度两成，各组按钮无重叠",CompactFits(dash));
                Render(dash,"23-full",1600,940);Pass("大屏简洁区保持底部留白和对齐",CompactFits(dash));
                Render(dash,"36-wide",1860,720);Pass("超宽窗口简洁区没有遮挡",CompactFits(dash));
                Render(dash,"37-tall",880,830);Pass("高窄窗口简洁区没有遮挡",CompactFits(dash));
                Render(dash,"38-normal",1280,750);
                Click(dash.Home.Btn("ExpandStats"));Render(dash,"43-stats",1280,750);
                Pass("对比首页和展开面板的插画像素，展开不会重新取景或移动画面",ReadArtwork("43-stats").SequenceEqual(ReadArtwork("22-large")));
                Pass("侧边导航与头像列移除，横向功能页和上下张切换可见",dash.Shell.V<StackPanel>("PageTabs").Orientation==Orientation.Horizontal&&Contained(dash.Home.Btn("PrevCover"),dash.Home)&&Contained(dash.Home.Btn("NextCover"),dash.Home));
                Click(dash.Home.Btn("PrevCover"));Pass("经典图向前切到当期最后一张",dash.BackgroundIndex==3);Click(dash.Home.Btn("NextCover"));
                var picker=dash.CreateCoverDialog();
                Render(picker,"27-wallpapers",868,574);
                var selector=(FrameworkElement)picker.Content;
                Pass("演示窗口保留背景选择，禁止网络检查和保存偏好",!selector.Btn("Check").IsEnabled&&!selector.V<CheckBox>("Auto").IsEnabled&&selector.V<System.Windows.Controls.Primitives.UniformGrid>("Current").Children.Count==4);
                Pass("展开后设备统计、趋势和七日登录进度完整",dash.StatsExpanded&&dash.Home.V<Grid>("TrendPage").Visibility==Visibility.Visible&&dash.Home.V<System.Windows.Controls.Primitives.UniformGrid>("WeekMarks").Children.Count==7&&dash.Home.Txt("WeekNote").Text.Contains("1 天"));
                Pass("默认载入所给 2200 × 1100 经典列车组，不使用截图作为界面",dash.BackgroundIndex==0&&Covers.BuiltIn(0,0).PixelWidth==2200&&Covers.BuiltIn(0,0).PixelHeight==1100);
                Pass("三张当期国服启动器图均为 2560 × 1440，另有三张旧版 1920 × 1080 官图",Enumerable.Range(1,6).All(k=>{var b=Covers.BuiltIn(k,0);return b.PixelWidth==(k<4?2560:1920)&&b.PixelHeight==(k<4?1440:1080);}));

                for(int i=1;i<=3;i++)
                {
                    Click(dash.Home.Btn("NextCover"));Click(dash.Home.Btn("FoldStats"));Render(dash,"30-version-"+i,1280,750);
                    Pass("向后切换为 "+Covers.Titles[i]+"，收起统计后不改变背景和合计",dash.BackgroundIndex==i&&dash.Home.Txt("BriefTime").Text=="01:10:00"&&CompactFits(dash));
                    Render(dash,"31-compact-"+i,830,510);
                    Click(dash.Home.Btn("ExpandStats"));
                    if(i==2)Render(dash,"44-ellen-detail",1280,750);
                }
                Click(dash.Shell.Btn("Zen"));Render(dash,"32-zen",1280,750);
                Pass("原图模式保留退出按钮，隐藏其余界面",dash.Shell.V<Grid>("BodyArea").Visibility==Visibility.Collapsed&&dash.Shell.Btn("LeaveZen").Visibility==Visibility.Visible);
                Click(dash.Shell.Btn("LeaveZen"));Click(dash.Home.Btn("NextCover"));Render(dash,"33-return",1280,750);
                Pass("返回经典图与统计界面",dash.BackgroundIndex==0&&Contained(dash.Home.V<Border>("Console"),dash.Home));
                var modes=dash.Home.V<System.Windows.Controls.Primitives.UniformGrid>("Ranges");
                Click((Button)modes.Children[2]);
                Pass("点本月展示 5:35:00，凌晨 03:30 仍在 15 日",dash.Home.Txt("Total").Text=="05:35:00"&&dash.Logins.Today.Day==15);
                Click(dash.Home.Btn("FoldStats"));Flush();
                Pass("完整面板选择的月份在简洁首页同步保留",range.SelectedIndex==2&&dash.Home.Txt("BriefTime").Text=="05:35:00"&&!dash.StatsExpanded);
                Click(dash.Home.Btn("ExpandStats"));
                Click((Button)modes.Children[0]);Click(dash.Home.Btn("MiniKey"));Render(dash,"34-trend",1280,750);Click(dash.Home.Btn("BackMini"));
                Pass("趋势直接显示最近 7 个游戏日，截止 15 日，合计 5 小时 35 分",dash.TrendEnd.Day==15&&dash.TrendTotal==20100&&Contained(dash.Home.V<Grid>("Chart"),dash.Home));
                Pass("趋势日均按 7 个完整游戏日计算，含未玩的日期",dash.Home.Txt("ChartAverage").Text=="日均   "+Clock.Short(20100/7)&&Contained(dash.Home.Txt("ChartAverage"),dash.Home));
                Click(dash.Home.Btn("Previous"));Pass("趋势向前一周再复位",dash.TrendEnd.Day==8&&dash.TrendTotal==0);
                Click(dash.Home.Btn("ChartDate"));
                Pass("点击区间返回最近七天，时长始终可见",dash.Home.V<Grid>("StatsPage").Visibility==Visibility.Visible&&dash.TrendEnd.Day==15);
                string testFolder=Path.Combine(folder,"covers");Directory.CreateDirectory(testFolder);
                var preference=new Covers(testFolder);preference.Choose(1);
                Pass("重开后恢复选中的内嵌官图",new Covers(testFolder).Index==1);
                preference.Choose(0);preference.Cycle();
                var after1=new Covers(testFolder);var after2=new Covers(testFolder);var after3=new Covers(testFolder);
                Pass("可选本期轮换跨启动依次使用版本主视觉、艾莲、耀嘉音并循环",preference.Index==1&&after1.Index==2&&after2.Index==3&&after3.Index==1&&after3.Cycling);
                after3.Choose(0);var fixedCover=new Covers(testFolder);
                Pass("手动点选经典图退出轮换并持久化",fixedCover.Index==0&&!fixedCover.Cycling);
                File.WriteAllBytes(Path.Combine(testFolder,"cover.dat"),new byte[]{2});
                Pass("兼容 1.1 的自选开拓者壁纸编号",new Covers(testFolder).Index==6);
                string own=Path.Combine(testFolder,"example.jpg");
                using(var f=File.Create(own))using(var stream=UI.Resource("trailblazer.jpg"))stream.CopyTo(f);
                var originalBytes=File.ReadAllBytes(own);
                preference.ChooseFile(own);
                Pass("本地 JPG 复制后可重开，原图内容不变",new Covers(testFolder).Index==-1&&originalBytes.SequenceEqual(File.ReadAllBytes(own)));
                bool denied=false;try{preference.ChooseFile(Path.Combine("samples","StarRail.txt"));}catch(InvalidDataException){denied=true;}
                Pass("错误图片保留上次选择，PNG 可用",denied&&new Covers(testFolder).Index==-1&&Covers.Decode(File.ReadAllBytes(Path.Combine(folder,"01-home.png"))).PixelWidth==1034);
                preference.Choose(0);
                File.WriteAllText(Path.Combine(testFolder,"cover.dat"),"broken");
                var reset=new Covers(testFolder);
                Pass("损坏的图片设置回退到默认壁纸，不影响账本",reset.Index==0&&reset.Warning!=null);
                preference.Choose(0);
                var z=TimeZoneInfo.Local;
                long gameReset=Clock.ReadLocal("2026-06-15 04:00",z);
                long simulatedTime=gameReset+1800;
                using(var history=new Recorder(new MemoryStore()))
                {
                    history.Edit(d=>d.Periods.Add(new Period(false,gameReset-1234L*86400,simulatedTime-1,"长记录排版")));
                    var older=new Dashboard(history,false,null,false,()=>simulatedTime);
                    older.SelectScope(3);Render(older,"45-many-hours",830,510);
                    Pass("极长累计时长和四位连续天数在窄屏仍可读且不挤占操作按钮",older.Home.Txt("BriefTime").Text=="29616:29:59"&&
                        older.Home.Txt("BriefRun").Text.Length==4&&CompactFits(older)&&Contained(older.Home.Txt("BriefTime"),older.Home)&&Contained(older.Home.Txt("BriefRun"),older.Home));
                    CheckWidths(older);
                }
                var records=new Ledger();records.Periods.Add(new Period(false,gameReset-600,gameReset+1200,"电脑监测"));
                using(var sample=new Recorder(new MemoryStore{Data=records}))
                {
                    var example=new Dashboard(sample,false,folder,false,()=>simulatedTime);
                    Pass("首页本日与本周只计周一 04:00 后的 20 分钟",example.Home.Txt("Total").Text=="00:20:00"&&example.TrendTotal==1800);
                    example.SelectScope(1);Pass("切换本周，同一周一仍为 20 分钟",example.Home.Txt("Total").Text=="00:20:00");
                    Click(example.Home.Btn("BriefDetails"));
                    Pass("本周大号时长进入本周明细，导出部分与合计相同",example.List.V<ComboBox>("Range").SelectedIndex==2&&example.CurrentCsv().Contains(",1200,00:20:00,"));
                    example.Navigate(0);
                    example.SelectScope(2);Pass("切换本月显示前后合计 30 分钟",example.Home.Txt("Total").Text=="00:30:00");
                    example.SelectScope(3);Pass("累计显示原有完整时长",example.Home.Txt("Total").Text=="00:30:00");
                    example.OpenLoginDate(new DateTime(2026,6,14));
                    Click(example.CalendarView.Btn("Details"));
                    Pass("跨 04:00 的原时段不被修改，前一游戏日 CSV 只取 600 秒",example.CurrentCsv().Contains(",600,00:10:00,")&&sample.Get().Data.Periods[0].A==gameReset-600);
                    example.OpenLoginDate(new DateTime(2026,6,15));Click(example.CalendarView.Btn("Details"));
                    Pass("后一游戏日 CSV 只取 1200 秒，连续登录两天",example.CurrentCsv().Contains(",1200,00:20:00,")&&example.Logins.Streak==2);
                    example.OpenDay(new DateTime(2026,6,15));
                    Pass("趋势与日历均进入同一游戏日，次日只导出 1200 秒",example.CurrentCsv().Contains(",1200,00:20:00,"));
                    example.List.V<ComboBox>("Range").SelectedIndex=0;example.SwitchList(1);Render(example,"35-split",1034,706);
                    Pass("按日汇总 CSV 包含两个游戏日，600、1200 秒",example.CurrentCsv().Contains("2026-06-14,600,0,0,600")&&example.CurrentCsv().Contains("2026-06-15,1200,0,0,1200"));
                    example.RowAction();Pass("从每日行下钻同一游戏日，未合并明细只导出范围内部分",example.CurrentCsv().Contains(",1200,00:20:00,"));
                }
                var phoneLog=new Ledger();
                string timed="1,"+Clock.OffsetStamp(gameReset-2,z)+"\n0,"+Clock.OffsetStamp(gameReset,z)+"\n1,"+Clock.OffsetStamp(gameReset+1,z)+"\n0,"+Clock.OffsetStamp(gameReset+11,z);
                Importer.Preview(timed,phoneLog).Apply(phoneLog,simulatedTime);
                using(var handset=new Recorder(new MemoryStore{Data=phoneLog}))
                {
                    var quick=new Dashboard(handset,false,null,false,()=>simulatedTime);
                    quick.OpenDay(new DateTime(2026,6,14));quick.SwitchList(2);
                    Pass("手机原始事件窗口中 03:59:58 在前一游戏日",quick.List.V<DataGrid>("Rows").Items.Count==1);
                    quick.OpenDay(new DateTime(2026,6,15));quick.SwitchList(2);
                    Pass("恰好 04:00 的事件归新日期，原文保留时区",quick.List.V<DataGrid>("Rows").Items.Count==3&&quick.List.V<DataGrid>("Rows").Items.Cast<DisplayRow>().Any(t=>t.D2.Contains("04:00:00")));
                    quick.SwitchList(1);Pass("恰好 04:00 结束的时长不分给新日",quick.CurrentCsv().Contains("2026-06-15,0,10,0,10"));
                }
                var gameEntry=new EditBox(null,z,()=>simulatedTime,12,null,p=>{},new DateTime(2026,6,14));
                Render(gameEntry,"28-add-day",510,424);
                var entryStart=gameEntry.View.V<TextBox>("Start");var entryStop=gameEntry.View.V<TextBox>("Stop");
                Pass("日历补录仅预填所选日期，未填写起止时间不能提交",entryStart.Text.Trim()=="2026-06-14"&&entryStop.Text.Trim()=="2026-06-14"&&!gameEntry.View.Btn("Save").IsEnabled);
                Click(gameEntry.View.Btn("DayPlus"));
                Pass("补录页面的加一天按钮可在未输入时间时直接填写次日日期",entryStop.Text.Trim()=="2026-06-15");
                entryStart.Text="2026-06-15 04:02";entryStop.Text="2026-06-15 04:20";
                Pass("次日 04:02 与所选游戏日无交集，拒绝录错日期",!gameEntry.View.Btn("Save").IsEnabled);
                entryStart.Text="2026-06-15 03:30";entryStop.Text="2026-06-15 03:55";
                Pass("次日 03:30 仍可补到上一游戏日，25 分钟",gameEntry.View.Btn("Save").IsEnabled&&gameEntry.Value().B-gameEntry.Value().A==1500);
                Go(dash,1,"03-sessions");Pass("明细显示完整时段",dash.List.V<DataGrid>("Rows").Items.Count==7);
                dash.SwitchList(1);Render(dash,"04-daily",1034,706);
                Pass("按天查看并生成去重 CSV",dash.CurrentCsv().Contains("2026-06-15,3600,1800,1200,4200"));
                dash.OpenDay(new DateTime(2026,6,15));Render(dash,"05-selected",830,510);
                Pass("按日筛选仅 2 条，明细 CSV 仅 2 行数据",dash.List.V<DataGrid>("Rows").Items.Count==2 && dash.CurrentCsv().Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries).Length==3);
                dash.SwitchList(2);Render(dash,"06-raw",1034,706);
                Pass("原始手机事件可回看",dash.List.V<DataGrid>("Rows").Items.Count==2);
                Go(dash,2,"07-empty");Pass("无异常时显示空状态",dash.List.V<StackPanel>("Empty").Visibility==Visibility.Visible);
                Go(dash,3,"08-guide");
                var import=new ImportBox(null,rec.Get().Data,p=>{throw new Exception("不应在预览时写入");});
                Render(import,"09-input",790,550);
                var text=new DataObject(DataFormats.UnicodeText,"1,2026-06-15 20:40:00+08:00");
                Pass("粘贴分支解析 WPF UnicodeText 数据对象，不操作系统剪贴板",UI.FromClipboard(text)=="1,2026-06-15 20:40:00+08:00");
                var dropPath=Path.Combine(folder,"fixture.txt");
                File.WriteAllText(dropPath,UI.FromClipboard(text),new UTF8Encoding(false));
                var drop=new DataObject(DataFormats.FileDrop,new string[]{dropPath});
                Pass("拖放与复制文件分支解析 WPF FileDrop 数据对象",UI.DroppedPath(drop)==dropPath && UI.FromClipboard(drop)==File.ReadAllText(dropPath));
                const string input="0,2026-06-15 21:10:00+08:00\n1,2026-06-15 20:40:00+08:00\n1,2026-06-15 22:10:00+08:00\n日期不正确\n0,2026-06-16 12:45:00+08:00\n1,2026-06-16 21:00:00+08:00";
                import.LoadText(input,"StarRail.txt");Render(import,"10-preview",790,550);
                Pass("预览 3 条新增、2 条重复、4 行异常，不修改当前账本",import.Plan.Add.Count==3 && import.Plan.Duplicates==2 && import.Plan.Warnings==4 && rec.Get().Data.Events.Count==2);
                import.View.V<CheckBox>("OnlyWarnings").IsChecked=true;
                Pass("只看异常过滤",import.View.V<DataGrid>("Rows").Items.Count==4);
                rec.Edit(d=>import.Plan.Apply(d,dash.Now()));Go(dash,2,"11-review");
                Pass("待核对显示超长、缺失结束、格式错误",dash.List.V<DataGrid>("Rows").Items.Count==3);
                var missing=new Book(rec.Get().Data).Issues.Single(r=>r.Source=="缺失结束");
                var editor=new EditBox(null,dash.Zone,dash.Now,12,missing,p=>{});
                Render(editor,"12-editor",510,485);
                Pass("缺失结束不自动填现在且不能直接保存",editor.View.V<TextBox>("Stop").Text==""&&!editor.View.Btn("Save").IsEnabled);
                editor.View.V<TextBox>("Stop").Text="2026-06-16 21:35:00+08:00";
                var add=editor.Value();Pass("手动补齐后实时校验 35 分钟",add.B-add.A==2100 && editor.View.Btn("Save").IsEnabled);
                rec.Edit(d=>d.Revise(missing,add,dash.Now(),dash.Zone));dash.SwitchList(1);Render(dash,"13-changed",1034,706);
                Pass("修正进入可撤销列表",dash.List.V<DataGrid>("Rows").Items.Count==1);
                var manual=new EditBox(null,dash.Zone,dash.Now,12,null,p=>{});
                Render(manual,"14-manual",510,391);
                Pass("手动补录窗口可创建电脑记录",!manual.Value().Phone&&manual.Value().B-manual.Value().A==1800);
                var normal=new Dashboard(rec,false,folder,false);
                Go(normal,0,"15-monitor");
                normal.PauseOrResume();Pass("手动暂停改变程序状态",rec.Get().Paused&&normal.Shell.Txt("StateText").Text=="已暂停");
                normal.PauseOrResume();Pass("恢复监测改变程序状态",!rec.Get().Paused&&normal.Shell.Txt("StateText").Text=="监测中");
                Go(normal,1,"16-records");normal.SwitchList(1);
                var blank=new Recorder(new MemoryStore());
                var fresh=new Dashboard(blank,false,folder,false);
                Go(fresh,0,"17-fresh");Render(fresh,"18-narrow",830,610);
                Pass("首次使用不带演示数据",fresh.Home.Txt("Total").Text=="00:00:00" && blank.Get().Data.Events.Count==0);
                Pass("新用户首页零时长、零天数、无登录星标，并提示尚未导入手机日志",CompactFits(fresh)&&fresh.Home.Txt("BriefTime").Text=="00:00:00"&&fresh.Home.Txt("BriefRun").Text=="0"&&
                    fresh.Home.V<System.Windows.Shapes.Path>("BriefStar").Visibility==Visibility.Collapsed&&fresh.Home.Txt("BriefPhone").Text.Contains("尚未导入"));
                blank.Dispose();
            }
            log.AppendLine("离屏 WPF 界面验证通过 "+count+" 项，直接引用 build\\aha.exe，使用内存测试存储。");
            Console.WriteLine("OK: "+count);
            app.Shutdown();
        }
        [STAThread] public static int Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture=Thread.CurrentThread.CurrentUICulture=CultureInfo.GetCultureInfo("zh-CN");
            Console.OutputEncoding=new UTF8Encoding(false);
            folder=Path.GetFullPath(args.Length>0?args[0]:@"build\preview");
            Directory.CreateDirectory(folder);
            try{Exercise();return 0;}
            catch(Exception ex){Console.WriteLine(ex);log.AppendLine(ex.ToString());return 1;}
            finally{File.WriteAllText(Path.Combine(folder,"views-results.txt"),log.ToString(),new UTF8Encoding(true));}
        }
    }
}
