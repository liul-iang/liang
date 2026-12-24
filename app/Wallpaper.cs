using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;
using System.Reflection;
using System.Text;

namespace Mist {
    internal class Theme {
        public string Id = Guid.NewGuid().ToString("N");
        public string Picture, Panel;
        public int Fit = 0, Position = 1, Veil = 55, Side = 70, Mode = 0, Reading = 15, Accent = 0;
        public int OutgoingAccent = -1, OutgoingStrength = 22;
        public int Zoom = 100;
        public double PanX, PanY;
        public int SideZoom = 100;
        public double SidePanX, SidePanY;
        public bool TopGlass, InputGlass, TintBubble;
        public bool SideGlass = true, GlobalSurfaces = true;
        public bool ReplyOptionCards = true, ReplyFileCards = true, CatalogSurfaces = true, OverlaySurfaces = true;
        public int SideBlurRadius = 12, SideGlassOpacity = 15;
        public int Blur = 18, GlassOpacity = 43, Radius = 16;
        public bool Start = true, OpenOnLogin, Highlight = true, Hover = true, Divider = true;

        public static string Resource(string name) {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) throw new InvalidOperationException("缺少内嵌资源: " + name);
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }
        public static JavaScriptSerializer Json() {
            return new JavaScriptSerializer { MaxJsonLength = 24 * 1024 * 1024 };
        }
        static void CheckPhoto(string photo) {
            if (String.IsNullOrEmpty(photo) || photo.Length > 10*1024*1024 ||
                photo.Length % 4 != 0 ||
                !photo.StartsWith("/9j/") || photo.Any(c=>!(c>='A' && c<='Z' || c>='a' && c<='z' ||
                c>='0' && c<='9' || c=='+' || c=='/' || c=='=')))
                throw new InvalidDataException("背景文件无效，请重新选择图片。");
            // '=' padding is only legal in the final two positions.
            int pad = photo.IndexOf('=');
            if (pad >= 0 && pad < photo.Length - 2)
                throw new InvalidDataException("背景文件无效，请重新选择图片。");
        }
        // Single place that enumerates every persisted field. When adding a
        // field, update: this Clone, Editor.Read/Load, Validate, skin.js.
        internal Theme Clone() {
            return new Theme {
                Id=Id, Picture=Picture, Panel=Panel, Fit=Fit, Position=Position,
                Veil=Veil, Side=Side, Mode=Mode, Reading=Reading, Accent=Accent,
                OutgoingAccent=OutgoingAccent, OutgoingStrength=OutgoingStrength,
                Zoom=Zoom, PanX=PanX, PanY=PanY, SideZoom=SideZoom,
                SidePanX=SidePanX, SidePanY=SidePanY, TopGlass=TopGlass,
                InputGlass=InputGlass, TintBubble=TintBubble, SideGlass=SideGlass,
                GlobalSurfaces=GlobalSurfaces, ReplyOptionCards=ReplyOptionCards,
                ReplyFileCards=ReplyFileCards, CatalogSurfaces=CatalogSurfaces,
                OverlaySurfaces=OverlaySurfaces, SideBlurRadius=SideBlurRadius,
                SideGlassOpacity=SideGlassOpacity, Blur=Blur,
                GlassOpacity=GlassOpacity, Radius=Radius, Start=Start,
                OpenOnLogin=OpenOnLogin, Highlight=Highlight, Hover=Hover,
                Divider=Divider
            };
        }
        public void Validate() {
            Guid token;
            if (!Guid.TryParseExact(Id,"N",out token) || Fit<0 || Fit>2 || Position<0 || Position>2 ||
                Mode<0 || Mode>2 || Accent<0 || Accent>=Accents.Colors.Length || OutgoingAccent< -1 || OutgoingAccent>=Accents.Colors.Length ||
                OutgoingStrength<0 || OutgoingStrength>100 || Veil<0 || Veil>100 ||
                SideBlurRadius<0 || SideBlurRadius>40 || SideGlassOpacity<0 || SideGlassOpacity>100 || Blur<0 || Blur>40 || GlassOpacity<0 || GlassOpacity>100 || Radius<0 || Radius>28 ||
                Side<0 || Side>100 || Reading<0 || Reading>100 || Zoom<10 || Zoom>500 ||
                SideZoom<10 || SideZoom>500 || !(Math.Abs(SidePanX)<=100 && Math.Abs(SidePanY)<=100) ||
                !(Math.Abs(PanX)<=100 && Math.Abs(PanY)<=100)) throw new InvalidDataException("背景参数无效。");
            CheckPhoto(Picture);
            if (Panel!=null || Mode==1) CheckPhoto(Panel);
        }
        // Private cache is not serialized. The old Dictionary<string,...>
        // strongly retained every distinct base64 photo string (up to 10 MB
        // each) for the whole tray-process lifetime. Keep a bounded list of
        // at most 3 entries (main + panel + spare); equality is checked
        // reference-first so the common path never rescans the payload.
        readonly System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string,WeakReference>> decoded=
            new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string,WeakReference>>();
        internal BitmapSource GetDecoded(string photo) {
          lock(decoded) {
            for (int i = 0; i < decoded.Count; i++) {
                if (Object.ReferenceEquals(decoded[i].Key, photo) || decoded[i].Key == photo) {
                    var hit = decoded[i].Value.Target as BitmapSource;
                    if (hit != null) return hit;
                    decoded.RemoveAt(i); break;
                }
            }
            var bitmap = Decode(photo);
            decoded.Add(new System.Collections.Generic.KeyValuePair<string,WeakReference>(photo, new WeakReference(bitmap)));
            while (decoded.Count > 3) decoded.RemoveAt(0);
            return bitmap;
          }
        }
        internal void CheckDecodable() {
            Validate();
            // Header-only check on the load path: a crafted 100 MP solid-color
            // JPEG passes the base64 size cap but would allocate ~400 MB here.
            CheckFrame(Picture);
            if(Panel!=null && Panel!=Picture) CheckFrame(Panel);
        }
        static void CheckFrame(string data) {
            CheckPhoto(data);
            try {
                using (var stream = new MemoryStream(Convert.FromBase64String(data))) {
                    var decoder=new JpegBitmapDecoder(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                    if(decoder.Frames.Count==0) throw new InvalidDataException("背景图片无法解码，请重新选择。");
                    var frame=decoder.Frames[0];
                    if(frame.PixelWidth<=0 || frame.PixelHeight<=0 ||
                       (long)frame.PixelWidth*frame.PixelHeight>20000000)
                        throw new InvalidDataException("背景图片尺寸无效或过大。");
                }
            } catch (FormatException e) { throw new InvalidDataException("背景图片无法解码，请重新选择。",e); }
              catch (NotSupportedException e) { throw new InvalidDataException("背景图片无法解码，请重新选择。",e); }
              catch (System.Runtime.InteropServices.COMException e) { throw new InvalidDataException("背景图片无法解码，请重新选择。",e); }
        }
        internal static bool LoadRecovered;
        public static Theme Load(string path) {
            LoadRecovered = false;
            if (!File.Exists(path)) return null;
            try { return LoadFile(path); }
            catch (InvalidDataException) {
                // Content is corrupt: fall back to the last known-good
                // backup, keep the corrupt file for diagnosis, and flag it
                // so the UI can tell the user instead of silently reverting.
                // Transient IO errors (locked file etc.) are NOT caught here.
                var backup = path + ".bak";
                if (!File.Exists(backup)) throw;
                try { File.Copy(path, path + ".corrupt", true); }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
                var recovered = LoadFile(backup);
                LoadRecovered = true;
                Log.Write("theme.json corrupt, recovered from backup");
                return recovered;
            }
        }
        static Theme LoadFile(string path) {
            if (new FileInfo(path).Length>24*1024*1024) throw new InvalidDataException("背景文件超出大小限制。");
            Theme theme;
            try { theme = Json().Deserialize<Theme>(File.ReadAllText(path)); }
            catch (ArgumentException e) { throw new InvalidDataException("背景配置损坏。", e); }
            if(theme==null) throw new InvalidDataException("背景配置无效。");
            theme.CheckDecodable();
            return theme;
        }
        public void Save(string path) {
            CheckDecodable();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllText(staging, Json().Serialize(this), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(staging,path,path+".bak");
                else File.Move(staging,path);
            } finally {
                try { if (File.Exists(staging)) File.Delete(staging); }
                catch (IOException) {} catch (UnauthorizedAccessException) {}
            }
        }
        public static BitmapSource Decode(string data) {
            CheckPhoto(data);
            try {
                using (var stream = new MemoryStream(Convert.FromBase64String(data))) {
                    // Bound the decoder's pixel allocation before loading the raster.
                    var decoder=new JpegBitmapDecoder(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                    if(decoder.Frames.Count==0) throw new InvalidDataException("背景图片无法解码，请重新选择。");
                    var frame=decoder.Frames[0];
                    if(frame.PixelWidth<=0 || frame.PixelHeight<=0 || frame.PixelWidth>30000 || frame.PixelHeight>30000 ||
                        (long)frame.PixelWidth*frame.PixelHeight>20000000)
                        throw new InvalidDataException("背景图片尺寸无效或过大。");
                    stream.Position=0;
                    var b = new BitmapImage();
                    b.BeginInit(); b.StreamSource=stream; b.CacheOption=BitmapCacheOption.OnLoad;
                    b.EndInit(); b.Freeze(); return b;
                }
            } catch (FormatException e) { throw new InvalidDataException("背景图片无法解码，请重新选择。",e); }
            catch (NotSupportedException e) { throw new InvalidDataException("背景图片无法解码，请重新选择。",e); }
            catch (System.Runtime.InteropServices.COMException e) { throw new InvalidDataException("背景图片无法解码，请重新选择。",e); }
        }
        public static string Import(string path, int max) {
            using (var file=File.OpenRead(path)) {
                if (file.Length>64*1024*1024 || file.Length==0) throw new IOException("请选择 64 MB 以内的有效图片。");
                var decoder=BitmapDecoder.Create(file,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if(decoder.Frames.Count==0) throw new IOException("请选择有效的图片。");
                var frame=decoder.Frames[0];
                int w=frame.PixelWidth, h=frame.PixelHeight;
                if (w<=0 || h<=0 || (long)w*h>100000000 || w>30000 || h>30000) throw new IOException("图片过大，请先缩小到一亿像素以内。");
                int orientation=1;
                try {
                    var metadata=frame.Metadata as BitmapMetadata;
                    if (metadata!=null) orientation=Convert.ToInt32(metadata.GetQuery("/app1/ifd/{ushort=274}"));
                } catch (NotSupportedException) {} catch (ArgumentException) {}
                  catch (System.Runtime.InteropServices.COMException) {}
                  catch (InvalidOperationException) {} catch (FormatException) {}
                file.Position=0;
                var image=new BitmapImage();
                image.BeginInit(); image.CacheOption=BitmapCacheOption.OnLoad; image.StreamSource=file;
                if (w>max || h>max) { if (w>=h) image.DecodePixelWidth=max; else image.DecodePixelHeight=max; }
                image.EndInit();
                BitmapSource source=image;
                if (orientation>=2 && orientation<=8) {
                    var transform=new TransformGroup();
                    if (new int[]{2,4,5,7}.Contains(orientation)) transform.Children.Add(new ScaleTransform(-1,1));
                    transform.Children.Add(new RotateTransform(new int[]{0,0,0,180,180,270,90,90,270}[orientation]));
                    source=new TransformedBitmap(image,transform);
                }
                // Re-encode pixels only. This also removes location metadata and downscales large originals.
                var pixels=new FormatConvertedBitmap(source,PixelFormats.Bgr24,null,0);
                // Estimate a starting quality from pixel count to avoid up to
                // three full-size JPEG re-encodes on large photos.
                long pixelsCount=(long)source.PixelWidth*source.PixelHeight;
                int[] ladder = pixelsCount>8000000 ? new int[]{80,68,55}
                             : pixelsCount>3000000 ? new int[]{85,74,62}
                             : new int[]{91,80,68};
                foreach(int quality in ladder) {
                    var jpg=new JpegBitmapEncoder { QualityLevel=quality };
                    jpg.Frames.Add(BitmapFrame.Create(pixels));
                    using (var ms=new MemoryStream()) {
                        jpg.Save(ms);
                        if (ms.Length<7500000) return Convert.ToBase64String(ms.ToArray());
                    }
                }
                throw new IOException("压缩后图片仍过大，请换一张较小的图。");
            }
        }
    }
}
