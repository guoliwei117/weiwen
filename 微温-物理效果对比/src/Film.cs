using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Media.Editing;
namespace WeiWen
{
    internal static class Movies
    {
        static readonly string[] files={"微温 · 同步对比.mp4","A · Jello Physics.mp4","B · PositionBasedDynamics.mp4"};
        [DllImport("Video.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int BeginTrack(int i,string file,int w,int h,int fps);
        [DllImport("Video.dll")] static extern int SendFrame(byte[] pixels,int n);
        [DllImport("Video.dll")] static extern int EndTrack(int i);
        const int fps=48;
        public static void Film()
        {
            var stage=new Stage(352);
            int open=0;
            var buffer=new byte[Stage.W*Stage.H*4];
            try{
                for(;open<3;open++)Marshal.ThrowExceptionForHR(BeginTrack(open,Path.GetFullPath(files[open]),open==0?Stage.W:Stage.W/2,Stage.H,fps));
                for(int i=0;i<fps*Stage.Length;i++)
                {
                    stage.Demo(i/(double)fps,1.0/fps,true);
                    var frame=Board.Paint(Stage.W,Stage.H,dc=>Board.Draw(dc,stage));
                    frame.CopyPixels(buffer,Stage.W*4,0);
                    Marshal.ThrowExceptionForHR(SendFrame(buffer,i));
                    if(i%96==0){Console.WriteLine("Frames "+i);GC.Collect();}
                }
            }
            finally {for(int i=open-1;i>=0;i--)Marshal.ThrowExceptionForHR(EndTrack(i));}
        }
        public static async Task Verify()
        {
            for(int i=0;i<3;i++){
                var file=await StorageFile.GetFileFromPathAsync(Path.GetFullPath(files[i])).AsTask().ConfigureAwait(false);
                var video=new MediaComposition();
                video.Clips.Add(await MediaClip.CreateFromFileAsync(file).AsTask().ConfigureAwait(false));
                double seconds=video.Duration.TotalSeconds;
                var p=video.Clips[0].GetVideoEncodingProperties();
                int width=i==0?1280:640;
                double reported=p.FrameRate.Numerator/(double)p.FrameRate.Denominator;
                Console.WriteLine($"Track {i}: {p.Width} x {p.Height}, {seconds} s, {reported:F5} fps");
                if(Math.Abs(seconds-16)>.05||p.Width!=width||p.Height!=720||!(Math.Abs(reported-fps)<.05))throw new Exception("Invalid film properties");
                foreach(int ms in new[]{1333,5260,9650,13400,15400}){
                    using(var src=await video.GetThumbnailAsync(TimeSpan.FromMilliseconds(ms),width,720,VideoFramePrecision.NearestFrame).AsTask().ConfigureAwait(false))
                    using(var stream=src.AsStreamForRead())
                    using(var img=new System.Drawing.Bitmap(stream)){
                        int light=0;
                        for(int x=96;x<435;x+=3)for(int y=25;y<65;y+=2)if(img.GetPixel(x,y).R>174)light++;
                        if(light<70)throw new Exception("Missing header or flipped image at "+ms);
                        img.Save("build/frame-"+i+"-"+ms+".png",System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                Console.WriteLine($"{files[i]}   {p.Width} x {p.Height}   {seconds:F2} s   {fps} fps");
            }
        }
    }
}
