using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Threading.Tasks;

namespace WeiWen
{
    internal static class ModelMenuSmoke
    {
        // Render the actual WPF popup controls, with synthetic values and no saved credentials.
        static void Save(FrameworkElement element,string name)
        {
            var frame=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),96,96,PixelFormats.Pbgra32);
            frame.Render(element);
            File.WriteAllBytes(@"build\"+name+".png",Render.Png(frame));
        }
        public static int Run()
        {
            var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            var panel=new SettingsPanel(new Preferences{Source=Mode.Cloud,Model="gpt-5.4-mini"});
            panel.Persist=_=>{};
            var window=new Window{
                Width=456,Height=740,WindowStartupLocation=WindowStartupLocation.CenterScreen,
                Title="微温 · 模型菜单自检",Content=panel,WindowStyle=WindowStyle.None,
                ShowInTaskbar=false,ShowActivated=false,ResizeMode=ResizeMode.NoResize,IsHitTestVisible=false
            };
            app.MainWindow=window;
            bool passed=false;
            window.Loaded+=async (sender,args)=>
            {
                try
                {
                    var box=panel.ModelBox;
                    box.IsDropDownOpen=true;
                    await Task.Delay(180);
                    var popup=(Popup)box.Template.FindName("PART_Popup",box);
                    var list=popup.Child as FrameworkElement;
                    if(!popup.IsOpen || list==null || list.ActualHeight<100)throw new Exception("Popup failed to open");
                    var first=box.ItemContainerGenerator.ContainerFromIndex(0) as FrameworkElement;
                    var pos=first.TranslatePoint(new Point(),list);
                    Save(list,"model-list");
                    if(pos.Y < -1 || pos.Y>list.ActualHeight-15)throw new Exception("First item not in view when older ID was previously saved");
                    Console.WriteLine("PASS  First row in view, "+box.Items[0]+", y="+pos.Y);
                    box.SelectedIndex=0;box.IsDropDownOpen=false;
                    await Task.Delay(75);
                    Save(panel,"model-selected");
                    if(!box.Text.Equals("gpt-6.3-astra")||!panel.ModelHint.Contains("6.3 Astra"))throw new Exception("Incorrect label after selection: "+panel.ModelHint);
                    Console.WriteLine("PASS  Editable field and hint update on selection");
                    passed=true;
                }
                catch(Exception e){Console.WriteLine(e.Message);}
                finally{window.Close();}
            };
            app.Run(window);
            return passed?0:1;
        }
    }
}
