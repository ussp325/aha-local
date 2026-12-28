using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Globalization;
using Microsoft.Win32;

namespace Aha
{
    public sealed class DisplayRow
    {
        public string Key;
        public string D0{get;set;} public string D1{get;set;} public string D2{get;set;}
        public string D3{get;set;} public string D4{get;set;}
        public Row Item;
        public Change Change;
        public DateTime? Date;
        public string Full;
        public DisplayRow(string key,params string[] parts)
        {
            Key=key;
            D0=parts[0];D1=parts[1];D2=parts[2];D3=parts[3];D4=parts.Length>4?parts[4]:"";
        }
    }
    public sealed partial class Dashboard
    {
        int subPage,columnsFor=-1;
        DataGrid table;
        ComboBox deviceFilter,rangeFilter;
        DatePicker dateFilter;
        bool filtering;
        Span activeRange;
        List<Row> visibleItems=new List<Row>();
        DisplayRow Picked {get{return table.SelectedItem as DisplayRow;}}
        void SetupList()
        {
            table=List.V<DataGrid>("Rows");
            deviceFilter=List.V<ComboBox>("Device");rangeFilter=List.V<ComboBox>("Range");
            dateFilter=List.V<DatePicker>("Day");
            deviceFilter.ItemsSource=new[]{"全部设备","电脑","iPhone"};deviceFilter.SelectedIndex=0;
            rangeFilter.ItemsSource=new[]{"累计","今日","本周","本月","指定游戏日"};rangeFilter.SelectedIndex=0;
            dateFilter.DisplayDateStart=new DateTime(2,1,1);dateFilter.DisplayDateEnd=new DateTime(9998,12,31);
            dateFilter.SelectedDate=LoginCalendar.Label(Now(),zone);
            deviceFilter.SelectionChanged+=(s,e)=>Refilter();rangeFilter.SelectionChanged+=(s,e)=>Refilter();
            dateFilter.SelectedDateChanged+=(s,e)=>Refilter();
            dateFilter.DateValidationError+=(s,e)=>{e.ThrowException=false;Toast("请选择有效日期。");};
            table.SelectionChanged+=(s,e)=>ShowActions();
            table.MouseDoubleClick+=(s,e)=>{
                var element=e.OriginalSource as DependencyObject;
                if(element!=null && ItemsControl.ContainerFromElement(table,element) is DataGridRow && Picked!=null) UI.Try(this,RowAction);
            };
            table.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Picked!=null){e.Handled=true;UI.Try(this,RowAction);}};
            List.Tap("First",()=>SwitchList(0));List.Tap("Second",()=>SwitchList(1));List.Tap("Third",()=>SwitchList(2));
            List.Tap("Revise",RowAction);List.Tap("Ignore",IgnoreSelected);List.Tap("Approve",Accept);
            List.Tap("Inspect",InspectSelected);List.Tap("Export",ExportList);
        }
        void Refilter()
        {
            if(!ready || filtering ||page!=1)return;
            dateFilter.See(rangeFilter.SelectedIndex>=4);
            Refresh(true);
        }
        public void OpenDay(DateTime value)
        {
            filtering=true;
            rangeFilter.SelectedIndex=4;dateFilter.SelectedDate=value;deviceFilter.SelectedIndex=0;
            filtering=false;subPage=0;Navigate(1);
        }
        public void SwitchList(int n)
        {
            subPage=n;SetListButtons();Refresh(true);
        }
        void SetListButtons()
        {
            List.Btn("First").Content=page==1?"按时段":"待核对";
            List.Btn("Second").Content=page==1?"按天汇总":"已处理";
            List.Btn("Third").See(page==1);
            UI.Select(List.Btn("First"),subPage==0);UI.Select(List.Btn("Second"),subPage==1);UI.Select(List.Btn("Third"),subPage==2);
            List.V<StackPanel>("Filters").See(page==1);
            deviceFilter.See(subPage==0);
            dateFilter.See(rangeFilter.SelectedIndex>=4);
        }
        void SetColumns(int code,string[] titles,double[] sizes)
        {
            if(columnsFor==code)return;
            table.ItemsSource=null;
            columnsFor=code;table.Columns.Clear();
            for(int i=0;i<titles.Length;i++)UI.Column(table,titles[i],"D"+i,sizes[i],
                (code==20&&i==0)?"#F5B37B":(i==0 && code!=11 || (code==11&&i==4))?"#F7D8A3":"#D1DDF3",
                i==0 || (code==11 && i==4));
        }
        string ShowTime(long? t)
        {
            if(!t.HasValue)return "—";
            string s=Clock.Stamp(t.Value,zone);
            if(zone.IsAmbiguousTime(Clock.Local(t.Value,zone)))return Clock.OffsetStamp(t.Value,zone);
            return s;
        }
        void UpdateList()
        {
            int code=10*page+subPage;
            string before=columnsFor==code && Picked!=null ?Picked.Key:null;
            var rows=new List<DisplayRow>();
            string title="",empty="暂无记录",note="可以导入手机日志，或用上方的「手动补录」。",info="";
            bool gameFilter=rangeFilter.SelectedIndex==4;
            Span scope=gameFilter?Span.Day(dateFilter.SelectedDate??day,zone):
                Span.Calendar(rangeFilter.SelectedIndex==0?3:rangeFilter.SelectedIndex-1,day,zone);
            activeRange=Logins.ThroughNow(scope);
            visibleItems.Clear();
            if(code==10)
            {
                SetColumns(code,new[]{"设备","开始时间","结束时间","原始时长","来源"},new[]{.86,1.98,1.98,1.15,1.1});
                int f=deviceFilter.SelectedIndex;
                var items=new List<Row>(book.Items);
                if(state.Live!=null)
                {
                    var row=Row.From(state.Live,null);row.Live=true;row.Source="计时中";items.Insert(0,row);
                }
                foreach(var row in items)
                {
                    if(scope.A>=scope.B || f==1&&row.Phone || f==2&&!row.Phone || row.A.Value>=scope.B || row.B.Value<=scope.A)continue;
                    visibleItems.Add(row);
                    rows.Add(new DisplayRow(row.Keys[0],row.Device,ShowTime(row.A),row.Live?"正在计时":ShowTime(row.B),Clock.Duration(row.B.Value-row.A.Value),row.Source)
                        {Item=row,Full=row.Describe(zone)});
                }
                var total=new Timeline(visibleItems).Query(activeRange);
                title=(gameFilter?"04:00 至次日 04:00  合计  ":"04:00 换日   合计  ")+Clock.Duration(total.Total)+"    ·    电脑 "+Clock.Duration(total.Pc)+"    /    iPhone "+Clock.Duration(total.Phone)+"    /    重叠 "+Clock.Duration(total.Overlap);
                info=rows.Count+" 段 · "+(gameFilter?"显示完整原时段，合计与导出只取游戏日内已过的时间。":"显示完整原时段，合计与导出按范围截取至当前。双击可修改。");
                if(f!=0||rangeFilter.SelectedIndex!=0)note="可切换为「累计」和「全部设备」检查其他记录。";
            }
            else if(code==11)
            {
                SetColumns(code,new[]{"游戏日（04:00 起）","电脑","iPhone","重叠","合计（去重）"},new[]{1.34,1.1,1.1,1.1,1.3});
                foreach(var pair in timeline.Days(zone,activeRange,state.Live).Reverse())
                {
                    string date=pair.Key.ToString("yyyy-MM-dd");var v=pair.Value;
                    rows.Add(new DisplayRow(date,date,Clock.Duration(v.Pc),Clock.Duration(v.Phone),Clock.Duration(v.Overlap),Clock.Duration(v.Total)){Date=pair.Key});
                }
                title="每天 04:00 换日，双端重叠只计一次。范围内共 "+Clock.Duration(timeline.Query(activeRange,state.Live).Total)+"。";
                info=rows.Count+" 个游戏日 · 双击某一天查看原时段。";
            }
            else if(code==12)
            {
                SetColumns(code,new[]{"事件","本地时间","原始日志","处理状态"},new[]{.68,1.62,2.43,1.01});
                var pending=new HashSet<string>(book.Issues.SelectMany(x=>x.Keys));
                foreach(var ev in data.Events.Where(e=>e.At>=scope.A&&e.At<scope.B).OrderByDescending(e=>e.At))
                {
                    string mode=book.Suppressed.Contains(ev.Key)?"已人工处理":pending.Contains(ev.Key)?"待核对":"已配对";
                    rows.Add(new DisplayRow(ev.Key,ev.Start?"开始":"结束",ShowTime(ev.At),ev.Raw,mode){Full=ev.Raw+"\n\n本地时间  "+Clock.OffsetStamp(ev.At,zone)+"\n"+mode});
                }
                title="保留所有有效原始事件，包括已修正或忽略的记录。点「按时段」修改配对，异常事件在「核对」处理。";
                info=rows.Count+" 条原始事件 · 选择一行可查看原始内容。";empty="没有匹配的手机事件";
            }
            else if(code==20)
            {
                SetColumns(code,new[]{"问题","开始 / 原行号","结束时间","原因"},new[]{1.04,1.8,1.75,2.45});
                foreach(var r in book.Issues)
                {
                    string start=r.Source=="格式错误"?r.Raw.Split(new[]{"  "},StringSplitOptions.None)[0]:ShowTime(r.A);
                    rows.Add(new DisplayRow(r.Keys[0],r.Source,start,ShowTime(r.B),r.Problem){Item=r,Full=r.Describe(zone)});
                }
                title="共 "+rows.Count+" 项待核对。缺少结束时可以等待下一次导入，也可手动补齐。单次超过 "+data.LongHours+" 小时需确认。";
                empty="没有待核对记录";note="导入时发现的异常会在这里显示。";info="忽略不删除原始记录，后续可撤销。";
            }
            else
            {
                SetColumns(code,new[]{"处理","设备","原记录","处理时间","计入时长"},new[]{.95,.85,2.0,1.75,1.0});
                foreach(var c in data.Changes.OrderByDescending(c=>c.When))
                {
                    var p=c.Replacement;
                    string source=c.Original??"";
                    rows.Add(new DisplayRow(c.Id,p==null?"已忽略":p.Source,c.Phone?"iPhone":"电脑",source.Split('\n')[0],ShowTime(c.When),p==null?"—":Clock.Duration(p.B-p.A))
                    {Change=c,Full="原记录\n"+source+(p!=null?"\n\n当前记录\n"+Row.From(p,c).Describe(zone):"\n\n处理方式：忽略")});
                }
                title="撤销后恢复原记录并按最新事件重新配对。重新导入整份文件会保留人工处理结果。";
                info=rows.Count+" 项处理记录 · 重复编辑仅保留最新结果。";empty="还没有处理记录";note="手动修正、确认或忽略后，可在这里撤销。";
            }
            List.Txt("Summary").Text=title;
            List.Txt("EmptyHead").Text=empty;List.Txt("EmptyHint").Text=note;List.Txt("ListHint").Text=info;
            List.V<StackPanel>("Empty").See(rows.Count==0);
            table.ItemsSource=rows;
            if(before!=null)table.SelectedItem=rows.FirstOrDefault(r=>r.Key==before);
            if(table.SelectedItem==null&&rows.Count>0)table.SelectedIndex=0;
            ShowActions();
        }
        void ShowActions()
        {
            if(table==null)return;
            int code=10*page+subPage;var row=Picked;
            bool live=row!=null && row.Item!=null&&row.Item.Live;
            List.Btn("Inspect").See(code==20||code==21||code==12||code==10);
            List.Btn("Inspect").Content=code==10?"查看详情":"查看原文";
            List.Btn("Ignore").See(code==10||code==20);
            List.Btn("Approve").See(code==20 && row!=null&&row.Item!=null&&row.Item.Source=="时段过长");
            List.Btn("Revise").See(code!=12);
            List.Btn("Revise").Content=code==10?"修改时段":code==11?"查看当日":code==20?"修正 / 补录":"撤销处理";
            List.Btn("Export").See(code==10||code==11);
            foreach(var n in new[]{"Inspect","Ignore","Approve","Revise"})List.Btn(n).IsEnabled=row!=null&&(!live||n=="Inspect");
            List.Btn("Export").IsEnabled=table.Items.Count>0;
        }
        public void RowAction()
        {
            DisplayRow row=Picked;if(row==null)return;
            if(row.Item!=null)Edit(row.Item);
            else if(row.Change!=null)
            {
                if(!UI.Ask(this,"将恢复原始记录，并按现有事件重新配对。继续撤销吗？","撤销这次处理"))return;
                recorder.Edit(d=>d.Changes.RemoveAll(c=>c.Id==row.Change.Id));Refresh(true);Toast("已撤销处理，统计已重新计算。");
            }
            else if(row.Date.HasValue)OpenDay(row.Date.Value);
            else InspectSelected();
        }
        void InspectSelected(){var r=Picked;if(r!=null&&r.Full!=null)UI.Info(this,"记录详情",r.Full);}
        void IgnoreSelected()
        {
            var r=Picked==null?null:Picked.Item;if(r==null||r.Live)return;
            if(!UI.Ask(this,"忽略后该项不再计时，原始记录仍会保留。可以在「已处理」中撤销。\n\n"+r.Describe(zone),"忽略记录"))return;
            recorder.Edit(d=>d.Revise(r,null,Now(),zone));Refresh(true);Toast("已忽略，可在「已处理」撤销。");
        }
        void Accept()
        {
            var r=Picked==null?null:Picked.Item;
            if(r==null||r.Source!="时段过长")return;
            if(!UI.Ask(this,"确认将 "+Clock.Duration(r.B.Value-r.A.Value)+" 计入手机时长吗？\n\n"+r.Describe(zone),"核对较长时段"))return;
            recorder.Edit(d=>d.Revise(r,new Period(true,r.A.Value,r.B.Value,"已确认"),Now(),zone));
            Refresh(true);Toast("已确认该时段并计入合计。");
        }
        public string CurrentCsv()
        {
            if(page!=1||subPage>1)throw new InvalidOperationException("请从时段或按天汇总导出。");
            return subPage==1 ?Exporter.Daily(timeline,zone,activeRange,state.Live):Exporter.Detail(visibleItems,zone,activeRange);
        }
        void ExportList()
        {
            string csv=CurrentCsv();
            var dialog=new SaveFileDialog{Title="导出当前视图",Filter="CSV 文件 (*.csv)|*.csv",DefaultExt=".csv",AddExtension=true,OverwritePrompt=true,
                FileName="aha-"+(subPage==1?"每日汇总":"时段明细")+"-"+day.ToString("yyyyMMdd")+".csv"};
            if(dialog.ShowDialog(this)!=true)return;
            Exporter.Save(dialog.FileName,csv);Toast("已导出 "+System.IO.Path.GetFileName(dialog.FileName));
        }
    }
}
