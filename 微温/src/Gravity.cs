using System;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class Suspension
    {
        // The spring network deforms in body space. Its frame can swing freely
        // about the material point under the mouse, independently of deformation.
        static readonly V Centre=new V(80,91);
        public double Angle {get;private set;}
        public double Cos {get;private set;}=1;
        public double Sin {get;private set;}
        double omega,support;
        V carry,releaseCarry,contact,hitDelta,restTravel,travel,previousTravel,pivotSpeed;
        bool swinging;
        public V Offset=>slide+carry;
        // Ballistic descent, ending at the compression peak of the landing spring.
        static double Fall(double t)=>Math.Min(1,t*t/(.235*.235));
        public V Rotate(V q)=>new V(Cos*q.X-Sin*q.Y,Sin*q.X+Cos*q.Y,q.Z);
        V Local(V q)=>new V(Cos*q.X+Sin*q.Y,Cos*q.Y-Sin*q.X,q.Z);
        V Display(V q)=>Angle==0?q:Centre+Rotate(q-Centre);

        void ResetGravity()
        {
            Angle=omega=support=Sin=0;Cos=1;
            carry=releaseCarry=pivotSpeed=default(V);swinging=false;
        }
        void PickUp()
        {
            contact=Display(start)+carry;
            hitDelta=down-Display(start);
            pivotSpeed=previousTravel=travel=restTravel=default(V);
        }
        void LetGo()
        {
            releaseCarry=carry;
            // Right the body along the shorter arc, including after a full turn.
            Angle=Math.Atan2(Sin,Cos);
        }
        void PrepareSwing(double dt)
        {
            if(GripLimb>=0 && Lift>0)swinging=true;
            if(!swinging)return;
            var load=GripLimb>=0?Smooth(Lift/.86):0;
            support+=(load-support)*(1-Math.Exp(-dt*18));
            if(!Held)carry=new V(releaseCarry.X*(1-Smooth(elapsed/.34)),releaseCarry.Y*(1-Fall(elapsed)));
        }
        void FollowContact()
        {
            if(!swinging || !Held)return;
            // Keep the exact sub-segment click offset through rotation and regrabs.
            carry=contact+restTravel-Display(x[Pin]);
            carry.Z=0;
        }

        static double InverseMass(int i)=>i==0?.35:i==3?.53:i<4?.78:i<Rim?1+.14*((i-4)%5):1.13;

        void SwingStep(double dt,V velocity)
        {
            if(!swinging)return;
            double load=GripLimb>=0?support:0;
            var dv=(velocity-pivotSpeed)*(1-Math.Exp(-dt*22));
            pivotSpeed+=dv;
            if(load>.0001)
            {
                // Physical pendulum: sum each particle's torque and moment of
                // inertia about the grip. Velocity changes include window travel.
                V first=default(V);
                double moment=0;
                for(int i=0;i<Count;i++)
                {
                    var arm=x[i]-x[Pin];
                    double mass=1/InverseMass(i);
                    first+=arm*mass;
                    moment+=mass*(arm.X*arm.X+arm.Y*arm.Y);
                }
                var gravity=Local(new V(0,4900)-(dv/dt).Limit(5900));
                double torque=first.X*gravity.Y-first.Y*gravity.X;
                omega+=load*dt*torque/Math.Max(1,moment);
            }
            // Desktop support and the landing spring fade out as the weight
            // transfers to the hand or foot. Air drag damps the free pendulum.
            double seat=(1-load)*(1-load);
            omega-=dt*(seat*215*Math.Atan2(Sin,Cos)+(6.5+seat*16)*omega);
            omega=Clamp(omega,-12,12);
            Angle+=omega*dt;
            Sin=Math.Sin(Angle);Cos=Math.Cos(Angle);
        }

        // The loaded chain straightens out from the shoulder or hip. Unsupported
        // chains seek world down, with clearance around the torso and cheeks.
        V SuspendedLimb(Tendril b,double u,bool free,V ordinary)
        {
            if(!swinging)return ordinary;
            double sign=b.Sign;
            if(!free)
            {
                var loaded=b.Arm?new V(sign*37*u,3*u+3*Math.Sin(u*Math.PI),15*u):
                    new V(sign*(8*u+3*Math.Sin(u*Math.PI)),46*u,16*u);
                return V.Blend(ordinary,loaded,support);
            }
            var down=new V(Sin,Cos);
            // In a side hang the upper leg must pass around the pelvis before
            // its tip can fall. Bend the chain outwards in the gravity frame.
            if(!b.Arm)
            {
                double side=Smooth((Math.Abs(Sin)-.36)/.48);
                double outwards=sign*Sin<0?1.37-.71*u:.34-.3*u;
                down=Local(new V(-Sin*side*outwards,1)).Unit;
            }
            double folded=Smooth((-Cos-.4)/.48);
            double clearance=b.Arm?2.12:2.04;
            var around=new V(sign*Math.Sin(clearance),Math.Cos(clearance));
            var direction=V.Blend(down,around,folded).Unit;
            double reach=(b.Arm?38:47)*u;
            var loose=direction*reach+new V(sign*(1-u)*u*13,0,ordinary.Z);
            return V.Blend(ordinary,loose,Smooth(Math.Abs(Sin)*2.5+1-Cos));
        }
    }
}
