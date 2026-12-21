using System;
using System.Collections.Generic;
using Jello;
using static WeiWen.Ink;

namespace WeiWen
{
    // Jello Physics, material A. Four body points, four five-point limbs, 16 rim points.
    internal sealed partial class Suspension
    {
        const int Count=40, Rim=24;
        readonly V[] x=new V[Count],v=new V[Count],g=new V[Count],acc=new V[Count];
        readonly double[] inv=new double[Count],radius=new double[16];
        readonly Jello.SpringNetwork spring=new Jello.SpringNetwork(Rim,16);
        static readonly Edge[] edges=Connections();
        public bool Active;
        // Only the historical A replay test opts out of the approved hanging pose.
        internal bool NaturalHang=true;
        public double Airborne,Landing,AreaRatio,MaxSpeed;
        public long Steps;
        public int Pin=-1;
        public V Target;
        V start,heldPos,pan,panSpeed;
        double elapsed;
        bool ready;

        static Edge[] Connections()
        {
            var e=new List<Edge>();
            void Add(int a,int b,double s,double damp)=>e.Add(new Edge(a,b,s,damp));
            Add(0,1,950,10);Add(1,2,1050,9);Add(2,3,1100,9);Add(1,3,330,3.8);
            for(int i=0;i<4;i++){
                int root=4+i*5,parent=i<2?1:3;
                Add(parent,root,1410,12);
                Add(2,root,790,7);
                for(int j=0;j<4;j++)Add(root+j,root+j+1,1110,8.4);
                for(int j=0;j<3;j++)Add(root+j,root+j+2,355,4.2);
            }
            Add(4,9,500,6);Add(14,19,500,6);
            for(int i=0;i<16;i++)
            {
                int n=Rim+i;
                Add(n,Rim+(i+1)%16,880,6.1);
                Add(n,Rim+(i+2)%16,280,3.4);
                Add(0,n,108,1.75);
                if(i<8)Add(n,n+8,66,2.2);
            }
            Add(1,Rim+3,375,6);Add(1,Rim+5,375,6);
            return e.ToArray();
        }
        public V At(int index)=>x[index];
        public void Clear()
        {
            // The preview retains the last impact for the small torso rebound
            // after the particles have settled. Release replaces its strength.
            ready=Active=false;Pin=-1;Airborne=Landing=elapsed=0;pan=panSpeed=slide=default(V);Lift=0;
            ResetGravity();
            Array.Clear(v,0,v.Length);
        }
        static double Clamp(double x,double a,double b)=>Math.Min(b,Math.Max(a,x));
        static double Area(V[] a)
        {
            double s=0;
            for(int i=0;i<16;i++){var p=a[Rim+i];var q=a[Rim+(i+1)%16];s+=p.X*q.Y-p.Y*q.X;}
            return Math.Abs(s)*.5;
        }
        void Rest(Rig r)
        {
            g[0]=r.Head; g[1]=r.Neck;g[2]=r.Spine;g[3]=r.Pelvis;
            for(int i=0;i<4;i++){
                var b=r.Limbs[i];
                int root=4+5*i;
                g[root]=b.Root;
                V previous=default(V),fall=default(V);
                bool free=Pin<root||Pin>=root+5;
                for(int j=1;j<5;j++){
                    double u=j*.25;
                    var hanging=b.Arm ? new V(b.Sign*(14*Math.Sin(u*2.6)+4*u),31*u,13*u)
                                      : new V(b.Sign*(8*Math.Sin(2.83*u)-u),45*u,14*u);
                    double loose=Airborne*(free?1:.2);
                    // Redirect only the unsupported resting curve. Carry over the
                    // length of every A segment and its depth, without pinning
                    // the moving particles or imposing a bend on the free tip.
                    if(NaturalHang&&free&&Airborne>0)
                    {
                        var d=hanging-previous;
                        previous=hanging;
                        double x=b.Sign*(b.Arm?10.8*(1-Math.Pow(1-u,3)):2.7*(1-(1-u)*(1-u)));
                        double dx=x-fall.X;
                        fall=new V(x,fall.Y+Math.Sqrt(d.X*d.X+d.Y*d.Y-dx*dx),hanging.Z);
                        hanging=fall;
                    }
                    if(free)hanging=SuspendedLimb(b,u,true,hanging);
                    g[root+j]=V.Blend(b.Points[j],g[root]+hanging,loose);
                    if(!free && swinging)g[root+j]=g[root]+SuspendedLimb(b,u,false,g[root+j]-g[root]);
                }
            }
            for(int i=0;i<16;i++){
                double a=i*Math.PI/8;
                g[Rim+i]=g[0]+new V(Math.Cos(a)*r.Rx,Math.Sin(a)*r.Ry);
            }
        }
        // A moving frame applies the acceleration of the moving contact.
        void Step(double dt,V shift,double area)
        {
            var deltaSpeed=(shift-panSpeed)*(1-Math.Exp(-32*dt));
            panSpeed+=deltaSpeed;
            var inertia=Local(deltaSpeed/dt);
            var travel=Pin<0?default(V):Target-start;
            var squeeze=Pin>=Rim?Math.Max(0,travel.Y):0;
            var traction=(Pin>=4&&Pin<Rim)?travel*(1-support):default(V);
            var oldHandle=heldPos;
            if(Pin>=0)heldPos+=(Target-heldPos).Limit(910*dt);
            for(int i=0;i<Count;i++)
            {
                bool face=i>=Rim||i==0,tube=i>=4&&i<Rim;
                bool grabbed=Pin>=4&&Pin<Rim&&tube&&(Pin-4)/5==(i-4)/5;
                inv[i]=i==Pin?0:InverseMass(i);
                V target=g[i];
                if(face)target+=new V(0,Landing*8);
                if(tube||i<4)target+=traction*(grabbed?.38:i==3?.075:.14);
                if(i>=Rim&&Pin>=Rim){
                    int d=Math.Abs(i-Pin); d=Math.Min(d,16-d);
                    if(d==1)target+=travel*.53;
                    else if(d==2)target+=travel*.23;
                }
                double k=face?126:tube?182:239;
                if(i==3)k+=Smooth(squeeze/12)*380;
                k*=face?.79:tube?.60:.88;
                double drag=4.7;
                double lift=Airborne*(face?200:tube?510:384);
                double lag=face?.49:tube?.79:.70;
                if(Pin<0)k+=180*Smooth(elapsed/.36);
                acc[i]=(target-x[i])*k-v[i]*drag+new V(Sin*lift,Cos*lift)-inertia*lag;
                if(i<4&&i>0)acc[i].Y+=Landing*1050;
                if(i==Pin){
                    x[i]=heldPos;v[i]=(heldPos-oldHandle)/dt;
                }
            }
            spring.Step(x,v,g,acc,edges,inv,Pin,dt,area);
            for(int i=0;i<Count;i++){
                if(i==Pin)continue;
                if(i==3||i>=14&&i<24){
                    double floor=g[i].Y+1+Airborne*27;
                    if(x[i].Y>floor&&(Pin<14||Pin>=24)){
                        x[i].Y= floor+(x[i].Y-floor)*Math.Exp(-dt*38);
                        if(v[i].Y>0)v[i].Y*=-.18;
                    }
                }
                // A guard only for dragging the pointer beyond the preview.
                v[i]=v[i].Limit(1050);
                var delta=x[i]-g[i];
                if(delta.Length>88){ x[i]=g[i]+delta.Limit(88);v[i]*=.38; }
                MaxSpeed=Math.Max(MaxSpeed,v[i].Length);
            }
            Steps++;
        }

        V slide;
        public double Lift;
        public void Advance(Rig r,double dt)
        {
            Drop(dt);
            Airborne=Lift;
            elapsed+=dt;
            Landing=Pin<0?Smooth(1-Math.Abs((elapsed-.235)/.127))*LandingStrength:0;
            PrepareSwing(dt);
            Rest(r);
            if(!ready||!Active){Array.Copy(g,x,Count);ready=true;AreaRatio=1;return;}
            var area=Area(g);
            if(swinging && GripLimb>=0)Target=V.Blend(start+restTravel,g[Pin],support);
            var speed=dt>.0001?((slide-pan)/dt).Limit(590):default(V);
            pan=slide;
            var cursorSpeed=Held && dt>.0001?((travel-previousTravel)/dt).Limit(920):default(V);
            previousTravel=travel;
            int n=Math.Max(1,(int)Math.Ceiling(dt*240-.000001));
            if(dt>0)for(int s=0;s<n;s++)
            {
                SwingStep(dt/n,cursorSpeed);
                Step(dt/n,speed,area);
            }
            FollowContact();
            AreaRatio=Area(x)/area;
            if(!(AreaRatio>.1&&AreaRatio<3)){Clear();return;}
            if(Pin<0&&elapsed>1.36){Clear();return;}
            double seat=Pin<0?Smooth((elapsed-.78)/.58):0;
            V Pos(int i)=>V.Blend(x[i],g[i],seat);
            var center=default(V);
            for(int i=0;i<16;i++)center+=Pos(Rim+i)/16;
            var head=V.Blend(Pos(0),center,.61);
            var pelvis=Pos(3);
            r.Head=Display(head);
            r.Neck=Display(Pos(1));r.Spine=Display(Pos(2));r.Pelvis=Display(pelvis);
            double a=Clamp(Math.Atan2(head.X-pelvis.X,Math.Max(40,pelvis.Y-head.Y)),-.53,.53);
            r.Roll+=a*.73+Angle;
            r.PeakAngle+=a*.7+Angle;
            r.FaceYaw+=a*.38;
            r.FacePitch+=Airborne*.14;
            if(Pin>=4&&Pin<Rim){
                double glance=Smooth((Target-start).Length/29)*(1-support*.65);
                r.FaceYaw=Lerp(r.FaceYaw,Math.Atan2(Target.X-head.X,59),glance*.58);
                r.FacePitch=Lerp(r.FacePitch,Math.Atan2(Target.Y-head.Y,85),glance*.65);
            }
            for(int i=0;i<4;i++){
                var b=r.Limbs[i];double before=b.Length();
                for(int j=0;j<5;j++)b.Points[j]=Display(Pos(4+i*5+j));
                b.Stretch=b.Length()/before;
            }
            for(int i=0;i<16;i++){
                var radial=Pos(Rim+i)-head;
                double th=i*Math.PI/8;
                radius[i]=Clamp(radial.X*Math.Cos(th)/r.Rx+radial.Y*Math.Sin(th)/r.Ry,.51,1.47);
            }
        }
        public double LandingStrength;
        // Smooth polar interpolation between the 16 simulated boundary samples.
        // Warps the analytic surface before shading, not a previously drawn image.
        public double Polar(double x,double y)
        {
            if(!Active)return 1;
            double q=Math.Atan2(y,x)*(8/Math.PI)+16;
            int i=(int)q;double t=q-i;
            double a=radius[(i-1)&15],b=radius[i&15],c=radius[(i+1)&15],d=radius[(i+2)&15];
            double f=b+t*.5*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
            return 1/Lerp(1,f,Smooth((x*x+y*y)/.44));
        }
    }
}
