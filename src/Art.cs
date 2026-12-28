using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Collections.Generic;

namespace Aha
{
    public static class Paint
    {
        static readonly Dictionary<string,SolidColorBrush> BrushesByCode=new Dictionary<string,SolidColorBrush>();
        public static Color ColorOf(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
        public static SolidColorBrush B(string hex)
        {
            SolidColorBrush b;
            if(!BrushesByCode.TryGetValue(hex,out b))
            {
                b=new SolidColorBrush(ColorOf(hex));b.Freeze();BrushesByCode[hex]=b;
            }
            return b;
        }
        public static Pen PenOf(string hex,double thickness=1.0) {var p=new Pen(B(hex),thickness);p.Freeze();return p;}
        public static LinearGradientBrush Ramp(Point a,Point b,params string[] colors)
        {
            var brush=new LinearGradientBrush{StartPoint=a,EndPoint=b};
            for(int i=0;i<colors.Length;i++)brush.GradientStops.Add(new GradientStop(ColorOf(colors[i]),(double)i/(colors.Length-1)));
            brush.Freeze();return brush;
        }
        public static RadialGradientBrush Orb(double x,double y, double r,params string[] colors)
        {
            var b=new RadialGradientBrush{Center=new Point(x,y),GradientOrigin=new Point(x,y),RadiusX=r,RadiusY=r};
            for(int i=0;i<colors.Length;i++)b.GradientStops.Add(new GradientStop(ColorOf(colors[i]),(double)i/(colors.Length-1)));
            b.Freeze();return b;
        }
    }

    public sealed class DayChart : FrameworkElement
    {
        public DateTime First,Today;
        public Totals[] Values;
        int hover=-1;
        public Action<DateTime> Chosen;
        readonly ToolTip tip=new ToolTip();
        const double Left=38;
        public DayChart()
        {
            Cursor=Cursors.Hand;ToolTip=tip;ToolTipService.SetInitialShowDelay(this,110);ToolTipService.SetShowDuration(this,30000);
            MouseMove+=OnMove;MouseLeave+=(s,e)=>{hover=-1;InvalidateVisual();};
            MouseLeftButtonUp+=(s,e)=>{int i=Find(e.GetPosition(this));if(i>=0 && Chosen!=null)Chosen(First.AddDays(i));};
        }
        int Find(Point p)
        {
            double cell=(ActualWidth-Left)/7;
            if(cell<=0||p.X<Left||p.X>=ActualWidth)return -1;
            return Math.Min(6,(int)((p.X-Left)/cell));
        }
        void OnMove(object sender,MouseEventArgs e)
        {
            int i=Find(e.GetPosition(this));if(i==hover||Values==null)return;hover=i;
            tip.Content=i<0?"每日去重合计":First.AddDays(i).ToString("yyyy-MM-dd")+"    "+Clock.Duration(Values[i].Total)+
                "\n电脑 "+Clock.Duration(Values[i].Pc)+"   手机 "+Clock.Duration(Values[i].Phone)+"\n重叠 "+Clock.Duration(Values[i].Overlap)+"    点击查看明细";
            InvalidateVisual();
        }
        static void Label(DrawingContext d,string text,double x,double y,string hex,double sz,bool bold=false,bool right=false)
        {
            var ft=new FormattedText(text,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                 new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),sz,Paint.B(hex),1.0);
            d.DrawText(ft,new Point(Math.Round(x-(right?ft.Width:ft.Width/2)),Math.Round(y-ft.Height/2)));
        }
        static Geometry Series(Point[] points,double baseline,bool fill)
        {
            var line=new StreamGeometry();
            using(var ctx=line.Open())
            {
                ctx.BeginFigure(points[0],fill,fill);
                for(int i=1;i<points.Length;i++)
                {
                    var a=points[i-1];var b=points[i];
                    // 单调曲线的控制点限在两端高度内，不额外产生峰值。
                    double dx=(b.X-a.X)*.36;
                    ctx.BezierTo(new Point(a.X+dx,a.Y),new Point(b.X-dx,b.Y),b,true,true);
                }
                if(fill)
                {
                    ctx.LineTo(new Point(points[6].X,baseline),false,false);
                    ctx.LineTo(new Point(points[0].X,baseline),false,false);
                }
            }
            line.Freeze();return line;
        }
        protected override void OnRender(DrawingContext d)
        {
            double w=ActualWidth,h=ActualHeight;
            if(Values==null||w<130||h<80)return;
            d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
            double bottom=h-28,top=21,step=(w-Left)/7;
            long high=0;foreach(var t in Values)high=Math.Max(t.Total,high);
            long limit=high==0?3600:108000;
            foreach(long v in new long[]{60,300,600,900,1800,3600,7200,10800,14400,21600,28800,43200,64800,86400,108000})
                if(v>=high && high>0){limit=v;break;}
            int lines=h<205 || limit%10800!=0?2:3;
            for(int i=0;i<=lines;i++)
            {
                double y=Math.Round(bottom-(bottom-top)*i/lines)+.5;
                long v=limit*i/lines;
                string label=v==0?"0":v<60?v+"秒":v<3600?(v/60.0).ToString("0.#",Clock.Inv)+"分":(v/3600.0).ToString("0.#",Clock.Inv)+"时";
                Label(d,label,Left-7,y,"#99ABC8",11.5,false,true);
                var pen=new Pen(Paint.B(i==0?"#334259":"#28354B"),1);
                if(i>0)pen.DashStyle=new DashStyle(new double[]{3,5},0);
                d.DrawLine(pen,new Point(Left,y),new Point(w-5,y));
            }
            var pt=new Point[7];
            for(int i=0;i<7;i++)
            {
                double x=Left+step*(i+.5),y=bottom-(bottom-top)*Values[i].Total/limit;
                pt[i]=new Point(x,Math.Round(y));
                if(i==hover)
                {
                    d.DrawRoundedRectangle(Paint.B("#107DA8EF"),null,new Rect(x-step*.43,0,step*.86,h),6,6);
                    d.DrawLine(Paint.PenOf("#8877ADF2"),new Point(x,top),new Point(x,bottom));
                }
            }
            if(high>0)
            {
                var stroke=Paint.Ramp(new Point(0,0),new Point(1,0),"#96A7FF","#7AC5FE","#ABACFF");
                d.DrawGeometry(Paint.Ramp(new Point(0,0),new Point(0,1),"#5073ABFF","#2480A5FF","#037C99FB"),null,Series(pt,bottom,true));
                d.DrawGeometry(null,new Pen(stroke,2.4),Series(pt,bottom,false));
            }
            for(int i=0;i<7;i++)
            {
                Point p=pt[i];DateTime day=First.AddDays(i);bool today=day==Today;
                long v=Values[i].Total;
                var accent=Paint.B(today?"#FFDB98":v>0?"#9DC5FF":"#5A749A");
                if(i==hover||today&&high>0)d.DrawEllipse(Paint.B(today?"#29FFDE9C":"#328BC7FF"),null,p,10,10);
                if(high>0)
                {
                    d.DrawEllipse(Paint.B(today?"#F5D59A":"#101A30"),new Pen(accent,2),p,today?4:3.6,today?4:3.6);
                    string n=v==0?"":v<60?v+"秒":(v/3600).ToString()+":"+(v%3600/60).ToString("00");
                    if(v>0)
                    {
                        d.DrawRoundedRectangle(Paint.B("#F80C1220"),null,new Rect(p.X-19,p.Y-24,38,16),3,3);
                        Label(d,n,p.X,p.Y-16,today?"#FFE1A8":"#C1D6F7",12.5,true);
                    }
                }
                else d.DrawEllipse(accent,null,p,2.7,2.7);
                Label(d,today?"今天":day.ToString("M/d",Clock.Inv),p.X,h-9,today?"#F8D99B":"#ABBAD1",12.5,today);
            }
            if(high==0)
            {
                double cx=(w+Left)/2,cy=(top+bottom)/2;
                d.DrawRectangle(Paint.B("#0C1220"),null,new Rect(cx-115,cy-16,230,32));
                Label(d,"这 7 天还没有游玩记录",cx,cy,"#AABAD0",13.5);
                d.DrawEllipse(Paint.B("#DCC292"),null,new Point(cx-90,cy),2,2);
                d.DrawEllipse(Paint.B("#DCC292"),null,new Point(cx+90,cy),2,2);
            }
        }
    }
}
