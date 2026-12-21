using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Threading.Tasks;

namespace WeiWen
{
    // Compare to the last selected frame so that gradual changes also accumulate.
    // Count changes in small tiles as well as globally (subtitles and diagrams).
    internal sealed class ChangeDetector
    {
        const int Width=192,Height=112,Tile=8;
        byte[] prior=new byte[Width*Height*3],sample=new byte[Width*Height*3];
        bool[] previouslyMasked=new bool[Width*Height],currentMask=new bool[Width*Height];
        readonly int[] tiles=new int[Width*Height/(Tile*Tile)];
        double last=double.NegativeInfinity;
        public unsafe bool Select(Bitmap frame,double time)
        {
            int width=frame.Width,height=frame.Height;
            var bits=frame.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            int changes=0,peak=0,i=0;
            var covers=frame.Tag as Rectangle[];
            Array.Clear(currentMask,0,currentMask.Length);
            Array.Clear(tiles,0,tiles.Length);
            try
            {
                for(int y=0;y<Height;y++)
                {
                    byte* row=(byte*)bits.Scan0+((2*y+1)*height/(2*Height))*bits.Stride;
                    for(int x=0;x<Width;x++)
                    {
                        byte* p=row+4*((2*x+1)*width/(2*Width));
                        int delta=0;
                        for(int c=0;c<3;c++,i++)
                        {
                            sample[i]=p[c];
                            delta+=Math.Abs(sample[i]-prior[i]);
                        }
                        if(covers!=null)
                        {
                            bool masked=false;
                            foreach(var r in covers)
                                if(r.Contains((2*x+1)*width/(2*Width),(2*y+1)*height/(2*Height))){masked=true;break;}
                            if(masked || previouslyMasked[i/3-1])
                            {
                                currentMask[i/3-1]=masked;continue;
                            }
                        }
                        if(delta<48)continue;
                        changes++;
                        peak=Math.Max(peak,++tiles[y/Tile*(Width/Tile)+x/Tile]);
                    }
                }
            }
            finally{frame.UnlockBits(bits);}
            // Ignore small cursor blinks. A periodic local rescan keeps static pages fresh.
            if(changes<45 && peak<12 && time-last<4)return false;
            var oldMask=previouslyMasked;previouslyMasked=currentMask;currentMask=oldMask;
            var old=prior;prior=sample;sample=old;last=time;
            return true;
        }
        public void Clear(){Array.Clear(prior,0,prior.Length);Array.Clear(sample,0,sample.Length);}
    }

    internal static class FramePump
    {
        internal const int FramesPerSecond=15;
        sealed class Candidate:IDisposable
        {
            public Bitmap Image;
            public double At;
            public void Dispose()=>Image.Dispose();
        }
        // Called on a worker. The capture clock never waits for OCR, PNG encoding or HTTP.
        public static async Task RunAsync(Size size,Func<Bitmap,bool> capture,Func<Bitmap,double,Task> consume,CancellationToken stop)
        {
            using(var queue=new BlockingCollection<Candidate>(1))
            using(var raw=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb))
            {
                var detector=new ChangeDetector();
                var timer=Stopwatch.StartNew();
                var worker=Task.Run(async ()=>{
                    foreach(var item in queue.GetConsumingEnumerable(stop))
                        using(item)await consume(item.Image,item.At).ConfigureAwait(false);
                });
                try
                {
                    long slot=0;
                    while(!stop.IsCancellationRequested && !worker.IsCompleted)
                    {
                        double remaining=slot/(double)FramesPerSecond-timer.Elapsed.TotalSeconds;
                        if(remaining>0 && stop.WaitHandle.WaitOne((int)Math.Ceiling(remaining*1000)))break;
                        if(!capture(raw))break;
                        double at=timer.Elapsed.TotalSeconds;
                        if(detector.Select(raw,at))
                        {
                            // Under load retain the newest unprocessed frame, never a growing video buffer.
                            if(queue.TryTake(out var stale))stale.Dispose();
                            var item=new Candidate{Image=(Bitmap)raw.Clone(),At=at};
                            item.Image.Tag=raw.Tag;
                            if(!queue.TryAdd(item))item.Dispose();
                        }
                        slot=Math.Max(slot+1,(long)(timer.Elapsed.TotalSeconds*FramesPerSecond)+1);
                    }
                }
                finally
                {
                    detector.Clear();
                    queue.CompleteAdding();
                    if(queue.TryTake(out var unneeded))unneeded.Dispose();
                    await worker.ConfigureAwait(false);
                }
            }
        }
    }
}
