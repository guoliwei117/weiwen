using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.CompilerServices;
using static WeiWen.Ink;

namespace WeiWen
{
    internal struct Pose
    {
        public double Time, Heat, Focus, Awake, Look, Lift, Nodding, Stretch, Blink, Listening, Energy;
        public double Thinking, Asking, Voice, SleepBubble, Puff;
        public Vector Eyes,Turn;
        public double Tracking;
        public bool Waiting;
        public static Pose At(double clock,double heat,double awake)
        {
            return new Pose{Time=clock,Heat=heat,Awake=awake,Look=.78,Lift=Math.Max(0,(heat-.34)*1.46),
                SleepBubble=1-Smooth(awake/.4)};
        }
    }

    // Orthographic, analytic ray casting of the rig, with a thermal field in head-local space.
    // A single CPU bitmap for WPF keeps the alpha around the character genuinely transparent.
    internal sealed partial class Thermal
    {
        public const double Left=-49, Top=-40, Size=260;
        public readonly Rig Rig=new Rig();
        readonly int edge;
        readonly int[] pixels;
        readonly sbyte[] ids;
        readonly float[] grains;
        readonly WriteableBitmap bitmap;
        static readonly double[] exponent = InitExp();
        static double[] InitExp()
        {
            var a=new double[5121];
            for(int i=0;i<5120;i++) a[i]=Math.Exp(-i/512.0);
            return a;
        }
        public Thermal(int resolution)
        {
            edge=(int)Math.Ceiling(resolution*Size/160); pixels=new int[edge*edge];
            grains=new float[edge*edge]; ids=new sbyte[pixels.Length];
            var r=new Random(92011);
            for(int i=0;i<pixels.Length;i++) grains[i]=(float)(r.NextDouble()+r.NextDouble()+r.NextDouble()-1.5);
            bitmap=new WriteableBitmap(edge,edge,96,96,PixelFormats.Pbgra32,null);
        }
        public int Hit(Point pt)
        {
            int x=(int)((pt.X-Left)*edge/Size), y=(int)((pt.Y-Top)*edge/Size);
            return x<x1||y<y1||x>x2||y>y2?-2:ids[y*edge+x];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)] static double Sq(double x)=>x*x;
        [MethodImpl(MethodImplOptions.AggressiveInlining)] static double E(double p) => p>9.99?0:exponent[(int)(p*512)];
        [MethodImpl(MethodImplOptions.AggressiveInlining)] static double SS(double x)=>x<=0?0:x>=1?1:x*x*(3-2*x);
        [MethodImpl(MethodImplOptions.AggressiveInlining)] static int Channel(double x,double a)=>(int)(x<=0?0:x>=255?255*a:x*a);
        struct Dye
        {
            public double R,G,B,A;
            public Dye(double r,double g,double b,double a=1){R=r;G=g;B=b;A=a;}
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Tint(double r,double g,double b,double mix)
            {
                R+=(r-R)*mix; G+=(g-G)*mix; B+=(b-B)*mix;
            }
            public void Over(Dye front)
            {
                if(front.A>=.999 || A<=0){this=front;return;}
                if(front.A<=0) return;
                A=front.A+A*(1-front.A); Tint(front.R,front.G,front.B,front.A/A);
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int Pixel(double n)
            {
                return A<.0039?0:(int)(A*255)<<24|Channel(R+n,A)<<16|Channel(G+n,A)<<8|Channel(B+n*.89,A);
            }
        }
        // Ray cast the variable-radius sweep along each short section of a tube.
        struct Section
        {
            public V A,Delta;
            public double Radius,DR,Base,Slope,MinX,MaxX,MinY,MaxY;
            public int Id;
            public double Start;
            public Section(V a,V b,double r,double end,int id,double start)
            {
                A=a; Radius=r; Delta=b-a;DR=end-r; Id=id;Start=start;
                Base=Sq(Delta.X)+Sq(Delta.Y)-Sq(DR);
                Slope=Base<.0001?0:Delta.Z/Math.Sqrt(Base*(Base+Sq(Delta.Z)));
                MinX=Math.Min(a.X-r,b.X-end)-1; MaxX=Math.Max(a.X+r,b.X+end)+1;
                MinY=Math.Min(a.Y-r,b.Y-end)-1; MaxY=Math.Max(a.Y+r,b.Y+end)+1;
            }
            public bool Cast(double x,double y,ref Surface nearest)
            {
                if(y<MinY || y>MaxY || x<MinX || x>MaxX) return false;
                double px=x-A.X, py=y-A.Y;
                double dot=px*Delta.X+py*Delta.Y+Radius*DR;
                double center=Base<.0001?(Delta.Z>=0?1:0):dot/Base;
                double peak=Radius*Radius-px*px-py*py+dot*center;
                double u=Sat(center+Slope*Math.Sqrt(Math.Max(0,peak)));
                double r=Radius+u*DR;
                px-=Delta.X*u; py-=Delta.Y*u;
                double sq=r*r-px*px-py*py;
                if(sq< -r*1.6) return false;
                double dz=Math.Sqrt(Math.Max(0,sq));
                double z=A.Z+Delta.Z*u+dz;
                if(z<nearest.Depth) return false;
                var norm=new V(px/r,py/r,dz/r);
                double alpha=SS(.5+sq/(3.12*r));
                if(nearest.Id==Id && nearest.Depth> -50) alpha=Math.Max(alpha,nearest.Cover);
                nearest=new Surface{Depth=z,Normal=norm,Cover=alpha,Id=Id,Local=Start+u/Sections};
                return true;
            }
        }
        struct Surface
        {
            public double Depth,Cover,Local;
            public V Normal;
            public int Id;
        }
        const int Sections=2*(Tendril.Count-1);
        readonly Section[] tubes=new Section[Sections*4];
        readonly double[] minX=new double[4],maxX=new double[4],minY=new double[4],maxY=new double[4];
        double tSin,tCos,centerX,centerY,torsoWidth,torsoHeight,bend;
        void Shape()
        {
            var axis=Rig.Pelvis-Rig.Neck;
            var mid=V.Blend(Rig.Neck,Rig.Pelvis,.5);
            var sim=Rig.Dynamics;
            double a=Math.Atan2(-axis.X,sim.Angle==0?Math.Max(14,axis.Y):axis.Y);
            tSin=Math.Sin(a); tCos=Math.Cos(a);
            double curve=(Rig.Spine.X-mid.X)*sim.Cos+(Rig.Spine.Y-mid.Y)*sim.Sin;
            centerX=mid.X+curve*.42*sim.Cos-3.9*sim.Sin;
            centerY=mid.Y+curve*.42*sim.Sin+3.9*sim.Cos;
            bend=curve*.84;
            torsoHeight=29.5+Math.Max(-4.5,Math.Min(9,(axis.Length-33)*.48))-Rig.Dynamics.Landing*2.6;
            centerY=Math.Min(centerY,144+Rig.Dynamics.Airborne*34-torsoHeight);
            torsoWidth=30.25*Math.Sqrt(29.5/torsoHeight)-Rig.Dynamics.Airborne*2.5;
            for(int i=0;i<4;i++)
            {
                var b=Rig.Limbs[i];
                double lift=Rig.Dynamics.Airborne;
                double r0=b.Arm?10.2:16.5, r1=b.Arm?8.95:13.4, r2=b.Arm?7.15+lift*.75:8.37+lift*1.96;
                double width=1/Math.Sqrt(Math.Min(1.59,Math.Max(.7,b.Stretch)));
                double Radius(double u)=>Lerp(r0,r2,u)+4*u*(1-u)*(r1*width-(r0+r2)*.5);
                var pts=b.Points;
                var last=pts[0];
                minX[i]=minY[i]=double.MaxValue;
                maxX[i]=maxY[i]=double.MinValue;
                for(int j=0;j<Sections;j++)
                {
                    int n=j/2;
                    // Midpoint of a cubic Catmull-Rom segment.
                    var pt=j%2==1?pts[n+1]:((pts[n]+pts[n+1])*9-pts[Math.Max(0,n-1)]-pts[Math.Min(n+2,pts.Length-1)])/16;
                    double u=j/(double)Sections;
                    var piece=new Section(last,pt,Radius(u),Radius((j+1.0)/Sections),i,u);
                    tubes[i*Sections+j]=piece;last=pt;
                    minX[i]=Math.Min(minX[i],piece.MinX);maxX[i]=Math.Max(maxX[i],piece.MaxX);
                    minY[i]=Math.Min(minY[i],piece.MinY);maxY[i]=Math.Max(maxY[i],piece.MaxY);
                }
            }
        }
        void Body(ref Dye color,ref int id,ref double depth,double x,double y,double n,double chin,double yaw)
        {
            if(Rig.Dynamics.Angle==0 && (y<14 || y>219 || x< -46 || x>205)) return;
            double sw=Rig.Dynamics.Airborne;
            double ox=x-centerX,oy=y-centerY;
            double by=(oy*tCos-ox*tSin)/torsoHeight;
            double bx=(ox*tCos+oy*tSin-bend*(.58-by*by))/(torsoWidth+3.8*by);
            double b2=bx*bx+by*by;
            double torsoZ=-100;
            if(b2<1.105)
            {
                double nz=Math.Sqrt(Math.Max(0,1-b2));
                torsoZ=nz*19;
                var body=new Dye(79,62,162,SS((1.075-b2+n*.009)*8.9));
                body.Tint(72,112,208,SS(-bx*1.5)*.92);
                body.Tint(106,238,247,SS((-bx-.45)*2.13));
                body.Tint(247,154,190,SS((bx-.21)*1.31)*.92);
                body.Tint(51,35,103,chin*.54);
                body.Tint(115,54,103,SS((y-115)/20)*.8*(1-sw));
                BodyHeat(ref body,bx,by);
                color.Over(body); if(body.A>.33) id=-1;
            }
            var best=new Surface{Depth=torsoZ, Id=-1};
            var behind=best;
            for(int k=0;k<4;k++)
            {
                if(x<minX[k]||x>maxX[k]||y<minY[k]||y>maxY[k])continue;
                var old=best;
                for(int j=k*Sections;j<(k+1)*Sections;j++)tubes[j].Cast(x,y,ref best);
                if(old.Id!=best.Id)behind=old;
            }
            if(best.Id<0) return;
            depth=best.Depth;
            double nx=best.Normal.X,ny=best.Normal.Y,nz2=best.Normal.Z;
            double key=Sat(.43*nx-.68*ny+.57*nz2);
            double rim=Sq(1-nz2);
            double t=best.Local;
            var pigment=new Dye(91,96,185,best.Cover);
            if(behind.Id>=0) pigment.A=1;
            if(best.Id<2)
            {
                double warm=SS((t-.19)*1.19);
                pigment.Tint(183,149,220,key*.93);
                pigment.Tint(101,202,245,SS(-nx-.14)*(1-t*.87));
                pigment.Tint(229,172,222,SS((nx-.24)*1.4)*.39);
                pigment.Tint(148,95,183,warm*.45);
                pigment.Tint(255,128,127,Math.Min(.94,warm*(.41+.79*SS((ny+.17)*1.31)+.16*nx)));
                pigment.Tint(72,45,122,SS(-key+.42)*.6);
                pigment.Tint(255,228,210,SS((nx-.4)*2)*.35);
                pigment.Tint(36,32,99,Math.Min(.65,chin*(1.05-.61*t)));
                pigment.Tint(93,51,113,SS((y-118.5)/7)*.42*E(Sq((y-122)/9)));
            }
            else
            {
                double warm=SS((t-.11)/.41);warm*=1-sw*.23*SS((.83-t)*2);
                pigment.Tint(48,131,208,.84);
                pigment.Tint(80,218,237,SS(-nx*1.53)*.88);
                pigment.Tint(75,52,138,SS(nx*2)*.61);
                if(t<.5 && best.Id==3) pigment.Tint(228,156,199,.72);
                double w=SS(.52+.45*ny+.27*(t-.64));
                Dye leg=new Dye(248,113,123);
                leg.Tint(255,136,62,Math.Min(1,w*1.45));
                leg.Tint(255,205,94,SS((ny+.39)*1.72)*E(Sq((t-.68)*3.6))*.8);
                leg.Tint(255,196,170,key*.56);
                leg.Tint(224,69,79,SS((ny-.43)*2)*.68);
                leg.Tint(178,132,205,SS(-nx-.01)*(best.Id==2?.78:.3));
                leg.Tint(255,233,187,SS((nx-.41)*1.95)*.87);
                leg.Tint(191,54,77,SS((y-140)/6)*.45*(1-sw)*E(Sq((y-146)/6)));
                leg.Tint(255,189,95,.44*SS((t-.71)*4));
                leg.Tint(130,51,113,E(Sq((x-81-yaw*2)/10.1)+Sq((y-123.5)/7.4))*.73);
                if(best.Id==2) leg.Tint(180,69,106,E(Sq((x-83)/8.5)+Sq((y-138)/8))*.37);
                pigment.Tint(leg.R,leg.G,leg.B,warm);
                pigment.Tint(54,30,101,chin*.48);
            }
            if(behind.Id>=0 && behind.Id!=best.Id)
                pigment.Tint(123,66,139,E(Sq((best.Depth-behind.Depth)/4.9))*.26);
            LimbHeat(ref pigment,best.Id,t,nx,ny);
            pigment.Tint(255,235,233,rim*(.26+.18*key));
            color.Over(pigment); if(pigment.A>.27) id=best.Id;
        }
    }
}
