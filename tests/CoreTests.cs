using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Aha;

namespace AhaTests
{
    public static class CoreTests
    {
        static readonly TimeZoneInfo China=TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        static readonly Span All=new Span(Int64.MinValue,Int64.MaxValue);
        const string One="1,2026-06-15 20:40:00+08:00";
        const string Zero="0,2026-06-15 21:10:00+08:00";
        const string Both=One+"\r\n"+Zero+"\r\n";
        static string tmp;
        static readonly StringBuilder Log=new StringBuilder();
        static int passed,failed;
        static void Line(string s){Console.WriteLine(s);Log.AppendLine(s);}
        static void Test(string title,Action action)
        {
            try{action();passed++;Line("[通过] "+title);}
            catch(Exception ex){failed++;Line("[失败] "+title+"  "+ex);}
        }
        static void Check(bool ok,string message="断言失败"){if(!ok) throw new Exception(message);}
        static void Eq(long expected,long actual){Check(expected==actual,"预期 "+expected+"，实际 "+actual);}
        static void Throws<T>(Action a) where T:Exception
        {
            try{a();}catch(T){return;}throw new Exception("没有拒绝无效输入 "+typeof(T).Name);
        }
        static long Time(string hm){return Clock.ReadLocal("2026-06-15 "+hm,China);}
        static long At(string stamp){return Clock.ReadLocal(stamp,China);}
        static Ledger Import(string input,Ledger d=null)
        {
            d=d??new Ledger();
            var plan=Importer.Preview(input,d);plan.Apply(d,Time("23:59"));d.Validate();return d;
        }
        static Timeline TimelineOf(Ledger d){return new Timeline(new Book(d).Items);}
        static long Seconds(Ledger d){return TimelineOf(d).Query(All).Total;}
        static Ledger Standard()
        {
            var d=new Ledger();d.Periods.Add(new Period(false,Time("20:00"),Time("21:00"),"电脑监测"));
            return Import(Both,d);
        }
        static void AssertStandard(Ledger d)
        {
            Totals v=TimelineOf(d).Query(All);
            Eq(3600,v.Pc);Eq(1800,v.Phone);Eq(1200,v.Overlap);Eq(4200,v.Total);
        }
        static void Sim(Recorder e,int sec,bool game=true,Gate gate=Gate.Open,int? awake=null)
        {e.Sample((Time("20:00")+sec)*1000,(awake??sec)*1000,game,gate);}
        static void Series(Recorder e,int a,int b)
        {for(int i=a;i<=b;++i)Sim(e,i);}
        static string Dir(){string s=Path.Combine(tmp,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(s);return s;}
        sealed class FailingStore : IStore
        {
            public bool Fail;
            readonly MemoryStore m=new MemoryStore();
            public Ledger Read(){return m.Read();}
            public Period Checkpoint(){return m.Checkpoint();}
            public void Save(Ledger d){if(Fail)throw new IOException("模拟只读");m.Save(d);}
            public void Mark(Period p){if(Fail)throw new IOException("模拟空间不足");m.Mark(p);}
            public void Clear(){m.Clear();}
            public void Dispose(){}
        }
        static void Tests()
        {
            Test("UTC+8 电脑 20:00–21:00、手机 20:40–21:10 → 电脑 60、手机 30、重叠 20、合计 70 分钟",()=>{
                var d=Standard();AssertStandard(d);
                Eq(2,d.Events.Count);Check(China.GetUtcOffset(Clock.Utc(Time("20:00")))==TimeSpan.FromHours(8));
            });
            Test("重复导入整份日志 4 次 → 每次新增 0、重复 2，合计仍为 70 分钟",()=>{
                var d=Standard();for(int i=0;i<4;++i){var p=Importer.Preview(Both,d);Eq(0,p.Add.Count);Eq(2,p.Duplicates);p.Apply(d,Time("22:00"));AssertStandard(d);}
                Eq(2,d.Events.Count);
            });
            Test("跨午夜 23:50–00:20 → 30 分钟全部归前一游戏日",()=>{
                var t=TimelineOf(Import("1,2026-06-15 23:50:00+08:00\n0,2026-06-16 00:20:00+08:00"));
                var days=t.Days(China,All);
                Eq(1,days.Count);Eq(1800,days[new DateTime(2026,6,15)].Total);
                var csv=Exporter.Daily(t,China,All,null);
                Check(csv.Contains("游戏日（本地 04:00 起）")&&csv.Contains("2026-06-15,0,1800,0,1800")&&!csv.Contains("2026-06-16,"));
            });
            Test("跨 04:00 → 游戏日与每日导出分别 10 分钟、20 分钟；筛选明细保留真实偏移",()=>{
                var d=Import("1,2026-06-16 03:50:00+08:00\n0,2026-06-16 04:20:00+08:00");
                var t=TimelineOf(d);var days=t.Days(China,All);
                Eq(2,days.Count);Eq(600,days[new DateTime(2026,6,15)].Total);Eq(1200,days[new DateTime(2026,6,16)].Total);
                string csv=Exporter.Daily(t,China,All,null);
                Check(csv.Contains("2026-06-15,0,600,0,600")&&csv.Contains("2026-06-16,0,1200,0,1200"));
                Check(Exporter.Detail(new Book(d).Items,China,Span.Day(new DateTime(2026,6,15),China)).Contains("2026-06-16 04:00:00+08:00,600,"));
                Check(Exporter.Detail(new Book(d).Items,China,All).Contains("2026-06-16 04:20:00+08:00,1800,"));
            });
            Test("只有开始 → 0 秒、待核对 1；下一次整份导入 → 新增 1、重复 1、30 分钟",()=>{
                var d=Import(One);Eq(0,Seconds(d));Eq(1,new Book(d).Issues.Count);
                var p=Importer.Preview(Both,d);Eq(1,p.Add.Count);Eq(1,p.Duplicates);p.Apply(d,Time("22:00"));Eq(1800,Seconds(d));Eq(0,new Book(d).Issues.Count);Import(Both,d);Eq(1800,Seconds(d));
            });
            Test("乱序、空行、CRLF、BOM、同文件重复 → 2 条新事件、1 条重复、30 分钟",()=>{
                var d=new Ledger();var p=Importer.Preview("\uFEFF"+Zero+"\r\n \n"+One+"\r"+One,d);
                Eq(2,p.Add.Count);Eq(1,p.Duplicates);Eq(0,p.Warnings);p.Apply(d,Time("22:00"));Eq(1800,Seconds(d));
            });
            Test("Z、+08:00、-04:00 表达同一时刻时去重；按 UTC 而非本地字符串排序",()=>{
                var p=Importer.Preview("0,2026-06-15 09:10:00-04:00\n1,2026-06-15 12:40:00Z\n"+Both,new Ledger());
                Eq(2,p.Duplicates);var d=new Ledger();p.Apply(d,Time("22:00"));Eq(1800,Seconds(d));Eq(0,p.Warnings);
            });
            Test("坏行（日期、时区、首列、分隔符、缺少偏移等）逐行定位，重复导入不重复留存",()=>{
                string input="bad\n2,2026-06-15 21:10:00+08:00\n1，2026-06-15 22:09:00+08:00\n1,2026-02-30 21:01:00+08:00\n0,2026-06-15 21:10:00\n1,2026-06-15 20:00:00+16:00\n"+Both;
                var p=Importer.Preview(input,new Ledger());Eq(6,p.BadCount);Eq(6,p.Warnings);Eq(2,p.Add.Count);
                Check(p.Lines.Take(6).All(l=>l.Reason.Length>0 && l.Warning));Eq(5,p.Lines[4].Number);
                var d=Import(input);Import(input,d);Eq(6,d.Bad.Count);Eq(1800,Seconds(d));Eq(6,new Book(d).Issues.Count);
            });
            Test("连续开始、孤立结束 → 保留 2 个异常，仅最近的完整配对计入；后导入可补齐",()=>{
                var d=Import("0,2026-06-15 19:00:00+08:00\n1,2026-06-15 20:00:00+08:00\n"+Both);
                Eq(1800,Seconds(d));Eq(2,new Book(d).Issues.Count);
                Import("1,2026-06-15 18:50:00+08:00\n0,2026-06-15 20:05:00+08:00",d);
                Eq(2700,Seconds(d));Eq(0,new Book(d).Issues.Count);
            });
            Test("超出 12 小时暂不计入，确认后保留，重导不会加倍，撤销后回到待核对",()=>{
                string input="1,2026-06-15 00:00:00+08:00\n0,2026-06-15 12:00:01+08:00";
                var d=Import(input);Eq(0,Seconds(d));var row=new Book(d).Issues.Single();
                d.Revise(row,new Period(true,row.A.Value,row.B.Value,"已确认"),Time("22:00"),China);
                Import(input,d);Eq(43201,Seconds(d));d.Changes.Clear();Eq(0,Seconds(d));Eq(1,new Book(d).Issues.Count);
                Eq(43200,Seconds(Import(input.Replace("12:00:01","12:00:00"))));
            });
            Test("同秒开始与结束不推算时长；相邻两段同秒交接保持连续",()=>{
                var d=Import(One+"\n"+One.Replace("1,","0,"));Eq(0,Seconds(d));Eq(1,new Book(d).Issues.Count);
                Eq(3600,Seconds(Import(Both+"1,2026-06-15 21:10:00+08:00\n0,2026-06-15 21:40:00+08:00")));
            });
            Test("先做单端重叠合并，电脑 60、手机 30、重叠 20、总计仍为 70 分钟",()=>{
                var d=Standard();d.Periods.Add(new Period(false,Time("20:01"),Time("20:55"),"手动补录"));
                d.Periods.Add(new Period(true,Time("20:45"),Time("21:03"),"手动补录"));
                AssertStandard(d);Eq(4200,TimelineOf(d).Query(All,new Period(false,Time("20:15"),Time("20:59"),"实时")).Total);
            });
            Test("预览不改账本，确认导入保留预览期间新增的电脑记录",()=>{
                var d=new Ledger();var p=Importer.Preview(Both,d);Eq(0,d.Events.Count);
                d.Periods.Add(new Period(false,Time("20:00"),Time("21:00"),"电脑监测"));
                p.Apply(d,Time("21:20"));AssertStandard(d);
            });
            Test("修正、再修正、忽略、重导、撤销：两个原始手机事件始终保留",()=>{
                var d=Import(Both);var r=new Book(d).Items.Single();
                d.Revise(r,new Period(true,Time("20:50"),Time("21:10"),"手动修正"),Time("22:00"),China);
                Import(Both,d);Eq(1200,Seconds(d));r=new Book(d).Items.Single();
                d.Revise(r,new Period(true,Time("20:55"),Time("21:10"),"手动修正"),Time("22:00"),China);Eq(900,Seconds(d));
                d.Revise(new Book(d).Items.Single(),null,Time("22:00"),China);Import(Both,d);
                Eq(0,Seconds(d));Eq(2,d.Events.Count);Eq(1,d.Changes.Count);d.Changes.Clear();Eq(1800,Seconds(d));
            });
            Test("手动补齐缺失结束、修复坏行且重复导入均不翻倍",()=>{
                var d=Import(One+"\n坏行");var book=new Book(d);
                foreach(var row in book.Issues)d.Revise(row,new Period(true,Time("20:40"),Time("21:10"),"手动修正"),Time("22:00"),China);
                Import(One+"\n坏行",d);Eq(0,new Book(d).Issues.Count);Eq(1800,Seconds(d));
            });
            Test("周一、月初及跨年 04:00 为新周期，跨界前后不丢秒",()=>{
                var d=new Ledger();d.Periods.Add(new Period(false,At("2026-06-01 03:30"),At("2026-06-01 04:45"),"手动补录"));
                var t=TimelineOf(d);var date=new DateTime(2026,6,1);
                Eq(2700,t.Query(Span.Calendar(0,date,China)).Total);Eq(2700,t.Query(Span.Calendar(1,date.AddDays(6),China)).Total);
                Eq(2700,t.Query(Span.Calendar(2,date,China)).Total);Eq(4500,t.Query(Span.Calendar(3,date,China)).Total);
                d.Periods.Add(new Period(false,At("2027-01-01 03:59"),At("2027-01-01 04:01"),"手动补录"));
                Eq(60,TimelineOf(d).Query(Span.Calendar(2,new DateTime(2027,1,1),China)).Total);
            });
            Test("夏令时 23/25 小时日；拒绝不存在的本地时间及未指定偏移的重复时刻",()=>{
                var ny=TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
                Eq(23*3600,Span.Day(new DateTime(2026,3,7),ny).Length);Eq(25*3600,Span.Day(new DateTime(2026,10,31),ny).Length);
                Throws<FormatException>(()=>Clock.ReadLocal("2026-03-08 02:30:00",ny));
                Throws<FormatException>(()=>Clock.ReadLocal("2026-11-01 01:30:00",ny));
                Eq(3600,Clock.ReadLocal("2026-11-01 01:30:00-05:00",ny)-Clock.ReadLocal("2026-11-01 01:30:00-04:00",ny));
            });
            Test("读文件不改原内容；非法 UTF-8 拒绝；两种 CSV 可读、UTF-8 BOM、精确到秒",()=>{
                string path=Path.Combine(Dir(),"StarRail.txt");File.WriteAllText(path,Both,new UTF8Encoding(true));
                byte[] original=File.ReadAllBytes(path);var d=Import(Importer.ReadFile(path));Eq(1800,Seconds(d));
                Check(original.SequenceEqual(File.ReadAllBytes(path)));File.WriteAllBytes(path,new byte[]{0xFF,0xFE});Throws<IOException>(()=>Importer.ReadFile(path));
                d=Standard();string csv=Path.Combine(tmp,"daily.csv");
                Exporter.Save(csv,Exporter.Daily(TimelineOf(d),China,All,null));Check(File.ReadAllBytes(csv).Take(3).SequenceEqual(new byte[]{239,187,191}));
                Check(File.ReadAllText(csv).Contains("2026-06-15,3600,1800,1200,4200"));
                Check(Exporter.Detail(new Book(d).Items,China,All).Contains("20:40:00+08:00"));Throws<IOException>(()=>Exporter.Save(path,"refuse"));
            });
            Test("进程精确匹配 StarRail.exe，排除启动器、相似名、最小化和不可见窗口",()=>{
                Check(Foreground.Matches(@"C:\Games\StarRail.exe",true,false));Check(Foreground.Matches("STARRAIL.EXE",true,false));
                foreach(string name in new[]{"StarRailLauncher.exe","launcher.exe","StarRail.exe.old","HYP.exe","StarRail","xStarRail.exe",null})
                    Check(!Foreground.Matches(name,true,false));
                Check(!Foreground.Matches("StarRail.exe",true,true));Check(!Foreground.Matches("StarRail.exe",false,false));
            });
            Test("模拟逐秒前台、挂机、切走、切回、游戏退出 → 2 段共 90 秒",()=>{
                using(var e=new Recorder(new MemoryStore()))
                {Series(e,0,59);Sim(e,60,false);Sim(e,125,false);Series(e,150,179);Sim(e,180,false);Eq(90,Seconds(e.Get().Data));Eq(2,e.Get().Data.Periods.Count);}
            });
            Test("模拟锁屏和解锁、断开会话 → 锁定期间即使前台判断为真也不计",()=>{
                using(var e=new Recorder(new MemoryStore()))
                {
                    Series(e,0,9);e.Boundary(Gate.Locked);Sim(e,10,true,Gate.Locked);Sim(e,65,true,Gate.Locked);Sim(e,66,true,Gate.Disconnected);
                    e.Boundary(Gate.Open);Series(e,101,110);e.Pause(true);Eq(18,Seconds(e.Get().Data));
                }
            });
            Test("模拟休眠、唤醒及漏收系统通知的长间隙 → 共 12 秒，未计睡眠",()=>{
                using(var e=new Recorder(new MemoryStore()))
                {
                    Series(e,0,4);e.Boundary(Gate.Sleeping);Sim(e,3600,true,Gate.Sleeping,4);e.Boundary(Gate.Open);
                    Series(e,3601,3605);Series(e,7200,7204);e.Pause(true);Eq(12,Seconds(e.Get().Data));Eq(3,e.Get().Data.Periods.Count);
                }
            });
            Test("暂停、恢复、向后调时和短暂停机均不会补算离线时长",()=>{
                using(var e=new Recorder(new MemoryStore()))
                {
                    Series(e,1,6);e.Pause(true);Series(e,7,90);e.Pause(false);Series(e,101,106);
                    Sim(e,95);Sim(e,97,true,Gate.Open,95);e.Pause(true);Eq(10,Seconds(e.Get().Data));
                }
            });
            Test("模拟进程崩溃：实际写入采样文件，重新打开仅恢复到末笔 8 秒，同一 ID 不重复",()=>{
                string dir=Dir();var store=new LocalStore(dir);var a=new Recorder(store);Series(a,0,8);
                Period last=store.Checkpoint();Eq(8,last.B-last.A);store.Dispose(); // 故意跳过 Recorder.Dispose，模拟异常终止
                using(var b=new Recorder(new LocalStore(dir)))
                {
                    Check(b.Recovered);Eq(8,Seconds(b.Get().Data));Series(b,10000,10005);b.Pause(true);Eq(13,Seconds(b.Get().Data));
                }
                using(var f=new LocalStore(dir)){f.Mark(last);}
                using(var c=new Recorder(new LocalStore(dir))) {Eq(13,Seconds(c.Get().Data));Eq(2,c.Get().Data.Periods.Count);}
            });
            Test("真正关闭并重开存储，缺失结束跨重启补齐，原始事件和忽略状态保留",()=>{
                string path=Dir();
                using(var a=new Recorder(new LocalStore(path)))
                {
                    a.Edit(d=>Import(One+"\n错误记录",d));
                    var issue=new Book(a.Get().Data).Issues.Single(r=>r.Source=="格式错误");
                    a.Edit(d=>d.Revise(issue,null,Time("23:00"),China));
                }
                using(var b=new Recorder(new LocalStore(path)))
                {
                    Eq(0,Seconds(b.Get().Data));b.Edit(d=>Import(Both+"\n错误记录",d));Eq(1800,Seconds(b.Get().Data));
                    Eq(0,new Book(b.Get().Data).Issues.Count);Eq(2,b.Get().Data.Events.Count);Eq(1,b.Get().Data.Changes.Count);
                }
            });
            Test("独占写锁、原子备份与损坏保护；拒绝加载损坏文件且不覆盖原文件",()=>{
                string dir=Dir();using(var s=new LocalStore(dir))
                {
                    Throws<IOException>(()=>new LocalStore(dir));s.Save(Standard());s.Save(Import(Both));
                    AssertStandard(LocalStore.Load<Ledger>(s.Backup));File.WriteAllText(s.MainFile,"{invalid");
                    Throws<IOException>(()=>s.Read());Check(File.ReadAllText(s.MainFile)=="{invalid");
                }
            });
            Test("随机对照：固定种子 500 组，逐秒枚举核对同端合并、交集、裁剪与实时段",()=>{
                Random rnd=new Random(195721);for(int k=0;k<500;++k)
                {
                    var rows=new List<Row>();bool[,] bits=new bool[2,500];
                    for(int j=0;j<26;++j)
                    {
                        int a=rnd.Next(0,499),b=Math.Min(500,a+rnd.Next(1,80)),p=rnd.Next(2);
                        rows.Add(Row.From(new Period(p==1,a,b,"test"),null));for(int m=a;m<b;m++)bits[p,m]=true;
                    }
                    int start=rnd.Next(0,450),end=rnd.Next(start+1,501);var live=new Period(false,234,302,"live");
                    var t=new Timeline(rows).Query(new Span(start,end),live);
                    long pc=0,phone=0,both=0;
                    for(int m=start;m<end;++m){bool on=bits[0,m]||(m>=234&&m<302);if(on)pc++;if(bits[1,m])phone++;if(on&&bits[1,m])both++;}
                    Eq(pc,t.Pc);Eq(phone,t.Phone);Eq(both,t.Overlap);Eq(pc+phone-both,t.Total);
                }
            });
            Test("模拟写入失败：暂停并保留最后落盘的采样，恢复后不追记失败期间",()=>{
                var bad=new FailingStore();
                using(var e=new Recorder(bad))
                {
                    Series(e,0,7);bad.Fail=true;Sim(e,8);
                    Check(e.Get().Paused&&!String.IsNullOrEmpty(e.Get().Error));Eq(7,bad.Checkpoint().B-bad.Checkpoint().A);
                    Throws<IOException>(()=>e.Edit(d=>Import(Both,d)));Eq(0,e.Get().Data.Events.Count);
                    Sim(e,40);bad.Fail=false;e.Pause(false);Check(!e.Get().Paused);Series(e,80,84);e.Pause(true);
                    Eq(11,Seconds(e.Get().Data));
                }
            });
            Test("长历史：24,000 条乱序事件预览、落盘重开、整份去重、逐日本地拆分",()=>{
                const int pairs=12000;var text=new StringBuilder();long origin=Time("04:00");
                for(int i=pairs-1;i>=0;--i)
                {
                    text.Append("0,").Append(Clock.OffsetStamp(origin+3600*i+1200,China)).AppendLine();
                    text.Append("1,").Append(Clock.OffsetStamp(origin+3600*i,China)).AppendLine();
                }
                Ledger d=Import(text.ToString());Eq(pairs*1200,Seconds(d));var path=Dir();
                using(var st=new LocalStore(path))st.Save(d);
                using(var st=new LocalStore(path))
                {
                    var saved=st.Read();var again=Importer.Preview(text.ToString(),saved);
                    Eq(pairs*2,again.Duplicates);Eq(0,again.TotalChanges);Eq(0,again.Warnings);
                    var days=TimelineOf(saved).Days(China,All);Eq(500,days.Count);Eq(pairs*1200,days.Sum(k=>k.Value.Total));
                }
            });
            Test("按日交集：两端均跨过 04:00，日合计之和等于全时段并集",()=>{
                var d=Import("1,2026-06-16 03:50:00+08:00\n0,2026-06-16 04:20:00+08:00");
                d.Periods.Add(new Period(false,At("2026-06-16 03:40"),At("2026-06-16 04:10"),"电脑监测"));
                var t=TimelineOf(d);var days=t.Days(China,All);
                Eq(1200,days.First().Value.Total);Eq(1200,days.Last().Value.Total);
                Eq(600,days.First().Value.Overlap);Eq(600,days.Last().Value.Overlap);
                Eq(2400,days.Values.Sum(v=>v.Total));Eq(t.Query(All).Total,days.Values.Sum(v=>v.Total));
            });
            Test("重新排序历史事件：后到的开始和结束可将原来的长段重新拆成两段",()=>{
                var d=Import("1,2026-06-15 08:00:00+08:00\n0,2026-06-15 22:00:00+08:00");
                Eq(0,Seconds(d));Eq(1,new Book(d).Issues.Count);
                Import("1,2026-06-15 21:00:00+08:00\n0,2026-06-15 09:00:00+08:00",d);
                Eq(7200,Seconds(d));Eq(0,new Book(d).Issues.Count);
            });
            Test("前 5 份 UTF-8 示例原文件复测，长段、孤立、坏行和漏记按预期归类",()=>{
                Func<string,string> read=name=>Importer.ReadFile(Path.Combine("samples",name+".txt"));
                var d=Import(read("01-只有开始"));
                Eq(0,Seconds(d));Import(read("StarRail"),d);Eq(1800,Seconds(d));
                d.Periods.Add(new Period(false,Time("20:00"),Time("21:00"),"验收电脑段"));
                Import(read("StarRail"),d);AssertStandard(d);
                var midnight=TimelineOf(Import(read("02-跨午夜"))).Days(China,All);
                Eq(1,midnight.Count);Eq(1800,midnight.First().Value.Total);
                var mixed=Import(read("03-乱序与重复"));Eq(2,mixed.Events.Count);Eq(1800,Seconds(mixed));
                var problems=Import(read("04-待核对"));Eq(0,Seconds(problems));
                var list=new Book(problems).Issues;Eq(6,list.Count);Eq(2,problems.Bad.Count);
                foreach(var source in new[]{"连续开始","缺失结束","时段过长","孤立结束","格式错误"})Check(list.Any(r=>r.Source==source),source);
            });
        }
        public static int Main(string[] args)
        {
            Console.OutputEncoding=new UTF8Encoding(false);
            tmp=Path.Combine(Path.GetTempPath(),"aha-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);
            try
            {
                Line("aha · 核心功能固定数据验收");
                Line("测试时间 "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")+"  |  CLR "+Environment.Version+"  |  "+(Environment.Is64BitProcess?"x64":"x86"));
                Line("数据仅在内存和独立临时目录中，锁屏与休眠采用模拟采样；没有操作真实手机或游戏。");
                Tests();Line("合计 "+(passed+failed)+" 项，通过 "+passed+" 项，失败 "+failed+" 项。");
                if(args.Length>0) File.WriteAllText(args[0],Log.ToString(),new UTF8Encoding(true));
                return failed==0?0:1;
            }
            finally
            {
                if(Path.GetDirectoryName(tmp).TrimEnd('\\')==Path.GetTempPath().TrimEnd('\\') && Path.GetFileName(tmp).StartsWith("aha-test-"))
                    Directory.Delete(tmp,true);
            }
        }
    }
}
