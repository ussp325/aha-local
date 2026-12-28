using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Rectangle=System.Windows.Shapes.Rectangle;

namespace Aha
{
    // 首页小日历和完整月历共用同一批游戏日与按键逻辑。只在跨日、翻月、修改时重建控件。
    public sealed class MonthGrid
    {
        readonly Grid root;
        readonly bool small;
        readonly Action<DateTime> open;
        readonly UniformGrid cells=new UniformGrid{Columns=7};
        readonly Dictionary<int,Button> buttons=new Dictionary<int,Button>();
        readonly Dictionary<int,TextBlock> hours=new Dictionary<int,TextBlock>();
        static readonly Geometry Star=Geometry.Parse("M6,0 Q7,5 12,6 Q7,7 6,12 Q5,7 0,6 Q5,5 6,0 Z");
        LoginCalendar source;
        int revision;
        DateTime month;
        DateTime? selected;
        long liveTotal=-1;
        public MonthGrid(Grid host,bool mini,Action<DateTime> chosen)
        {
            root=host;small=mini;open=chosen;
            root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(small?26:32)});
            root.RowDefinitions.Add(new RowDefinition());
            var days=new UniformGrid{Columns=7,Rows=1};
            foreach(string label in new[]{"一","二","三","四","五","六","日"})
                days.Children.Add(new TextBlock{Text=(mini?"":"周")+label,FontSize=12.5,HorizontalAlignment=HorizontalAlignment.Center,
                    Foreground=Paint.B(label=="六"||label=="日"?"#C2B49D":"#91A2BE")});
            root.Children.Add(days);Grid.SetRow(cells,1);root.Children.Add(cells);
        }
        public Button ForDay(int date){Button b;return buttons.TryGetValue(date,out b)?b:null;}
        public int Count{get{return buttons.Count;}}
        public static DateTime First(DateTime d){return new DateTime(d.Year,d.Month,1);}
        static string ShortDuration(long sec)
        {
            if(sec==0)return "";
            if(sec<60)return sec+" 秒";
            return (sec/3600).ToString(Clock.Inv)+":"+(sec%3600/60).ToString("00",Clock.Inv);
        }
        void RefreshTile(DateTime date,Totals v)
        {
            var btn=ForDay(date.Day);
            TextBlock duration;
            if(hours.TryGetValue(date.Day,out duration))duration.Text=ShortDuration(v.Total);
            string label=date.ToString("yyyy-MM-dd",Clock.Inv)+"  ";
            if(v.Total>0)
                label+="已登录  ·  连续 "+source.StreakAt(date)+" 天\n合计 "+Clock.Duration(v.Total)+
                       "    电脑 "+Clock.Duration(v.Pc)+"    手机 "+Clock.Duration(v.Phone)+"\n重叠 "+Clock.Duration(v.Overlap);
            else label+=date>source.Today?"尚未到来":date==source.Today?"今日还没有记录":"无有效前台时段";
            btn.ToolTip=label+"\n当地 04:00 起算"+(date>source.Today?"":"，点击查看");
            AutomationProperties.SetName(btn,label);
        }
        Button Day(DateTime date,int index)
        {
            bool on=source.Has(date),today=date==source.Today,future=date>source.Today;
            bool picked=!small && selected==date;
            var btn=new Button{VerticalAlignment=VerticalAlignment.Stretch,HorizontalAlignment=HorizontalAlignment.Stretch,
                VerticalContentAlignment=VerticalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(0),
                BorderThickness=new Thickness(0),Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,IsEnabled=!future,
                Style=(Style)Application.Current.FindResource("Quiet")};
            btn.Click+=(s,e)=>UI.Try(Window.GetWindow(root),()=>open(date));
            btn.Focusable=!future;
            ToolTipService.SetInitialShowDelay(btn,220);ToolTipService.SetShowOnDisabled(btn,true);
            btn.IsTabStop=!future;
            var layer=new Grid();
            btn.Content=layer;
            if(small)
            {
                bool prev=on&&index%7!=0&&date.Day>1&&source.Has(date.AddDays(-1));
                bool next=on&&index%7!=6&&date.Day<DateTime.DaysInMonth(month.Year,month.Month)&&source.Has(date.AddDays(1));
                if(prev||next)
                    layer.Children.Add(new Border{Height=19,VerticalAlignment=VerticalAlignment.Center,Background=Paint.B("#353034"),
                       Margin=new Thickness(prev?0:17,0,next?0:17,0),CornerRadius=new CornerRadius(prev?0:10,next?0:10,next?0:10,prev?0:10)});
                if(on||today)
                    layer.Children.Add(new Border{Width=25,Height=25,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,
                       Background=Paint.B(on?(today?"#FFF0CA":"#F1CF91"):"#17233B"),CornerRadius=new CornerRadius(13),
                       BorderThickness=new Thickness(today?1.5:0),BorderBrush=Paint.B(on?"#FFFFED":"#F1D199")});
                if(today&&on)
                {
                    var star=new Path{Data=Star,Fill=Paint.B("#FFE8AF"),Width=9,Height=9,Stretch=Stretch.Uniform,
                        HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(27,0,0,18)};
                    layer.Children.Add(star);
                }
                layer.Children.Add(new TextBlock{Text=date.Day.ToString(Clock.Inv),FontFamily=new FontFamily(on||today?"Segoe UI Semibold":"Segoe UI"),
                    FontSize=14,Foreground=Paint.B(on?"#281F16":today?"#FFDB99":future?"#97A6BD":"#D4DFF2"),
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
            }
            else
            {
                var tile=new Border{Margin=new Thickness(3),CornerRadius=new CornerRadius(6),
                    Background=Paint.B(picked?"#243B5D":on?"#2C2B31":future?"#10182A":"#141F32"),
                    BorderThickness=new Thickness(picked?1.65:1),BorderBrush=Paint.B(picked?"#A5CCFF":today?"#EFD39D":on?"#544A3A":"#1F2C44")};
                layer.Children.Add(tile);
                var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
                stack.Children.Add(new TextBlock{Text=date.Day.ToString(Clock.Inv),HorizontalAlignment=HorizontalAlignment.Center,FontFamily=new FontFamily("Segoe UI Semibold"),
                   Foreground=Paint.B(on?"#FFE2AB":future?"#8F9CB6":"#DFE7F7"),FontSize=16});
                if(on)
                {
                    var h=new TextBlock{HorizontalAlignment=HorizontalAlignment.Center,FontSize=11.5,Foreground=Paint.B(picked?"#D3E6FF":"#F1D19B")};
                    hours.Add(date.Day,h);stack.Children.Add(h);
                    layer.Children.Add(new Path{Data=Star,Fill=Paint.B("#F8DBA3"),Width=9,Height=9,Stretch=Stretch.Uniform,
                      HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,9,10,0)});
                }
                if(today)
                    layer.Children.Add(new TextBlock{Text="今",Foreground=Paint.B("#FFDA92"),FontSize=10.5,HorizontalAlignment=HorizontalAlignment.Left,
                        VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(8,6,0,0)});
                layer.Children.Add(stack);
            }
            buttons.Add(date.Day,btn);RefreshTile(date,source.On(date));return btn;
        }
        public void Show(LoginCalendar data,DateTime m,DateTime? selection)
        {
            m=First(m);
            if(ReferenceEquals(source,data)&&month==m&&revision==data.Revision&&selection==selected)
            {
                if(month==First(source.Today))
                {
                    var total=source.On(source.Today);
                    if(liveTotal!=total.Total){liveTotal=total.Total;RefreshTile(source.Today,total);}
                }
                return;
            }
            source=data;month=m;selected=selection;revision=data.Revision;
            liveTotal=-1;
            buttons.Clear();hours.Clear();cells.Children.Clear();
            int offset=((int)month.DayOfWeek+6)%7,count=DateTime.DaysInMonth(month.Year,month.Month);
            cells.Rows=(offset+count+6)/7;
            for(int index=0;index<cells.Rows*7;index++)
            {
                int i=index-offset;
                if(i<0||i>=count)cells.Children.Add(new Border());
                else cells.Children.Add(Day(month.AddDays(i),index));
            }
        }
    }
}
