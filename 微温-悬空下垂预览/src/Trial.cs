using System;
using System.Windows;
using static WeiWen.Ink;

namespace WeiWen
{
    // Left is an unmodified 2.4 solver, right uses only the new rest curve.
    internal sealed class Trial
    {
        public readonly Thermal[] Pets;
        readonly Gaze[] gaze={new Gaze(),new Gaze()};
        public const int W=1280,H=720,Seconds=12;
        public const double Zoom=2.34,Floor=559,Up=.65,Swing=3.75,Stop=6.9,Release=9.85;
        public double Time;
        public bool Manual;
        public bool Down=>Pets[0].Rig.Dynamics.Held;
        public bool Active=>Pets[0].Rig.Moving;
        public readonly Pose[] Poses=new Pose[2];
        Point start;
        public Vector Over,origin;
        public Point Mouse;
        double released=4;
        public int Part=>Time<Up?0:Time<1.55?1:Time<Swing?2:Time<Stop?3:Time<Release?4:5;
        public static readonly string[] Phases={"坐姿","提起","悬空","左右摇晃","自然停稳","松手落地"};
        public Trial(int res)
        {
            Pets=new[]{new Thermal(res),new Thermal(res)};
            Pets[1].Rig.Dynamics.NaturalHang=true;
            Reset();
        }
        public void Reset()
        {
            foreach(var m in Pets)m.Rig.Reset();
            Time=0;Manual=false;released=4;Over=origin=new Vector();
            Step(0,true);
        }
        public Vector Offset=>Over+(Pets[0].Rig.Dynamics.Offset.XY-new Point());
        public Point ToCanvas(int panel,Point at)=>new Point(320+640*panel,Floor)+(at-new Point(80,145)+Offset)*Zoom;
        public Point Model(int panel,Point screen)=>new Point(80,145)+(screen-new Point(320+640*panel,Floor))/Zoom-Offset;
        public void Begin(Point model,int limb,int side)
        {
            var s=Pets[side].Rig.Dynamics;
            s.Begin(Pets[side].Rig,limb,model);
            Pets[1-side].Rig.Dynamics.Press(s.Pin,model);
            start=model;origin=Over;Mouse=start;released=0;
        }
        public void Drag(Vector travel)
        {
            Mouse=start+travel;
            Vector extra=Pets[0].Rig.Dynamics.Move(Mouse);
            Pets[1].Rig.Dynamics.Move(Mouse);
            Over=origin+extra;
            Over.X=Math.Min(17,Math.Max(-17,Over.X));
            Over.Y=Math.Min(18,Math.Max(-22,Over.Y));
        }
        public void LetGo()
        {
            if(!Down)return;
            foreach(var m in Pets)m.Rig.Release();
            origin=Over;released=0;
        }
        public void Step(double dt,bool render)
        {
            if(!Down){released+=dt;Over=origin*(1-Smooth(released/.32));}
            for(int k=0;k<2;k++)
            {
                var p=Pose.At(Time,.46,1);
                p.Look=.13*Math.Sin(.93*Time);p.Lift=0;
                p.Blink=Smooth(1-Math.Abs((Time%4)-2.46)/.125);
                var pet=Pets[k];
                if(Manual)
                {
                    Point? at=Down?(Point?)(Mouse-Offset+origin):null;
                    gaze[k].Update(ref p,at,pet.Rig.Head.XY,1,dt);
                }
                Poses[k]=p;
                if(render)pet.Frame(p,dt);else pet.Rig.Update(p,dt);
            }
        }
        public void Demo(double t,double dt,bool render)
        {
            Time=t;
            if(t>=Up&&t<Release)
            {
                if(!Down)Begin(Pets[0].Rig.Head.XY,-1,0);
                double u=Sat((t-Swing)/(Stop-Swing));
                double drift=53*Math.Sin(Math.PI*5*u)*Smooth(u/.17)*Smooth((1-u)/.20);
                Drag(new Vector(drift,-72*Smooth((t-Up)/.9)));
            }
            if(t>=Release)LetGo();
            Step(dt,render);
        }
    }
}
