using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static WeiWen.Ink;

namespace WeiWen
{
    internal enum ActionId { None, Move, ArmL, ArmR, LegL, LegR, Sample, Talk, Skip, Silent, Stop, Settings, Ask, Follow, Close, Open, EndStudy, CancelResponse }
    internal struct Target
    {
        public Rect Box;
        public ActionId Id;
        public Target(Rect box,ActionId id){Box=box;Id=id;}
    }
    internal sealed partial class BubbleArt
    {
        public readonly List<Target> Buttons=new List<Target>();
        public ActionId Hover;
        public double Time, Dpi=1;
        public Mist Orb {get;private set;}=new Mist();
        public bool ShowManual
        {
            get=>Orb.Manual;
            set{Orb.Manual=value;Orb.ManualUntil=value?Time+3.4:0;}
        }
        public double Level;
        public bool Heard, MicOn, CloudVoice;

        public static bool IsLimb(ActionId a)=> a>=ActionId.ArmL && a<=ActionId.LegR;
        public ActionId Hit(Point p)
        {
            for(int i=Buttons.Count-1;i>=0;i--) if(Buttons[i].Box.Contains(p)) return Buttons[i].Id;
            return ActionId.None;
        }
        public static void Disk(DrawingContext d,double x,double y,double r,Color accent,double opacity)
        {
            var b=new RadialGradientBrush{Center=new Point(.55,.54),GradientOrigin=new Point(.64,.31),RadiusX=.62,RadiusY=.62};
            b.GradientStops.Add(new GradientStop(Fade(Mix(accent,Colors.White,.9),opacity),0));
            b.GradientStops.Add(new GradientStop(Fade(Mix(accent,Colors.White,.24),opacity*.92),.76));
            b.GradientStops.Add(new GradientStop(Fade(Mix(accent,Colors.White,.6),opacity*.11),1));
            d.DrawEllipse(b,null,new Point(x,y),r,r);
        }
        void SmallButton(DrawingContext d,Rect box,string label,ActionId action,bool primary=false)
        {
            Buttons.Add(new Target(box,action));
            Color baseC=primary?C("403857"):C("FFFFFF");
            if(Hover==action) baseC=Mix(baseC,primary?C("887AAB"):C("CCBEDD"),.32);
            d.DrawRoundedRectangle(B(baseC,primary?1:.91),primary?null:Stroke(C("806698"),1,.16),box,box.Height*.5,box.Height*.5);
            Center(d,label,box.X+box.Width*.5,box.Y+box.Height*.5-.5,13.5,primary?Colors.White:Text,true,Dpi);
        }
        public void Options(DrawingContext d,Rect b,int count,bool demo)
        {
            double x=b.X+b.Width*.5;
            d.DrawImage(Mist.Field(2,true),new Rect(b.X-28,b.Y-19,b.Width+56,b.Height+38));
            bool full=count>=Session.Capacity;
            Center(d,full?"已经有五个问题啦，先聊一个吧。":count>0?"还有 "+count+" 个问题，想再聊一个吗？":"你想怎么学？",x,b.Top+47,16,Text,true,Dpi);
            SmallButton(d,new Rect(x-123,b.Top+74,88,36),full?"回到问题":"现在提问",full?ActionId.Close:ActionId.Ask,true);
            SmallButton(d,new Rect(x-29,b.Top+74,82,36),demo?"开始共读":"试一题",demo?ActionId.Follow:ActionId.Sample);
            SmallButton(d,new Rect(x+58,b.Top+74,65,36),"休眠",ActionId.Stop);
            Center(d,"设置",x-46,b.Top+130,12,Hint,false,Dpi);
            Center(d,"结束学习",x+38,b.Top+130,12,Text,false,Dpi);
            Buttons.Add(new Target(new Rect(x+1,b.Top+116,74,27),ActionId.EndStudy));
            Buttons.Add(new Target(new Rect(x-75,b.Top+116,58,27),ActionId.Settings));
        }

        public static string[] Lines(string question,int count)
        {
            const string after="，。？！、：；」”》）…";
            const string before="「“《（";
            var lines=new List<string>();
            string rest=question;
            while(rest.Length>count)
            {
                int rowCount=(rest.Length+count-1)/count;
                double best=-1000;
                int at=count;
                for(int j=Math.Max(2,rest.Length-(rowCount-1)*count);j<=count;j++)
                {
                    if(j>=rest.Length||after.IndexOf(rest[j])>=0||before.IndexOf(rest[j-1])>=0)continue;
                    double rank=-Math.Abs(j-rest.Length/(double)rowCount);
                    if("。，？；：".IndexOf(rest[j-1])>=0)rank+=4.2;
                    if("「为我如你怎能还让又".IndexOf(rest[j])>=0) rank+=1;
                    if(rest.Substring(0,j).LastIndexOf("「",StringComparison.Ordinal)>rest.Substring(0,j).LastIndexOf("」",StringComparison.Ordinal)) rank-=8;
                    if(rank>best){best=rank;at=j;}
                }
                lines.Add(rest.Substring(0,at));rest=rest.Substring(at);
            }
            lines.Add(rest);
            return lines.ToArray();
        }
        public static int Rows(Question q)=>Lines(q.Text,15).Length;
        public void Pill(DrawingContext d,double x,double y,string msg,ActionId id,Color dot,bool stop=false)
        {
            var f=Label(msg,12.1,Text,false,Dpi);
            double width=f.Width+37+(stop?18:0);
            Rect b=new Rect(x-width*.5,y-14,width,28);
            for(int i=6;i>=1;i--)
            {
                var halo=b;halo.Inflate(i,i*.72);
                d.DrawRoundedRectangle(B("FFFBFA",.09),null,halo,14+i,14+i);
            }
            d.DrawRoundedRectangle(B(Hover==id?"FFFFFF":"FFF9FA",Hover==id?.99:.84),null,b,14,14);
            Spot(d,dot,b.X+14,y,3.4);
            d.DrawText(f,new Point(b.X+23,y-f.Height*.5-.5));
            Buttons.Add(new Target(b,id));
            if(stop)
            {
                var cross=Stroke(Hint,1.35);
                Line(d,cross,b.Right-18,y-3,b.Right-12,y+3);Line(d,cross,b.Right-18,y+3,b.Right-12,y-3);
                Buttons.Add(new Target(new Rect(b.Right-29,b.Y,29,b.Height),ActionId.Stop));
            }
        }
    }
}
