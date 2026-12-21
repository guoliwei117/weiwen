using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class BubbleArt
    {
        readonly Dictionary<Bubble,Mist> orbs=new Dictionary<Bubble,Mist>();
        readonly Thermal.QuestionDrop pair=new Thermal.QuestionDrop();
        Fusion animation;
        bool asleep;
        double transition=-100;
        public Point Mouth;
        public bool InFlight{get;private set;}
        public bool Stored=>asleep && !InFlight;
        public double Breath(Session state,double now)
        {
            if(asleep!=state.Dozing)
            {
                asleep=state.Dozing;
                transition=state.Active==null?-100:now;
            }
            if(state.Active==null)transition=-100;
            double age=now-transition, stagger=.125*Math.Max(0,state.Bubbles.Count-1);
            InFlight=age<1.04+stagger;
            if(!InFlight)return 0;
            double start=asleep?.19:0, end=(asleep?.82:.39)+stagger;
            return Smooth((age-start)/.14)*(1-Smooth((age-end)/.21));
        }
        Point startA,startB,meeting;
        static readonly Point[] Above={new Point(174,364),new Point(68,309),new Point(290,348),
            new Point(203,244),new Point(318,217)};
        static readonly Point[] Beside={new Point(173,90),new Point(279,121),new Point(380,77),
            new Point(205,-19),new Point(326,-36)};
        internal Mist View(Bubble b)=>b!=null && orbs.TryGetValue(b,out var view)?view:null;
        public bool Animating=>InFlight || animation!=null || orbs.Values.Any(o=>o.Emergence<1 || (o.Expanded>.01 && o.Expanded<.995));
        public bool Open=>orbs.Values.Any(o=>o.Expanded>.04);
        public Bubble Pick(Session state,Point p)
        {
            if(InFlight || asleep)return null;
            bool CanHit(Bubble b)=>state.CanAnswer(b) && View(b)?.Contains(p,BubbleArt.Rows(b.Question))==true;
            if(CanHit(state.Active))return state.Active;
            for(int i=state.Bubbles.Count-1;i>=0;i--)
            {
                var b=state.Bubbles[i];
                if(b!=state.Active && CanHit(b))return b;
            }
            return null;
        }
        static Point Target(Point anchor,Rect work,int slot,double time)
        {
            double side=anchor.X>work.Left+work.Width*.5?-1:1;
            double room=side>0?work.Right-anchor.X:anchor.X-work.Left;
            double overhead=anchor.Y-work.Top;
            bool above=overhead>=406;
            var offset=(above?Above:Beside)[slot];
            double phase=slot*2.4;
            double x=offset.X+10*Math.Sin(.57*time+phase)+4*Math.Cos(time*.28-phase);
            double y=offset.Y+9*Math.Cos(.62*time+phase)+4*Math.Sin(.27*time+phase);
            if(!above)y+=Math.Max(0,anchor.Y+98-work.Bottom);
            x*=Math.Min(1,(room-52)/(above?332:394));
            return new Point(anchor.X+side*x,Math.Max(work.Top+53,Math.Min(work.Bottom-53,anchor.Y-y)));
        }
        public void UpdateBubbles(Session state,Point tip,Point anchor,Rect work,double now,bool hover)
        {
            Time=now;
            if(orbs.Count!=state.Bubbles.Count || state.Bubbles.Any(b=>!orbs.ContainsKey(b)))
                foreach(var b in orbs.Keys.Where(b=>!state.Bubbles.Contains(b)).ToArray())orbs.Remove(b);
            if(state.Active==null)
            {
                Orb.Reset();Orb.Manual=false;animation=null;
                return;
            }
            int order=0;
            var selected=View(state.Active);
            foreach(var b in state.Bubbles)
            {
                bool created=!orbs.TryGetValue(b,out var orb);
                if(created)orbs.Add(b,orb=new Mist());
                bool front=b==state.Active;
                if(front)Orb=orb;
                var phase=front?state.Phase:Phase.Asking;
                var start=created && b.Joined && animation!=null?meeting:Target(anchor,work,b.Slot,now);
                bool frozen=asleep || InFlight || orb.Focused || front && hover;
                orb.Float(start,anchor,work,b,now,frozen);
                if(!frozen)
                {
                    foreach(var other in orbs.Values)
                        if(other!=orb)orb.Avoid(other.Destination,102);
                    orb.Avoid(anchor-new Vector(0,87),147);
                    orb.Confine(work);
                }
                var dest=orb.Destination;
                if(!front && selected!=null && selected.Expanded>.01)
                {
                    // Leave breathing space around the open question. Only its
                    // neighbours move, so the pointer stays on the selected one.
                    var delta=dest-selected.Position;
                    double gap=Math.Max(0,163-Math.Abs(delta.Y))*Smooth(1-Math.Abs(delta.X)/290);
                    double amount=Smooth(selected.Expanded);
                    double dy=(delta.Y<0?-1:1)*Math.Min(76,gap*1.45)*amount;
                    dest.Y=Math.Max(work.Top+55,Math.Min(work.Bottom-55,dest.Y+dy));
                }
                Point? berth=dest;
                Point? origin=created && b.Joined?(animation!=null?meeting:dest):(Point?)null;
                orb.Update(tip,anchor,work,b.Question,phase,now,b.Born,front && hover && !InFlight,
                    front && (state.Phase==Phase.Responding || b.FollowUp && now<state.FollowUntil || orb.Manual && now<orb.ManualUntil),berth,origin,!front);
                orb.Breathe(Mouth,asleep,now-transition,order++);
            }
            if(!state.Merging){animation=null;return;}
            if(animation!=state.Fusion)
            {
                animation=state.Fusion;
                startA=View(animation.A).Position;startB=View(animation.B).Position;
                meeting=startA+(startB-startA)*.48-new Vector(0,12);
                meeting.Y=Math.Max(work.Top+55,meeting.Y);
            }
        }
        public Rect DrawBubbles(DrawingContext d,Session state,Point tip,double scale)
        {
            if(Stored)return Rect.Empty;
            void Paint(Bubble b)
            {
                bool front=b==state.Active;
                var phase=front?state.Phase:Phase.Asking;
                if(!front)d.PushOpacity(1-.45*Smooth(Orb.Expanded));
                View(b).Draw(d,b.Question,phase,Time,Time-state.Since,tip,this,scale,front,state.Reply,b.FollowUp);
                if(!front)d.Pop();
            }
            foreach(var b in state.Bubbles)
                if(b!=state.Active && animation?.Includes(b)!=true)Paint(b);
            if(animation!=null)DrawJoin(d,animation);
            if(animation?.Includes(state.Active)!=true)Paint(state.Active);
            return InFlight?Rect.Empty:Orb.Box(BubbleArt.Rows(state.Question));
        }
        void DrawJoin(DrawingContext d,Fusion f)
        {
            // Brief counter-motion, an accelerating pull and a damped rebound.
            double p=f.Progress, pull=Smooth((p-.095)/.56);
            var axis=startB-startA;
            double length=Math.Max(1,axis.Length);
            axis/=length;
            var across=new Vector(-axis.Y,axis.X);
            double breath=5*Math.Sin(Math.PI*Sat(p/.23));
            var arc=across*(Math.Min(18,length*.095)*Math.Sin(Math.PI*pull));
            var a=startA+(meeting-startA)*pull+arc-axis*breath;
            var b=startB+(meeting-startB)*pull-arc+axis*breath;
            double mix=Smooth((p-.45)/.41);
            double u=Math.Max(0,p-.58);
            double ring=Math.Sin(u*26)*Math.Exp(-8*u)*Smooth((1-p)/.14);
            double radius=36.8*(1+.034*Math.Sin(Time*1.64)+.11*Math.Sin(Math.PI*mix));
            double strain=.045*Math.Sin(Time*2.14)+.19*ring;
            pair.Draw(d,(int)f.A.Question.Kind,a,b,Time,radius*(1-strain),radius*(1+strain),
                0,0,ring,false,(int)f.B.Question.Kind,(int)f.Result.Kind,mix);
            if(p<=.51 || p>=.98)return;
            var fleck=Mist.Field((int)f.Result.Kind,false);
            for(int i=0;i<10;i++)
            {
                double t=Sat((p-.51-.022*(i%4))/.40);
                double opacity=Math.Sin(Math.PI*t)*.73;
                if(opacity<.01)continue;
                double angle=i*2.39996+.26*t;
                var pos=meeting+new Vector(Math.Cos(angle),Math.Sin(angle))*(34+(18+4*(i%5))*Math.Sqrt(t))-new Vector(0,10*t);
                double r=(1-.65*t)*(5+i%3);
                d.PushOpacity(opacity);d.DrawImage(fleck,new Rect(pos.X-r,pos.Y-r,2*r,2*r));d.Pop();
            }
        }
    }
}
