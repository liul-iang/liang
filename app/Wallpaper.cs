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
            using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
        }
        public static JavaScriptSerializer Json() {
            return new JavaScriptSerializer { MaxJsonLength = 24 * 1024 * 1024 };
        }
        static void CheckPhoto(string photo) {
            if (String.IsNullOrEmpty(photo) || photo.Length > 10*1024*1024 ||
                !photo.StartsWith("/9j/") || photo.Any(c=>!(c>='A' && c<='Z' || c>='a' && c<='z' ||
                c>='0' && c<='9' || c=='+' || c=='/' || c=='=')))
                throw new InvalidDataException("背景文件无效，请重新选择图片。");
        }
        public void Validate() {
            Guid token;
            if (!Guid.TryParseExact(Id,"N",out token) || Fit<0 || Fit>2 || Position<0 || Position>2 ||
                Mode<0 || Mode>2 || Accent<0 || Accent>3 || OutgoingAccent< -1 || OutgoingAccent>3 ||
                OutgoingStrength<0 || OutgoingStrength>100 || Veil<0 || Veil>100 ||
                SideBlurRadius<0 || SideBlurRadius>40 || SideGlassOpacity<0 || SideGlassOpacity>100 || Blur<0 || Blur>40 || GlassOpacity<0 || GlassOpacity>100 || Radius<0 || Radius>28 ||
                Side<0 || Side>100 || Reading<0 || Reading>100 || Zoom<10 || Zoom>500 ||
                SideZoom<10 || SideZoom>500 || !(Math.Abs(SidePanX)<=100 && Math.Abs(SidePanY)<=100) ||
                !(Math.Abs(PanX)<=100 && Math.Abs(PanY)<=100)) throw new InvalidDataException("背景参数无效。");
            CheckPhoto(Picture);
            if (Panel!=null || Mode==1) CheckPhoto(Panel);
        }
        // Private cache is not serialized. Frozen WPF pixels can be reused by the
        // editor, while the tray helper need not retain them for its full lifetime.
        readonly System.Collections.Generic.Dictionary<string,WeakReference> decoded=
            new System.Collections.Generic.Dictionary<string,WeakReference>(StringComparer.Ordinal);
        internal BitmapSource GetDecoded(string photo) {
            WeakReference weak;
            var bitmap=decoded.TryGetValue(photo,out weak)?weak.Target as BitmapSource:null;
            if(bitmap==null) { bitmap=Decode(photo); decoded[photo]=new WeakReference(bitmap); }
            return bitmap;
        }
        internal void CheckDecodable() {
            Validate();
            GetDecoded(Picture);
            if(Panel!=null && Panel!=Picture) GetDecoded(Panel);
        }
        public static Theme Load(string path) {
            if (!File.Exists(path)) return null;
            if (new FileInfo(path).Length>24*1024*1024) throw new InvalidDataException("背景文件超出大小限制。");
            var theme = Json().Deserialize<Theme>(File.ReadAllText(path));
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
                if (File.Exists(path)) File.Replace(staging,path,null);
                else File.Move(staging,path);
            } finally { if (File.Exists(staging)) File.Delete(staging); }
        }
        public static BitmapSource Decode(string data) {
            CheckPhoto(data);
            try {
                using (var stream = new MemoryStream(Convert.FromBase64String(data))) {
                    // Bound the decoder's pixel allocation before loading the raster.
                    var decoder=new JpegBitmapDecoder(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                    var frame=decoder.Frames[0];
                    if(frame.PixelWidth<=0 || frame.PixelHeight<=0 || frame.PixelWidth>30000 || frame.PixelHeight>30000 ||
                        (long)frame.PixelWidth*frame.PixelHeight>100000000)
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
                var frame=BitmapDecoder.Create(file,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
                int w=frame.PixelWidth, h=frame.PixelHeight;
                if ((long)w*h>100000000 || w>30000 || h>30000) throw new IOException("图片过大，请先缩小到一亿像素以内。");
                int orientation=1;
                try {
                    var metadata=frame.Metadata as BitmapMetadata;
                    if (metadata!=null) orientation=Convert.ToInt32(metadata.GetQuery("/app1/ifd/{ushort=274}"));
                } catch (NotSupportedException) {} catch (ArgumentException) {}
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
                foreach(int quality in new int[]{91,80,68}) {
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
