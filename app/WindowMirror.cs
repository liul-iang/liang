using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Mist {
    internal sealed class WindowMirror : IDisposable {
        [StructLayout(LayoutKind.Sequential)]
        struct RectI { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct Properties {
            public uint Flags;
            public RectI Destination, Source;
            public byte Opacity;
            public int Visible, ClientOnly;
        }
        [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr src,out IntPtr thumbnail);
        [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail,ref Properties props);
        [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out RectI rect);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        readonly Window window;
        readonly FrameworkElement area;
        readonly IntPtr source;
        readonly uint sourcePid;
        IntPtr thumbnail;
        bool lostFired, disposed;
        Properties lastProps; bool hasLastProps;
        readonly DispatcherTimer timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(200)};
        WindowMirror(Window window,FrameworkElement area,IntPtr source) {
            this.window=window;this.area=area;this.source=source;
            GetWindowThreadProcessId(source,out sourcePid);
        }
        internal static WindowMirror Open(Window window,FrameworkElement area,Action lost) {
            IntPtr source;
            Desktop.ClientSize(out source,true);
            if(source==IntPtr.Zero || !IsWindowVisible(source))return null;
            var m=new WindowMirror(window,area,source);
            if(DwmRegisterThumbnail(new WindowInteropHelper(window).Handle,source,out m.thumbnail)!=0)return null;
            bool opened=false;
            try {
                if(!m.Update())return null;
                m.timer.Tick+=delegate {
                    bool valid=false;
                    try {valid=m.Update();}
                    catch(InvalidOperationException) {}
                    catch(ArgumentException) {}
                    if(!valid && !m.lostFired) { m.lostFired=true; m.timer.Stop(); lost(); }
                };
                m.timer.Start();
                opened=true;
                return m;
            } finally {if(!opened)m.Dispose();}
        }
        bool Update() {
            if(disposed) return false;
            RectI client;
            uint pid;
            // HWNDs are recycled: never mirror a different process's window.
            if(GetWindowThreadProcessId(source,out pid)==0 || pid!=sourcePid) return false;
            if(IsIconic(source)||!IsWindowVisible(source)||!GetClientRect(source,out client)||client.Right<=0||client.Bottom<=0)return false;
            var target=PresentationSource.FromVisual(window);
            var root=target==null?null:target.RootVisual as UIElement;
            if(root==null||target.CompositionTarget==null||!area.IsVisible||!window.IsVisible)return false;
            var pos=area.TranslatePoint(new Point(),root);
            var matrix=target.CompositionTarget.TransformToDevice;
            var origin=matrix.Transform(pos);
            double w=area.ActualWidth*matrix.M11,h=area.ActualHeight*matrix.M22;
            if(w<1||h<1||Double.IsNaN(w)||Double.IsNaN(h))return false;
            double scale=Math.Min(w/client.Right,h/client.Bottom);
            int width=(int)Math.Round(client.Right*scale),height=(int)Math.Round(client.Bottom*scale);
            if(width<1||height<1)return false;
            int left=(int)Math.Round(origin.X+(w-width)/2),top=(int)Math.Round(origin.Y+(h-height)/2);
            var props=new Properties {Flags=1|4|8|16,Opacity=255,Visible=1,ClientOnly=1,
                Destination=new RectI {Left=left,Top=top,Right=left+width,Bottom=top+height}};
            if(hasLastProps && props.Destination.Left==lastProps.Destination.Left &&
               props.Destination.Top==lastProps.Destination.Top &&
               props.Destination.Right==lastProps.Destination.Right &&
               props.Destination.Bottom==lastProps.Destination.Bottom) return true;
            lastProps=props; hasLastProps=true;
            return DwmUpdateThumbnailProperties(thumbnail,ref props)==0;
        }
        public void Dispose() {
            disposed=true;
            timer.Stop();
            if(thumbnail!=IntPtr.Zero){DwmUnregisterThumbnail(thumbnail);thumbnail=IntPtr.Zero;}
        }
    }
}
