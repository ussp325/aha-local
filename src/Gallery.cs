using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Aha
{
    public sealed partial class Dashboard
    {
        Covers covers;
        CoverArt mainArt,smallArt;
        public ArtRefresh Artwork {get;private set;}
        public int BackgroundIndex {get{return covers.Index;}}
        public string BackgroundTitle {get{return covers.Title(covers.Index);}}
        public int CurrentPictureCount {get{return covers.Available;}}
        void SetupCovers(IArtTransport network)
        {
            string local=services&&!demo?folder:null;
            Artwork=new ArtRefresh(new ArtStore(local),demo?null:network);
            covers=new Covers(local,Artwork.Pack);
            mainArt=new CoverArt(covers,false);smallArt=new CoverArt(covers,true);
            Shell.V<Grid>("Scene").Children.Add(mainArt);
            CalendarView.V<Grid>("Sky").Children.Add(smallArt);
            Home.Tap("Wallpaper",ChooseCover);Home.Tap("PrevCover",()=>Step(-1));Home.Tap("NextCover",()=>Step(1));
            Shell.Tap("QuickGallery",ChooseCover);
            if(covers.Warning!=null)Loaded+=(s,e)=>Toast(covers.Warning);
            Artwork.Changed+=()=>{
                if(closing||Artwork.Pack==covers.Pack)return;
                try{covers.Adopt(Artwork.Pack);ApplyCover();}
                catch(Exception){Toast("背景暂时无法显示，保留上次选择。");}
            };
            Closed+=(s,e)=>Artwork.Dispose();
            ApplyCover();
        }
        async void CheckArtwork(bool forced)
        {
            if(closing||Artwork.Busy||!Artwork.Available||(!forced&&!Artwork.Due))return;
            try{await Artwork.Check(forced);}
            catch(Exception){if(!closing&&forced)Toast("暂时无法更新，已保留原背景。");}
        }
        void Step(int delta)
        {
            // 首页快捷切换只在经典及当期图之间移动，往期和本地图由选择器提供。
            int size=covers.Available+1;
            int index=(Covers.Slot(covers.Index)+1+delta+size)%size;
            ChooseBackground(index==0?0:covers.DynamicIndex(index-1));
        }
        public void ChooseBackground(int n){covers.Choose(n);ApplyCover();}
        void ApplyCover()
        {
            mainArt.InvalidateVisual();smallArt.InvalidateVisual();
            Home.V<StackPanel>("Campaign").See(covers.ArtKind(covers.Index)==1);
            Home.Txt("PictureName").Text=BackgroundTitle;
            Home.Btn("Wallpaper").ToolTip="背景图库  Ctrl+B\n"+BackgroundTitle+(covers.Cycling?"   ·   本期轮换":"");
            Shell.Btn("QuickGallery").ToolTip=Home.Btn("Wallpaper").ToolTip+"\n上一张 / 下一张   Ctrl+← / →";
        }
        void ChooseCover(){CreateCoverDialog().ShowDialog();}
        public Window CreateCoverDialog()
        {
            var win=new Window();
            UI.WindowBase(win,"aha · 背景图库",884,615,660,474,IsLoaded?this:null);
            var pane=UI.Part("Gallery");win.Content=pane;
            var current=pane.V<System.Windows.Controls.Primitives.UniformGrid>("Current");
            var other=pane.V<System.Windows.Controls.Primitives.UniformGrid>("Other");
            var tick=pane.V<CheckBox>("Auto");
            var refresh=pane.Btn("Check");
            var rotate=pane.Btn("Rotation");
            tick.IsChecked=Artwork.Automatic;
            tick.IsEnabled=Artwork.Available;
            pane.Txt("How").Text=Artwork.Available?
                "启动时检查，之后每 6 小时一次。仅获取国服启动器的清单和星铁静态图片，不上传游玩记录。":
                "正式窗口可自动获取国服启动器的宣传图和角色图。这里的选择仅在本次演示中生效。";
            Action done=()=>{ApplyCover();win.DialogResult=true;};
            Action<Panel,int> item=(grid,code)=>{
                bool selected=code==covers.Index&&!covers.Cycling;
                var picture=new Image{Source=covers.At(code,430),Stretch=Stretch.UniformToFill,Height=98};
                RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
                var content=new StackPanel();
                content.Children.Add(new Grid{Height=98,ClipToBounds=true,Children={picture}});
                var title=covers.Title(code);
                content.Children.Add(new Viewbox{StretchDirection=StretchDirection.DownOnly,Height=21,Margin=new Thickness(2,7,2,3),
                    Child=new TextBlock{Text=(selected?"✓  ":"")+title,FontSize=13,FontWeight=FontWeights.Medium,
                    Foreground=Paint.B(selected?"#FFE0A6":"#DFE7F5")}});
                var key=new Button{Content=content,Margin=new Thickness(4),Padding=new Thickness(4),
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,BorderThickness=new Thickness(selected?1.5:1),
                    Background=Paint.B(selected?"#37312B":"#171F2C"),BorderBrush=Paint.B(selected?"#F6CE84":"#364057"),
                    ToolTip=title+(Covers.Follows(code)?"\n跟随国服清单的第 "+(Covers.Slot(code)+1)+" 张更新":"\n固定图片，不随本期内容更换")};
                System.Windows.Automation.AutomationProperties.SetName(key,title);
                key.Click+=(sender,e)=>UI.Try(win,()=>{covers.Choose(code);done();});
                grid.Children.Add(key);
            };
            ArtPack shown=null;
            Action rebuild=()=>{
                current.Children.Clear();other.Children.Clear();item(current,0);
                for(int i=0;i<covers.Available;i++)item(current,covers.DynamicIndex(i));
                for(int i=4;i<=6;i++)item(other,i);
                shown=covers.Pack;
                pane.Txt("Count").Text=covers.Available+" 张"+(shown==null?"内置备用图":"启动器图片");
            };
            Action refreshUI=()=>{
                refresh.IsEnabled=Artwork.Available&&!Artwork.Busy;
                refresh.Content=Artwork.Busy?"检查中…":"检查更新";
                pane.Txt("Result").Text=Artwork.Status;
                if(shown!=covers.Pack)rebuild();
            };
            rebuild();refreshUI();
            win.Loaded+=(s,e)=>{Artwork.Changed+=refreshUI;refreshUI();};
            win.Closed+=(s,e)=>Artwork.Changed-=refreshUI;
            tick.Click+=(s,e)=>{
                UI.Try(win,()=>{Artwork.SetAutomatic(tick.IsChecked==true);if(Artwork.Automatic)CheckArtwork(false);});
                tick.IsChecked=Artwork.Automatic;
            };
            refresh.Click+=(s,e)=>CheckArtwork(true);
            rotate.Content=covers.Cycling?"✓  本期轮换中":"开启本期轮换";
            rotate.Click+=(s,e)=>UI.Try(win,()=>{covers.Cycle();done();});
            pane.Tap("Local",()=>{
                var dialog=new OpenFileDialog{Title="选择本地背景图片",Filter="背景图片|*.jpg;*.jpeg;*.png",CheckFileExists=true,Multiselect=false};
                if(dialog.ShowDialog(win)==true){covers.ChooseFile(dialog.FileName);done();}
            });
            pane.Tap("Close",()=>win.Close());
            pane.SizeChanged+=(s,e)=>{
                double width=e.NewSize.Width;
                int cols=width>=818?4:width>=612?3:2;
                foreach(var g in new[]{current,other})
                {
                    g.Columns=cols;g.Rows=0;
                    // UniformGrid 在只有一行且不满列数时仍保留统一卡片宽度。
                }
                var top=pane.V<Grid>("Banner");
                double scale=Math.Min(1,width/788.0);
                top.LayoutTransform=scale>=1?Transform.Identity:new ScaleTransform(scale,scale);
                pane.V<Grid>("Foot").LayoutTransform=top.LayoutTransform;
            };
            return win;
        }
    }
}
