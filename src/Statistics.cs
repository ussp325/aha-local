using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;

namespace Aha
{
    public struct Span
    {
        public readonly long A,B;
        public Span(long a,long b){ A=a; B=b; }
        public long Length {get{return Math.Max(0,B-A);}}
        public static Span Day(DateTime date,TimeZoneInfo z)
        {return LoginCalendar.Range(date,z);}
        public static Span Calendar(int which,DateTime day,TimeZoneInfo z)
        {
            day=day.Date;
            if(which==0) return Day(day,z);
            if(which==1) {var start=Clock.Monday(day);return LoginCalendar.Between(start,start.AddDays(7),z);}
            if(which==2) {var start=new DateTime(day.Year,day.Month,1);return LoginCalendar.Between(start,start.AddMonths(1),z);}
            return new Span(Int64.MinValue,Int64.MaxValue);
        }
    }
    public sealed class Totals
    {
        public long Pc,Phone,Overlap;
        public long Total {get{return Pc+Phone-Overlap;}}
    }
    // 不相交的半开区间 [A,B)。前缀和 + 二分查找用于只读时段查询。
    public sealed class Track
    {
        public readonly List<Span> Parts;
        readonly long[] sums;
        public Track(IEnumerable<Span> source)
        {
            Parts=new List<Span>();
            foreach(Span s in source.Where(t=>t.B>t.A).OrderBy(t=>t.A))
            {
                int i=Parts.Count-1;
                if(i<0||Parts[i].B<s.A) Parts.Add(s);
                else if(Parts[i].B<s.B) Parts[i]=new Span(Parts[i].A,s.B);
            }
            sums=new long[Parts.Count+1];
            for(int i=0;i<Parts.Count;++i) sums[i+1]=sums[i]+Parts[i].Length;
        }
        long Before(long t)
        {
            int lo=0,hi=Parts.Count;
            while(lo<hi){int mid=(lo+hi)/2;if(Parts[mid].B<=t)lo=mid+1;else hi=mid;}
            return sums[lo]+(lo<Parts.Count && t>Parts[lo].A?t-Parts[lo].A:0);
        }
        public long In(Span s) {return s.B>s.A ? Before(s.B)-Before(s.A):0;}
        public static IEnumerable<Span> Intersect(Track pc,Track mobile)
        {
            int i=0,j=0;
            while(i<pc.Parts.Count && j<mobile.Parts.Count)
            {
                Span p=pc.Parts[i],m=mobile.Parts[j];
                long a=Math.Max(p.A,m.A),b=Math.Min(p.B,m.B);
                if(a<b) yield return new Span(a,b);
                if(p.B<=m.B) i++; else j++;
            }
        }
    }
    public sealed class Timeline
    {
        public readonly Track Desktop,Mobile,Common;
        public Timeline(IEnumerable<Row> rows)
        {
            var computer=new List<Span>();var phone=new List<Span>();
            foreach(Row row in rows)
                if(!row.Pending && row.A.HasValue && row.B.HasValue) (row.Phone?phone:computer).Add(new Span(row.A.Value,row.B.Value));
            Desktop=new Track(computer);
            Mobile=new Track(phone);
            Common=new Track(Track.Intersect(Desktop,Mobile));
        }
        public Totals Query(Span span,Period live=null)
        {
            var result=new Totals{Pc=Desktop.In(span),Phone=Mobile.In(span),Overlap=Common.In(span)};
            if(live!=null)
            {
                // 仅追加实时区间没有与电脑历史相交的部分，避免反复重排所有历史。
                Span extra=new Span(Math.Max(live.A,span.A),Math.Min(live.B,span.B));
                result.Pc+=extra.Length-Desktop.In(extra);
                result.Overlap+=Mobile.In(extra)-Common.In(extra);
            }
            return result;
        }
        // 仅枚举真实有游玩的游戏日，不展开无人使用的间隔。
        public SortedDictionary<DateTime,Totals> Days(TimeZoneInfo z,Span filter,Period live=null)
        {
            var days=new SortedDictionary<DateTime,Totals>();
            IEnumerable<Span> all=Desktop.Parts.Concat(Mobile.Parts);
            if(live!=null) all=all.Concat(new[]{new Span(live.A,live.B)});
            foreach(var item in all)
            {
                long a=Math.Max(filter.A,item.A),b=Math.Min(filter.B,item.B);
                if(a>=b) continue;
                DateTime start=LoginCalendar.Label(a,z),end=LoginCalendar.Label(b-1,z);
                for(DateTime d=start;d<=end;d=d.AddDays(1))
                {
                    if(days.ContainsKey(d)) continue;
                    Span full=Span.Day(d,z);
                    var value=Query(new Span(Math.Max(full.A,filter.A),Math.Min(full.B,filter.B)),live);
                    if(value.Total>0) days.Add(d,value);
                }
            }
            return days;
        }
    }
    public static class Exporter
    {
        public static string Daily(Timeline timeline,TimeZoneInfo zone,Span filter,Period live)
        {
            var sb=new StringBuilder("游戏日（本地 04:00 起）,电脑秒数,手机秒数,重叠秒数,合计秒数,电脑时长,手机时长,重叠时长,合计时长,Windows 时区\r\n");
            foreach(var kv in timeline.Days(zone,filter,live))
            {
                var v=kv.Value;
                sb.AppendFormat(Clock.Inv,"{0:yyyy-MM-dd},{1},{2},{3},{4},{5},{6},{7},{8},{9}\r\n",kv.Key,v.Pc,v.Phone,v.Overlap,v.Total,
                    Clock.Duration(v.Pc),Clock.Duration(v.Phone),Clock.Duration(v.Overlap),Clock.Duration(v.Total),Csv(zone.Id));
            }
            return sb.ToString();
        }
        public static string Detail(IEnumerable<Row> rows,TimeZoneInfo zone,Span filter)
        {
            var sb=new StringBuilder("设备,开始（含时区）,结束（含时区）,时段秒数（未合并）,时段时长,记录来源\r\n");
            foreach(var r in rows.Where(x=>!x.Pending && x.A.HasValue && x.B.HasValue).OrderBy(x=>x.A))
            {
                long a=Math.Max(filter.A,r.A.Value),b=Math.Min(filter.B,r.B.Value);
                if(b<=a) continue;
                sb.AppendFormat(Clock.Inv,"{0},{1},{2},{3},{4},{5}\r\n",r.Device,Clock.OffsetStamp(a,zone),Clock.OffsetStamp(b,zone),
                    b-a,Clock.Duration(b-a),Csv(r.Source));
            }
            return sb.ToString();
        }
        static string Csv(string value)
        {
            string str=value??"";
            if(str.Length>0 && "=+-@\t\r\n".IndexOf(str[0])>=0) str="'"+str;
            return "\""+str.Replace("\"","\"\"")+"\"";
        }
        public static void Save(string path,string csv)
        {
            // 给 Excel 写入 UTF-8 BOM。先写同目录临时文件，失败不破坏上次导出。
            if(!String.Equals(Path.GetExtension(path),".csv",StringComparison.OrdinalIgnoreCase)) throw new IOException("请选择 .csv 文件名。");
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(tmp,csv,new UTF8Encoding(true));
                if(File.Exists(path)) File.Replace(tmp,path,null);else File.Move(tmp,path);
            }
            finally { if(File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}
