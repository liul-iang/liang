using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Mist {
    // Accent palette shared by Editor color dots, the outgoing-bubble
    // dropdown and skin.js. Indices 0-3 are the original colors and must
    // never change meaning (saved themes store the index). 4-11 were added
    // in phase 2 for the built-in dignified templates.
    internal static class Accents {
        internal static readonly string[] Colors = {
            "#17b697", "#4798f5", "#e48442", "#e3679a",
            "#c9a227", "#7d8ca3", "#4a7fb5", "#b04a63",
            "#2e7d6b", "#b08968", "#6d5bd0", "#8a6d3b"
        };
        internal static readonly string[] Names = {
            "薄荷绿", "晴空蓝", "琥珀橙", "玫瑰粉",
            "鎏金", "雾灰蓝", "深海蓝", "勃艮第",
            "松石绿", "暖砂岩", "午夜紫", "宣纸黛金"
        };
        internal static bool Valid(int index) { return index >= 0 && index < Colors.Length; }
    }

    // One built-in (or user-saved) appearance template. Templates only carry
    // appearance fields; picture, crop, fit and startup options always stay
    // with the user's current theme.
    internal class Template {
        public string Id, Name, Scene, Description;
        public bool Light;
        public int Accent, OutgoingAccent, OutgoingStrength;
        public int Veil, Side, Reading, Blur, GlassOpacity;
        public int SideBlurRadius, SideGlassOpacity, Radius;
        public bool TopGlass, InputGlass, TintBubble, SideGlass, GlobalSurfaces;
        public bool ReplyOptionCards, ReplyFileCards, CatalogSurfaces, OverlaySurfaces;
        public bool Highlight, Hover, Divider;
        // Swatch colors for the template card (background, accent, text).
        public string SwatchBg, SwatchAccent, SwatchText;

        // scope: 0 full, 1 color only, 2 glass/veil only
        internal void ApplyTo(Theme t, int scope) {
            if (scope == 1) {
                t.Accent = Accent; t.OutgoingAccent = OutgoingAccent;
                t.OutgoingStrength = OutgoingStrength; t.TintBubble = TintBubble;
                return;
            }
            if (scope == 2) {
                t.Veil = Veil; t.Side = Side; t.Reading = Reading;
                t.Blur = Blur; t.GlassOpacity = GlassOpacity;
                t.SideBlurRadius = SideBlurRadius; t.SideGlassOpacity = SideGlassOpacity;
                t.Radius = Radius; t.TopGlass = TopGlass; t.InputGlass = InputGlass;
                t.SideGlass = SideGlass;
                return;
            }
            ApplyTo(t);
        }
        internal void ApplyTo(Theme t) {
            t.Accent = Accent;
            t.OutgoingAccent = OutgoingAccent;
            t.OutgoingStrength = OutgoingStrength;
            t.Veil = Veil; t.Side = Side; t.Reading = Reading;
            t.Blur = Blur; t.GlassOpacity = GlassOpacity;
            t.SideBlurRadius = SideBlurRadius; t.SideGlassOpacity = SideGlassOpacity;
            t.Radius = Radius;
            t.TopGlass = TopGlass; t.InputGlass = InputGlass; t.TintBubble = TintBubble;
            t.SideGlass = SideGlass; t.GlobalSurfaces = GlobalSurfaces;
            t.ReplyOptionCards = ReplyOptionCards; t.ReplyFileCards = ReplyFileCards;
            t.CatalogSurfaces = CatalogSurfaces; t.OverlaySurfaces = OverlaySurfaces;
            t.Highlight = Highlight; t.Hover = Hover; t.Divider = Divider;
        }
        internal bool Matches(Theme t) {
            return Accent == t.Accent && OutgoingAccent == t.OutgoingAccent &&
                OutgoingStrength == t.OutgoingStrength && Veil == t.Veil && Side == t.Side &&
                Reading == t.Reading && Blur == t.Blur && GlassOpacity == t.GlassOpacity &&
                SideBlurRadius == t.SideBlurRadius && SideGlassOpacity == t.SideGlassOpacity &&
                Radius == t.Radius && TopGlass == t.TopGlass && InputGlass == t.InputGlass &&
                TintBubble == t.TintBubble && SideGlass == t.SideGlass &&
                GlobalSurfaces == t.GlobalSurfaces &&
                ReplyOptionCards == t.ReplyOptionCards && ReplyFileCards == t.ReplyFileCards &&
                CatalogSurfaces == t.CatalogSurfaces && OverlaySurfaces == t.OverlaySurfaces &&
                Highlight == t.Highlight &&
                Hover == t.Hover && Divider == t.Divider;
        }
        internal static Template FromTheme(string name, Theme t, bool light) {
            return new Template {
                Id = "custom-" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Name = name, Scene = "自定义", Description = "我保存的外观", Light = light,
                Accent = t.Accent, OutgoingAccent = t.OutgoingAccent,
                OutgoingStrength = t.OutgoingStrength, Veil = t.Veil, Side = t.Side,
                Reading = t.Reading, Blur = t.Blur, GlassOpacity = t.GlassOpacity,
                SideBlurRadius = t.SideBlurRadius, SideGlassOpacity = t.SideGlassOpacity,
                Radius = t.Radius, TopGlass = t.TopGlass, InputGlass = t.InputGlass,
                TintBubble = t.TintBubble, SideGlass = t.SideGlass,
                GlobalSurfaces = t.GlobalSurfaces, ReplyOptionCards = t.ReplyOptionCards,
                ReplyFileCards = t.ReplyFileCards, CatalogSurfaces = t.CatalogSurfaces,
                OverlaySurfaces = t.OverlaySurfaces, Highlight = t.Highlight,
                Hover = t.Hover, Divider = t.Divider,
                SwatchBg = light ? "#fafafa" : "#18191b",
                SwatchAccent = Accents.Valid(t.Accent) ? Accents.Colors[t.Accent] : Accents.Colors[0],
                SwatchText = light ? "#202426" : "#ffffff"
            };
        }
        // Range-check every field against the same limits Theme.Validate uses,
        // so a hand-edited prefs file can never push the UI out of range.
        internal bool Valid() {
            return !String.IsNullOrWhiteSpace(Name) && Name.Length <= 40 &&
                Accents.Valid(Accent) && OutgoingAccent >= -1 && OutgoingAccent < Accents.Colors.Length &&
                OutgoingStrength >= 0 && OutgoingStrength <= 100 &&
                Veil >= 0 && Veil <= 100 && Side >= 0 && Side <= 100 &&
                Reading >= 0 && Reading <= 100 && Blur >= 0 && Blur <= 40 &&
                GlassOpacity >= 0 && GlassOpacity <= 100 &&
                SideBlurRadius >= 0 && SideBlurRadius <= 40 &&
                SideGlassOpacity >= 0 && SideGlassOpacity <= 100 &&
                Radius >= 0 && Radius <= 28;
        }
        internal void Clamp() {
            if (!Accents.Valid(Accent)) Accent = 0;
            OutgoingAccent = Math.Max(-1, Math.Min(Accents.Colors.Length - 1, OutgoingAccent));
            OutgoingStrength = ClampInt(OutgoingStrength, 0, 100);
            Veil = ClampInt(Veil, 0, 100); Side = ClampInt(Side, 0, 100);
            Reading = ClampInt(Reading, 0, 100); Blur = ClampInt(Blur, 0, 40);
            GlassOpacity = ClampInt(GlassOpacity, 0, 100);
            SideBlurRadius = ClampInt(SideBlurRadius, 0, 40);
            SideGlassOpacity = ClampInt(SideGlassOpacity, 0, 100);
            Radius = ClampInt(Radius, 0, 28);
            if (!IsHexColor(SwatchBg)) SwatchBg = Light ? "#fafafa" : "#18191b";
            if (!IsHexColor(SwatchAccent)) SwatchAccent = Accents.Colors[Accent];
            if (!IsHexColor(SwatchText)) SwatchText = Light ? "#202426" : "#ffffff";
            if (String.IsNullOrWhiteSpace(Scene)) Scene = "自定义";
            if (Scene.Length > 40) Scene = Scene.Substring(0, 40);
            if (Description == null) Description = "";
            if (Description.Length > 200) Description = Description.Substring(0, 200);
            if (String.IsNullOrWhiteSpace(Name)) Name = "未命名模板";
            if (Name.Length > 40) Name = Name.Substring(0, 40);
        }
        static int ClampInt(int v, int lo, int hi) { return Math.Max(lo, Math.Min(hi, v)); }
        internal static bool IsHexColor(string value) {
            if (value == null || value.Length != 7 || value[0] != '#') return false;
            for (int i = 1; i < 7; i++) {
                char c = value[i];
                if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f' || c >= 'A' && c <= 'F')) return false;
            }
            return true;
        }
    }

    internal static class Templates {
        static readonly Random Rng = new Random();
        static readonly object RngGate = new object();
        // Pick uniformly among distinct appearances: duplicates of the same
        // look (e.g. several copies of one template) must not gain weight.
        internal static Template PickRandom(List<Template> pool) {
            var distinct = new List<Template>();
            foreach (var t in pool) {
                bool dup = false;
                foreach (var kept in distinct) {
                    var probe = new Theme(); t.ApplyTo(probe);
                    if (kept.Light == t.Light && kept.Matches(probe)) { dup = true; break; }
                }
                if (!dup) distinct.Add(t);
            }
            if (distinct.Count == 0) return null;
            lock (RngGate) return distinct[Rng.Next(distinct.Count)];
        }
        static Template Make(string id, string name, string scene, string desc, bool light,
            int accent, int veil, int side, int reading, int blur, int glass,
            int sideBlur, int sideGlass, int radius, int strength,
            string bg, string text) {
            return new Template {
                Id = id, Name = name, Scene = scene, Description = desc, Light = light,
                Accent = accent, OutgoingAccent = accent, OutgoingStrength = strength,
                Veil = veil, Side = side, Reading = reading, Blur = blur,
                GlassOpacity = glass, SideBlurRadius = sideBlur,
                SideGlassOpacity = sideGlass, Radius = radius,
                TopGlass = true, InputGlass = true, TintBubble = true, SideGlass = true,
                GlobalSurfaces = true, ReplyOptionCards = true, ReplyFileCards = true,
                CatalogSurfaces = true, OverlaySurfaces = true,
                Highlight = true, Hover = true, Divider = true,
                SwatchBg = bg, SwatchAccent = Accents.Colors[accent], SwatchText = text
            };
        }
        // Eight dignified built-in templates. Dark templates raise the veil so
        // text stays readable over photos; light templates keep a paper feel.
        internal static readonly Template[] BuiltIn = {
            Make("ink-gold", "墨黑金", "深夜专注 · 商务",
                "墨黑底配鎏金强调，沉稳贵气，适合深色照片与长时间阅读。",
                false, 4, 68, 62, 32, 20, 40, 16, 24, 12, 16, "#141311", "#f3ead2"),
            Make("mist-grey-blue", "雾灰蓝", "日常办公 · 通透",
                "雾灰蓝低饱和，克制安静，适合风景与建筑照片。",
                false, 5, 62, 56, 28, 18, 44, 14, 22, 14, 14, "#1b1f26", "#e8edf5"),
            Make("rice-paper", "宣纸白", "浅色 · 文艺阅读",
                "宣纸白配黛金，留白充足，适合浅色照片与白天使用。",
                true, 11, 62, 54, 38, 12, 58, 10, 26, 10, 12, "#f7f2e7", "#3a3428"),
            Make("deep-sea", "深海蓝", "深邃 · 专注",
                "深海蓝层次分明，玻璃感强，适合海洋与夜景照片。",
                false, 6, 66, 60, 30, 22, 38, 18, 22, 14, 16, "#0e1622", "#dcebf7"),
            Make("burgundy", "勃艮第", "典雅 · 晚间",
                "勃艮第酒红端庄浓郁，适合暖色调与人物照片。",
                false, 7, 70, 64, 34, 18, 42, 16, 24, 10, 16, "#1d1014", "#f5e3e8"),
            Make("pine-turquoise", "松石绿", "自然 · 平静",
                "松石绿沉静自然，适合森林、山水与植物照片。",
                false, 8, 62, 56, 28, 18, 42, 14, 22, 14, 14, "#101b18", "#dff0e8"),
            Make("warm-sandstone", "暖砂岩", "浅色 · 温暖",
                "暖砂岩柔和亲切，适合日常照片与浅色模式。",
                true, 9, 60, 52, 36, 14, 54, 12, 24, 16, 12, "#f6efe6", "#40342a"),
            Make("midnight-violet", "午夜紫", "夜色 · 氛围",
                "午夜紫神秘高级，模糊更强，适合星空与城市夜景。",
                false, 10, 72, 66, 32, 24, 36, 20, 20, 14, 16, "#16121f", "#e9e4f7")
        };
    }

    // Small user-preferences store kept next to theme.json: custom templates
    // and recent picture paths. Corrupt or missing file = empty prefs, never
    // an error that blocks the main flow.
    internal class Prefs {
        public List<Template> Custom = new List<Template>();
        public List<string> Recent = new List<string>();
        public bool Guided;
        public bool Paused;
        public bool TrayHintShown;
        public bool WindowMaximized;
        public bool PreviewLight;
        public bool SaveExplained;
        public double WindowWidth, WindowHeight, WindowLeft, WindowTop;
        public int LastTab;
        public Template Draft;
        public string DraftSavedAt;
        public string LastImageDir, LastConfigDir;
        internal bool LoadFailed;

        internal static string PathFor(string folder) { return Path.Combine(folder, "prefs.json"); }
        internal static Prefs Load(string folder) {
            try {
                var path = PathFor(folder);
                if (!File.Exists(path)) return new Prefs();
                if (new FileInfo(path).Length > 1024 * 1024) {
                    try { File.Copy(path, path + ".corrupt", true); } catch (Exception) { }
                    return new Prefs { LoadFailed = true };
                }
                var prefs = Theme.Json().Deserialize<Prefs>(File.ReadAllText(path));
                if (prefs == null) return new Prefs();
                if (prefs.Custom == null) prefs.Custom = new List<Template>();
                if (prefs.Recent == null) prefs.Recent = new List<string>();
                prefs.Custom.RemoveAll(t => t == null);
                foreach (var t in prefs.Custom) t.Clamp();
                // Hand-edited prefs: drop duplicate names, repair missing/
                // duplicate ids so tray lookup and rename stay unambiguous.
                var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                prefs.Custom.RemoveAll(t => !seenNames.Add(t.Name));
                foreach (var t in prefs.Custom) {
                    if (String.IsNullOrWhiteSpace(t.Id) || t.Id.Length > 64 || !seenIds.Add(t.Id)) {
                        t.Id = "custom-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                        seenIds.Add(t.Id);
                    }
                }
                if (prefs.Custom.Count > 24) prefs.Custom.RemoveRange(24, prefs.Custom.Count - 24);
                if (prefs.LastTab < 0 || prefs.LastTab > 3) prefs.LastTab = 0;
                prefs.LastImageDir = CleanDir(prefs.LastImageDir);
                prefs.LastConfigDir = CleanDir(prefs.LastConfigDir);
                if (prefs.Draft != null) prefs.Draft.Clamp();
                if (Double.IsNaN(prefs.WindowWidth) || Double.IsInfinity(prefs.WindowWidth)) prefs.WindowWidth = 0;
                if (Double.IsNaN(prefs.WindowHeight) || Double.IsInfinity(prefs.WindowHeight)) prefs.WindowHeight = 0;
                if (Double.IsNaN(prefs.WindowLeft) || Double.IsInfinity(prefs.WindowLeft)) prefs.WindowLeft = 0;
                if (Double.IsNaN(prefs.WindowTop) || Double.IsInfinity(prefs.WindowTop)) prefs.WindowTop = 0;
                prefs.Recent.RemoveAll(p => String.IsNullOrWhiteSpace(p) || p.Length > 1024 ||
                    p.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ||
                    (!p.StartsWith("\\\\") && Directory.Exists(p)));
                var seenRecent = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                prefs.Recent.RemoveAll(p => !seenRecent.Add(p));
                if (prefs.Recent.Count > 8) prefs.Recent.RemoveRange(8, prefs.Recent.Count - 8);
                return prefs;
            } catch (Exception) {
                try {
                    var path = PathFor(folder);
                    if (File.Exists(path)) File.Copy(path, path + ".corrupt", true);
                } catch (Exception) { }
                return new Prefs { LoadFailed = true };
            }
        }
        static string CleanDir(string dir) {
            if (String.IsNullOrWhiteSpace(dir) || dir.Length > 1024 ||
                dir.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
            return dir;
        }
        internal bool SaveRebuild(string folder) {
            // Explicit user-confirmed rebuild after corrupt prefs (R11-05):
            // corrupt copy already kept as prefs.json.corrupt.
            LoadFailed = false;
            if (Save(folder)) return true;
            LoadFailed = true; return false;
        }
        internal bool Save(string folder) {
            if (LoadFailed) return false;
            try {
                Directory.CreateDirectory(folder);
                var path = PathFor(folder);
                var staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try {
                    File.WriteAllText(staging, Theme.Json().Serialize(this), new UTF8Encoding(false));
                    if (File.Exists(path)) File.Replace(staging, path, null);
                    else File.Move(staging, path);
                } finally {
                    try { if (File.Exists(staging)) File.Delete(staging); }
                    catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
                return true;
            } catch (Exception e) { Log.Error("prefs-save", e); return false; }
        }
        internal void RememberRecent(string path) {
            if (String.IsNullOrWhiteSpace(path)) return;
            Recent.RemoveAll(p => String.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            Recent.Insert(0, path);
            if (Recent.Count > 8) Recent.RemoveRange(8, Recent.Count - 8);
        }
    }
}
