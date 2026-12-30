using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;

namespace Aha
{
    // 所有持久化时刻均为 Unix 秒。只在界面、日历边界和 CSV 中转换时区。
    public static class Clock
    {
        public static readonly DateTime Epoch = new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
        public const string Format = "yyyy-MM-dd HH:mm:ss";
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static long Sec(DateTime utc) { return (utc.Ticks - Epoch.Ticks) / TimeSpan.TicksPerSecond; }
        public static long Now { get { return Sec(DateTime.UtcNow); } }
        public static DateTime Utc(long t) { return Epoch.AddTicks(checked(t * TimeSpan.TicksPerSecond)); }
        public static DateTime Local(long t, TimeZoneInfo zone) { return TimeZoneInfo.ConvertTimeFromUtc(Utc(t),zone); }
        public static string Stamp(long t, TimeZoneInfo z) { return Local(t,z).ToString(Format,Inv); }
        public static string OffsetStamp(long t, TimeZoneInfo z)
        {
            return TimeZoneInfo.ConvertTime(new DateTimeOffset(Utc(t)),z).ToString(Format+"zzz",Inv);
        }
        public static string Duration(long s)
        {
            return String.Format(Inv,"{0:00}:{1:00}:{2:00}",s/3600,(s/60)%60,s%60);
        }
        public static string Short(long s)
        {
            if(s==0) return "0 分钟";
            if(s<60) return s+" 秒";
            if(s<3600) return s/60+" 分"+(s%60>0?" "+s%60+" 秒":"");
            return s/3600+" 小时"+(s%3600/60>0?" "+s%3600/60+" 分":"");
        }
        public static bool Safe(long t) { return t>=Sec(new DateTime(2,1,1)) && t<Sec(new DateTime(9999,1,1)); }

        public static bool ReadOffset(string text, out long value)
        {
            value=0;
            if (text==null) return false;
            if (text.EndsWith("Z",StringComparison.Ordinal)) text=text.Substring(0,text.Length-1)+"+00:00";
            DateTimeOffset parsed;
            if (text.Length!=25 || !DateTimeOffset.TryParseExact(text,Format+"zzz",Inv,DateTimeStyles.None,out parsed)) return false;
            value=Sec(parsed.UtcDateTime);
            return Safe(value);
        }
        // 输入有偏移时按绝对时刻处理。回拨的重复时刻要求用户明确给出偏移。
        public static long ReadLocal(string text,TimeZoneInfo z)
        {
            text=(text??"").Trim();
            long t;
            if(ReadOffset(text,out t)) return t;
            DateTime dt;
            if(!DateTime.TryParseExact(text,new[]{Format,"yyyy-MM-dd HH:mm"},Inv,DateTimeStyles.None,out dt))
                throw new FormatException("请输入完整日期和时间，如 2026-06-15 20:40:00。");
            dt=DateTime.SpecifyKind(dt,DateTimeKind.Unspecified);
            if(z.IsInvalidTime(dt)) throw new FormatException("当地时钟在此时跳过，请核对夏令时。");
            if(z.IsAmbiguousTime(dt)) throw new FormatException("当地时间有两种可能，请在末尾加上当时的偏移，如 -04:00。");
            t=Sec(TimeZoneInfo.ConvertTimeToUtc(dt,z));
            if(!Safe(t)) throw new FormatException("日期超出可统计范围。");
            return t;
        }
        // 跨夏令时按当地日历日拆分，不能简单加 86400 秒。
        public static long DayBoundary(DateTime day,int hour,TimeZoneInfo z)
        {
            DateTime wall=DateTime.SpecifyKind(day.Date.AddHours(hour),DateTimeKind.Unspecified);
            for(int i=0;i<1440 && z.IsInvalidTime(wall);++i) wall=wall.AddMinutes(1);
            if(z.IsAmbiguousTime(wall)) return Sec(new DateTimeOffset(wall,z.GetAmbiguousTimeOffsets(wall).Max()).UtcDateTime);
            return Sec(TimeZoneInfo.ConvertTimeToUtc(wall,z));
        }
        public static DateTime Monday(DateTime date)
        {
            return date.Date.AddDays(-(((int)date.DayOfWeek+6)%7));
        }
    }

    [DataContract] public sealed class PhoneEvent
    {
        [DataMember] public long At;
        [DataMember] public bool Start;
        [DataMember] public string Raw;
        public string Key { get { return (Start?"1:":"0:")+At.ToString(Clock.Inv); } }
    }
    [DataContract] public sealed class BadLine
    {
        [DataMember] public string Id;
        [DataMember] public string Raw;
        [DataMember] public string Why;
        [DataMember] public int Line;
        public string Key { get {return "bad:"+Id;} }
    }
    [DataContract] public sealed class Period
    {
        [DataMember] public string Id;
        [DataMember] public bool Phone;
        [DataMember] public long A;
        [DataMember] public long B;
        [DataMember] public string Source;
        public string Key { get {return "span:"+Id;} }
        public Period() {}
        public Period(bool phone,long a,long b,string source) : this(Guid.NewGuid().ToString("N"),phone,a,b,source) {}
        public Period(string id,bool phone,long a,long b,string source)
        {Id=id;Phone=phone;A=a;B=b;Source=source;}
        public void Validate()
        {
            if(String.IsNullOrWhiteSpace(Id)||!Clock.Safe(A)||!Clock.Safe(B)||B<=A) throw new InvalidOperationException("时段无效，结束必须晚于开始。");
        }
    }
    // 原始事实永不被编辑覆盖。Keys 指向被替代的时段、事件或坏行，Replacement 为空代表忽略。
    [DataContract] public sealed class Change
    {
        [DataMember] public string Id;
        [DataMember] public string[] Keys;
        [DataMember] public Period Replacement;
        [DataMember] public string Original;
        [DataMember] public long When;
        [DataMember] public bool Phone;
    }
    [DataContract] public sealed class Ledger
    {
        [DataMember] public int Version=1;
        [DataMember] public List<PhoneEvent> Events=new List<PhoneEvent>();
        [DataMember] public List<BadLine> Bad=new List<BadLine>();
        [DataMember] public List<Period> Periods=new List<Period>();
        [DataMember] public List<Change> Changes=new List<Change>();
        [DataMember] public long? LastImport;
        [DataMember] public int LongHours=12;
        // 记录视为不可变。事务只替换集合，写入成功后才切换当前版本。
        public Ledger Copy()
        {
            return new Ledger{Events=new List<PhoneEvent>(Events),Bad=new List<BadLine>(Bad),Periods=new List<Period>(Periods),
                Changes=new List<Change>(Changes),LastImport=LastImport,LongHours=LongHours};
        }
        public void Validate()
        {
            if(Version!=1 || Events==null || Bad==null || Periods==null || Changes==null || LongHours<1 || LongHours>168)
                throw new InvalidOperationException("数据版本或字段不匹配。");
            var refs=new HashSet<string>(StringComparer.Ordinal);
            foreach(PhoneEvent e in Events)
            {
                if(e==null || !Clock.Safe(e.At) || String.IsNullOrEmpty(e.Raw) || !refs.Add(e.Key)) throw new InvalidOperationException("手机事件无效或重复。");
            }
            foreach(BadLine b in Bad)
                if(b==null || String.IsNullOrEmpty(b.Id) || b.Raw==null || !refs.Add(b.Key)) throw new InvalidOperationException("待核对记录无效。");
            foreach(Period p in Periods)
            {
                p.Validate();
                if(!refs.Add(p.Key)) throw new InvalidOperationException("时段编号重复。");
            }
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(Change c in Changes)
            {
                if(c==null || String.IsNullOrEmpty(c.Id)|| !ids.Add(c.Id) || c.Keys==null || c.Keys.Length==0 || c.Keys.Any(k=>!refs.Remove(k)))
                    throw new InvalidOperationException("人工修正的来源失效或冲突。");
                if(c.Replacement!=null) c.Replacement.Validate();
            }
        }
        public void Revise(Row row,Period replacement,long now,TimeZoneInfo zone)
        {
            if(row.Live) throw new InvalidOperationException("请先暂停监测，再编辑这一段。");
            if(replacement!=null) replacement.Validate();
            if(row.Edit!=null) Changes.RemoveAll(c=>c.Id==row.Edit.Id);
            var change = new Change { Id=Guid.NewGuid().ToString("N"),Keys=row.Keys,Replacement=replacement,When=now,Phone=row.Phone,
                Original=row.Edit==null ? row.Describe(zone) : row.Edit.Original };
            Changes.Add(change);
        }
    }
    public sealed class Row
    {
        public long? A,B;
        public bool Phone;
        public string[] Keys;
        public string Source,Problem,Raw;
        public Change Edit;
        public bool Live;
        public bool Pending { get {return !String.IsNullOrEmpty(Problem);} }
        public string Device { get {return Phone?"iPhone":"电脑";} }
        public long Order { get {return A??B??0;} }
        public string Describe(TimeZoneInfo z)
        {
            string range=(A.HasValue?Clock.OffsetStamp(A.Value,z):"待补开始")+" → "+(B.HasValue?Clock.OffsetStamp(B.Value,z):"待补结束");
            return Device+" · "+(Pending ? Problem : Source)+"\n"+(A.HasValue||B.HasValue? range+"\n":"")+(Raw??"");
        }
        public static Row From(Period p,Change edit)
        {
            return new Row{Phone=p.Phone,A=p.A,B=p.B,Source=p.Source,Keys=edit!=null?edit.Keys:new []{p.Key},Edit=edit};
        }
    }
    public sealed class Book
    {
        public readonly List<Row> Items=new List<Row>();
        public readonly List<Row> Issues=new List<Row>();
        public readonly HashSet<string> Suppressed=new HashSet<string>();
        public readonly long? Latest;
        public Book(Ledger data)
        {
            foreach(Change c in data.Changes)
            {
                foreach(string k in c.Keys) Suppressed.Add(k);
                if(c.Replacement!=null) Items.Add(Row.From(c.Replacement,c));
            }
            foreach(var p in data.Periods) if(!Suppressed.Contains(p.Key)) Items.Add(Row.From(p,null));
            foreach(var b in data.Bad) if(!Suppressed.Contains(b.Key)) Issues.Add(new Row{Phone=true,Keys=new[]{b.Key},Source="格式错误",
                Problem=b.Why,Raw="原第 "+b.Line+" 行  "+b.Raw});
            if(data.Events.Count>0) Latest=data.Events.Max(e=>e.At);
            var events=data.Events.Where(e=>!Suppressed.Contains(e.Key)).OrderBy(e=>e.At).ThenBy(e=>e.Start?1:0).ToList();
            PhoneEvent opened=null;
            for(int i=0;i<events.Count;i++)
            {
                var e=events[i];
                if(e.Start)
                {
                    if(opened!=null) Unmatched(opened,"连续开始","下一次开始前没有结束");
                    opened=e;
                }
                else if(opened!=null)
                {
                    var pair=new Row{Phone=true,A=opened.At,B=e.At,Keys=new[]{opened.Key,e.Key},Source="手机导入",Raw=opened.Raw+"\n"+e.Raw};
                    if(e.At-opened.At>data.LongHours*3600L)
                    {
                        pair.Problem="超过 "+data.LongHours+" 小时，请确认或修正";pair.Source="时段过长";Issues.Add(pair);
                    }
                    else Items.Add(pair);
                    opened=null;
                }
                else if(i+1<events.Count && events[i+1].At==e.At && events[i+1].Start)
                {
                    PhoneEvent same=events[++i];
                    Issues.Add(new Row{Phone=true,A=e.At,B=e.At,Keys=new[]{same.Key,e.Key},Source="同秒事件",
                        Problem="开始与结束在同一秒，无法判断顺序",Raw=same.Raw+"\n"+e.Raw});
                }
                else Unmatched(e,"孤立结束","没有找到更早的开始");
            }
            if(opened!=null) Unmatched(opened,"缺失结束","等待下次导入结束事件");
            Items.Sort((x,y)=>y.Order.CompareTo(x.Order));
            Issues.Sort((x,y)=>y.Order.CompareTo(x.Order));
        }
        void Unmatched(PhoneEvent e,string name,string reason)
        {
            Issues.Add(new Row{Phone=true,A=e.Start?(long?)e.At:null,B=e.Start?null:(long?)e.At,Keys=new[]{e.Key},Source=name,Problem=reason,Raw=e.Raw});
        }
    }
}
