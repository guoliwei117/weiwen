using System;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static class Motion
    {
        // A quicker inhale, a small suspension, then a longer relaxed exhale.
        // All body parts sample one clock with their own delay, even at low frame rates.
        public static double Breath(double t)
        {
            double beat=.75+t/4.36+.023*Math.Sin(.81*t)+.036*Math.Sin(.32*t);
            double u=beat-Math.Floor(beat);
            return 2*(Smooth(u/.38)-Smooth((u-.41)/.54))-1;
        }

        // Settle down before reaching up. The small recoil finishes after the shoulders.
        public static double Stretch(double t)
        {
            if(t<0 || t>=1.08)return 0;
            return -.24*Smooth(t/.11)+1.24*Smooth((t-.11)/.26)
                -1.18*Smooth((t-.43)/.34)+.18*Smooth((t-.77)/.31);
        }

        public static double Nod(double t)
        {
            return Smooth((t-.045)/.25)*(1-Smooth((t-.34)/.43));
        }
    }
}
