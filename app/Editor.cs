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
    internal class Editor {
        internal readonly Window Window=(Window)XamlReader.Parse(Theme.Resource("Window.xaml"));
        readonly string[] accents={"#17b697","#4798f5","#e48442","#e3679a"};
        string photo,side;
        BitmapSource mainBitmap,sideBitmap;
        sealed class PhotoFrame {
            public double X,Y;
            public readonly Border View;
            public readonly Slider Zoom;
            public readonly TextBlock Label;
            public readonly ImageBrush Brush=new ImageBrush {Stretch=Stretch.Fill,ViewportUnits=BrushMappingMode.RelativeToBoundingBox};
            public PhotoFrame(Editor editor,string view,string prefix) {
                View=editor.Get<Border>(view);
                Zoom=editor.Get<Slider>(prefix+"Zoom");
                Label=editor.Get<TextBlock>(prefix+"ZoomValue");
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
                    e.Handled=true;
                };
                editor.Get<Button>(prefix+"Recenter").Click+=delegate {editor.ResetFrame(this);};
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
        static SolidColorBrush Brush(string color,double opacity=1) {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)){Opacity=opacity};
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
            var icon=System.Drawing.Icon.ExtractAssociatedIcon(Setup.Binary);
            Window.Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            Get<Image>("Mark").Source=Window.Icon;
            icon.Dispose();
            var preview=Get<Grid>("Preview");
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
            preview.PreviewMouseWheel+=(s,e)=>{
                if(!preview.IsMouseCaptured) SelectPhoto(e.GetPosition(preview));
                ZoomBy(Math.Sign(e.Delta)*5,e.GetPosition(active.View));
                e.Handled=true;
            };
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
            Get<Button>("Smaller").Click+=delegate {active=mainFrame;ZoomBy(-5,null);};
            Get<Button>("Larger").Click+=delegate {active=mainFrame;ZoomBy(5,null);};
            var names=new string[]{"薄荷绿","晴空蓝","琥珀橙","玫瑰粉"};
            for(int i=0;i<4;i++) {
                int index=i;
                var b=new Button {Width=26,Height=26,Padding=new Thickness(0),Margin=new Thickness(3,0,0,0),ToolTip=names[i],
                    Content=new System.Windows.Shapes.Ellipse { Width=16,Height=16,Fill=Brush(accents[i]) }};
                AutomationProperties.SetName(b,"强调色："+names[i]);
                b.Click+=delegate {accent=index;Paint();};
                Get<StackPanel>("Colors").Children.Add(b);
            }

            Load(saved);
            Window.AddHandler(RangeBase.ValueChangedEvent,new RoutedPropertyChangedEventHandler<double>((s,e)=>Paint()));
            Window.AddHandler(Selector.SelectionChangedEvent,new SelectionChangedEventHandler((s,e)=>{
                if(ready && (e.OriginalSource==Get<ComboBox>("Position") || e.OriginalSource==Get<ComboBox>("Fit"))) mainFrame.X=0;
                if(ready && e.OriginalSource==Get<ComboBox>("Fit")) mainFrame.Y=0;
                if(ready && e.OriginalSource==Get<ComboBox>("Mode")) {
                    active=mainFrame;
                    if(Get<ComboBox>("Mode").SelectedIndex==1 && side==null) {
                        side=photo;
                        sideBitmap=mainBitmap;
                    }
                }
                Paint();
            }));
            Window.AddHandler(ToggleButton.CheckedEvent,new RoutedEventHandler((s,e)=>Paint()));
            Window.AddHandler(ToggleButton.UncheckedEvent,new RoutedEventHandler((s,e)=>Paint()));
            Get<Button>("Match").Click+=async delegate {
                if(Loading)return;
                Loading=true;
                Get<Button>("Match").IsEnabled=false;
                int[] current=null;
                Size size=new Size();
                try {
                    current=await Task.Run(()=>Desktop.Measure());
                    size=current==null?Desktop.ClientSize(true):new Size(current[0],current[1]);
                }catch(Exception){size=Desktop.ClientSize(true);}
                finally {Loading=false;Get<Button>("Match").IsEnabled=true;}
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
                    if(current[7]>0&&current[8]>0)matchedComposer=new Rect(current[5],current[6],current[7],current[8]);
                }
                matched=size;
                Get<Slider>("SideWidth").Maximum=Math.Max(259,size.Width-260);
                Get<Slider>("SideWidth").Value=matchedSide;
                if(current==null)Status("仅匹配系统窗口大小。连接后可匹配侧栏和顶栏。");
                else Status("已匹配尺寸 · 侧栏 "+matchedSide+" px · 工具栏 "+matchedBar+" px"+
                    (matchedComposer.HasValue?" · 已匹配输入框矩形（示意）":" · 输入框仍用示意位置"));
                var item=Get<ComboBoxItem>("Matched");
                item.Content=size.Width+" × "+size.Height;
                item.Visibility=Visibility.Visible;
                Get<ComboBox>("Aspect").SelectedIndex=4;
                Paint();
            };
            Get<Button>("Light").Click+=delegate {light=!light;Paint();};
            Get<Button>("Pick").Click+=delegate {Pick(false);};
            Get<Button>("PickSide").Click+=delegate {Pick(true);};
            Window.PreviewDragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
            Window.Drop+=(s,e)=>{
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                Point point=e.GetPosition(sideFrame.View);
                bool overSide=point.X>=0 && point.X<sideFrame.View.ActualWidth && point.Y>=0 && point.Y<sideFrame.View.ActualHeight;
                if(files!=null && files.Length>0) Import(files[0],Get<Button>("PickSide").IsMouseOver ||
                    (overSide && Get<ComboBox>("Mode").SelectedIndex==1));
            };
        }
        internal void SelectPhoto(Point pointer) {
            active=Get<ComboBox>("Mode").SelectedIndex!=2 && sideFrame.Brush.ImageSource!=null &&
                pointer.Y>=Get<Grid>("Shell").Margin.Top && pointer.X<sideFrame.View.ActualWidth ? sideFrame : mainFrame;
        }
        double HorizontalAnchor(PhotoFrame frame) {
            return frame==sideFrame || Get<ComboBox>("Fit").SelectedIndex==2 ? 0.5 : Get<ComboBox>("Position").SelectedIndex*.5;
        }
        Size PhotoSize(PhotoFrame frame,double zoom) {
            var view=frame.View;
            var bitmap=frame==sideFrame && Get<ComboBox>("Mode").SelectedIndex==1?sideBitmap:mainBitmap;
            double w=view.ActualWidth,h=view.ActualHeight;
            if(bitmap==null || w<=0 || h<=0) return new Size(0,0);
            int fit=frame==sideFrame?0:Get<ComboBox>("Fit").SelectedIndex;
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
        }
        void ResetFrame(PhotoFrame frame) {
            if(frame==mainFrame) Get<ComboBox>("Position").SelectedIndex=1;
            frame.Zoom.Value=100;
            frame.X=frame.Y=0;
            Frame(frame);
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
        void Load(Theme t) {
            ready=false;
            bool empty=t==null;
            if(empty) t=DefaultTheme();
            photo=t.Picture; side=t.Panel; accent=t.Accent;
            mainBitmap=photo==null?null:t.GetDecoded(photo);
            sideBitmap=side==photo?mainBitmap:side==null?null:t.GetDecoded(side);
            Get<TextBlock>("FileLabel").Text=empty?(photo==null?"尚未选择图片":"Windows 系统壁纸"):"已保存的本地背景";
            Get<ComboBox>("Fit").SelectedIndex=t.Fit;
            Get<ComboBox>("Position").SelectedIndex=t.Position;
            active=mainFrame;
            mainFrame.Zoom.Value=t.Zoom;
            mainFrame.X=t.PanX; mainFrame.Y=t.PanY;
            sideFrame.Zoom.Value=t.SideZoom;
            sideFrame.X=t.SidePanX; sideFrame.Y=t.SidePanY;
            Get<ComboBox>("Mode").SelectedIndex=t.Mode;
            Get<Slider>("Veil").Value=t.Veil;
            Get<Slider>("Side").Value=t.Side;
            Get<Slider>("SideWidth").Value=259;
            Get<Slider>("Reading").Value=t.Reading;
            Get<CheckBox>("Start").IsChecked=t.Start;
            Get<CheckBox>("OpenOnLogin").IsChecked=t.OpenOnLogin;
            Get<CheckBox>("Highlight").IsChecked=t.Highlight;
            Get<CheckBox>("Hover").IsChecked=t.Hover;
            Get<CheckBox>("Divider").IsChecked=t.Divider;
            Get<CheckBox>("TopGlass").IsChecked=t.TopGlass;
            Get<CheckBox>("InputGlass").IsChecked=t.InputGlass;
            Get<CheckBox>("TintBubble").IsChecked=t.TintBubble;
            Get<ComboBox>("OutgoingAccent").SelectedIndex=t.OutgoingAccent+1;
            Get<Slider>("OutgoingStrength").Value=t.OutgoingStrength;
            Get<CheckBox>("SideGlass").IsChecked=t.SideGlass;
            Get<CheckBox>("GlobalSurfaces").IsChecked=t.GlobalSurfaces;
            Get<CheckBox>("ReplyOptionCards").IsChecked=t.ReplyOptionCards;
            Get<CheckBox>("ReplyFileCards").IsChecked=t.ReplyFileCards;
            Get<CheckBox>("CatalogSurfaces").IsChecked=t.CatalogSurfaces;
            Get<CheckBox>("OverlaySurfaces").IsChecked=t.OverlaySurfaces;
            Get<Slider>("SideBlurRadius").Value=t.SideBlurRadius;
            Get<Slider>("SideGlassOpacity").Value=t.SideGlassOpacity;
            Get<Slider>("Blur").Value=t.Blur;
            Get<Slider>("GlassOpacity").Value=t.GlassOpacity;
            Get<Slider>("Radius").Value=t.Radius;
            ready=true;
            Paint();
        }
        internal void Reset() { Load(null); }
        internal Theme Read() {
            return new Theme { Picture=photo,Panel=side,Accent=accent,
                Zoom=(int)mainFrame.Zoom.Value,PanX=mainFrame.X,PanY=mainFrame.Y,
                SideZoom=(int)sideFrame.Zoom.Value,SidePanX=sideFrame.X,SidePanY=sideFrame.Y,
                Fit=Get<ComboBox>("Fit").SelectedIndex,Position=Get<ComboBox>("Position").SelectedIndex,
                Mode=Get<ComboBox>("Mode").SelectedIndex,Veil=(int)Get<Slider>("Veil").Value,
                TopGlass=Get<CheckBox>("TopGlass").IsChecked==true,InputGlass=Get<CheckBox>("InputGlass").IsChecked==true,
                TintBubble=Get<CheckBox>("TintBubble").IsChecked==true,SideGlass=Get<CheckBox>("SideGlass").IsChecked==true,
                OutgoingAccent=Math.Max(0,Get<ComboBox>("OutgoingAccent").SelectedIndex)-1,
                OutgoingStrength=(int)Get<Slider>("OutgoingStrength").Value,
                GlobalSurfaces=Get<CheckBox>("GlobalSurfaces").IsChecked==true,
                ReplyOptionCards=Get<CheckBox>("ReplyOptionCards").IsChecked==true,
                ReplyFileCards=Get<CheckBox>("ReplyFileCards").IsChecked==true,
                CatalogSurfaces=Get<CheckBox>("CatalogSurfaces").IsChecked==true,
                OverlaySurfaces=Get<CheckBox>("OverlaySurfaces").IsChecked==true,
                Blur=(int)Get<Slider>("Blur").Value,GlassOpacity=(int)Get<Slider>("GlassOpacity").Value,
                SideBlurRadius=(int)Get<Slider>("SideBlurRadius").Value,SideGlassOpacity=(int)Get<Slider>("SideGlassOpacity").Value,
                Radius=(int)Get<Slider>("Radius").Value,
                Side=(int)Get<Slider>("Side").Value,Reading=(int)Get<Slider>("Reading").Value,
                Start=Get<CheckBox>("Start").IsChecked==true,Highlight=Get<CheckBox>("Highlight").IsChecked==true,
                OpenOnLogin=Get<CheckBox>("Start").IsChecked==true && Get<CheckBox>("OpenOnLogin").IsChecked==true,
                Hover=Get<CheckBox>("Hover").IsChecked==true,Divider=Get<CheckBox>("Divider").IsChecked==true };
        }
        void Pick(bool panel) {
            var dialog=new Microsoft.Win32.OpenFileDialog {Title=panel?"选择侧边栏图片":"选择聊天背景",
                Filter="图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.gif;*.tiff|所有文件|*.*"};
            if(dialog.ShowDialog(Window)==true) Import(dialog.FileName,panel);
        }
        async void Import(string path,bool panel) {
            if(Loading || !Get<Grid>("Canvas").IsEnabled) return;
            Loading=true;Get<Grid>("Canvas").IsEnabled=false;
            try {
                var imported=await Task.Run(()=>{
                    string jpeg=Theme.Import(path,panel?2048:3840);
                    return Tuple.Create(jpeg,Theme.Decode(jpeg));
                });
                var data=imported.Item1;
                var bitmap=imported.Item2;
                if(panel) {side=data;sideBitmap=bitmap;Get<ComboBox>("Mode").SelectedIndex=1;}
                else {
                    photo=data;mainBitmap=bitmap;Get<TextBlock>("FileLabel").Text=Path.GetFileName(path);
                    if(Get<ComboBox>("Mode").SelectedIndex==1 && side==null) {
                        side=photo;
                        sideBitmap=mainBitmap;
                    }
                }
                active=panel?sideFrame:mainFrame;
                ResetFrame(active);
                Paint();
            } catch(Exception) { MessageBox.Show(Window,"无法读取图片。请选用 64 MB 以内的 JPG、PNG 或系统支持的图片。","Mist"); }
            finally {Loading=false;Get<Grid>("Canvas").IsEnabled=true;}
        }
        WindowMirror mirror;
        internal bool StartMirror(Action onLost) {
            StopMirror();
            var area=Get<Border>("LiveArea");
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
            Get<TextBlock>("PreviewLabel").Text="实窗 · 试用";
            return true;
        }
        internal void StopMirror() {
            if(mirror!=null){mirror.Dispose();mirror=null;}
            Get<Border>("LiveArea").Visibility=Visibility.Collapsed;
            Get<TextBlock>("PreviewLabel").Text="布局示意";
        }
        void UpdateClips() {
            foreach(var name in new[]{"HeaderBlur","InputBlur","SideBlur"}) {
                var band=Get<Border>(name);
                var brush=band.Background as VisualBrush;
                if(brush==null || !band.IsArrangeValid || band.ActualWidth<=0 || band.ActualHeight<=0) continue;
                var rect=new Rect(band.TranslatePoint(new Point(),(UIElement)brush.Visual),band.RenderSize);
                if(brush.Viewbox!=rect) brush.Viewbox=rect;
                double radius=name=="InputBlur"?Get<Border>("Composer").CornerRadius.TopLeft:0;
                var clip=band.Clip as RectangleGeometry;
                if(clip==null || clip.Rect.Size!=band.RenderSize || clip.RadiusX!=radius)
                    band.Clip=new RectangleGeometry(new Rect(band.RenderSize),radius,radius);
            }
        }
        void Frost(string name,bool enabled,int radius,Visual image=null) {
            var band=Get<Border>(name);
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
            var preview=Get<Grid>("Preview");
            int index=Math.Max(0,Get<ComboBox>("Aspect").SelectedIndex);
            preview.Width=new double[]{1182,1280,1440,1920,matched.Width}[index];
            preview.Height=new double[]{847,800,810,1080,matched.Height}[index];
            int menuHeight=index==4?matchedTop:36;
            int barHeight=index==4?matchedBar:46;
            Get<Grid>("Shell").Margin=new Thickness(0,menuHeight,0,0);
            Get<Border>("MenuBand").Height=menuHeight;
            Get<Grid>("ToolbarPreview").Height=barHeight;
            Get<Border>("Modes").Height=Math.Min(40,barHeight);
            Get<Grid>("ToolbarPreview").Visibility=barHeight>0?Visibility.Visible:Visibility.Collapsed;
            int scene=Get<ComboBox>("Scene").SelectedIndex;
            bool home=scene==0, overlays=scene==2;
            foreach(string item in new[]{"Greeting","Modes","Conversation","ChatTitle"})
                Get<FrameworkElement>(item).Visibility=!overlays&&home==(item=="Greeting" || item=="Modes")?Visibility.Visible:Visibility.Collapsed;
            var inputRow=Get<Grid>("InputRow");
            inputRow.Visibility=overlays?Visibility.Collapsed:Visibility.Visible;
            Get<Grid>("OverlayExample").Visibility=overlays?Visibility.Visible:Visibility.Collapsed;
            if(overlays) {
                bool tintOverlay=t.GlobalSurfaces && t.OverlaySurfaces;
                Get<Border>("OverlayExampleScrim").Background=Brush("#000000",tintOverlay ? .42 : .30);
                Get<Border>("OverlayExampleDialog").Background=Brush(tintOverlay?tone:(light?"#ffffff":"#2b2b33"),tintOverlay ? .97 : 1);
                Get<Border>("OverlayExampleMenu").Background=Brush(tintOverlay?tone:(light?"#ffffff":"#363642"),tintOverlay && !SystemParameters.HighContrast ? .78 : 1);
                Get<TextBlock>("OverlayExampleState").Text=tintOverlay?"辅助界面配色已开":"原生弹窗与菜单";
            }
            if(index==4&&matchedComposer.HasValue&&Math.Abs(Get<Slider>("SideWidth").Value-matchedSide)<1) {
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
            Get<Border>("MenuBand").Background=Brush(tone);
            Get<Border>("Modes").Background=Brush(tone,.42);
            int previewSide=(int)Get<Slider>("SideWidth").Value;
            previewSide=Math.Min(previewSide,(int)preview.Width-260);
            Get<TextBlock>("WidthValue").Text=previewSide+" px";
            Get<Grid>("Shell").ColumnDefinitions[0].Width=new GridLength(Math.Min(previewSide,preview.Width-260));
            Get<StackPanel>("SideList").Visibility=previewSide<80?Visibility.Collapsed:Visibility.Visible;
            Get<Border>("Depth").Opacity=t.Divider?1:0;
            preview.Background=Brush(tone);
            TextElement.SetForeground(preview,Brush(light?"#202426":"#ffffff"));
            Get<TextBlock>("LightLabel").Text=light?"浅色预览":"深色预览";
            Get<ComboBox>("Position").IsEnabled=t.Fit!=2;
            mainFrame.Brush.ImageSource=mainBitmap;
            sideFrame.Brush.ImageSource=t.Mode==1?sideBitmap:t.Mode==0?mainBitmap:null;
            Frame(mainFrame);
            Frame(sideFrame);
            Get<Border>("Tint").Background=Brush(tone,t.Veil/100.0);
            Get<Border>("SideBase").Background=t.Mode==1?Brush(tone):null;
            Get<Grid>("SideTools").Visibility=t.Mode!=2?Visibility.Visible:Visibility.Collapsed;
            Get<Grid>("SideTools").IsEnabled=sideFrame.Brush.ImageSource!=null;
            bool sideGlass=t.SideGlass && t.Mode!=2;
            double sideOpacity=sideGlass?1-(1-t.Side/100.0)*(1-t.SideGlassOpacity/100.0):t.Side/100.0;
            Get<CheckBox>("SideGlass").IsEnabled=t.Mode!=2;
            Get<Border>("SideTint").Background=Brush(tone,t.Mode==2?1:sideOpacity);
            Frost("SideBlur",sideGlass,t.SideBlurRadius,sideFrame.View);
            bool tuneReply=t.Reading>0;
            if(!home && !overlays) {
                var replyFill=tuneReply?Brush(tone,ReduceReplyPreviewTransparency()?1:t.Reading/100.0):null;
                Get<Border>("Reply").Background=replyFill;
                var optionExample=Get<Border>("ReplyOptionExample");
                optionExample.Background=t.ReplyOptionCards && tuneReply?replyFill:Brush(light?"#202426":"#ffffff",light?.05:.08);
                optionExample.CornerRadius=new CornerRadius(t.ReplyOptionCards && tuneReply?t.Radius:10);
                var fileExample=Get<Border>("ReplyFileExample");
                fileExample.Background=t.ReplyFileCards && tuneReply?replyFill:Brush("#ffffff",light?1:.08);
                fileExample.CornerRadius=new CornerRadius(t.ReplyFileCards && tuneReply?t.Radius:12);
            }
            Get<Border>("SideLine").Opacity=t.Divider?1:0;
            Get<Border>("Selected").BorderBrush=Brush(accents[accent],t.Highlight&&!home?1:0);
            Get<Border>("Selected").Background=Brush(accents[accent],t.Highlight&&!home?0.21:0);
            var input=Get<Border>("Composer");
            var bubble=Get<Border>("Bubble");
            var header=Get<Border>("HeaderTint");
            var opacity=1-(1-t.Veil/100.0)*(1-t.GlassOpacity/100.0);
            header.Background=t.TopGlass && t.Blur>0?Brush(tone,t.Veil/100.0):null;
            header.BorderBrush=null;
            input.Background=t.InputGlass?Brush(tone,t.Blur>0?opacity:t.GlassOpacity/100.0):Brush(light?"#ffffff":"#28292d",.92);
            input.CornerRadius=new CornerRadius(t.InputGlass?t.Radius:8);
            bubble.CornerRadius=new CornerRadius(t.TintBubble?t.Radius:8);
            var tint=Brush(accents[t.OutgoingAccent<0?accent:t.OutgoingAccent]).Color;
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
            Get<Slider>("Blur").IsEnabled=t.TopGlass || t.InputGlass;
            Get<Slider>("GlassOpacity").IsEnabled=t.InputGlass;
            Get<Slider>("SideBlurRadius").IsEnabled=Get<Slider>("SideGlassOpacity").IsEnabled=sideGlass;
            Get<TextBlock>("SideBlurRadiusValue").Text=t.SideBlurRadius+" px";
            Get<TextBlock>("SideGlassOpacityValue").Text=t.SideGlassOpacity+"%";
            Get<Slider>("Radius").IsEnabled=t.TintBubble || t.InputGlass || tuneReply && (t.ReplyOptionCards || t.ReplyFileCards);
            Get<TextBlock>("BlurValue").Text=t.Blur+" px";
            Get<TextBlock>("GlassOpacityValue").Text=t.GlassOpacity+"%";
            Get<TextBlock>("RadiusValue").Text=t.Radius+" px";
            Get<Slider>("Side").IsEnabled=t.Mode!=2;
            Get<TextBlock>("VeilValue").Text=t.Veil+"%";
            Get<TextBlock>("SideValue").Text=(t.Mode==2?100:t.Side)+"%";
            Get<TextBlock>("ReadingValue").Text=t.Reading+"%";
            Get<Button>("PickSide").Content=t.Mode==1 && side!=null?"更换图片":"单独选图";
            Get<ComboBox>("OutgoingAccent").IsEnabled=t.TintBubble;
            Get<Slider>("OutgoingStrength").IsEnabled=t.TintBubble;
            Get<TextBlock>("OutgoingStrengthValue").Text=t.OutgoingStrength+"%";
            int i=0;
            foreach(Button b in Get<StackPanel>("Colors").Children)
                b.BorderBrush=Brush(i++==accent?"#148476":"#ffffff");
        }
        internal void Status(string message) {
            Get<TextBlock>("Status").Text=message;
            Get<TextBlock>("Status").ToolTip=message;
            Get<System.Windows.Shapes.Ellipse>("Dot").Fill=Brush(message.StartsWith("已")&&!message.Contains("未识别")&&!message.Contains("不支持")?"#0E997E":"#CB8034");
        }
    }
}
