global using Avalonia;
global using Avalonia.Media;
using System;
using Avalonia.Platform;
using Avalonia.Media.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace WeiWen;
internal class CanvasBitmap {
    internal WriteableBitmap Image;
    public CanvasBitmap(int w,int h,int dx,int dy,int format,object palette){
        Image=new WriteableBitmap(new PixelSize(w,h),new Vector(dx,dy),PixelFormat.Bgra8888,AlphaFormat.Premul);
    }
    public static CanvasBitmap Create(int w,int h,int dx,int dy,int format,object palette,int[] data,int stride){
        var b=new CanvasBitmap(w,h,dx,dy,format,palette);
        b.WritePixels(new PixelRect(0,0,w,h),data,stride,0);
        return b;
    }
    public void WritePixels(PixelRect area,int[] data,int stride,int offset){
        using var frame=Image.Lock();
        if(frame.RowBytes==stride)Marshal.Copy(data,0,frame.Address,data.Length);
        else for(int j=0;j<area.Height;j++)Marshal.Copy(data,j*area.Width,frame.Address+j*frame.RowBytes,area.Width);
    }
}
internal sealed class Painter{ readonly DrawingContext d;public Painter(DrawingContext dc){d=dc;}
    readonly Stack<DrawingContext.PushedState> stack=new();
    public void PushTransform(Matrix m)=>stack.Push(d.PushTransform(m));
    public void PushTransform(Transform t)=>PushTransform(t.Value);
    public void PushOpacity(double opacity)=>stack.Push(d.PushOpacity(opacity));
    public void Pop()=>stack.Pop().Dispose();
    public void DrawImage(CanvasBitmap b,Rect r)=>d.DrawImage(b.Image,r);
    public void DrawText(FormattedText f,Point p)=>d.DrawText(f,p);
    public void DrawEllipse(IBrush b,IPen pen,Point p,double x,double y)=>d.DrawEllipse(b,pen,p,x,y);
    public void DrawLine(IPen pen,Point a,Point b)=>d.DrawLine(pen,a,b);
    public void DrawRoundedRectangle(IBrush b,IPen p,Rect r,double x,double y)=>d.DrawRectangle(b,p,r,x,y);
    public void DrawGeometry(IBrush b,IPen p,Geometry g)=>d.DrawGeometry(b,p,g);
}
internal static class Desktop {public static double Dpi=1;}
internal sealed class Preferences{
    public double Scale=1.28;
    public Mode Source=Mode.Local;
    public bool WholeDesktop=>false;
    public bool Dialogue=>false;
}
