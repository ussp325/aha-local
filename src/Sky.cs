using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Aha
{
    // 直接使用本项目的几何图形和配色，不读取外部素材。
    public static class Sky
    {
        // 天顶、远空、地平线、行星亮部、行星暗部、山色、暗部。
        static readonly string[][] Tones={
            new[]{"#090E26","#344489","#A9D7F7","#FFEBCD","#536BB5","#314882","#111932"},
            new[]{"#201433","#934A6B","#FFB376","#FFF0C5","#C5545A","#7C4665","#201833"},
            new[]{"#04192A","#125568","#8CE7CE","#FCF9DB","#109DA4","#16586D","#06182D"},
            new[]{"#130A37","#53398C","#F5B8DB","#FFE3FC","#AE5FBD","#564689","#130F2F"}
        };
        static void Dot(DrawingContext g,Brush brush,double x,double y,double radius)
        {g.DrawEllipse(brush,null,new Point(x,y),radius,radius);}
        static Brush Blend(string a,string b,double angle)
        {
            var p=new LinearGradientBrush(Paint.ColorOf(a),Paint.ColorOf(b),angle);p.Freeze();return p;
        }
        static void Planet(DrawingContext g,string[] colors,Point center,double radius)
        {
            g.PushTransform(new TranslateTransform(center.X,center.Y));
            var origin=new Point(0,0);
            var light=colors[3].Substring(1);
            Dot(g,Paint.Orb(.5,.5,.5,"#99"+light,"#48"+light,"#00"+light),0,0,3.1*radius);
            var lean=new RotateTransform(-19);
            var front=Geometry.Parse("M-430,0 A430,72 0 0 0 430,0");
            g.PushTransform(lean);
            g.DrawEllipse(null,Paint.PenOf("#79"+light,1.55),origin,430,72);
            g.DrawEllipse(null,Paint.PenOf("#3D"+light,.9),origin,471,91);
            g.DrawEllipse(null,Paint.PenOf("#2A"+light,13),origin,406,65);
            g.Pop();
            var disk=new EllipseGeometry(origin,radius,radius);
            g.DrawGeometry(Paint.Orb(.25,.09,.91,colors[3],colors[4],colors[1],colors[0]),
                Paint.PenOf("#B9"+light,1.8),disk);
            g.PushClip(disk);g.PushTransform(lean);
            for(int i=0;i<25;i++)
            {
                double y=-radius+i*13;
                g.DrawEllipse(null,Paint.PenOf(i%3==0?"#08FFFFFF":"#08020D27",i%4==0?12:4),
                    new Point(-10,y-146),326,149);
            }
            g.Pop();g.Pop();g.PushTransform(lean);
            g.DrawGeometry(null,Paint.PenOf("#42"+light,12),front);
            g.DrawGeometry(null,Paint.PenOf("#E8"+light,1.9),front);
            g.DrawGeometry(null,Paint.PenOf("#99"+light,.9),Geometry.Parse("M-471,0 A471,91 0 0 0 471,0"));
            Dot(g,Paint.B(colors[3]),-348,42,5);Dot(g,Paint.B(colors[3]),275,55.5,3);
            g.Pop();g.Pop();
        }
        static void Ridge(DrawingContext g,int level,string[] colors,Random rand)
        {
            double[] skyline={515,448,502,596,479,418,560,504,389,512,445,457,486,412,482,523,414,568,524,467,576};
            double baseY=level*77;
            var ridge=new StreamGeometry();
            using(var ctx=ridge.Open())
            {
                ctx.BeginFigure(new Point(-3,708),true,true);
                for(int x=-2;x<=1923;x+=4)
                {
                    double f=Math.Max(0,x)/96.4;
                    int j=(int)f;double k=f-j;
                    double y=baseY+skyline[(j+4*level)%20]*(1-k)+skyline[(j+1+4*level)%20]*k;
                    y+=Math.Sin(x*.057+level)*6+rand.NextDouble()*9+Math.Sin(.017*x)*23;
                    y+=Math.Max(0,1-Math.Abs(x-1180)/460.0)*132;
                    ctx.LineTo(new Point(x,Math.Min(707,y)),true,false);
                }
                ctx.LineTo(new Point(1925,708),true,false);
            }
            ridge.Freeze();
            g.PushOpacity(new[]{.42,.67,1.0}[level]);
            g.DrawGeometry(Blend(level==0?colors[5]:colors[6],level<2?colors[5]:colors[6],85),null,ridge);
            g.Pop();
        }
        static void Shore(DrawingContext g,string[] palette,Random rand,bool right)
        {
            if(right)g.PushTransform(new MatrixTransform(-1,0,0,1,1920,0));
            var p=new StreamGeometry{FillRule=FillRule.Nonzero};
            using(var line=p.Open())
            {
                line.BeginFigure(new Point(-4,1080),true,true);
                for(int x=-4;x<1200;x+=6)
                {
                    double y=686+74*Math.Sin(x/425.0-1.1)+12*Math.Sin(x/115.0);
                    y+=Math.Pow(x/972.0,4)*198+rand.NextDouble()*4+(right?38:0);
                    line.LineTo(new Point(x,y),true,false);
                    if(x>620||rand.Next(3)!=0)continue;
                    // 自近而远的树线，远处只保留剪影。
                    double h=(1-x/640.0)*(32+rand.NextDouble()*101);
                    for(int k=1;k<=4;k++)
                    {
                        line.LineTo(new Point(x-h*.035*(5-k),y-h*.19*k),true,false);
                        line.LineTo(new Point(x-h*.018*(4-k),y-h*.19*k),true,false);
                    }
                    line.LineTo(new Point(x,y-h),true,false);
                    for(int k=4;k>=1;k--)
                    {
                        line.LineTo(new Point(x+h*.035*(5-k),y-h*.19*k),true,false);
                        line.LineTo(new Point(x+h*.018*(4-k),y-h*.19*k),true,false);
                    }
                    line.LineTo(new Point(x+2,y),true,false);
                }
                line.LineTo(new Point(1196,1080),true,false);
            }
            p.Freeze();g.DrawGeometry(Blend(palette[6],"#070F20",90),null,p);
            if(right)g.Pop();
        }
        static void Stars(DrawingContext g,Random rand)
        {
            var flare=Geometry.Parse("M0,-10 Q1,-1 8,0 Q1,1 0,10 Q-1,1 -8,0 Q-1,-1 0,-10Z");
            var glow=Paint.Orb(.5,.5,.5,"#DAFFF4D6","#35B2D5FF","#00B2D5FF");
            var tiny=new[]{Paint.B("#77FAFDFF"),Paint.B("#BFECF9FF"),Paint.B("#45C4CAF2"),Paint.B("#82FFDABD")};
            for(int i=0;i<1150;i++)
            {
                double x=rand.NextDouble()*1920,y=rand.NextDouble()*620;
                Dot(g,tiny[i%4],x,y,(.4+Math.Pow(rand.NextDouble(),7)*1.55)*(1-y/850));
                if(i%107==0&&y<415)
                {
                    Dot(g,glow,x,y,19);
                    g.PushTransform(new TranslateTransform(x,y));
                    g.DrawGeometry(Paint.B("#FFEBCA"),null,flare);g.Pop();
                }
            }
            for(int i=0;i<4;i++)
            {
                double x=180+i*188+rand.Next(65),y=88+rand.Next(263);
                var tail=new LinearGradientBrush(Paint.ColorOf("#E5FFFBEB"),Paint.ColorOf("#00DCF5FF"),0);
                g.DrawLine(new Pen(tail,i==1?2.6:1.2),new Point(x,y),new Point(x+200,y-94));
                Dot(g,glow,x,y,11);Dot(g,Brushes.White,x,y,1.85);
            }
        }
        public static BitmapSource Draw(int theme,int width)
        {
            if(theme<0||theme>=Tones.Length||width<1||width>3200)throw new ArgumentOutOfRangeException();
            var c=Tones[theme];int height=(int)Math.Round(width*9.0/16);
            var canvas=new DrawingVisual();
            var rand=new Random(5317+theme*739);
            using(var g=canvas.RenderOpen())
            {
                g.PushTransform(new ScaleTransform(width/1920.0,height/1080.0));
                var shade=Paint.Ramp(new Point(.5,.02),new Point(.5,.68),c[0],c[1],c[2]);
                g.DrawRectangle(shade,null,new Rect(0,0,1920,1080));
                var glow=Paint.Orb(.5,.5,.5,"#70"+c[3].Substring(1),"#00"+c[3].Substring(1));
                g.DrawEllipse(glow,null,new Point(1100,640),1060,488);
                Stars(g,rand);
                Planet(g,c,new Point(1220+theme*36,281+theme*18),148+8*theme);
                for(int k=0;k<3;k++)Ridge(g,k,c,rand);
                g.DrawRectangle(Blend(c[5],c[6],90),null,new Rect(0,708,1920,372));
                g.DrawLine(Paint.PenOf("#94E9F9FF",1.1),new Point(0,708),new Point(1920,708));
                g.PushClip(new RectangleGeometry(new Rect(0,708,1920,372)));
                g.DrawEllipse(glow,null,new Point(1220+theme*36,695),276,282);
                for(int i=0;i<730;i++)
                {
                    double x=rand.NextDouble()*1920,y=710+rand.NextDouble()*315;
                    double dist=Math.Abs(x-(1220+theme*36));
                    bool lit=dist<rand.Next(190);
                    g.DrawLine(Paint.PenOf(lit?"#81"+c[3].Substring(1):"#248EC8FA",1+rand.NextDouble()*2),
                        new Point(x,y),new Point(x+rand.Next(4,83),y));
                }
                g.Pop();
                Shore(g,c,rand,false);Shore(g,c,rand,true);
                g.Pop();
            }
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            image.Render(canvas);image.Freeze();return image;
        }
    }
}
