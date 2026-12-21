using System;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Linq;
using System.Windows.Forms;
using RectI=System.Drawing.Rectangle;
using PointI=System.Drawing.Point;
using Point=System.Windows.Point;

namespace WeiWen
{
    internal static class Desktop
    {
        [StructLayout(LayoutKind.Sequential)] internal struct WinRect { public int Left,Top,Right,Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct InputStamp { public uint Size, Tick; }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder b,int len);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out WinRect rect);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PointI p);
        [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr h,uint flags);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out PointI p);
        [DllImport("user32.dll")] internal static extern bool GetClientRect(IntPtr h,out WinRect r);
        [DllImport("user32.dll")] internal static extern bool ClientToScreen(IntPtr h,ref PointI pt);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int len);
        public static string ClassName(IntPtr h){var s=new StringBuilder(160);GetClassName(h,s,s.Capacity);return s.ToString();}
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref InputStamp info);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr h,int index,int value);
        [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr h,uint relation);
        [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);

        public static readonly uint OurId=(uint)Process.GetCurrentProcess().Id;
        public static double Dpi=1;
        [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h);
        public static IntPtr TopWindow()=>GetTopWindow(IntPtr.Zero);
        public static uint Pid(IntPtr h) {GetWindowThreadProcessId(h,out var pid);return pid;}
        public static IntPtr WindowAt(int x,int y) => GetAncestor(WindowFromPoint(new PointI(x,y)),2);
        public static string Title(IntPtr h){ var b=new StringBuilder(512); GetWindowText(h,b,b.Capacity); return b.ToString(); }
        public static double IdleSeconds()
        {
            var input=new InputStamp{Size=8};
            return GetLastInputInfo(ref input) ? unchecked((uint)Environment.TickCount-input.Tick)/1000.0 : 0;
        }
        public static Point Mouse()
        {
            GetCursorPos(out PointI p);
            return new Point(p.X/Dpi,p.Y/Dpi);
        }
        public static RectI ScreenCoords(Rect logical)
        {
            return RectI.FromLTRB((int)Math.Ceiling(logical.Left*Dpi),(int)Math.Ceiling(logical.Top*Dpi),
                (int)Math.Floor(logical.Right*Dpi),(int)Math.Floor(logical.Bottom*Dpi));
        }
        public static Rect WorkArea(Point point)
        {
            var r=Screen.FromPoint(new PointI((int)(point.X*Dpi),(int)(point.Y*Dpi))).WorkingArea;
            return new Rect(r.X/Dpi,r.Y/Dpi,r.Width/Dpi,r.Height/Dpi);
        }
        public static void Passive(Window w,bool through=false)
        {
            var hwnd=new WindowInteropHelper(w).Handle;
            int ext=GetWindowLong(hwnd,-20);
            SetWindowLong(hwnd,-20,ext | 0x00000080 | 0x08000000 | (through?0x20:0));
        }
    }

    internal interface IReadingSurface
    {
        RectI Bounds {get;}
        bool HasStudyTitle {get;}
        bool Same(IReadingSurface other);
        bool StillCurrent();
        Snapshot Read(RectI self,bool keepImage);
    }
    internal delegate IReadingSurface FindSurface(bool whole,out string reason);

    // Only the active window's visible client area is used by default. The wider scope is explicit in Settings.
    internal sealed partial class ScreenArea : IReadingSurface
    {
        public RectI Bounds {get;}
        public readonly IntPtr Handle;
        readonly uint pid;
        readonly string title;
        internal static string Identity(string t)=>Regex.Replace(t??"", @"(?:\b\d{1,2}:)?\d{1,2}:\d{2}\b|^\([0-9]+\)\s*", "").Trim();
        public readonly bool Whole;
        public bool HasStudyTitle=>Reading.IsStudyTitle(title);
        static readonly Regex ExcludedProgram=new Regex(
            @"^(?:lockapp|logonui|credentialuibroker|consent|useraccountcontrolsettings|keepass.*|1password|dashlane|bitwarden|passwd|password.*|windowssecurity|authenticator|msedgewebview2|outlook|olk|hxoutlook|wechat|weixin|qq|tim|telegram|slack|discord|whatsapp|teams|ms-teams|signal|mstsc|windowsterminal|powershell|pwsh|cmd|conhost|codex|chatgpt|dwm|taskmgr)$",RegexOptions.IgnoreCase);
        static readonly Regex ExcludedTitle=new Regex(
            @"无痕|隐私浏览|隐私模式|InPrivate|incognito|password|passkey|sign in|log in|登录|验证码|邮箱|收件箱|inbox|网银|银行账户|账户安全|付款|支付|收银台|银行卡|API\s*Keys?\b|密码管理|私聊|钱包|私密浏览|Authenticator|Windows 安全中心",RegexOptions.IgnoreCase);
        public static bool Private(string process,string caption) => ExcludedProgram.IsMatch(process??"") || ExcludedTitle.IsMatch(caption??"");

        ScreenArea(RectI rect,IntPtr h,bool whole,string caption,uint process)
        {
            Bounds=rect; Handle=h; Whole=whole; title=Identity(caption);pid=process;
        }
        public bool Same(IReadingSurface value)=>value is ScreenArea other &&other.Handle==Handle&&other.pid==pid&&other.title==title&&other.Whole==Whole;
        public bool StillCurrent()=>Desktop.GetForegroundWindow()==Handle && Unchanged();
        bool Unchanged()
        {
            return Handle!=IntPtr.Zero && Desktop.IsWindowVisible(Handle)
                && !Desktop.IsIconic(Handle) && Desktop.Pid(Handle)==pid && Identity(Desktop.Title(Handle))==title
                && (Whole?SystemInformation.VirtualScreen:Visible(Handle))==Bounds;
        }

        static RectI Visible(IntPtr h)
        {
            if(!Desktop.GetClientRect(h,out var r))return RectI.Empty;
            var start=new PointI(r.Left,r.Top);
            if(!Desktop.ClientToScreen(h,ref start))return RectI.Empty;
            return RectI.Intersect(new RectI(start.X,start.Y,r.Right-r.Left,r.Bottom-r.Top),SystemInformation.VirtualScreen);
        }
        public static ScreenArea Current(bool whole,out string reason)
        {
            reason="等待学习窗口";
            var h=Desktop.GetForegroundWindow();
            if(h==IntPtr.Zero || !Desktop.IsWindowVisible(h)||Desktop.IsIconic(h)) return null;
            uint id=Desktop.Pid(h);
            if(id==0 || id==Desktop.OurId) return null;
            string cls=Desktop.ClassName(h);
            if(cls=="Shell_TrayWnd"||cls=="Shell_SecondaryTrayWnd"||cls=="MultitaskingViewFrame"||
                (!whole&&(cls=="WorkerW"||cls=="Progman"))) return null;
            var caption=Desktop.Title(h);
            string process;
            try{using(var p=Process.GetProcessById((int)id))process=p.ProcessName;}
            catch{ return null; }
            if(Private(process,caption)) {reason="已暂停 · 隐私窗口";return null;}
            var b=whole?SystemInformation.VirtualScreen:Visible(h);
            if(b.Width<160||b.Height<100 || (long)b.Width*b.Height>52000000)return null;
            reason=null;
            return new ScreenArea(b,h,whole,caption,id);
        }

        // Subtract rectangular opaque coverage. Sampling one point would miss the exposed
        // side of a private window whose centre happens to be behind the active app.
        internal static IEnumerable<RectI> Uncovered(RectI region,IEnumerable<RectI> blockers)
        {
            var todo=new List<RectI>{region};
            foreach(var b in blockers)
            {
                if(todo.Count==0)break;
                if(todo.Count>256)return new[]{region}; // fail closed on pathological layouts
                var fresh=new List<RectI>();
                foreach(var r in todo)
                {
                    var i=RectI.Intersect(r,b);
                    if(i.Width<1||i.Height<1){fresh.Add(r);continue;}
                    if(r.Top<i.Top)fresh.Add(RectI.FromLTRB(r.Left,r.Top,r.Right,i.Top));
                    if(r.Bottom>i.Bottom)fresh.Add(RectI.FromLTRB(r.Left,i.Bottom,r.Right,r.Bottom));
                    if(r.Left<i.Left)fresh.Add(RectI.FromLTRB(r.Left,i.Top,i.Left,i.Bottom));
                    if(r.Right>i.Right)fresh.Add(RectI.FromLTRB(i.Right,i.Top,r.Right,i.Bottom));
                }
                todo=fresh;
            }
            return todo;
        }

        // Cover other apps' always-on-top overlays, notifications and any known private window
        // when reading the foreground. Never try to read hidden or protected pixels.
        IEnumerable<RectI> OcclusionMasks()
        {
            int limit=0;
            var blockers=new List<RectI>();
            for(IntPtr h=Whole?Desktop.TopWindow():Desktop.GetWindow(Handle,3);
                h!=IntPtr.Zero && ++limit<1024; h=Desktop.GetWindow(h,Whole?2u:3u))
            {
                if(!Desktop.IsWindowVisible(h) || Desktop.IsIconic(h)) continue;
                if(!Desktop.GetWindowRect(h,out var r)) continue;
                var area=RectI.Intersect(Bounds,RectI.FromLTRB(r.Left,r.Top,r.Right,r.Bottom));
                if(area.Width<2||area.Height<2) continue;
                uint owner=Desktop.Pid(h);
                if(owner==Desktop.OurId) continue;
                if(Desktop.DwmGetWindowAttribute(h,14,out int cloak,4)==0 && cloak!=0)continue;
                int style=Desktop.GetWindowLong(h,-20);
                if(!Whole)
                {
                    if((style&0x80020)==0x80020 && !ExcludedTitle.IsMatch(Desktop.Title(h))) continue;
                    yield return area;continue;
                }
                string name="";
                try{using(var app=Process.GetProcessById((int)owner))name=app.ProcessName;}catch{}
                if(h!=Handle && (name.Length==0 || Private(name,Desktop.Title(h))))
                {
                    foreach(var part in Uncovered(area,blockers))yield return part;
                }
                // Only trust the inner client of normal opaque windows, never shadows
                // or the full bounding box of a transparent overlay.
                if((style&0x80020)==0 && h!=IntPtr.Zero)
                {
                    var inside=Visible(h);
                    if(inside.Width>8 && inside.Height>8){inside.Inflate(-3,-3);blockers.Add(inside);}
                }
            }
        }

        public Snapshot Read(RectI self,bool keepImage)=>ReadView(self,StillCurrent,keepImage);
        Snapshot ReadView(RectI self,Func<bool> isValid,bool keepImage=true)
        {
            using(var raw=new Bitmap(Bounds.Width,Bounds.Height,PixelFormat.Format32bppRgb))
                return Capture(raw,self,isValid)?Snapshot.FromBitmap(raw,true,keepImage):null;
        }
        // The stream reuses one screen-sized buffer. OCR only sees copies of selected frames.
        internal bool Capture(Bitmap raw,RectI self,Func<bool> isValid,RectI[] bubbles=null)
        {
            if(!isValid())return false;
            var masks=OcclusionMasks().ToList();
            if(!isValid())return false;
            using(var canvas=Graphics.FromImage(raw))
            {
                canvas.CopyFromScreen(Bounds.X,Bounds.Y,0,0,Bounds.Size,CopyPixelOperation.SourceCopy);
                if(!isValid())return false;
                masks.Add(self);
                raw.Tag=bubbles?.Select(r=>new RectI(r.X-Bounds.X,r.Y-Bounds.Y,r.Width,r.Height)).ToArray();
                if(bubbles!=null)masks.AddRange(bubbles);
                foreach(var region in masks)
                {
                    var cut=RectI.Intersect(Bounds,region);
                    if(cut.IsEmpty) continue;
                    cut.Offset(-Bounds.X,-Bounds.Y);
                    canvas.FillRectangle(Brushes.DimGray,cut);
                }
            }
            return isValid();
        }
    }

    internal sealed class Snapshot
    {
        public readonly byte[] Png;
        public readonly byte[] Pattern;
        public byte[] LocalPixels {get; private set;}
        public readonly int PixelWidth,PixelHeight;
        Snapshot(byte[] data,byte[] sample,byte[] pixels,int width,int height)
        {
            Png=data; Pattern=sample; LocalPixels=pixels; PixelWidth=width; PixelHeight=height;
        }
        public void ReleasePixels()
        {
            if(LocalPixels==null)return;
            Array.Clear(LocalPixels,0,LocalPixels.Length);LocalPixels=null;
        }
        public void Discard(){ReleasePixels();Array.Clear(Png,0,Png.Length);Array.Clear(Pattern,0,Pattern.Length);}
        static Bitmap Resize(Bitmap input,int width,int height)
        {
            var reduced=new Bitmap(width,height,PixelFormat.Format24bppRgb);
            using(var d=Graphics.FromImage(reduced))
            {
                d.InterpolationMode=InterpolationMode.HighQualityBicubic;
                d.PixelOffsetMode=PixelOffsetMode.Half;
                d.DrawImage(input,new RectI(0,0,width,height),0,0,input.Width,input.Height,GraphicsUnit.Pixel);
            }
            return reduced;
        }
        static byte[] Pixels(Bitmap image)
        {
            int count=checked(image.Width*4);
            byte[] copy=new byte[count*image.Height];
            var data=image.LockBits(new RectI(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try
            {
                if(data.Stride==count)Marshal.Copy(data.Scan0,copy,0,copy.Length);
                else for(int y=0;y<image.Height;y++)
                    Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),copy,count*y,count);
            }
            finally{image.UnlockBits(data);}
            return copy;
        }
        public static Snapshot FromBitmap(Bitmap frame,bool forOcr=false,bool keepImage=true)
        {
            const int w=72,h=48;
            var pattern=new byte[w*h];
            using(var tiny=Resize(frame,w,h))
                for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                {
                    var pixel=tiny.GetPixel(x,y);
                    pattern[x+y*w]=(byte)Math.Min(254,(pixel.R*54+pixel.G*183+pixel.B*19)>>8);
                }
            // 255 marks unavailable samples. Exclude the swept mask on both frames,
            // including the resize filter fringe, from motion and slide detection.
            if(frame.Tag is RectI[] covers)
                foreach(var cover in covers)
                {
                    int x0=(int)Math.Floor(cover.Left*(double)w/frame.Width)-2;
                    int y0=(int)Math.Floor(cover.Top*(double)h/frame.Height)-2;
                    int x1=(int)Math.Ceiling(cover.Right*(double)w/frame.Width)+2;
                    int y1=(int)Math.Ceiling(cover.Bottom*(double)h/frame.Height)+2;
                    for(int y=Math.Max(0,y0);y<Math.Min(h,y1);y++)
                    for(int x=Math.Max(0,x0);x<Math.Min(w,x1);x++)pattern[x+y*w]=255;
                }
            // Small Chinese subtitles are lost if Windows OCR sees only the API thumbnail.
            // Keep local pixels at lecture resolution, then erase them before retaining any context.
            byte[] pixels=null;
            int pw=0,ph=0;
            if(forOcr)
            {
                double local=Math.Min(1.0,Math.Min(2304.0/frame.Width,1296.0/frame.Height));
                pw=Math.Max(1,(int)Math.Round(frame.Width*local));
                ph=Math.Max(1,(int)Math.Round(frame.Height*local));
                if(local==1)pixels=Pixels(frame);
                else using(var full=Resize(frame,pw,ph))pixels=Pixels(full);
            }
            if(!keepImage)return new Snapshot(Array.Empty<byte>(),pattern,pixels,pw,ph);
            var factor=Math.Min(1.0,Math.Min(1280.0/frame.Width,720.0/frame.Height));
            using(var memory=new MemoryStream())
            {
                if(factor<1)
                {
                    using(var small=Resize(frame,Math.Max(1,(int)(factor*frame.Width)),Math.Max(1,(int)(factor*frame.Height))))
                        small.Save(memory,ImageFormat.Png);
                }
                else frame.Save(memory,ImageFormat.Png);
                return new Snapshot(memory.ToArray(),pattern,pixels,pw,ph);
            }
        }

        // A short-lived thumbnail signature detects mid-scroll frames and unchanged passages.
        public static double Difference(byte[] a,byte[] b)
        {
            if(a==null || b==null || b.Length!=a.Length) return 1;
            long sum=0;
            for(int i=0;i<a.Length;i++)
                if(a[i]!=255 && b[i]!=255)sum+=Math.Min(Math.Abs(a[i]-b[i]),32);
            return sum/(32.0*a.Length);
        }
    }
}
