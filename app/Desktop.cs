using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Mist {
    internal static class Desktop {
        internal const string ReleaseVersion = "2.1.7.6";
        const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
        const string StyleKey = "mist-wallpaper-v1";
        const string MainUrl = "app://-/index.html";
        static readonly string Script=Theme.Resource("skin.js");
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetPackageFamilyName(IntPtr process, ref int length, StringBuilder name);
        [DllImport("iphlpapi.dll")]
        static extern int GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int family, int tableClass, uint reserved);
        static int cachedPid, cachedPort;
        static long cachedStart;

        static bool IsDesktop(Process p) {
            int len=256;
            var family=new StringBuilder(len);
            return p.SessionId==Session && GetPackageFamilyName(p.Handle,ref len,family)==0 &&
                family.ToString()==Family && p.MainModule.FileName.EndsWith(@"\app\ChatGPT.exe",StringComparison.OrdinalIgnoreCase);
        }
        static readonly int Session=Process.GetCurrentProcess().SessionId;
        [StructLayout(LayoutKind.Sequential)]
        struct ClientRect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")]
        static extern bool GetClientRect(IntPtr hwnd, out ClientRect rect);
        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        internal static System.Windows.Size ClientSize(bool requireSingle=false) { IntPtr unused; return ClientSize(out unused,requireSingle); }
        internal static System.Windows.Size ClientSize(out IntPtr source,bool requireSingle=false) {
            source=IntPtr.Zero;
            var best=new System.Windows.Size(0,0);
            int count=0;
            foreach(var p in Process.GetProcessesByName("ChatGPT")) using(p) {
                try {
                    if(!IsDesktop(p)) continue;
                    var hwnd=p.MainWindowHandle;
                    ClientRect rect;
                    if(hwnd==IntPtr.Zero || IsIconic(hwnd) || !IsWindowVisible(hwnd) || !GetClientRect(hwnd,out rect)) continue;
                    int w=rect.Right-rect.Left,h=rect.Bottom-rect.Top;
                    if(w>0 && h>0)count++;
                    if(w>=640 && h>=420) {
                        if((long)w*h>best.Width*best.Height) {best=new System.Windows.Size(w,h); source=hwnd;}
                    }
                } catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {}
            }
            if(requireSingle && count!=1){source=IntPtr.Zero;return new System.Windows.Size();}
            return best;
        }
        static int DebugPort(int pid,long started) {
            if (pid==cachedPid && started==cachedStart) return cachedPort;
            using(var q=new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId="+pid))
            using(var results=q.Get()) foreach(ManagementObject item in results) using(item) {
                string command=Convert.ToString(item["CommandLine"]);
                if (command.Contains("--type=")) continue;
                var m=Regex.Match(command,@"(?:\s|"")--remote-debugging-port=(\d{1,5})(?=\s|""|$)");
                if (m.Success) {
                    cachedPid=pid; cachedStart=started; cachedPort=int.Parse(m.Groups[1].Value);
                    return cachedPort;
                }
            }
            return -1;
        }
        // MIB_TCPTABLE_OWNER_PID: count followed by 24-byte IPv4 listener rows.
        static Dictionary<int,int> Loopback() {
            var ports=new Dictionary<int,int>();
            int size=0;
            GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,3,0);
            if(size<=0) return ports;
            var ptr=Marshal.AllocHGlobal(size);
            try {
                if(GetExtendedTcpTable(ptr,ref size,false,2,3,0)!=0) return ports;
                int count=Marshal.ReadInt32(ptr);
                for(int i=0;i<count;i++) {
                    int offset=4+24*i;
                    if(Marshal.ReadInt32(ptr,offset+4)!=0x0100007f) continue;
                    int port=Marshal.ReadByte(ptr,offset+8)*256+Marshal.ReadByte(ptr,offset+9);
                    ports[port]=Marshal.ReadInt32(ptr,offset+20);
                }
            } finally { Marshal.FreeHGlobal(ptr); }
            return ports;
        }
        internal static int FindPort() {
            var ports=Loopback();
            int result=-1;
            foreach(var p in Process.GetProcessesByName("ChatGPT")) using(p) {
                try {
                    if (!IsDesktop(p)) continue;
                    if(result<0) result=0;
                    if (!ports.ContainsValue(p.Id)) continue;
                    int port=DebugPort(p.Id,p.StartTime.Ticks);
                    int owner;
                    if (port>0 && ports.TryGetValue(port,out owner) && owner==p.Id) result=port;
                } catch (InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {}
            }
            return result;
        }
        [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
        class Activation {}
        [ComImport,Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IActivation {
            void ActivateApplication([MarshalAs(UnmanagedType.LPWStr)]string id,
                [MarshalAs(UnmanagedType.LPWStr)]string args, uint options, out uint pid);
        }
        public static void Launch() {
            int current=FindPort();
            if(current==0) throw new InvalidOperationException("请先保存工作，从托盘完全退出 ChatGPT，再点“启动 ChatGPT”。");
            if(current>0) {
                Process.Start("explorer.exe", @"shell:AppsFolder\" + Family + "!App");
                return;
            }
            var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            int port=((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            var args="--remote-debugging-address=127.0.0.1 --remote-debugging-port="+port;
            var alias=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\WindowsApps",Family,"chatgpt-desktop.exe");
            if(File.Exists(alias) && (File.GetAttributes(alias) & FileAttributes.ReparsePoint)!=0) {
                try {
                    Process.Start(new ProcessStartInfo(alias,args){UseShellExecute=false});
                    return;
                } catch(System.ComponentModel.Win32Exception) {}
            }
            uint pid;
            var manager=(IActivation)new Activation();
            try {
                manager.ActivateApplication(Family+"!App",args,0,out pid);
            } finally { Marshal.ReleaseComObject(manager); }
        }
        internal class Target {
            public string id {get;set;}
            public string type {get;set;}
            public string url {get;set;}
        }
        internal static bool IsMain(Target t) {
            return t!=null && t.type=="page" && t.url==MainUrl && Regex.IsMatch(t.id??"", "^[0-9a-fA-F]{32}$");
        }
        static Target[] Targets(int port) {
            var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+"/json/list");
            req.Proxy=null; req.AllowAutoRedirect=false; req.Timeout=2000; req.ReadWriteTimeout=2000;
            using(var res=req.GetResponse())
            using(var reader=new StreamReader(res.GetResponseStream())) {
                if(res.ContentLength>1024*1024) throw new IOException("窗口列表过大。");
                return Theme.Json().Deserialize<Target[]>(reader.ReadToEnd()).Where(IsMain).ToArray();
            }
        }
        class Remote { public string value {get;set;} }
        class Evaluation { public string identifier {get;set;} public Remote result {get;set;} }
        class Response { public int id {get;set;} public Evaluation result {get;set;} }
        static async Task<string> Send(ClientWebSocket ws,string op,Theme theme,string key,CancellationToken ct) {
            var json=Theme.Json();
            string revision=Revision(theme);
            string expression;
            if(op=="measure"){
                expression=@"(()=>{if(location.href!=='app://-/index.html'||document.documentElement.dataset.codexWindowType!=='electron'||document.hidden)return '';
                    const live=document.getElementById('__STYLE_KEY__');
                    if(typeof live?.mistMeasure==='function'){
                        const measured=live.mistMeasure();
                        if(measured)return measured;
                    }
                    const w=innerWidth,h=innerHeight,s=document.querySelector('#root .app-shell-left-panel')?.getBoundingClientRect();
                    let left=s&&s.left<8&&s.right<w-40&&s.height>h*.35?Math.max(0,s.right):0,top=s?.top>0&&s.top<=72?s.top:0,bar=0;
                    for(const el of document.querySelectorAll('#root [data-app-shell-titlebar],#root [role=menubar]')){
                        let r=el.getBoundingClientRect();
                        if(r.width>=w*.75&&r.top<=4&&r.bottom>=16&&r.bottom<=68&&!el.hasAttribute('data-app-shell-main-titlebar')){top=r.bottom;break;}
                    }
                    const usable=e=>{const c=getComputedStyle(e);return c.visibility!=='hidden'&&c.display!=='none'&&c.opacity!=='0';};
                    const width=w-left, rows=new Set(document.querySelectorAll('#root [data-app-shell-main-titlebar],#root [data-app-shell-titlebar],#root [role=toolbar],#root header'));
                    for(const x of [left+4,left+width*.4,left+width*.78,w-3])
                        for(const el of document.elementsFromPoint(x,top+20))
                            if(el.closest('#root')&&el.matches('div,section,header,nav,aside'))rows.add(el);
                    for(const el of rows){
                        if(el.closest('.app-shell-left-panel,[role=dialog],[role=menubar]')||!usable(el))continue;
                        let r=el.getBoundingClientRect();
                        if(r.left>=left-6&&r.width>=width*.45&&r.height>=18&&r.height<=80&&r.top>=top-3&&r.top<=top+16)bar=Math.max(bar,r.bottom-top);
                    }
                    return [w,h,left,top,bar].map(Math.round).join(',');
                })()";
                expression=expression.Replace("'__STYLE_KEY__'",json.Serialize(key));
            }else if(op=="check") {
                string action="s.mistCheck()";
                expression="(()=>{if(location.href!=='app://-/index.html')return 'skip';const s=document.getElementById("+
                    json.Serialize(key)+");if(!s?.sheet||!s.mistCanvas?.isConnected||!s.mistCheck)return 'missing';"+
                    (op=="check"?"if(s.dataset.mist!=="+json.Serialize(revision)+")return 'missing';":"")+
                    "const result="+action+";return result==='ok'&&document.documentElement.hasAttribute('data-dream-skin')?'ok:dream':result})()";
            } else {
                expression="("+Script+")("+(op=="apply"?json.Serialize(theme):"null")+","+json.Serialize(op)+","+json.Serialize(revision)+","+json.Serialize(key)+")";
            }
            var request=new { id=1,method="Runtime.evaluate",@params=new { expression,returnByValue=true,awaitPromise=true,silent=true,allowUnsafeEvalBlockedByCSP=false } };
            var answer=await Exchange(ws,request,1,ct);
            if(answer.result==null || answer.result.result==null || answer.result.result.value==null)
                throw new IOException("无法加载图片或样式，检查客户端版本及图片格式。");
            return answer.result.result.value;
        }
        static async Task<Response> Exchange(ClientWebSocket ws,object request,int id,CancellationToken ct) {
            var json=Theme.Json();
            var bytes=Encoding.UTF8.GetBytes(json.Serialize(request));
            await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,ct);
            var buffer=new byte[8192];
            while(true) {
                using(var message=new MemoryStream()) {
                    WebSocketReceiveResult frame;
                    do {
                        frame=await ws.ReceiveAsync(new ArraySegment<byte>(buffer),ct);
                        if(frame.MessageType!=WebSocketMessageType.Text || message.Length>65536) throw new IOException("窗口连接中断。");
                        message.Write(buffer,0,frame.Count);
                    } while (!frame.EndOfMessage);
                    var reply=json.Deserialize<Response>(Encoding.UTF8.GetString(message.ToArray()));
                    if(reply.id!=id) continue;
                    return reply;
                }
            }
        }
        // One connection per verified desktop window. A document-start wallpaper
        // lives only for this connection, and is removed on clear/theme change.
        sealed class WindowLink : IDisposable {
            public ClientWebSocket Socket=new ClientWebSocket();
            public string Revision,Registration;
            public void Dispose(){ Socket.Dispose(); }
        }
        static readonly Dictionary<string,WindowLink> links=new Dictionary<string,WindowLink>();
        static readonly object syncLock=new object();
        static readonly string StartScript=Theme.Resource("start.js");
        static string Revision(Theme t){return t==null?"":t.Id+"-"+ReleaseVersion;}
        static string LinkId(int port,string id,string key){return port+"/"+id+"/"+key;}
        static void Drop(string name){
            WindowLink link;
            if(links.TryGetValue(name,out link)){links.Remove(name);link.Dispose();}
        }
        static async Task<string> Attach(int port,string id,Theme theme,string key) {
            var name=LinkId(port,id,key);
            WindowLink link;
            using(var timeout=new CancellationTokenSource(15000)) {
                var ct=timeout.Token;
                try {
                    if(!links.TryGetValue(name,out link)||link.Socket.State!=WebSocketState.Open){
                        Drop(name);
                        link=new WindowLink();
                        links[name]=link;
                        link.Socket.Options.Proxy=null;
                        await link.Socket.ConnectAsync(new Uri("ws://127.0.0.1:"+port+"/devtools/page/"+id),ct);
                    }
                    var ws=link.Socket;
                    var revision=Revision(theme);
                    if(link.Registration!=null&&link.Revision!=revision){
                        await Exchange(ws,new{id=3,method="Page.removeScriptToEvaluateOnNewDocument",@params=new{identifier=link.Registration}},3,ct);
                        link.Registration=null;
                    }
                    if(theme==null) {
                        var cleared=await Send(ws,"clear",null,key,ct);
                        Drop(name);
                        return cleared;
                    }
                    var state=await Send(ws,"check",theme,key,ct);
                    if(state=="skip") {Drop(name);return state;}
                    if(state=="missing") {
                        if(FindPort()!=port)throw new IOException("ChatGPT 已重新启动。");
                        theme.Validate();
                        state=await Send(ws,"apply",theme,key,ct);
                    }
                    if(link.Revision!=revision&&(state.StartsWith("ok")||state=="noinput"||state=="no-composer"||state=="loading"||state=="hidden"||state=="obscured"||state=="unverified")){
                        theme.Validate();
                        var json=Theme.Json();
                        var source="("+StartScript+")(("+Script+"),"+json.Serialize(theme)+","+json.Serialize(revision)+","+json.Serialize(key)+")";
                        if(link.Revision==null){
                            var enabled=await Exchange(ws,new{id=4,method="Page.enable"},4,ct);
                            if(enabled.result==null){link.Revision=revision;return "basic";}
                        }
                        var ack=await Exchange(ws,new{id=2,method="Page.addScriptToEvaluateOnNewDocument",@params=new{source=source}},2,ct);
                        link.Registration=ack.result==null?null:ack.result.identifier;
                        link.Revision=revision;
                    }
                    if(link.Registration==null&&state.StartsWith("ok"))return "basic";
                    return state;
                }catch{Drop(name);throw;}
            }
        }
        internal static int[] Measure() {
            int port=FindPort();
            if(port<=0)return null;
            var targets=Targets(port);
            // Without a unique desktop target we cannot tell which window the user means.
            if(targets.Length!=1 || FindPort()!=port)return null;
            var raw=MeasureOne(port,targets[0].id).GetAwaiter().GetResult();
            return ParseMeasurement(raw);
        }
        internal static int[] ParseMeasurement(string raw) {
            if(String.IsNullOrEmpty(raw))return null;
            var parts=raw.Split(',');
            var a=new int[parts.Length];
            if(a.Length!=5&&a.Length!=10)return null;
            for(var i=0;i<a.Length;i++)if(!Int32.TryParse(parts[i],out a[i]))return null;
            if(a[0]<520||a[1]<350||a[0]>16384||a[1]>16384||
                a[2]<0||a[2]>a[0]-260||a[2]>840||a[3]<0||a[3]>80||a[4]<0||a[4]>110)return null;
            if(a.Length==10&&(a[5]<0||a[6]<0||a[7]<0||a[8]<0||
                (long)a[5]+a[7]>a[0]||(long)a[6]+a[8]>a[1]||a[9]<0||a[9]>1))return a.Take(5).ToArray();
            return a;
        }
        static async Task<string> MeasureOne(int port,string id) {
            using(var timeout=new CancellationTokenSource(2800))
            using(var ws=new ClientWebSocket()){
                ws.Options.Proxy=null;
                await ws.ConnectAsync(new Uri("ws://127.0.0.1:"+port+"/devtools/page/"+id),timeout.Token);
                var raw=await Send(ws,"measure",null,StyleKey,timeout.Token);
                await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"",timeout.Token);
                return raw;
            }
        }
        public static string Sync(Theme theme, string key=StyleKey) {
            bool ignored;
            return Sync(theme,key,out ignored);
        }
        internal static string Sync(Theme theme,string key,out bool restored) {
            lock(syncLock) return SyncCore(theme,key,out restored);
        }
        static string SyncCore(Theme theme,string key,out bool restored) {
            restored=false;
            int port=FindPort();
            if(port<=0)foreach(var name in links.Keys.Where(n=>n.EndsWith("/"+key,StringComparison.Ordinal)).ToArray())Drop(name);
            if(port<0) {
                // Lack of an inspectable port does not prove that the trial ended.
                var running=Process.GetProcessesByName("ChatGPT");
                try { restored=!running.Any(p=>p.SessionId==Session); }
                finally { foreach(var process in running)process.Dispose(); }
                return restored?(theme==null?"客户端已退出 · 临时效果已结束":"客户端已退出 · 启动后恢复已保存设置"):
                    "未能确认客户端状态 · 等待重新连接";
            }
            if(port==0)return "未连接，请完全退出 ChatGPT 后点“启动 ChatGPT”";
            var targets=Targets(port);
            var live=new HashSet<string>(targets.Select(t=>LinkId(port,t.id,key)));
            foreach(var name in links.Keys.Where(n=>n.EndsWith("/"+key,StringComparison.Ordinal)&&!live.Contains(n)).ToArray())Drop(name);
            if(targets.Length==0)return "等待 ChatGPT 主窗口";
            bool dream=false,noinput=false,noComposer=false,loading=false,hidden=false,basic=false,obscured=false,unverified=false;
            int applied=0,acknowledged=0,errors=0,systemColors=0;
            foreach(var target in targets) {
                string state;
                try {state=Attach(port,target.id,theme,key).GetAwaiter().GetResult();}
                catch(IOException) {errors++;continue;}
                catch(WebSocketException) {errors++;continue;}
                catch(OperationCanceledException) {errors++;continue;}
                if(theme==null) {if(state=="clean")acknowledged++;continue;}
                if(state=="system-colors"){systemColors++;acknowledged++;continue;}
                bool ok=state=="ok"||state=="ok:dream"||state=="basic"||state=="noinput"||state=="no-composer";
                if(ok)applied++;
                if(ok||state=="obscured"||state=="unverified")acknowledged++;
                dream|=state.EndsWith(":dream"); noinput|=state=="noinput"; noComposer|=state=="no-composer"; loading|=state=="loading";
                hidden|=state=="hidden"; basic|=state=="basic"; obscured|=state=="obscured"; unverified|=state=="unverified";
            }
            restored=acknowledged==targets.Length;
            if(theme!=null && systemColors==targets.Length)return "系统高对比度已启用 · 保留 Windows 配色";
            if(theme==null)return restored?"已移除本程序的背景":"未确认所有窗口已还原 · 等待重新连接";
            string incomplete=errors>0?" · 部分窗口连接失败":" · 部分窗口未确认";
            if(obscured)return "背景脚本已加载 · 检测到壁纸被遮挡"+(restored?"":incomplete);
            if(unverified)return "背景脚本已加载 · 未核实最终画面"+(restored?"":incomplete);
            if(noinput&&applied==targets.Length)return "背景脚本已加载 · 未识别可见聊天输入框";
            if(applied==0&&loading)return "正在加载 · 使用全屏聊天壁纸";
            if(applied==0&&hidden)return "窗口不可见 · 已连接";
            if(applied==0)return errors>0?"窗口连接失败 · 未确认应用":"尚未应用，等待兼容的 ChatGPT 窗口";
            string msg=(targets.Length==1?"已应用样式 · ":"已尝试应用到多个窗口 · 已匹配 ")+applied+" 个窗口";
            if(theme.InputGlass)msg+=noinput?" · 未识别可见聊天输入框":noComposer?" · 当前界面不套用输入框磨砂":" · 已识别聊天输入框";
            else msg+=" · 输入框磨砂已关闭";
            if(basic)msg+=" · 当前客户端不支持提前加载";
            if(dream)msg+=" · 检测到 Dream Skin";
            if(applied!=targets.Length)msg+=incomplete;
            return msg;
        }
    }
}
