using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using static WeiWen.Ink;
namespace WeiWen {
internal sealed class Drop {
    readonly V[] g=new V[17],x=new V[17],v=new V[17],a=new V[17];
    readonly double[] inv=new double[17];
    readonly Jello.SpringNetwork net=new Jello.SpringNetwork(1,16);
    readonly Jello.Edge[] edges;
    readonly Thermal dust;
    readonly double area;
    public readonly double W,H;
    int grab;
    V start;
    bool rest;
    public Drop(double w,double h){
        W=w;H=h;
        dust=new Thermal((int)(Math.Max(w,h)*.81+62));
        var list=new List<Jello.Edge>();
        inv[0]=1;
        for(int i=0;i<16;i++){
            double t=i*Math.PI/8;
            x[i+1]=g[i+1]=new V(Math.Cos(t)*w*.52,Math.Sin(t)*h*.52);
            inv[i+1]=1;
            list.Add(new Jello.Edge(i+1,1+(i+1)%16,880,6.1));
            list.Add(new Jello.Edge(i+1,1+(i+2)%16,280,3.4));
            list.Add(new Jello.Edge(0,i+1,108,1.75));
            if(i<8)list.Add(new Jello.Edge(i+1,i+9,66,2.2));
        }
        area=8*Math.Sin(Math.PI/8)*w*h*.52*.52;edges=list.ToArray();
    }
    public void Grip(Vector p){
        grab=0;
        if(Math.Pow(p.X/W,2)+Math.Pow(p.Y/H,2)>.042)
            grab=1+((16+(int)Math.Round(Math.Atan2(p.Y/H,p.X/W)*8/Math.PI))%16);
        start=x[grab];
    }
    public Vector Step(double dt,bool hold,Vector delta){
        var target=start+new V(delta.X,delta.Y);
        if(hold){
            var gap=target-x[grab];
            double len=Math.Sqrt(gap.X*gap.X+gap.Y*gap.Y);
            if(len>30)for(int i=0;i<17;i++)x[i]+=gap*(1-30/len);
        }
        int steps=Math.Max(1,(int)Math.Ceiling(dt*200));
        double h=dt/steps;
        for(int n=0;n<steps;n++){
            for(int i=0;i<17;i++){
                var basePos=g[i];
                if(hold){
                    var shift=target-g[grab];
                    var len=Math.Sqrt(shift.X*shift.X+shift.Y*shift.Y);
                    basePos+=shift*(1-Math.Min(.42,Math.Min(H*.38,34)/Math.Max(1,len)));
                }
                a[i]=(basePos-x[i])*(hold?130:152)-v[i]*(hold?15:12.5);
            }
            if(hold){
                var diff=target-x[grab];
                x[grab]+=diff*Math.Min(1,h*95);
                v[grab]=default(V);
            }
            net.Step(x,v,g,a,edges,inv,hold?grab:-1,h,area);
        }
        V center=default(V);
        for(int i=1;i<=16;i++)center+=x[i]/16;
        rest=!hold;
        for(int i=0;i<17;i++){
            var deltaPos=x[i]-g[i];
            if(double.IsNaN(x[i].X)||double.IsNaN(x[i].Y))throw new InvalidOperationException("Invalid vertex");
            if(Math.Abs(deltaPos.X)+Math.Abs(deltaPos.Y)+.1*(Math.Abs(v[i].X)+Math.Abs(v[i].Y))>.12)rest=false;
        }
        return center.XY-new Point();
    }
    public void Draw(DrawingContext d,Point pos,Vector shift,double scale,int tone,double t){
        dust.PaintDrop(d,x,pos,shift,scale,W,H,tone,t,rest);
    }
}
internal sealed partial class Thermal {
    static readonly string[,] dyes={{"E0E9FF","9DB8F4","E6A3BA","B087CB"},{"FFDFBE","FF9A83","FFA35E","BF759E"},{"F2DCFF","B49BE9","FF9A95","997CC9"},{"DEEEE9","90CECE","FFBF87","909CD5"}};
    bool cached;
    double sampledAt=double.NegativeInfinity;
    public void PaintDrop(DrawingContext d,V[] rim,Point center,Vector shift,double scale,double w,double h,int tone,double time,bool rest){
        bool breathing=w<100&&h>=65;
        if(!cached||!rest||(breathing&&Math.Abs(time-sampledAt)>=.04)){
        sampledAt=time;
        double flow=time*1.12+tone*.95;
        double wave=Math.Sin(flow),curl=Math.Cos(.78*flow+.8);
        var points=new Point[96];
        double z=1.28;

        var mid=new Point(edge*.5,edge*.5);
        for(int i=0;i<16;i++){
            var a=rim[1+(i+15)%16];var b=rim[1+i];var c=rim[1+(i+1)%16];
            for(int j=0;j<6;j++){
                double t=j/6.0;
                var q=(a+b)*(.5*(1-t)*(1-t))+b*(2*t*(1-t))+(b+c)*(.5*t*t);
                var local=(q.XY-new Point())-shift;
                if(breathing){
                    // Move the rim, leaving the caption anchored to the center of mass.
                    double u=local.X/(w*.5),v=local.Y/(h*.5);
                    double dx=.052*Math.Sin(time*1.82+tone)*v+.085*curl*(v*v-.31);
                    double dy=.09*Math.Sin(1.43*time+.6+tone)*(u*u-.37)+.04*wave*u;
                    local+=new Vector(-dx*w*.5,-dy*h*.5);
                }
                points[i*6+j]=mid+local*z;
            }
        }
        x1=y1=0;x2=y2=edge-1;
        Array.Clear(pixels,0,pixels.Length);
        var light=C(dyes[tone,0]);var side=C(dyes[tone,1]);var warm=C(dyes[tone,2]);var bottom=C(dyes[tone,3]);
        for(int y=2;y<edge-2;y++){
            double left=edge,right=0;
            var last=points[95];
            foreach(var p in points){
                if((p.Y>y)!=(last.Y>y)){
                    var xx=last.X+(y-last.Y)*(p.X-last.X)/(p.Y-last.Y);
                    left=Math.Min(left,xx);right=Math.Max(right,xx);
                }
                last=p;
            }
            if(right<=left)continue;
            var fy=(y-mid.Y)/(z*h*.5);
            for(int xx=Math.Max(2,(int)left);xx<Math.Min(edge-2,right);xx++){
                double fx=(xx-left)/(right-left)*2-1;
                double r=fx*fx*Math.Max(0,1-fy*fy)+fy*fy;
                var ink=Mix(light,side,.18+.57*r+.2*fx);
                ink=Mix(ink,warm,.84*E(Sq((fx-.33)*1.52)+Sq((fy-.24)*1.6)));
                ink=Mix(ink,bottom,SS((fy+.18)*.91)*.76);
                ink=Mix(ink,Cream,.33*E(Sq((fx+.48)*2)+Sq((fy+.42)*2)));
                pixels[y*edge+xx]=unchecked((int)0xff000000)|ink.R<<16|ink.G<<8|ink.B;
            }
        }
        Powder(Pose.At(time,0,1));
        bitmap.WritePixels(new Int32Rect(0,0,edge,edge),pixels,edge*4,0);
        cached=rest;
        }
        double sideLength=edge/1.28*scale;
        d.DrawImage(bitmap,new Rect(center.X-sideLength*.5,center.Y-sideLength*.5,sideLength,sideLength));
    }
    static readonly Color Cream=C("FFF2DE");
}
}
