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
    internal enum ActionId { None, Move, ArmL, ArmR, LegL, LegR, Sample, Talk, Skip, Silent, Stop, Settings, Ask, Follow, Close, Open, EndStudy, CancelResponse, Fresh, History, Home, BackPage, ForwardPage, Record0, Record1, Record2, Continue, Erase, ConfirmErase, Consent, CancelErase, ReturnList }
    internal struct Target
    {
        public Rect Box;
        public ActionId Id;
        public Target(Rect box,ActionId id){Box=box;Id=id;}
    }
    // Keep outgoing content through rapid changes. Only the current layer accepts input.
    internal sealed class Crossfade<T> where T:class
    {
        readonly Dictionary<T,double> levels=new Dictionary<T,double>();
        double last;
        T current;
        public void Paint(DrawingContext d,double now,T next,Action<T,bool> draw,bool initialVisible=false)
        {
            double step=Sat((now-last)/.16);
            last=now;
            foreach(var key in levels.Keys.ToArray())
            {
                double amount=Sat(levels[key]+(key.Equals(current)?step:-step));
                if(amount==0&&!key.Equals(next))levels.Remove(key);
                else levels[key]=amount;
            }
            if(next!=null&&!levels.ContainsKey(next))levels.Add(next,initialVisible&&current==null?1:0);
            current=next;
            foreach(var pair in levels)
            {
                if(pair.Value<=0)continue;
                d.PushOpacity(Smooth(pair.Value));
                draw(pair.Key,pair.Key.Equals(current)&&pair.Value>=.55);
                d.Pop();
            }
        }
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
        readonly Crossfade<Tuple<string,bool,Color>> status=new Crossfade<Tuple<string,bool,Color>>();
        public void Status(DrawingContext d,double x,double y,string text,bool sleeping,Color dot,double opacity,bool enabled)
        {
            status.Paint(d,Time,text==null?null:Tuple.Create(text,sleeping,dot),(item,active)=>{
                if(opacity<=0)return;
                int before=Buttons.Count;
                d.PushOpacity(opacity);
                Pill(d,x,y,item.Item1,item.Item2?ActionId.Settings:ActionId.Open,item.Item3,!item.Item2);
                d.Pop();
                if(!active||!enabled||opacity<.6)Buttons.RemoveRange(before,Buttons.Count-before);
            });
        }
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
