// WPF adapter for the Jello-Physics routines in JelloMethods.cs.
using System;
using WeiWen;

namespace Jello
{
    struct Vector2
    {
        public float x,y;
        public Vector2(float a,float b){x=a;y=b;}
        public Vector2(V p):this((float)p.X,(float)p.Y){}
        public static Vector2 zero=>default(Vector2);
        public static Vector2 operator +(Vector2 a,Vector2 b)=>new Vector2(a.x+b.x,a.y+b.y);
        public static Vector2 operator -(Vector2 a,Vector2 b)=>new Vector2(a.x-b.x,a.y-b.y);
        public static Vector2 operator *(Vector2 a,float f)=>new Vector2(a.x*f,a.y*f);
        public static Vector2 operator *(float f,Vector2 a)=>a*f;
        public static Vector2 operator /(Vector2 a,float f)=>a*(1/f);
        public static float Dot(Vector2 a,Vector2 b)=>a.x*b.x+a.y*b.y;
        public static float Distance(Vector2 a,Vector2 b)=> (float)Math.Sqrt(Dot(a-b,a-b));
        public static bool operator ==(Vector2 a,Vector2 b)=>Dot(a-b,a-b)<1e-10f;
        public static bool operator !=(Vector2 a,Vector2 b)=>!(a==b);
        public override bool Equals(object o)=>o is Vector2&&this==(Vector2)o;
        public override int GetHashCode()=>0;
    }
    static class Mathf
    {
        public const float Infinity=float.PositiveInfinity;
        public static float Abs(float a)=>Math.Abs(a);
    }
    class JelloClosedShape
    {
        public enum Winding { CounterClockwise, Clockwise }
        public Winding winding=Winding.CounterClockwise;
    }
    sealed partial class JelloPointMass
    {
        public Vector2 mPosition,velocity,force;
        readonly Vector2 externalForce=Vector2.zero,persistantForce=Vector2.zero;
        public Vector2 Position=>mPosition;
        public float mMass=1,mInverseMass=1;
    }
    abstract class EdgeForces
    {
        // SpringNetwork applies the network's spring forces once, separately from pressure.
        public virtual void accumulateInternalForces(float deltaTime){}
    }
    sealed partial class JelloPressureBody:EdgeForces
    {
        Vector2 Scale=new Vector2(1,1),prevScale;
        readonly JelloClosedShape Shape=new JelloClosedShape();
        readonly Vector2[] mNormalList;
        readonly float[] mEdgeLengthList;
        readonly JelloPointMass[] mEdgePointMasses;
        float mVolume,mInverseVolume,scaleRatio,mGasAmount;
        public JelloPressureBody(JelloPointMass[] nodes,int start,int count)
        {
            mNormalList=new Vector2[count];mEdgeLengthList=new float[count];
            mEdgePointMasses=new JelloPointMass[count];
            Array.Copy(nodes,start,mEdgePointMasses,0,count);
        }
        public void Apply(double area,double h)
        {
            double a=0;
            for(int i=0;i<mEdgePointMasses.Length;i++){
                var x=mEdgePointMasses[i].Position;
                var y=mEdgePointMasses[(i+1)%mEdgePointMasses.Length].Position;
                a+=x.x*y.y-x.y*y.x;
            }
            // Zero net pressure at rest. Skip collapsed boundaries before dividing by volume.
            double current=Math.Abs(a)*.5;
            if(current<area*.09)return;
            mGasAmount=(float)(320000*(1-current/area));
            accumulateInternalForces((float)h);
        }
    }

    readonly struct Edge
    {
        public readonly int a,b;
        public readonly float spring,drag;
        public Edge(int i,int j,double k,double damping)
        {
            a=i;b=j;spring=(float)k;drag=(float)damping;
        }
    }
    sealed class SpringNetwork
    {
        readonly JelloPointMass[] nodes;
        readonly JelloPressureBody head;
        public SpringNetwork(int rim,int samples)
        {
            nodes=new JelloPointMass[rim+samples];
            for(int i=0;i<nodes.Length;i++)nodes[i]=new JelloPointMass();
            head=new JelloPressureBody(nodes,rim,samples);
        }
        public void Step(V[] x,V[] v,V[] g,V[] acceleration,Edge[] edges,double[] inv,int pin,double h,double area)
        {
            for(int i=0;i<nodes.Length;i++){
                var p=nodes[i];
                p.mPosition=new Vector2(x[i]);p.velocity=new Vector2(v[i]);
                p.mInverseMass=(float)inv[i];p.mMass=i==pin?Mathf.Infinity:1/p.mInverseMass;
                p.force=i==pin?Vector2.zero:new Vector2(acceleration[i])*p.mMass;
            }
            foreach(var e in edges)
            {
                var a=nodes[e.a];var b=nodes[e.b];
                float length=Vector2.Distance(new Vector2(g[e.a]),new Vector2(g[e.b]));
                Vector2 f=JelloVectorTools.calculateSpringForce(a.Position,a.velocity,b.Position,b.velocity,length,e.spring,e.drag);
                a.force+=f;b.force-=f;
            }
            head.Apply(area,h);
            for(int i=0;i<nodes.Length;i++){
                var p=nodes[i];
                p.integrate((float)h);
                x[i]=new V(p.Position.x,p.Position.y,g[i].Z);
                v[i]=new V(p.velocity.x,p.velocity.y);
            }
        }
    }
}
