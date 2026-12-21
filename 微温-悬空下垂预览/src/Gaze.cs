using System;
using System.Windows;
using static WeiWen.Ink;

namespace WeiWen
{
    // Only the current local pointer is used. Gaze never feeds back into rest
    // lengths, grab targets, the periodic breathing motion or the heat field.
    internal sealed class Gaze
    {
        Point stillAt;
        Vector eyes,eyeVelocity,turn,turnVelocity,delayed;
        double idle,thought;
        bool tracking;
        public bool InMotion{get;private set;}

        static void Follow(ref Vector x,ref Vector speed,Vector target,double frequency,double h)
        {
            speed+=((target-x)*(frequency*frequency)-speed*(frequency*1.7))*h;
            x+=speed*h;
        }
        public void Update(ref Pose p,Point? local,Point head,double scale,double dt)
        {
            if(!local.HasValue)
            {
                tracking=InMotion=false;
                eyes=eyeVelocity=turn=turnVelocity=delayed=default(Vector);
                idle=thought=0;stillAt=default(Point);
                p.Eyes=p.Turn=default(Vector);p.Tracking=0;
                return;
            }
            Point at=local.Value;
            if(!tracking||(at-stillAt).Length>2.5*scale){stillAt=at;idle=0;}
            else idle+=dt;
            tracking=true;
            var delta=(at-head)/scale;
            // Smooth saturation near the face and on distant or secondary displays.
            var aim=delta/Math.Sqrt(54*54+delta.LengthSquared);
            var far=aim*Smooth((delta.Length-75)/245);
            if(idle>5.5)
            {
                double age=(idle-5.5)%7.8;
                double side=Math.Sin(idle-age)>0?1:-1;
                double glance=Smooth(age/.17)*(1-Smooth((age-.37)/.30));
                aim+=(new Vector(.44*side,-.35)-aim)*(.66*glance);
            }
            thought=p.Thinking>.12?thought+dt:0;
            double phase=thought%3.8;
            double up=Smooth(p.Thinking*1.8)*Smooth(phase/.21)*(1-Smooth((phase-.65)/.47));
            aim+=(new Vector(.18*aim.X,-.96)-aim)*up;
            far+=(new Vector(.26*far.X,-.46)-far)*up;
            int n=Math.Max(1,(int)Math.Ceiling(dt*120));
            double h=dt/n;
            for(int i=0;i<n;i++)
            {
                Follow(ref eyes,ref eyeVelocity,aim,25,h);
                delayed+=(far-delayed)*(1-Math.Exp(-h*10));
                Follow(ref turn,ref turnVelocity,delayed,10,h);
            }
            p.Tracking=Smooth((p.Awake-.28)/.71);
            p.Eyes=eyes*p.Tracking;
            p.Turn=turn*p.Tracking;
            InMotion=(aim-eyes).Length>.035||(far-turn).Length>.05
               ||eyeVelocity.Length>.38||turnVelocity.Length>.29;
        }
    }
}
