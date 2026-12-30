using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aha
{
    public sealed class EditBox : Window
    {
        public readonly FrameworkElement View=UI.Part("Edit");
        readonly TimeZoneInfo zone;
        readonly long now;
        readonly int limit;
        readonly TextBox start,stop;
        readonly ComboBox devices;
        readonly Row row;
        readonly Action<Period> save;
        readonly Func<long> clock;
        readonly DateTime? gameDate;
        public EditBox(Window owner,TimeZoneInfo z,Func<long> getTime,int threshold,Row item,Action<Period> commit,DateTime? loginDay=null)
        {
            zone=z;gameDate=loginDay;clock=getTime;now=clock();row=item;save=commit;limit=threshold;
            bool origin=item!=null;
            string title=origin?(item.Pending?"核对并补录":"修改时段"):"手动补录";
            UI.WindowBase(this,"aha · "+title,525,origin?532:gameDate.HasValue?467:428,455,346,owner);
            Content=View;
            View.Txt("Title").Text=title;
            View.Txt("Info").Text=origin?
                (item.Pending?item.Source+" · "+item.Problem+"。":"本次修改会替代选中时段。")+" 原始记录保留，可在「已处理」中撤销。":
                "按 Windows 本地时间填写。跨午夜时请同时改结束日期。";
            devices=View.V<ComboBox>("Device");devices.ItemsSource=new[]{"Windows 电脑","iPhone"};
            devices.SelectedIndex=origin && item.Phone?1:0;devices.IsEnabled=!origin;
            start=View.V<TextBox>("Start");stop=View.V<TextBox>("Stop");
            if(origin)
            {
                var original=View.V<TextBox>("Original");
                original.Text=item.Edit!=null?item.Edit.Original:!String.IsNullOrEmpty(item.Raw)?item.Raw:item.Describe(z);
                original.See(true);
                start.Text=Show(item.A);stop.Text=Show(item.B);
            }
            else if(gameDate.HasValue)
            {
                var d=gameDate.Value;View.Txt("Title").Text="补录当天";
                View.Txt("Info").Text="补录 "+d.ToString("M 月 d 日",Clock.Inv)+" 游戏日（04:00 到次日 04:00）。请填写真实起止时间，凌晨 4 点以前请填写次日日期。";
                start.Text=stop.Text=d.ToString("yyyy-MM-dd ",Clock.Inv);
            }
            else {start.Text=Show(now-1800);stop.Text=Show(now);}
            View.Tap("StartNow",()=>start.Text=Show(clock()));
            View.Tap("DayPlus",()=>{
                if(gameDate.HasValue&&stop.Text.Trim()==gameDate.Value.ToString("yyyy-MM-dd",Clock.Inv))
                {
                    stop.Text=gameDate.Value.AddDays(1).ToString("yyyy-MM-dd ",Clock.Inv);
                    stop.Focus();stop.CaretIndex=stop.Text.Length;return;
                }
                long previous=Clock.ReadLocal(stop.Text,zone);
                stop.Text=Clock.Local(previous,zone).AddDays(1).ToString(Clock.Format,Clock.Inv);
            });
            start.TextChanged+=(s,e)=>Update();stop.TextChanged+=(s,e)=>Update();
            View.Tap("Save",Save);
            Loaded+=(s,e)=>{if(gameDate.HasValue){start.Focus();start.CaretIndex=start.Text.Length;return;}
                var focus=String.IsNullOrWhiteSpace(stop.Text)&&start.Text.Length>0?stop:start;focus.Focus();focus.SelectAll();};
            Update();
        }
        string Show(long? stamp)
        {
            if(!stamp.HasValue)return "";
            return zone.IsAmbiguousTime(Clock.Local(stamp.Value,zone))?Clock.OffsetStamp(stamp.Value,zone):Clock.Stamp(stamp.Value,zone);
        }
        public Period Value()
        {
            if(String.IsNullOrWhiteSpace(start.Text))throw new FormatException("请补上实际开始时间。");
            if(String.IsNullOrWhiteSpace(stop.Text))throw new FormatException("请补上实际结束时间，或取消后等待下次导入。");
            long a=Clock.ReadLocal(start.Text,zone),b=Clock.ReadLocal(stop.Text,zone);
            if(b<=a)throw new FormatException("结束须晚于开始。跨午夜可点「＋一天」。");
            if(gameDate.HasValue)
            {
                var target=LoginCalendar.Range(gameDate.Value,zone);
                if(b<=target.A||a>=target.B)throw new FormatException("该时段不在所选游戏日内，请检查起止日期与 04:00 边界。");
            }
            return new Period(devices.SelectedIndex==1,a,b,row==null?"手动补录":"手动修正");
        }
        void Update()
        {
            var d=View.Txt("Duration");
            try
            {
                var p=Value();d.Foreground=Paint.B("#FFE0A9");
                d.Text="此段时长    "+Clock.Duration(p.B-p.A)+(p.B-p.A>limit*3600L?"   ·   较长，请核实":"   ·   统计时自动去重");
                View.Btn("Save").IsEnabled=true;
            }
            catch(Exception ex){d.Text=ex.Message;d.Foreground=Paint.B("#FFB783");View.Btn("Save").IsEnabled=false;}
        }
        void Save()
        {
            var p=Value();
            if(p.B>clock()+60 && !UI.Ask(this,"结束时间晚于当前时间。确认保留该时段吗？","核对日期"))return;
            if(p.B-p.A>limit*3600L && !UI.Ask(this,"该时段为 "+Clock.Duration(p.B-p.A)+"，超过 "+limit+" 小时。请确认日期与时间无误后计入。","确认较长时段"))return;
            save(p);DialogResult=true;
        }
    }
    public static class DemoData
    {
        public static long Now(TimeZoneInfo z){return Clock.ReadLocal("2026-06-16 03:30:00",z);}
        public static Ledger Create(TimeZoneInfo z)
        {
            var d=new Ledger();
            int[] mins={24,48,0,95,36,62};
            for(int i=0;i<mins.Length;i++)
            {
                if(mins[i]==0)continue;
                long a=Clock.ReadLocal("2026-06-"+(9+i).ToString("00")+" 18:30:00",z);
                d.Periods.Add(new Period(false,a,a+mins[i]*60,"电脑监测"));
            }
            d.Periods.Add(new Period(false,Clock.ReadLocal("2026-06-15 20:00:00",z),Clock.ReadLocal("2026-06-15 21:00:00",z),"电脑监测"));
            string input="1,"+Clock.OffsetStamp(Clock.ReadLocal("2026-06-15 20:40:00",z),z)+"\n0,"+Clock.OffsetStamp(Clock.ReadLocal("2026-06-15 21:10:00",z),z);
            Importer.Preview(input,d).Apply(d,Now(z));return d;
        }
    }
}
