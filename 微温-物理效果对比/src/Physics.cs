using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using static WeiWen.Ink;

namespace WeiWen
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Edge
    {
        internal int a,b;
        internal double stiffness,spring,drag;
        public Edge(int i,int j,double k,double s,double d){a=i;b=j;stiffness=k;spring=s;drag=d;}
    }

    // A common set of material landmarks, pointer and rest pose. Only A uses a
    // 2D force network. B also uses the two depth poles to form 16 tetrahedra.
    internal sealed class Suspension
    {
        const int Count=42, Rim=24, Front=40,Back=41;
        readonly V[] x=new V[Count],v=new V[Count],g=new V[Count],prev=new V[Count],acc=new V[Count];
        readonly double[] inv=new double[Count],radius=new double[16];
        readonly Jello.SpringNetwork spring=new Jello.SpringNetwork();
        static readonly Edge[] edges=Connections();
        public bool XPBD,Active;
        public double Airborne,Landing,AreaRatio,MaxSpeed;
        public long Steps;
        public int Pin=-1;
        public V Target;
        V start,heldPos,pan,panSpeed;
        double elapsed;
        bool ready;

        [DllImport("WeiXPBD.dll",CallingConvention=CallingConvention.Cdecl)]
        static extern int Project([In,Out] V[] pos,[In] V[] goal,[In] Edge[] edges,int links,[In] double[] inv,double dt,int iterations);
        static Edge[] Connections()
        {
            var e=new List<Edge>();
            void Add(int a,int b,double k,double s,double damp)=>e.Add(new Edge(a,b,k,s,damp));
            Add(0,1,14800,950,10);Add(1,2,11400,1050,9);Add(2,3,13000,1100,9);Add(1,3,3800,330,3.8);
            for(int i=0;i<4;i++){
                int root=4+i*5,parent=i<2?1:3;
                Add(parent,root,22000,1410,12);
                Add(2,root,12800,790,7);
                for(int j=0;j<4;j++)Add(root+j,root+j+1,14500,1110,8.4);
                for(int j=0;j<3;j++)Add(root+j,root+j+2,2700,355,4.2);
            }
            Add(4,9,8500,500,6);Add(14,19,8500,500,6);
            for(int i=0;i<16;i++)
            {
                int n=Rim+i;
                Add(n,Rim+(i+1)%16,13100,880,6.1);
                Add(n,Rim+(i+2)%16,3100,280,3.4);
                Add(0,n,3600,108,1.75);
                if(i<8)Add(n,n+8,1450,66,2.2);
                Add(n,Front,1450,0,0);
                Add(n,Back,1450,0,0);
            }
            Add(Front,Back,4800,0,0); Add(0,Front,2200,0,0); Add(0,Back,2200,0,0);
            Add(1,Rim+3,7260,375,6);Add(1,Rim+5,7260,375,6);
            return e.ToArray();
        }
        public V At(int index)=>x[index];
        public void Grab(int index)
        {
            Pin=index;heldPos=start=Target=x[index];Active=true;elapsed=0;
        }
        public void Release(){Pin=-1;elapsed=0;}
        public void Clear()
        {
            ready=Active=false;Pin=-1;Airborne=Landing=elapsed=0;pan=panSpeed=default(V);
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
                for(int j=1;j<5;j++){
                    double u=j*.25;
                    var hanging=b.Arm ? new V(b.Sign*(14*Math.Sin(u*2.6)+4*u),31*u,13*u)
                                      : new V(b.Sign*(8*Math.Sin(2.83*u)-u),45*u,14*u);
                    double loose=Airborne*(Pin>=root&&Pin<root+5?.2:1);
                    g[root+j]=V.Blend(b.Points[j],g[root]+hanging,loose);
                }
            }
            for(int i=0;i<16;i++){
                double a=i*Math.PI/8;
                g[Rim+i]=g[0]+new V(Math.Cos(a)*r.Rx,Math.Sin(a)*r.Ry);
            }
            g[Front]=g[0]+new V(0,0,33);g[Back]=g[0]-new V(0,0,33);
        }
        // A moving frame applies the same acceleration and grab to both materials.
        void Step(double dt,V shift,double area)
        {
            var deltaSpeed=(shift-panSpeed)*(1-Math.Exp(-32*dt));
            panSpeed+=deltaSpeed;
            var inertia=deltaSpeed/dt;
            var travel=Pin<0?default(V):Target-start;
            var squeeze=Pin>=Rim?Math.Max(0,travel.Y):0;
            var traction=(Pin>=4&&Pin<Rim)?travel:default(V);
            var oldHandle=heldPos;
            if(Pin>=0)heldPos+=(Target-heldPos).Limit(910*dt);
            for(int i=0;i<Count;i++)
            {
                bool face=i>=Rim||i==0,tube=i>=4&&i<Rim;
                bool grabbed=Pin>=4&&Pin<Rim&&tube&&(Pin-4)/5==(i-4)/5;
                double weight=i==0?.35:i==3?.53:i<4?.78:tube?1+.14*((i-4)%5):1.13;
                inv[i]=i==Pin?0:weight;
                V target=g[i];
                if(face)target+=new V(0,Landing*8);
                if(tube||i<4)target+=traction*(grabbed?.38:i==3?.075:.14);
                if(i>=Rim&&i<Front&&Pin>=Rim&&Pin<Front){
                    int d=Math.Abs(i-Pin); d=Math.Min(d,16-d);
                    if(d==1)target+=travel*.53;
                    else if(d==2)target+=travel*.23;
                }
                double k=face?126:tube?182:239;
                if(i==3)k+=Smooth(squeeze/12)*380;
                if(!XPBD)k*=face?.79:tube?.60:.88;
                double drag=XPBD?15.2:4.7;
                double lift=Airborne*(face?200:tube?510:384);
                double lag=face?.49:tube?.79:.70;
                if(Pin<0)k+=180*Smooth(elapsed/.36);
                acc[i]=(target-x[i])*k-v[i]*drag+new V(0,lift)-inertia*lag;
                if(i<4&&i>0)acc[i].Y+=Landing*1050;
                if(XPBD)acc[i].Z+=(g[i].Z-x[i].Z)*320-v[i].Z*4;
                if(i==Pin){
                    x[i]=heldPos;v[i]=(heldPos-oldHandle)/dt;
                }
            }
            if(XPBD)
            {
                for(int i=0;i<Count;i++){
                    prev[i]=x[i];
                    if(i!=Pin)x[i]+=(v[i]+acc[i]*dt)*dt;
                }
                if(Project(x,g,edges,edges.Length,inv,dt,6)==0)throw new InvalidOperationException("XPBD did not run");
                for(int i=0;i<Count;i++)if(i!=Pin)v[i]=(x[i]-prev[i])/dt;
            }
            else spring.Step(x,v,g,acc,edges,inv,dt,area);
            for(int i=0;i<(XPBD?Count:40);i++){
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

        public V Offset;
        public double Lift;
        public void Advance(Rig r,double dt)
        {
            Airborne=Lift;
            elapsed+=dt;
            Landing=Pin<0?Smooth(1-Math.Abs((elapsed-.235)/.127))*LandingStrength:0;
            Rest(r);
            if(!ready||!Active){Array.Copy(g,x,Count);ready=true;AreaRatio=1;return;}
            var area=Area(g);
            var speed=dt>.0001?((Offset-pan)/dt).Limit(590):default(V);
            pan=Offset;
            int n=Math.Max(1,(int)Math.Ceiling(dt*240-.000001));
            if(dt>0)for(int s=0;s<n;s++)Step(dt/n,speed,area);
            AreaRatio=Area(x)/area;
            if(!(AreaRatio>.1&&AreaRatio<3))throw new ArithmeticException("Head area "+AreaRatio);
            if(Pin<0&&elapsed>1.36){Clear();return;}
            double seat=Pin<0?Smooth((elapsed-.78)/.58):0;
            V Pos(int i)=>V.Blend(x[i],g[i],seat);
            var center=default(V);
            for(int i=0;i<16;i++)center+=Pos(Rim+i)/16;
            r.Head=V.Blend(Pos(0),center,.61);
            r.Neck=Pos(1);r.Spine=Pos(2);r.Pelvis=Pos(3);
            double a=Clamp(Math.Atan2(r.Head.X-r.Pelvis.X,Math.Max(40,r.Pelvis.Y-r.Head.Y)),-.53,.53);
            r.Roll+=a*.73;
            r.PeakAngle+=a*.7;
            r.FaceYaw+=a*.38;
            r.FacePitch+=Airborne*.14;
            if(Pin>=4&&Pin<Rim){
                double glance=Smooth((Target-start).Length/29);
                r.FaceYaw=Lerp(r.FaceYaw,Math.Atan2(Target.X-r.Head.X,59),glance*.58);
                r.FacePitch=Lerp(r.FacePitch,Math.Atan2(Target.Y-r.Head.Y,85),glance*.65);
            }
            for(int i=0;i<4;i++){
                var b=r.Limbs[i];double before=b.Length();
                for(int j=0;j<5;j++)b.Points[j]=Pos(4+i*5+j);
                b.Stretch=b.Length()/before;
            }
            for(int i=0;i<16;i++){
                var radial=Pos(Rim+i)-r.Head;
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
