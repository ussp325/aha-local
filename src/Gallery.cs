using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace Aha
{
    public sealed partial class Dashboard
    {
        Covers covers;
        CoverArt mainArt,smallArt;
        public int BackgroundIndex {get{return covers.Index;}}
        public string BackgroundTitle {get{return covers.Title(BackgroundIndex);}}
        void SetupCovers()
        {
            covers=new Covers(services&&!demo?folder:null);
            mainArt=new CoverArt(covers,false);smallArt=new CoverArt(covers,true);
            Shell.V<Grid>("Scene").Children.Add(mainArt);
            CalendarView.V<Grid>("Sky").Children.Add(smallArt);
            Home.Tap("Wallpaper",ChooseCover);Home.Tap("PrevCover",()=>Step(-1));Home.Tap("NextCover",()=>Step(1));
            Shell.Tap("QuickGallery",ChooseCover);
            if(covers.Warning!=null)Loaded+=(s,e)=>Toast(covers.Warning);
            ApplyCover();
        }
        void Step(int delta)
        {
            int length=Covers.Titles.Length;
            int from=covers.Index<0?(delta>0?-1:0):covers.Index;
            ChooseBackground((from+delta+length)%length);
        }
        public void ChooseBackground(int n){covers.Choose(n);ApplyCover();}
        void ApplyCover()
        {
            mainArt.InvalidateVisual();smallArt.InvalidateVisual();
            Home.Txt("PictureName").Text=BackgroundTitle;
            Home.Btn("Wallpaper").ToolTip="背景图库  Ctrl+B\n"+BackgroundTitle;
            Shell.Btn("QuickGallery").ToolTip=Home.Btn("Wallpaper").ToolTip+"\n上一张 / 下一张   Ctrl+← / →";
        }
        void ChooseCover(){CreateCoverDialog().ShowDialog();}
        public Window CreateCoverDialog()
        {
            var win=new Window();
            UI.WindowBase(win,"aha · 本地图库",847,378,628,347,IsLoaded?this:null);
            var pane=UI.Part("Gallery");win.Content=pane;
            var current=pane.V<System.Windows.Controls.Primitives.UniformGrid>("Current");
            pane.Txt("Result").Text="当前使用   "+BackgroundTitle;
            pane.Txt("How").Text=demo?"演示模式只在当前窗口中保留修改。":"选一张内置背景或使用自己的图片。所有背景仅保存在本机。";
            Action done=()=>{ApplyCover();win.DialogResult=true;};
            for(int i=0;i<Covers.Titles.Length;i++)
            {
                int code=i;bool selected=code==covers.Index;
                var picture=new Image{Source=Sky.Draw(code,416),Stretch=Stretch.UniformToFill,Height=106};
                RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
                var content=new StackPanel();
                content.Children.Add(new Grid{Height=106,ClipToBounds=true,Children={picture}});
                var title=covers.Title(code);
                content.Children.Add(new TextBlock{Text=(selected?"✓  ":"")+title,HorizontalAlignment=HorizontalAlignment.Center,
                    FontSize=14,FontWeight=FontWeights.Medium,Margin=new Thickness(2,9,2,6),
                    Foreground=Paint.B(selected?"#FFE0A6":"#DFE7F5")});
                var key=new Button{Content=content,Margin=new Thickness(4),Padding=new Thickness(4),
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,BorderThickness=new Thickness(selected?1.5:1),
                    Background=Paint.B(selected?"#37312B":"#171F2C"),BorderBrush=Paint.B(selected?"#F6CE84":"#364057"),ToolTip=title};
                System.Windows.Automation.AutomationProperties.SetName(key,title);
                key.Click+=(sender,e)=>UI.Try(win,()=>{covers.Choose(code);done();});
                current.Children.Add(key);
            }
            pane.Tap("Local",()=>{
                var picker=new OpenFileDialog{Title="选择本地背景图片",Filter="背景图片|*.jpg;*.jpeg;*.png",CheckFileExists=true,Multiselect=false};
                if(picker.ShowDialog(win)==true){covers.ChooseFile(picker.FileName);done();}
            });
            pane.Tap("Close",()=>win.Close());
            return win;
        }
    }
}
