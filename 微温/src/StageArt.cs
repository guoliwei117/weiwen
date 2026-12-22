using System;
using System.Windows;
using System.Windows.Media;
using System.Linq;
using static WeiWen.Ink;

namespace WeiWen
{
    // Stage coordinates are local DIPs. Anchor is the point where the crossed legs touch the desktop.
    internal sealed class StageArt
    {
        public readonly Session State;
        public Preferences Config;
        public readonly BubbleArt Air=new BubbleArt();
        public Thermal Pet;
        public bool Puzzled;
        public double RealizedAt=double.NegativeInfinity;
        public Point Anchor;
        public Rect Work,Viewport;
        public bool AllowHint=true, Dragging, BodyHover;
        public readonly SoftMenu Cluster=new SoftMenu();
        bool menu;
        double cover,coverTime;
        internal double BubbleOpacity=>1-Smooth(cover);
        // Navigation restarts the menu timeline but must never reveal the questions.
        void AdvanceCover(double now)
        {
            double step=Math.Max(0,now-coverTime)/.25;
            coverTime=now;
            double target=!menu?0:Cluster.Closing?Sat(Cluster.ProgressAt(now)/.25):1;
            cover+=Math.Max(-step,Math.Min(step,target-cover));
        }
        public void OpenMenu(double now){AdvanceCover(now);Cluster.Open(now);menu=true;}
        public bool Menu {get=>menu;set{if(value&&!menu)OpenMenu(Time);else if(!value&&menu){Cluster.Leave(Time);menu=false;}}}
        public bool Transitioning=>Menu || cover>0 || Cluster.Leaving(Time);
        public double Time, Effort, AwakenedAt=-10, Born, LastTime, ShowUntil;
        public string Toast="", ScreenStatus="";
        public ActionId Over;
        public Pose LastPose;
        public Rect Panel=Rect.Empty;
        double awake, heat=.09, yaw=.72,focus;
        double bubble=1,patAt=-10;
        bool popped;
        Point burst;
        Point BubbleCenter=>Pet.Nose+new Vector(1.53,.92)*Thermal.BubbleRadius(LastPose);
        public void Pat(double now)
        {
            patAt=now;
            popped=State.Dozing && LastPose.SleepBubble>.1;
            if(popped){burst=BubbleCenter;bubble=0;}
            Toast="";AllowHint=false;
        }
        void PaintPop(DrawingContext d)
        {
            double u=(Time-patAt)/.34;
            if(!popped || u<0 || u>=1)return;
            double spread=1-(1-u)*(1-u);
            for(int i=0;i<8;i++)
            {
                double a=.22+i*Math.PI/4;
                var direction=new Vector(Math.Cos(a),Math.Sin(a));
                var pos=burst+direction*(4+spread*(i%2==0?22:15))+new Vector(0,9*u*u);
                double radius=(i%2==0?2.1:1.4)*(1-u*u);
                d.DrawEllipse(B(i%2==0?"A7DCFF":"E9B9F4",1-u),Stroke(Colors.White,.85,1-u),pos,radius,radius);
            }
        }
        public double Scale=>Config.Scale;
        public bool ReadingBubble=>State.Active!=null && (Air.Open || Over==ActionId.Talk ||
            Over==ActionId.Skip || Over==ActionId.Silent || State.Phase==Phase.Listening);
        public Point Origin=>Anchor+(Pet.Rig.Dynamics.Offset.XY-new Point(80,145))*Scale;
        public readonly Gaze Eyes=new Gaze();
        public Point World(Point local)=>Origin+new Vector(local.X*Scale,local.Y*Scale);
        public Point Model(Point screen)=>new Point((screen.X-Origin.X)/Scale,(screen.Y-Origin.Y)/Scale);
        public StageArt(Session state,Preferences config,Point anchor,Rect work)
        {
            State=state;Config=config;Anchor=anchor;Work=Viewport=work;
            Resize(); Air.Dpi=Desktop.Dpi;
        }
        public void Resize(){Pet=new Thermal((int)Math.Min(425,Math.Max(176,Math.Ceiling(160*Scale*Desktop.Dpi))));}
        public ActionId At(Point p)
        {
            if(Menu){var item=Cluster.Hit(p);if(item!=ActionId.None)return item;}
            var a=Menu||BubbleOpacity<.6?ActionId.None:Air.Hit(p);
            if(a!=ActionId.None) return a;
            if(!Menu && BubbleOpacity>=.6 && Air.Pick(State,p)!=null)return ActionId.Talk;
            if(State.Dozing && LastPose.SleepBubble>.15 &&
                (Model(p)-BubbleCenter).Length<=Thermal.BubbleRadius(LastPose)+3)return ActionId.Move;
            int k=Pet.Hit(Model(p));
            return k<0?(k==-1?ActionId.Move:ActionId.None):ActionId.ArmL+k;
        }
        public void Flash(string s,double duration=3)
        {
            Toast=s;ShowUntil=Time+duration;
        }
        public void Direct(double hot,double open,double look)
        {
            awake=open;heat=hot;yaw=look;
        }
        public void Update(double now,bool snap=false,Point? pointer=null)
        {
            double dt=Math.Min(.13,Math.Max(.0001,now-LastTime));
            Time=LastTime=now;
            AdvanceCover(now);
            if(Menu&&Cluster.Returned(now)){menu=false;Cluster.ResetFrame();}
            double age=Math.Max(0,now-State.Since);
            bool asleep=State.Phase==Phase.Sleeping;
            bool stirring=State.Phase==Phase.Stirring;
            double target=asleep?0:stirring?.52-.46*Smooth((age-.74)/.89):1;
            if(State.Dozing && (Pet.Rig.Held>=0 || Dragging))
                target=Math.Max(target,.12+.82*Effort+(Pet.Rig.Held>=0?.41:0));
            double facing=Anchor.X>Work.Left+Work.Width*.5?-.87:.87;
            double gain=snap?1:1-Math.Exp(-dt*9.1);
            double Follow(double from,double to,double rate)=>Lerp(from,to,snap?1:1-Math.Exp(-dt*rate));
            awake=Follow(awake,target,asleep&&!Dragging?4.9:8.5);
            bool reading=State.Phase==Phase.Reading && !State.Paused && !Dragging;
            double doubt=reading && Puzzled?.42+.09*Math.Sin(now*2):0;
            heat=Lerp(heat,Sat(State.Heat+Effort*.11+doubt*.25),gain);
            yaw=Lerp(yaw,facing,gain);
            // Local and demo questions can be published in the same tick as
            // Thinking. Start collecting warmth on the last breaths and hold
            // it through emergence, even after an immediate manual question.
            double gather=0;
            if(State.Phase==Phase.Reading&&!State.Paused)gather=Smooth(1-State.Remaining/2.45);
            if(State.Phase==Phase.Thinking || State.Phase==Phase.Responding && State.Reply==null)gather=1;
            if(State.Phase==Phase.Asking)gather=1-Smooth((age-1.05)/1.7);
            focus=Lerp(focus,Math.Max(gather,doubt),snap?1:1-Math.Exp(-dt*(gather>focus?5.4:3.9)));
            if(!Dragging)Effort*=Math.Exp(-dt*6);
            double wake=now-AwakenedAt;
            double blinkT=(now+1.35*Math.Sin(.42*now))%4.12;
            var p=Pose.At(now,heat,awake);
            p.Look=yaw;
            p.Focus=focus;
            bool listening=State.Phase==Phase.Listening;
            bool asking=State.Phase==Phase.Asking||listening;
            p.Puff=Air.Breath(State,now);
            bool calm=asleep && !Air.InFlight && now-patAt>.86 && !Dragging&&!Pet.Rig.Dynamics.Held&&awake<.17;
            bubble=Follow(bubble,calm?1:0,calm?3.9:17);
            p.SleepBubble=Smooth(bubble);
            p.Stretch=State.Dozing?0:Motion.Stretch(wake);
            // Demo and local questions can skip the Thinking frame entirely.
            double thought=State.Phase==Phase.Thinking || State.Phase==Phase.Responding && State.Reply==null?1:
                State.Phase==Phase.Reading&&!State.Paused?Smooth(1-State.Remaining/1.65):0;
            p.Thinking=Follow(LastPose.Thinking,Math.Max(thought,doubt),7);
            p.Asking=Follow(LastPose.Asking,asking?1:0,6.5);
            p.Listening=Follow(LastPose.Listening,listening?1:0,9);
            p.Voice=Follow(LastPose.Voice,listening&&Air.MicOn?Sat(Air.Level):0,8);
            double lift=asking?1:State.Phase==Phase.Dissolving?0:Sat((heat-.24)*1.08);
            p.Lift=Follow(LastPose.Lift,lift,6);
            p.Blink=State.Dozing?0:Math.Max(0,1-Math.Abs(blinkT-2.04)*10.9);
            p.Waiting=State.Question!=null;
            p.Energy=Effort;
            if(State.Phase==Phase.Dissolving && State.Acknowledged) p.Nodding=Motion.Nod(age);
            if(reading && now>=RealizedAt && now-RealizedAt<1.5)p.Nodding=.72*Motion.Nod(now-RealizedAt);
            if(State.Reply?.Kind=="got")p.Nodding=Motion.Nod(age);
            if(State.Reply?.Kind=="rest")p.Blink=Math.Max(p.Blink,Smooth(age/.45)*Smooth((3.2-age)/.6));
            if(State.Active?.FollowUp==true && now<State.FollowUntil)
                p.Look+=.5*Math.Sin(Math.Min(1,(State.FollowUntil-now)/6)*Math.PI);
            Air.CloudVoice=State.Semantic(Config);
            p.Nodding=Math.Max(p.Nodding,.8*Motion.Nod((now-patAt)*1.8));
            p.Nodding=Math.Max(p.Nodding,.2*p.Puff);
            Eyes.Update(ref p,State.Live?pointer:null,World(Pet.Rig.Head.XY),Scale,dt);
            LastPose=p;
            Pet.Frame(p,dt,Menu);
            Air.Mouth=World(Pet.Nose);
            Air.UpdateBubbles(State,World(Pet.Rig.Bead.XY),Anchor,Work,now,
                !Menu&&(Over==ActionId.Talk||Over==ActionId.Skip||Over==ActionId.Silent));
        }
        Rect Place(int width,int height)
        {
            double away=Anchor.X>Work.Left+Work.Width*.5?-1:1;
            double left=Anchor.X+away*91-width*.5,top=Anchor.Y-Scale*131-30-height;
            if(top<Work.Top+15)
            {
                top=Anchor.Y-Scale*88-height/2.0;
                left=Anchor.X+away*(width/2.0+Scale*52+18)-width/2.0;
            }
            top=Math.Max(Math.Max(Work.Top,Viewport.Top)+15,Math.Min(top,Math.Min(Work.Bottom,Viewport.Bottom)-height-15));
            left=Math.Max(Math.Max(Work.Left,Viewport.Left)+14,Math.Min(left,Math.Min(Work.Right,Viewport.Right)-width-14));
            return new Rect(Math.Round(left),Math.Round(top),width,height);
        }
        public void Paint(DrawingContext d)
        {
            Air.Buttons.Clear();Air.Hover=Over;Air.Time=Time;
            d.PushTransform(new TranslateTransform(Origin.X,Origin.Y));
            d.PushTransform(new ScaleTransform(Scale,Scale));
            Pet.Composite(d,LastPose);
            PaintPop(d);
            d.Pop();d.Pop();
            Point tip=World(Pet.Rig.Bead.XY);
            double age=Math.Max(0,Time-State.Since);
            bool showToast=Toast.Length>0 && Time<ShowUntil;
            Panel=Rect.Empty;
            if(BubbleOpacity>0 && State.Question!=null && Air.View(State.Active)!=null)
            {
                d.PushOpacity(BubbleOpacity);
                Panel=Air.DrawBubbles(d,State,tip,Scale);
                d.Pop();
                if(Menu || BubbleOpacity<.6)Air.Buttons.Clear();
            }
            Cluster.PaintLeaving(d,Time);
            if(Menu)
            {
                Panel=Cluster.Home?Cluster.Around(Anchor,Work,Scale):Place(366,336);
                Cluster.Paint(d,Panel,tip,State,Time,Over);
            }
            Cluster.PaintBanner(d,Time,Menu);
            double x=Math.Max(Work.Left+116,Math.Min(Anchor.X+Scale*Pet.Rig.Dynamics.Offset.X,Work.Right-116));
            double y=Anchor.Y+24;
            if(Pet.Rig.Moving)
            {
                // A suspended foot may extend well below the seated anchor.
                double lowest=Pet.Rig.Limbs.Max((Tendril l)=>l.Points.Max((V pt)=>pt.Y)+13);
                lowest=Math.Max(lowest,Pet.Rig.Head.Y+Pet.Rig.Ry+6);
                double floor=World(new Point(80,lowest)).Y;
                y=Math.Max(y,floor+21);
                if(y>Math.Min(Work.Bottom-16,Anchor.Y+116))
                {
                    double above=World(Pet.Rig.Head.XY).Y-Pet.Rig.Ry*Scale-31;
                    y=Math.Max(Work.Top+16,above);
                }
            }
            string message=null;
            var dot=C("897BCE");
            if(State.Dozing)
            {
                if(Dragging && Effort>=1) message="醒啦，松开我吧";
                else if(Dragging && Pet.Rig.Dynamics.Crown && !Pet.Rig.Dynamics.Lifted) message="松手，我会弹回来";
                else if(Dragging && Pet.Rig.Held>=0) message="松手，我会坐回来";
                else if(Dragging) message="用力快速来回摇";
                else if(showToast) message=Toast;
                else if(State.Phase==Phase.Stirring)message="唔…再用力摇一摇";
                else if(BodyHover||AllowHint&&Time<9)message=BubbleArt.IsLimb(Over)?"拉拉手脚，松开回弹":"用力摇醒共读  ·  右键设置";

            }
            else if(!Dragging)
            {
                string msg=State.Mode==Mode.Demo?"演示中":State.Mode==Mode.Cloud?"云端共读":"本机共读";
                if(State.Sharing && Config.WholeDesktop) msg="全桌面 · "+msg;
                Color color=State.Mode==Mode.Demo?C("AE75BB"):State.Mode==Mode.Cloud?C("D8664A"):C("309381");
                if(showToast)msg=Toast;
                else if(State.Merging)msg="这两件事好像有联系…";
                else if(ScreenStatus.Length>0 && State.Phase==Phase.Reading){msg=ScreenStatus;color=C("BB7B48");}
                else if(State.Phase==Phase.Asking && Time-Born<7 && !Air.Orb.Focused)msg="悬停看问题";
                else if(State.Phase==Phase.Thinking)msg="让我想想…";
                else if(State.Full)msg="五个问题，先聊一个吧";
                else if(State.Bubbles.Count>1)msg+="  ·  "+State.Bubbles.Count+" / 5";
                else if(BodyHover && State.Phase==Phase.Reading) msg="点我展开  ·  右键设置";
                if(State.Mode==Mode.Cloud && msg.IndexOf("云端",StringComparison.Ordinal)<0)
                    msg=(Config.WholeDesktop?"全桌面云端 · ":"云端 · ")+msg;
                message=msg;dot=color;
            }
            Air.Status(d,x,y,message,State.Dozing,dot,BubbleOpacity,!Menu);
        }
    }

    internal sealed class Scene : FrameworkElement
    {
        public StageArt Art;
        protected override void OnRender(DrawingContext dc)
        {
            if(Art!=null)Art.Paint(dc);
        }
        protected override HitTestResult HitTestCore(PointHitTestParameters hitTestParameters)
        {
            var pt=hitTestParameters.HitPoint;
            return Art==null || Art.At(pt)==ActionId.None?null:new PointHitTestResult(this,pt);
        }
    }
}
