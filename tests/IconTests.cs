using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Aha;

// 核对 EXE 的 Windows 图标、WPF 内嵌资源与生成的图标文件。全过程不操作桌面。
static class IconTests
{
    static readonly List<string> Results=new List<string>();
    static void Pass(string label,bool ok)
    {
        Results.Add((ok?"[通过] ":"[失败] ")+label);
        if(!ok)throw new InvalidDataException(label);
    }
    static Color Read(Bitmap b,double x,double y)
    {
        return b.GetPixel((int)(b.Width*x),(int)(b.Height*y));
    }
    static bool Pinwheel(Bitmap b)
    {
        var blue=Read(b,.51,.24);var red=Read(b,.77,.53);
        var amber=Read(b,.48,.76);var green=Read(b,.24,.48);
        return b.GetPixel(0,0).A<20&&b.GetPixel(b.Width-1,b.Height-1).A<20&&
            blue.B>blue.R+45&&red.R>red.G+45&&amber.R>amber.B+45&&green.G>green.R+30&&
            Read(b,.5,.5).A>240;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern uint PrivateExtractIcons(string filename,int index,int width,int height,
        out IntPtr icon,out uint resourceId,uint count,uint flags);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
    static Bitmap FromExe(string path,int size)
    {
        IntPtr h;uint resource;
        if(PrivateExtractIcons(path,0,size,size,out h,out resource,1,0)!=1||h==IntPtr.Zero)
            throw new InvalidDataException("读取 EXE 图标失败 "+size);
        try{return Icon.FromHandle(h).ToBitmap();}finally{DestroyIcon(h);}
    }
    [STAThread]public static void Main(string[] args)
    {
        try { Check(args); }
        catch(Exception error)
        {
            Console.WriteLine(error.GetType().Name+" "+error.Message);
            Console.WriteLine(error.StackTrace);Environment.ExitCode=1;
        }
    }
    static void Check(string[] args)
    {
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string preview=Path.Combine(root,"preview");Directory.CreateDirectory(preview);
        var bytes=File.ReadAllBytes(Path.Combine(root,"aha.ico"));
        using(var ms=new MemoryStream())
        using(var stream=UI.Resource("aha.ico"))
        {
            stream.CopyTo(ms);
            Pass("内嵌 WPF 资源与独立 ICO 文件内容完全相同",bytes.SequenceEqual(ms.ToArray()));
        }
        Console.WriteLine("Extracting the Windows icon from aha.exe");
        using(var icon=Icon.ExtractAssociatedIcon(Path.Combine(root,"aha.exe")))
        using(var bitmap=icon.ToBitmap())
            Pass("Windows 能从 aha.exe 提取透明四色风车",Pinwheel(bitmap));
        using(var large=new Bitmap(Path.Combine(root,"aha-icon.png")))
            Pass("独立高清 PNG 为 512 × 512，四片风叶次序和透明区域正确",large.Width==512&&large.Height==512&&Pinwheel(large));
        int[] sizes={16,20,24,28,32,40,48,64,80,96,128,256};
        using(var stream=UI.Resource("aha.ico"))
        {
            var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            Pass("WPF 能读出全部帧，含 256 像素主窗口图标",
                decoder.Frames.Select(f=>f.PixelWidth).OrderBy(x=>x).SequenceEqual(sizes));
        }
        using(var raw=new BinaryReader(new MemoryStream(bytes)))
        using(var board=new Bitmap(1048,590))
        using(var g=Graphics.FromImage(board))
        using(var light=new SolidBrush(Color.FromArgb(240,244,251)))
        using(var dark=new SolidBrush(Color.FromArgb(15,22,38)))
        using(var font=new Font("Segoe UI",13,FontStyle.Regular,GraphicsUnit.Pixel))
        {
            Pass("图标目录符合 ICO 规范，含 12 档尺寸",raw.ReadInt32()==65536&&raw.ReadUInt16()==sizes.Length);
            g.FillRectangle(dark,0,0,1048,295);g.FillRectangle(light,0,295,1048,295);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int x=20;
            for(int i=0;i<sizes.Length;i++)
            {
                int s=sizes[i];Console.WriteLine("Frame "+s);raw.BaseStream.Position=6+16*i;
                int w=raw.ReadByte(),h=raw.ReadByte();if(w==0)w=256;if(h==0)h=256;
                raw.ReadUInt16();int planes=raw.ReadUInt16(),depth=raw.ReadUInt16();
                int length=raw.ReadInt32(),offset=raw.ReadInt32();
                using(var native=FromExe(Path.Combine(root,"aha.exe"),s))
                {
                    // ICO 目录以 0 表示 256。老版 System.Drawing.Icon 选帧将 0 当作 0。
                    // 资源管理器的大图标直接通过 Windows 取，托盘尺寸另做一次 .NET 转换校验。
                    bool tray=true;
                    if(s<=128)
                    using(var ms=new MemoryStream(bytes))
                    using(var check=new Icon(ms,s,s))
                    using(var bitmap=check.ToBitmap())
                        tray=bitmap.Width==s&&bitmap.Height==s&&Pinwheel(bitmap);
                    Pass(s+" 像素帧透明无底色，四色正确，Windows 可从 EXE 按原尺寸加载",
                        length==40+4*s*s+((s+31)/32)*4*s&&offset+length<=bytes.Length&&
                        w==s&&h==s&&depth==32&&planes==1&&tray&&
                        native.Width==s&&native.Height==s&&Pinwheel(native));
                    for(int row=0;row<2;row++)
                    {
                        int y=row*295+137;
                        g.DrawImageUnscaled(native,x,y-s/2);
                        string label=s.ToString();
                        float width=g.MeasureString(label,font).Width;
                        g.DrawString(label,font,row==0?light:dark,x+(s-width)*.5f,row*295+269);
                    }
                }
                x+=s+16;
            }
            board.Save(Path.Combine(preview,"icon-sizes.png"),ImageFormat.Png);
        }
        Results.Add("图标验收完成，共 "+Results.Count+" 项。");
        File.WriteAllLines(args[0],Results,new UTF8Encoding(true));Console.WriteLine(Results.Last());
    }
}
