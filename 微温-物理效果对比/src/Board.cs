using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static WeiWen.Ink;

namespace WeiWen
{
    internal static class Board
    {
        static readonly Color[] accent={C("FFB99E"),C("9CD9F9")};
        static readonly string[] names={"Jello Physics","PositionBasedDynamics"};
        static readonly string[] notes={"弹簧与气压","距离与体积约束"};
        static readonly string[] phases={"按压头顶","拉住小手","提起小脚","悬提摇晃"};
        static readonly Geometry cursor=Geometry.Parse("M 0,0 L 1,21 L 6,16 L 10,24 L 14,22 L 10,14 L 17,14 Z");
        static readonly Geometry triangle=Geometry.Parse("M 0,0 L 0,14 L 11,7 Z");
        const int half=Stage.W/2;
        static DrawingGroup baseImage;
        static void StaticArt(DrawingContext d)
        {
            for(int n=0;n<2;n++)
            {
                d.PushTransform(new TranslateTransform(n*half,0));
                d.PushClip(new RectangleGeometry(new Rect(0,0,half,Stage.H)));
                d.DrawRectangle(new LinearGradientBrush(C("211F34"),C("141524"),90),null,new Rect(0,0,half,Stage.H));
                d.DrawEllipse(Puff(C("7162B2"),.29),null,new Point(320,295),440,356);
                d.DrawEllipse(Puff(C("C37C92"),.09),null,new Point(320,489),400,188);
                for(int i=-6;i<=6;i++)
                {
                    double y=318+i*32;
                    double dx=i%3==0?11:5;
                    Line(d,Stroke(C("E1DDFF"),1,.17),38,y,38+dx,y);
                    Line(d,Stroke(C("E1DDFF"),1,.17),half-38,y,half-38-dx,y);
                }
                var ink=accent[n];
                d.DrawEllipse(B(ink,.105),Stroke(ink,1,.38),new Point(62,57),20,20);
                Center(d,n==0?"A":"B",62,56,17,ink,true);
                d.DrawText(Label(names[n],25,C("FAF7FE"),true,1,true),new Point(99,26));
                d.DrawText(Label(notes[n],15,ink,false),new Point(100,63));
                Line(d,Stroke(C("C7B7EC"),1,.15),39,Stage.Floor,601,Stage.Floor);
                for(int i=0;i<4;i++){
                    double x=45+140*i;
                    Line(d,Stroke(C("E8DEFF"),3,.14),x,617,x+130,617);
                }
                d.Pop();d.Pop();
            }
            Line(d,Stroke(C("DDD3FF"),1,.17),half,22,half,Stage.H-22);
        }
        public static void Draw(DrawingContext d,Stage s,bool manual=false)
        {
            if(baseImage==null){baseImage=new DrawingGroup();using(var dc=baseImage.Open())StaticArt(dc);baseImage.Freeze();}
            d.DrawDrawing(baseImage);
            for(int i=0;i<2;i++){
                var ink=accent[i];
                d.PushTransform(new TranslateTransform(half*i,0));
                d.PushClip(new RectangleGeometry(new Rect(1,0,half-2,Stage.H)));
                var origin=Stage.ToScreen(s.Offset);
                if(s.Lift>0){
                    d.DrawEllipse(Puff(C("0D0B24"),.57*s.Lift),null,
                        new Point(320+Stage.Scale*s.Offset.X,Stage.Floor),118+20*s.Lift,14);
                }
                d.PushTransform(new TranslateTransform(origin.X,origin.Y));
                d.PushTransform(new ScaleTransform(Stage.Scale,Stage.Scale));
                s.pets[i].Composite(d,s.Pose);
                d.Pop();d.Pop();
                if(s.CursorOpacity>.01){
                    V pointer=Stage.ToScreen(s.Cursor);
                    d.PushTransform(new TranslateTransform(pointer.X,pointer.Y));
                    d.PushOpacity(s.CursorOpacity);
                    if(s.Down){
                        d.DrawEllipse(B(ink,.27),Stroke(C("FFFFFF"),1.5,.93),new Point(),15,15);
                        d.DrawEllipse(B("FFFFFF",.9),null,new Point(),3,3);
                    }
                    d.DrawGeometry(B("272138"),Stroke(C("FFFFFF"),1.8),cursor);
                    d.Pop();d.Pop();
                }
                if(!manual){
                    for(int j=0;j<4;j++){
                        double x=45+140*j;
                        double u=j<s.Part?1:j==s.Part?s.Progress:0;
                        if(u>0)Line(d,Stroke(ink,3,j<s.Part?.54:1),x,617,x+u*130,617);
                        if(s.Part==j)Spot(d,ink,x+u*130,617,4);
                        Center(d,phases[j],x+65,652,17,s.Part==j?ink:C("9F9CB6"),s.Part==j);
                    }
                }
                else {
                    Line(d,Stroke(ink,1,.45),211,617,429,617);
                    Center(d,s.Down?"拖动中":s.Dropping?"松手回弹":"试着按住头顶或手脚",320,652,17,ink,true);
                }
                d.Pop();d.Pop();
            }
        }
        public static RenderTargetBitmap Paint(int width,int height,Action<DrawingContext> draw)
        {
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())draw(dc);
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            image.Render(visual);image.Freeze();return image;
        }
        public static void Save(string file,BitmapSource pic)
        {
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(pic));
            using(var stream=File.Create(file))enc.Save(stream);
        }
        public static void Samples()
        {
            var stage=new Stage(360);
            int k=0;
            int[] frames={0,64,103,123,249,300,316,457,482,518,610,635,655,692,734};
            for(int i=0;i<=frames[frames.Length-1];i++){
                bool show=frames[k]==i;
                stage.Demo(i/48.0,1.0/48,show);
                if(show){
                    Save(@"build\sample-"+i+".png",Paint(Stage.W,Stage.H,d=>Draw(d,stage)));
                    k++;
                }
            }
            Save(@"build\sheet.png",Paint(1280,1960,d=>{
                int id=0;
                foreach(int frame in frames){
                    var pic=new BitmapImage(new Uri(Path.GetFullPath(@"build\sample-"+frame+".png")));
                    var crop=new CroppedBitmap(pic,new Int32Rect(0,95,1280,490));
                    d.DrawImage(crop,new Rect(id%2*640,id/2*245,640,245));id++;
                }
            }));
        }
    }
}

