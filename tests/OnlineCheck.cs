using Aha;
using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

// 可选联网复核。只访问米哈游的公开清单和对应静态图片。始终使用新的隔离目录。
class OnlineCheck:IArtTransport
{
    readonly OfficialTransport wire=new OfficialTransport();
    readonly List<string> requests=new List<string>();
    readonly StringBuilder log=new StringBuilder();
    public byte[] Get(string url,int max,CancellationToken token)
    {
        requests.Add(url);
        var bytes=wire.Get(url,max,token);
        Write((url==ArtFeed.Endpoint?"清单":"图片")+"  "+bytes.Length+" 字节   "+url);
        return bytes;
    }
    void Write(string line){Console.WriteLine(line);log.AppendLine(line);}
    void Pass(bool value,string line){if(!value)throw new Exception(line);Write("[通过] "+line);}
    static void Render(Window window,int width,int height,string filename)
    {
        var element=(FrameworkElement)window.Content;
        var dim=new Size(width,height);
        for(int n=0;n<3;n++)
        {
            element.Measure(dim);element.Arrange(new Rect(dim));element.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(new Action(()=>{}),DispatcherPriority.ApplicationIdle);
        }
        var picture=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);picture.Render(element);
        var file=new PngBitmapEncoder();file.Frames.Add(BitmapFrame.Create(picture));
        using(var stream=File.Create(filename))file.Save(stream);
    }
    async Task Run(string folder,string preview)
    {
        Write("aha · 国服启动器公开清单实测    "+DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
        // 不显示窗口，不创建游戏监测器。让 WPF 在自身调度器上处理真实的后台更新。
        using(var timer=new Recorder(new MemoryStore()))
        {
            var dash=new Dashboard(timer,false,folder,true,null,this);
            Pass(dash.Artwork.Due&&dash.BackgroundIndex==0&&dash.ActiveProbe==null,"隔离设置首次启动为经典图，自动更新已开启，未监测真实窗口");
            bool updated=await dash.Artwork.Check(false);
            var pack=dash.Artwork.Pack;
            Pass(updated&&pack!=null&&pack.Count>0&&requests.Count==pack.Count+1,
                 "国服星铁清单与本期 "+(pack==null?0:pack.Count)+" 张静态背景下载、验证完成");
            for(int k=0;k<pack.Count;k++)
            {
                var image=Covers.Decode(pack.Frames[k]);Write("图片 "+(k+1)+"  "+image.PixelWidth+" × "+image.PixelHeight);
            }
            Pass(pack.Frames.All(x=>Covers.Decode(x).PixelWidth>=640),"所有图片使用系统 WPF 解码器成功打开");
            var next=new ArtStore(folder).Restore();
            Pass(next!=null&&next.Urls.SequenceEqual(pack.Urls)&&Enumerable.Range(0,pack.Count).All(i=>pack.Frames[i].SequenceEqual(next.Frames[i])),"重开离线缓存，逐张比对完整内容");
            int before=requests.Count;
            bool current=await dash.Artwork.Check(true);
            Pass(current&&Object.ReferenceEquals(dash.Artwork.Pack,pack)&&requests.Count==before+1,"再次检查只请求清单，相同图片免下载");
            var gallery=dash.CreateCoverDialog();var surface=(FrameworkElement)gallery.Content;
            Directory.CreateDirectory(preview);
            Render(gallery,868,574,Path.Combine(preview,"39-live-gallery.png"));
            Pass(surface.V<CheckBox>("Auto").IsChecked==true&&surface.Btn("Check").IsEnabled&&
                 surface.V<System.Windows.Controls.Primitives.UniformGrid>("Current").Children.Count==pack.Count+1&&dash.BackgroundIndex==0,
                 "背景图库含全部当期图和默认经典图，实测更新后经典图未被替换");
            gallery.Close();
            var user=new Covers(folder,next);
            for(int i=0;i<pack.Count;i++)
            {
                int key=user.DynamicIndex(i);
                dash.ChooseBackground(key);
                if(dash.BackgroundTitle!=user.Title(key)||dash.Home.Txt("PictureName").Text!=user.Title(key))
                    throw new Exception("切换当前背景未生效");
                Write("首页选择  "+dash.BackgroundTitle);
                if(i<3)Render(dash,1280,750,Path.Combine(preview,"40-live-"+(i+1)+".png"));
            }
            Pass(new Covers(folder,next).Index==dash.BackgroundIndex,"真实下载图片在首页逐张切换后，重开仍保留最后选择");
            dash.Close();
        }
    }
    [STAThread] public static int Main(string[] args)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        string dir=Path.Combine(Path.GetTempPath(),"aha-network-"+Guid.NewGuid().ToString("N"));
        string report=args.Length>0?args[0]:"online-results.txt";
        var runner=new OnlineCheck();
        try
        {
            int code=0;
            Thread.CurrentThread.CurrentCulture=Thread.CurrentThread.CurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("zh-CN");
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            UI.Init();
            app.Startup+=async (s,e)=>{
                try{await runner.Run(dir,Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report)),"preview"));}
                catch(Exception ex){runner.Write("[未通过] "+ex);code=1;}
                finally{app.Shutdown();}
            };
            app.Run();return code;
        }
        catch(Exception e){runner.Write("[未通过] "+e.ToString());return 1;}
        finally
        {
            if(Directory.Exists(dir))Directory.Delete(dir,true);
            File.WriteAllText(report,runner.log.ToString(),new UTF8Encoding(true));
        }
    }
}
