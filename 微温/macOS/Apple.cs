using System;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using System.Linq;
using System.Text;

namespace WeiWen;
internal static class Apple {
    const string Obj="/usr/lib/libobjc.A.dylib";
    [DllImport(Obj)]static extern nint objc_getClass(string name);
    [DllImport(Obj)]static extern nint sel_registerName(string name);
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern nint Message(nint receiver,nint method,nint a=default,nint b=default,nint c=default);
    [StructLayout(LayoutKind.Sequential)]struct NSPoint {public double X,Y;}
    [DllImport(Obj,EntryPoint="objc_msgSend")]static extern NSPoint Location(nint receiver,nint method);
    static nint Send(nint obj,string method,nint a=default,nint b=default,nint c=default)=>Message(obj,sel_registerName(method),a,b,c);
    static nint Class(string name)=>objc_getClass(name);
    static nint Host(Window w){
        var h=w.TryGetPlatformHandle();
        if(h==null)return nint.Zero;
        if(h.HandleDescriptor=="NSWindow")return h.Handle;
        if(h.HandleDescriptor=="NSView")return Send(h.Handle,"window");
        return nint.Zero;
    }
    public static Point Pointer(Window w,Point fallback){
        var h=Host(w);if(h==nint.Zero)return fallback;
        var p=Location(h,sel_registerName("mouseLocationOutsideOfEventStream"));
        return new Point(p.X,w.ClientSize.Height-p.Y);
    }
    public static void Pass(Window w,bool ignore){
        var h=Host(w);if(h!=nint.Zero&&((int)Send(h,"ignoresMouseEvents")!=0)!=ignore)Send(h,"setIgnoresMouseEvents:",ignore?1:0);
    }
    static string Text(nint str)=>str==nint.Zero?"":Marshal.PtrToStringUTF8(Send(str,"UTF8String"))??"";
    static nint String(string s){
        var ptr=Marshal.StringToCoTaskMemUTF8(s);
        try{return Send(Class("NSString"),"stringWithUTF8String:",ptr);}
        finally{Marshal.FreeCoTaskMem(ptr);}
    }

    // Two process-lifetime Objective-C completion blocks. Only one capture is in flight.
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate void Callback(nint block,nint result,nint error);
    static readonly Callback onList=SelectWindow,onImage=ReadImage;
    static nint listBlock,imageBlock;
    static nint Block(Callback callback){
        var descriptor=Marshal.AllocHGlobal(16);
        Marshal.WriteInt64(descriptor,0);Marshal.WriteInt64(descriptor,8,32);
        var block=Marshal.AllocHGlobal(32);
        Marshal.WriteIntPtr(block,NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.B.dylib"),"_NSConcreteGlobalBlock"));
        Marshal.WriteInt64(block,8,1L<<28);
        Marshal.WriteIntPtr(block,16,Marshal.GetFunctionPointerForDelegate(callback));
        Marshal.WriteIntPtr(block,24,descriptor);
        return block;
    }
    static TaskCompletionSource<string> task;
    static int pid;
    static string target;
    public static async Task<string> Read(){
        if(!OperatingSystem.IsMacOSVersionAtLeast(14))return "";
        if(listBlock==nint.Zero){
            NativeLibrary.Load("/System/Library/Frameworks/ScreenCaptureKit.framework/ScreenCaptureKit");
            NativeLibrary.Load("/System/Library/Frameworks/Vision.framework/Vision");
            listBlock=Block(onList);imageBlock=Block(onImage);
        }
        var app=Send(Send(Class("NSWorkspace"),"sharedWorkspace"),"frontmostApplication");
        pid=(int)Send(app,"processIdentifier");
        target=Text(Send(app,"bundleIdentifier"));
        if(pid<=0||pid==Environment.ProcessId||string.IsNullOrWhiteSpace(target)||
            System.Text.RegularExpressions.Regex.IsMatch(target,"1password|keychain|password|wechat|messages|signal|slack|mail|wallet|terminal|bitwarden",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return "";
        task=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Send(Class("SCShareableContent"),"getShareableContentExcludingDesktopWindows:onScreenWindowsOnly:completionHandler:",1,1,listBlock);
        var result=await task.Task;
        var front=Send(Send(Class("NSWorkspace"),"sharedWorkspace"),"frontmostApplication");
        return (int)Send(front,"processIdentifier")==pid?result:"";
    }
    static void SelectWindow(nint _,nint result,nint error){
        try{
            if(result==nint.Zero){task.TrySetException(new InvalidOperationException());return;}
            var windows=Send(result,"windows");
            int count=(int)Send(windows,"count");
            for(int i=0;i<count;i++){
                var w=Send(windows,"objectAtIndex:",i);
                if((int)Send(Send(w,"owningApplication"),"processID")!=pid||(int)Send(w,"windowLayer")!=0)continue;
                string title=Text(Send(w,"title"));
                if(Private(title))break;
                var filter=Send(Send(Class("SCContentFilter"),"alloc"),"initWithDesktopIndependentWindow:",w);
                var cfg=Send(Class("SCStreamConfiguration"),"new");
                Send(cfg,"setShowsCursor:",0);
                Send(cfg,"setWidth:",1600);Send(cfg,"setHeight:",1000);
                Send(Class("SCScreenshotManager"),"captureImageWithFilter:configuration:completionHandler:",filter,cfg,imageBlock);
                Send(filter,"release");Send(cfg,"release");return;
            }
            task.TrySetResult("");
        }catch(Exception ex){task.TrySetException(ex);}
    }
    internal static bool Private(string s)=>System.Text.RegularExpressions.Regex.IsMatch(s,"验证码|密码|密钥|银行卡|支付|登录|隐私浏览|无痕|password|sign in|private browsing|incognito|api[ _-]?key|sk-[a-z0-9_-]{12,}",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static void ReadImage(nint _,nint image,nint error){
        if(image==nint.Zero){task.TrySetException(new InvalidOperationException());return;}
        var retained=CGImageRetain(image);
        Task.Run(()=>{
            var pool=Send(Class("NSAutoreleasePool"),"new");
            nint handler=default,request=default;
            try{
                handler=Send(Send(Class("VNImageRequestHandler"),"alloc"),"initWithCGImage:options:",retained,Send(Class("NSDictionary"),"dictionary"));
                request=Send(Class("VNRecognizeTextRequest"),"new");
                var langs=Send(Class("NSMutableArray"),"array");
                foreach(string lang in new[]{"zh-Hans","en-US"})Send(langs,"addObject:",String(lang));
                Send(request,"setRecognitionLanguages:",langs);
                Send(handler,"performRequests:error:",Send(Class("NSArray"),"arrayWithObject:",request));
                var results=Send(request,"results");
                var text=new StringBuilder();
                for(int i=0;i<(int)Send(results,"count")&&i<100;i++){
                    var obs=Send(results,"objectAtIndex:",i);
                    text.AppendLine(Text(Send(Send(Send(obs,"topCandidates:",1),"firstObject"),"string")));
                }
                var s=text.ToString();task.TrySetResult(Private(s)?"":s);
            }catch(Exception ex){task.TrySetException(ex);}
            finally{CGImageRelease(retained);Send(request,"release");Send(handler,"release");Send(pool,"drain");}
        });
    }
    const string Quartz="/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    [DllImport(Quartz)]static extern nint CGImageRetain(nint image);
    [DllImport(Quartz)]static extern void CGImageRelease(nint image);
}

internal sealed partial class Companion {
    const string AL="/System/Library/Frameworks/OpenAL.framework/OpenAL";
    [DllImport(AL)]static extern nint alcCaptureOpenDevice(nint dev,uint rate,int format,int samples);
    [DllImport(AL)]static extern void alcCaptureStart(nint d);
    [DllImport(AL)]static extern void alcCaptureStop(nint d);
    [DllImport(AL)]static extern byte alcCaptureCloseDevice(nint d);
    [DllImport(AL)]static extern void alcGetIntegerv(nint d,int key,int size,out int n);
    [DllImport(AL)]static extern void alcCaptureSamples(nint d,[Out]short[] buffer,int count);
    nint mic;
    readonly short[] audio=new short[4096];
    bool StartAudio(){
        if(!OperatingSystem.IsMacOS())return false;
        try{
            mic=alcCaptureOpenDevice(nint.Zero,16000,0x1101,16000);
            if(mic!=nint.Zero)alcCaptureStart(mic);
        }catch{StopAudio();}
        return mic!=nint.Zero;
    }
    void Meter(){
        if(mic==nint.Zero)return;
        alcGetIntegerv(mic,0x312,1,out int count);count=Math.Min(count,audio.Length);
        if(count<1)return;
        alcCaptureSamples(mic,audio,count);
        double sum=0;for(int i=0;i<count;i++)sum+=audio[i]*(double)audio[i];
        art.Air.Level=Math.Min(1,Math.Sqrt(sum/count)/3000);art.Air.Heard|=art.Air.Level>.14;
        Array.Clear(audio);
    }
    void StopAudio(){
        if(mic!=nint.Zero){alcCaptureStop(mic);alcCaptureCloseDevice(mic);mic=nint.Zero;}
        if(art!=null)art.Air.MicOn=false;
    }
}
