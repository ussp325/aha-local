using System;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Aha
{
    public sealed partial class Dashboard
    {
        Covers covers;
        CoverArt mainArt,smallArt;
        public int BackgroundIndex {get{return covers.Index;}}
        public string BackgroundTitle {get{return covers.Title;}}
        void SetupCovers()
        {
            covers=new Covers(services&&!demo?folder:null);
            mainArt=new CoverArt(covers,false);smallArt=new CoverArt(covers,true);
            Shell.V<Grid>("Scene").Children.Add(mainArt);
            CalendarView.V<Grid>("Sky").Children.Add(smallArt);
            Home.Tap("Wallpaper",ChooseCover);
            Shell.Tap("QuickGallery",ChooseCover);
            if(covers.Warning!=null)Loaded+=(s,e)=>Toast(covers.Warning);
            ApplyCover();
        }
        void ApplyCover()
        {
            mainArt.InvalidateVisual();smallArt.InvalidateVisual();
            Home.Txt("PictureName").Text=BackgroundTitle;
            Home.Btn("Wallpaper").ToolTip="背景图库  Ctrl+B\n"+BackgroundTitle;
            Shell.Btn("QuickGallery").ToolTip=Home.Btn("Wallpaper").ToolTip;
        }
        void ChooseCover(){CreateCoverDialog().ShowDialog();}
        public Window CreateCoverDialog()
        {
            var win=new Window();
            UI.WindowBase(win,"aha · 本地图库",540,235,510,225,IsLoaded?this:null);
            var pane=UI.Part("Gallery");win.Content=pane;
            pane.Txt("Result").Text="当前使用   "+BackgroundTitle;
            pane.Txt("How").Text=demo?"演示模式只在当前窗口中保留修改。":"选择本机 JPG 或 PNG 图片，最大 20 MiB。";
            Action done=()=>{ApplyCover();win.DialogResult=true;};
            pane.Tap("Reset",()=>{covers.Reset();done();});
            pane.Tap("Local",()=>{
                var picker=new OpenFileDialog{Title="选择本地背景图片",Filter="背景图片|*.jpg;*.jpeg;*.png",CheckFileExists=true,Multiselect=false};
                if(picker.ShowDialog(win)==true){covers.ChooseFile(picker.FileName);done();}
            });
            pane.Tap("Close",()=>win.Close());
            return win;
        }
    }
}
