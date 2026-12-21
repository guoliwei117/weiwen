using System;
using System.Collections.Generic;
using System.Linq;

namespace WeiWen
{
    internal sealed class Bubble
    {
        public readonly int Id,Slot;
        public readonly Question Question;
        public readonly string Topic;
        public readonly double Born;
        public readonly bool Joined;
        public Bubble(int id,int slot,Question q,string topic,double born,bool joined=false)
        {
            Id=id;Slot=slot;Question=q;Topic=topic??"";Born=born;Joined=joined;
        }
    }

    internal sealed class Fusion
    {
        public readonly Bubble A,B;
        public readonly Question Result;
        public readonly string Topic;
        public const double Duration=1.62;
        public double Wait,Time;
        public bool Started=>Wait<=0;
        public double Progress=>Math.Min(1,Time/Duration);
        public bool Includes(Bubble item)=>item==A || item==B;
        public Fusion(Bubble a,Bubble b,Question result,string topic,double wait)
        {
            A=a;B=b;Result=result;Topic=topic;Wait=wait;
        }
    }

    // Reading proceeds independently of the questions still floating on the desktop.
    // A bubble keeps its identity and berth until it is answered or actually replaced.
    internal sealed partial class Session
    {
        public const int Capacity=5;
        readonly List<Bubble> bubbles=new List<Bubble>(Capacity);
        public IReadOnlyList<Bubble> Bubbles=>bubbles;
        public Bubble Active {get;private set;}
        public Fusion Fusion {get;private set;}
        public bool Merging=>Fusion!=null && Fusion.Started;
        public bool Full=>bubbles.Count>=Capacity;
        public bool Held;
        public event Action<Question> Joined;
        int serial;
        bool resumeReading;
        double resumeHeat;
        void RememberPhase(){resumeReading=Phase==Phase.Reading;resumeHeat=Heat;}
        void ClearBubbles()
        {
            bubbles.Clear();Active=null;Fusion=null;Held=resumeReading=false;
        }
        void AddBubble(Question question,double t,string topic)
        {
            int slot=0;
            while(bubbles.Any(b=>b.Slot==slot))slot++;
            Active=new Bubble(++serial,slot,question,topic,t);
            bubbles.Add(Active);
        }
        void RemoveActive()
        {
            bubbles.Remove(Active);
            Active=bubbles.LastOrDefault();Held=false;
        }
        public bool CanAnswer(Bubble bubble)=>bubble!=null && bubbles.Contains(bubble) &&
            (!Merging || !Fusion.Includes(bubble)) && (Phase==Phase.Reading || Phase==Phase.Asking);
        public void Select(Bubble bubble)
        {
            if(CanAnswer(bubble))Active=bubble;
        }
        public void ForgetProposal(){if(!Merging)Fusion=null;}
        public bool Propose(Bubble a,Bubble b,Question combined,string topic,double now)
        {
            if(Fusion!=null || a==b || !bubbles.Contains(a) || !bubbles.Contains(b) ||
                a.Joined || b.Joined || combined==null || bubbles.Any(x=>x.Question.Text==combined.Text))
                return false;
            double settle=Math.Max(a.Born,b.Born)+3.35-now;
            Fusion=new Fusion(a,b,combined,topic,Math.Max(.85,settle));
            return true;
        }
        void AdvanceFusion(double dt,double now)
        {
            var f=Fusion;
            if(f==null)return;
            if(!f.Started)
            {
                if(Held || Phase!=Phase.Asking && Phase!=Phase.Reading)return;
                f.Wait-=dt;
                return;
            }
            f.Time+=dt;
            if(f.Progress<1)return;
            var merged=new Bubble(++serial,f.A.Slot,f.Result,f.Topic,now,true);
            bubbles.Remove(f.A);bubbles.Remove(f.B);bubbles.Add(merged);
            if(f.Includes(Active))Active=merged;
            Fusion=null;
            Joined?.Invoke(merged.Question);
        }
    }
}
