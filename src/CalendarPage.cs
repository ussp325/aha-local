using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aha
{
    public sealed partial class Dashboard
    {
        public readonly FrameworkElement CalendarView=UI.Part("Calendar");
        public LoginCalendar Logins{get;private set;}
        public MonthGrid MiniGrid{get;private set;}
        public MonthGrid FullGrid{get;private set;}
        DateTime? homeMonth,chosenDay;
        public DateTime ChosenDay {get{return chosenDay??Logins.Today;}}
        DateTime VisibleHomeMonth {get{return homeMonth??MonthGrid.First(Logins.Today);}}
        void SetupCalendar()
        {
            MiniGrid=new MonthGrid(Home.V<Grid>("MiniCalendar"),true,OpenLoginDate);
            FullGrid=new MonthGrid(CalendarView.V<Grid>("Dates"),false,OpenLoginDate);
            Home.Tap("ExpandCalendar",()=>{
                var month=VisibleHomeMonth;
                var today=Logins.Today;
                OpenLoginDate(month==MonthGrid.First(today)?today:month);
            });
            Home.Tap("PrevMonth",()=>ShiftCalendar(-1,true));
            Home.Tap("NextMonth",()=>ShiftCalendar(1,true));
            Home.Tap("Month",()=>{homeMonth=null;Refresh(true);});
            CalendarView.Tap("Previous",()=>ShiftCalendar(-1,false));
            CalendarView.Tap("Next",()=>ShiftCalendar(1,false));
            CalendarView.Tap("Today",()=>{chosenDay=null;homeMonth=null;Refresh(true);});
            CalendarView.Tap("Details",()=>OpenDay(ChosenDay));
            CalendarView.Tap("AddDay",()=>Edit(null,ChosenDay));
        }
        public void OpenLoginDate(DateTime d)
        {
            if(d.Date>Logins.Today)return;
            chosenDay=d.Date==Logins.Today?(DateTime?)null:DateTime.SpecifyKind(d.Date,DateTimeKind.Unspecified);
            Navigate(4);
        }
        void ShiftCalendar(int delta,bool mini)
        {
            var top=MonthGrid.First(Logins.Today);
            var start=mini?VisibleHomeMonth:MonthGrid.First(ChosenDay);
            if(delta<0&&start<=new DateTime(2,1,1)||delta>0&&start>=top)return;
            var target=start.AddMonths(delta);
            if(mini){homeMonth=target==top?(DateTime?)null:target;Refresh(true);}
            else
            {
                if(target==top){chosenDay=null;Refresh(true);return;}
                // 优先落在目标月有登录的最近一天，空月份尽量保留原日期。
                int n=DateTime.DaysInMonth(target.Year,target.Month);
                int i=n;
                while(i>0&&!Logins.Has(target.AddDays(i-1)))--i;
                if(i==0)i=Math.Min(n,ChosenDay.Day);
                OpenLoginDate(target.AddDays(i-1));
            }
        }
        LoginCalendar weekSource;
        int weekRevision=-1;
        // 按当前游戏周显示七天，未来日不可点，只有有效秒数才点亮标记。
        void UpdateWeek()
        {
            if(weekSource==Logins&&weekRevision==Logins.Revision)return;
            weekSource=Logins;weekRevision=Logins.Revision;
            var host=Home.V<System.Windows.Controls.Primitives.UniformGrid>("WeekMarks");
            host.Children.Clear();
            DateTime monday=Clock.Monday(Logins.Today);
            int played=0;
            for(int i=0;i<7;i++)
            {
                var d=monday.AddDays(i);bool today=d==Logins.Today,on=Logins.Has(d),future=d>Logins.Today;
                if(on)++played;
                var group=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                group.Children.Add(new TextBlock{Text="一二三四五六日"[i].ToString(),HorizontalAlignment=HorizontalAlignment.Center,
                    Foreground=Paint.B(today?"#F3CF92":"#B3BDD1"),FontSize=12,Margin=new Thickness(0,0,0,5)});
                var circle=new Border{Width=23,Height=23,CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(today?1.5:1),
                    Background=Paint.B(on?"#F0D099":"#192338"),BorderBrush=Paint.B(today?"#FFF0C9":on?"#F0D099":"#43536C")};
                if(on)circle.Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M8,0 Q9,6.5 16,8 Q9,9.5 8,16 Q7,9.5 0,8 Q7,6.5 8,0 Z"),
                    Fill=Paint.B("#513C1B"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Width=13,Height=13,Stretch=Stretch.Uniform};
                else circle.Child=new System.Windows.Shapes.Ellipse{Width=4,Height=4,Fill=Paint.B(today?"#F3CE92":"#56657F")};
                group.Children.Add(circle);
                string label=d.ToString("M 月 d 日",Clock.Inv)+(future?"":on?" · 已登录":" · 暂无记录");
                var key=new Button{Content=group,Padding=new Thickness(1),Style=(Style)Application.Current.FindResource("Quiet"),
                    ToolTip=label,IsEnabled=!future,Opacity=future?.75:1};
                System.Windows.Automation.AutomationProperties.SetName(key,label);
                key.Click+=(s,e)=>OpenLoginDate(d);host.Children.Add(key);
            }
            Home.Txt("WeekNote").Text="本周已登录 "+played+" 天";
        }
        void UpdateMini()
        {
            UpdateWeek();
            var first=VisibleHomeMonth;
            Home.Txt("RunNumber").Text=Logins.Streak.ToString(Clock.Inv);
            var stateText=Home.Txt("RunState");
            stateText.Text=Logins.PlayedToday?"今日已登录":Logins.Streak>0?"截至昨日":"今日未登录";
            stateText.Foreground=Paint.B(Logins.PlayedToday?"#8EDCC8":"#AFBBD1");
            stateText.ToolTip=Logins.Status+"。根据有效前台时段推算，iPhone 仅计已导入的日志。";
            Home.V<System.Windows.Shapes.Path>("BriefStar").See(Logins.PlayedToday);
            Home.Btn("BriefCalendar").ToolTip="登录日历   ·   "+stateText.Text+"\n"+stateText.ToolTip;
            Home.Btn("Month").Content=first.ToString("yyyy 年 M 月",Clock.Inv);
            Home.Btn("NextMonth").IsEnabled=first<MonthGrid.First(Logins.Today);
            Home.Btn("PrevMonth").IsEnabled=first>new DateTime(2,1,1);
            MiniGrid.Show(Logins,first,null);
        }
        void UpdateCountdown()
        {
            CalendarView.Txt("Countdown").Text="距 04:00 刷新  "+Clock.Duration(Logins.Remaining);
        }
        void UpdateCalendar()
        {
            DateTime d=ChosenDay,first=MonthGrid.First(d);
            CalendarView.Txt("Streak").Text=Logins.Streak.ToString(Clock.Inv);
            CalendarView.Txt("Best").Text=Logins.Longest.ToString(Clock.Inv);
            CalendarView.Txt("Lifetime").Text=Logins.TotalDays.ToString(Clock.Inv);
            CalendarView.Txt("DailyState").Text=Logins.Status;
            CalendarView.Txt("DailyState").Foreground=Paint.B(Logins.PlayedToday?"#90E9CE":"#FFE1AC");
            UpdateCountdown();
            CalendarView.Txt("Countdown").ToolTip=(demo?"演示时钟固定。":"")+zone.DisplayName+"\n当前游戏日  "+Logins.Today.ToString("yyyy-MM-dd",Clock.Inv);
            CalendarView.Txt("Month").Text=first.ToString("yyyy 年 M 月",Clock.Inv);
            CalendarView.Txt("MonthCount").Text="登录 "+Logins.MonthCount(first)+" 天";
            CalendarView.Txt("MonthHours").Text="本月游玩  "+Clock.Duration(Logins.Month(first).Total);
            CalendarView.Btn("Next").IsEnabled=first<MonthGrid.First(Logins.Today);
            CalendarView.Btn("Previous").IsEnabled=first>new DateTime(2,1,1);
            FullGrid.Show(Logins,first,d);
            var v=Logins.On(d);
            CalendarView.Txt("Selected").Text=d.ToString("M 月 d 日",Clock.Inv)+"  周"+"日一二三四五六"[(int)d.DayOfWeek];
            CalendarView.Txt("Badge").Text=Logins.Has(d)?"已登录":d==Logins.Today?"待登录":"无记录";
            CalendarView.Txt("DateRange").Text=d.ToString("MM/dd",Clock.Inv)+" 04:00  –  "+d.AddDays(1).ToString("MM/dd",Clock.Inv)+" 04:00";
            CalendarView.Txt("Subhead").Text="当日游玩"+(Logins.Has(d)?"   ·   连续第 "+Logins.StreakAt(d)+" 天":"");
            CalendarView.Txt("Pc").Text=Clock.Duration(v.Pc);
            CalendarView.Txt("Mobile").Text=Clock.Duration(v.Phone);
            CalendarView.Txt("Overlap").Text=(v.Overlap==0?"":"− ")+Clock.Duration(v.Overlap);
            CalendarView.Txt("Total").Text=Clock.Duration(v.Total);
            CalendarView.Btn("Details").IsEnabled=v.Total>0;
            CalendarView.Btn("Details").ToolTip=v.Total>0?"查看这个游戏日的时段并支持修改、导出。":"没有已计入的前台时段。可以补录当天或在总览导入手机日志。";
        }
    }
}
