using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Diagnostics;
using Forms=System.Windows.Forms;

namespace Aha
{
    public sealed partial class Dashboard : Window
    {
        public readonly FrameworkElement Shell=UI.Part("Main"),Home=UI.Part("Home"),List=UI.Part("List"),Guide=UI.Part("Guide");
        readonly bool demo,services;
        readonly string folder;
        readonly Recorder recorder;
        TimeZoneInfo zone=TimeZoneInfo.Local;
        public TimeZoneInfo Zone {get{return zone;}}
        readonly Func<long> testClock;
        public long Now(){return testClock!=null?testClock():demo?DemoData.Now(zone):Clock.Now;}
        WindowsProbe watcher;
        public WindowsProbe ActiveProbe {get{return watcher;}}
        readonly DispatcherTimer pulse=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        readonly DispatcherTimer dismiss=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4.5)};
        readonly Button[] rangeButtons=new Button[4];
        readonly TextBlock[] labels=new TextBlock[4];
        readonly string[] scopeNames={"今日","本周","本月","累计"};
        readonly string[] tabNames={"HomeTab","DetailTab","ReviewTab","GuideTab","CalendarTab"};
        readonly DayChart chart=new DayChart();
        int scopeIndex,chartOffset,page;
        Ledger data;
        Book book;
        Timeline timeline;
        Snapshot state;
        DateTime day;
        DateTime? lastDay;
        long lastSecond=Int64.MinValue;
        string lastWarning;
        bool ready,closing,settingThreshold;
        Forms.NotifyIcon tray;
        Forms.ToolStripMenuItem pauseItem;
        System.Drawing.Icon smallIcon;
        Stream iconStream;
        public Dashboard(Recorder engine,bool inDemo,string directory,bool startServices,Func<long> fixedClock=null)
        {
            testClock=startServices?null:fixedClock;recorder=engine;demo=inDemo;services=startServices;folder=directory;
            UI.WindowBase(this,"aha  ·  游玩时长统计（离线版）"+(demo?"    [演示，不保存]":""),1280,750,830,510,null);
            Content=Shell;
            SetupFrame();
            Shell.V<Image>("Logo").Source=UI.Logo;
            var body=Shell.V<Grid>("Pages");
            body.Children.Add(Home);body.Children.Add(List);body.Children.Add(Guide);body.Children.Add(CalendarView);
            Guide.Margin=new Thickness(28,0,22,16);List.Margin=new Thickness(28,0,28,16);
            for(int i=0;i<tabNames.Length;i++){int tab=i;Shell.Tap(tabNames[i],()=>Navigate(tab));}
            SetupCovers();SetupCalendar();
            Home.V<Grid>("Chart").Children.Add(chart);
            chart.Chosen=OpenDay;
            BuildRanges();SetupList();SetupGuide();
            Action openDetails=()=>{
                filtering=true;
                try{rangeFilter.SelectedIndex=scopeIndex==3?0:scopeIndex+1;deviceFilter.SelectedIndex=0;}
                finally{filtering=false;}
                subPage=0;Navigate(1);
            };
            Home.Tap("TimeDetails",openDetails);
            Home.Tap("BriefDetails",openDetails);
            Home.Tap("BriefCalendar",()=>OpenLoginDate(Logins.Today));
            Home.Tap("BriefImport",()=>OpenImport(null,null));
            Home.Tap("ExpandStats",()=>DisplayStats(true));
            Home.Tap("FoldStats",()=>DisplayStats(false));
            Home.Tap("MiniKey",()=>SelectPanel(2));
            Home.Tap("BackMini",()=>SelectPanel(0));
            Home.Tap("HomeAdd",()=>Edit(null));Home.Tap("HomeImport",()=>OpenImport(null,null));
            Home.Tap("Previous",()=>{if(chartOffset>-200000)chartOffset-=7;Refresh(true);});
            Home.Tap("Next",()=>{chartOffset=Math.Min(0,chartOffset+7);Refresh(true);});
            Home.Tap("ChartDate",()=>{chartOffset=0;Refresh(true);});
            Shell.Tap("Paste",()=>OpenImport(UI.ClipboardData(),"剪贴板"));
            Shell.Tap("Add",()=>Edit(null));Shell.Tap("Import",()=>OpenImport(null,null));
            Shell.Tap("Pause",PauseOrResume);Shell.Tap("Tray",MinimizeToTray);Shell.Tap("Exit",Close);
            Shell.Txt("VersionText").Text="aha   "+UI.Version;
            Shell.Btn("Pause").See(!demo);Shell.V<Border>("StateDivider").See(!demo);
            if(demo)
            {
                Shell.Txt("LocalBadge").Text="演示模式";
                Shell.Txt("Footer").Text="演示数据仅保存在内存，关闭后清空。";
            }
            UI.DragFiles(this,Shell.V<Border>("DropCue"),path=>OpenImport(Importer.ReadFile(path),Path.GetFileName(path)));
            PreviewKeyDown+=Shortcuts;
            SourceInitialized+=(s,e)=>{
                if(services&&!demo)
                {
                    watcher=new WindowsProbe(recorder,new WindowInteropHelper(this).Handle);
                    watcher.TimeZoneChanged+=()=>{
                        zone=TimeZoneInfo.Local;Guide.Txt("ZoneInfo").Text="按 Windows 本地时区统计  ·  "+zone.DisplayName;
                        if(ready)Refresh(true);
                    };
                }
            };
            StateChanged+=(s,e)=>{
                if(WindowState==WindowState.Minimized && tray!=null)Hide();
                UpdateFrame();
            };
            IsVisibleChanged+=(s,e)=>{if(ready && IsVisible&&!closing)Refresh(true);};
            Loaded+=(s,e)=>{
                if(services && tray==null)SetupTray();
                if(!demo && engine.Recovered)Toast("已从上次中断中恢复，只计到最后一次有效采样。");
                if(services)pulse.Start();
            };
            dismiss.Tick+=(s,e)=>{dismiss.Stop();Shell.V<Border>("Toast").See(false);};
            pulse.Tick+=(s,e)=>{if(!closing)Refresh(false);};
            Closing+=(s,e)=>{
                if(closing)return;
                if(!demo && services)
                {
                    recorder.Pause(true);
                    var current=recorder.Get();
                    if(!String.IsNullOrEmpty(current.Error) && !UI.Ask(this,current.Error+"\n仍然退出吗？将保留最后一笔成功写入的采样。","无法完成保存")){e.Cancel=true;Refresh(true);return;}
                }
                closing=true;pulse.Stop();dismiss.Stop();
                if(watcher!=null)watcher.Dispose();
                if(tray!=null)
                {
                    tray.Visible=false;if(tray.ContextMenuStrip!=null)tray.ContextMenuStrip.Dispose();
                    tray.Dispose();tray=null;
                }
                if(smallIcon!=null)smallIcon.Dispose();
                if(iconStream!=null)iconStream.Dispose();
            };
            Shell.SizeChanged+=(s,e)=>FitSurface(e.NewSize);
            ready=true;Navigate(0);
        }
        // 保留 Windows 原生拖动、双击标题区、贴靠和边缘缩放。自绘标题键单独接收点击。
        bool artOnly;
        public bool StatsExpanded {get;private set;}
        WindowState priorState=WindowState.Normal;
        int panelIndex;
        void SetupFrame()
        {
            WindowChrome.SetWindowChrome(this,new WindowChrome{
                CaptionHeight=44,ResizeBorderThickness=new Thickness(5),
                GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false
            });
            foreach(string n in new[]{"PageTabs","StatePill","FrameButtons","LeaveZen"})
                WindowChrome.SetIsHitTestVisibleInChrome(Shell.V<FrameworkElement>(n),true);
            Shell.Tap("Maximize",()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
            // 可把首页没有控件的画面当作拖动区。
            ((Grid)Home).Background=Brushes.Transparent;
            Home.MouseLeftButtonDown+=(s,e)=>{
                if(e.OriginalSource==Home && e.LeftButton==MouseButtonState.Pressed&&WindowState==WindowState.Normal)
                {e.Handled=true;UI.Try(this,DragMove);}
            };
            Shell.Tap("Zen",()=>ShowArt(true));Shell.Tap("LeaveZen",()=>ShowArt(false));
        }
        void UpdateFrame()
        {
            if(WindowState==WindowState.Minimized)return;
            priorState=WindowState;
            bool max=WindowState==WindowState.Maximized;
            Shell.Btn("Maximize").ToolTip=max?"还原":"最大化";
            Shell.V<System.Windows.Shapes.Path>("SizeGlyph").Data=Geometry.Parse(max?"M1,5 H11 V15 H1 Z M5,5 V1 H15 V11 H11":"M1,1 H14 V14 H1 Z");
            // 最大化时系统将隐形缩放边框置于工作区之外。
            var t=SystemParameters.WindowResizeBorderThickness;
            Shell.Margin=max?new Thickness(t.Left,t.Top,t.Right,t.Bottom):new Thickness(0);
        }
        void ShowArt(bool value)
        {
            artOnly=value;
            foreach(string n in new[]{"TitleArea","BodyArea"})Shell.V<FrameworkElement>(n).See(!value);
            Shell.Btn("LeaveZen").See(value);
            mainArt.Preview=value;
            mainArt.InvalidateVisual();
        }
        void SelectPanel(int index)
        {
            panelIndex=index;
            Home.V<Grid>("StreakPane").See(index!=2);Home.V<Grid>("MiniPage").See(index==2);
            Refresh(true);
        }
        // 首页与展开面板共享已选区间、图表和日历，折叠只改变界面。
        void DisplayStats(bool expanded)
        {
            bool focused=Home.IsKeyboardFocusWithin;
            StatsExpanded=expanded;
            Home.V<Grid>("Summary").See(!expanded);
            Home.V<Grid>("Dock").See(expanded);
            if(!expanded&&panelIndex!=0)SelectPanel(0);
            if(focused)Home.Btn(expanded?"FoldStats":"ExpandStats").Focus();
        }
        public DateTime TrendEnd {get{return chart.First.AddDays(6);}}
        public long TrendTotal {get{return chart.Values==null?0:chart.Values.Sum(x=>x.Total);}}
        public void SelectScope(int k)
        {
            if(k<0||k>3)throw new ArgumentOutOfRangeException("k");
            scopeIndex=k;SelectPanel(0);
        }
        void FitSurface(Size size)
        {
            if(size.Width<1||size.Height<1)return;
            double w=size.Width,h=size.Height;
            double scale=Math.Min(1.25,Math.Min(w/1190.0,h/715.0));
            if(scale>=.98&&scale<1.10)scale=1;
            scale=Math.Max(.65,scale);
            double gap=Math.Round(w*.024);
            var dock=Home.V<Grid>("Dock");
            dock.LayoutTransform=scale==1?Transform.Identity:new ScaleTransform(scale,scale);
            double bottom=Math.Round(25*scale);
            dock.Margin=new Thickness(gap,0,gap,bottom);
            var summary=Home.V<Grid>("Summary");
            double scaleLight=Math.Max(.65,Math.Min(1.34,Math.Min(w/968,h/580)));
            if(scaleLight>=.975&&scaleLight<1.15)scaleLight=1;
            if(scaleLight>1)scaleLight=Math.Max(1,Math.Min(scaleLight,Math.Min(w/1240,h/730)));
            summary.LayoutTransform=scaleLight==1?Transform.Identity:new ScaleTransform(scaleLight,scaleLight);
            double inset=Math.Round(w*.044);
            summary.Margin=new Thickness(inset,0,inset,Math.Round(36*scaleLight));
            // 以真实可用宽度分配空白。给两个入口留足空间，只有极长累计数字才会缩小。
            double available=(w-2*inset)/scaleLight;
            double separation=Math.Max(14,Math.Min(31,(available-832)/3));
            Home.V<Grid>("SummarySplit").Margin=new Thickness(separation,0,separation,0);
            Home.V<Viewbox>("DaysFace").MaxWidth=available<925?146:165;
            Home.V<Viewbox>("TimeFace").MaxWidth=Math.Max(236,Math.Min(310,available-2*separation-(available<925?547:566)));
            // 两个模式共用取景，收起时人物和背景不会跳动。
            mainArt.Deck=Math.Round(141*scaleLight);
            mainArt.InvalidateVisual();
            // 窄窗优先收紧间距，保留文字与图标的原始比例。
            bool narrow=w<990;
            Shell.V<DockPanel>("TitleRow").Margin=narrow?new Thickness(13,0,6,0):new Thickness(23,0,13,0);
            Shell.V<Border>("BrandRule").Margin=narrow?new Thickness(14,1,6,0):new Thickness(24,1,20,0);
            Shell.V<Border>("StatePill").Margin=new Thickness(0,0,narrow?7:15,0);
            foreach(Button tab in Shell.V<StackPanel>("PageTabs").Children)
                tab.Padding=new Thickness(narrow?10:17,0,narrow?10:17,0);
            foreach(var item in Shell.V<StackPanel>("FrameButtons").Children)
                if(item is Button)((Button)item).Width=narrow?31:35;
            double header=Math.Min(1,w/830.0);
            Shell.V<Grid>("TitleArea").LayoutTransform=header==1?Transform.Identity:new ScaleTransform(header,1);
            double space=w;
            var calendar=(Grid)((ScrollViewer)CalendarView).Content;
            double cs=Math.Min(1,Math.Max(.73,Math.Min(space/921.0,(h-98)/calendar.MinHeight)));
            calendar.LayoutTransform=cs==1?Transform.Identity:new ScaleTransform(cs,cs);
            double listScale=Math.Min(1,Math.Max(.73,space/911));
            Shell.V<DockPanel>("PageIntro").Height=h<615?66:82;
            Shell.V<Border>("FooterBar").Height=h<615?34:40;
            foreach(FrameworkElement item in new FrameworkElement[]{List,Guide,Shell.V<DockPanel>("PageIntro"),Shell.V<Border>("FooterBar")})
                item.LayoutTransform=listScale==1?Transform.Identity:new ScaleTransform(listScale,listScale);
        }
        void SetupTray()
        {
            iconStream=UI.Resource("aha.ico");smallIcon=new System.Drawing.Icon(iconStream,Forms.SystemInformation.SmallIconSize);
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("打开 aha",null,(s,e)=>RestoreWindow());
            if(!demo)
            {
                pauseItem=new Forms.ToolStripMenuItem("暂停监测",null,(s,e)=>UI.Try(this,PauseOrResume));menu.Items.Add(pauseItem);
            }
            menu.Items.Add("导入手机日志",null,(s,e)=>UI.Try(this,()=>{RestoreWindow();if(IsEnabled) OpenImport(null,null);}));
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("保存并退出",null,(s,e)=>{if(IsEnabled)Close();else RestoreWindow();});
            tray=new Forms.NotifyIcon{Icon=smallIcon,ContextMenuStrip=menu,Text=demo?"aha · 演示":"aha · 前台监测",Visible=true};
            tray.MouseDoubleClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)RestoreWindow();};
            Refresh(true);
        }
        public void RestoreWindow()
        {
            if(closing)return;
            if(!IsVisible)Show();
            if(WindowState==WindowState.Minimized)WindowState=priorState;
            Activate();var modal=OwnedWindows.Cast<Window>().FirstOrDefault(o=>o.IsVisible);if(modal!=null)modal.Activate();
            Refresh(true);
        }
        void MinimizeToTray()
        {
            WindowState=WindowState.Minimized;
        }
        public void PauseOrResume()
        {
            if(demo)return;
            recorder.Pause(!recorder.Get().Paused);Refresh(true);
            if(IsVisible && state.Error==null)Toast(state.Paused?"电脑监测已暂停。":"已恢复电脑前台监测。");
        }
        void SetupGuide()
        {
            var box=Guide.V<ComboBox>("Threshold");
            box.ItemsSource=new[]{"4 小时","6 小时","8 小时","12 小时","16 小时","24 小时","48 小时"};
            box.SelectionChanged+=(s,e)=>{
                if(settingThreshold||!ready||box.SelectedIndex<0)return;
                int hrs=ThresholdChoices[box.SelectedIndex];if(hrs==data.LongHours)return;
                UI.Try(this,()=>{recorder.Edit(d=>d.LongHours=hrs);Refresh(true);Toast("超长核对阈值已调整为 "+hrs+" 小时。");});
                SyncThreshold();
            };
            Guide.Txt("ZoneInfo").Text="按 Windows 本地时区统计  ·  "+zone.DisplayName;
            Guide.Txt("DataLocation").Text=demo?"演示数据只保存在内存中，关闭后清空。":folder;
            Guide.Btn("OpenFolder").See(!demo);
            Guide.Tap("OpenFolder",()=>Process.Start(new ProcessStartInfo{FileName=folder,UseShellExecute=true}));
            if(demo)
            {
                Guide.Txt("TrialText").Text="可以清空这个窗口里的演示数据，从空白账本试导入。重新打开演示窗口会恢复内置样例。";
                Guide.Btn("Trial").Content="清空演示记录";
            }
            Guide.Tap("Trial",()=>{
                if(!demo)
                {
                    Process.Start(new ProcessStartInfo(typeof(Program).Assembly.Location,"--demo"){UseShellExecute=false});
                    return;
                }
                if(!UI.Ask(this,"仅清空本次演示窗口中的记录，继续吗？","清空演示记录"))return;
                recorder.Edit(d=>{d.Events.Clear();d.Bad.Clear();d.Periods.Clear();d.Changes.Clear();d.LastImport=null;d.LongHours=12;});
                scopeIndex=0;chartOffset=0;homeMonth=null;chosenDay=null;Navigate(0);
            });
            Guide.Tap("CopyStart",()=>{Clipboard.SetText("1,yyyy-MM-dd HH:mm:ssXXX");Toast("已复制切入游戏的日期格式。");});
            Guide.Tap("CopyStop",()=>{Clipboard.SetText("0,yyyy-MM-dd HH:mm:ssXXX");Toast("已复制切出游戏的日期格式。");});
        }
        readonly int[] ThresholdChoices={4,6,8,12,16,24,48};
        void SyncThreshold()
        {
            settingThreshold=true;Guide.V<ComboBox>("Threshold").SelectedIndex=Array.IndexOf(ThresholdChoices,data.LongHours);settingThreshold=false;
        }
        void Shortcuts(object sender,KeyEventArgs e)
        {
            if(e.Key==Key.Escape&&page==0&&Home.V<ComboBox>("ScopePicker").IsDropDownOpen)return;
            if(e.Key==Key.Escape && (artOnly||page==0&&StatsExpanded))
            {
                if(artOnly)ShowArt(false);else if(panelIndex!=0)SelectPanel(0);else DisplayStats(false);
                e.Handled=true;return;
            }
            if(e.Key==Key.F11&&page==0){ShowArt(!artOnly);e.Handled=true;return;}
            if(e.Key==Key.F1){Navigate(3);e.Handled=true;return;}
            if(Keyboard.Modifiers!=ModifierKeys.Control)return;
            Action task=null;
            switch(e.Key)
            {
                case Key.D1:task=()=>Navigate(0);break;
                case Key.D2:task=()=>Navigate(1);break;
                case Key.D3:task=()=>Navigate(2);break;
                case Key.D4:task=()=>Navigate(4);break;
                case Key.B:task=ChooseCover;break;
                case Key.T:if(page==0&&!artOnly)task=()=>DisplayStats(!StatsExpanded);break;
                case Key.Left:if(page==0)task=()=>Step(-1);break;
                case Key.Right:if(page==0)task=()=>Step(1);break;
                case Key.I:task=()=>OpenImport(null,null);break;
                case Key.N:task=()=>Edit(null);break;
                case Key.P:task=PauseOrResume;break;
                case Key.V:
                    if(Keyboard.FocusedElement is TextBox) return;
                    task=()=>OpenImport(UI.ClipboardData(),"剪贴板");break;
            }
            if(task!=null){e.Handled=true;UI.Try(this,task);}
        }
        public void Toast(string text)
        {
            Shell.Txt("ToastText").Text=text;Shell.V<Border>("Toast").See(true);dismiss.Stop();dismiss.Start();
        }
        public void Navigate(int index)
        {
            if(artOnly)ShowArt(false);
            int old=page;page=index;
            bool home=page==0;
            if(home&&StatsExpanded)DisplayStats(false);
            Shell.V<Border>("Shade").See(!home);
            Shell.V<Border>("FooterBar").See(!home);
            Shell.Btn("QuickGallery").See(home);Shell.Btn("Zen").See(home);Shell.V<Border>("ZenLine").See(home);
            var content=Shell.V<Grid>("BodyArea");
            content.Margin=new Thickness(0,home?0:58,0,0);
            for(int i=0;i<tabNames.Length;i++)UI.Select(Shell.Btn(tabNames[i]),i==page);
            Shell.V<DockPanel>("PageIntro").See(page==1||page==2||page==3);
            CalendarView.See(page==4);
            Home.See(page==0);List.See(page==1||page==2);Guide.See(page==3);
            if(page==1||page==2)
            {
                if(old!=page) subPage=0;
                SetListButtons();
            }
            if(page==3)((ScrollViewer)Guide).ScrollToHome();
            Refresh(true);
        }
        public void OpenImport(string text,string source)
        {
            var box=new ImportBox(this,recorder.Get().Data,p=>recorder.Edit(d=>p.Apply(d,Now())));
            if(text!=null)box.LoadText(text,source);
            if(box.ShowDialog()==true)
            {
                var plan=box.Plan;
                if(plan.PendingGroups>0||plan.Malformed.Count>0){subPage=0;Navigate(2);}
                else {scopeIndex=0;Navigate(0);}
                Toast(plan.Summary+"。"+(book.Issues.Count>0?"共 "+book.Issues.Count+" 项待核对。":""));
            }
        }
        public void Edit(Row row,DateTime? loginDay=null)
        {
            if(row!=null && row.Live){UI.Warn(this,"该时段仍在监测。暂停后再修改。");return;}
            var box=new EditBox(this,zone,Now,data.LongHours,row,p=>recorder.Edit(d=>{
                if(row==null)d.Periods.Add(p);else d.Revise(row,p,Now(),zone);
            }),loginDay);
            if(box.ShowDialog()==true)
            {
                Refresh(true);
                Toast(row==null?"已补录，重叠时间只统计一次。":"修改已保存，可在「核对 → 已处理」撤销。");
            }
        }
        void BuildRanges()
        {
            var picker=Home.V<ComboBox>("ScopePicker");
            picker.ItemsSource=scopeNames.Select(x=>x+"游玩").ToArray();
            picker.SelectedIndex=scopeIndex;
            picker.SelectionChanged+=(s,e)=>{
                if(picker.SelectedIndex>=0&&picker.SelectedIndex!=scopeIndex)SelectScope(picker.SelectedIndex);
            };
            picker.PreviewMouseWheel+=(s,e)=>{if(!picker.IsDropDownOpen)e.Handled=true;};
            var panel=Home.V<System.Windows.Controls.Primitives.UniformGrid>("Ranges");
            for(int i=0;i<4;i++)
            {
                int index=i;
                labels[i]=new TextBlock{Text=scopeNames[i],FontSize=16,FontWeight=FontWeights.SemiBold};
                var button=new Button{Style=(Style)Application.Current.FindResource("ScopeKey"),Height=34,Content=labels[i]};
                System.Windows.Automation.AutomationProperties.SetName(button,"切换到"+scopeNames[i]);
                button.Click+=(s,e)=>SelectScope(index);
                rangeButtons[i]=button;
                panel.Children.Add(button);
            }
        }
    }
}
