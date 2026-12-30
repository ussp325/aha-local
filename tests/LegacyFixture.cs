using System;
using System.IO;
using System.Linq;
using Aha;

// 使用已发行的 aha 1.0.0 生成兼容性测试样例。仅写入新的临时目录。
// 普通的 test.cmd 直接使用随附样例，不依赖旧版程序。
class LegacyFixture
{
    public static int Main(string[] args)
    {
        if(typeof(Ledger).Assembly.GetName().Version.ToString()!="1.0.0.0"||args.Length!=1)return 1;
        string root=Path.Combine(Path.GetTempPath(),"aha-v1-fixture-"+Guid.NewGuid().ToString("N"));
        var zone=TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        Func<string,long> t=x=>Clock.ReadLocal("2026-06-15 "+x,zone);
        try
        {
            using(var store=new LocalStore(root))
            {
                var d=new Ledger();
                var txt="1,2026-06-15 20:40:00+08:00\n0,2026-06-15 21:10:00+08:00\n错误行\n1,2026-06-16 12:10:00+08:00";
                Importer.Preview(txt,d).Apply(d,t("22:00")+86400);
                d.Periods.Add(new Period("pc-good",false,t("20:00"),t("21:00"),"电脑监测"));
                d.Periods.Add(new Period("pc-error",false,t("08:00"),t("09:00"),"手动补录"));
                d.Revise(new Book(d).Items.Single(x=>x.Source=="手动补录"),null,t("22:00"),zone);
                d.LongHours=16;
                store.Save(d);
                File.Copy(store.MainFile,args[0],false);
                Console.WriteLine("Wrote isolated test data via "+typeof(Ledger).Assembly.FullName);
            }
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        return 0;
    }
}
