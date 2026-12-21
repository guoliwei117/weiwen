using System;
using System.Windows;
using System.Linq;

namespace WeiWen
{
    internal static partial class Checks
    {
        static void BodyChecks()
        {
            // Sample a long idle at two points in the session, including the clock wrap.
            var rig=new Rig();
            foreach(double start in new[]{0.0,86400.0})
            {
                double high=1000,low=0,handMin=1000,handMax=0,big=0,small=100,step=0;
                bool planted=true,paired=true;
                for(int i=0;i<=300;i++)
                {
                    var p=Pose.At(start+i*.04,.09,0);
                    var prior=rig.Head;
                    rig.Update(p,.04);
                    if(i>0)step=Math.Max(step,(rig.Head-prior).Length);
                    high=Math.Min(high,rig.Head.Y);low=Math.Max(low,rig.Head.Y);
                    handMin=Math.Min(handMin,rig.Limbs[0].Tip.Y);
                    handMax=Math.Max(handMax,rig.Limbs[0].Tip.Y);
                    planted&=rig.Pelvis.Y==126&&rig.Limbs.Skip(2).All(l=>l.Tip.Y>=136.5&&l.Tip.Y<=138.2);
                    double r=Thermal.BubbleRadius(p);
                    big=Math.Max(big,r);small=Math.Min(small,r);
                    if(r>10)paired&=rig.Head.Y>76;
                    if(r<4)paired&=rig.Head.Y<75;
                }
                Report($"INFO  sleep at {start}s, travel {low-high:F2}, hand {handMax-handMin:F2}, max step {step:F2}, bubble radius {small:F2}..{big:F2}");
                Check(planted&&low-high>4&&low-high<7&&handMax-handMin>1.3&&step<.35,"Relaxed breath reaches resting hands without sliding feet");
                Check(paired&&big>10&&small<4,"Nose bubble expands on exhale and contracts on inhale");
            }
            var state=new Session();
            var art=new StageArt(state,new Preferences{Scale=1},new Point(700,460),new Rect(0,0,960,600));
            art.Update(0,true);
            void To(double end)
            {
                while(art.Time<end)
                {
                    double t=Math.Min(end,art.Time+.04);
                    state.Advance(t);art.Update(t);
                }
            }
            art.Dragging=true;To(.23);
            Check(art.LastPose.SleepBubble<.01,"Sleep bubble withdraws on grab");
            art.Dragging=false;state.Stir(art.Time);To(.8);
            Check(art.LastPose.SleepBubble<.001&&art.LastPose.Awake>.4,"Weak shake leaves a sleepy half-awake pose");
            To(3);
            Check(art.LastPose.SleepBubble>.99&&art.LastPose.Awake<.01,"Breathing resumes after dozing off");
            state.Begin(Mode.Demo,3);art.AwakenedAt=3;To(3.4);
            rig=art.Pet.Rig;
            double Hands()=>rig.Limbs[1].Tip.X-rig.Limbs[0].Tip.X;
            Check(art.LastPose.SleepBubble<.001&&Hands()>48,"Stretch opens both arms");
            To(4.3);Check(Hands()<15,"Hands settle back onto lap");
            state.Hurry();To(5.2);
            double hand=rig.Limbs[0].Tip.X;
            Check(art.LastPose.Thinking>.9&&rig.Limbs[0].Tip.Y<110,"A thinking hand rises to the chin");
            state.Present(Prompts.Demo(Kind.Cause,0),state.Generation,art.Time);
            art.Born=art.Time;To(5.9);
            Check(rig.Limbs[0].Tip.X<hand-12&&art.LastPose.Asking>.95,"The same arm opens toward the question");
            state.Listen(art.Time);art.Air.Level=.8;art.Air.MicOn=true;To(6.6);
            Check(art.LastPose.Listening>.99&&art.LastPose.Voice>.7,"Listening posture follows the input envelope");
            state.Release(true,art.Time);To(6.93);
            Check(art.LastPose.Nodding>.95&&art.LastPose.Voice<.1,"A confirmed answer gets a nod with no stale input");
            To(7.61);double y=rig.Head.Y;
            To(7.65);Check(Math.Abs(rig.Head.Y-y)<.4&&art.LastPose.Lift<.01,"No head snap when a dissolved question clears");
            state.Hurry();To(7.8);state.Present(Prompts.Demo(Kind.Example,1),state.Generation,art.Time);
            art.Born=art.Time;To(9);state.Finish(9,false);To(9.32);
            Check(art.LastPose.Nodding==0,"Deferring a question does not trigger the answer nod");
            To(11);art.Pat(11);To(11.18);
            Check(state.Live && art.LastPose.Nodding>.5,"Patting an awake buddy keeps the session active");
            state.Sleep(11.18);To(14);
            var generation=state.Generation;
            var nose=art.Pet.Nose+new Vector(1.53,.92)*Thermal.BubbleRadius(art.LastPose);
            Check(art.At(art.World(nose))==ActionId.Move,"Nose bubble accepts the same gesture as the head");
            art.Pat(14);To(14.18);
            Render.Paint(1000,804,1,art.Paint);
            Check(art.LastPose.SleepBubble==0 && art.LastPose.Nodding>.5 && !state.Sharing,
                "A pat pops the bubble without starting observation");
            To(14.8);Check(art.LastPose.SleepBubble==0,"Bubble stays gone briefly");
            To(16);
            Check(state.Phase==Phase.Sleeping && state.Generation==generation && art.LastPose.SleepBubble>.99,
                "Bubble regrows while the same sleep continues");
        }
    }
}
