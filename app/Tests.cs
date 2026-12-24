using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
namespace Mist {
    internal static class Tests {
        static void Require(bool ok, string text) {
            if (!ok) throw new Exception(text);
            Console.WriteLine("PASS "+text);
        }
        [STAThread]
        static int Main(string[] args) {
            try {
                if(args.Length==1 && (args[0]=="--watch" || args[0]=="--simulate-settings")) return Session(args[0]=="--watch");
                Run(args);return 0;
            } catch(Exception e) {Console.Error.WriteLine(e); return 1;}
        }
        const string TestKey="mist-test-session";
        static int Session(bool auto) {
            var sandbox=Environment.GetEnvironmentVariable("MIST_TEST_DIR");
            if(string.IsNullOrEmpty(sandbox)) return 2;
            var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var studio=new Studio(new Setup(sandbox),TestKey);
            var wait=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(100)};
            int ticks=0;
            app.Exit+=delegate {studio.DisposeTray();};
            app.Startup+=delegate{
                studio.Start(auto,false);
                if(!auto) {
                    var button=(Button)studio.SettingsWindow.FindName("Apply");
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                wait.Start();
            };
            wait.Tick+=delegate {
                if(studio.LastStatus.StartsWith("已应用")) {
                    if(!auto) studio.SettingsWindow.Close();
                    if(studio.SettingsWindow==null) app.Shutdown(0);
                }
                if(++ticks>180) {Console.Error.WriteLine(studio.LastStatus);app.Shutdown(2);}
            };
            return app.Run();
        }
        static void SessionTest() {
            var dir=Path.GetFullPath("session-"+Guid.NewGuid().ToString("N"));
            var setup=new Setup(dir);
            Environment.SetEnvironmentVariable("MIST_TEST_DIR",dir);
            try {
                using(var p=Process.Start(new ProcessStartInfo(Setup.Binary,"--simulate-settings"){UseShellExecute=false,CreateNoWindow=true})) {
                    Require(p.WaitForExit(25000) && p.ExitCode==0,"save from actual settings, close window and exit process");
                }
                var saved=Theme.Load(setup.State);
                Require(saved.Start && File.Exists(setup.Startup),"saved preference and login link");
                Desktop.Sync(null,TestKey);
                using(var p=Process.Start(new ProcessStartInfo(setup.Startup){UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden})) {
                    Require(p!=null && p.WaitForExit(25000) && p.ExitCode==0,"cold start using actual sandbox login link, restore to live client");
                }
            } finally {
                Environment.SetEnvironmentVariable("MIST_TEST_DIR",null);
                Desktop.Sync(null,TestKey);
                setup.Remove();
                try { if(Directory.Exists(dir)) Directory.Delete(dir,true); } catch(Exception) {}
            }
        }
        static void Shot(Editor editor, int w, int h, string file) {
            var canvas=editor.Get<Grid>("Canvas");
            canvas.Measure(new Size(w,h));canvas.Arrange(new Rect(0,0,w,h));canvas.UpdateLayout();
            var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            image.Render(canvas);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            using(var s=File.Create(file)) png.Save(s);
        }
        static Rect View(Editor editor) {
            return ((ImageBrush)editor.Get<Border>("Wall").Background).Viewport;
        }
        static Rect SideView(Editor editor) {
            return ((ImageBrush)editor.Get<Border>("SidePic").Background).Viewport;
        }
        static void TestSidebar(Editor original,string panel,string path) {
            var t=original.Read();
            t.Mode=1;t.Panel=panel;t.Side=42;t.Zoom=115;t.PanX=-.03;
            var editor=new Editor(t);
            editor.Status(original.Get<TextBlock>("Status").Text);
            editor.Get<RadioButton>("PanelTab").IsChecked=true;
            Shot(editor,952,703,"sidebar-before.png");
            var slot=editor.Get<Border>("SidePic");
            double w=slot.ActualWidth,h=slot.ActualHeight;
            var main=View(editor);
            var initial=SideView(editor);
            var pointer=new Point(w*.36,h*.64);
            editor.SelectPhoto(pointer);
            editor.ZoomBy(45,pointer);
            var zoom=SideView(editor);
            Require(Math.Abs(zoom.Width/initial.Width-1.45)<.003 &&
                Math.Abs((.36-zoom.X)/zoom.Width-(.36-initial.X)/initial.Width)<.003 &&
                Math.Abs((.64-zoom.Y)/zoom.Height-(.64-initial.Y)/initial.Height)<.003,"sidebar zoom stays on pointer");
            editor.MovePhoto(-32,16);
            var moved=SideView(editor);
            Require(View(editor)==main && Math.Abs((moved.X-zoom.X)*w+32)<.003 &&
                Math.Abs((moved.Y-zoom.Y)*h-16)<.003,"pan sidebar independently");
            editor.Read().Save(path);
            var restored=new Editor(Theme.Load(path));
            restored.Status(original.Get<TextBlock>("Status").Text);
            restored.Get<RadioButton>("PanelTab").IsChecked=true;
            Shot(restored,952,703,"sidebar.png");
            var actual=SideView(restored);
            Require(Math.Abs(actual.X-moved.X)<.003 && Math.Abs(actual.Y-moved.Y)<.003 &&
                restored.Read().SideZoom==145 && View(restored)==main,"restore independent sidebar and main settings");
            editor.SelectPhoto(new Point(w+5,h/2));
            editor.MovePhoto(12,-2);
            Require(SideView(editor)==moved && View(editor)!=main,"main drag leaves sidebar alone");
            editor.Get<ComboBox>("Mode").SelectedIndex=0;
            Require(editor.Get<Grid>("SideTools").Visibility==Visibility.Visible,"same image uses independent framing");
            editor.Get<ComboBox>("Mode").SelectedIndex=1;
            Require(SideView(editor)==moved,"sidebar framing survives mode switches");
            editor.Get<Slider>("SideZoom").Value=205;
            Require(editor.Read().SideZoom==205 && editor.Read().Zoom==115,"separate sliders");
            var shiftedMain=View(editor);
            editor.Get<Button>("SideRecenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(SideView(editor)==initial && View(editor)==shiftedMain,"reset only sidebar");
            editor.SelectPhoto(pointer);
            editor.ZoomBy(-500,null);
            editor.MovePhoto(9999,-9999);
            Require(editor.Read().SideZoom==100 && SideView(editor).Contains(new Rect(0,0,1,1)),"sidebar lower bound and drag guard");
            editor.ZoomBy(500,null);
            Require(editor.Read().SideZoom==500,"sidebar upper bound");
            Shot(restored,789,511,"sidebar-small.png");
            t.Panel=t.Picture;
            var repeated=new Editor(t);
            var a=(ImageBrush)repeated.Get<Border>("Wall").Background;
            var b=(ImageBrush)repeated.Get<Border>("SidePic").Background;
            Require(ReferenceEquals(a.ImageSource,b.ImageSource),"one decoded bitmap for identical saved images");
            var shared=new Editor(original.Read());
            shared.Get<ComboBox>("Mode").SelectedIndex=1;
            Require(shared.Read().Panel!=null && shared.Read().Panel==shared.Read().Picture,
                "independent crop of main image without another file selection");
        }
        static void TestFrame(Editor editor,string path) {
            var preview=editor.Get<Border>("Wall");
            double w=preview.ActualWidth,h=preview.ActualHeight;
            var initial=View(editor);
            var legacy=Theme.Json().Deserialize<Theme>("{\"Position\":2}");
            Require(legacy.Zoom==100 && legacy.PanX==0 && legacy.PanY==0 &&
                legacy.SideZoom==100 && legacy.SidePanX==0 && legacy.SidePanY==0,"earlier themes keep original size and position");
            editor.Get<ComboBox>("Fit").SelectedIndex=2;
            editor.ZoomBy(100,null);
            editor.MovePhoto(w,h);
            editor.ZoomBy(-100,null);
            Require(editor.Read().PanX==0 && editor.Read().PanY==0,"zoom-out discards invisible pan offsets");
            editor.ZoomBy(100,null);
            var centered=View(editor);
            Require(Math.Abs(centered.X+.5)<.003 && Math.Abs(centered.Y+.5)<.003,"zoom-in stays centered after hitting an edge");
            editor.Get<Button>("Recenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.Get<ComboBox>("Fit").SelectedIndex=0;
            editor.ZoomBy(50,new Point(w*.7,h*.55));
            var enlarged=View(editor);
            Require(Math.Abs(enlarged.Width/initial.Width-1.5)<.003 &&
                Math.Abs((.7-enlarged.X)/enlarged.Width-(.7-initial.X)/initial.Width)<.003 &&
                Math.Abs((.55-enlarged.Y)/enlarged.Height-(.55-initial.Y)/initial.Height)<.003,"cursor-centered zoom");
            editor.MovePhoto(-42,26);
            var shifted=View(editor);
            Require(shifted.Contains(new Rect(.001,.001,.998,.998)) && shifted!=enlarged,"two-axis pan");
            editor.Read().Save(path);
            var restored=new Editor(Theme.Load(path));
            restored.Status(editor.Get<TextBlock>("Status").Text);
            Shot(restored,952,671,"zoom.png");
            var actual=View(restored);
            Require(Math.Abs(actual.X-shifted.X)<.003 && Math.Abs(actual.Y-shifted.Y)<.003 &&
                restored.Read().Zoom==150,"reopen with zoom and both offsets");
            editor.Get<Slider>("Zoom").Value=240;
            Require(editor.Read().Zoom==240 && Math.Abs(View(editor).Width/initial.Width-2.4)<.003,"slider");
            editor.ZoomBy(500,null);
            Require(editor.Read().Zoom==500,"upper limit");
            editor.ZoomBy(-500,null);
            editor.MovePhoto(-10000,10000);
            Require(editor.Read().Zoom==100 && View(editor).Contains(new Rect(0,0,1,1)),"lower limit and drag guard");
            editor.Get<Button>("Recenter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(View(editor)==initial && editor.Read().Zoom==100,"reset");
        }
        static void CreateForeignLink(string path) {
            // Use an ordinary, existing Windows target; do not use the helper
            // being tested to create fixtures it must deliberately not own.
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try {
                dynamic link=shell.CreateShortcut(path);
                try {
                    link.TargetPath=Path.Combine(Environment.SystemDirectory,"cmd.exe");
                    link.Arguments="/d /c exit";
                    link.Save();
                } finally {System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);}
            } finally {System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);}
            Require(File.Exists(path),"foreign shortcut fixture created without using Mist writer");
        }
        static void Run(string[] args) {
            var img=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Web\Wallpaper\Windows\img0.jpg");
            var t=new Theme { Picture=Theme.Import(img,1920),Panel=Theme.Import(img,640),Mode=1 };
            var path=Path.GetFullPath("test-"+Guid.NewGuid().ToString("N")+".json");
            try {
                t.Save(path);
                t.Side=72;
                t.Save(path);
                t=Theme.Load(path);
                Require(t.Side==72 && Theme.Decode(t.Picture).PixelWidth<=1920 && Theme.Decode(t.Panel).PixelWidth<=640,"photo cache, size cap, atomic update, reload");
                var target=new Desktop.Target {id=new string('A',32),url="app://-/index.html",type="page"};
                Require(Desktop.IsMain(target),"desktop");
                target.url+="?initialRoute=/avatar-overlay";
                Require(!Desktop.IsMain(target),"ignore overlay");
                target.url="https://chatgpt.com/";
                Require(!Desktop.IsMain(target),"ignore webview");
                var bad=new Theme{ Picture="/9j/\"+evil" };
                bool rejected=false;
                try {bad.Save(path);} catch(InvalidDataException){rejected=true;}
                Require(rejected && Theme.Load(path).Side==72,"reject malformed input before overwrite");
                var corrupt=new Theme { Picture="/9j/" };
                rejected=false;
                try { corrupt.Save(path); } catch(InvalidDataException) { rejected=true; }
                Require(rejected && Theme.Load(path).Side==72,"reject a JPEG prefix without a decodable image before overwrite");
                var corruptPath=path+".bad";
                try {
                    File.WriteAllText(corruptPath,Theme.Json().Serialize(corrupt));
                    rejected=false;
                    try { Theme.Load(corruptPath); } catch(InvalidDataException) { rejected=true; }
                    Require(rejected,"reject a malformed saved JPEG at startup rather than when opening the editor");
                } finally { File.Delete(corruptPath); }
                var decoded=t.GetDecoded(t.Picture);
                Require(decoded.IsFrozen && Object.ReferenceEquals(decoded,t.GetDecoded(t.Picture)),"validated bitmap reused when still alive");
                var sandbox=Path.GetFullPath("sandbox-"+Guid.NewGuid().ToString("N"));
                var setup=new Setup(sandbox);
                setup.Save(t,true);
                Require(File.Exists(setup.DesktopLink),"desktop launcher");
                Require(File.Exists(setup.Startup) && File.Exists(setup.Shortcut) && Theme.Load(setup.State).Start,"startup and launcher links saved and read back in test directory");
                Require(!Theme.Json().Serialize(t).Contains("\"Taskbar\""),"removed Windows taskbar setting");
                var relogin=Theme.Load(new Setup(sandbox).State);
                Require(relogin.Panel==t.Panel && relogin.Picture==t.Picture && relogin.Side==72,"restore from disk without source images");
                // Make the state destination fail at commit, after the startup
                // shortcut has already been moved. Its original bytes must return.
                File.Delete(setup.State);
                Directory.CreateDirectory(setup.State);
                var originalShortcut=Convert.ToBase64String(File.ReadAllBytes(setup.Startup));
                t.Start=false;
                bool failedCommit=false;
                try { setup.Save(t); } catch(IOException) { failedCommit=true; }
                Require(failedCommit && Convert.ToBase64String(File.ReadAllBytes(setup.Startup))==originalShortcut,
                    "failed persistence commit rolls back the original startup link");
                Directory.Delete(setup.State);
                setup.Save(t);
                Require(!File.Exists(setup.Startup) && File.Exists(setup.Shortcut),"disable startup");
                setup.Remove();
                Require(!File.Exists(setup.State) && !File.Exists(setup.Shortcut) && !File.Exists(setup.Startup) && !File.Exists(setup.DesktopLink),"uninstall files");
                var aliasRoundtrip=Path.Combine(sandbox,"alias-roundtrip.lnk");
                Setup.Link(aliasRoundtrip,Setup.Binary,"--roundtrip");
                Require(File.Exists(aliasRoundtrip),"shortcut target check accepts normalized Windows path aliases");
                File.Delete(aliasRoundtrip);
                CreateForeignLink(setup.Shortcut);
                CreateForeignLink(setup.Startup);
                CreateForeignLink(setup.DesktopLink);
                var foreign=Path.Combine(sandbox,"Mist.exe");
                File.WriteAllText(foreign,"unrelated");
                setup.Remove();
                Require(File.Exists(setup.DesktopLink)&&File.Exists(setup.Shortcut)&&File.Exists(setup.Startup)&&File.ReadAllText(foreign)=="unrelated",
                    "uninstall preserves unrelated same-name shortcuts and executables");
                failedCommit=false;
                try { setup.Save(t); } catch(IOException) { failedCommit=true; }
                Require(failedCommit && File.ReadAllText(foreign)=="unrelated" && !File.Exists(setup.State),"save refuses unrelated same-name files");
                File.Delete(setup.DesktopLink);
                File.Delete(setup.Shortcut);
                File.Delete(setup.Startup);
                File.Delete(foreign);
                try { Directory.Delete(sandbox,true); } catch(Exception) {}
                var app=new Application();
                var editor=new Editor(null);
                editor.Get<Slider>("SideWidth").Value=310;
                editor.Get<ComboBox>("Scene").SelectedIndex=1;
                Require(editor.Get<Grid>("Shell").ColumnDefinitions[0].Width.Value==310 && editor.Get<Border>("Modes").Visibility==Visibility.Collapsed,"width and conversation scene");
                editor.Get<Slider>("SideWidth").Value=259;
                editor.Get<ComboBox>("Scene").SelectedIndex=0;
                var current=Desktop.FindPort();
                editor.Status(current>0?"已连接 ChatGPT · 尚未应用":current==0?"请完全退出 ChatGPT，再从这里启动":"等待启动 ChatGPT");
                Shot(editor,952,671,"preview.png");
                editor.Get<RadioButton>("GlassTab").IsChecked=true;
                Shot(editor,952,725,"glass.png");
                Require(editor.Get<Border>("HeaderBlur").Effect!=null && editor.Get<Border>("InputBlur").Effect!=null &&
                    editor.Get<Border>("SideBlur").Effect!=null && editor.Get<CheckBox>("SideGlass").IsChecked==true &&
                    editor.Get<Slider>("Blur").ActualWidth>100 && editor.Get<CheckBox>("TopGlass").IsChecked==true,"glass tab and preview");
                var photo=View(editor);
                editor.Get<CheckBox>("InputGlass").IsChecked=false;
                editor.Get<CheckBox>("SideGlass").IsChecked=false;
                editor.Get<Slider>("Blur").Value=32;
                editor.Get<Slider>("SideBlurRadius").Value=28;
                editor.Get<Slider>("SideGlassOpacity").Value=40;
                editor.Get<Slider>("GlassOpacity").Value=30;
                editor.Get<Slider>("Radius").Value=21;
                editor.Read().Save(path);
                editor.Get<CheckBox>("GlobalSurfaces").IsChecked=false;
                editor.Read().Save(path);
                var glass=new Editor(Theme.Load(path));
                Require(!glass.Read().GlobalSurfaces,"global surface toggle round-trips without disabling independent effects");
                var oldSettings=Theme.Json().Deserialize<Theme>("{}");
                Require(oldSettings.OutgoingAccent==-1 && oldSettings.OutgoingStrength==22,
                    "legacy own bubble settings preserve exact original palette and strength");
                Require(oldSettings.GlobalSurfaces && oldSettings.ReplyOptionCards && oldSettings.ReplyFileCards &&
                    oldSettings.CatalogSurfaces && oldSettings.OverlaySurfaces,"old settings retain enabled sub-options");
                var mixedSettings=Theme.Json().Deserialize<Theme>(Theme.Json().Serialize(
                    new Theme {Reading=47,GlobalSurfaces=false,ReplyOptionCards=false,ReplyFileCards=true,CatalogSurfaces=false,OverlaySurfaces=true}));
                Require(mixedSettings.Reading==47 && !mixedSettings.GlobalSurfaces && !mixedSettings.ReplyOptionCards &&
                    mixedSettings.ReplyFileCards && !mixedSettings.CatalogSurfaces && mixedSettings.OverlaySurfaces,"independent toggle serialization");
                glass.Get<CheckBox>("ReplyOptionCards").IsChecked=false;
                glass.Get<CheckBox>("CatalogSurfaces").IsChecked=false;
                glass.Get<Slider>("Reading").Value=47;
                glass.Get<ComboBox>("OutgoingAccent").SelectedIndex=2;
                glass.Get<Slider>("OutgoingStrength").Value=72;
                glass.Get<CheckBox>("TintBubble").IsChecked=false;
                glass.Read().Save(path);
                glass=new Editor(Theme.Load(path));
                Require(!glass.Read().GlobalSurfaces && !glass.Read().ReplyOptionCards && glass.Read().ReplyFileCards &&
                    !glass.Read().CatalogSurfaces && glass.Read().OverlaySurfaces && glass.Read().Reading==47,
                    "editor restores sub-options and slider with master off");
                glass.Get<ComboBox>("Scene").SelectedIndex=1;
                Require(glass.Read().OutgoingAccent==1 && glass.Read().OutgoingStrength==72 && !glass.Read().TintBubble,
                    "own color and strength persist while tint is off");
                glass.Get<CheckBox>("TintBubble").IsChecked=true;
                Require(glass.Read().OutgoingAccent==1 && glass.Read().OutgoingStrength==72 && glass.Read().Reading==47,
                    "own tint controls do not modify reply reading");
                var textPlate=glass.Get<Border>("Reply");
                var optionPlate=glass.Get<Border>("ReplyOptionExample");
                var filePlate=glass.Get<Border>("ReplyFileExample");
                Require(textPlate.Background!=null && Object.ReferenceEquals(textPlate.Background,filePlate.Background) &&
                    !Object.ReferenceEquals(textPlate.Background,optionPlate.Background),"shared reply preview respects independent card choices");
                glass.Get<CheckBox>("ReplyOptionCards").IsChecked=true;
                Require(Object.ReferenceEquals(textPlate.Background,optionPlate.Background),"enabled options match the reply preview fill");
                glass.Get<Slider>("Reading").Value=0;
                Require(textPlate.Background==null && filePlate.Background!=null && optionPlate.Background!=null,
                    "zero uses native preview defaults and removes the text override");
                glass.Get<Slider>("Reading").Value=47;
                glass.Get<ComboBox>("Scene").SelectedIndex=2;
                Require(glass.Get<Grid>("OverlayExample").Visibility==Visibility.Visible&&
                    glass.Get<Grid>("InputRow").Visibility==Visibility.Collapsed,"overlay preview uses a distinct schematic scene");
                double withoutGlobal=glass.Get<Border>("OverlayExampleDialog").Background.Opacity;
                glass.Get<CheckBox>("GlobalSurfaces").IsChecked=true;
                Require(Math.Abs(withoutGlobal-1)<.001&&Math.Abs(glass.Get<Border>("OverlayExampleDialog").Background.Opacity-.97)<.001,
                    "global surface setting updates the illustrative overlay preview");
                glass.Get<CheckBox>("OverlaySurfaces").IsChecked=false;
                Require(Math.Abs(glass.Get<Border>("OverlayExampleDialog").Background.Opacity-1)<.001,"overlay-only switch returns preview to native");
                glass.Get<CheckBox>("OverlaySurfaces").IsChecked=true;
                var focusTest=glass.Get<Slider>("GlassOpacity");
                Require(System.Windows.Automation.AutomationProperties.GetName(focusTest)=="输入框不透明度"&&focusTest.FocusVisualStyle!=null,
                    "keyboard focus style and accessible slider name");
                Require(Math.Abs(glass.Get<Border>("OverlayExampleMenu").Background.Opacity-
                    (SystemParameters.HighContrast?1:.78))<.001,"menu preview follows translucent palette or system contrast");
                glass.Get<ComboBox>("Scene").SelectedIndex=0;
                var state=glass.Read();
                Require(!state.InputGlass && !state.SideGlass && state.TopGlass && state.TintBubble && state.Blur==32 &&
                    state.Radius==21 && state.GlassOpacity==30 && state.SideBlurRadius==28 && state.SideGlassOpacity==40 && glass.Get<Border>("InputBlur").Effect==null && photo==View(editor),"independent glass settings persist without changing crop");
                glass.Get<RadioButton>("GlassTab").IsChecked=true;
                glass.Get<Button>("Light").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Shot(glass,789,511,"glass-small.png");
                editor.Get<RadioButton>("PhotosTab").IsChecked=true;
                Shot(editor,952,671,"preview.png");
                TestFrame(editor,path);
                TestSidebar(editor,t.Panel,path);
                editor.Get<CheckBox>("OpenOnLogin").IsChecked=true;
                Require(editor.Read().OpenOnLogin,"optional ChatGPT startup");
                editor.Get<CheckBox>("Start").IsChecked=false;
                Require(!editor.Read().OpenOnLogin,"no launch without startup consent");
                editor.Get<Slider>("Side").Value=35;
                editor.Get<Button>("Light").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                editor.Get<ComboBox>("Fit").SelectedIndex=1;
                Require(editor.Read().Side==35 && editor.Read().Fit==1,"UI selection and slider");
                Shot(editor,789,511,"small.png");
                var reloaded=new Editor(relogin);
                Require(reloaded.Read().Side==72 && reloaded.Read().Mode==1,"saved sidebar settings in UI");
                // Phase 2: templates, expanded palette, prefs.
                Require(Accents.Colors.Length==12 && Accents.Names.Length==12,"accent palette has 12 colors");
                Require(Templates.BuiltIn.Length==8,"eight built-in templates");
                foreach(var template in Templates.BuiltIn) {
                    Require(template.Valid(),"template in range: "+template.Id);
                    var applied=relogin.Clone();
                    string picture=applied.Picture; int zoom=applied.Zoom; bool start=applied.Start;
                    template.ApplyTo(applied);
                    Require(applied.Picture==picture && applied.Zoom==zoom && applied.Start==start,
                        "template preserves picture/crop/startup: "+template.Id);
                    Require(template.Matches(applied),"template matches after apply: "+template.Id);
                    applied.Validate();
                }
                var accentTheme=relogin.Clone(); accentTheme.Accent=11; accentTheme.OutgoingAccent=4;
                accentTheme.Validate();
                bool accentRejected=false;
                try { var badAccent=relogin.Clone(); badAccent.Accent=12; badAccent.Validate(); }
                catch(Exception) { accentRejected=true; }
                Require(accentRejected,"accent index 12 rejected");
                var prefsDir=Path.Combine(Path.GetTempPath(),"mist-prefs-"+Guid.NewGuid().ToString("N"));
                try {
                    var prefs=new Prefs();
                    prefs.Custom.Add(Template.FromTheme("测试模板",relogin,false));
                    prefs.RememberRecent(@"C:\pics\a.jpg");
                    prefs.RememberRecent(@"C:\pics\b.jpg");
                    prefs.RememberRecent(@"C:\pics\a.jpg");
                    prefs.Guided=true;
                    prefs.Draft=Template.FromTheme("草稿",relogin,false);
                    prefs.WindowWidth=900; prefs.LastTab=3; prefs.Paused=true; prefs.WindowMaximized=true;
                    prefs.Save(prefsDir);
                    var loaded=Prefs.Load(prefsDir);
                    Require(loaded.Custom.Count==1 && loaded.Custom[0].Name=="测试模板" && loaded.Guided,
                        "prefs custom template roundtrip");
                    Require(loaded.Recent.Count==2 && loaded.Recent[0].EndsWith("a.jpg"),
                        "recent pictures dedupe and reorder");
                    Require(loaded.Draft!=null && loaded.Draft.Matches(relogin),"draft roundtrip");
                    var partial=relogin.Clone(); int veilBefore=partial.Veil;
                    Templates.BuiltIn[0].ApplyTo(partial,1);
                    Require(partial.Accent==Templates.BuiltIn[0].Accent && partial.Veil==veilBefore,"partial color apply");
                    Templates.BuiltIn[0].ApplyTo(partial,2);
                    Require(partial.Veil==Templates.BuiltIn[0].Veil,"partial glass apply");
                    Require(loaded.WindowWidth==900 && loaded.LastTab==3 && loaded.Paused && loaded.WindowMaximized,"layout/pause roundtrip");
                    var messy=new Prefs(); messy.LastTab=99; messy.LastImageDir="bad|dir";
                    var dup1=Template.FromTheme("重名",relogin,false); dup1.Id="custom-dup";
                    var dup2=Template.FromTheme("另一模板",relogin,false); dup2.Id="custom-dup";
                    messy.Custom.Add(dup1); messy.Custom.Add(dup2); messy.Save(prefsDir);
                    var cleaned=Prefs.Load(prefsDir);
                    Require(cleaned.Custom.Count==2 && cleaned.Custom[0].Id!=cleaned.Custom[1].Id,
                        "prefs duplicate names dropped, id repaired");
                    Require(cleaned.LastTab==0 && cleaned.LastImageDir==null,"prefs tab/dir sanitized");
                    File.WriteAllText(Prefs.PathFor(prefsDir),"{corrupt");
                    var corruptPrefs=Prefs.Load(prefsDir); Require(corruptPrefs.Custom.Count==0 && corruptPrefs.LoadFailed,"corrupt prefs falls back to empty");
                    string corruptBytes=File.ReadAllText(Prefs.PathFor(prefsDir));
                    Require(!corruptPrefs.Save(prefsDir) && File.ReadAllText(Prefs.PathFor(prefsDir))==corruptBytes,
                        "corrupt prefs save refused, file untouched");
                    Require(corruptPrefs.SaveRebuild(prefsDir) && !corruptPrefs.LoadFailed &&
                        !Prefs.Load(prefsDir).LoadFailed,"corrupt prefs explicit rebuild clears LoadFailed");
                    // FriendlyError scene wording (R7-04)
                    Require(Editor.FriendlyError(new ArgumentException("x"),"json").Contains("JSON"),
                        "friendly error json scene");
                    Require(!Editor.FriendlyError(new ArgumentException("x"),null).Contains("JSON"),
                        "friendly error generic scene not json");
                    Require(Editor.FriendlyError(
                        new System.Runtime.InteropServices.ExternalException("x"),"clipboard").Contains("剪贴板"),
                        "friendly error clipboard scene");
                    Require(!Editor.FriendlyError(
                        new System.Runtime.InteropServices.ExternalException("x"),null).Contains("剪贴板"),
                        "friendly error generic scene not clipboard");
                    // PickRandom dedupes identical appearances (R6-04)
                    var pool=new System.Collections.Generic.List<Template>();
                    for(int i=0;i<5;i++) pool.Add(Template.FromTheme("副本"+i,relogin,false));
                    pool.Add(Templates.BuiltIn[0]);
                    var seen=new System.Collections.Generic.HashSet<string>();
                    for(int i=0;i<200;i++) {
                        var pick=Templates.PickRandom(pool);
                        Require(pick!=null,"pick random non-null");
                        seen.Add(pick.Matches(relogin)?"copy":"builtin");
                    }
                    Require(seen.Count==2,"pick random reaches both distinct appearances");
                    Require(Templates.PickRandom(new System.Collections.Generic.List<Template>())==null,
                        "pick random empty pool");
                } finally {
                    if(Directory.Exists(prefsDir)) Directory.Delete(prefsDir,true);
                }
                editor.Get<RadioButton>("TemplatesTab").IsChecked=true;
                Require(editor.Get<WrapPanel>("TemplateCards").Children.Count==8,"template cards rendered");
                Shot(editor,952,671,"templates.png");
                app.Shutdown();
                if (Array.IndexOf(args,"live")>=0) {
                    int port=Desktop.FindPort();
                    Console.WriteLine("Port: "+port);
                    Require(port>0,"process and loopback verification");
                    const string key="mist-test-only";
                    try {
                        var result=Desktop.Sync(t,key);
                        Require(result.StartsWith("已应用"),result);
                        Require(Desktop.Sync(t,key)==result,"idempotent attachment");
                    } finally {Console.WriteLine(Desktop.Sync(null,key));}
                    SessionTest();
                }
            } finally {File.Delete(path);}
        }
    }
}
