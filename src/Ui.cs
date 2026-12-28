using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Aha
{
    public static class UI
    {
        public const string Version="1.5.0 Local";
        public static ImageSource Logo;
        public static Stream Resource(string name)
        {
            var stream=typeof(UI).Assembly.GetManifestResourceStream(name);
            if(stream==null)throw new FileNotFoundException("找不到内嵌资源 "+name);
            return stream;
        }
        public static void Init()
        {
            using(var stream=Resource("Theme.xaml"))
                Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
            using(var stream=Resource("aha.ico"))
            {
                var image=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                Logo=image.Frames.OrderByDescending(f=>f.PixelWidth).First();Logo.Freeze();
            }
        }
        public static FrameworkElement Part(string name)
        {using(var stream=Resource(name+".xaml"))return (FrameworkElement)XamlReader.Load(stream);}
        public static T V<T>(this FrameworkElement root,string name) where T:class
        {
            var control=root.FindName(name) as T;
            if(control==null)throw new InvalidOperationException("界面元素缺失 "+name);
            return control;
        }
        public static void See(this FrameworkElement el,bool show){el.Visibility=show?Visibility.Visible:Visibility.Collapsed;}
        public static Button Btn(this FrameworkElement root,string name){return root.V<Button>(name);}
        public static TextBlock Txt(this FrameworkElement root,string name){return root.V<TextBlock>(name);}
        public static void Tap(this FrameworkElement root,string name,Action action)
        {
            var b=root.Btn(name);
            b.Click+=(s,e)=>Try(Window.GetWindow(root),action);
        }
        public static void Try(Window owner,Action action)
        {
            try{action();}
            catch(Exception error){Warn(owner,error.Message);}
        }
        public static void Warn(Window owner,string message)
        {
            if(owner==null || !owner.IsVisible)MessageBox.Show(message,"aha 提示",MessageBoxButton.OK,MessageBoxImage.Information);
            else MessageBox.Show(owner,message,"aha 提示",MessageBoxButton.OK,MessageBoxImage.Information);
        }
        public static bool Ask(Window owner,string message,string title)
        {
            return MessageBox.Show(owner,message,title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
        static void TintCaption(Window w)
        {
            // 旧版 Windows 不支持的属性会被忽略，保留系统自带的标题栏行为。
            try{
                var h=new WindowInteropHelper(w).Handle;
                int dark=1,navy=0x1D100B;
                if(DwmSetWindowAttribute(h,20,ref dark,4)!=0)DwmSetWindowAttribute(h,19,ref dark,4);
                DwmSetWindowAttribute(h,35,ref navy,4);
            }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
        }
        public static void WindowBase(Window w,string title,double width,double height,double minW,double minH,Window owner)
        {
            Rect desk=SystemParameters.WorkArea;
            w.Title=title;w.Icon=Logo;w.SourceInitialized+=(o,a)=>TintCaption(w);
            w.UseLayoutRounding=true;w.SnapsToDevicePixels=true;w.Language=XmlLanguage.GetLanguage("zh-CN");
            w.FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
            w.FontSize=14;w.Background=Paint.B("#0D1422");w.Foreground=Paint.B("#F0F4FF");
            w.MinWidth=Math.Min(minW,desk.Width);w.MinHeight=Math.Min(minH,desk.Height);
            w.Width=Math.Min(width,desk.Width-10);w.Height=Math.Min(height,desk.Height-10);
            if(owner!=null){w.Owner=owner;w.ShowInTaskbar=false;w.WindowStartupLocation=WindowStartupLocation.CenterOwner;}
            else w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
        }
        public static void Select(Button b,bool on)
        {
            bool tab=b.Style==Application.Current.FindResource("PageTab");
            b.Foreground=Paint.B(on?"#FFDEA7":tab?"#C4CCE0":"#B9C6DE");
            b.Background=Paint.B(on?(tab?"#00000000":"#273751"):"#00FFFFFF");
            b.BorderBrush=Paint.B(tab&&on?"#FFDA9B":"#00FFFFFF");
            b.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
        }
        public static void Column(DataGrid grid,string header,string key,double width,string color=null,bool bold=false)
        {
            var style=new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.FontSizeProperty,13.0));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
            style.Setters.Add(new Setter(TextBlock.ForegroundProperty,Paint.B(color??"#D6E1F3")));
            style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));
            style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(key)));
            if(bold)style.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.SemiBold));
            var c=new DataGridTextColumn{Header=header,Binding=new Binding(key),ElementStyle=style,Width=new DataGridLength(width,DataGridLengthUnitType.Star)};
            grid.Columns.Add(c);
        }
        public static string ClipboardData()
        {
            return FromClipboard(Clipboard.GetDataObject());
        }
        public static string FromClipboard(IDataObject source)
        {
            if(source!=null && source.GetDataPresent(DataFormats.FileDrop))return Importer.ReadFile(DroppedPath(source));
            if(source!=null && source.GetDataPresent(DataFormats.UnicodeText))
                return (string)source.GetData(DataFormats.UnicodeText);
            if(source!=null && source.GetDataPresent(DataFormats.Text))return (string)source.GetData(DataFormats.Text);
            throw new InvalidOperationException("剪贴板里没有文本。请先复制手机日志，或选择 StarRail.txt。");
        }
        public static string DroppedPath(IDataObject source)
        {
            var files=source.GetData(DataFormats.FileDrop) as string[];
            if(files==null||files.Length!=1||!File.Exists(files[0]))throw new IOException("请一次拖入一份文本日志。");
            return files[0];
        }
        public static void DragFiles(Window w,FrameworkElement cue,Action<string> open)
        {
            w.AllowDrop=true;
            w.PreviewDragOver+=(s,e)=>{
                bool valid=e.Data.GetDataPresent(DataFormats.FileDrop);
                e.Effects=valid?DragDropEffects.Copy:DragDropEffects.None;
                cue.See(valid);e.Handled=true;
            };
            w.PreviewDragLeave+=(s,e)=>cue.See(false);
            w.PreviewDrop+=(s,e)=>{
                cue.See(false);e.Handled=true;
                if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
                string file;
                try{file=DroppedPath(e.Data);}catch(Exception ex){Warn(w,ex.Message);return;}
                // 在 OLE 放下文件后再打开对话框，避免让文件管理器等待模态窗口关闭。
                w.Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(()=>Try(w,()=>open(file))));
            };
        }
        public static void Info(Window owner,string title,string message)
        {
            var window=new Window();WindowBase(window,"aha · "+title,570,402,385,280,owner);
            var pane=new DockPanel{Margin=new Thickness(21)};
            var close=new Button{Content="关闭",IsCancel=true,IsDefault=true,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,13,0,0)};
            DockPanel.SetDock(close,Dock.Bottom);pane.Children.Add(close);
            var heading=new TextBlock{Text=title,Style=(Style)Application.Current.FindResource("H2"),Margin=new Thickness(0,0,0,12)};
            DockPanel.SetDock(heading,Dock.Top);pane.Children.Add(heading);
            pane.Children.Add(new TextBox{Text=message,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalContentAlignment=VerticalAlignment.Top,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=14});
            window.Content=pane;close.Click+=(s,e)=>window.Close();window.ShowDialog();
        }
    }
    public sealed class ImportBox : Window
    {
        public readonly FrameworkElement View=UI.Part("Import");
        readonly Ledger original;
        readonly TextBox raw;
        readonly DataGrid table;
        readonly CheckBox warn;
        readonly Action<ImportPlan> commit;
        public ImportPlan Plan {get;private set;}
        string label="粘贴内容";
        public ImportBox(Window owner,Ledger current,Action<ImportPlan> save)
        {
            UI.WindowBase(this,"aha · 导入手机日志",816,599,650,445,owner);
            Content=View;original=current;commit=save;
            raw=View.V<TextBox>("Raw");table=View.V<DataGrid>("Rows");warn=View.V<CheckBox>("OnlyWarnings");
            UI.Column(table,"行号","Number",.58);
            UI.Column(table,"原文","Original",3.10);
            UI.Column(table,"识别结果","Result",1.04,"#F8D495",true);
            UI.Column(table,"说明","Reason",3.2);
            raw.TextChanged+=(s,e)=>View.Txt("Hint").See(raw.Text.Length==0);
            warn.Checked+=(s,e)=>SetRows();warn.Unchecked+=(s,e)=>SetRows();
            View.Tap("Back",Back);View.Tap("Apply",Submit);
            View.Tap("Paste",()=>LoadText(UI.ClipboardData(),"剪贴板"));
            View.Tap("Pick",()=>{
                var dialog=new OpenFileDialog{Title="选择 iPhone 日志",Filter="文本日志 (*.txt)|*.txt|所有文件 (*.*)|*.*",CheckFileExists=true,Multiselect=false};
                if(dialog.ShowDialog(this)==true) LoadPath(dialog.FileName);
            });
            UI.DragFiles(this,View.V<Border>("DropCue"),LoadPath);
            PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control && Plan==null){e.Handled=true;UI.Try(this,Submit);}
            };
            Loaded+=(s,e)=>{if(Plan==null)raw.Focus();};
        }
        public void LoadPath(string path){LoadText(Importer.ReadFile(path),Path.GetFileName(path));}
        public void LoadText(string text,string source)
        {
            label=source;
            Back();raw.Text=text;Preview();
        }
        void Back()
        {
            Plan=null;table.ItemsSource=null;
            View.V<Grid>("Input").See(true);View.V<Grid>("Preview").See(false);
            View.Txt("Heading").Text="导入手机日志";View.Txt("Source").Text="支持 UTF-8 文本。原文件只读，可反复导入。";
            View.Txt("Notice").Text="空行会跳过。Ctrl+Enter 预览，确认导入后才写入本机。";
            View.Btn("Apply").Content="预览";View.Btn("Back").See(false);
            raw.Focus();
        }
        void SetRows()
        {
            if(Plan==null)return;
            table.ItemsSource=warn.IsChecked==true? Plan.Lines.Where(r=>r.Warning).ToList():Plan.Lines;
        }
        public void Preview()
        {
            var result=Importer.Preview(raw.Text,original);
            if(result.Lines.Count==0)throw new IOException("日志是空的，请选择另一个文件或粘贴记录。");
            Plan=result;warn.IsChecked=false;
            View.V<Grid>("Input").See(false);View.V<Grid>("Preview").See(true);
            View.Txt("Heading").Text="核对导入内容";
            View.Txt("Source").Text=label+"  ·  "+Plan.Lines.Count+" 个非空行";
            View.Txt("New").Text=Plan.Add.Count.ToString();
            View.Txt("Repeated").Text=Plan.Duplicates.ToString();
            View.Txt("Errors").Text=Plan.Warnings.ToString();
            View.Txt("Recap").Text="格式错误 "+Plan.BadCount+" 行，合并后涉及 "+Plan.PendingGroups+" 组配对异常。"+(Plan.AlreadyBad>0?"已留存 "+Plan.AlreadyBad+" 行错误。":"");
            View.Txt("Notice").Text=Plan.Warnings>0?"异常记录可在「待核对」中修正，未配对和格式错误的记录不计时。重复记录不再新增。":"确认后只保存新增记录，已经处理过的修正会保留。";
            View.Btn("Apply").Content=Plan.ValidLines==0?"仅保存异常":Plan.TotalChanges==0?"确认（无新增）":"确认导入";
            View.Btn("Back").See(true);
            SetRows();
        }
        void Submit()
        {
            if(Plan==null){Preview();return;}
            commit(Plan);DialogResult=true;
        }
    }
}
