using System;
using System.Runtime.CompilerServices;

namespace WeiWen
{
    internal sealed partial class Thermal
    {
        // Diffuse light in premultiplied space. Two small kernels soften mesh joins,
        // wider kernels carry coloured mist outside the silhouette without a grey outline.
        int[] temp,soft,fog;
        int x1,y1,x2,y2;
        void Crop()
        {
            const double extent=1.53;
            double minX=Math.Min(Rig.Head.X-Rig.Rx*extent-11,Rig.Spine.X-34);
            double maxX=Math.Max(Rig.Head.X+Rig.Rx*extent+11,Rig.Spine.X+34);
            double minY=Math.Min(Rig.Head.Y-Rig.Ry*extent-13,Rig.Neck.Y-9),maxY=Math.Max(Rig.Head.Y+Rig.Ry*extent+6,155);
            foreach(var b in tubes)
            {
                minX=Math.Min(minX,b.MinX);maxX=Math.Max(maxX,b.MaxX);
                minY=Math.Min(minY,b.MinY);maxY=Math.Max(maxY,b.MaxY);
            }
            x1=Math.Max(0,(int)((minX-Left-23)*edge/Size));
            y1=Math.Max(0,(int)((minY-Top-20)*edge/Size));
            x2=Math.Min(edge-1,(int)((maxX-Left+23)*edge/Size));
            y2=Math.Min(edge-1,(int)((maxY-Top+20)*edge/Size));
        }
        static void FilterRow(int[] input,int[] output,int start,int last,int step,int r)
        {
            int a=0,b=0,g=0,red=0;
            int multiple=65536/(2*r+1);
            int limit=r*step;
            for(int i=start;i<start+limit;i+=step)
            {
                int px=input[i];a+=(int)((uint)px>>24);b+=px&255;g+=px>>8&255;red+=px>>16&255;
            }
            for(int i=start;i<=last;i+=step)
            {
                int l=i-limit-step, h=i+limit;
                int lo=l<start?0:input[l], hi=h>last?0:input[h];
                a+=(int)((uint)hi>>24)-(int)((uint)lo>>24);
                b+=(hi&255)-(lo&255);g+=(hi>>8&255)-(lo>>8&255);red+=(hi>>16&255)-(lo>>16&255);
                output[i]=((a*multiple+32768)>>16)<<24|((red*multiple+32768)>>16)<<16|((g*multiple+32768)>>16)<<8|((b*multiple+32768)>>16);
            }
        }
        void Diffuse(int[] input,int[] output,int r)
        {
            for(int y=y1;y<=y2;y++) FilterRow(input,temp,y*edge+x1,y*edge+x2,1,r);
            for(int x=x1;x<=x2;x++) FilterRow(temp,output,y1*edge+x,y2*edge+x,edge,r);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static int SoftChannel(int a,int b,int c,int alpha,double grain,double blend)
        {
            double l=(a&255)*.32+(b&255)*.44+(c&255)*blend+grain;
            return l<0?0:l>alpha?alpha:(int)l;
        }
        void Powder(Pose p)
        {
            if(soft==null){soft=new int[pixels.Length];temp=new int[pixels.Length];fog=new int[pixels.Length];}
            double z=edge/Size;
            int fine=Math.Max(1,(int)Math.Round(1.2*z));
            Diffuse(pixels,soft,fine);
            Diffuse(soft,soft,fine);
            Diffuse(soft,fog,Math.Max(2,(int)Math.Round(4.7*z)));
            Diffuse(fog,fog,Math.Max(3,(int)Math.Round(6.6*z)));
            double headCenter=(Rig.Head.Y-Top)*z;
            double wisp=Math.Sin(p.Time*1.7);
            for(int y=y1;y<=y2;y++)
            {
                double scatter=Math.Sin(y*.29/z+.7*p.Time);
                for(int x=x1,i=y*edge+x;x<=x2;x++,i++)
                {
                    int px=pixels[i],near=soft[i],far=fog[i];
                    if((px|near|far)==0)continue;
                    double a=(uint)px>>24, b=(uint)near>>24,c=(uint)far>>24;
                    double seed=grains[i];
                    double outer=1-a/255;
                    double blend=.24+(.15+.018*scatter+.018*wisp+.115*seed)*outer;
                    int opacity=(int)Math.Min(255,a*.32+b*.44+c*blend);
                    if(opacity<2){pixels[i]=0;continue;}
                    // Ink on the face needs extra local contrast at small desktop sizes.
                    if(Math.Abs(y-headCenter)<Rig.Ry*.94*z && a>223 && (px>>16&255)<105 && (px>>8&255)<84)
                    {
                        if(ids[i]==-1)continue;
                    }
                    double n=seed*.039*opacity;
                    pixels[i]=opacity<<24|SoftChannel(px>>16,near>>16,far>>16,opacity,n,blend)<<16|
                        SoftChannel(px>>8,near>>8,far>>8,opacity,n,blend)<<8|SoftChannel(px,near,far,opacity,n,blend);
                }
            }
        }
    }
}
