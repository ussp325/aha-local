using System;
using System.Collections.Generic;
using System.Linq;

namespace Aha
{
    // 日历只投影已有的有效区间。没有账号、签到文件或跨版本迁移，编辑/重导会重新投影。
    // 所有日期汇总共用游戏日 [当地 04:00, 次日当地 04:00)，事件本身保留绝对时间。
    public sealed class LoginCalendar
    {
        public const int ResetHour=4;
        readonly Timeline timeline;
        readonly TimeZoneInfo zone;
        readonly List<Run> runs=new List<Run>();
        long now;
        Period live;
        bool ready;
        DateTime? liveFirst,liveLast;
        public DateTime Today {get;private set;}
        public int Streak {get;private set;}
        public int Longest {get;private set;}
        public int TotalDays {get;private set;}
        public bool PlayedToday {get;private set;}
        public DateTime? LastPlayed {get{return runs.Count==0?(DateTime?)null:runs[runs.Count-1].Last;}}
        public long NextReset {get;private set;}
        public TimeZoneInfo Zone {get{return zone;}}
        public long Remaining {get{return Math.Max(0,NextReset-now);}}
        public int Revision {get;private set;}

        sealed class Run
        {
            public DateTime First,Last;
            public int Days {get{return (Last-First).Days+1;}}
            public Run(DateTime first,DateTime last){First=first;Last=last;}
        }
        public LoginCalendar(Timeline source,TimeZoneInfo local)
        {
            timeline=source;zone=local;
        }
        public static DateTime Label(long stamp,TimeZoneInfo local)
        {
            var wall=Clock.Local(stamp,local);
            var d=DateTime.SpecifyKind(wall.Date,DateTimeKind.Unspecified);
            // 对恰好回拨到 04:00 附近的时区，取首次抵达的边界，日期不会回跳。
            if(wall.Hour>=ResetHour)return d;
            return stamp<Clock.DayBoundary(d,ResetHour,local)?d.AddDays(-1):d;
        }
        public static Span Between(DateTime from,DateTime until,TimeZoneInfo local)
        {
            return new Span(Clock.DayBoundary(from,ResetHour,local),Clock.DayBoundary(until,ResetHour,local));
        }
        public static Span Range(DateTime d,TimeZoneInfo local){return Between(d,d.AddDays(1),local);}
        // 日期筛选仍能查看原始未来事件以便纠错，时长只统计已过去的有效秒数。
        public Span ThroughNow(Span s){return new Span(s.A,Math.Max(s.A,Math.Min(s.B,now)));}
        public Span Observed(DateTime d){return ThroughNow(Range(d,zone));}
        public Totals Summary(int period){return timeline.Query(ThroughNow(Span.Calendar(period,Today,zone)),live);}
        public Totals On(DateTime d){return timeline.Query(Observed(d),live);}
        public Totals Month(DateTime d)
        {
            return timeline.Query(ThroughNow(Span.Calendar(2,d,zone)),live);
        }
        // 每秒刷新当前日与计时段。只有涉及的登录日发生变化才重新生成连续日期段。
        public bool Update(long instant,Period current)
        {
            now=instant;live=current;
            var date=Label(now,zone);
            bool seen=On(date).Total>0;
            DateTime? first=null,last=null;
            if(live!=null&&Math.Min(now,live.B)>live.A)
            {
                first=Label(live.A,zone);
                last=Label(Math.Min(now,live.B)-1,zone);
            }
            if(ready && date==Today && seen==PlayedToday && first==liveFirst && last==liveLast)return false;
            Today=date;PlayedToday=seen;NextReset=Range(date,zone).B;ready=true;
            liveFirst=first;liveLast=last;
            var pieces=new List<Run>();
            foreach(var interval in timeline.Desktop.Parts.Concat(timeline.Mobile.Parts))
            {
                long b=Math.Min(now,interval.B);
                if(b<=interval.A)continue;
                pieces.Add(new Run(Label(interval.A,zone),Label(b-1,zone)));
            }
            if(first.HasValue)pieces.Add(new Run(first.Value,last.Value));
            pieces.Sort((a,b)=>a.First.CompareTo(b.First));
            runs.Clear();
            foreach(var part in pieces)
            {
                var tail=runs.Count>0?runs[runs.Count-1]:null;
                if(tail==null||(part.First-tail.Last).Days>1)runs.Add(part);
                else if(part.Last>tail.Last)tail.Last=part.Last;
            }
            Longest=TotalDays=Streak=0;
            foreach(var run in runs)
            {
                TotalDays+=run.Days;
                Longest=Math.Max(Longest,run.Days);
                // 今天尚未完成时，昨天的连续纪录保留到下次刷新。
                if((Today-run.Last).Days<=1)Streak=run.Days;
            }
            Revision++;
            return true;
        }
        public int StreakAt(DateTime d)
        {
            d=d.Date;
            int low=0,high=runs.Count;
            while(low<high)
            {
                int mid=low+(high-low)/2;
                if(runs[mid].Last<d)low=mid+1;else high=mid;
            }
            return low==runs.Count||runs[low].First>d?0:(d-runs[low].First).Days+1;
        }
        public bool Has(DateTime d){return StreakAt(d)>0;}
        public int MonthCount(DateTime d)
        {
            var first=new DateTime(d.Year,d.Month,1);
            int count=0,n=DateTime.DaysInMonth(d.Year,d.Month);
            for(int i=0;i<n;++i)if(Has(first.AddDays(i)))++count;
            return count;
        }
        public string Status
        {
            get
            {
                if(PlayedToday)return "今日已登录";
                return Streak>0?"截至昨日 · 今日待登录":"今日未登录";
            }
        }
    }
}
