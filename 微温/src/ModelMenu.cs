using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static WeiWen.Ink;

namespace WeiWen
{
    internal sealed partial class SettingsPanel
    {
        readonly TextBlock modelNote=Txt("",12,C("675E7C"));
        readonly Button reloadModels=Btn("刷新模型");
        readonly Button restoreModels=Btn("预设");
        CancellationTokenSource listingRequest;
        bool rewritingList,usingRemote;
        internal Func<Preferences,CancellationToken,Task<string[]>> FetchModels=(cfg,ct)=>new OpenAiReader().ListModelsAsync(cfg,ct);
        internal Button ReloadButton=>reloadModels;
        internal Button PresetButton=>restoreModels;
        internal string ModelHint=>modelNote.Text;

        FrameworkElement ModelHeader()
        {
            var row=new DockPanel();
            foreach(var btn in new[]{reloadModels,restoreModels})
            {
                btn.FontSize=12;btn.Height=26;btn.Width=btn==reloadModels?71:43;
                btn.Foreground=B("694F99");
                btn.Background=btn==reloadModels?B("F1ECFB"):Brushes.Transparent;
                DockPanel.SetDock(btn,Dock.Right);row.Children.Add(btn);
            }
            row.Children.Add(Txt("模型",12.4,Hint));
            reloadModels.ToolTip="用你填写的密钥向当前接口查询模型列表。不发送屏幕内容。";
            restoreModels.ToolTip="恢复内置列表，保留当前输入的模型名称。";
            restoreModels.Visibility=Visibility.Collapsed;
            reloadModels.Click+=(s,e)=>LoadCatalog();
            restoreModels.Click+=(s,e)=>RestorePresets(true);
            model.Loaded+=(s,e)=>{
                if(model.Template.FindName("PART_Popup",model) is System.Windows.Controls.Primitives.Popup menu)
                    menu.PopupAnimation=System.Windows.Controls.Primitives.PopupAnimation.Fade;
            };
            model.DropDownOpened+=(s,e)=>Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>
            {
                if(model.IsDropDownOpen && model.Items.Count>0)
                    (model.ItemContainerGenerator.ContainerFromIndex(0) as FrameworkElement)?.BringIntoView();
            }));
            return row;
        }
        void SetMenu(string[] entries,bool remote)
        {
            string selected=model.Text;
            rewritingList=true;
            try
            {
                model.ItemsSource=entries;
                model.SelectedIndex=Array.IndexOf(entries,selected);
                model.Text=selected;
                usingRemote=remote;
                Reveal(restoreModels,remote);
            }
            finally{rewritingList=false;}
            Refresh();
        }
        void RestorePresets(bool show)
        {
            CancelListing();
            if(usingRemote)SetMenu(OpenAiReader.Presets,false);
            if(show)
            {
                Report("已恢复内置列表，当前模型保持不变。");
                OpenList();
            }
        }
        void OpenList()
        {
            var window=Window.GetWindow(this);
            if(window!=null && window.IsActive && IsVisible)model.IsDropDownOpen=true;
        }
        void CancelListing()
        {
            var request=listingRequest;listingRequest=null;request?.Cancel();
            reloadModels.IsEnabled=true;reloadModels.Content="刷新模型";
        }
        async void LoadCatalog()
        {
            CancelTest();CancelListing();
            using(var request=new CancellationTokenSource())
            {
                listingRequest=request;
                try
                {
                    var cfg=Read(true,true);
                    reloadModels.IsEnabled=false;reloadModels.Content="获取中…";
                    Report("正在向 "+cfg.Name+" 查询模型列表…");
                    var entries=await FetchModels(cfg,request.Token);
                    if(request.IsCancellationRequested||listingRequest!=request)return;
                    SetMenu(entries,true);
                    var found=entries.Contains(model.Text,StringComparer.OrdinalIgnoreCase);
                    Report("接口返回 "+entries.Length+" 个候选。"+(found?"请确认模型支持共读。":"当前型号未列出，请从下拉框选择。"));
                    OpenList();
                }
                catch(StudyException ex){if(!request.IsCancellationRequested)Report(ex.Message,true);}
                catch(Exception){if(!request.IsCancellationRequested)Report("无法获取列表，原选择已保留。可手动输入模型名。",true);}
                finally
                {
                    if(listingRequest==request)
                    {
                        listingRequest=null;reloadModels.IsEnabled=true;reloadModels.Content="刷新模型";
                    }
                }
            }
        }
    }
}
