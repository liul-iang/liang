using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyVersion(Mist.Desktop.ReleaseVersion)]
[assembly: AssemblyFileVersion(Mist.Desktop.ReleaseVersion)]

namespace Mist {
    internal class Studio {
        const string VersionSignal=@"Local\Mist.Wallpaper.Release."+Desktop.ReleaseVersion;
        readonly Setup setup;
        readonly string styleKey;
        internal Studio(Setup settings=null,string key="mist-wallpaper-v1") {
            setup=settings??new Setup();
            styleKey=key;
        }
        readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(6) };
        readonly SemaphoreSlim gate=new SemaphoreSlim(1);
        Forms.NotifyIcon tray;
        Theme saved;
        Editor editor;
        bool busy;
        int unconnected;
        string status="正在检查 ChatGPT";
        static EventWaitHandle show,launch;
        [STAThread]
        static void Main(string[] args) {
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            bool first;
            bool auto=args.Contains("--watch"), open=args.Contains("--launch");
            show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Mist.Wallpaper.Open");
            launch=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Mist.Wallpaper.Launch");
            using(var mutex=new Mutex(true,@"Local\Mist.Wallpaper.Main",out first)) {
                if(!first) {
                    EventWaitHandle current;
                    if(EventWaitHandle.TryOpenExisting(VersionSignal,out current)) {
                        using(current) {
                            if(open) launch.Set();
                            else if(!auto) show.Set();
                        }
                    } else if(!auto) {
                        MessageBox.Show("旧版 Mist 仍在运行。请先在托盘退出旧版助手，再打开新版。","Mist "+Desktop.ReleaseVersion);
                    }
                    return;
                }
                using(var version=new EventWaitHandle(false,EventResetMode.ManualReset,VersionSignal))
                try {
                    if(args.Contains("--enable-helper")) {
                        var settings=new Setup();
                        var theme=Theme.Load(settings.State)??Editor.DefaultTheme();
                        theme.Start=true;
                        settings.Save(theme,true);
                        return;
                    }
                    var studio=new Studio();
                    ThreadPool.RegisterWaitForSingleObject(show,(x,t)=>app.Dispatcher.BeginInvoke(new Action(studio.Show)),null,-1,false);
                    ThreadPool.RegisterWaitForSingleObject(launch,(x,t)=>app.Dispatcher.BeginInvoke(new Action(studio.Open)),null,-1,false);
                    app.Startup+=delegate {studio.Start(auto,open);};
                    app.Exit+=delegate {if(studio.tray!=null) studio.tray.Dispose();};
                    app.Run();
                } catch(Exception e) {MessageBox.Show(e.GetBaseException().Message,"Mist");}
            }
        }
        internal void Start(bool auto,bool open) {
            try {saved=Theme.Load(setup.State);}
            catch(Exception) {status="读取背景失败，请重新选择图片。";}
            if(auto && (saved==null || !saved.Start)) {Application.Current.Shutdown();return;}
            tray=new Forms.NotifyIcon { Icon=System.Drawing.Icon.ExtractAssociatedIcon(Setup.Binary),Text="Mist · ChatGPT 背景" };
            tray.DoubleClick+=delegate {Show();};
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("背景设置",null,delegate{Show();});
            menu.Items.Add("启动 ChatGPT",null,delegate{Open();});
            menu.Items.Add("还原并停用",null,delegate{Restore();});
            menu.Items.Add("退出助手（保留已保存背景）",null,delegate{
                if(trialTheme!=null || rollbackPending) RequestRollback(false,true);
                else if(!busy) Application.Current.Shutdown();
            });
            tray.ContextMenuStrip=menu;
            tray.Visible=saved!=null;
            timer.Tick+=delegate {if(!busy) {
                if(rollbackPending) FinishRestore();
                else if(trialTheme==null) Refresh();
            }};
            if(!auto && (!open || saved==null)) Show();
            if(saved!=null && (open || (auto && saved.OpenOnLogin && Desktop.FindPort()<0))) Open();
            if(saved!=null) timer.Start();
            Refresh();
        }
        internal Window SettingsWindow {get{return editor==null?null:editor.Window;}}
        internal string LastStatus {get{return status;}}
        internal void DisposeTray() {if(tray!=null) tray.Dispose();}
        void Show() {
            if(editor==null) {
                editor=new Editor(saved);
                editor.Window.Title="Mist "+Desktop.ReleaseVersion+"   /   夜航";
                UpdateControls();
                editor.Window.Closed+=delegate {
                    editor=null;
                    if(saved==null && !busy && !rollbackPending && trialTheme==null) Application.Current.Shutdown();
                };
                editor.Window.Closing+=(sender,e)=>{
                    if(trialTheme!=null || rollbackPending) {
                        e.Cancel=true;
                        RequestRollback(true,false);
                    } else if(busy || editor.Loading) e.Cancel=true;
                };
                editor.Get<Button>("Open").Click+=delegate {Open();};
                editor.Get<Button>("TryLive").Click+=delegate {
                    if(trialTheme!=null || rollbackPending) RequestRollback(false,false);
                    else BeginTrial();
                };
                editor.Get<Button>("Apply").Click+=delegate {Save();};
                editor.Get<Button>("Reset").Click+=delegate {Restore();};
                editor.Window.Show();
            }
            if(trialTheme==null || rollbackPending) editor.Status(status);
            editor.Window.WindowState=WindowState.Normal;
            editor.Window.Activate();
        }
        void Say(string text) {
            status=text;
            if(editor!=null) editor.Status(text);
            tray.Text="Mist · "+text.Substring(0,Math.Min(50,text.Length));
            if(!text.StartsWith("未连接")) unconnected=0;
            else if(++unconnected==3 && tray.Visible && editor==null)
                tray.ShowBalloonTip(7000,"Mist · 暂未连接","请保存工作并完全退出 ChatGPT，从开始菜单的 ChatGPT (Mist) 重新打开。",Forms.ToolTipIcon.Info);
        }
        void Open() {
            if(busy || (trialTheme!=null && !rollbackPending)) return;
            try {Desktop.Launch(); Say("正在启动 ChatGPT"); timer.Start();}
            catch(Exception e) {Show();Say(e.Message);}
        }
        async void Refresh() {
            if(!gate.Wait(0)) return;
            try {
                var active=saved;
                if(active!=null) Say(await Task.Run(()=>Desktop.Sync(active,styleKey)));
                else {
                    var port=await Task.Run(()=>Desktop.FindPort());
                    Say(port>0?"已连接 ChatGPT · 尚未应用":port==0?"请完全退出 ChatGPT，再从这里启动":"等待启动 ChatGPT");
                    if(port>0) timer.Stop();
                }
            } catch(Exception e) { Say("等待重连 · "+e.GetBaseException().Message); }
            finally {gate.Release();}
        }
        Theme trialTheme;
        bool rollbackPending, disablingPending, closeAfterRollback, quitAfterRollback;
        string trialFallback;
        void UpdateControls() {
            if(editor==null) return;
            bool edit=trialTheme==null && !rollbackPending;
            editor.Get<Grid>("Canvas").IsEnabled=!busy;
            editor.Get<Border>("EditPanel").IsEnabled=edit;
            editor.Get<Grid>("Preview").IsEnabled=edit;
            editor.Get<Grid>("ZoomControls").IsEnabled=edit;
            editor.Get<DockPanel>("ImageControls").IsEnabled=edit;
            editor.Get<StackPanel>("StartupControls").IsEnabled=edit;
            editor.Get<StackPanel>("PreviewOptions").IsEnabled=edit;
            editor.Get<Button>("Light").IsEnabled=edit;
            editor.Get<Button>("Open").IsEnabled=edit || rollbackPending;
            editor.Get<Button>("Apply").IsEnabled=!rollbackPending;
            editor.Get<Button>("Reset").IsEnabled=edit;
            editor.Window.AllowDrop=edit && !busy;
            editor.Get<Button>("TryLive").Content=rollbackPending?(disablingPending?"重试还原":"重试取消"):trialTheme!=null?"取消试用":"试用";
        }
        void Lock(bool value) {
            busy=value;
            UpdateControls();
        }
        void RequestRollback(bool close,bool quit) {
            rollbackPending=true;
            closeAfterRollback|=close;
            quitAfterRollback|=quit;
            timer.Start();
            if(editor!=null) editor.StopMirror();
            UpdateControls();
            if(!busy) FinishRestore();
        }
        async void BeginTrial() {
            if(busy || editor==null || editor.Loading || rollbackPending || trialTheme!=null)return;
            var next=editor.Read();
            if(next.Picture==null || (next.Mode==1 && next.Panel==null)){
                Say("请先选择图片");
                return;
            }
            trialTheme=next;
            trialFallback=null;
            Lock(true);
            await gate.WaitAsync();
            try {
                Say("正在试用，未保存");
                var result=await Task.Run(()=>{
                    bool confirmed;
                    var message=Desktop.Sync(next,styleKey,out confirmed);
                    return Tuple.Create(message,confirmed);
                });
                var msg=result.Item1;
                if(!rollbackPending && (msg.StartsWith("已应用",StringComparison.Ordinal) ||
                    msg.StartsWith("已尝试应用到多个窗口",StringComparison.Ordinal) ||
                    msg.StartsWith("正在加载",StringComparison.Ordinal) ||
                    msg.StartsWith("窗口不可见",StringComparison.Ordinal) ||
                    msg.StartsWith("背景脚本已加载",StringComparison.Ordinal))) {
                    bool live=result.Item2 && msg.StartsWith("已应用样式 · 1 个窗口",StringComparison.Ordinal) && editor.StartMirror(delegate {
                        if(trialTheme!=null && !rollbackPending) Say("实窗已不可用 · 当前显示示意图 · 试用未保存");
                    });
                    Say((live?"实窗 · 试用中，未保存 · ":"未显示实窗，当前为布局示意 · ")+msg);
                } else if(!rollbackPending) {
                    trialFallback="未能开始试用 · "+msg;
                    RequestRollback(false,false);
                }
            } catch(Exception e) {
                trialFallback="未能完成试用 · "+e.GetBaseException().Message;
                RequestRollback(false,false);
            } finally {gate.Release();Lock(false);}
            if(rollbackPending) FinishRestore();
        }
        async void FinishRestore() {
            if(busy || !rollbackPending) return;
            Lock(true);
            await gate.WaitAsync();
            bool confirmed=false;
            string message;
            try {
                Say(disablingPending?"正在清除客户端中残留的 Mist 样式":"正在取消试用，核对原样式");
                var original=saved;
                var result=await Task.Run(()=>{
                    bool restored;
                    var state=Desktop.Sync(original,styleKey,out restored);
                    return Tuple.Create(state,restored);
                });
                confirmed=result.Item2;
                message=result.Item1;
            } catch(Exception e) {
                message=e.GetBaseException().Message;
            } finally {gate.Release();}
            if(!confirmed) {
                Say((disablingPending?"本地配置已移除，尚未确认客户端已清除 · 将重试 · ":"尚未确认恢复 · 将重试 · ")+message);
                timer.Start();
                Lock(false);
                return;
            }
            rollbackPending=false;
            trialTheme=null;
            if(saved==null) timer.Stop();
            if(editor!=null) editor.StopMirror();
            Say(disablingPending?"已还原并停用 · "+message:trialFallback==null?"已取消试用 · "+message:trialFallback+" · 已恢复原状态");
            disablingPending=false;
            trialFallback=null;
            bool close=closeAfterRollback,quit=quitAfterRollback;
            closeAfterRollback=quitAfterRollback=false;
            Lock(false);
            QueueAfterRollback(close,quit);
        }
        void QueueAfterRollback(bool close,bool quit) {
            if(quit) Application.Current.Dispatcher.BeginInvoke(new Action(()=>Application.Current.Shutdown()));
            else if(close && editor!=null) {
                var window=editor.Window;
                window.Dispatcher.BeginInvoke(new Action(()=>window.Close()));
            }
        }
        async void Save() {
            if(busy || editor==null || editor.Loading || rollbackPending) return;
            var t=trialTheme??editor.Read();
            if(t.Picture==null || (t.Mode==1 && t.Panel==null)) {Say("请先选择所需的背景图。");return;}
            Lock(true);
            await gate.WaitAsync();
            try {
                Say("正在保存");
                await Task.Run(()=>setup.Save(t));
                saved=t;
                trialTheme=null;
                editor.StopMirror();
                tray.Visible=true;
                timer.Start();
                Say("已保存 · 正在连接");
                Say(await Task.Run(()=>Desktop.Sync(t,styleKey)));
            } catch(Exception e) { Say((saved==t?"已保存，等待重连 · ":"保存失败 · ")+e.GetBaseException().Message); }
            finally {gate.Release();Lock(false);}
        }
        async void Restore() {
            if(busy || trialTheme!=null || rollbackPending || (editor!=null && editor.Loading) || MessageBox.Show("移除 Mist 的背景、图片副本、快捷方式和登录启动项？原图和其他皮肤会保留。","还原并停用",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes) return;
            Lock(true);
            await gate.WaitAsync();
            try {
                setup.Remove();
                saved=null;
                rollbackPending=disablingPending=true;
                tray.Visible=false;
                timer.Start();
                Show();
                editor.StopMirror();
                editor.Reset();
            } catch(Exception e) {
                Say((disablingPending?"本地配置已移除，客户端清除待确认 · ":"本地配置移除出错 · ")+e.GetBaseException().Message);
            } finally {gate.Release();Lock(false);}
            if(disablingPending) FinishRestore();
        }
    }
}
