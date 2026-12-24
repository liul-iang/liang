using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Path = System.IO.Path;

namespace Mist {
    // Phase-2 convenience features for the editor: built-in/custom templates,
    // undo/redo, config import/export, recent pictures, settings search,
    // keyboard shortcuts and first-run guidance. Kept in a partial class so
    // the original Editor.cs stays reviewable.
    internal partial class Editor {
        internal Action ApplyRequested, TryRequested, PauseRequested;
        internal Func<bool> CancelTrialRequested;
        // Fired (debounced) after any appearance change; Studio uses it for
        // live editing during trial.
        internal Action Changed;
        // Set by Studio while trial/rollback/busy: editing shortcuts and
        // undo/import must not diverge from the trial theme.
        internal bool EditingLocked;
        internal bool Dirty { get { return historySignature != savedSignature; } }
        string savedSignature;
        internal void FlushHistory() { PushHistoryNow(); }
        internal bool FlushAndDirty() { PushHistoryNow(); return Dirty; }
        internal bool SaveExplained { get { return prefs != null && prefs.SaveExplained; } }
        internal void SetPaused(bool value) { SetPaused(value, false); }
        internal void SetPaused(bool value, bool persist) {
            C<Button>("PauseToggle").Content = value ? "恢复背景" : "暂停背景";
            if (prefs != null) {
                prefs.Paused = value;
                if (persist && !prefs.Save(prefsFolder))
                    Status("暂停状态写入失败，重启后可能恢复");
            }
        }
        internal bool MarkTrayHintShown() {
            if (prefs == null || prefs.TrayHintShown) return false;
            prefs.TrayHintShown = true;
            prefs.Save(prefsFolder);
            return true;
        }
        internal void MarkSaveExplained() {
            if (prefs == null) return;
            prefs.SaveExplained = true;
            prefs.Save(prefsFolder);
        }
        internal void MarkSaved() {
            PushHistoryNow();
            savedSignature = historySignature;
            ClearDraft();
            UpdateDirtyMark();
        }
        string prefsFolder {
            get {
                return Setup.CurrentFolder ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MistWallpaper");
            }
        }
        Prefs prefs;
        sealed class Snapshot {
            internal Theme Theme; internal bool Light; internal string Label; internal double SideWidth;
        }
        readonly List<Snapshot> undoStack = new List<Snapshot>();
        readonly List<Snapshot> redoStack = new List<Snapshot>();
        Theme historyBaseline;
        Snapshot CaptureSnapshot(Theme theme) {
            return new Snapshot { Theme = theme, Light = light,
                Label = C<TextBlock>("FileLabel").Text,
                SideWidth = C<Slider>("SideWidth").Value };
        }
        string historySignature;
        bool applyingHistory;
        DispatcherTimer historyTimer;

        static string Signature(Theme t) {
            return String.Join("|", new object[] {
                t.Accent, t.OutgoingAccent, t.OutgoingStrength, t.Veil, t.Side, t.Reading,
                t.Blur, t.GlassOpacity, t.SideBlurRadius, t.SideGlassOpacity, t.Radius,
                t.Fit, t.Position, t.Mode, t.Zoom, t.PanX, t.PanY, t.SideZoom, t.SidePanX, t.SidePanY,
                t.TopGlass, t.InputGlass, t.TintBubble, t.SideGlass, t.GlobalSurfaces,
                t.ReplyOptionCards, t.ReplyFileCards, t.CatalogSurfaces, t.OverlaySurfaces,
                t.Highlight, t.Hover, t.Divider, t.Start, t.OpenOnLogin,
                t.Picture == null ? 0 : t.Picture.Length,
                StableHash(t.Picture),
                t.Panel == null ? 0 : t.Panel.Length,
                StableHash(t.Panel)
            });
        }
        static string VisualSignature(Theme t) {
            var clone = t.Clone(); clone.Start = false; clone.OpenOnLogin = false;
            return Signature(clone);
        }
        // FNV-1a over the whole payload: string.GetHashCode collisions could
        // make Dirty/undo miss a picture swap. Debounced callers only.
        // Weak references: the cache must not keep multi-MB payloads alive
        // in the tray process after the editor closes.
        static WeakReference hashCacheValue, hashCacheValue2;
        static long hashCacheResult, hashCacheResult2;
        static long StableHash(string value) {
            if (value == null) return 0;
            if (hashCacheValue != null && Object.ReferenceEquals(value, hashCacheValue.Target))
                return hashCacheResult;
            if (hashCacheValue2 != null && Object.ReferenceEquals(value, hashCacheValue2.Target))
                return hashCacheResult2;
            unchecked {
                long hash = unchecked((long)14695981039346656037UL);
                for (int i = 0; i < value.Length; i++) {
                    hash ^= value[i];
                    hash *= 1099511628211L;
                }
                hashCacheValue2 = hashCacheValue; hashCacheResult2 = hashCacheResult;
                hashCacheValue = new WeakReference(value); hashCacheResult = hash;
                return hash;
            }
        }
        static string FriendlyError(Exception e) { return FriendlyError(e, null); }
        // scene: "json" / "clipboard" / null. Argument/External exceptions
        // only get their specific wording in the matching scene.
        internal static string FriendlyError(Exception e, string scene) {
            Log.Error("ui-error", e);
            var baseError = e.GetBaseException();
            if (baseError is UnauthorizedAccessException) return "没有权限访问该文件或文件夹";
            if (baseError is FileNotFoundException || baseError is DirectoryNotFoundException)
                return "文件已不在原位置";
            if (baseError is PathTooLongException) return "文件路径太长，请换个位置";
            if (baseError is DriveNotFoundException) return "目标磁盘不存在";
            if (baseError is IOException) return "文件被占用或磁盘写入失败，请稍后重试";
            if (baseError is InvalidDataException) return baseError.Message;
            if (baseError is ArgumentException && scene == "json")
                return "内容不是有效的 Mist 配置 JSON";
            if (baseError is System.Runtime.InteropServices.ExternalException &&
                scene == "clipboard")
                return "剪贴板被其他程序占用，请稍后重试";
            if (baseError is System.ComponentModel.Win32Exception) return "无法打开目标程序或文件夹";
            return "操作失败，详情已写入日志（模板页可复制诊断信息）";
        }
        void InitFeatures() {
            prefs = Prefs.Load(prefsFolder);
            if (prefs.LoadFailed)
                Window.Dispatcher.BeginInvoke(new Action(delegate {
                    Status("偏好文件损坏，已保留 prefs.json.corrupt；保存自定义模板时可确认以空偏好重建");
                }), DispatcherPriority.Background);
            if (prefs.PreviewLight != light) { light = prefs.PreviewLight; Paint(); }
            // Registered before Editor's toggle handler, so this runs
            // first: store the value light is about to become.
            C<Button>("Light").Click += delegate {
                prefs.PreviewLight = !light;
                prefs.Save(prefsFolder);
            };
            BuildTemplateCards();
            BuildRecentList();
            RestoreWindowLayout();
            Window.Closed += delegate {
                SaveWindowLayout();
                if (historyTimer != null) historyTimer.Stop();
                if (draftTimer != null) draftTimer.Stop();
                draftPending = null;
                ready = false;
            };
            if (prefs.Draft != null) {
                draftUndecided = true;
                C<Button>("RestoreDraft").Visibility = Visibility.Visible;
                C<Button>("DiscardDraft").Visibility = Visibility.Visible;
                Status("发现未保存的外观草稿" +
                    (String.IsNullOrEmpty(prefs.DraftSavedAt) ? "" : "（" + prefs.DraftSavedAt + "）") +
                    " · 在「模板」页可恢复或丢弃");
            }
            C<Button>("CopyDiagnostics").Click += delegate {
                try {
                    var allLines = new System.Collections.Generic.List<string>();
                    foreach (var name in new[] { "mist.log.1", "mist.log" }) {
                        var logPath = Path.Combine(prefsFolder, name);
                        if (File.Exists(logPath)) allLines.AddRange(File.ReadAllLines(logPath));
                    }
                    int start = Math.Max(0, allLines.Count - 30);
                    string tail = String.Join("\n", allLines.GetRange(start, allLines.Count - start).ToArray());
                    Clipboard.SetText("Mist " + Desktop.ReleaseVersion + "\n" +
                        C<TextBlock>("Status").Text + "\n" + tail);
                    Status("已复制诊断信息（不含图片）");
                } catch (Exception e) {
                    Status("复制诊断失败 · " + FriendlyError(e, "clipboard"));
                }
            };
            C<Button>("RestoreBackup").Click += delegate {
                try {
                    var files = Directory.GetFiles(prefsFolder, "backup-*.json");
                    if (files.Length == 0) { Status("没有找到还原前备份"); return; }
                    Array.Sort(files);
                    ImportFromFile(files[files.Length - 1]);
                } catch (Exception e) {
                    Status("恢复备份失败 · " + FriendlyError(e));
                }
            };
            C<Button>("CopyAppearance").Click += delegate {
                try {
                    Clipboard.SetText(Theme.Json().Serialize(
                        Template.FromTheme("分享的外观", Read(), light)));
                    Status("已复制外观 JSON 到剪贴板（不含图片）");
                } catch (Exception e) {
                    Status("复制失败 · " + FriendlyError(e, "clipboard"));
                }
            };
            C<Button>("PasteAppearance").Click += delegate {
                if (EditingLocked || Loading) { Status("忙碌或回滚中，稍后再导入外观"); return; }
                try {
                    if (!Clipboard.ContainsText()) { Status("剪贴板里没有外观 JSON"); return; }
                    var text = Clipboard.GetText();
                    if (text.Length > 1024 * 1024) { Status("剪贴板内容过大，不是外观 JSON"); return; }
                    var template = ParseAppearance(text);
                    if (ApplyTemplate(template))
                        Status("已从剪贴板导入外观「" + template.Name + "」· Ctrl+Z 可撤销");
                } catch (Exception e) {
                    Status("导入失败 · " + FriendlyError(e, "json"));
                }
            };
            C<Button>("RandomTemplate").Click += delegate {
                if (EditingLocked || Loading || !ready) return;
                var pool = new System.Collections.Generic.List<Template>();
                Theme currentTheme = null;
                try { currentTheme = Read(); } catch (Exception) { }
                foreach (var t in Templates.BuiltIn)
                    if (currentTheme == null || !t.Matches(currentTheme) || t.Light != light) pool.Add(t);
                foreach (var t in prefs.Custom)
                    if (currentTheme == null || !t.Matches(currentTheme) || t.Light != light) pool.Add(t);
                if (pool.Count == 0) { Status("没有可随机切换的其他模板"); return; }
                ApplyTemplate(Templates.PickRandom(pool));
            };
            C<Button>("RestoreDraft").Click += delegate {
                if (prefs.Draft == null || Loading || EditingLocked) return;
                if (ApplyTemplate(prefs.Draft)) {
                    draftUndecided = false;
                    Status("已恢复外观草稿（图片与裁切不变）· Ctrl+Z 可撤销");
                } else if (!EditingLocked && !Loading) {
                    // Already that appearance: draft is decided, clear it
                    // so new edits regain draft protection (R10-07).
                    draftUndecided = false; ClearDraft();
                }
            };
            C<Button>("DiscardDraft").Click += delegate {
                if (prefs.Draft == null || Loading || EditingLocked) return;
                if (MessageBox.Show(Window, "丢弃未保存的外观草稿？",
                    "Mist", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                if (ClearDraft()) Status("已丢弃外观草稿");
            };
            historyBaseline = Read();
            historySignature = Signature(historyBaseline);
                lastScheduleSig = historySignature;
            savedSignature = historySignature;
            historyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            historyTimer.Tick += delegate { historyTimer.Stop(); CaptureHistory(); };
            C<Button>("Undo").Click += delegate { Undo(); };
            C<Button>("Redo").Click += delegate { Redo(); };
            C<Button>("SaveTemplate").Click += delegate { SaveCustomTemplate(); };
            C<Button>("ExportAppearance").Click += delegate { ExportConfig(false); };
            C<Button>("ExportBackup").Click += delegate { ExportConfig(true); };
            C<Button>("ImportConfig").Click += delegate { ImportConfig(); };
            C<Button>("RestoreAppearance").Click += delegate { RestoreAppearance(); };
            C<Button>("ClearRecent").Click += delegate {
                if (prefs.Recent.Count == 0) return;
                if (MessageBox.Show(Window, "清空最近使用记录？",
                    "Mist", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                prefs.Recent.Clear();
                bool ok = prefs.Save(prefsFolder);
                BuildRecentList();
                Status(ok ? "已清空最近使用记录" : "已清空列表，但写入磁盘失败，重启后可能恢复");
            };
            C<Button>("Help").Click += delegate { ShowHelp(); };
            C<Button>("PauseToggle").Click += delegate {
                if (PauseRequested != null) PauseRequested();
            };
            C<Button>("OpenLogFolder").Click += delegate {
                try {
                    System.IO.Directory.CreateDirectory(prefsFolder);
                    using (System.Diagnostics.Process.Start("explorer.exe", "\"" + prefsFolder + "\"")) { }
                } catch (Exception e) { Status("打开日志文件夹失败 · " + FriendlyError(e)); }
            };
            var search = C<TextBox>("SearchBox");
            search.Text = "搜索设置，如：模板、模糊、气泡";
            search.Foreground = Brush("#626882");
            search.GotFocus += delegate {
                if (search.Text.StartsWith("搜索设置")) {
                    search.Text = ""; search.Foreground = Brush("#202426");
                }
            };
            search.LostFocus += delegate {
                if (String.IsNullOrWhiteSpace(search.Text)) {
                    search.Text = "搜索设置，如：模板、模糊、气泡";
                    search.Foreground = Brush("#626882");
                }
            };
            search.KeyDown += (s, e) => {
                if (e.Key == Key.Enter) { SearchSettings(search.Text); e.Handled = true; }
            };
            Window.PreviewKeyDown += OnShortcut;
            // Double-click a slider to reset it to the appearance default.
            var sliderDefaults = new System.Collections.Generic.Dictionary<string, double> {
                { "Veil", 28 }, { "Side", 32 }, { "Blur", 18 }, { "GlassOpacity", 43 },
                { "SideBlurRadius", 18 }, { "SideGlassOpacity", 20 }, { "Reading", 15 },
                { "OutgoingStrength", 22 }, { "Radius", 22 }, { "Zoom", 100 }, { "SideZoom", 100 }
            };
            foreach (var pair in sliderDefaults) {
                var slider = Window.FindName(pair.Key) as Slider;
                if (slider == null) continue;
                double resetValue = pair.Value;
                slider.ToolTip = (slider.ToolTip == null ? "" : slider.ToolTip + " ") +
                    "双击复位为 " + resetValue;
                slider.MouseDoubleClick += delegate {
                    if (!EditingLocked) slider.Value = resetValue;
                };
            }
            // Click a numeric value label to type an exact value.
            foreach (var pair in new System.Collections.Generic.Dictionary<string, string> {
                { "ZoomValue", "Zoom" }, { "VeilValue", "Veil" }, { "WidthValue", "SideWidth" },
                { "SideZoomValue", "SideZoom" }, { "SideValue", "Side" }, { "BlurValue", "Blur" },
                { "GlassOpacityValue", "GlassOpacity" }, { "SideBlurRadiusValue", "SideBlurRadius" },
                { "SideGlassOpacityValue", "SideGlassOpacity" }, { "ReadingValue", "Reading" },
                { "OutgoingStrengthValue", "OutgoingStrength" }, { "RadiusValue", "Radius" }
            }) {
                var label = Window.FindName(pair.Key) as TextBlock;
                var slider = Window.FindName(pair.Value) as Slider;
                if (label == null || slider == null) continue;
                label.Cursor = System.Windows.Input.Cursors.Hand;
                label.ToolTip = "点击输入精确数值";
                var capturedSlider = slider;
                label.MouseLeftButtonUp += delegate {
                    if (EditingLocked || Loading) return;
                    if (!capturedSlider.IsEnabled) {
                        Status("该设置当前未启用，先打开对应开关再调整数值"); return;
                    }
                    var text = PromptName("输入数值",
                        "数值范围 " + capturedSlider.Minimum + "–" + capturedSlider.Maximum + "：",
                        ((int)capturedSlider.Value).ToString());
                    if (text == null) return;
                    double value;
                    string cleaned = text.Trim();
                    if (cleaned.EndsWith("%")) cleaned = cleaned.Substring(0, cleaned.Length - 1);
                    else if (cleaned.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                        cleaned = cleaned.Substring(0, cleaned.Length - 2);
                    if (!Double.TryParse(cleaned,
                            System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out value) ||
                            Double.IsNaN(value) || Double.IsInfinity(value)) {
                        Status("数值无效，未修改"); return;
                    }
                    capturedSlider.Value = Math.Max(capturedSlider.Minimum,
                        Math.Min(capturedSlider.Maximum, Math.Round(value)));
                };
            }
            // Disabled controls explain themselves on hover.
            foreach (var pair in new System.Collections.Generic.Dictionary<string, string> {
                { "Position", "拉伸填充时水平对齐不生效" },
                { "SideGlass", "侧栏跟随主图时不单独设置玻璃" },
                { "Blur", "需先开启顶栏轻磨砂或聊天输入框玻璃" },
                { "GlassOpacity", "需先开启聊天输入框玻璃" },
                { "SideBlurRadius", "需先开启侧栏玻璃" },
                { "SideGlassOpacity", "需先开启侧栏玻璃" },
                { "Radius", "需先开启气泡染色、输入框玻璃或回复卡片" },
                { "Side", "侧栏隐藏时遮罩不生效" },
                { "OutgoingAccent", "需先开启气泡染色" },
                { "OutgoingStrength", "需先开启气泡染色" }
            }) {
                var control = Window.FindName(pair.Key) as FrameworkElement;
                if (control == null) continue;
                if (control.ToolTip == null) control.ToolTip = pair.Value;
                ToolTipService.SetShowOnDisabled(control, true);
            }
            UpdateHistoryButtons();
            if (!prefs.Guided && !prefs.LoadFailed) {
                prefs.Guided = true;
                prefs.Save(prefsFolder);
                Window.Dispatcher.BeginInvoke(new Action(delegate {
                    Status("欢迎使用 Mist：选图后点「试用」看实效，满意再「保存并应用」；「模板」页有一键高级配色。");
                }), DispatcherPriority.Background);
            }
        }
        // Called at the end of Paint(); debounces slider drags into one
        // history entry instead of one per tick.
        string lastScheduleSig;
        void ScheduleCapture() {
            if (!ready || applyingHistory || historyTimer == null) return;
            // Preview-only changes (light/scene/side width) must not flash
            // the dirty mark or postpone trial sync: compare signatures.
            try {
                string sig = Signature(Read());
                if (sig == lastScheduleSig) return; // preview-only change: do not postpone capture
                lastScheduleSig = sig;
                if (sig == historySignature) { UpdateDirtyMark(); return; }
                string title = Window.Title ?? "";
                if (title.StartsWith("● ")) title = title.Substring(2);
                Window.Title = (sig != savedSignature ? "● " : "") + title;
            } catch (Exception) { }
            historyTimer.Stop();
            historyTimer.Start();
        }
        void CaptureHistory() {
            if (!ready || applyingHistory) return;
            Theme current;
            try { current = Read(); } catch (Exception) { return; }
            var sig = Signature(current);
            if (sig == historySignature) { UpdateDirtyMark(); return; }
            bool visualChanged = VisualSignature(current) != VisualSignature(historyBaseline);
            undoStack.Add(CaptureSnapshot(historyBaseline));
            if (undoStack.Count > 50) undoStack.RemoveAt(0);
            TrimHistoryBytes();
            redoStack.Clear();
            historyBaseline = current;
            historySignature = sig;
            lastScheduleSig = sig;
            UpdateHistoryButtons();
            UpdateDirtyMark();
            RefreshTemplateCurrentMark();
            if (visualChanged && Changed != null) Changed();
            if (sig == savedSignature) ClearDraft();
            else if (visualChanged) QueueDraftSave(current);
        }
        System.Windows.Threading.DispatcherTimer draftTimer;
        Theme draftPending;
        bool draftPendingLight;
        bool draftUndecided;
        bool draftSaveWarned;
        void QueueDraftSave(Theme current) {
            draftPending = current;
            draftPendingLight = light;
            if (draftTimer == null) {
                draftTimer = new System.Windows.Threading.DispatcherTimer {
                    Interval = TimeSpan.FromSeconds(2) };
                draftTimer.Tick += delegate {
                    draftTimer.Stop();
                    if (draftPending == null) return;
                    if (draftUndecided) {
                        // Keep the old draft until the user decides; the
                        // current edit will be captured on next change
                        // after restore/discard/save.
                        return;
                    }
                    prefs.Draft = Template.FromTheme("草稿", draftPending, draftPendingLight);
                    prefs.DraftSavedAt = DateTime.Now.ToString("MM-dd HH:mm");
                    if (prefs.Save(prefsFolder)) draftSaveWarned = false;
                    else if (!draftSaveWarned) {
                        draftSaveWarned = true;
                        Status("草稿自动保存失败（偏好损坏或磁盘问题），请尽快点「保存」");
                    }
                };
            }
            draftTimer.Stop(); draftTimer.Start();
        }
        internal bool ClearDraft() {
            draftPending = null;
            if (draftTimer != null) draftTimer.Stop();
            draftUndecided = false; draftSaveWarned = false;
            bool cleared = true;
            if (prefs.Draft != null) {
                prefs.Draft = null; prefs.DraftSavedAt = null;
                if (!prefs.Save(prefsFolder)) {
                    cleared = false;
                    Status("草稿清除写入失败，重启后可能再次提示");
                }
            }
            C<Button>("RestoreDraft").Visibility = Visibility.Collapsed;
            var discard = Window.FindName("DiscardDraft") as Button;
            if (discard != null) discard.Visibility = Visibility.Collapsed;
            return cleared;
        }
        // After 还原并停用: forget prefs/history so deleted data cannot be
        // written back by this still-open editor.
        internal void ResetFeatures() {
            prefs = new Prefs(); draftSaveWarned = false;
            light = false;
            undoStack.Clear(); redoStack.Clear();
            if (historyTimer != null) historyTimer.Stop();
            if (draftTimer != null) draftTimer.Stop();
            draftPending = null;
            try {
                historyBaseline = Read();
                historySignature = Signature(historyBaseline);
                lastScheduleSig = historySignature;
                savedSignature = historySignature;
            } catch (Exception) { }
            C<Button>("RestoreDraft").Visibility = Visibility.Collapsed;
            var discardReset = Window.FindName("DiscardDraft") as Button;
            if (discardReset != null) discardReset.Visibility = Visibility.Collapsed;
            draftUndecided = false;
            BuildTemplateCards();
            BuildRecentList();
            UpdateHistoryButtons();
            if (ready) Paint();
        }
        void TrimHistoryBytes() {
            // Cap retained picture payloads (~64 MB of base64) so repeated
            // large-image swaps cannot grow the tray process without bound.
            long total = 0;
            foreach (var snap in undoStack)
                total += (snap.Theme.Picture == null ? 0 : snap.Theme.Picture.Length) +
                         (snap.Theme.Panel == null ? 0 : snap.Theme.Panel.Length);
            while (total > 64L * 1024 * 1024 && undoStack.Count > 1) {
                var first = undoStack[0];
                total -= (first.Theme.Picture == null ? 0 : first.Theme.Picture.Length) +
                         (first.Theme.Panel == null ? 0 : first.Theme.Panel.Length);
                undoStack.RemoveAt(0);
            }
        }
        void PushHistoryNow() {
            if (historyTimer != null) historyTimer.Stop();
            CaptureHistory();
        }
        void ApplySnapshot(Snapshot snapshot, string message) {
            applyingHistory = true;
            try {
                light = snapshot.Light;
                if (prefs != null) { prefs.PreviewLight = light; prefs.Save(prefsFolder); }
                Load(snapshot.Theme.Clone());
                C<TextBlock>("FileLabel").Text = snapshot.Label;
                C<Slider>("SideWidth").Value = snapshot.SideWidth;
                historyBaseline = Read();
                historySignature = Signature(historyBaseline);
                lastScheduleSig = historySignature;
            } finally { applyingHistory = false; }
            UpdateHistoryButtons();
            RefreshTemplateCurrentMark();
            if (historySignature == savedSignature) ClearDraft();
            else QueueDraftSave(historyBaseline);
            if (Changed != null) Changed();
            Status(message);
        }
        void Undo() {
            if (EditingLocked || Loading) { Status("忙碌或回滚中不能撤销"); return; }
            PushHistoryNow();
            if (undoStack.Count == 0) { Status("没有可撤销的修改"); return; }
            var target = undoStack[undoStack.Count - 1];
            undoStack.RemoveAt(undoStack.Count - 1);
            redoStack.Add(CaptureSnapshot(historyBaseline));
            ApplySnapshot(target, "已撤销");
        }
        void Redo() {
            if (EditingLocked || Loading) { Status("忙碌或回滚中不能重做"); return; }
            int redoBefore = redoStack.Count;
            PushHistoryNow();
            if (redoStack.Count != redoBefore) { Status("有新修改，重做已失效"); return; }
            if (redoStack.Count == 0) { Status("没有可重做的修改"); return; }
            var target = redoStack[redoStack.Count - 1];
            redoStack.RemoveAt(redoStack.Count - 1);
            undoStack.Add(CaptureSnapshot(historyBaseline));
            ApplySnapshot(target, "已重做");
        }
        void UpdateDirtyMark() {
            string title = Window.Title ?? "";
            if (title.StartsWith("● ")) title = title.Substring(2);
            Window.Title = (Dirty ? "● " : "") + title;
        }
        void UpdateHistoryButtons() {
            UpdateDirtyMark();
            var undo = Window.FindName("Undo") as Button;
            var redo = Window.FindName("Redo") as Button;
            if (undo != null) undo.IsEnabled = undoStack.Count > 0;
            if (redo != null) redo.IsEnabled = redoStack.Count > 0;
        }
        void OnShortcut(object sender, KeyEventArgs e) {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            bool inText = Keyboard.FocusedElement is TextBox;
            if (e.Key == Key.F1) { ShowHelp(); e.Handled = true; return; }
            if (e.Key == Key.Escape && !inText && CancelTrialRequested != null &&
                CancelTrialRequested()) {
                e.Handled = true; return;
            }
            if (ctrl && e.Key == Key.F) {
                var box = C<TextBox>("SearchBox");
                box.Focus(); box.SelectAll(); e.Handled = true; return;
            }
            if (!ctrl) return;
            if (inText && e.Key != Key.S && e.Key != Key.T) return;
            switch (e.Key) {
                case Key.Z: if (shift) Redo(); else Undo(); e.Handled = true; break;
                case Key.Y: Redo(); e.Handled = true; break;
                case Key.S:
                    if (ApplyRequested != null) { ApplyRequested(); e.Handled = true; }
                    break;
                case Key.T:
                    if (TryRequested != null) { TryRequested(); e.Handled = true; }
                    break;
                case Key.O:
                    if (!EditingLocked && !Loading) Pick(false);
                    e.Handled = true; break;
                case Key.V:
                    if (!EditingLocked && !Loading) PasteImage(shift);
                    e.Handled = true;
                    break;
                case Key.E: ExportConfig(shift); e.Handled = true; break;
                case Key.I: ImportConfig(); e.Handled = true; break;
                case Key.D1: C<RadioButton>("PhotosTab").IsChecked = true; e.Handled = true; break;
                case Key.D2: C<RadioButton>("PanelTab").IsChecked = true; e.Handled = true; break;
                case Key.D3: C<RadioButton>("GlassTab").IsChecked = true; e.Handled = true; break;
                case Key.D4: C<RadioButton>("TemplatesTab").IsChecked = true; e.Handled = true; break;
            }
        }
        void ShowHelp() {
            MessageBox.Show(Window,
                "快速上手\n" +
                "1. 在「壁纸」页选择或拖入背景图，拖动/滚轮调整裁切。\n" +
                "2. 点「试用」在真实 ChatGPT 窗口预览，不满意点「取消试用」。\n" +
                "3. 满意后点「保存并应用」；「模板」页可一键套用高级配色。\n\n" +
                "快捷键\n" +
                "Ctrl+S 保存并应用 · Ctrl+T 试用/取消试用 · Ctrl+O 选择背景图\n" +
                "Ctrl+Z 撤销 · Ctrl+Y 重做 · Ctrl+1/2/3/4 切换页签 · F1 本帮助\n" +
                "Ctrl+V 粘贴主图 · Ctrl+Shift+V 粘贴侧栏图 · Ctrl+F 搜索设置 · Esc 取消试用\n" +
                "Ctrl+E 导出外观 · Ctrl+Shift+E 导出完整备份 · Ctrl+I 导入配置\n" +
                "预览区：方向键平移图片，Home 复位。\n\n" +
                "试用中可直接改设置，约 0.8 秒后自动同步到真实窗口。\n" +
                "未保存草稿会自动保存，下次打开可在「模板」页恢复。\n\n" +
                "连不上客户端时\n" +
                "1. 确认 ChatGPT 桌面客户端已打开并登录。\n" +
                "2. 完全退出 ChatGPT 后，点右上角「启动 ChatGPT」（对话记录不受影响）。\n" +
                "3. 若仍等待，完全退出客户端后重试；排障可到「模板」页打开日志文件夹。\n\n" +
                "小提示：外观可导出分享（不含图片）；完整备份含图片，换电脑导入即可恢复。\n" +
                "数值标签可点击输入精确值；暂停背景会保持，恢复后新保存的外观才生效。",
                "Mist 使用引导", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        void RestoreWindowLayout() {
            try {
                // Virtual screen so a window left on a second monitor is
                // restored there; size still capped to the primary work area.
                var area = SystemParameters.WorkArea;
                var virt = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
                if (prefs.WindowWidth >= Window.MinWidth && prefs.WindowWidth <= area.Width)
                    Window.Width = prefs.WindowWidth;
                if (prefs.WindowHeight >= Window.MinHeight && prefs.WindowHeight <= area.Height)
                    Window.Height = prefs.WindowHeight;
                if (prefs.WindowWidth > 0 &&
                    prefs.WindowLeft >= virt.Left - 100 && prefs.WindowLeft < virt.Right - 100 &&
                    prefs.WindowTop >= virt.Top - 50 && prefs.WindowTop < virt.Bottom - 50) {
                    Window.WindowStartupLocation = WindowStartupLocation.Manual;
                    Window.Left = prefs.WindowLeft;
                    Window.Top = prefs.WindowTop;
                }
                string[] tabs = { "PhotosTab", "PanelTab", "GlassTab", "TemplatesTab" };
                if (prefs.LastTab >= 0 && prefs.LastTab < tabs.Length)
                    C<RadioButton>(tabs[prefs.LastTab]).IsChecked = true;
                if (prefs.WindowMaximized) Window.WindowState = WindowState.Maximized;
            } catch (Exception) { /* layout memory is best-effort */ }
        }
        void SaveWindowLayout() {
            try {
                prefs.WindowMaximized = Window.WindowState == WindowState.Maximized;
                if (Window.WindowState == WindowState.Normal) {
                    prefs.WindowWidth = Window.Width;
                    prefs.WindowHeight = Window.Height;
                    prefs.WindowLeft = Window.Left;
                    prefs.WindowTop = Window.Top;
                }
                string[] tabs = { "PhotosTab", "PanelTab", "GlassTab", "TemplatesTab" };
                for (int i = 0; i < tabs.Length; i++)
                    if (C<RadioButton>(tabs[i]).IsChecked == true) prefs.LastTab = i;
                prefs.Save(prefsFolder);
            } catch (Exception) { }
        }
        void SearchSettings(string query) {
            query = (query ?? "").Trim();
            if (query.Length == 0 || query.StartsWith("搜索设置")) return;
            string tab = null, hint = null;
            // Exact template name wins over generic keywords, in query order.
            Template named = null; int namedAt = int.MaxValue;
            // Position first; at the same position the longer (more
            // specific) name wins, so "墨黑金 副本" hits the copy while
            // "墨黑金和宣纸白副本" still hits 墨黑金 first (R8-06).
            foreach (var t in Templates.BuiltIn) {
                int at = query.IndexOf(t.Name, StringComparison.Ordinal);
                if (at >= 0 && (at < namedAt ||
                    (at == namedAt && named != null && t.Name.Length > named.Name.Length)))
                    { named = t; namedAt = at; }
            }
            if (prefs != null)
                foreach (var t in prefs.Custom) {
                    int at = query.IndexOf(t.Name, StringComparison.Ordinal);
                    if (at >= 0 && (at < namedAt ||
                        (at == namedAt && named != null && t.Name.Length > named.Name.Length)))
                        { named = t; namedAt = at; }
                }
            if (named == null && (query.Contains("全局") || query.Contains("外观配色"))) {
                tab = "GlassTab"; hint = "在「外观」页";
            }
            else if (named != null) { tab = "TemplatesTab"; hint = "模板「" + named.Name + "」在「模板」页"; }
            else if (query.Contains("暂停") || query.Contains("恢复背景") ||
                     ContainsAny(query.ToLowerInvariant(), "pause", "resume")) {
                Status("「暂停/恢复背景」在窗口底部按钮，也可在托盘菜单操作"); return;
            }
            else if (ContainsAny(query, "模板", "主题", "配色", "撤销", "重做", "导出", "导入", "备份", "收藏", "草稿", "随机", "日志", "诊断", "剪贴板") ||
                     ContainsAny(query.ToLowerInvariant(), "template", "theme", "export", "import", "backup", "undo", "redo", "draft", "random", "copy", "clipboard", "log", "diagnostics", "appearance"))
                { tab = "TemplatesTab"; hint = "在「模板」页"; }
            else if (ContainsAny(query, "玻璃", "模糊", "磨砂", "气泡", "圆角", "回复", "卡片", "外观", "全局", "透明", "浓度") ||
                     ContainsAny(query.ToLowerInvariant(), "glass", "blur", "bubble", "radius", "opacity", "reading"))
                { tab = "GlassTab"; hint = "在「外观」页"; }
            else if (ContainsAny(query, "侧栏", "侧边", "高亮", "分隔", "强调色", "选中") ||
                     ContainsAny(query.ToLowerInvariant(), "sidebar", "panel", "accent", "highlight", "divider"))
                { tab = "PanelTab"; hint = "在「侧栏」页"; }
            else if (ContainsAny(query, "图片", "壁纸", "背景", "遮罩", "裁切", "最近", "缩放", "粘贴", "拖拽", "启动", "登录") ||
                     ContainsAny(query.ToLowerInvariant(), "image", "wallpaper", "picture", "recent", "paste", "zoom", "crop", "login", "startup", "veil"))
                { tab = "PhotosTab"; hint = "在「壁纸」页"; }
            if (tab == null) { Status("没找到「" + query + "」相关设置，试试：模板、模糊、气泡、侧栏"); return; }
            C<RadioButton>(tab).IsChecked = true;
            Status("「" + query + "」" + hint);
        }
        static bool ContainsAny(string text, params string[] keys) {
            foreach (var k in keys) if (text.Contains(k)) return true;
            return false;
        }
        // ---------- templates ----------
        Button TemplateCard(Template t, bool custom) {
            var panel = new StackPanel { Width = 128 };
            var swatch = new Border {
                Height = 44, CornerRadius = new CornerRadius(8),
                Background = Brush(t.SwatchBg ?? (t.Light ? "#fafafa" : "#18191b")),
                BorderBrush = Brush("#D8DFDF"), BorderThickness = new Thickness(1)
            };
            var dots = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 26, 0, 0) };
            dots.Children.Add(new System.Windows.Shapes.Ellipse {
                Width = 12, Height = 12, Fill = Brush(t.SwatchAccent ?? Accents.Colors[0]) });
            dots.Children.Add(new System.Windows.Shapes.Ellipse {
                Width = 12, Height = 12, Margin = new Thickness(5, 0, 0, 0),
                Fill = Brush(t.SwatchText ?? "#ffffff") });
            swatch.Child = dots;
            panel.Children.Add(swatch);
            panel.Children.Add(new TextBlock {
                Text = t.Name, FontWeight = FontWeights.DemiBold, Margin = new Thickness(2, 6, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis });
            panel.Children.Add(new TextBlock {
                Text = t.Scene, FontSize = 11, Foreground = Brush("#626882"),
                Margin = new Thickness(2, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            bool current = false;
            try { current = ready && t.Matches(Read()); } catch (Exception) { }
            if (current) panel.Children.Add(new TextBlock {
                Text = "● 当前", FontSize = 11, FontWeight = FontWeights.DemiBold,
                Foreground = Brush(t.SwatchAccent ?? Accents.Colors[0]),
                Margin = new Thickness(2, 1, 0, 0) });
            var button = new Button {
                Content = panel, Height = 110, Padding = new Thickness(6),
                BorderBrush = current ? Brush(t.SwatchAccent ?? Accents.Colors[0]) : Brush("#D8DFDF"),
                BorderThickness = new Thickness(current ? 2 : 1),
                Margin = new Thickness(0, 0, 8, 8), HorizontalContentAlignment = HorizontalAlignment.Left,
                ToolTip = t.Name + " · " + t.Scene + "\n" + t.Description + "\n点击应用（保留图片），Ctrl+Z 可撤销"
            };
            AutomationProperties.SetName(button, "应用模板：" + t.Name + "，" + t.Scene);
            var captured = t;
            button.Click += delegate { ApplyTemplate(captured); };
            button.ContextMenu = new ContextMenu();
            var colorOnly = new MenuItem { Header = "仅应用配色（强调色+气泡）" };
            colorOnly.Click += delegate { ApplyTemplate(captured, 1); };
            var glassOnly = new MenuItem { Header = "仅应用玻璃与遮罩" };
            glassOnly.Click += delegate { ApplyTemplate(captured, 2); };
            button.ContextMenu.Items.Add(colorOnly);
            button.ContextMenu.Items.Add(glassOnly);
            button.ToolTip += "\n右键可仅应用配色或玻璃遮罩、复制模板或复制 JSON";
            {
                var delete = new MenuItem { Header = "删除这个模板" };
                delete.Click += delegate {
                    if (EditingLocked) { Status("忙碌或回滚中，稍后再删除模板"); return; }
                    if (MessageBox.Show(Window, "删除自定义模板「" + captured.Name + "」？",
                        "Mist", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    prefs.Custom.Remove(captured);
                    bool ok = prefs.Save(prefsFolder);
                    BuildTemplateCards();
                    Status(ok ? "已删除模板「" + captured.Name + "」" : "已从列表删除，但写入磁盘失败，重启后可能恢复");
                };
                var rename = new MenuItem { Header = "重命名" };
                rename.Click += delegate {
                    if (EditingLocked) { Status("忙碌或回滚中，稍后再重命名"); return; }
                    var name = PromptName("重命名模板", "新名字：", captured.Name);
                    if (name == null) return;
                    name = name.Trim();
                    if (name.Length == 0) { Status("模板名称不能为空"); return; }
                    if (name.Length > 40) name = name.Substring(0, 40);
                    foreach (var other in prefs.Custom)
                        if (other != captured && String.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase)) {
                            Status("已有同名模板「" + name + "」"); return;
                        }
                    captured.Name = name;
                    bool ok = prefs.Save(prefsFolder);
                    BuildTemplateCards();
                    Status(ok ? "已重命名为「" + name + "」" : "已改名，但写入磁盘失败，重启后可能恢复");
                };
                var update = new MenuItem { Header = "用当前外观更新" };
                update.Click += delegate {
                    if (EditingLocked || Loading || !ready) { Status("忙碌或回滚中，稍后再更新模板"); return; }
                    var fresh = Template.FromTheme(captured.Name, Read(), light);
                    fresh.Id = captured.Id;
                    int at = prefs.Custom.IndexOf(captured);
                    if (at >= 0) prefs.Custom[at] = fresh;
                    bool ok = prefs.Save(prefsFolder);
                    BuildTemplateCards();
                    Status(ok ? "已用当前外观更新「" + captured.Name + "」" : "已更新列表，但写入磁盘失败，重启后可能恢复");
                };
                var copyJson = new MenuItem { Header = "复制为外观 JSON" };
                copyJson.Click += delegate {
                    try {
                        Clipboard.SetText(Theme.Json().Serialize(captured));
                        Status("已复制模板「" + captured.Name + "」的外观 JSON");
                    } catch (Exception e) {
                        Status("复制失败 · " + FriendlyError(e, "clipboard"));
                    }
                };
                var duplicate = new MenuItem { Header = custom ? "复制一份" : "复制为自定义模板" };
                duplicate.Click += delegate {
                    if (EditingLocked || Loading) { Status("忙碌或回滚中，稍后再复制模板"); return; }
                    if (prefs.Custom.Count >= 24) { Status("自定义模板已达 24 个上限"); return; }
                    string baseName = captured.Name + " 副本";
                    if (baseName.Length > 40) baseName = baseName.Substring(0, 40);
                    string name = baseName; int n = 2;
                    while (prefs.Custom.Exists(other => String.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase))) {
                        string suffix = " " + n++;
                        name = baseName.Substring(0, Math.Min(baseName.Length, 40 - suffix.Length)) + suffix;
                    }
                    var copy = Theme.Json().Deserialize<Template>(Theme.Json().Serialize(captured));
                    copy.Id = "custom-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                    if (!custom) { copy.Scene = "自定义"; copy.Description = "复制自内置模板「" + captured.Name + "」"; }
                    copy.Name = name;
                    prefs.Custom.Insert(0, copy);
                    bool ok = prefs.Save(prefsFolder);
                    BuildTemplateCards();
                    Status(ok ? "已复制模板「" + name + "」" : "已复制到列表，但写入磁盘失败，重启后可能丢失");
                };
                button.ContextMenu.Items.Add(duplicate);
                button.ContextMenu.Items.Add(copyJson);
                if (custom) {
                    button.ContextMenu.Items.Add(rename);
                    button.ContextMenu.Items.Add(update);
                    button.ContextMenu.Items.Add(delete);
                    button.ToolTip += "\n右键可重命名、更新或删除";
                }
            }
            return button;
        }
        string templateCurrentKey;
        void RefreshTemplateCurrentMark() {
            // Rebuild cards only when which template (if any) is current
            // actually changed, so manual tweaks clear the ● 当前 mark
            // without stealing focus on every slider tick.
            try {
                var theme = Read();
                string key = "";
                foreach (var t in Templates.BuiltIn) if (t.Matches(theme)) key += t.Id + ";";
                foreach (var t in prefs.Custom) if (t.Matches(theme)) key += t.Id + ";";
                if (key != templateCurrentKey) BuildTemplateCards();
            } catch (Exception) { }
        }
        void BuildTemplateCards() {
            var builtIn = C<WrapPanel>("TemplateCards");
            builtIn.Children.Clear();
            foreach (var t in Templates.BuiltIn) builtIn.Children.Add(TemplateCard(t, false));
            var custom = C<WrapPanel>("CustomCards");
            custom.Children.Clear();
            if (prefs.Custom.Count == 0) {
                custom.Children.Add(new TextBlock {
                    Text = "还没有自定义模板。调好外观后点下方按钮保存。",
                    Foreground = Brush("#626882"), Margin = new Thickness(0, 0, 0, 4) });
            }
            foreach (var t in prefs.Custom) custom.Children.Add(TemplateCard(t, true));
            try {
                var theme = Read();
                string key = "";
                foreach (var t in Templates.BuiltIn) if (ready && t.Matches(theme)) key += t.Id + ";";
                foreach (var t in prefs.Custom) if (ready && t.Matches(theme)) key += t.Id + ";";
                templateCurrentKey = key;
            } catch (Exception) { templateCurrentKey = null; }
        }
        bool ApplyTemplate(Template template) { return ApplyTemplate(template, 0); }
        bool ApplyTemplate(Template template, int scope) {
            if (EditingLocked || Loading || !ready) { Status("当前忙碌或回滚中，稍后再应用模板"); return false; }
            try {
                var currentTheme = Read();
                var probe = currentTheme.Clone();
                template.ApplyTo(probe, scope);
                if (Signature(probe) == Signature(currentTheme) &&
                    (scope != 0 || template.Light == light)) {
                    if (scope == 0 && prefs != null) {
                        prefs.PreviewLight = template.Light; prefs.Save(prefsFolder);
                    }
                    Status("已经是「" + template.Name + "」" +
                        (scope == 1 ? "配色" : scope == 2 ? "玻璃与遮罩" : "外观"));
                    return false;
                }
            } catch (Exception) { }
            PushHistoryNow();
            var before = Read();
            var beforeSnapshot = CaptureSnapshot(before);
            var theme = before.Clone();
            template.ApplyTo(theme, scope);
            if (scope == 0) light = template.Light;
            applyingHistory = true;
            try {
                Load(theme, true);
                historyBaseline = Read();
                historySignature = Signature(historyBaseline);
                lastScheduleSig = historySignature;
            } finally { applyingHistory = false; }
            if (scope == 0 && prefs != null) { prefs.PreviewLight = light; prefs.Save(prefsFolder); }
            // One undo step returns to the pre-template appearance.
            undoStack.Add(beforeSnapshot);
            if (undoStack.Count > 50) undoStack.RemoveAt(0);
            TrimHistoryBytes();
            redoStack.Clear();
            UpdateHistoryButtons();
            BuildTemplateCards();
            if (Changed != null) Changed();
            if (historySignature == savedSignature) ClearDraft();
            else QueueDraftSave(historyBaseline);
            string applied = scope == 1 ? "已应用「" + template.Name + "」的配色（强调色+气泡）" :
                scope == 2 ? "已应用「" + template.Name + "」的玻璃与遮罩" :
                "已应用模板「" + template.Name + "」";
            if (scope == 0)
                applied += template.Light ? " · 预览为浅色，实际明暗跟随客户端" : " · 预览为深色，实际明暗跟随客户端";
            Status(applied + " · 点「试用」看实效，Ctrl+Z 可撤销");
            return true;
        }
        void SaveCustomTemplate() {
            if (EditingLocked || Loading || !ready) { Status("忙碌或回滚中，稍后再保存模板"); return; }
            int suffix = prefs.Custom.Count + 1;
            while (prefs.Custom.Exists(t => String.Equals(t.Name, "我的模板 " + suffix, StringComparison.OrdinalIgnoreCase)))
                suffix++;
            var name = PromptName("保存模板", "给当前外观起个名字：", "我的模板 " + suffix);
            if (name == null) return;
            name = name.Trim();
            if (name.Length == 0) { Status("模板名称不能为空"); return; }
            bool truncated = name.Length > 40;
            if (truncated) name = name.Substring(0, 40);
            bool exists = prefs.Custom.Exists(t => String.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            if (exists && MessageBox.Show(Window, "已有同名模板「" + name + "」，覆盖它吗？",
                "Mist", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            if (!exists && prefs.Custom.Count >= 24 && MessageBox.Show(Window,
                "自定义模板已达 24 个上限，保存将移除最旧的一个。继续吗？",
                "Mist", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            bool rebuild = prefs.LoadFailed;
            if (rebuild && MessageBox.Show(Window, "偏好文件已损坏（原文件已保留为 prefs.json.corrupt）。以空偏好重建并保存这个模板吗？旧的自定义模板/最近/布局记忆将丢失。",
                "Mist", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) {
                Status("已取消保存模板；偏好仍为损坏状态，未覆盖原文件"); return;
            }
            prefs.Custom.RemoveAll(t => String.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            prefs.Custom.Insert(0, Template.FromTheme(name, Read(), light));
            if (prefs.Custom.Count > 24) prefs.Custom.RemoveRange(24, prefs.Custom.Count - 24);
            bool savedOk = rebuild ? prefs.SaveRebuild(prefsFolder) : prefs.Save(prefsFolder);
            BuildTemplateCards();
            Status((savedOk ? "已保存模板「" + name + "」" : "模板已加入列表，但写入磁盘失败，重启后可能丢失") +
                (truncated ? "（名称超 40 字已截断）" : ""));
        }
        string PromptName(string title, string label, string initial) {
            var box = new TextBox { Text = initial, Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(8, 5, 8, 5) };
            var ok = new Button { Content = "保存", Width = 84, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "取消", Width = 84, IsCancel = true };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            buttons.Children.Add(ok); buttons.Children.Add(cancel);
            var panel = new StackPanel { Margin = new Thickness(18) };
            panel.Children.Add(new TextBlock { Text = label });
            panel.Children.Add(box);
            panel.Children.Add(buttons);
            var dialog = new Window {
                Title = title, Width = 360, SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Window,
                ResizeMode = ResizeMode.NoResize, Content = panel,
                FontFamily = Window.FontFamily, FontSize = 13
            };
            ok.Click += delegate { dialog.DialogResult = true; };
            box.SelectAll();
            box.Focus();
            return dialog.ShowDialog() == true ? box.Text : null;
        }
        void RestoreAppearance() {
            var defaults = new Theme {
                TopGlass = true, InputGlass = true, TintBubble = true,
                Veil = 28, Side = 32, Blur = 18, GlassOpacity = 43,
                SideBlurRadius = 18, SideGlassOpacity = 20, Radius = 22,
                Reading = 15, OutgoingStrength = 22
            };
            if (ApplyTemplate(Template.FromTheme("外观默认", defaults, light)))
                Status("已恢复外观默认（图片未动）· Ctrl+Z 可撤销");
        }
        // ---------- import / export ----------
        void ExportConfig(bool full) {
            if (EditingLocked || Loading) { Status("忙碌或导入中，稍后再导出"); return; }
            var dialog = new Microsoft.Win32.SaveFileDialog {
                Title = full ? "导出完整备份（含图片）" : "导出外观（不含图片）",
                Filter = "Mist 配置 JSON|*.json",
                FileName = (full ? "mist-backup-" : "mist-appearance-") + DateTime.Now.ToString("yyyyMMdd") + ".json"
            };
            if (!String.IsNullOrEmpty(prefs.LastConfigDir) && Directory.Exists(prefs.LastConfigDir))
                dialog.InitialDirectory = prefs.LastConfigDir;
            if (dialog.ShowDialog(Window) != true) return;
            try {
                var targetName = Path.GetFileName(dialog.FileName);
                string lower = targetName.ToLowerInvariant();
                if (lower == "theme.json" || lower == "prefs.json" ||
                    lower.StartsWith("theme.json.bak") || lower.StartsWith("prefs.json.") ||
                    (lower.StartsWith("backup-") && lower.EndsWith(".json")))
                    throw new InvalidDataException("不能覆盖 Mist 自己的配置文件或备份，请换个文件名。");
                prefs.LastConfigDir = Path.GetDirectoryName(dialog.FileName);
                prefs.Save(prefsFolder);
                string json = full
                    ? Theme.Json().Serialize(Read())
                    : Theme.Json().Serialize(Template.FromTheme("导出的外观", Read(), light));
                var staging = dialog.FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try {
                    File.WriteAllText(staging, json, new System.Text.UTF8Encoding(false));
                    if (File.Exists(dialog.FileName)) File.Replace(staging, dialog.FileName, null);
                    else File.Move(staging, dialog.FileName);
                } finally {
                    try { if (File.Exists(staging)) File.Delete(staging); }
                    catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
                Status((full ? "已导出完整备份「" + targetName + "」（含图片与登录设置，请勿公开分享）" : "已导出外观「" + targetName + "」（不含图片，可分享）") + (Dirty ? " · 含未保存改动" : ""));
            } catch (Exception e) {
                Status("导出失败 · " + FriendlyError(e));
            }
        }
        void ImportConfig() {
            if (EditingLocked || Loading) { Status("忙碌或导入中，请稍后再导入配置"); return; }
            var dialog = new Microsoft.Win32.OpenFileDialog {
                Title = "导入 Mist 配置", Filter = "Mist 配置 JSON|*.json|所有文件|*.*"
            };
            if (!String.IsNullOrEmpty(prefs.LastConfigDir) && Directory.Exists(prefs.LastConfigDir))
                dialog.InitialDirectory = prefs.LastConfigDir;
            if (dialog.ShowDialog(Window) != true) return;
            prefs.LastConfigDir = Path.GetDirectoryName(dialog.FileName);
            prefs.Save(prefsFolder);
            ImportFromFile(dialog.FileName);
        }
        // An appearance file must actually carry appearance fields;
        // {} or prefs.json would otherwise deserialize to an all-zero
        // template and silently clear the user's appearance.
        static Template ParseAppearance(string text) {
            var probe = Theme.Json().Deserialize<System.Collections.Generic.Dictionary<string, object>>(text);
            if (probe == null) throw new InvalidDataException("配置内容为空。");
            var keys = new System.Collections.Generic.HashSet<string>(
                probe.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (var key in new[] { "Accent", "OutgoingAccent", "OutgoingStrength",
                    "Veil", "Side", "Reading", "Blur", "GlassOpacity", "SideBlurRadius",
                    "SideGlassOpacity", "Radius", "TopGlass", "InputGlass", "TintBubble",
                    "SideGlass", "GlobalSurfaces", "Highlight", "Hover", "Divider",
                    "ReplyOptionCards", "ReplyFileCards", "CatalogSurfaces", "OverlaySurfaces" })
                if (!keys.Contains(key))
                    throw new InvalidDataException("这不是完整 Mist 外观文件（缺少 " + key + " 字段）。");
            if (probe.ContainsKey("Picture") || probe.ContainsKey("Custom") || probe.ContainsKey("Recent"))
                throw new InvalidDataException("这是完整备份或偏好文件，请用「导入配置」导入完整备份。");
            var template = Theme.Json().Deserialize<Template>(text);
            if (template == null) throw new InvalidDataException("配置内容为空。");
            template.Clamp();
            return template;
        }
        void ImportFromFile(string fileName) {
            if (EditingLocked || Loading) { Status("忙碌或导入中，请稍后再导入配置"); return; }
            try {
                if (new FileInfo(fileName).Length > 24 * 1024 * 1024)
                    throw new InvalidDataException("文件过大，不是有效的 Mist 配置。");
                string text = File.ReadAllText(fileName);
                var beforeImport = Read();
                var probe = Theme.Json().Deserialize<System.Collections.Generic.Dictionary<string, object>>(text);
                object pictureValue;
                bool isFullBackup = probe != null && probe.TryGetValue("Picture", out pictureValue) &&
                    pictureValue is string && ((string)pictureValue).Length > 0;
                if (isFullBackup) {
                    var theme = Theme.Json().Deserialize<Theme>(text);
                    if (theme == null) throw new InvalidDataException("配置内容为空。");
                    theme.CheckDecodable();
                    var confirm = MessageBox.Show(Window,
                        "导入完整备份？\n\n将替换当前图片与全部外观" +
                        (theme.Start ? "，并开启登录自动恢复" : "") +
                        "。导入后可 Ctrl+Z 撤销，保存前不会写入磁盘。",
                        "Mist", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                    if (confirm != MessageBoxResult.Yes) { Status("已取消导入"); return; }
                    var beforeSnapshot = CaptureSnapshot(beforeImport);
                    applyingHistory = true;
                    try {
                        Load(theme);
                        historyBaseline = Read();
                        historySignature = Signature(historyBaseline);
                lastScheduleSig = historySignature;
                    } finally { applyingHistory = false; }
                    C<TextBlock>("FileLabel").Text = "导入的备份图片";
                    undoStack.Add(beforeSnapshot);
                    if (undoStack.Count > 50) undoStack.RemoveAt(0);
                    TrimHistoryBytes();
                    redoStack.Clear();
                    UpdateHistoryButtons();
                    RefreshTemplateCurrentMark();
                    if (historySignature == savedSignature) ClearDraft();
                    else QueueDraftSave(historyBaseline);
                    if (Changed != null) Changed();
                    Status("已导入完整备份 · 点「试用」确认效果，Ctrl+Z 可撤销");
                } else {
                    var template = ParseAppearance(text);
                    if (ApplyTemplate(template))
                        Status("已导入外观「" + template.Name + "」· Ctrl+Z 可撤销");
                }
            } catch (Exception e) {
                Status("导入失败 · " + FriendlyError(e, "json"));
            }
        }
        void PasteImage(bool side = false) {
            if (EditingLocked || Loading) { Status("正在导入或回滚中，稍后再粘贴"); return; }
            try {
                if (Clipboard.ContainsImage()) {
                    var image = Clipboard.GetImage();
                    if (image == null) { Status("剪贴板里没有可用图片"); return; }
                    var temp = Path.Combine(Path.GetTempPath(),
                        "mist-paste-" + Guid.NewGuid().ToString("N") + ".png");
                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                    using (var stream = File.Create(temp)) encoder.Save(stream);
                    Import(temp, side, false);
                    Status("正在导入剪贴板图片…");
                    var cleanup = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
                    cleanup.Tick += delegate {
                        cleanup.Stop();
                        try { File.Delete(temp); } catch (Exception) { }
                    };
                    cleanup.Start();
                } else if (Clipboard.ContainsFileDropList()) {
                    var files = Clipboard.GetFileDropList();
                    string chosen = null;
                    foreach (string file in files) {
                        string ext = Path.GetExtension(file).ToLowerInvariant();
                        if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".bmp" ||
                            ext == ".webp" || ext == ".gif" || ext == ".tiff") { chosen = file; break; }
                    }
                    if (chosen != null) Import(chosen, side);
                    else Status("剪贴板文件里没有图片");
                } else Status("剪贴板里没有图片，先复制一张图再按 Ctrl+V");
            } catch (Exception e) {
                Status("粘贴失败 · " + FriendlyError(e, "clipboard"));
            }
        }
        // ---------- recent pictures ----------
        void BuildRecentList() {
            var list = C<StackPanel>("RecentList");
            list.Children.Clear();
            if (prefs.Recent.Count == 0) {
                list.Children.Add(new TextBlock {
                    Text = "选过的图片会出现在这里，方便快速换回。",
                    Foreground = Brush("#626882") });
                return;
            }
            foreach (var path in prefs.Recent) {
                var captured = path;
                var button = new Button {
                    Content = Path.GetFileName(path), Height = 30,
                    Margin = new Thickness(0, 0, 0, 6),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    ToolTip = Path.GetFileName(path) + " · " +
                        Path.GetFileName(Path.GetDirectoryName(path) ?? "") + " 文件夹"
                };
                AutomationProperties.SetName(button, "最近图片：" + Path.GetFileName(path));
                button.ContextMenu = new ContextMenu();
                var remove = new MenuItem { Header = "从最近使用移除" };
                remove.Click += delegate {
                    prefs.Recent.Remove(captured);
                    bool ok = prefs.Save(prefsFolder);
                    BuildRecentList();
                    Status(ok ? "已从最近使用移除" : "已移除，但写入磁盘失败，重启后可能恢复");
                };
                var asSide = new MenuItem { Header = "设为侧栏图" };
                asSide.Click += delegate {
                    if (File.Exists(captured)) Import(captured, true);
                    else Status("这张图片已不在原位置");
                };
                var openFolder = new MenuItem { Header = "打开所在文件夹" };
                openFolder.Click += delegate {
                    try {
                        if (File.Exists(captured))
                            using (System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + captured + "\"")) { }
                        else Status("这张图片已不在原位置");
                    } catch (Exception e) { Status("打开文件夹失败 · " + FriendlyError(e)); }
                };
                button.ContextMenu.Items.Add(asSide);
                button.ContextMenu.Items.Add(openFolder);
                button.ContextMenu.Items.Add(remove);
                button.Click += delegate {
                    if (!File.Exists(captured)) {
                        prefs.Recent.Remove(captured);
                        bool ok = prefs.Save(prefsFolder);
                        BuildRecentList();
                        Status(ok ? "这张图片已不在原位置，已从最近使用移除" : "这张图片已不在原位置；移除写入失败，重启后可能恢复");
                        return;
                    }
                    Import(captured, false);
                };
                list.Children.Add(button);
            }
        }
        void RememberRecent(string path) {
            if (prefs == null) return;
            prefs.RememberRecent(path);
            prefs.Save(prefsFolder);
            BuildRecentList();
        }
    }
}
