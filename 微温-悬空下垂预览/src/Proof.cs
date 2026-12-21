using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Media.Editing;

namespace WeiWen
{
    internal static class Proof
    {
        const string file="微温 · 悬空下垂对比.mp4";
        const int fps=48;
        [DllImport("Video.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int StartVideo(string path,int w,int h,int fps);
        [DllImport("Video.dll",ExactSpelling=true)] static extern int WriteFrame(byte[] pixels,int n);
        [DllImport("Video.dll",ExactSpelling=true)] static extern int FinishVideo();

        static void Save(BitmapSource frame,string name)
        {
            var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(frame));
            using(var stream=File.Create(name))e.Save(stream);
        }
        static void Report(Trial s)
        {
            Console.WriteLine($"At {s.Time:F2}s");
            for(int p=0;p<2;p++)
            {
                for(int k=0;k<4;k++)
                {
                    var b=s.Pets[p].Rig.Limbs[k];
                    Console.WriteLine($"  {p}:{k}  "+string.Join("  ",b.Points.Select(a=>$"{a.X:F1},{a.Y:F1}"))+$"  length {b.Length():F1}");
                }
            }
        }
        static void Run(bool film)
        {
            var s=new Trial(352);
            var buffer=new byte[Trial.W*Trial.H*4];
            if(film)Marshal.ThrowExceptionForHR(StartVideo(Path.GetFullPath(file),Trial.W,Trial.H,fps));
            try
            {
                for(int i=0;i<fps*Trial.Seconds;i++)
                {
                    bool sample=new[]{8,65,160,213,248,339,448,486,568}.Contains(i);
                    s.Demo(i/(double)fps,1.0/fps,film||sample);
                    if(!film&&!sample)continue;
                    var frame=Compare.Paint(d=>Compare.Draw(s,d));
                    if(sample)
                    {
                        if(!film&&i==448)Report(s);
                        Save(frame,@"build\pose-"+i+".png");
                        if(film&&i==448)Save(frame,"微温 · 悬空停稳.png");
                    }
                    if(!film)continue;
                    frame.CopyPixels(buffer,Trial.W*4,0);
                    Marshal.ThrowExceptionForHR(WriteFrame(buffer,i));
                    if(i%72==0){Console.WriteLine("frame "+i);GC.Collect();}
                }
            }
            finally{if(film)Marshal.ThrowExceptionForHR(FinishVideo());}
        }
        static async Task Verify()
        {
            var f=await StorageFile.GetFileFromPathAsync(Path.GetFullPath(file)).AsTask().ConfigureAwait(false);
            var video=new MediaComposition();
            video.Clips.Add(await MediaClip.CreateFromFileAsync(f).AsTask().ConfigureAwait(false));
            var info=video.Clips[0].GetVideoEncodingProperties();
            double rate=info.FrameRate.Numerator/(double)info.FrameRate.Denominator;
            Console.WriteLine($"{info.Width}x{info.Height}  {rate} fps  {video.Duration.TotalSeconds} sec");
            if(info.Width!=Trial.W||info.Height!=Trial.H||Math.Abs(rate-fps)>.05||Math.Abs(video.Duration.TotalSeconds-Trial.Seconds)>.05)throw new Exception("Video length");
            foreach(int ms in new[]{250,2900,4970,9200,10120,11700})
            {
                using(var data=await video.GetThumbnailAsync(TimeSpan.FromMilliseconds(ms),1280,720,VideoFramePrecision.NearestFrame).AsTask().ConfigureAwait(false))
                using(var source=data.AsStreamForRead())
                using(var bmp=new System.Drawing.Bitmap(source))
                {
                    if(bmp.Width!=Trial.W||bmp.GetPixel(32,38).R>80)throw new Exception("Invalid decoded frame");
                    bmp.Save("build/playback-"+ms+".png",System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }
        static void Check()
        {
            var s=new Trial(195);
            double maxGround=0,offAxis=0,sway=0,follow=0;
            for(int frame=0;frame<Trial.Seconds*fps;frame++)
            {
                s.Demo(frame/(double)fps,1.0/fps,frame%48==0);
                if(frame<=30||frame>=550)
                    for(int j=0;j<40;j++)maxGround=Math.Max(maxGround,(s.Pets[0].Rig.Dynamics.At(j)-s.Pets[1].Rig.Dynamics.At(j)).Length);
                foreach(var b in s.Pets[1].Rig.Limbs)
                {
                    var tail=b.Tip-b.Points[3];
                    if(s.Time>8.9&&s.Time<Trial.Release)
                    {
                        offAxis=Math.Max(offAxis,Math.Abs(Math.Atan2(tail.X,tail.Y))*180/Math.PI);
                        if(tail.X*b.Sign<-.15||tail.Y<6)throw new Exception("Turned inward");
                    }
                    if(s.Part==3)sway=Math.Max(sway,Math.Abs(tail.X));
                    if(s.Time>7&&s.Time<7.6)follow=Math.Max(follow,Math.Abs(tail.X));
                }
            }
            Console.WriteLine($"Rest error {maxGround:F5}, swing {sway:F2}, coast {follow:F2}, settled tip angle {offAxis:F1} degrees");
            if(maxGround>0||sway<2||follow<1||offAxis>8)throw new Exception("Hang test");
            foreach(int hz in new[]{24,48,120})
            {
                for(int j=-1;j<4;j++)
                {
                    s.Reset();s.Manual=true;
                    var r=s.Pets[1].Rig;
                    var grip=j<0?r.Head.XY:r.Limbs[j].Middle.XY;
                    s.Begin(grip,j,1);
                    for(int f=0;f<4*hz;f++)
                    {
                        s.Time=f/(double)hz;
                        if(f<2*hz)s.Drag(new Vector(52*Math.Sin(s.Time*7),-95*Ink.Smooth(s.Time/.43)));
                        if(f==2*hz)s.LetGo();
                        s.Step(1.0/hz,f==hz||f==3*hz);
                        if(s.Pets.Any(m=>!m.Rig.Limbs.All(b=>b.Points.All(v=>v.Length<440))))throw new Exception("Invalid limb");
                    }
                    if(s.Pets.Any(m=>m.Rig.Moving))throw new Exception("Still moving");
                }
                Console.WriteLine($"Passed all head, hand, foot carries and releases at {hz} fps");
            }
        }
        [STAThread] static void Main(string[] args)
        {
            if(args.Length>0&&args[0]=="--verify"){Task.Run(Verify).GetAwaiter().GetResult();return;}
            if(args.Length>0&&args[0]=="--check"){Check();return;}
            Run(args.Length>0&&args[0]=="--film");
        }
    }
}
