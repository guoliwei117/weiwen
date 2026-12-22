using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Security.Cryptography;
using Avalonia.Media.Imaging;

namespace WeiWen;
internal sealed partial class Session {
    internal void Restore(Entry record,double t){
        foreach(var item in record.Pending.Take(Capacity))AddBubble(new Question(item.Kind,item.Text),t,item.Topic);
        RestoreTurn(record.Turn,record.Next);
    }
}
internal sealed partial class Companion {
    static readonly JsonSerializerOptions Json=new(){IncludeFields=true};
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Library","Application Support","Weiwen");
    static string file=>Path.Combine(folder,"sessions.bin");
    List<Entry> entries=new();
    Entry entry;
    byte[] key;
    bool blocked,busy,manual;
    double next,lastChange,prev;
    string content="";
    int epoch;
    void Load(){
        try{
            Directory.CreateDirectory(folder);
            File.SetUnixFileMode(folder,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
            var k=Path.Combine(folder,"local.key");
            if(!File.Exists(k)&&!File.Exists(file)){
                File.WriteAllBytes(k,RandomNumberGenerator.GetBytes(32));
                File.SetUnixFileMode(k,UnixFileMode.UserRead|UnixFileMode.UserWrite);
            }
            key=File.ReadAllBytes(k);
            if(!File.Exists(file))return;
            var data=File.ReadAllBytes(file);var raw=new byte[data.Length-28];
            using var cipher=new AesGcm(key,16);
            cipher.Decrypt(data.AsSpan(0,12),data.AsSpan(28),data.AsSpan(12,16),raw);
            entries=JsonSerializer.Deserialize<List<Entry>>(raw,Json)??new();
        }catch{blocked=true;art.Cluster.Warning="记录读取失败，暂不覆盖旧记录";}
    }
    void Store(){
        if(entry!=null){
            entry.Turn=state.Turn;entry.Next=state.NextKind;entry.Updated=DateTime.Now;
            entry.Pending=state.Bubbles.Where(b=>state.Phase!=Phase.Dissolving||b!=state.Active)
                .Select(b=>new Pending{Text=b.Question.Text,Kind=b.Question.Kind,Topic=b.Topic}).ToArray();
            if(entry.Lines.Count>0||entry.Completed>2){
                entries.Remove(entry);entries.Insert(0,entry);
            }
        }
        if(blocked||test||key==null)return;
        try{
            byte[] raw=JsonSerializer.SerializeToUtf8Bytes(entries,Json),data=new byte[raw.Length+28];
            RandomNumberGenerator.Fill(data.AsSpan(0,12));
            using var cipher=new AesGcm(key,16);
            cipher.Encrypt(data.AsSpan(0,12),raw,data.AsSpan(28),data.AsSpan(12,16));
            File.WriteAllBytes(file+".tmp",data);File.Move(file+".tmp",file,true);
        }catch{art.Cluster.Warning="学习记录未能保存";}
    }
    Entry sleeping;
    void Sleep(){
        Store();StopAudio();epoch++;manual=false;content="";art.Menu=false;
        if(entry!=null)sleeping=entry;
        entry=null;state.Sleep(Now);art.ScreenStatus="";
    }
    void Start(Mode mode,Entry saved=null){
        if(mode==Mode.Cloud)return;
        if(entry!=null)Store();
        StopAudio();epoch++;sleeping=null;
        state.EndStudy(Now);state.Begin(mode,Now);art.Menu=false;art.AwakenedAt=Now;
        art.ScreenStatus="";art.Air.ShowManual=false;
        entry=saved??new Entry{Mode=mode,Title=mode==Mode.Demo?"内置演示":"新学习 "+DateTime.Now.ToString("HH:mm")};
        if(saved!=null)state.Restore(saved,Now);
        manual=false;content="";next=prev=lastChange=Now;
        art.Flash(mode==Mode.Demo?"内置示例 · 不读屏":"本机识字 · 切换到课程窗口");
    }
    async void Scan(){
        int current=epoch;busy=true;
        try{
            var read=await Apple.Read();
            if(epoch!=current||!state.Sharing||art.Menu||settings!=null||state.Held)return;
            if(string.IsNullOrWhiteSpace(read)){content="";return;}
            if(content!=read){
                content=read;lastChange=Now;
                if(entry.Title.StartsWith("新学习")){
                    var title=Prompts.Concept(read);
                    if(title!=null)entry.Title=title;
                }
            }
        }catch{if(epoch==current){Sleep();art.Flash("请检查系统的屏幕录制权限",7);}}
        finally{busy=false;}
    }
    void Ask(){
        if(state.Full)return;
        art.Menu=false;state.ResumeStudy(Now);manual=true;next=0;
        if(state.Sharing)content="";
    }
    void Study(double now){
        if(!state.Live){state.Advance(now);return;}
        state.Held=settings!=null||art.Menu||art.Dragging||art.ReadingBubble;
        var dt=Math.Clamp(now-prev,0,.2);prev=now;
        if(state.Held){lastChange=now;if(art.Menu||settings!=null)content="";}
        if(!state.Held&&state.Sharing&&state.Phase==Phase.Reading&&now>=next&&!busy){
            next=now+3;Scan();
        }
        if(!state.Live)return;
        bool wait=state.Sharing&&(content.Length<6||(!manual&&now-lastChange>10));
        if(state.Sharing&&now-lastChange>120){Sleep();return;}
        state.SetPause(state.Held||wait,now);
        art.ScreenStatus=wait?"等待课程画面或字幕":"";
        if(!state.Paused&&state.Phase==Phase.Reading){
            entry.Completed+=dt;
            if(manual||state.Sharing&&state.Elapsed>60&&now-lastChange>2)state.Hurry();
        }
        if(!state.Advance(now))return;
        var q=state.Mode==Mode.Demo?Prompts.Demo(state.NextKind,state.Turn):Prompts.Select(content,state.Turn,text=>entry.Lines.Contains("微温问  "+text));
        manual=false;
        if(q==null||state.Mode!=Mode.Demo&&entry.Lines.Contains("微温问  "+q.Text)){
            state.ResumeAt(now,0);art.Flash("等一点新内容");return;
        }
        if(state.Present(q,state.Generation,now,entry.Title)){
            art.Born=now;art.Air.ShowManual=false;entry.Lines.Add("微温问  "+q.Text);Store();
        }
    }
    internal void Test(){
        try{
            void Check(bool ok){if(!ok)throw new Exception("Failed");}
            Start(Mode.Demo);Ask();Study(Now);Check(state.Bubbles.Count==1);
            Sleep();Start(Mode.Local);Check(state.Bubbles.Count==0);
            Check(Prompts.FromText("认知负荷理论\n工作记忆容量有限，复杂的界面会让学习者无法集中注意力。",Kind.Cause,0)!=null);
            Check(Apple.Private("输入密码"));Menu();
            double t=Now;
            for(int i=0;i<=30;i++){art.Update(t+i*.05);view.InvalidateVisual();using var bitmap=new RenderTargetBitmap(new PixelSize(760,610));bitmap.Render(view);if(i==30)bitmap.Save("mac-menu.png");}
            Check(art.Cluster.Hit(art.Panel.TopLeft+new Vector(136,0))==ActionId.History);
            art.Cluster.Reverse(t+1.5);art.Update(t+3);Check(!art.Menu);
            File.WriteAllText("mac-test.txt","Passed: rendering, menu, reverse, session, demo, privacy, local prompt.");
        }catch(Exception ex){File.WriteAllText("mac-test.txt",ex.ToString());}
        Close();
    }
}



