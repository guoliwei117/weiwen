using System;
using System.Windows;
using static WeiWen.Ink;

namespace WeiWen
{
    // Four matched inputs. The contact, travel and time are shared, not the results.
    internal sealed class Stage
    {
        public readonly Thermal[] pets;
        public const double Length=16;
        public const int W=1280,H=720;
        public const double Scale=2.20,Floor=516;
        public static readonly int[] pins={36,8,21,0};
        public static readonly string[] actions={"按压头顶","拉住小手","提起小脚","悬提摇晃"};
        public int Part,Touch=-1;
        public double Time,Progress,CursorOpacity,Lift;
        public V Offset,Cursor,Drag;
        public bool Down=>Touch>=0;
        public bool Dropping=>!Down&&released<1.36;
        V dropOrigin,downPoint;
        double released=2,dropLift;
        readonly V[] contact=new V[2];
        public Stage(int resolution)
        {
            pets=new[]{new Thermal(resolution),new Thermal(resolution)};
            pets[1].Rig.Dynamics.XPBD=true;
            Reset();
        }
        public static V ToScreen(V p)=>new V(W*.25+(p.X-80)*Scale,Floor+(p.Y-145)*Scale);
        public V Local(V panel)=>(panel-new V(W*.25,Floor))/Scale+new V(80,145)-Offset;
        public void Reset()
        {
            foreach(var pet in pets)pet.Rig.Dynamics.Clear();
            Time=0;Progress=0;Part=0;Touch=-1;released=2;Offset=Drag=Cursor=default(V);
            Lift=CursorOpacity=0;
            Step(0,true);
        }
        public void Press(int i,V pointer)
        {
            Touch=i;downPoint=pointer;
            dropOrigin=Offset;
            Drag=default(V);
            for(int k=0;k<2;k++){
                var s=pets[k].Rig.Dynamics;
                s.Grab(i);contact[k]=s.At(i);
            }
        }
        public void Move(V pointer)
        {
            if(!Down)return;
            Cursor=pointer;
            var travel=pointer-downPoint;
            bool head=Touch>=24||Touch==0;
            bool press=head&&travel.Y>0;
            double slack=head?press?27:7:Touch<14?53:38;
            var rest=travel.Limit(slack);
            Offset=dropOrigin+travel-rest;
            Offset.X=Math.Max(-62,Math.Min(62,Offset.X));
            Offset.Y=Math.Max(-44,Math.Min(0,Offset.Y));
            Drag=rest;
            Lift=Smooth(Math.Max(-Offset.Y/36,Math.Abs(Offset.X)/72));
            for(int k=0;k<2;k++)pets[k].Rig.Dynamics.Target=contact[k]+rest;
        }
        public void Release()
        {
            if(!Down)return;
            Touch=-1;releaseCursor=Cursor;released=0;dropOrigin=Offset;dropLift=Lift;
            foreach(var pet in pets){
                var s=pet.Rig.Dynamics;
                s.LandingStrength=Lift;s.Release();
            }
        }
        V releaseCursor;
        public void Step(double dt,bool draw)
        {
            if(!Down)
            {
                released+=dt;
                double u=Sat(released/.30);
                Offset=new V(dropOrigin.X*(1-Smooth(released/.55)),dropOrigin.Y*(1-Smooth(u)));
                Lift=dropLift*(1-Smooth(released/.34));
            }
            var pose=Pose.At(Time,.48,1);
            pose.Look=.21*Math.Sin(Time*.93);pose.Lift=0;
            pose.Blink=Smooth(1-Math.Abs((Time%4)-2.57)/.13);
            if(Down&&Touch>=24&&Drag.Y>0)pose.Blink=Smooth((Drag.Y-14)/12);
            for(int k=0;k<2;k++)
            {
                var s=pets[k].Rig.Dynamics;
                s.Offset=Offset;s.Lift=Lift;
                if(draw)pets[k].Frame(pose,dt);else pets[k].Rig.Update(pose,dt);
            }
            Pose=pose;
        }
        public Pose Pose;
        static V Path(int scene,double u)
        {
            double s=Smooth(u/.37);
            switch(scene)
            {
                case 0:return new V(3*Math.Sin(2*Math.PI*u),26*s-12*Smooth((u-.49)/.19)+11*Smooth((u-.71)/.23));
                case 1:return new V(-66*s,-7*s-23*Smooth((u-.48)/.24)+18*Smooth((u-.76)/.21));
                case 2:return new V(52*s-18*Smooth((u-.56)/.31),-68*s+8*Smooth((u-.82)/.18));
                default:return new V(59*Math.Sin((u-.18)*Math.PI*5.2)*Smooth((u-.08)/.2)*Smooth((1-u)/.18),-48*Smooth(u/.25));
            }
        }
        public void Demo(double time,double dt,bool draw)
        {
            Time=time;Part=Math.Min(3,(int)(time/4));Progress=(time-Part*4)/4;
            int pin=pins[Part];
            double age=Progress*4;
            double u=(age-.48)/1.91;
            if(u<0){
                Cursor=pets[0].Rig.Dynamics.At(pin)+new V(26,-12)*(1-Smooth(age/.48));
                CursorOpacity=Smooth(age/.24);
            }
            else if(u<1){
                if(!Down)Press(pin,pets[0].Rig.Dynamics.At(pin));
                Move(downPoint+Path(Part,u));CursorOpacity=1;
            }
            else {
                Release();
                Cursor=releaseCursor+new V(27,8)*Smooth((age-2.39)/.56);
                CursorOpacity=1-Smooth((age-2.53)/.46);
            }
            Step(dt,draw);
        }
    }
}
