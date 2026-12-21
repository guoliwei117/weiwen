using System;
using System.Windows;
using System.Linq;
using System.IO;
using System.Text;
namespace WeiWen {
    internal static class Preview {
        [STAThread] static int Main(string[] args) {
            try{
                if(args.Length==0){Player.Open();return 0;}
                if(args.Length>0&&args[0]=="--samples"){Board.Samples();return 0;}
                if(args.Length>0&&args[0]=="--export"){Movies.Film();return 0;}
                if(args.Length>0&&args[0]=="--verify"){System.Threading.Tasks.Task.Run(Movies.Verify).GetAwaiter().GetResult();return 0;}
                var stage=new Stage(190);
                if(args[0]=="--test"){Validate(stage);Stress();Player.Exercise();return 0;}
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
        static void Stress()
        {
            var s=new Stage(180);
            int trials=0;
            for(int i=0;i<40;i++){
                s.Reset();
                var p=s.pets[0].Rig.Dynamics.At(i);p.Z=0;
                s.Press(i,p);
                for(int f=0;f<127;f++){
                    if(f==71)s.Release();
                    if(s.Down)s.Move(p+new V(163*Math.Sin(f*.31+i),93*Math.Sin(f*.27)));
                    double dt=f%4==0?.055:f%4==1?.009:.031;
                    s.Time+=dt;
                    s.Step(dt,f==35||f==70||f==126);
                    foreach(var pet in s.pets){
                        var rig=pet.Rig;
                        if(!(rig.Head.X> -60&&rig.Head.X<230&&rig.Head.Y> -45&&rig.Head.Y<160))throw new Exception($"Stress case {i} at {f}");
                    }
                }
                if(s.pets.Any(pet=>pet.Rig.Moving))throw new Exception("Did not settle");
                trials++;
            }
            Console.WriteLine($"Stress test: {trials} / 40 grabs settled");
        }
        static void Validate(Stage stage)
        {
            int fps=48;
            var log=new StringBuilder("time,case,material,headX,headY,footX,footY,area,contactError,step\n");
            double difference=0,peak=0,err=0;
            var last=new V[2][];
            double[] amin={2,2},amax={0,0};
            for(int f=0;f<fps*16;f++){
                double t=f/(double)fps;
                stage.Demo(t,1.0/fps,false);
                for(int i=0;i<2;i++){
                    var r=stage.pets[i].Rig;
                    var solver=r.Dynamics;
                    double residual=stage.Down?(solver.At(stage.Touch).XY-solver.Target.XY).Length:0;
                    err=Math.Max(err,residual);
                    var snap=new[]{r.Head,r.Spine,r.Neck,r.Pelvis}.Concat(r.Limbs.SelectMany(b=>b.Points)).ToArray();
                    double jump=f==0?0:snap.Zip(last[i],(a,b)=>(a-b).Length).Max();
                    if(snap.Any(p=>!(p.X> -37&&p.X<196&&p.Y> -29&&p.Y<208&&Math.Abs(p.Z)<120)))throw new Exception("Bounds at f="+f+" k="+i);
                    last[i]=snap;peak=Math.Max(peak,jump);
                    amin[i]=Math.Min(amin[i],solver.AreaRatio);amax[i]=Math.Max(amax[i],solver.AreaRatio);
                    log.AppendLine(FormattableString.Invariant($"{t:F3},{stage.Part},{i},{r.Head.X:F1},{r.Head.Y:F1},{r.Limbs[2].Tip.X:F1},{r.Limbs[2].Tip.Y:F1},{solver.AreaRatio:F3},{residual:F2},{jump:F2}"));
                }
                difference=Math.Max(difference,last[0].Zip(last[1],(a,b)=>(a-b).Length).Max());
                if(f%(fps*4)==fps*4-1){
                    Console.WriteLine($"Case {stage.Part}   peak displacement {peak:F1}   grip error {err:F2}   max difference {difference:F1}   area {amin[0]:F2}..{amax[0]:F2} / {amin[1]:F2}..{amax[1]:F2}");
                    if(stage.pets.Any(p=>p.Rig.Dynamics.Active))throw new Exception("Recovery");
                    if(peak>18||err>.1||difference<3)throw new Exception("Playback discontinuity or identical responses");
                    peak=difference=err=0;amin[0]=amin[1]=2;amax[0]=amax[1]=0;
                }
            }
            File.WriteAllText(@"build\measurements.csv",log.ToString());
            foreach(var p in stage.pets)Console.WriteLine($"Steps {p.Rig.Dynamics.Steps}, speed {p.Rig.Dynamics.MaxSpeed:F1}");
        }
    }
}

