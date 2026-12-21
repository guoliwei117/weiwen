using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Globalization;

namespace WeiWen
{
    internal static class Ink
    {
        public static readonly Color[] Palette = {
            C("497FCD"), C("DD5765"), C("8966C8"), C("188B82")
        };
        public static readonly Color[] Dark = {
            C("2E5EAC"), C("AB3644"), C("6A49A6"), C("116C64")
        };
        public static readonly Color[] Glow = {
            C("80B9FE"), C("FF8872"), C("B493F8"), C("52D1B5")
        };
        public static readonly Color Text = C("302E46"), Hint=C("65637A"), Paper=C("FFFBFA");
        public static readonly FontFamily Font = Kuaile();
        static FontFamily Kuaile()
        {
            try
            {
                var dir=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WeiWen","Fonts"));
                var file=System.IO.Path.Combine(dir.FullName,"Kuaile.ttf");
                using(var stream=typeof(Ink).Assembly.GetManifestResourceStream("Kuaile.ttf"))
                {
                    if(!System.IO.File.Exists(file)||new System.IO.FileInfo(file).Length!=stream.Length)
                        using(var output=System.IO.File.Create(file))stream.CopyTo(output);
                }
                return new FontFamily(new Uri(dir.FullName+"/"),"./#ZCOOL KuaiLe, Microsoft YaHei UI, Segoe UI");
            }
            catch(Exception){return new FontFamily("Microsoft YaHei UI, Segoe UI");}
        }
        public static readonly FontFamily Latin = new FontFamily("Segoe UI Variable Text, Segoe UI");
        static readonly Dictionary<string,Color> colors = new Dictionary<string,Color>(StringComparer.OrdinalIgnoreCase);
        public static Color C(string rgb)
        {
            uint c=uint.Parse(rgb,NumberStyles.HexNumber);
            return Color.FromArgb((byte)(rgb.Length>6?c>>24:255),(byte)(c>>16),(byte)(c>>8),(byte)c);
        }
        public static double Sat(double i) => Math.Min(1,Math.Max(0,i));
        public static double Smooth(double x) => Sat(x)*Sat(x)*(3-2*Sat(x));
        public static double Lerp(double a,double b,double t) => a+(b-a)*t;
        public static Color Mix(Color a, Color b,double t)
        {
            t=Sat(t);
            return Color.FromArgb((byte)Lerp(a.A,b.A,t),(byte)Lerp(a.R,b.R,t),(byte)Lerp(a.G,b.G,t),(byte)Lerp(a.B,b.B,t));
        }
        public static Color Fade(Color a,double t) { return Color.FromArgb((byte)(a.A*Sat(t)),a.R,a.G,a.B); }
        public static SolidColorBrush B(Color c,double a=1)
        {
            var b=new SolidColorBrush(Fade(c,a)); b.Freeze(); return b;
        }
        public static SolidColorBrush B(string c,double a=1) => B(C(c),a);
        public static Pen Stroke(Color c,double n=1,double a=1)
        {
            var p=new Pen(B(c,a),n) {StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round, LineJoin=PenLineJoin.Round};
            p.Freeze(); return p;
        }
        public static Brush Puff(Color c,double opacity=1)
        {
            var b=new RadialGradientBrush();
            b.GradientStops.Add(new GradientStop(Fade(c,opacity),0));
            b.GradientStops.Add(new GradientStop(Fade(c,opacity*.53),.43));
            b.GradientStops.Add(new GradientStop(Fade(c,opacity*.15),.74));
            b.GradientStops.Add(new GradientStop(Fade(c,0),1));
            b.Freeze(); return b;
        }
        public static void Spot(DrawingContext d,Color c,double x,double y,double r,double a=1)
        {
            d.DrawEllipse(B(c,a),null,new Point(x,y),r,r);
        }
        public static void Line(DrawingContext d,Pen p,double x1,double y1,double x2,double y2)
        {
            d.DrawLine(p,new Point(x1,y1),new Point(x2,y2));
        }
        public static FormattedText Label(string s, double size,Color color, bool bold=false, double dpi=1, bool latin=false)
        {
            return new FormattedText(s,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                new Typeface(latin?Latin:Font,FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal),
                size,B(color),dpi);
        }
        public static void Center(DrawingContext d,string text,double x,double y,double size,Color color,bool bold=false,double dpi=1)
        {
            var f=Label(text,size,color,bold,dpi);
            d.DrawText(f,new Point(x-f.Width/2,y-f.Height/2));
        }
        public static void Microphone(DrawingContext d,double x,double y,Color c, double scale=1)
        {
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new ScaleTransform(scale,scale));
            var pen=Stroke(c,1.55);
            d.DrawRoundedRectangle(null,pen,new Rect(-2.7,-7,5.4,9.2),2.7,2.7);
            var g=new StreamGeometry();
            using(var p=g.Open())
            {
                p.BeginFigure(new Point(-5.5,-1),false,false);
                p.BezierTo(new Point(-5.5,6.3),new Point(5.5,6.3),new Point(5.5,-1),true,true);
            }
            d.DrawGeometry(null,pen,g); Line(d,pen,0,4.55,0,7.1); Line(d,pen,-2.4,7.2,2.4,7.2);
            d.Pop(); d.Pop();
        }
    }
}
