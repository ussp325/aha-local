using System;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aha
{
    public sealed partial class Dashboard
    {
        public void Refresh(bool force)
        {
            if(!ready||closing) return;
            var next=recorder.Get();
            bool changed=data!=next.Data;
            bool activeChanged=state==null||state.Paused!=next.Paused||state.State!=next.State||state.Error!=next.Error||(state.Live==null)!=(next.Live==null);
            state=next;
            if(changed)
            {
                data=state.Data;
                book=new Book(data);timeline=new Timeline(book.Items);
                SyncThreshold();
            }
            long time=Now();
            bool recreated=changed||Logins==null||!ReferenceEquals(Logins.Zone,zone);
            if(recreated)Logins=new LoginCalendar(timeline,zone);
            bool calendarChanged=Logins.Update(time,state.Live)||recreated;
            day=Logins.Today;
            if(homeMonth.HasValue&&homeMonth.Value>MonthGrid.First(Logins.Today))homeMonth=null;
            if(chosenDay.HasValue&&chosenDay.Value>Logins.Today)chosenDay=null;
            bool ahead=(timeline.Desktop.Parts.Count>0&&timeline.Desktop.Parts.Last().B>=time)||
                (timeline.Mobile.Parts.Count>0&&timeline.Mobile.Parts.Last().B>=time);
            long current=state.Live!=null?state.Live.B:ahead?time:-1;
            bool refresh=changed||activeChanged||force||day!=lastDay||current!=lastSecond||calendarChanged;
            if(!refresh)
            {
                if(page==4&&IsVisible)UpdateCountdown();
                return;
            }
            lastDay=day;lastSecond=current;
            if(activeChanged||force||state.Live!=null)Status();
            if(!force&&!IsVisible)return;
            Shell.V<Border>("CountBubble").See(book.Issues.Count>0);
            Shell.Txt("IssueCount").Text=book.Issues.Count>99?"99+":book.Issues.Count.ToString();
            string latest=book.Latest.HasValue?"截至 "+Clock.Stamp(book.Latest.Value,zone):"尚未导入";
            Home.Txt("PhoneNote").Text=book.Latest.HasValue?"iPhone 日志"+latest:"iPhone 日志尚未导入";
            var briefPhone=Home.Txt("BriefPhone");
            if(book.Latest.HasValue)
            {
                DateTime stamp=Clock.Local(book.Latest.Value,zone);
                briefPhone.Text="iPhone 日志截至 "+stamp.ToString(stamp.Year==day.Year?"MM.dd HH:mm":"yyyy.MM.dd HH:mm",Clock.Inv);
            }
            else briefPhone.Text="iPhone 日志尚未导入";
            Home.Txt("PhoneNote").ToolTip="手机统计只更新到最近导入的记录。"+(book.Latest.HasValue?"\n最后一条  "+Clock.Stamp(book.Latest.Value,zone):"")+(data.LastImport.HasValue?"\n最近导入  "+Clock.Stamp(data.LastImport.Value,zone):"");
            Shell.Txt("PageTitle").Text=new[]{"崩坏：星穹铁道","游玩明细","记录核对","使用指南","登录日历"}[page];
            Shell.Txt("PageSub").Text=new[]{"","合计已排除重叠时间   ·   手机记录"+latest,
                "未配对和超长时段暂不计入，处理结果可以撤销。","本地计时与离线日志，无需账号或实时同步。",""}[page];
            if(!demo&&state.Error==null)
            {
                var footer=Shell.Txt("Footer");
                footer.Text=pcNote+"     ·     iPhone "+(book.Latest.HasValue?"日志"+latest:"仅在导入日志后更新");
                footer.ToolTip=(data.LastImport.HasValue?"最近导入操作  "+Clock.Stamp(data.LastImport.Value,zone)+"\n":"")
                    +"手机统计仅更新至最近导入的记录。最小化到托盘后继续监测，关闭窗口即退出。";
            }
            if(page==0){UpdateHome();UpdateMini();}
            else if(page==1||page==2)UpdateList();
            else if(page==4)UpdateCalendar();
        }
        string pcNote="";
        void Status()
        {
            string name="监测中",message="等待 StarRail.exe 进入前台";
            string fg="#A7E6D9",dot="#75DAB8";
            if(demo){name="演示模式";message="虚拟数据 · 未监测真实游戏";fg="#F8D99E";dot="#FFCE83";}
            else if(state.Error!=null||state.Paused||state.State!=Gate.Open)
            {
                name=state.Error!=null?"保存失败":state.Paused?"已暂停":state.State==Gate.Locked?"锁屏中":state.State==Gate.Sleeping?"已休眠":"等待桌面";
                message=state.Error!=null?"请检查空间与权限，点击恢复":state.Paused?"电脑计时已暂停":"桌面恢复后自动继续";
                fg="#FFC68F";dot="#F6AE72";
            }
            else if(state.Live!=null){name="计时中";message="本次前台  "+Clock.Duration(state.Live.B-state.Live.A);}
            Shell.Txt("StateText").Text=name;
            Shell.Txt("StateText").Foreground=Paint.B(fg);
            Shell.V<System.Windows.Shapes.Ellipse>("StateDot").Fill=Paint.B(dot);
            Shell.V<Border>("StatePill").Background=Paint.B(state.Error!=null?"#EC742F2F":"#87172134");
            Shell.V<Border>("StatePill").ToolTip=state.Error??message;
            pcNote=message;
            Shell.Btn("Pause").Content=state.Paused?"恢复":"暂停";
            Shell.Btn("Pause").ToolTip=state.Paused?"恢复电脑监测  Ctrl+P":"暂停电脑监测  Ctrl+P";
            if(pauseItem!=null)pauseItem.Text=state.Paused?"恢复监测":"暂停监测";
            if(tray!=null)tray.Text="aha · "+name+"  "+message;
            if(!demo && state.Error!=null)
            {
                Shell.Txt("Footer").Text="写入失败，监测已暂停。请检查磁盘空间和权限后再点恢复。";
                Shell.Txt("Footer").Foreground=Paint.B("#FFC697");
                if(state.Error!=lastWarning)
                {
                    Toast(state.Error);
                    if(tray!=null && !IsVisible)tray.ShowBalloonTip(4000,"aha 保存失败","监测已暂停，请打开程序检查。",System.Windows.Forms.ToolTipIcon.Warning);
                }
            }
            else if(lastWarning!=null){Shell.Txt("Footer").Foreground=Paint.B("#A4B1C8");Shell.Txt("Footer").Text="监测已恢复。";}
            lastWarning=state.Error;
        }
        void UpdateHome()
        {
            var picker=Home.V<ComboBox>("ScopePicker");
            if(picker.SelectedIndex!=scopeIndex)picker.SelectedIndex=scopeIndex;
            for(int i=0;i<4;i++)
            {
                var v=Logins.Summary(i);
                bool on=i==scopeIndex;
                labels[i].Foreground=Paint.B(on?"#FFFDF7":"#C2C4D0");
                rangeButtons[i].BorderBrush=Paint.B(on?"#F2CE98":"#00FFFFFF");
                rangeButtons[i].ToolTip=scopeNames[i]+"合计  "+Clock.Duration(v.Total)+"\n电脑 "+Clock.Duration(v.Pc)+"    iPhone "+Clock.Duration(v.Phone)+"    重叠 "+Clock.Duration(v.Overlap);
                if(!on)continue;
                string value=Clock.Duration(v.Total);
                Home.Txt("Total").Text=value;
                Home.Btn("TimeDetails").ToolTip="查看"+scopeNames[i]+"时段，双端重叠只计一次";
                Home.Btn("BriefDetails").ToolTip=Home.Btn("TimeDetails").ToolTip+"\n"+rangeButtons[i].ToolTip;
                Home.Txt("Pc").Text=Clock.Duration(v.Pc);Home.Txt("Mobile").Text=Clock.Duration(v.Phone);Home.Txt("Overlap").Text=(v.Overlap==0?"":"− ")+Clock.Duration(v.Overlap);
                string hint="全部记录";
                if(i==0)hint=day.ToString("M 月 d 日",Clock.Inv)+"  周"+"日一二三四五六"[(int)day.DayOfWeek];
                if(i==1)hint=Clock.Monday(day).ToString("MM.dd",Clock.Inv)+" – "+Clock.Monday(day).AddDays(6).ToString("MM.dd",Clock.Inv);
                if(i==2)hint=day.ToString("yyyy 年 M 月");
                Home.Txt("ScopeInfo").Text=hint;
                Home.Txt("ResetInfo").Text=new[]{"04:00 刷新","周一 04:00 刷新","每月 1 日 04:00","双端已去重"}[i];
                Home.Txt("ScopeInfo").ToolTip=scopeNames[i]+"游玩  ·  "+(i==3?"全部有效记录":Clock.Stamp(Span.Calendar(i,day,zone).A,zone)+" 起");
                Home.Txt("ResetInfo").ToolTip="Windows 本地时间，每天 04:00 开启一个新游戏日。";
                picker.ToolTip=hint+"   ·   "+Home.Txt("ResetInfo").Text+"\n可切换今日、本周、本月和累计";
            }
            DateTime first=day.AddDays(-6+chartOffset);
            chart.First=first;chart.Today=day;chart.Values=new Totals[7];
            for(int i=0;i<7;i++)chart.Values[i]=Logins.On(first.AddDays(i));
            chart.InvalidateVisual();
            long weekly=chart.Values.Sum(t=>t.Total);
            Home.Txt("ChartSum").Text="7 日合计   "+Clock.Short(weekly);
            Home.Txt("ChartAverage").Text="日均   "+Clock.Short(weekly/7);
            Home.Btn("ChartDate").Content=first.ToString("MM.dd")+" – "+first.AddDays(6).ToString("MM.dd");
            Home.Btn("Next").IsEnabled=chartOffset<0;
            Home.Btn("ChartDate").ToolTip=first.ToString("yyyy.MM.dd")+" – "+first.AddDays(6).ToString("yyyy.MM.dd")+"\n点击回到最近 7 天";
        }
    }
}
