using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static WeiWen.Ink;

namespace WeiWen
{
    // A private preview window only. No single-instance mutex, settings,
    // tray icon, reading session, voice capture or network services.
    internal sealed class Player : FrameworkElement
    {
        const int HeightDip=804;
        const int fps=48;
        readonly Trial sim=new Trial(225);
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Rect[] buttons={new Rect(38,738,132,46),new Rect(182,738,150,46),
            new Rect(344,738,142,46),new Rect(498,738,150,46)};
        double last,play;
        bool paused,slow;
        int side=-1,hover=-1;
        Point downAt;
        Window host;
        public Player()
        {
            Width=Trial.W;Height=HeightDip;Focusable=true;
            Loaded+=(s,e)=>{last=clock.Elapsed.TotalSeconds;CompositionTarget.Rendering+=Tick;};
            Unloaded+=(s,e)=>CompositionTarget.Rendering-=Tick;
            MouseLeftButtonDown+=Press;
            MouseLeftButtonUp+=(s,e)=>End();
            LostMouseCapture+=(s,e)=>End();
            MouseMove+=Move;
            MouseLeave+=(s,e)=>{hover=-1;InvalidateVisual();};
        }

        [STAThread] public static void Main()
        {
            var app=new Application();
            var board=new Player();
            var work=SystemParameters.WorkArea;
            double z=Math.Min(1,Math.Min((work.Width-90)/Trial.W,(work.Height-122)/HeightDip));
            var w=new Window{Title="微温  ·  悬空下垂对比     /     独立预览",Background=B("16172A"),
                Width=Trial.W*z+16,Height=HeightDip*z+39,MinWidth=624,MinHeight=420,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,
                Content=new Viewbox{Stretch=Stretch.Uniform,Child=board}};
            board.host=w;
            w.PreviewKeyDown+=(s,e)=>{
                if(e.IsRepeat)return;
                switch(e.Key)
                {
                    case Key.Space:board.Command(0);break;
                    case Key.R:board.Command(1);break;
                    case Key.S:board.Command(2);break;
                    case Key.M:board.Command(3);break;
                    case Key.Escape:w.Close();break;
                    default:return;
                }
                e.Handled=true;
            };
            app.Run(w);
        }

        void Tick(object sender,EventArgs e)
        {
            double now=clock.Elapsed.TotalSeconds;
            if(paused||host.WindowState==WindowState.Minimized){last=now;return;}
            double dt=Math.Min(.08,now-last);
            if(dt<(sim.Manual&&!sim.Active?.04:.013))return;
            last=now;
            if(slow)dt*=.5;
            if(sim.Manual)
            {
                sim.Time+=dt;
                sim.Step(Math.Min(dt,.055),true);
            }
            else
            {
                play+=dt;
                if(play>=Trial.Seconds){sim.Reset();play-=Trial.Seconds;}
                AdvanceTo(play);
            }
            InvalidateVisual();
        }
        void AdvanceTo(double t)
        {
            int goal=(int)Math.Floor(t*fps+1e-7);
            int frame=(int)Math.Round(sim.Time*fps);
            for(int i=frame+1;i<=goal;i++)sim.Demo(i/(double)fps,1.0/fps,i==goal);
        }
        void End()
        {
            if(side<0)return;
            side=-1;sim.LetGo();
            if(IsMouseCaptured)ReleaseMouseCapture();
            Cursor=Cursors.Arrow;
        }
        void Command(int n)
        {
            End();
            if(n==1||n==3||n==0&&sim.Manual)
            {
                sim.Reset();play=0;paused=false;
                sim.Manual=n==3;
            }
            else if(n==0)paused=!paused;
            else if(n==2)slow=!slow;
            else if(n>=4)
            {
                sim.Reset();
                play=new[]{.27,1.25,3.36,5.15,9.36,10.21}[n-4];
                AdvanceTo(play);paused=true;
            }
            last=clock.Elapsed.TotalSeconds;InvalidateVisual();
        }
        int Control(Point p)
        {
            for(int i=0;i<buttons.Length;i++)if(buttons[i].Contains(p))return i;
            if(!sim.Manual&&p.Y>609&&p.Y<702&&p.X>=104&&p.X<1176)
                return 4+(int)((p.X-104)*6/1072);
            return -1;
        }
        int Hit(Point p,int panel)
        {
            if(p.Y<65||p.Y>601)return -2;
            return sim.Pets[panel].Hit(sim.Model(panel,p));
        }
        void Press(object sender,MouseButtonEventArgs e)
        {
            var p=e.GetPosition(this);
            var action=Control(p);
            if(action>=0){Command(action);e.Handled=true;return;}
            int panel=p.X<640?0:1;
            int limb=Hit(p,panel);
            if(limb< -1||!CaptureMouse())return;
            side=panel;downAt=p;
            sim.LetGo();sim.Manual=true;paused=false;
            sim.Begin(sim.Model(panel,p),limb,panel);
            Cursor=Cursors.SizeAll;last=clock.Elapsed.TotalSeconds;
            e.Handled=true;
        }
        void Move(object sender,MouseEventArgs e)
        {
            var p=e.GetPosition(this);
            if(side>=0){sim.Drag((p-downAt)/Trial.Zoom);return;}
            int h=Control(p);
            Cursor=h>=0?Cursors.Hand:Hit(p,p.X<640?0:1)>=-1?Cursors.SizeAll:Cursors.Arrow;
            if(h!=hover){hover=h;InvalidateVisual();}
        }
        protected override void OnRender(DrawingContext d)
        {
            Compare.Draw(sim,d);
            d.DrawRectangle(B("151628"),null,new Rect(0,720,1280,84));
            Line(d,Stroke(C("8B88B2"),1,.21),0,720.5,1280,720.5);
            string[] labels={sim.Manual?"自动演示":paused?"继续播放":"暂停", "重新播放", "慢放  0.5×","手动拖动"};
            for(int n=0;n<buttons.Length;n++)
            {
                var b=buttons[n];bool on=n==2&&slow||n==3&&sim.Manual;
                d.DrawRoundedRectangle(B(on?"FFCAAA":hover==n?"414059":"2E2E46"),null,b,12,12);
                Center(d,labels[n],b.X+b.Width*.5,b.Y+22.5,19,on?C("27263B"):C("F5F1FF"),on);
            }
            Center(d,sim.Manual?"空格键回到演示    ·    Esc 关闭预览":"可以直接拖动微温，也可以点击上方动作停帧",962,761,18,C("C0BED4"));
        }
    }
}
