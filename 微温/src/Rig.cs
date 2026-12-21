using System;
using System.Windows;
using static WeiWen.Ink;

namespace WeiWen
{
    // Orthographic rig space: X right, Y down, Z toward the viewer. Units are device-independent pixels.
    internal struct V
    {
        public double X,Y,Z;
        public V(double x,double y,double z=0){X=x;Y=y;Z=z;}
        public static V operator +(V a,V b)=>new V(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
        public static V operator -(V a,V b)=>new V(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
        public static V operator *(V a,double k)=>new V(a.X*k,a.Y*k,a.Z*k);
        public static V operator /(V a,double k)=>a*(1/k);
        public static double Dot(V a,V b)=>a.X*b.X+a.Y*b.Y+a.Z*b.Z;
        public static V Cross(V a,V b)=>new V(a.Y*b.Z-a.Z*b.Y,a.Z*b.X-a.X*b.Z,a.X*b.Y-a.Y*b.X);
        public double Length=>Math.Sqrt(X*X+Y*Y+Z*Z);
        public V Unit=>this/Math.Max(1e-9,Length);
        public V Limit(double size)=>Length>size?Unit*size:this;
        public Point XY=>new Point(X,Y);
        public static V Blend(V a,V b,double t)=>a+(b-a)*t;
    }


    // A soft tube follows five material points. The renderer and the pointer both
    // use this curve so a grab stays on the same part as the tube bends.
    internal sealed class Tendril
    {
        public const int Count=5, Last=Count-1;
        public readonly V[] Points=new V[Count];
        public readonly int Sign;
        public readonly bool Arm;
        public V Root=>Points[0];
        public V Middle=>Points[2];
        public V Tip=>Points[4];
        public Tendril(int side,bool arm){Sign=side;Arm=arm;}
        public void Rest(V root,V mid,V tip)
        {
            Points[0]=root; Points[2]=mid; Points[4]=tip;
            var bow=(mid-(root+tip)*.5)*.15;
            Points[1]=(root+mid)*.5+bow;
            Points[3]=(mid+tip)*.5+bow;
        }
        public double Length()
        {
            double total=0;
            for(int i=1;i<Count;i++)total+=(Points[i]-Points[i-1]).Length;
            return total;
        }
        public double Stretch=1;
    }

    // Seated animation targets, independent of the grab / suspension solver.
    // Inputs are already faded by the stage so an interrupted gesture can settle.
    internal readonly struct BodyMotion
    {
        public readonly V Spine,Neck,Head;
        public readonly double ChestRise,Breath,FaceYaw,FacePitch,Roll,PeakAngle;
        readonly double sleep,look,stretch,nod,think,offer,listen,voice,handRise;

        static double Breathe(double time,double awake)
        {
            // Blend clocks rather than their frequencies. Waking after hours
            // of idle time must not cycle through hours of animation in a second.
            double quiet=Math.Sin(1.86*time+.18*Math.Sin(.65*time));
            return Lerp(Motion.Breath(time),quiet,awake);
        }

        static double ReadLine(double time)
        {
            // Follow one line, linger at the end, then return more quickly.
            double u=.205*time+.045*Math.Sin(.69*time);
            u-=Math.Floor(u);
            return 2*(Smooth((u-.06)/.54)-Smooth((u-.71)/.16))-1;
        }

        public BodyMotion(Pose p)
        {
            double w=Sat(p.Awake),t=p.Time;
            sleep=1-w;
            look=p.Look;
            stretch=p.Stretch;
            nod=Sat(p.Nodding);
            listen=w*Sat(p.Listening)*(1-nod);
            voice=listen*Sat(p.Voice);
            double focus=Sat(Math.Max(p.Focus,p.Thinking));
            double asking=Sat(p.Asking);
            double free=w*(1-Sat(p.Listening))*(1-nod)*(1-Sat(Math.Abs(stretch)));
            // Keep the afterglow of a dismissed question from starting another chin stroke.
            think=free*Math.Min(Sat(p.Thinking),1-asking);
            double ask=free*asking;
            // The open palm follows the rising question, then returns to the lap
            // as the heat disperses, even if the user hasn't answered yet.
            offer=ask*(.13+.87*focus);
            double read=free*(1-focus)*(1-asking);
            double scan=read*ReadLine(t);

            // A breath starts in the chest. The shoulders, head and resting
            // hands follow it, while the crossed legs stay on the desktop.
            ChestRise=(.85+.8*sleep)*Breathe(t,w);
            double shoulders=(1.12+1.05*sleep)*Breathe(t-.09,w);
            Breath=Breathe(t-.18,w);
            handRise=(.57+.43*sleep)*Breathe(t-.29,w);
            double rise=(1.42+1.32*sleep)*Breath+4.6*stretch-6.4*nod
                -1.8*think+1.35*ask-1.6*listen+.75*voice;
            double lean=.42*Math.Sin(t*1.26)+sleep*.61*Breath
                +read*ReadLine(t-.15)+look*(1.8*think+2.4*ask+4.6*listen);
            Spine=new V(80+.35*lean,108+sleep*6-ChestRise-2.2*stretch+1.65*nod,1);
            Neck=new V(80+.62*lean,93+sleep*13-shoulders-3.55*stretch+2.85*nod+.84*think,2);
            Head=new V(80+lean-sleep*3.7-1.7*look,56.9+sleep*18.8-rise,7+sleep*14);

            FaceYaw=look*((.44+.285*p.Lift)*w-.16*think-.285*listen-.23*nod)
                +sleep*.34+.085*scan;
            FacePitch=.54*sleep+(.012-.236*p.Lift)*w-(.018+.023*sleep)*Breath
                +.05*read+.15*think-.055*ask+.185*listen-.039*voice+.21*nod-.09*stretch;
            Roll=.016*Math.Sin(t*1.26)+sleep*(.168+.023*Breath)
                -look*((.07+.25*p.Lift)*w-.21*think+.115*listen-.19*nod);
            PeakAngle=Roll*.24+look*(.59+.318*p.Lift)*w+.95*sleep+.018*Math.Sin(1.36*t);
        }

        public void Arm(int side,out V root,out V mid,out V tip)
        {
            double hand=Smooth(.5+.56*look*side);
            double chin=hand*think,palm=hand*offer;
            double reach=Smooth(stretch),arc=4*reach*(1-reach);
            double sway=look*2.5;
            root=Neck+new V(side*(15.8+.4*ChestRise),5.7,3.3);
            mid=new V(80+side*18.7+sway,110.6+sleep*5.8-.72*ChestRise,15.7);
            tip=new V(80+side*5.4+sway*1.93,119.1+sleep*4.4-handRise,24.4);
            // Open both arms as the spine stretches. In thought just one hand
            // rises under the chin, turning outward as the question leaves.
            mid+=new V(side*(5.7*reach+3.6*chin+5.5*palm),-1.6*stretch+nod-1.4*listen);
            tip+=new V(side*(26*reach+3.5*chin+24*palm),
                -16*stretch+3.5*arc-15*chin-15*palm-6.4*listen-1.15*voice+1.65*nod,
                2.6*(chin+listen)-1.8*reach+4*arc);
        }
    }

    internal sealed class Rig
    {
        public readonly Tendril[] Limbs={new Tendril(-1,true),new Tendril(1,true),new Tendril(-1,false),new Tendril(1,false)};
        public readonly Suspension Dynamics=new Suspension();
        public V Pelvis, Spine, Neck, Head;
        public double Rx,Ry,FaceYaw,FacePitch,Roll,PeakAngle,Peak,Shear,ChestRise;

        public int Held=>Dynamics.GripLimb;
        public bool Moving=>Dynamics.Active;
        public V Bead
        {
            get
            {
                double tip=PeakAngle-Dynamics.Angle;
                double x=Math.Sin(tip),y=-Math.Cos(tip);
                return Head+Dynamics.Rotate(new V(Rx*(x+Shear*y),Ry*y))*((1+Peak)/Dynamics.Polar(x,y));
            }
        }
        public void Grab(int limb,Point at)=>Dynamics.Begin(this,limb,at);
        public void Drag(Point at)=>Dynamics.Move(at);
        public void Release()=>Dynamics.Release();
        public void Reset()=>Dynamics.Clear();
        public void Update(Pose p,double dt)
        {
            double w=Sat(p.Awake), sl=1-w, t=p.Time;
            var motion=new BodyMotion(p);
            double breath=motion.Breath,direction=p.Look;
            Pelvis=new V(80,126,0);
            Spine=motion.Spine;Neck=motion.Neck;Head=motion.Head;ChestRise=motion.ChestRise;
            Rx=45.3+.47*sl-.36*breath-.84*p.Stretch+.48*p.Nodding;
            Ry=40.8-2.25*sl+.31*breath+.97*p.Stretch-.51*p.Nodding;
            FaceYaw=motion.FaceYaw;FacePitch=motion.FacePitch;
            Roll=motion.Roll;PeakAngle=motion.PeakAngle;
            Peak=.088+.042*w+.07*Smooth((p.Heat-.57)*2.35)+.012*Math.Sin(t*2.66);
            Shear=0;
            foreach(var b in Limbs)
            {
                int s=b.Sign;
                if(b.Arm)
                {
                    motion.Arm(s,out var root,out var mid,out var tip);
                    b.Rest(root,mid,tip);
                }
                else b.Rest(Pelvis+new V(s*11.8,-.5,.3),
                    new V(80+s*26.2+direction*1.05,131.5,20),
                    new V(80-s*3.4+direction*1.24,138.1,s<0?27.8:32.6));
                b.Stretch=1;
            }
            // The interactive A player caps a delayed render tick at 55 ms.
            Dynamics.Advance(this,Math.Max(0,Math.Min(.055,dt)));
        }
    }
}
