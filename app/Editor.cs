using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Path=System.IO.Path;

namespace Mist {
    internal partial class Editor {
        internal readonly Window Window=(Window)XamlReader.Parse(Theme.Resource("Window.xaml"));
        readonly string[] accents=Accents.Colors;
        string photo,side;
        BitmapSource mainBitmap,sideBitmap;
        sealed class PhotoFrame {
            public double X,Y;
            public readonly Border View;
            public readonly Slider Zoom;
            public readonly TextBlock Label;
            public readonly ImageBrush Brush=new ImageBrush {Stretch=Stretch.Fill,ViewportUnits=BrushMappingMode.RelativeToBoundingBox};
            public PhotoFrame(Editor editor,string view,string prefix) {
                View=editor.C<Border>(view);
                Zoom=editor.C<Slider>(prefix+"Zoom");
                Label=editor.C<TextBlock>(prefix+"ZoomValue");
                View.Background=Brush;
                View.SizeChanged+=delegate {editor.Frame(this);};
                Zoom.ValueChanged+=(s,e)=>{
                    if(!editor.ready) return;
                    var anchor=editor.wheelAnchor??new Point(View.ActualWidth/2,View.ActualHeight/2);
                    var size=editor.PhotoSize(this,e.NewValue);
                    if(size.Width>0 && size.Height>0) {
                        var prior=editor.PhotoSize(this,e.OldValue);
                        X=Limit(X,prior.Width/View.ActualWidth,editor.HorizontalAnchor(this));
                        Y=Limit(Y,prior.Height/View.ActualHeight,.5);
                        X+=(anchor.X-View.ActualWidth*editor.HorizontalAnchor(this))*(1/size.Width-1/prior.Width);
                        Y+=(anchor.Y-View.ActualHeight*.5)*(1/size.Height-1/prior.Height);
                        X=Limit(X,size.Width/View.ActualWidth,editor.HorizontalAnchor(this));
                        Y=Limit(Y,size.Height/View.ActualHeight,.5);
                    }
                    editor.Frame(this);
                    editor.ScheduleCapture();
                };
                editor.C<Button>(prefix+"Recenter").Click+=delegate {editor.ResetFrame(this);};
            }
        }
        readonly PhotoFrame mainFrame,sideFrame;
        PhotoFrame active;
        Point lastPointer;
        Point? wheelAnchor;
        int accent;
        bool light,ready;
        int matchedSide=259, matchedTop=36, matchedBar=46;
        Rect? matchedComposer;
        Size matched=new Size(1182,847);
        internal bool Loading;
        internal T Get<T>(string name) where T:class {return (T)Window.FindName(name);}
        // Cache named controls once; Paint() runs on every slider tick and
        // previously paid dozens of visual-tree FindName walks per frame.
        readonly System.Collections.Generic.Dictionary<string,object> controls=
            new System.Collections.Generic.Dictionary<string,object>();
        internal T C<T>(string name) where T:class {
            object value;
            if(!controls.TryGetValue(name,out value)) {
                value=Window.FindName(name);
                if(value==null) throw new InvalidOperationException("界面缺少控件: "+name);
                controls[name]=value;
            }
            return (T)value;
        }
        static SolidColorBrush Brush(string color,double opacity=1) {
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)){Opacity=opacity};
            brush.Freeze();
            return brush;
        }
        DateTime transparencyChecked;
        bool previewOpaque;
        bool ReduceReplyPreviewTransparency() {
            if(SystemParameters.HighContrast) return true;
            var now=DateTime.UtcNow;
            if(now-transparencyChecked<TimeSpan.FromSeconds(1)) return previewOpaque;
            transparencyChecked=now;
            previewOpaque=false;
            try {
                previewOpaque=Object.Equals(Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "EnableTransparency",1),0);
            } catch(System.Security.SecurityException) {} catch(UnauthorizedAccessException) {} catch(System.IO.IOException) {}
            return previewOpaque;
        }
        internal Editor(Theme saved) {
            Window.Closed+=delegate {StopMirror();};
            Window.MaxHeight=SystemParameters.WorkArea.Height;
            Window.MaxWidth=SystemParameters.WorkArea.Width;
            try {
                var icon=System.Drawing.Icon.ExtractAssociatedIcon(Setup.Binary);
                if(icon!=null) {
                    Window.Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                    C<Image>("Mark").Source=Window.Icon;
                    icon.Dispose();
                }
            } catch(Exception) { /* icon is cosmetic; never block the editor */ }
            var preview=C<Grid>("Preview");
            mainFrame=new PhotoFrame(this,"Wall","");
            sideFrame=new PhotoFrame(this,"SidePic","Side");
            active=mainFrame;
            preview.LayoutUpdated+=delegate {if(ready) UpdateClips();};
            preview.MouseLeftButtonDown+=(s,e)=>{
                preview.Focus();
                lastPointer=e.GetPosition(preview);
                SelectPhoto(lastPointer);
                if(e.ClickCount==2) {ResetFrame(active);return;}
                preview.CaptureMouse();
                e.Handled=true;
            };
            preview.MouseMove+=(s,e)=>{
                if(!preview.IsMouseCaptured || e.LeftButton!=MouseButtonState.Pressed) return;
                var p=e.GetPosition(preview);
                MovePhoto(p.X-lastPointer.X,p.Y-lastPointer.Y);
                lastPointer=p;
            };
            preview.MouseLeftButtonUp+=(s,e)=>preview.ReleaseMouseCapture();
            double wheelRemainder=0;
            preview.PreviewMouseWheel+=(s,e)=>{
                if(!preview.IsMouseCaptured) SelectPhoto(e.GetPosition(preview));
                // Normalize by delta magnitude: trackpads emit many small
                // deltas and must not jump 5% per event (UX5-16).
                wheelRemainder+=e.Delta/120.0*5;
                int step=(int)Math.Truncate(wheelRemainder);
                if(step!=0){ wheelRemainder-=step;
                    step=Math.Max(-25,Math.Min(25,step));
                    ZoomBy(step,e.GetPosition(active.View)); }
                e.Handled=true;
            };
            preview.MouseLeave+=(s,e)=>{ wheelRemainder=0; };
            preview.KeyDown+=(s,e)=>{
                int step=(Keyboard.Modifiers & ModifierKeys.Shift)!=0?10:1;
                switch(e.Key) {
                    case Key.Left: MovePhoto(-step,0); break;
                    case Key.Right: MovePhoto(step,0); break;
                    case Key.Up: MovePhoto(0,-step); break;
                    case Key.Down: MovePhoto(0,step); break;
                    case Key.Home: ResetFrame(active); break;
                    default: return;
                }
                e.Handled=true;
            };
            C<Button>("Smaller").Click+=delegate {active=mainFrame;ZoomBy(-5,null);};
            C<Button>("Larger").Click+=delegate {active=mainFrame;ZoomBy(5,null);};
            var names=Accents.Names;
            for(int i=0;i<accents.Length;i++) {
                int index=i;
                var dot=new Grid();
                dot.Children.Add(new System.Windows.Shapes.Ellipse { Width=16,Height=16,Fill=Brush(accents[i]) });
                dot.Children.Add(new TextBlock { Text="✓", Foreground=Brush("#ffffff"), FontSize=11,
                    FontWeight=FontWeights.Bold, HorizontalAlignment=HorizontalAlignment.Center,
                    VerticalAlignment=VerticalAlignment.Center, Visibility=Visibility.Collapsed });
                var b=new Button {Width=32,Height=32,Padding=new Thickness(0),Margin=new Thickness(3,0,0,0),ToolTip=names[i],
                    Content=dot};
                AutomationProperties.SetName(b,"强调色："+names[i]);
                b.Click+=delegate {accent=index;Paint();};
                C<WrapPanel>("Colors").Children.Add(b);
            }

            // Expand the outgoing-accent dropdown BEFORE Load sets its
            // SelectedIndex, or new palette indices (4-11) are lost.
            var outgoing=C<ComboBox>("OutgoingAccent");
            outgoing.Items.Clear();
            outgoing.Items.Add(new ComboBoxItem {Content="跟随侧栏强调色"});
            foreach(var colorName in Accents.Names)
                outgoing.Items.Add(new ComboBoxItem {Content=colorName});
            Load(saved);
            InitFeatures();
            Window.AddHandler(RangeBase.ValueChangedEvent,new RoutedPropertyChangedEventHandler<double>((s,e)=>Paint()));
            Window.AddHandler(Selector.SelectionChangedEvent,new SelectionChangedEventHandler((s,e)=>{
                if(ready && (e.OriginalSource==C<ComboBox>("Position") || e.OriginalSource==C<ComboBox>("Fit"))) mainFrame.X=0;
                if(ready && e.OriginalSource==C<ComboBox>("Fit")) mainFrame.Y=0;
                if(ready && e.OriginalSource==C<ComboBox>("Mode")) {
                    active=mainFrame;
                    if(C<ComboBox>("Mode").SelectedIndex==1 && side==null) {
                        side=photo;
                        sideBitmap=mainBitmap;
                    }
                }
                Paint();
            }));
            Window.AddHandler(ToggleButton.CheckedEvent,new RoutedEventHandler((s,e)=>Paint()));
            Window.AddHandler(ToggleButton.UncheckedEvent,new RoutedEventHandler((s,e)=>Paint()));
            C<Button>("Match").Click+=async delegate {
                if(Loading)return;
                Loading=true;
                Status("正在匹配窗口尺寸…");
                Window.Cursor=System.Windows.Input.Cursors.Wait;
                C<Button>("Match").IsEnabled=false;
                int[] current=null;
                Size size=new Size();
                try {
                    current=await Task.Run(()=>Desktop.Measure());
                    size=current==null?Desktop.ClientSize(true):new Size(current[0],current[1]);
                }catch(Exception){size=Desktop.ClientSize(true);}
                finally {Loading=false;C<Button>("Match").IsEnabled=true;Window.Cursor=null;}
                if(size.Width==0) {
                    MessageBox.Show(Window,"请先打开 ChatGPT 主窗口并取消最小化。未能匹配时可直接选用预设尺寸。","Mist");
                    return;
                }
                matchedSide=current==null?259:current[2];
                matchedTop=current==null?36:current[3];
                matchedBar=current==null?46:current[4];
                matchedComposer=null;
                if(current!=null && current.Length==10) {
                    light=current[9]==1;
                    if(prefs!=null) { prefs.PreviewLight=light; prefs.Save(prefsFolder); }
                    if(current[7]>0&&current[8]>0)matchedComposer=new Rect(current[5],current[6],current[7],current[8]);
                }
                matched=size;
                C<Slider>("SideWidth").Maximum=Math.Max(259,size.Width-260);
                C<Slider>("SideWidth").Value=matchedSide;
                if(current==null)Status("仅匹配系统窗口大小。连接后可匹配侧栏和顶栏。");
                else Status("已匹配尺寸 · 侧栏 "+matchedSide+" px · 工具栏 "+matchedBar+" px"+
                    (matchedComposer.HasValue?" · 已匹配输入框矩形（示意）":" · 输入框仍用示意位置"));
                var item=C<ComboBoxItem>("Matched");
                item.Content=size.Width+" × "+size.Height;
                item.Visibility=Visibility.Visible;
                C<ComboBox>("Aspect").SelectedIndex=4;
                Paint();
            };
            C<Button>("Light").Click+=delegate {light=!light;Paint();};
            C<Button>("Pick").Click+=delegate {Pick(false);};
            C<Button>("PickSide").Click+=delegate {Pick(true);};
            Window.PreviewDragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
            Window.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))Status("松开鼠标导入图片（拖到侧栏区可设为侧栏图）");};
            Window.Drop+=(s,e)=>{
                if(Loading || EditingLocked) { Status("正在导入或回滚中，稍后再拖入图片"); return; }
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                Point point=e.GetPosition(sideFrame.View);
                bool overSide=point.X>=0 && point.X<sideFrame.View.ActualWidth && point.Y>=0 && point.Y<sideFrame.View.ActualHeight;
                if(files!=null && files.Length>0) {
                    // A lone .json is a config; otherwise pick the first
                    // image so a stray .txt in the selection cannot fail
                    // the whole drop.
                    if(files.Length==1 && files[0].EndsWith(".json",StringComparison.OrdinalIgnoreCase)) {
                        ImportFromFile(files[0]);
                        return;
                    }
                    string chosen=null; int added=0, skipped=0;
                    foreach(string file in files) {
                        string ext=Path.GetExtension(file).ToLowerInvariant();
                        bool image=ext==".jpg"||ext==".jpeg"||ext==".png"||ext==".bmp"||ext==".webp"||ext==".gif"||ext==".tiff"||ext==".tif"||ext==".jfif";
                        if(!image) { skipped++; continue; }
                        if(chosen==null) chosen=file;
                        else { RememberRecent(file); added++; }
                    }
                    if(chosen==null) { Status("拖入的文件里没有图片，已跳过 "+skipped+" 个文件"); return; }
                    if(added>0 || skipped>0)
                        Status("正在导入 1 张"+(added>0?"，其余 "+added+" 张已加入最近使用":"")+
                            (skipped>0?"，已跳过 "+skipped+" 个非图片文件":""));
                    Import(chosen,C<Button>("PickSide").IsMouseOver ||
                        (overSide && C<ComboBox>("Mode").SelectedIndex==1));
                }
            };
        }
        internal void SelectPhoto(Point pointer) {
            active=C<ComboBox>("Mode").SelectedIndex!=2 && sideFrame.Brush.ImageSource!=null &&
                pointer.Y>=C<Grid>("Shell").Margin.Top && pointer.X<sideFrame.View.ActualWidth ? sideFrame : mainFrame;
        }
        double HorizontalAnchor(PhotoFrame frame) {
            return frame==sideFrame || C<ComboBox>("Fit").SelectedIndex==2 ? 0.5 : C<ComboBox>("Position").SelectedIndex*.5;
        }
        Size PhotoSize(PhotoFrame frame,double zoom) {
            var view=frame.View;
            var bitmap=frame==sideFrame && C<ComboBox>("Mode").SelectedIndex==1?sideBitmap:mainBitmap;
            double w=view.ActualWidth,h=view.ActualHeight;
            if(bitmap==null || w<=0 || h<=0) return new Size(0,0);
            int fit=frame==sideFrame?0:C<ComboBox>("Fit").SelectedIndex;
            // Use the same current pane as the runtime wallpaper renderer.
            double basis=w;
            double ratio=(double)bitmap.PixelWidth/bitmap.PixelHeight;
            double bw=fit==0?Math.Max(basis,h*ratio):fit==1?Math.Min(basis,h*ratio):basis;
            double bh=fit==2?h:bw/ratio;
            return new Size(Math.Ceiling(Math.Max(w,bw*zoom/100)),Math.Ceiling(Math.Max(h,bh*zoom/100)));
        }
        internal void ZoomBy(int change,Point? anchor) {
            var slider=active.Zoom;
            wheelAnchor=anchor;
            try {slider.Value=Math.Max(slider.Minimum,Math.Min(slider.Maximum,slider.Value+change));}
            finally {wheelAnchor=null;}
        }
        internal void MovePhoto(double dx,double dy) {
            var size=PhotoSize(active,active.Zoom.Value);
            if(size.Width<=0 || size.Height<=0) return;
            double a=HorizontalAnchor(active);
            active.X=Limit(Limit(active.X,size.Width/active.View.ActualWidth,a)+dx/size.Width,size.Width/active.View.ActualWidth,a);
            active.Y=Limit(Limit(active.Y,size.Height/active.View.ActualHeight,.5)+dy/size.Height,size.Height/active.View.ActualHeight,.5);
            Frame(active);
            ScheduleCapture();
        }
        void ResetFrame(PhotoFrame frame) {
            if(frame==mainFrame) C<ComboBox>("Position").SelectedIndex=1;
            frame.Zoom.Value=100;
            frame.X=frame.Y=0;
            Frame(frame);
            ScheduleCapture();
        }
        static double Limit(double offset,double extent,double anchor) {
            double free=Math.Max(0,1-1/extent);
            return Math.Max(-free*(1-anchor),Math.Min(free*anchor,offset));
        }
        void Frame(PhotoFrame frame) {
            if(!ready) return;
            int zoom=(int)frame.Zoom.Value;
            frame.Label.Text=zoom+"%";
            var size=PhotoSize(frame,zoom);
            if(size.Width<=0 || size.Height<=0) return;
            double w=size.Width/frame.View.ActualWidth,h=size.Height/frame.View.ActualHeight;
            double anchor=HorizontalAnchor(frame);
            double x=Limit(frame.X,w,anchor);
            double y=Limit(frame.Y,h,.5);
            frame.Brush.Viewport=new Rect((1-w)*anchor+x*w,(1-h)*.5+y*h,w,h);
        }
        internal static Theme DefaultTheme() {
            var t=new Theme {TopGlass=true,InputGlass=true,TintBubble=true,Veil=28,Side=32,SideBlurRadius=18,SideGlassOpacity=20,Radius=22};
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Web\Wallpaper");
            foreach(string file in new[]{@"ThemeC\img30.jpg",@"Windows\img0.jpg"}) {
                try { t.Picture=Theme.Import(Path.Combine(dir,file),2560); break; } catch(Exception) {}
            }
            return t;
        }
        internal void Load(Theme t) { Load(t,false); }
        internal void Load(Theme t,bool preservePreview) {
            bool wasReady=ready;
            ready=false;
            try { LoadCore(t,preservePreview); }
            catch(Exception) { ready=wasReady; if(wasReady) Paint(); throw; }
        }
        void LoadCore(Theme t,bool preservePreview) {
            string keepLabel=C<TextBlock>("FileLabel").Text;
            double keepSideWidth=C<Slider>("SideWidth").Value;
            var keepActive=active;
            bool empty=t==null;
            if(empty) t=DefaultTheme();
            // Decode into locals first: a corrupt import must not leave the
            // editor half-updated with ready stuck false. Reuse bitmaps when
            // the picture string is unchanged (template/undo only change
            // appearance, re-decoding 20 MP on the UI thread froze the UI).
            var newMain=t.Picture==null?null:
                (t.Picture==photo && mainBitmap!=null)?mainBitmap:t.GetDecoded(t.Picture);
            var newSide=t.Panel==t.Picture?newMain:t.Panel==null?null:
                (t.Panel==side && sideBitmap!=null)?sideBitmap:t.GetDecoded(t.Panel);
            photo=t.Picture; side=t.Panel; accent=t.Accent;
            mainBitmap=newMain; sideBitmap=newSide;
            C<TextBlock>("FileLabel").Text=preservePreview && !String.IsNullOrEmpty(keepLabel)
                ? keepLabel
                : empty?(photo==null?"尚未选择图片":"Windows 系统壁纸"):"已保存的本地背景";
            C<ComboBox>("Fit").SelectedIndex=t.Fit;
            C<ComboBox>("Position").SelectedIndex=t.Position;
            active=preservePreview && keepActive!=null?keepActive:mainFrame;
            mainFrame.Zoom.Value=t.Zoom;
            mainFrame.X=t.PanX; mainFrame.Y=t.PanY;
            sideFrame.Zoom.Value=t.SideZoom;
            sideFrame.X=t.SidePanX; sideFrame.Y=t.SidePanY;
            C<ComboBox>("Mode").SelectedIndex=t.Mode;
            C<Slider>("Veil").Value=t.Veil;
            C<Slider>("Side").Value=t.Side;
            C<Slider>("SideWidth").Value=preservePreview?keepSideWidth:259;
            C<Slider>("Reading").Value=t.Reading;
            C<CheckBox>("Start").IsChecked=t.Start;
            C<CheckBox>("OpenOnLogin").IsChecked=t.OpenOnLogin;
            C<CheckBox>("Highlight").IsChecked=t.Highlight;
            C<CheckBox>("Hover").IsChecked=t.Hover;
            C<CheckBox>("Divider").IsChecked=t.Divider;
            C<CheckBox>("TopGlass").IsChecked=t.TopGlass;
            C<CheckBox>("InputGlass").IsChecked=t.InputGlass;
            C<CheckBox>("TintBubble").IsChecked=t.TintBubble;
            C<ComboBox>("OutgoingAccent").SelectedIndex=t.OutgoingAccent+1;
            C<Slider>("OutgoingStrength").Value=t.OutgoingStrength;
            C<CheckBox>("SideGlass").IsChecked=t.SideGlass;
            C<CheckBox>("GlobalSurfaces").IsChecked=t.GlobalSurfaces;
            C<CheckBox>("ReplyOptionCards").IsChecked=t.ReplyOptionCards;
            C<CheckBox>("ReplyFileCards").IsChecked=t.ReplyFileCards;
            C<CheckBox>("CatalogSurfaces").IsChecked=t.CatalogSurfaces;
            C<CheckBox>("OverlaySurfaces").IsChecked=t.OverlaySurfaces;
            C<Slider>("SideBlurRadius").Value=t.SideBlurRadius;
            C<Slider>("SideGlassOpacity").Value=t.SideGlassOpacity;
            C<Slider>("Blur").Value=t.Blur;
            C<Slider>("GlassOpacity").Value=t.GlassOpacity;
            C<Slider>("Radius").Value=t.Radius;
            ready=true;
            Paint();
        }
        internal void Reset() { Load(null); ResetFeatures(); }
        internal Theme Read() {
            return new Theme { Picture=photo,Panel=side,Accent=accent,
                Zoom=(int)mainFrame.Zoom.Value,PanX=mainFrame.X,PanY=mainFrame.Y,
                SideZoom=(int)sideFrame.Zoom.Value,SidePanX=sideFrame.X,SidePanY=sideFrame.Y,
                Fit=C<ComboBox>("Fit").SelectedIndex,Position=C<ComboBox>("Position").SelectedIndex,
                Mode=C<ComboBox>("Mode").SelectedIndex,Veil=(int)C<Slider>("Veil").Value,
                TopGlass=C<CheckBox>("TopGlass").IsChecked==true,InputGlass=C<CheckBox>("InputGlass").IsChecked==true,
                TintBubble=C<CheckBox>("TintBubble").IsChecked==true,SideGlass=C<CheckBox>("SideGlass").IsChecked==true,
                OutgoingAccent=Math.Max(0,C<ComboBox>("OutgoingAccent").SelectedIndex)-1,
                OutgoingStrength=(int)C<Slider>("OutgoingStrength").Value,
                GlobalSurfaces=C<CheckBox>("GlobalSurfaces").IsChecked==true,
                ReplyOptionCards=C<CheckBox>("ReplyOptionCards").IsChecked==true,
                ReplyFileCards=C<CheckBox>("ReplyFileCards").IsChecked==true,
                CatalogSurfaces=C<CheckBox>("CatalogSurfaces").IsChecked==true,
                OverlaySurfaces=C<CheckBox>("OverlaySurfaces").IsChecked==true,
                Blur=(int)C<Slider>("Blur").Value,GlassOpacity=(int)C<Slider>("GlassOpacity").Value,
                SideBlurRadius=(int)C<Slider>("SideBlurRadius").Value,SideGlassOpacity=(int)C<Slider>("SideGlassOpacity").Value,
                Radius=(int)C<Slider>("Radius").Value,
                Side=(int)C<Slider>("Side").Value,Reading=(int)C<Slider>("Reading").Value,
                Start=C<CheckBox>("Start").IsChecked==true,Highlight=C<CheckBox>("Highlight").IsChecked==true,
                OpenOnLogin=C<CheckBox>("Start").IsChecked==true && C<CheckBox>("OpenOnLogin").IsChecked==true,
                Hover=C<CheckBox>("Hover").IsChecked==true,Divider=C<CheckBox>("Divider").IsChecked==true };
        }
        void Pick(bool panel) {
            if(Loading || EditingLocked) { Status("正在导入或回滚中，稍后再选图"); return; }
            var dialog=new Microsoft.Win32.OpenFileDialog {Title=panel?"选择侧边栏图片":"选择聊天背景",
                Filter="图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.gif;*.tiff|所有文件|*.*"};
            if(prefs!=null && !String.IsNullOrEmpty(prefs.LastImageDir) && System.IO.Directory.Exists(prefs.LastImageDir))
                dialog.InitialDirectory=prefs.LastImageDir;
            if(dialog.ShowDialog(Window)==true) {
                if(prefs!=null) { prefs.LastImageDir=Path.GetDirectoryName(dialog.FileName); prefs.Save(prefsFolder); }
                Import(dialog.FileName,panel);
            }
        }
        async void Import(string path,bool panel,bool remember=true) {
            if(Loading || EditingLocked || !C<Grid>("Canvas").IsEnabled) return;
            Loading=true;
            var canvas=C<Grid>("Canvas");
            bool wasEnabled=canvas.IsEnabled;
            canvas.IsEnabled=false;
            Window.Cursor=System.Windows.Input.Cursors.Wait;
            Status("正在导入图片…");
            try {
                var imported=await Task.Run(()=>{
                    string jpeg=Theme.Import(path,panel?2048:3840);
                    return Tuple.Create(jpeg,Theme.Decode(jpeg));
                });
                var data=imported.Item1;
                var bitmap=imported.Item2;
                if(panel) {side=data;sideBitmap=bitmap;C<ComboBox>("Mode").SelectedIndex=1;}
                else {
                    photo=data;mainBitmap=bitmap;
                    string shownName=Path.GetFileName(path);
                    if(shownName.StartsWith("mist-paste-")) shownName="剪贴板图片";
                    C<TextBlock>("FileLabel").Text=shownName+" · "+bitmap.PixelWidth+"×"+bitmap.PixelHeight;
                    if(C<ComboBox>("Mode").SelectedIndex==1 && side==null) {
                        side=photo;
                        sideBitmap=mainBitmap;
                    }
                }
                active=panel?sideFrame:mainFrame;
                ResetFrame(active);
                if(!panel && remember) RememberRecent(path);
                Paint();
                Status("已导入图片：" + Path.GetFileName(path) + BrightnessHint(bitmap));
            } catch(Exception e) {
                Status("导入失败 · "+e.GetBaseException().Message);
                MessageBox.Show(Window,"无法读取这张图片："+e.GetBaseException().Message+"\n请选用 64 MB 以内的 JPG、PNG 或系统支持的图片。","Mist");
            }
            finally {Loading=false;canvas.IsEnabled=wasEnabled;Window.Cursor=null;}
        }
        static string BrightnessHint(System.Windows.Media.Imaging.BitmapSource bitmap) {
            try {
                double scale=Math.Min(1.0,64.0/Math.Max(bitmap.PixelWidth,bitmap.PixelHeight));
                var small=new System.Windows.Media.Imaging.TransformedBitmap(bitmap,
                    new System.Windows.Media.ScaleTransform(scale,scale));
                var converted=new System.Windows.Media.Imaging.FormatConvertedBitmap(small,
                    System.Windows.Media.PixelFormats.Bgra32,null,0);
                int stride=converted.PixelWidth*4;
                var pixels=new byte[stride*converted.PixelHeight];
                converted.CopyPixels(pixels,stride,0);
                double sum=0; int count=0;
                for(int i=0;i+2<pixels.Length;i+=4) {
                    sum+=0.114*pixels[i]+0.587*pixels[i+1]+0.299*pixels[i+2];
                    count++;
                }
                double avg=count==0?128:sum/count;
                if(avg>170) return " · 图片偏亮，建议浅色模板或把遮罩调到 55% 以上";
                if(avg<70) return " · 图片偏暗，深色模板更搭，遮罩 60% 左右更易读";
                return "";
            } catch(Exception) { return ""; }
        }
        WindowMirror mirror;
        internal bool StartMirror(Action onLost) {
            StopMirror();
            var area=C<Border>("LiveArea");
            area.Visibility=Visibility.Visible;
            Window.UpdateLayout();
            WindowMirror opened=null;
            opened=WindowMirror.Open(Window,area,delegate {
                if(opened==null || mirror!=opened) return;
                StopMirror();
                onLost();
            });
            mirror=opened;
            if(mirror==null){StopMirror();return false;}
            C<TextBlock>("PreviewLabel").Text="实窗 · 试用";
            return true;
        }
        internal void StopMirror() {
            if(mirror!=null){mirror.Dispose();mirror=null;}
            C<Border>("LiveArea").Visibility=Visibility.Collapsed;
            C<TextBlock>("PreviewLabel").Text="布局示意";
        }
        void UpdateClips() {
            foreach(var name in new[]{"HeaderBlur","InputBlur","SideBlur"}) {
                var band=C<Border>(name);
                var brush=band.Background as VisualBrush;
                if(brush==null || !band.IsArrangeValid || band.ActualWidth<=0 || band.ActualHeight<=0) continue;
                var rect=new Rect(band.TranslatePoint(new Point(),(UIElement)brush.Visual),band.RenderSize);
                if(brush.Viewbox!=rect) brush.Viewbox=rect;
                double radius=name=="InputBlur"?C<Border>("Composer").CornerRadius.TopLeft:0;
                var clip=band.Clip as RectangleGeometry;
                if(clip==null || clip.Rect.Size!=band.RenderSize || clip.RadiusX!=radius)
                    band.Clip=new RectangleGeometry(new Rect(band.RenderSize),radius,radius);
            }
        }
        void Frost(string name,bool enabled,int radius,Visual image=null) {
            var band=C<Border>(name);
            if(!enabled || radius==0) {band.Background=null;band.Effect=null;return;}
            image=image??mainFrame.View;
            var brush=band.Background as VisualBrush;
            if(brush==null || brush.Visual!=image) band.Background=new VisualBrush(image){ViewboxUnits=BrushMappingMode.Absolute};
            var effect=band.Effect as BlurEffect;
            if(effect==null) band.Effect=new BlurEffect {Radius=radius*1.8};
            else if(effect.Radius!=radius*1.8) effect.Radius=radius*1.8;
        }
        void Paint() {
            if(!ready) return;
            var t=Read();
            string tone=light?"#fafafa":"#18191b";
            var preview=C<Grid>("Preview");
            int index=Math.Max(0,C<ComboBox>("Aspect").SelectedIndex);
            preview.Width=new double[]{1182,1280,1440,1920,matched.Width}[index];
            preview.Height=new double[]{847,800,810,1080,matched.Height}[index];
            int menuHeight=index==4?matchedTop:36;
            int barHeight=index==4?matchedBar:46;
            C<Grid>("Shell").Margin=new Thickness(0,menuHeight,0,0);
            C<Border>("MenuBand").Height=menuHeight;
            C<Grid>("ToolbarPreview").Height=barHeight;
            C<Border>("Modes").Height=Math.Min(40,barHeight);
            C<Grid>("ToolbarPreview").Visibility=barHeight>0?Visibility.Visible:Visibility.Collapsed;
            int scene=C<ComboBox>("Scene").SelectedIndex;
            bool home=scene==0, overlays=scene==2;
            foreach(string item in new[]{"Greeting","Modes","Conversation","ChatTitle"})
                C<FrameworkElement>(item).Visibility=!overlays&&home==(item=="Greeting" || item=="Modes")?Visibility.Visible:Visibility.Collapsed;
            var inputRow=C<Grid>("InputRow");
            inputRow.Visibility=overlays?Visibility.Collapsed:Visibility.Visible;
            C<Grid>("OverlayExample").Visibility=overlays?Visibility.Visible:Visibility.Collapsed;
            if(overlays) {
                bool tintOverlay=t.GlobalSurfaces && t.OverlaySurfaces;
                C<Border>("OverlayExampleScrim").Background=Brush("#000000",tintOverlay ? .42 : .30);
                C<Border>("OverlayExampleDialog").Background=Brush(tintOverlay?tone:(light?"#ffffff":"#2b2b33"),tintOverlay ? .97 : 1);
                C<Border>("OverlayExampleMenu").Background=Brush(tintOverlay?tone:(light?"#ffffff":"#363642"),tintOverlay && !SystemParameters.HighContrast ? .78 : 1);
                C<TextBlock>("OverlayExampleState").Text=tintOverlay?"辅助界面配色已开":"原生弹窗与菜单";
            }
            if(index==4&&matchedComposer.HasValue&&Math.Abs(C<Slider>("SideWidth").Value-matchedSide)<1) {
                var box=matchedComposer.Value;
                inputRow.HorizontalAlignment=HorizontalAlignment.Left;
                inputRow.VerticalAlignment=VerticalAlignment.Top;
                inputRow.MaxWidth=Double.PositiveInfinity;
                inputRow.Width=box.Width;
                inputRow.Height=box.Height;
                inputRow.Margin=new Thickness(box.Left-matchedSide-32,box.Top-menuHeight-57,0,0);
            } else {
                inputRow.HorizontalAlignment=HorizontalAlignment.Stretch;
                inputRow.VerticalAlignment=home?VerticalAlignment.Center:VerticalAlignment.Bottom;
                inputRow.Width=Double.NaN;
                inputRow.Height=home?98:52;
                inputRow.MaxWidth=home?640:736;
                inputRow.Margin=home?new Thickness(0,0,0,65):new Thickness(0);
            }
            C<Border>("MenuBand").Background=Brush(tone);
            C<Border>("Modes").Background=Brush(tone,.42);
            int previewSide=(int)C<Slider>("SideWidth").Value;
            previewSide=Math.Max(0,Math.Min(previewSide,(int)preview.Width-260));
            C<TextBlock>("WidthValue").Text=previewSide+" px";
            C<Grid>("Shell").ColumnDefinitions[0].Width=new GridLength(Math.Max(0,Math.Min(previewSide,preview.Width-260)));
            C<StackPanel>("SideList").Visibility=previewSide<80?Visibility.Collapsed:Visibility.Visible;
            C<Border>("Depth").Opacity=t.Divider?1:0;
            preview.Background=Brush(tone);
            TextElement.SetForeground(preview,Brush(light?"#202426":"#ffffff"));
            C<TextBlock>("LightLabel").Text=light?"浅色预览":"深色预览";
            C<ComboBox>("Position").IsEnabled=t.Fit!=2;
            mainFrame.Brush.ImageSource=mainBitmap;
            sideFrame.Brush.ImageSource=t.Mode==1?sideBitmap:t.Mode==0?mainBitmap:null;
            Frame(mainFrame);
            Frame(sideFrame);
            C<Border>("Tint").Background=Brush(tone,t.Veil/100.0);
            C<Border>("SideBase").Background=t.Mode==1?Brush(tone):null;
            C<Grid>("SideTools").Visibility=t.Mode!=2?Visibility.Visible:Visibility.Collapsed;
            C<Grid>("SideTools").IsEnabled=sideFrame.Brush.ImageSource!=null;
            bool sideGlass=t.SideGlass && t.Mode!=2;
            double sideOpacity=sideGlass?1-(1-t.Side/100.0)*(1-t.SideGlassOpacity/100.0):t.Side/100.0;
            C<CheckBox>("SideGlass").IsEnabled=t.Mode!=2;
            C<Border>("SideTint").Background=Brush(tone,t.Mode==2?1:sideOpacity);
            Frost("SideBlur",sideGlass,t.SideBlurRadius,sideFrame.View);
            bool tuneReply=t.Reading>0;
            if(!home && !overlays) {
                var replyFill=tuneReply?Brush(tone,ReduceReplyPreviewTransparency()?1:t.Reading/100.0):null;
                C<Border>("Reply").Background=replyFill;
                var optionExample=C<Border>("ReplyOptionExample");
                optionExample.Background=t.ReplyOptionCards && tuneReply?replyFill:Brush(light?"#202426":"#ffffff",light?.05:.08);
                optionExample.CornerRadius=new CornerRadius(t.ReplyOptionCards && tuneReply?t.Radius:10);
                var fileExample=C<Border>("ReplyFileExample");
                fileExample.Background=t.ReplyFileCards && tuneReply?replyFill:Brush("#ffffff",light?1:.08);
                fileExample.CornerRadius=new CornerRadius(t.ReplyFileCards && tuneReply?t.Radius:12);
            }
            C<Border>("SideLine").Opacity=t.Divider?1:0;
            C<Border>("Selected").BorderBrush=Brush(accents[Math.Max(0,Math.Min(accents.Length-1,accent))],t.Highlight&&!home?1:0);
            C<Border>("Selected").Background=Brush(accents[Math.Max(0,Math.Min(accents.Length-1,accent))],t.Highlight&&!home?0.21:0);
            var input=C<Border>("Composer");
            var bubble=C<Border>("Bubble");
            var header=C<Border>("HeaderTint");
            var opacity=1-(1-t.Veil/100.0)*(1-t.GlassOpacity/100.0);
            header.Background=t.TopGlass && t.Blur>0?Brush(tone,t.Veil/100.0):null;
            header.BorderBrush=null;
            input.Background=t.InputGlass?Brush(tone,t.Blur>0?opacity:t.GlassOpacity/100.0):Brush(light?"#ffffff":"#28292d",.92);
            input.CornerRadius=new CornerRadius(t.InputGlass?t.Radius:8);
            bubble.CornerRadius=new CornerRadius(t.TintBubble?t.Radius:8);
            var tint=Brush(accents[Math.Max(0,Math.Min(accents.Length-1,t.OutgoingAccent<0?accent:t.OutgoingAccent))]).Color;
            var baseColor=Brush(tone).Color;
            // Match CSS color-mix in sRGB with a premultiplied 85%-opaque base.
            double strength=t.OutgoingStrength/100.0;
            double baseWeight=(1-strength)*.85,alpha=strength+baseWeight;
            Func<byte,byte,byte> channel=(accentChannel,baseChannel)=>
                (byte)Math.Round((accentChannel*strength+baseChannel*baseWeight)/alpha);
            var mixed=Color.FromRgb(channel(tint.R,baseColor.R),channel(tint.G,baseColor.G),channel(tint.B,baseColor.B));
            bubble.Background=t.TintBubble?new SolidColorBrush(mixed){Opacity=alpha}:Brush(light?"#eeeeee":"#37373b",.92);
            Frost("HeaderBlur",t.TopGlass,Math.Min(6,t.Blur));
            Frost("InputBlur",t.InputGlass,t.Blur);
            UpdateClips();
            C<Slider>("Blur").IsEnabled=t.TopGlass || t.InputGlass;
            C<Slider>("GlassOpacity").IsEnabled=t.InputGlass;
            C<Slider>("SideBlurRadius").IsEnabled=C<Slider>("SideGlassOpacity").IsEnabled=sideGlass;
            C<TextBlock>("SideBlurRadiusValue").Text=t.SideBlurRadius+" px";
            C<TextBlock>("SideGlassOpacityValue").Text=t.SideGlassOpacity+"%";
            C<Slider>("Radius").IsEnabled=t.TintBubble || t.InputGlass || tuneReply && (t.ReplyOptionCards || t.ReplyFileCards);
            C<TextBlock>("BlurValue").Text=t.Blur+" px";
            C<TextBlock>("GlassOpacityValue").Text=t.GlassOpacity+"%";
            C<TextBlock>("RadiusValue").Text=t.Radius+" px";
            C<Slider>("Side").IsEnabled=t.Mode!=2;
            C<TextBlock>("VeilValue").Text=t.Veil+"%";
            C<TextBlock>("SideValue").Text=t.Mode==2?"纯色":t.Side+"%";
            C<TextBlock>("ReadingValue").Text=t.Reading+"%";
            C<Button>("PickSide").Content=t.Mode==1 && side!=null?"更换图片":"单独选图";
            C<ComboBox>("OutgoingAccent").IsEnabled=t.TintBubble;
            C<Slider>("OutgoingStrength").IsEnabled=t.TintBubble;
            C<TextBlock>("OutgoingStrengthValue").Text=t.OutgoingStrength+"%";
            int i=0;
            foreach(Button b in C<WrapPanel>("Colors").Children) {
                bool selected=i==accent;
                b.BorderBrush=Brush(selected?"#148476":"#ffffff");
                b.BorderThickness=new Thickness(selected?2:1);
                var grid=b.Content as Grid;
                if(grid!=null && grid.Children.Count>1)
                    grid.Children[1].Visibility=selected?Visibility.Visible:Visibility.Collapsed;
                AutomationProperties.SetName(b,"强调色："+Accents.Names[i]+(selected?"，已选中":""));
                i++;
            }
            ScheduleCapture();
        }
        DateTime statusHoldUntil;
        // Polling status (connection refresh) must not overwrite a recent
        // transient result (import/template/undo/draft) for a few seconds.
        internal void PollStatus(string message) {
            if(DateTime.Now<statusHoldUntil) return;
            Status(message);
            statusHoldUntil=DateTime.MinValue;
        }
        internal void Status(string message) {
            statusHoldUntil=DateTime.Now.AddSeconds(6);
            C<TextBlock>("Status").Text=message;
            C<TextBlock>("Status").ToolTip=message;
            bool failed=message.Contains("失败")||message.Contains("错误")||message.Contains("不支持")||message.Contains("未识别")||message.Contains("无法")||
                message.Contains("拦截")||message.Contains("冲突")||message.Contains("尚未确认");
            bool pausedState=message.Contains("已暂停")||message.Contains("仍暂停")||message.Contains("敏感暂停");
            bool ok=!failed&&!pausedState&&(message.StartsWith("已")||message.Contains("成功")||message.Contains("欢迎"));
            C<System.Windows.Shapes.Ellipse>("Dot").Fill=Brush(failed?"#C0392B":ok?"#0E997E":"#CB8034");
            C<TextBlock>("Status").Foreground=Brush(failed?"#8E2418":"#415659");
        }
    }
}
