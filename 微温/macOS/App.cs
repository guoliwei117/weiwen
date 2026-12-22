using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.Themes.Fluent;
using Avalonia.Media.Imaging;
namespace WeiWen;

public sealed class MacApp:Application {
    [STAThread] public static void Main(string[] args)=>AppBuilder.Configure<MacApp>().UsePlatformDetect()
        .StartWithClassicDesktopLifetime(args);
    public override void Initialize()=>Styles.Add(new FluentTheme());
    public override void OnFrameworkInitializationCompleted(){
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime life){
            var test=life.Args?.Contains("--self-test")==true;
            var win=new Companion(test);
            life.MainWindow=win;
            if(test)win.Opened+=(_,_)=>Dispatcher.UIThread.Post(()=>win.Test());
        }
        base.OnFrameworkInitializationCompleted();
    }
}

internal sealed partial class Companion:Window {
    readonly Session state=new();
    readonly Preferences config=new();
    readonly Stopwatch watch=Stopwatch.StartNew();
    readonly ShakeMeter shake=new();
    readonly DispatcherTimer timer=new();
    readonly CanvasView view;
    readonly bool test;
    StageArt art;
    double Now=>watch.Elapsed.TotalSeconds;
    ActionId press;
    Point down,start;
    Rub rub;
    double travel;
    Window settings;

    sealed class CanvasView:Control {
        public StageArt Art;
        public override void Render(DrawingContext d){Art?.Paint(new Painter(d));}
    }
    public Companion(bool testing){
        test=testing;Title="微温";Width=760;Height=610;
        CanResize=false;SystemDecorations=SystemDecorations.None;
        Background=Brushes.Transparent;TransparencyLevelHint=new[]{WindowTransparencyLevel.Transparent};
        Topmost=true;ShowActivated=false;ShowInTaskbar=false;
        Content=view=new CanvasView();
        PointerMoved+=(_,e)=>mouse=e.GetPosition(view);
        Opened+=(_,_)=>{
            var screen=Screens.Primary;
            var area=screen.WorkingArea;
            Width=Math.Min(760,area.Width/screen.Scaling);
            Height=Math.Min(610,area.Height/screen.Scaling);
            Position=new PixelPoint(area.Right-(int)(Width*screen.Scaling),area.Bottom-(int)(Height*screen.Scaling));
            art=view.Art=new StageArt(state,config,new Point(Width-136,Height-96),new Rect(0,0,Width,Height));
            art.Update(Now,true);
            if(!test){if(OperatingSystem.IsMacOS())Load();timer.Interval=TimeSpan.FromMilliseconds(30);timer.Tick+=(_,_)=>Frame();timer.Start();}
        };
        Closed+=(_,_)=>{timer.Stop();StopAudio();if(!test)Store();};
        PointerPressed+=Press;PointerMoved+=Move;PointerReleased+=Release;
        PointerCaptureLost+=(_,_)=>{if(press!=ActionId.None)Cancel();};
    }
    void Cancel(){
        if(press==ActionId.Talk){StopAudio();state.Release(false,Now);}
        press=ActionId.None;art.Cluster.Release(default);art.Dragging=false;art.Pet.Rig.Release();
    }
    void Press(object sender,PointerPressedEventArgs e){
        if(art==null||settings!=null||press!=ActionId.None)return;
        down=e.GetPosition(view);var id=art.At(down);
        if(id==ActionId.None)return;
        if(e.GetCurrentPoint(view).Properties.IsRightButtonPressed){Settings();return;}
        if(e.ClickCount==2&&id==ActionId.Move&&!art.Menu){art.Pat(Now);return;}
        start=art.Anchor;press=id;travel=0;rub=Rub.Move;e.Pointer.Capture(view);
        if(art.Menu&&art.Cluster.Grab(id,down))return;
        if(id==ActionId.Move||BubbleArt.IsLimb(id))shake.Begin(down,Now);
        if(id==ActionId.Talk){
            state.Select(art.Air.Pick(state,down));state.Listen(Now);
            art.Air.MicOn=StartAudio();art.Air.Heard=false;
        }
    }
    void Move(object sender,PointerEventArgs e){
        if(art==null)return;
        var p=e.GetPosition(view);Vector delta=p-down;travel=Math.Max(travel,delta.Length);
        if(art.Cluster.Holding){art.Cluster.Pull(delta);return;}
        if(press!=ActionId.Move&&!BubbleArt.IsLimb(press))return;
        if(travel<4)return;
        var dynamics=art.Pet.Rig.Dynamics;
        if(!art.Dragging){
            art.Dragging=true;
            art.Pet.Rig.Grab(press==ActionId.Move?-1:(int)press-(int)ActionId.ArmL,art.Model(down));
            grip=art.Model(down);
        }
        var gesture=shake.Move(p,Now);if(gesture>rub)rub=gesture;
        art.Effort=shake.Effort;
        var drift=dynamics.Move(grip+delta/art.Scale,(Height-p.Y)/art.Scale);
        var next=start+drift*art.Scale;
                art.Anchor=new Point(Math.Clamp(next.X,110,Width-110),Math.Clamp(next.Y,210,Height-72));
        if(!test){
            var overflow=next-art.Anchor;
            var step=new PixelPoint((int)Math.Round(overflow.X*RenderScaling),(int)Math.Round(overflow.Y*RenderScaling));
            var wa=Screens.ScreenFromWindow(this)?.WorkingArea??Screens.Primary.WorkingArea;
            var current=Position;
            var dest=new PixelPoint(Math.Clamp(current.X+step.X,wa.X,Math.Max(wa.X,wa.Right-(int)(Width*RenderScaling))),
                Math.Clamp(current.Y+step.Y,wa.Y,Math.Max(wa.Y,wa.Bottom-(int)(Height*RenderScaling))));
            if(dest!=current){
                var move=new Vector((dest.X-current.X)/RenderScaling,(dest.Y-current.Y)/RenderScaling);
                Position=dest;start-=move;down-=move;
            }
        }
    }
    Point grip;
    void Release(object sender,PointerReleasedEventArgs e){
        if(press==ActionId.None)return;
        var p=e.GetPosition(view);var id=press;
        bool click=art.Cluster.Holding?art.Cluster.Release(p-down):art.At(p)==id&&travel<5;
        press=ActionId.None;art.Dragging=false;art.Pet.Rig.Release();e.Pointer.Capture(null);
        if(id==ActionId.Talk){
            bool heard=art.Air.Heard;StopAudio();state.Release(heard,Now);art.Air.ShowManual=!heard;
            if(heard)Store();return;
        }
        if(id==ActionId.Move||BubbleArt.IsLimb(id)){
            if(state.Dozing&&rub==Rub.Wake)Start(sleeping?.Mode??Mode.Local,sleeping);
            else if(state.Dozing&&rub==Rub.Stir)state.Stir(Now);
            else if(travel<4){if(state.Live||art.Menu)Menu();else art.Flash("用力摇醒 · 右键设置");}
        }else if(click)Act(id);
    }
    void Menu(){
        if(art.Menu){art.Cluster.Reverse(Now);return;}
        Store();art.Menu=true;art.Cluster.Items=entries.ToList();art.Cluster.Current=entry;
        if(entry!=null&&!art.Cluster.Items.Contains(entry))art.Cluster.Items.Insert(0,entry);
    }
    void Act(ActionId id){
        var ui=art.Cluster;
        switch(id){
            case ActionId.Open:Menu();break;
            case ActionId.Stop:Sleep();break;case ActionId.EndStudy:Sleep();sleeping=null;state.EndStudy(Now);break;
            case ActionId.Settings:Settings();break;
            case ActionId.Fresh:Start(Mode.Local);break;
            case ActionId.Continue:
                if(ui.Selected==entry)Menu();else Start(ui.Selected.Mode,ui.Selected);
                break;
            case ActionId.ConfirmErase:
                if(ui.Selected!=entry){if(sleeping==ui.Selected)sleeping=null;entries.Remove(ui.Selected);ui.Items.Remove(ui.Selected);Store();}
                ui.Navigate(ActionId.History,Now);break;
            case ActionId.Silent:case ActionId.Skip:state.Finish(Now,id==ActionId.Silent);Store();break;
            default:ui.Navigate(id,Now);break;
        }
    }
    void Settings(){
        if(settings!=null)return;
        art.Menu=false;state.SetPause(true,Now);
        var box=new StackPanel{Spacing=12,Margin=new Thickness(24)};
        var win=settings=new Window{FontFamily=Ink.Font,Title="微温 · 设置",Width=390,SizeToContent=SizeToContent.Height,CanResize=false,Content=box,Topmost=true,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        box.Children.Add(new TextBlock{Text="微温   /   Mac 本机版",FontSize=22});
        void Option(string text,Action action,bool enabled=true){
            var b=new Button{Content=text,IsEnabled=enabled,HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch};
            b.Click+=(_,_)=>{win.Close();action();};box.Children.Add(b);
        }
        Option("现在提问",Ask,state.Live&&!state.Full);
        Option("试一题   ·   内置演示，不读屏",()=>Start(Mode.Demo));
        Option("开始共读   ·   本机识字",()=>Start(Mode.Local));
        Option("一起学过的",()=>{Menu();art.Cluster.Navigate(ActionId.History,Now);},entries.Count>0||entry!=null);
        Option("休眠",Sleep,state.Live);Option("退出微温",Close);
        box.Children.Add(new TextBlock{Text="共读时识别前台窗口。请先授予屏幕录制权限。按住问题时只检测麦克风音量。学习记录保存在本机。",TextWrapping=TextWrapping.Wrap,FontSize=13});
        var fade=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        double start=Now,from=0;
        bool closing=false,done=false;
        win.Opacity=0;
        win.Closing+=(_,e)=>{
            if(done||!IsVisible)return;
            e.Cancel=true;
            if(closing)return;
            closing=true;box.IsEnabled=false;
            start=Now;from=win.Opacity;fade.Start();
        };
        fade.Tick+=(_,_)=>{
            double u=Ink.Smooth((Now-start)/(closing?.15:.2));
            win.Opacity=closing?from*(1-u):u;
            if(u<1)return;
            fade.Stop();
            if(closing){done=true;win.Close();}
        };
        win.Closed+=(_,_)=>{fade.Stop();settings=null;};
        win.Show();start=Now;fade.Start();
    }
    Point mouse;
    void Frame(){
        if(art==null)return;
        double t=Now;
        if(OperatingSystem.IsMacOS())mouse=Apple.Pointer(this,mouse);
        if(press==ActionId.None){
            var hover=art.At(mouse);art.Over=hover;art.BodyHover=hover==ActionId.Move||BubbleArt.IsLimb(hover);
            if(hover==ActionId.Talk)state.Select(art.Air.Pick(state,mouse));
            if(OperatingSystem.IsMacOS())Apple.Pass(this,hover==ActionId.None);
        }
        if(state.Phase==Phase.Listening){if(t-state.Since>120)Cancel();else Meter();}
        Study(t);
        art.Update(t,false,mouse);view.InvalidateVisual();
    }
}


