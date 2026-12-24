using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using System.Reflection;
using System.IO;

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
        Forms.ToolStripMenuItem pauseItem;
        bool paused;
        Theme saved;
        Editor editor;
        bool busy;
        int unconnected;
        string status="正在检查 ChatGPT";
        static EventWaitHandle show,launch,enableHelper;
        [STAThread]
        static void Main(string[] args) {
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            // Last-resort guard: log and keep the tray alive instead of an
            // async-void/dispatcher exception killing the process silently.
            app.DispatcherUnhandledException+=(sender,e)=>{
                Log.Error("dispatcher",e.Exception);
                e.Handled=true;
            };
            bool first;
            bool auto=args.Contains("--watch"), open=args.Contains("--launch");
            show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Mist.Wallpaper.Open");
            launch=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Mist.Wallpaper.Launch");
            enableHelper=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Mist.Wallpaper.EnableHelper");
            using(var mutex=new Mutex(true,@"Local\Mist.Wallpaper.Main",out first)) {
                if(!first) {
                    EventWaitHandle current;
                    if(EventWaitHandle.TryOpenExisting(VersionSignal,out current)) {
                        using(current) {
                            if(args.Contains("--enable-helper")) enableHelper.Set();
                            else if(open) launch.Set();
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
                    ThreadPool.RegisterWaitForSingleObject(enableHelper,(x,t)=>app.Dispatcher.BeginInvoke(new Action(studio.EnableHelper)),null,-1,false);
                    app.Startup+=delegate {studio.Start(auto,open);};
                    app.Exit+=delegate {studio.DisposeTray();};
                    app.Run();
                } catch(Exception e) {MessageBox.Show(e.GetBaseException().Message,"Mist");}
            }
        }
        internal void Start(bool auto,bool open) {
            try {
                saved=Theme.Load(setup.State);
                if(Theme.LoadRecovered) status="配置损坏，已从备份恢复（损坏文件保留为 theme.json.corrupt）";
            }
            catch(Exception) {status="读取背景失败，请重新选择图片。";}
            if(auto && (saved==null || !saved.Start)) {Application.Current.Shutdown();return;}
            paused=Prefs.Load(setup.Folder).Paused;
            var trayIcon=System.Drawing.Icon.ExtractAssociatedIcon(Setup.Binary);
            tray=new Forms.NotifyIcon { Icon=trayIcon,Text="Mist · ChatGPT 背景" };
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e){
                if(e.Button==Forms.MouseButtons.Left) Show();
            };
            var menu=new Forms.ContextMenuStrip();
            var statusItem=new Forms.ToolStripMenuItem("Mist · "+status) {Enabled=false};
            menu.Opening+=delegate { statusItem.Text="Mist · "+status; };
            menu.Items.Add(statusItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("背景设置",null,delegate{Show();});
            var templateMenu=new Forms.ToolStripMenuItem("高级模板");
            foreach(var template in Templates.BuiltIn) {
                var captured=template;
                templateMenu.DropDownItems.Add(captured.Name.Replace("&","&&")+" · "+captured.Scene.Replace("&","&&"),null,delegate{ApplyTrayTemplate(captured);});
            }
            templateMenu.DropDownOpening+=delegate {
                // Rebuild so custom templates saved in the editor appear too.
                foreach(Forms.ToolStripItem old in templateMenu.DropDownItems) old.Dispose();
                templateMenu.DropDownItems.Clear();
                foreach(var template in Templates.BuiltIn) {
                    var captured=template;
                    var item=new Forms.ToolStripMenuItem(captured.Name.Replace("&","&&")+" · "+captured.Scene.Replace("&","&&"),null,
                        delegate{ApplyTrayTemplate(captured);});
                    item.Checked=saved!=null && captured.Matches(saved);
                    templateMenu.DropDownItems.Add(item);
                }
                var custom=Prefs.Load(setup.Folder).Custom;
                if(custom.Count>0) {
                    templateMenu.DropDownItems.Add(new Forms.ToolStripSeparator());
                    foreach(var template in custom) {
                        var captured=template;
                        var item=new Forms.ToolStripMenuItem(captured.Name.Replace("&","&&")+"（自定义）",null,
                            delegate{ApplyTrayTemplate(captured);});
                        item.Checked=saved!=null && captured.Matches(saved);
                        templateMenu.DropDownItems.Add(item);
                    }
                }
            };
            menu.Items.Add(templateMenu);
            menu.Items.Add("随机换一套模板",null,delegate{
                var pool=new System.Collections.Generic.List<Template>();
                foreach(var t in Templates.BuiltIn)
                    if(saved==null || !t.Matches(saved)) pool.Add(t);
                foreach(var t in Prefs.Load(setup.Folder).Custom)
                    if(saved==null || !t.Matches(saved)) pool.Add(t);
                if(pool.Count>0) ApplyTrayTemplate(Templates.PickRandom(pool));
            });
            pauseItem=new Forms.ToolStripMenuItem(paused?"恢复背景":"暂停背景（保留配置）",null,delegate{TogglePause();});
            menu.Items.Add(pauseItem);
            menu.Items.Add("启动 ChatGPT",null,delegate{Open();});
            menu.Items.Add("还原并停用",null,delegate{Restore();});
            menu.Items.Add("退出助手（保留已保存背景）",null,delegate{
                if((trialTheme!=null || rollbackPending) && !forceCloseAllowed) RequestRollback(false,true);
                else if(!busy) Application.Current.Shutdown();
            });
            tray.BalloonTipClicked+=delegate {Show();};
            tray.ContextMenuStrip=menu;
            tray.Visible=saved!=null;
            timer.Tick+=delegate {if(!busy) {
                if(rollbackPending) FinishRestore();
                else if(trialTheme==null) Refresh();
            }};
            if(!auto && (!open || saved==null)) Show();
            if(saved!=null && (open || (auto && saved.OpenOnLogin && Desktop.FindPort()<0))) Open();
            timer.Start();
            Refresh();
        }
        internal Window SettingsWindow {get{return editor==null?null:editor.Window;}}
        internal string LastStatus {get{return status;}}
        internal void DisposeTray() {
            if(tray!=null) {
                var icon=tray.Icon; var menu=tray.ContextMenuStrip;
                tray.Visible=false; tray.Dispose(); tray=null;
                if(menu!=null) menu.Dispose();
                if(icon!=null) icon.Dispose();
            }
        }
        async void EnableHelper() {
            if(busy || trialTheme!=null || rollbackPending) {
                Say("正在处理其他操作，稍后再启用登录启动助手");
                if(tray!=null && tray.Visible)
                    tray.ShowBalloonTip(5000,"Mist","正在处理其他操作，稍后再启用登录启动助手。",Forms.ToolTipIcon.Info);
                return;
            }
            if(editor!=null) {
                Show();
                Say("设置窗口已打开，请勾选「登录 Windows 后自动恢复背景」并保存");
                return;
            }
            Lock(true);
            bool acquired=false;
            try {
                await gate.WaitAsync(); acquired=true;
                if(rollbackPending || editor!=null) { Say("状态已变化，请在设置窗口启用登录启动"); return; }
                var next=(saved??Theme.Load(setup.State)??Editor.DefaultTheme()).Clone();
                next.Start=true;
                await Task.Run(()=>setup.Save(next,true));
                saved=next;
                if(tray!=null) tray.Visible=true;
                timer.Start();
                Say("已启用登录启动助手");
                Refresh();
            } catch(Exception e) { Say("启用助手失败 · "+e.GetBaseException().Message); }
            finally { if(acquired)gate.Release(); Lock(false); }
        }
        void Show() {
            if(editor==null && busy) { Say("正在处理，请稍后再打开设置"); return; }
            if(editor==null) {
                editor=new Editor(saved);
                editor.Window.Title="Mist "+Desktop.ReleaseVersion+"   /   夜航";
                UpdateControls();
                editor.Window.Closed+=delegate {
                    bool hint=saved!=null && tray!=null && tray.Visible && editor.MarkTrayHintShown();
                    editor=null;
                    if(hint)
                        tray.ShowBalloonTip(5000,"Mist 仍在托盘运行",
                            paused?"背景已暂停（配置保留）；单击托盘图标可重新打开设置。"
                                  :"背景继续生效；单击托盘图标可重新打开设置。",Forms.ToolTipIcon.Info);
                    if(saved==null && !busy && !rollbackPending && trialTheme==null) Application.Current.Shutdown();
                };
                editor.Window.Closing+=(sender,e)=>{
                    if((trialTheme!=null || rollbackPending) && !forceCloseAllowed) {
                        e.Cancel=true;
                        RequestRollback(true,false);
                    } else if(busy || editor.Loading) e.Cancel=true;
                    else if(editor.FlushAndDirty()) {
                        var choice=MessageBox.Show(editor.Window,
                            "设置有未保存的修改。保存并应用后关闭吗？\n\n是：保存并关闭　否：放弃修改并关闭　取消：继续编辑",
                            "Mist",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
                        if(choice==MessageBoxResult.Cancel) e.Cancel=true;
                        else if(choice==MessageBoxResult.Yes) { e.Cancel=true; SaveThenClose(); }
                        else editor.ClearDraft(); // explicit discard: draft must not resurrect
                    }
                };
                editor.Get<Button>("Open").Click+=delegate {Open();};
                editor.Get<Button>("TryLive").Click+=delegate {
                    if(trialTheme!=null || rollbackPending) RequestRollback(false,false);
                    else BeginTrial();
                };
                editor.Get<Button>("Apply").Click+=delegate {Save();};
                editor.ApplyRequested=delegate {Save();};
                editor.Changed=delegate { QueueTrialUpdate(); };
                editor.TryRequested=delegate {
                    if(trialTheme!=null || rollbackPending) RequestRollback(false,false);
                    else BeginTrial();
                };
                editor.PauseRequested=delegate { TogglePause(); };
                editor.CancelTrialRequested=delegate {
                    if(trialTheme==null || rollbackPending) return false;
                    RequestRollback(false,false);
                    return true;
                };
                editor.Get<Button>("Reset").Click+=delegate {Restore();};
                editor.SetPaused(paused);
                editor.Window.Show();
            }
            if(trialTheme==null || rollbackPending) editor.PollStatus(status);
            if(editor.Window.WindowState==WindowState.Minimized)
                editor.Window.WindowState=WindowState.Normal;
            editor.Window.Activate();
        }
        void ClearPaused() { ClearPaused(true); }
        void ClearPaused(bool persist) {
            if(!paused) return;
            paused=false;
            if(pauseItem!=null) pauseItem.Text="暂停背景（保留配置）";
            if(editor!=null) editor.SetPaused(false,persist);
            else if(persist) { var p=Prefs.Load(setup.Folder); if(!p.LoadFailed){p.Paused=false; p.Save(setup.Folder);} }
        }
        async void ApplyTrayTemplate(Template template) {
            if(busy || trialTheme!=null || rollbackPending) { Show(); Say("当前状态不能切换模板，请先完成试用或等待恢复"); return; }
            if(saved==null) { Show(); Say("请先选择图片并保存，再从托盘切换模板"); return; }
            if(editor!=null) {
                Show();
                Say("设置窗口已打开，请在「模板」页应用「"+template.Name+"」，避免覆盖未保存修改");
                return;
            }
            var next=saved.Clone();
            template.ApplyTo(next);
            Lock(true);
            bool acquired=false;
            bool persisted=false;
            try {
                await gate.WaitAsync(); acquired=true;
                if(editor!=null) { Show(); Say("设置窗口已打开，请在「模板」页应用「"+template.Name+"」，避免覆盖未保存修改"); return; }
                await Task.Run(()=>setup.Save(next));
                saved=next; persisted=true;
                var trayPrefs=Prefs.Load(setup.Folder);
                if(!trayPrefs.LoadFailed) {
                    trayPrefs.PreviewLight=template.Light; trayPrefs.Save(setup.Folder);
                }
                timer.Start();
                if(paused) {
                    await Task.Run(()=>Desktop.Sync(null,styleKey));
                    Say("已切换模板「"+template.Name+"」· 背景仍暂停，恢复后生效 · 预览"+(template.Light?"浅色":"深色")+"，实际明暗跟随客户端");
                } else
                    Say("已切换模板「"+template.Name+"」· 预览"+(template.Light?"浅色":"深色")+"，实际明暗跟随客户端 · "+await Task.Run(()=>Desktop.Sync(next,styleKey)));
            } catch(Exception e) {
                Say((persisted?"模板已保存，等待连接 · ":"切换模板失败 · ")+e.GetBaseException().Message);
            } finally { if(acquired)gate.Release(); Lock(false); }
        }
        string lastLoggedStatus;
        void Say(string text) { Say(text,false); }
        void SayPoll(string text) { Say(text,true); }
        void Say(string text,bool poll) {
            if(text==null) text="";
            if(text!=lastLoggedStatus) { lastLoggedStatus=text; Log.Write(text); }
            status=text;
            if(editor!=null) { if(poll) editor.PollStatus(text); else editor.Status(text); }
            if(tray!=null) tray.Text="Mist · "+text.Substring(0,Math.Min(50,text.Length));
            if(!text.StartsWith("未连接")) unconnected=0;
            else if(++unconnected==3 && tray!=null && tray.Visible && editor==null)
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
                var active=paused?null:saved;
                if(paused) {
                    // Re-clear each round so a client restart while paused
                    // does not resurrect the wallpaper in new windows.
                    var cleared=await Task.Run(()=>Desktop.Sync(null,styleKey));
                    timer.Interval=TimeSpan.FromSeconds(30);
                    SayPoll(cleared.StartsWith("已移除")||cleared.StartsWith("客户端已退出")
                        ? "已暂停背景（配置保留，点「恢复背景」重新显示）"
                        : "已记录暂停，等待连接确认清除 · "+cleared);
                }
                else if(active!=null) {
                    var result=await Task.Run(()=>Desktop.Sync(active,styleKey))??"";
                    SayPoll(result);
                    bool steady=result.StartsWith("已应用",StringComparison.Ordinal);
                    timer.Interval=TimeSpan.FromSeconds(steady?30:6);
                }
                else {
                    timer.Interval=TimeSpan.FromSeconds(6);
                    var port=await Task.Run(()=>Desktop.FindPort());
                    SayPoll(port>0?"已连接 ChatGPT · 未应用背景":port==0?"请完全退出 ChatGPT，再从这里启动":"等待启动 ChatGPT");
                    // Keep the 6 s timer running so a later disconnect is
                    // noticed instead of leaving a stale "connected" status.
                }
            } catch(Exception e) { SayPoll("等待重连 · "+e.GetBaseException().Message); }
            finally {gate.Release();}
        }
        Theme trialTheme;
        bool rollbackPending, disablingPending, closeAfterRollback, quitAfterRollback;
        int rollbackAttempts;
        bool forceCloseAllowed;
        string trialFallback;
        void UpdateControls() {
            if(editor==null) return;
            bool edit=!rollbackPending && !busy;
            editor.Get<Grid>("Canvas").IsEnabled=!busy;
            editor.Get<Border>("EditPanel").IsEnabled=edit;
            editor.Get<Grid>("Preview").IsEnabled=edit;
            editor.Get<Grid>("ZoomControls").IsEnabled=edit;
            editor.Get<DockPanel>("ImageControls").IsEnabled=edit;
            editor.Get<StackPanel>("StartupControls").IsEnabled=edit;
            editor.Get<StackPanel>("PreviewOptions").IsEnabled=edit;
            editor.Get<Button>("Light").IsEnabled=edit;
            editor.Get<Button>("Open").IsEnabled=edit || rollbackPending;
            editor.Get<Button>("Apply").IsEnabled=!rollbackPending && !busy;
            editor.Get<Button>("Reset").IsEnabled=trialTheme==null && !rollbackPending && !busy;
            editor.Get<Button>("TryLive").IsEnabled=!busy || rollbackPending;
            editor.Get<Button>("PauseToggle").IsEnabled=trialTheme==null && !rollbackPending && !busy;
            editor.Window.AllowDrop=edit && !busy;
            editor.EditingLocked=!edit || busy;
            editor.Get<Button>("TryLive").Content=rollbackPending?(disablingPending?"重试还原":"重试取消"):trialTheme!=null?"取消试用":"试用";
        }
        void Lock(bool value) {
            busy=value;
            if(editor!=null)
                editor.Window.Cursor=value?System.Windows.Input.Cursors.Wait:null;
            UpdateControls();
        }
        void RequestRollback(bool close,bool quit) {
            rollbackPending=true;
            timer.Interval=TimeSpan.FromSeconds(6);
            closeAfterRollback|=close;
            quitAfterRollback|=quit;
            timer.Start();
            if(editor!=null) editor.StopMirror();
            UpdateControls();
            if(!busy) FinishRestore();
        }
        DispatcherTimer trialTimer;
        void QueueTrialUpdate() {
            if(trialTheme==null || rollbackPending || busy) return;
            if(trialTimer==null) {
                trialTimer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(150)};
                trialTimer.Tick+=delegate { trialTimer.Stop(); UpdateTrial(); };
            }
            trialTimer.Stop(); trialTimer.Start();
        }
        int trialSequence;
        async void UpdateTrial() {
            if(busy || editor==null || trialTheme==null || rollbackPending) return;
            Theme next;
            try { next=editor.Read(); } catch(Exception) { return; }
            if(next.Picture==null) return;
            trialTheme=next;
            int sequence=++trialSequence;
            bool acquired=false;
            try {
                await gate.WaitAsync(); acquired=true;
                if(trialTheme==null || rollbackPending) return;
                if(sequence!=trialSequence) return; // a newer edit superseded us
                var message=await Task.Run(()=>Desktop.Sync(next,styleKey));
                if(trialTheme!=null && !rollbackPending)
                    Say("试用中，未保存 · 边改边看 · "+message);
            } catch(Exception e) {
                if(trialTheme!=null && !rollbackPending)
                    Say("试用更新失败 · "+e.GetBaseException().Message);
            } finally { if(acquired)gate.Release(); }
        }
        async void BeginTrial() {
            if(paused) { Say("背景已暂停，请先点「恢复背景」再试用"); return; }
            if(busy || editor==null || editor.Loading || rollbackPending || trialTheme!=null)return;
            Theme next;
            try { next=editor.Read(); }
            catch(Exception e) { Say("读取设置失败 · "+e.GetBaseException().Message); return; }
            if(next.Picture==null || (next.Mode==1 && next.Panel==null)){
                Say("请先选择图片");
                return;
            }
            trialTheme=next;
            trialFallback=null;
            Lock(true);
            bool acquired=false;
            try {
                await gate.WaitAsync(); acquired=true;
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
            } finally {if(acquired)gate.Release();Lock(false);}
            if(rollbackPending) FinishRestore();
        }
        async void FinishRestore() {
            if(busy || !rollbackPending) return;
            Lock(true);
            bool acquired=false;
            bool confirmed=false;
            string message;
            try {
                await gate.WaitAsync(); acquired=true;
                Say(disablingPending?"正在清除客户端中残留的 Mist 样式":"正在取消试用，核对原样式");
                var original=paused?null:saved;
                var result=await Task.Run(()=>{
                    bool restored;
                    var state=Desktop.Sync(original,styleKey,out restored);
                    return Tuple.Create(state,restored);
                });
                confirmed=result.Item2;
                message=result.Item1;
            } catch(Exception e) {
                message=e.GetBaseException().Message;
            } finally {if(acquired)gate.Release();}
            if(!confirmed) {
                // Never trap the user: after ~30 s of retries, allow force close.
                if(++rollbackAttempts>=5) forceCloseAllowed=true;
                Say((disablingPending?"本地配置已移除，尚未确认客户端已清除 · ":"尚未确认恢复 · ")+
                    (forceCloseAllowed?"再次点击关闭可强制退出 · ":"将重试 · ")+message);
                timer.Start();
                Lock(false);
                return;
            }
            rollbackAttempts=0; forceCloseAllowed=false;
            rollbackPending=false;
            trialTheme=null;
            timer.Start();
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
            Theme t;
            try { t=editor.Read(); } // latest editor state, incl. live trial edits
            catch(Exception e) { Say("读取设置失败 · "+e.GetBaseException().Message); return; }
            if(t.Picture==null || (t.Mode==1 && t.Panel==null)) {Say("请先选择所需的背景图。");return;}
            if(editor!=null && !editor.SaveExplained) {
                var answer=MessageBox.Show(editor.Window,
                    "首次保存说明\n\n保存会把 Mist 复制到 %LOCALAPPDATA%\\MistWallpaper，"+
                    "创建开始菜单「ChatGPT (Mist)」快捷方式，并按你的勾选设置登录启动。"+
                    "「还原并停用」可全部移除（并自动备份）。\n\n继续保存吗？",
                    "Mist",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No);
                if(answer!=MessageBoxResult.Yes) { Say("已取消保存，未做任何更改"); return; }
            }
            Lock(true);
            bool acquired=false;
            try {
                await gate.WaitAsync(); acquired=true;
                // A rollback requested while queued must win over this save.
                if(rollbackPending) return;
                Say("正在保存");
                await Task.Run(()=>setup.Save(t));
                saved=t;
                if(editor!=null && !editor.SaveExplained) editor.MarkSaveExplained();
                trialTheme=null;
                if(editor!=null) { editor.MarkSaved(); editor.StopMirror(); }
                tray.Visible=true;
                timer.Start();
                if(paused) {
                    await Task.Run(()=>Desktop.Sync(null,styleKey));
                    Say("已保存 · 背景仍暂停，点「恢复背景」后生效");
                } else {
                    Say("已保存 · 正在连接");
                    Say(await Task.Run(()=>Desktop.Sync(t,styleKey)));
                }
            } catch(Exception e) { Say((saved==t?"已保存，等待重连 · ":"保存失败 · ")+e.GetBaseException().Message); }
            finally {if(acquired)gate.Release();Lock(false);}
            if(rollbackPending) FinishRestore();
        }
        async void SaveThenClose() {
            Save();
            // Wait for the save (and any rollback) to settle, then close.
            for(int i=0;i<100 && (busy || rollbackPending);i++)
                await Task.Delay(200);
            if(editor!=null && !editor.Dirty) editor.Window.Close();
            else if(editor!=null) Say("保存未完成，窗口保持打开");
        }
        async void TogglePause() {
            if(busy || trialTheme!=null || rollbackPending) { Say("当前状态不能暂停/恢复，请先完成试用或等待恢复"); return; }
            if(saved==null && !paused) { Say("尚未保存背景，无需暂停"); return; }
            paused=!paused;
            if(pauseItem!=null) pauseItem.Text=paused?"恢复背景":"暂停背景（保留配置）";
            if(editor!=null) editor.SetPaused(paused,true);
            else { var p=Prefs.Load(setup.Folder); if(!p.LoadFailed){p.Paused=paused; p.Save(setup.Folder);} }
            Lock(true);
            bool acquired=false;
            try {
                await gate.WaitAsync(); acquired=true;
                Say(paused?"正在暂停背景（配置保留）":"正在恢复背景");
                var result=await Task.Run(()=>Desktop.Sync(paused?null:saved,styleKey));
                Say(paused?"已暂停背景（配置保留）· "+result:result);
            } catch(Exception e) { Say("暂停/恢复失败 · "+e.GetBaseException().Message); }
            finally { if(acquired)gate.Release(); Lock(false); }
        }
        async void Restore() {
            if(busy || trialTheme!=null || rollbackPending || (editor!=null && editor.Loading) || MessageBox.Show("移除 Mist 的背景、图片副本、快捷方式和登录启动项？原图和其他皮肤会保留。\n\n还原前会自动保存一份完整备份到数据文件夹，可在「模板」页「恢复还原前备份」找回（保留最近 3 份）。","还原并停用",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            Lock(true);
            bool acquired=false;
            try {
                await gate.WaitAsync(); acquired=true;
                // Keep a dated full backup so "还原并停用" is not destructive.
                try {
                    if(saved!=null) {
                        var backup=Path.Combine(setup.Folder,
                            "backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".json");
                        saved.Save(backup);
                        var backups=Directory.GetFiles(setup.Folder,"backup-*.json");
                        Array.Sort(backups);
                        for(int i=0;i<backups.Length-3;i++) {
                            try { File.Delete(backups[i]); } catch(Exception) {}
                        }
                    }
                } catch(Exception e) {
                    Log.Error("restore-backup",e);
                    throw new IOException("还原前备份失败，已取消还原（配置未删除）："+e.GetBaseException().Message);
                }
                setup.Remove();
                saved=null;
                ClearPaused(false);
                rollbackPending=disablingPending=true;
                tray.Visible=false;
                timer.Start();
                if(editor!=null) { editor.StopMirror(); editor.Reset(); }
            } catch(Exception e) {
                Say((disablingPending?"本地配置已移除，客户端清除待确认 · ":"本地配置移除出错 · ")+e.GetBaseException().Message);
            } finally {if(acquired)gate.Release();Lock(false);}
            if(disablingPending) FinishRestore();
        }
    }
}
