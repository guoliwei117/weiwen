using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Diagnostics;
using static WeiWen.Ink;

namespace WeiWen
{
    // No tray, screen reading, microphone, network, saved preferences or product mutex.
    internal sealed class Player:FrameworkElement
    {
        const int HeightDIP=817;
        readonly Stage stage=new Stage(242);
        readonly Stopwatch clock=Stopwatch.StartNew();
        double previous,position;
        int side=-1,hover=-1;
        bool manual,paused,slow;
        static readonly string[] buttons={"重播","暂停","0.5 倍速","自由拖动"};
        static readonly double[] starts={665,781,897,1046},widths={102,102,135,188};
        public Player()
        {
            Width=Stage.W;Height=HeightDIP;Focusable=true;
            Loaded+=(s,e)=>{previous=clock.Elapsed.TotalSeconds;CompositionTarget.Rendering+=Tick;};
            Unloaded+=(s,e)=>CompositionTarget.Rendering-=Tick;
            MouseLeftButtonDown+=Click;
            MouseMove+=Motion;
            MouseLeftButtonUp+=(s,e)=>{if(side>=0){Finish();e.Handled=true;}};
            LostMouseCapture+=(s,e)=>Finish();
            MouseLeave+=(s,e)=>{hover=-1;InvalidateVisual();};
        }
        public static void Open()
        {
            var app=new Application();
            var host=new Player();
            var area=SystemParameters.WorkArea;
            double z=Math.Min(.93,Math.Min((area.Width-60)/Stage.W,(area.Height-90)/HeightDIP));
            var window=new Window{Title="微温   ·   软体效果对比     /     独立预览",Background=B("141524"),
                Content=new Viewbox{Stretch=Stretch.Uniform,Child=host},WindowStartupLocation=WindowStartupLocation.CenterScreen,
                Width=Stage.W*z+16,Height=HeightDIP*z+39,MinWidth=620,MinHeight=430};
            window.PreviewKeyDown+=(s,e)=>{
                switch(e.Key){
                    case Key.Space:host.Command(1);break;
                    case Key.R:host.Command(0);break;
                    case Key.Escape:window.Close();break;
                    default:return;
                }
                e.Handled=true;
            };
            app.Run(window);
        }
        void Tick(object sender,EventArgs args)
        {
            double now=clock.Elapsed.TotalSeconds,dt=Math.Min(.055,now-previous);
            if(dt<(manual&&!stage.Down&&!stage.Dropping?.044:.014))return;
            previous=now;
            if(paused)return;
            if(slow)dt*=.5;
            try{
                if(manual){
                    stage.Time+=dt;
                    if(!stage.Down)stage.CursorOpacity=0;
                    stage.Step(dt,true);
                }else{
                    double end=position+dt;
                    if(end>=Stage.Length){stage.Reset();position=0;end=dt;}
                    // Don't miss a release when the window is resized or frames are dropped.
                    while(end-position>1.0/48+.0001){position+=1.0/48;stage.Demo(position,1.0/48,false);}
                    stage.Demo(end,end-position,true);
                    position=end;
                }
            }catch(ArithmeticException){stage.Reset();position=0;Finish();}
            InvalidateVisual();
        }
        void Finish()
        {
            if(side<0)return;
            side=-1;stage.Release();stage.CursorOpacity=0;
            if(IsMouseCaptured)ReleaseMouseCapture();
            Cursor=Cursors.Arrow;
        }
        void Command(int index)
        {
            Finish();
            if(index==0||index==3){manual=index==3;paused=false;position=0;stage.Reset();}
            if(index==1)paused=!paused;
            if(index==2)slow=!slow;
            if(index>=4){
                manual=paused=false;
                stage.Reset();position=4*(index-4);
                stage.Demo(position,0,true);
            }
            InvalidateVisual();
        }
        int ControlAt(Point p)
        {
            if(p.Y>=738&&p.Y<792)for(int i=0;i<4;i++)if(p.X>=starts[i]&&p.X<=starts[i]+widths[i])return i;
            double x=p.X%640;
            if(!manual&&p.Y>=598&&p.Y<=686&&x>=40&&x<600)return 4+(int)((x-40)/140);
            return -1;
        }
        public static void Exercise()
        {
            var player=new Player();
            player.Measure(new Size(Stage.W,HeightDIP));player.Arrange(new Rect(0,0,Stage.W,HeightDIP));
            player.Command(3);
            for(int panel=0;panel<2;panel++){
                if(player.Hit(new Point(320+panel*640,245),panel)!=36)throw new Exception("Crown not interactive");
                if(player.Hit(new Point(320+panel*640,320),panel)!=0)throw new Exception("Head not interactive");
            }
            player.Command(1);player.Command(2);
            if(!player.paused||!player.slow)throw new Exception("Playback toggle");
            player.Command(0);
            if(player.manual||player.paused)throw new Exception("Replay");
            for(int i=0;i<4;i++){
                int item=player.ControlAt(new Point(110+i*140,648));
                if(item!=i+4)throw new Exception("Chapter selection");
                player.Command(item);
            }
            Board.Save(@"build\player.png",Board.Paint(Stage.W,HeightDIP,d=>player.OnRender(d)));
            Console.WriteLine("Both panels, playback controls and chapter selection OK");
        }
        static V BoardPoint(Point p,int panel)=>new V(80+(p.X-640*panel-320)/Stage.Scale,145+(p.Y-Stage.Floor)/Stage.Scale);
        int Hit(Point pointer,int panel)
        {
            var specimen=stage.pets[panel];
            var p=BoardPoint(pointer,panel)-stage.Offset;
            var r=specimen.Rig;
            var id=specimen.Hit(p.XY);
            if(id==-2)return -1;
            if(id==-1){
                var q=p-r.Head;
                if(q.Y>r.Ry*.97)return 2;
                if(q.X*q.X+q.Y*q.Y<22*22)return 0;
                return 24+(((int)Math.Round(8*Math.Atan2(q.Y,q.X)/Math.PI)+16)%16);
            }
            int best=-1;
            double nearest=double.PositiveInfinity;
            for(int i=0;i<5;i++){
                var d=(p.XY-r.Limbs[id].Points[i].XY).Length;
                if(d<nearest){nearest=d;best=4+5*id+i;}
            }
            return best;
        }
        void Click(object sender,MouseButtonEventArgs e)
        {
            Point p=e.GetPosition(this);
            int cmd=ControlAt(p);
            if(cmd>=0){Command(cmd);return;}
            int panel=p.X<640?0:1;
            int index=Hit(p,panel);
            if(index<0||!CaptureMouse())return;
            stage.Release();
            manual=true;paused=false;side=panel;
            var pointer=BoardPoint(p,panel);
            stage.Press(index,pointer);
            stage.Move(pointer);stage.CursorOpacity=1;
            Cursor=Cursors.None;
            e.Handled=true;
        }
        void Motion(object sender,MouseEventArgs e)
        {
            var p=e.GetPosition(this);
            if(side>=0){stage.Move(BoardPoint(p,side));return;}
            int next=ControlAt(p);
            if(next!=hover){hover=next;InvalidateVisual();}
            Cursor=hover>=0?Cursors.Hand:Hit(p,p.X<640?0:1)>=0?Cursors.SizeAll:Cursors.Arrow;
        }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRectangle(B("19192B"),null,new Rect(0,0,Stage.W,HeightDIP));
            Board.Draw(d,stage,manual);
            Line(d,Stroke(C("D3D0E5"),1,.17),42,715,1236,715);
            d.DrawText(Label("拖动任意一侧的微温，两边会同步受力。",20,C("F9F4FF"),true),new Point(43,737));
            d.DrawText(Label("点击动作名称跳转     ·     空格暂停     ·     R 重播     ·     Esc 退出",15,C("ACAAC7")),new Point(43,772));
            for(int j=0;j<4;j++){
                bool selected=j==2&&slow||j==1&&paused||j==3&&manual;
                var fill=selected?"F7D3BB":hover==j?"49465E":"302F47";
                var text=j==1&&paused?"继续":buttons[j];
                d.DrawRoundedRectangle(B(fill),null,new Rect(starts[j],738,widths[j],54),13,13);
                Center(d,text,starts[j]+widths[j]*.5,765,18,selected?C("29273B"):C("F3EEFA"),true);
            }
        }
    }
}
