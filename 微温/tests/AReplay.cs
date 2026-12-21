using System;
using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace WeiWen
{
    // Optional release check. Run against the unchanged standalone comparison
    // executable. No reference to it is linked into the desktop program.
    internal static partial class Checks
    {
        static void CompareA(string path,bool hang=false)
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
            object Read(object src,string field)=>src.GetType().GetField(field,flags).GetValue(src);
            double Num(object src,string field)=>(double)Read(src,field);
            V Vec(object src)=>new V(Num(src,"X"),Num(src,"Y"),Num(src,"Z"));
            int[] Pixels(object pet)
            {
                var img=(BitmapSource)Read(pet,"bitmap");
                var pixels=new int[img.PixelWidth*img.PixelHeight];
                img.CopyPixels(pixels,img.PixelWidth*4,0);
                return pixels;
            }
            var asm=Assembly.LoadFrom(Path.GetFullPath(path));
            var stage=Activator.CreateInstance(asm.GetType(hang?"WeiWen.Trial":"WeiWen.Stage",true),new object[]{190});
            var demo=stage.GetType().GetMethod("Demo");
            var pets=(Array)Read(stage,hang?"Pets":"pets");
            var original=pets.GetValue(hang?1:0);
            var model=Read(original,"Rig");
            var reference=Read(model,"Dynamics");
            var pet=new Thermal(190);var rig=pet.Rig;var sim=rig.Dynamics;
            if(!hang)
            {
                // Replay the original A before the hanging-pose change. Avoid
                // loading the unrelated B panel's native library.
                var second=Read(Read(pets.GetValue(1),"Rig"),"Dynamics");
                second.GetType().GetField("XPBD").SetValue(second,false);
                sim.NaturalHang=false;
            }
            int frames=hang?576:768;
            string label=hang?"Natural hang, right panel":"Original A";
            var p=Pose.At(0,hang?.46:.48,1);p.Look=p.Lift=0;pet.Frame(p,0);
            double maxError=0;int pixelDiff=0,rendered=0;
            void Diff(double error)=>maxError=Math.Max(maxError,Math.Abs(error));
            for(int f=0;f<frames;f++)
            {
                double time=f/48.0,dt=1.0/48;
                demo.Invoke(stage,new object[]{time,dt,true});
                int pin=(int)Read(reference,"Pin");
                if(pin>=0)
                {
                    if(!sim.Held)
                    {
                        var down=hang?(System.Windows.Point)Read(stage,"start"):Vec(Read(stage,"downPoint")).XY;
                        rig.Grab(pin>=4&&pin<24?(pin-4)/5:-1,down);
                        if(sim.Pin!=pin)throw new Exception($"Contact {pin} selected {sim.Pin}");
                    }
                    rig.Drag(hang?(System.Windows.Point)Read(stage,"Mouse"):Vec(Read(stage,"Cursor")).XY);
                }
                else rig.Release();
                var pose=hang?((Array)Read(stage,"Poses")).GetValue(1):Read(stage,"Pose");
                p.Time=time;p.Look=Num(pose,"Look");p.Blink=Num(pose,"Blink");
                pet.Frame(p,dt);
                var nodes=(Array)Read(reference,"x");
                for(int i=0;i<40;i++)Diff((Vec(nodes.GetValue(i))-sim.At(i)).Length);
                foreach(string name in new[]{"Head","Neck","Spine","Pelvis"})
                    Diff((Vec(Read(model,name))-Vec(Read(rig,name))).Length);
                for(int k=0;k<4;k++)
                {
                    var points=(Array)Read(((Array)Read(model,"Limbs")).GetValue(k),"Points");
                    for(int j=0;j<5;j++)Diff((Vec(points.GetValue(j))-rig.Limbs[k].Points[j]).Length);
                }
                foreach(string name in new[]{"FaceYaw","FacePitch","Roll","PeakAngle","Rx","Ry"})
                    Diff(Num(model,name)-Num(rig,name));
                foreach(string name in new[]{"Airborne","AreaRatio","Landing"})
                    Diff(Num(reference,name)-Num(sim,name));
                Diff((Vec(Read(reference,"Offset"))-sim.Offset).Length);
                rendered++;
                var a=Pixels(original);var b=Pixels(pet);int mismatch=0;
                for(int j=0;j<a.Length;j++)if(a[j]!=b[j])mismatch++;
                pixelDiff+=mismatch;
                if(mismatch>0)Report($"INFO frame {f}, different pixels {mismatch}");
                if(f%192==191)Report($"INFO  take {f/192+1}: 192 frames, max error {maxError:G8}");
            }
            Check(maxError<1e-8,$"{label}: {frames} frames of all 40 particles, output rig, orientation, lift, area and release");
            Check(pixelDiff==0,$"{label}: {rendered} rendered frames match pixel for pixel with identical pose inputs");
        }
    }
}
