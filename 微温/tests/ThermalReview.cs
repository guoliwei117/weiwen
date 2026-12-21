using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    // Exercise Session and StageArt together. A question is supplied synchronously
    // on the triggering tick, or delayed to exercise the Thinking state.
    internal sealed class HeatSequence
    {
        public readonly StageArt Art;
        public Session State=>Art.State;
        public HeatSequence(Mode mode)
        {
            var s=new Session();
            s.Begin(mode,0);
            Art=new StageArt(s,new Preferences{Scale=1},new Point(510,460),new Rect(0,0,960,600));
            Art.Update(0,true);
        }
        public Pose Until(double target,bool deliver=true)
        {
            while(Art.Time<target)
            {
                double t=Math.Min(target,Art.Time+.125);
                State.Advance(t);
                if(deliver&&State.Phase==Phase.Thinking)
                {
                    State.Present(Prompts.Demo(Kind.Cause,0),State.Generation,t);
                    Art.Born=t;
                }
                Art.Update(t);
            }
            return Art.LastPose;
        }
        public Pose[] Demo()
        {
            var early=Until(2);
            var gathering=Until(5.625);
            var asking=Until(6.5);
            Until(7.625);
            State.Listen(Art.Time);
            Until(7.875);
            State.Release(true,Art.Time);
            return new[]{early,gathering,asking,Until(8.25),Until(9.125)};
        }
        public static Pose FixedView(double t,double focus=0)
        {
            var p=Pose.At(t,.76,1);
            p.Focus=focus;p.Look=p.Lift=0;p.Waiting=true;
            return p;
        }
    }

    internal static partial class Checks
    {
        // Measure the actual, softened WPF output rather than the input parameters.
        static int[] HeatPixels(Thermal pet,Pose p)
        {
            var image=Render.Paint(160,160,1,d=>pet.Composite(d,p));
            var rgb=new int[160*160];
            image.CopyPixels(rgb,640,0);
            return rgb;
        }
        static int RedMinusBlue(int c)=>((c>>16)&255)-(c&255);
        static double Redness(int[] pixels,int left,int top,int width,int height)
        {
            double total=0;
            for(int y=top;y<top+height;y++)for(int x=left;x<left+width;x++)
            {
                var c=pixels[y*160+x];
                total+=((c>>16)&255)-.5*(((c>>8)&255)+(c&255));
            }
            return total/(width*height);
        }
        static void ThermalChecks()
        {
            var pet=new Thermal(160);
            int[] Take(double t,double focus=0)
            {
                var p=HeatSequence.FixedView(t,focus);
                pet.Frame(p,0);
                return HeatPixels(pet,p);
            }
            // Keep only opaque pixels inside the same body part across every frame.
            // This excludes changes from silhouette motion and changing overlap.
            var region=new int[160*160];
            var frames=new int[6][];
            for(int i=0;i<frames.Length;i++)
            {
                frames[i]=Take(i==5?.8+1.0/60:.8*i);
                for(int y=23;y<147;y++)for(int x=35;x<125;x++)
                {
                    int k=y*160+x;
                    var pt=new Point(x+.5,y+.5);
                    int id=pet.Hit(pt);
                    int part=id>=0?id+1:id==-1&&y<83?5:0;
                    if(((uint)frames[i][k]>>24)<240 || (i>0&&part!=region[k]) ||
                       pet.Hit(pt+new Vector(0,2))!=id || pet.Hit(pt-new Vector(0,2))!=id ||
                       pet.Hit(pt+new Vector(2,0))!=id || pet.Hit(pt-new Vector(2,0))!=id)part=0;
                    region[k]=part;
                }
            }
            string[] names={"","left hand","right hand","left foot","right foot","head"};
            for(int part=1;part<=5;part++)
            {
                int n=0;
                double span=0,step=0;
                for(int k=0;k<region.Length;k++)if(region[k]==part)
                {
                    int lo=255,hi=-255;
                    for(int f=0;f<5;f++)
                    {
                        int w=RedMinusBlue(frames[f][k]);
                        lo=Math.Min(lo,w);hi=Math.Max(hi,w);
                    }
                    span+=hi-lo;
                    step+=Math.Abs(RedMinusBlue(frames[1][k])-RedMinusBlue(frames[5][k]));
                    n++;
                }
                Report($"INFO  {names[part]}: {n} shared pixels, R-B range {span/n:F1}, 1/60 s step {step/n:F1}");
                Check(n>45&&span>n*16&&step<span*.20,"Smooth circulating warmth at fixed heat on "+names[part]);
            }
            var free=frames[3];
            var gathered=Take(2.4,1);
            double brow=Redness(gathered,70,30,20,14),baseBrow=Redness(free,70,30,20,14);
            double crown=Redness(gathered,72,22,16,8),baseCrown=Redness(free,72,22,16,8);
            double cheek=Redness(gathered,70,65,20,12);
            Report($"INFO  forehead {baseBrow:F1} -> {brow:F1}, crown {baseCrown:F1} -> {crown:F1}, cheek {cheek:F1}");
            Check(brow>baseBrow+35&&crown>baseCrown+12&&brow>cheek+40,
                "Focus concentrates red above the eyes toward the crown at identical time, view and heat");

            var demo=new HeatSequence(Mode.Demo);
            var a=demo.Demo();
            Check(a[0].Focus<.05&&a[1].Focus>.35&&a[1].Focus<a[2].Focus&&a[2].Focus>.9&&a[2].Waiting,
                "Demo gathers warmth before publishing a question in the same tick");
            Check(a[3].Nodding>.8&&a[3].Heat<a[2].Heat&&a[4].Heat<.23&&a[4].Focus<.05&&
                !a[4].Waiting&&demo.State.Phase==Phase.Reading,"Acknowledgement cools the pet and resumes reading");
            var manual=new HeatSequence(Mode.Local);
            manual.Until(.5);manual.State.Hurry();
            var first=manual.Until(.625);
            var peak=manual.Until(1.375);
            double during=Redness(HeatPixels(manual.Art.Pet,peak),62,25,24,16);
            var settled=manual.Until(4);
            double after=Redness(HeatPixels(manual.Art.Pet,settled),62,25,24,16);
            Report($"INFO  manual question forehead {during:F1} -> {after:F1}");
            Check(first.Waiting&&first.Focus<peak.Focus&&peak.Focus>.9&&settled.Focus<.1&&settled.Waiting&&during>after+20,
                "Immediate manual question gathers then releases warmth while the question remains visible");
            var slow=new HeatSequence(Mode.Cloud);
            slow.Until(.5);slow.State.Hurry();
            var thinking=slow.Until(1.5,false);
            var late=slow.Until(8,false);
            Check(thinking.Focus>.9&&late.Focus>.95&&!late.Waiting&&slow.State.Phase==Phase.Thinking&&
                slow.Until(8.125).Focus>.9&&slow.State.Phase==Phase.Asking,"Long thinking holds heat through publication");
        }
    }

    internal static partial class Render
    {
        public static void ThermalReview()
        {
            var demo=new HeatSequence(Mode.Demo).Demo();
            var board=Paint(1340,784,1,d=>
            {
                d.DrawRectangle(new LinearGradientBrush(C("29263F"),C("202135"),64),null,new Rect(0,0,1340,784));
                d.DrawEllipse(Puff(C("7364BB"),.23),null,new Point(1090,155),750,660);
                d.DrawEllipse(Puff(C("D47784"),.16),null,new Point(173,745),620,515);
                string[] top={"0 秒","0.8 秒","1.6 秒","2.4 秒","同一时刻 · 聚热"};
                string[] bottom={"共读","即将提问","提问时","点头回应","降温后"};
                for(int row=0;row<2;row++)
                {
                    int y=382*row;
                    Say(d,row==0?"热量流动":"共读与回应",66,y+31,26,"FFE7D3",true);
                    Say(d,row==0?"固定温度和视角":"跟随演示模式取帧",230,y+39,17,"C8C3DF");
                    if(row==0)Line(d,Stroke(C("E3DCEE"),1,.18),1055,100,1055,350);
                    for(int i=0;i<5;i++)
                    {
                        int x=158+i*256;
                        var p=row==0?HeatSequence.FixedView(.8*Math.Min(i,3),i==4?1:0):demo[i];
                        d.PushTransform(new TranslateTransform(x-132,y+79));
                        d.PushTransform(new ScaleTransform(1.65,1.65));
                        new Thermal(264).Draw(d,p);
                        d.Pop();d.Pop();
                        Center(d,row==0?top[i]:bottom[i],x,y+356,18,C("F6EDF2"));
                    }
                }
            });
            File.WriteAllBytes(@"build\heat-review.png",Png(board));
        }
    }
}
