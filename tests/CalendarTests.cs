using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using Aha;

class CalendarTests
{
    static readonly TimeZoneInfo Z=TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
    static DateTime D(int i){return new DateTime(2026,6,i);}
    static long At(string text){return Clock.ReadLocal(text,Z);}
    static long T(int i,string hm){return At(D(i).ToString("yyyy-MM-dd",Clock.Inv)+" "+hm);}
    static readonly StringBuilder report=new StringBuilder();
    static int ok,bad;
    static void Log(string txt){report.AppendLine(txt);Console.WriteLine(txt);}
    static void Run(string name,Action test)
    {
        try{test();++ok;Log("[通过] "+name);}
        catch(Exception e){bad++;Log("[失败] "+name+"  "+e);}
    }
    static void Assert(bool good){if(!good)throw new Exception("条件不成立");}
    static void Eq(long expected,long n){if(n!=expected)throw new Exception("预期 "+expected+"，实际 "+n);}
    static void Play(Ledger d,long a,long b,bool phone=false){d.Periods.Add(new Period(phone,a,b,"模拟游玩"));}
    static LoginCalendar Build(Ledger d,long time)
    {
        var c=new LoginCalendar(new Timeline(new Book(d).Items),Z);
        c.Update(time,null);return c;
    }
    static void Import(Ledger d,string s){Importer.Preview(s,d).Apply(d,T(16,"12:00"));d.Validate();}
    static void Verify()
    {
        Run("03:59:59 归前一游戏日，04:00:00 起归新游戏日，Windows 本地 UTC+8",()=>{
            long reset=T(15,"04:00");Assert(LoginCalendar.Label(reset-1,Z)==D(14));Assert(LoginCalendar.Label(reset,Z)==D(15));
            Assert(LoginCalendar.Label(T(15,"00:00"),Z)==D(14));
            var c=Build(new Ledger(),reset-1);Eq(1,c.Remaining);Eq(0,c.Streak);
            Assert(c.Update(reset,null));Eq(86400,c.Remaining);Assert(c.Today==D(15));Eq(0,c.Longest);
        });
        Run("恰好 04:00 结束只记前一天，恰好 04:00 开始只记新一天",()=>{
            var d=new Ledger();long t=T(15,"04:00");Play(d,t-15,t);
            var c=Build(d,t+10);Eq(1,c.TotalDays);Eq(15,c.On(D(14)).Total);Assert(!c.Has(D(15)));
            d.Periods.Clear();Play(d,t,t+15);c=Build(d,t+30);Eq(1,c.TotalDays);Eq(15,c.On(D(15)).Total);Assert(!c.Has(D(14)));
        });
        Run("跨界 03:50–04:20 → 10 和 20 分钟，连续两日，按天汇总与日历一致",()=>{
            var d=new Ledger();Play(d,T(15,"03:50"),T(15,"04:20"));
            var c=Build(d,T(15,"05:00"));Eq(600,c.On(D(14)).Total);Eq(1200,c.On(D(15)).Total);
            Eq(2,c.Streak);Eq(2,c.Longest);Eq(2,c.TotalDays);
            var normal=new Timeline(new Book(d).Items).Days(Z,new Span(0,Int64.MaxValue));
            Eq(2,normal.Count);Eq(600,normal[D(14)].Total);Eq(1200,normal[D(15)].Total);
        });
        Run("23:50–00:20 只点亮一个游戏日，按天汇总也只有一天",()=>{
            var d=new Ledger();Play(d,T(14,"23:50"),T(15,"00:20"));var c=Build(d,T(15,"00:30"));
            Eq(1,c.Streak);Assert(c.PlayedToday&&c.Today==D(14));Eq(1800,c.On(D(14)).Total);
            Eq(1,new Timeline(new Book(d).Items).Days(Z,new Span(0,Int64.MaxValue)).Count);
        });
        Run("周一恰逢月初，午夜不换日，04:00 同时更换日、周和月，累计保持连续",()=>{
            long edge=T(1,"04:00");var d=new Ledger();
            Play(d,edge-14460,edge-14340);Play(d,edge-300,edge+300,true);
            var c=Build(d,edge-1);
            Assert(c.Today==new DateTime(2026,5,31));
            for(int k=0;k<4;k++)Eq(419,c.Summary(k).Total);
            c.Update(edge,null);Assert(c.Today==D(1));
            for(int k=0;k<3;k++)Eq(0,c.Summary(k).Total);
            Eq(420,c.Summary(3).Total);Eq(0,c.Month(D(1)).Total);
            c.Update(edge+300,null);for(int k=0;k<3;k++)Eq(300,c.Summary(k).Total);
            Eq(720,c.Summary(3).Total);Eq(c.On(D(1)).Total,c.Summary(0).Total);Eq(c.Month(D(1)).Total,c.Summary(2).Total);
        });
        Run("两种偏移导入后按 Windows 时区统一过 04:00，同时按 UTC 视角复查原始时间",()=>{
            var d=new Ledger();Import(d,"0,2026-06-14 16:04:00-04:00\n1,2026-06-14 19:59:00Z");
            var t=new Timeline(new Book(d).Items);
            var local=t.Days(Z,new Span(0,Int64.MaxValue));
            Eq(2,local.Count);Eq(60,local[D(14)].Total);Eq(240,local[D(15)].Total);
            var utc=t.Days(TimeZoneInfo.Utc,new Span(0,Int64.MaxValue));Eq(1,utc.Count);Eq(300,utc[D(14)].Total);
            Eq(2,d.Events.Count);Assert(d.Events.Any(e=>e.Raw.EndsWith("-04:00")));
        });
        Run("实时电脑段跨 04:00 时按秒与手机求并集，日历、范围与 CSV 一致",()=>{
            long t=T(15,"04:00");var d=new Ledger();Play(d,t-90,t+30,true);
            var tl=new Timeline(new Book(d).Items);var c=new LoginCalendar(tl,Z);
            var live=new Period(false,t-30,t+120,"前台");
            c.Update(t+120,live);var a=c.On(D(14));var b=c.Summary(0);
            Eq(90,a.Total);Eq(30,a.Overlap);Eq(120,b.Total);Eq(30,b.Overlap);Eq(210,c.Summary(3).Total);
            string csv=Exporter.Daily(tl,Z,Span.Calendar(3,D(15),Z),live);
            Assert(csv.Contains("2026-06-14,30,90,30,90")&&csv.Contains("2026-06-15,120,30,30,120"));
        });
        Run("两端重叠、同端重复、重复导入只亮一天，合计 70 分钟",()=>{
            var d=new Ledger();Play(d,T(15,"20:00"),T(15,"21:00"));Play(d,T(15,"20:03"),T(15,"20:30"));
            var source=Importer.ReadFile(Path.Combine("samples","StarRail.txt"));Import(d,source);Import(d,source);
            var c=Build(d,T(15,"22:00"));Eq(1,c.Streak);Eq(1,c.MonthCount(D(1)));Eq(4200,c.On(D(15)).Total);Eq(1200,c.Month(D(1)).Overlap);
        });
        Run("今天未玩保留截至昨天的天数，完整漏一天后清零，再登录从 1 天起算",()=>{
            var d=new Ledger();foreach(int day in new[]{12,13,14,16})Play(d,T(day,"11:00"),T(day,"12:00"));
            var c=Build(d,T(15,"04:00"));Eq(3,c.Streak);Assert(!c.PlayedToday);Eq(3,c.TotalDays);
            c.Update(T(16,"03:59:59"),null);Eq(3,c.Streak);
            c.Update(T(16,"04:00"),null);Eq(0,c.Streak);Eq(3,c.Longest);
            c.Update(T(16,"11:00:01"),null);Eq(1,c.Streak);Eq(4,c.TotalDays);Eq(3,c.Longest);Eq(1,c.On(D(16)).Total);
        });
        Run("待核对、缺失结束和坏行不算登录，补导手机日志后自动连接断开的日期",()=>{
            var d=new Ledger();Play(d,T(13,"06:00"),T(13,"07:00"));Play(d,T(15,"07:00"),T(15,"07:20"));
            string start="1,2026-06-14 18:00:00+08:00";
            Import(d,start+"\n坏行");var c=Build(d,T(15,"12:00"));Eq(1,c.Streak);Eq(2,c.TotalDays);
            Import(d,start+"\n0,2026-06-14 18:01:00+08:00");c=Build(d,T(15,"12:00"));
            Eq(3,c.Streak);Eq(2,c.StreakAt(D(14)));Eq(3,c.Longest);Eq(3,c.TotalDays);
            Import(d,"1,2026-06-12 05:00:00+08:00\n0,2026-06-12 20:01:00+08:00");
            Eq(3,Build(d,T(15,"12:00")).Streak);
        });
        Run("手工补录、忽略、撤销和跨日修正均同步改变日历",()=>{
            var d=new Ledger();Play(d,T(15,"03:56"),T(15,"04:01"));var now=T(15,"20:30");Eq(2,Build(d,now).Streak);
            var row=new Book(d).Items.Single();d.Revise(row,null,now,Z);Eq(0,Build(d,now).TotalDays);
            d.Changes.Clear();Eq(2,Build(d,now).Streak);
            d.Revise(row,new Period(false,T(15,"04:05"),T(15,"04:07"),"修正"),now,Z);Eq(1,Build(d,now).TotalDays);
        });
        Run("实时前台段跨 04:00 先保留昨日，首个有效秒点亮今日，未把休眠计入",()=>{
            long reset=T(15,"04:00");
            var c=Build(new Ledger(),reset-2);
            c.Update(reset-1,new Period(false,reset-5,reset-1,"实时"));Eq(1,c.Streak);
            c.Update(reset,new Period(false,reset-5,reset,"实时"));Eq(1,c.Streak);Assert(!c.PlayedToday);
            c.Update(reset+1,new Period(false,reset-5,reset+1,"实时"));Eq(2,c.Streak);Eq(1,c.On(D(15)).Total);
            c.Update(reset+180,new Period(false,reset-5,reset+2,"实时"));Eq(2,c.On(D(15)).Total);
        });
        Run("跨年、跨月及闰日连续不清零，各月仅计本月登录日",()=>{
            var d=new Ledger();Play(d,At("2025-12-31 22:00"),At("2026-01-01 04:15"));
            Play(d,At("2024-02-28 20:00"),At("2024-03-01 04:10"));
            var c=Build(d,At("2026-01-01 12:00"));
            Eq(2,c.Streak);Eq(3,c.Longest);Eq(2,c.MonthCount(new DateTime(2024,2,1)));Eq(1,c.MonthCount(new DateTime(2025,12,1)));
            Eq(1,c.MonthCount(new DateTime(2026,1,1)));Eq(5,c.TotalDays);
        });
        Run("手机不同时区换算到 Windows 时区后再按 04:00 拆分",()=>{
            var d=new Ledger();Import(d,"1,2026-06-14 19:59:00Z\n0,2026-06-14 16:01:00-04:00");var c=Build(d,T(15,"05:00"));
            Eq(60,c.On(D(14)).Phone);Eq(60,c.On(D(15)).Phone);Eq(2,c.Streak);
        });
        Run("夏令时春秋游戏日分别 23 小时与 25 小时，仍按本地 04:00 切换",()=>{
            var eastern=TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            Eq(23*3600,LoginCalendar.Range(new DateTime(2026,3,7),eastern).Length);
            Eq(25*3600,LoginCalendar.Range(new DateTime(2026,10,31),eastern).Length);
        });
        Run("相同时间戳刷新、时钟前移及倒退均不预支未来登录或重复增加",()=>{
            var d=new Ledger();Play(d,T(15,"21:00"),T(15,"21:10"));
            var c=Build(d,T(15,"12:00"));Eq(0,c.TotalDays);Assert(!c.Update(T(15,"12:00"),null));
            c.Update(T(15,"21:03"),null);Eq(180,c.On(D(15)).Total);Eq(1,c.TotalDays);
            c.Update(T(15,"20:59"),null);Eq(0,c.TotalDays);
        });
        Run("重启后从原版账本结构计算连续天数，只读查询无额外写入",()=>{
            string path=Path.Combine(Path.GetTempPath(),"aha-restore-"+Guid.NewGuid().ToString("N"));
            try{
                using(var s=new LocalStore(path)){var d=new Ledger();Play(d,T(14,"03:50"),T(14,"04:10"));s.Save(d);}
                string original=File.ReadAllText(Path.Combine(path,"history.json"));
                using(var s=new LocalStore(path)){var d=s.Read();Eq(1,d.Version);Eq(2,Build(d,T(14,"09:00")).Streak);}
                Assert(File.ReadAllText(Path.Combine(path,"history.json"))==original);
            }finally{if(Directory.Exists(path))Directory.Delete(path,true);}
        });
        Run("载入 1.0.0 实际写出的隔离账本，保留 70 分钟、已忽略记录和 16 小时设置，补导后连续 2 天",()=>{
            string path=Path.Combine(Path.GetTempPath(),"aha-old-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(path);
                var file=Path.Combine(path,"history.json");
                var original=File.ReadAllBytes(Path.Combine("tests","legacy-history.txt"));
                File.WriteAllBytes(file,original);
                using(var s=new LocalStore(path))
                {
                    var d=s.Read();Eq(3,d.Events.Count);Eq(1,d.Changes.Count);Eq(2,d.Periods.Count);Eq(16,d.LongHours);
                    Eq(2,new Book(d).Issues.Count);
                    var c=Build(d,T(16,"23:30"));Eq(1,c.Streak);Eq(4200,c.On(D(15)).Total);
                    Assert(original.SequenceEqual(File.ReadAllBytes(file)));
                    Import(d,"1,2026-06-16 12:10:00+08:00\n0,2026-06-16 12:20:00+08:00");
                    s.Save(d);
                    Assert(original.SequenceEqual(File.ReadAllBytes(file+".bak")));
                }
                using(var s=new LocalStore(path))
                {
                    var d=s.Read();var c=Build(d,T(16,"23:30"));Eq(2,c.Streak);Eq(4800,c.Month(D(16)).Total);
                    Eq(1,d.Changes.Count);Eq(1,new Book(d).Issues.Count);Eq(16,d.LongHours);
                }
            }finally{if(Directory.Exists(path))Directory.Delete(path,true);}
        });
        Run("附带的 05-凌晨四点.txt 重复导入，游戏日分别 600 和 1200 秒",()=>{
            var d=new Ledger();
            string txt=Importer.ReadFile(Path.Combine("samples","05-凌晨四点.txt"));
            Import(d,txt);Import(d,txt);var c=Build(d,T(15,"05:00"));
            Eq(2,d.Events.Count);Eq(600,c.On(D(14)).Total);Eq(1200,c.On(D(15)).Total);Eq(2,c.Streak);
        });
        Run("500 组固定种子混合区间与独立逐日查询比对，核对月天数、最长及当前连续天数",()=>{
            var rand=new Random(31004);
            for(int i=0;i<500;i++){
                var d=new Ledger();long now=T(30,"18:00");
                for(int k=0;k<rand.Next(1,40);k++){long a=T(1,"04:00")+rand.Next(30*86400);Play(d,a,a+rand.Next(1,150000),k%2==0);}
                var c=Build(d,now);var tl=new Timeline(new Book(d).Items);
                int current=0,highest=0,count=0,previous=0;long sum=0;
                for(int j=1;j<=30;j++){
                    long a=T(j,"04:00");var value=tl.Query(new Span(a,Math.Min(now,a+86400))).Total;
                    previous=current;current=value>0?current+1:0;highest=Math.Max(highest,current);if(value>0)count++;
                    Eq(value,c.On(D(j)).Total);Eq(current,c.StreakAt(D(j)));sum+=value;
                }
                Eq(highest,c.Longest);Eq(current>0?current:previous,c.Streak);Eq(count,c.TotalDays);Eq(count,c.MonthCount(D(1)));Eq(sum,c.Month(D(1)).Total);
            }
        });
    }
    public static int Main(string[] args)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        Log("aha · 登录日历  "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
        Log("时刻和游戏记录均由测试注入，未读取正式账本，没有修改系统时间。");
        Verify();Log("日历检查通过 "+ok+" 项，失败 "+bad+" 项。");
        if(args.Length>0)File.WriteAllText(args[0],report.ToString(),new UTF8Encoding(true));
        return bad==0?0:1;
    }
}
