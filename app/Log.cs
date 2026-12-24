using System;
using System.IO;

namespace Mist {
    // Minimal rolling log for field diagnosis. Never logs image payloads,
    // theme JSON, or page content -- only status transitions and exception
    // types/messages. Capped at ~1 MB with a single .1 generation.
    internal static class Log {
        static readonly object Gate = new object();
        static string PathFor() {
            var folder = Setup.CurrentFolder ?? System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MistWallpaper");
            return System.IO.Path.Combine(folder, "mist.log");
        }
        internal static void Write(string message) {
            try {
                lock (Gate) {
                    var path = PathFor();
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    var info = new FileInfo(path);
                    if (info.Exists && info.Length > 1024 * 1024) {
                        var old = path + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(path, old);
                    }
                    string line = (message ?? "").Replace("\r", " ").Replace("\n", " ");
                    if (line.Length > 2048) line = line.Substring(0, 2048) + "...[truncated]";
                    File.AppendAllText(path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + line + "\r\n");
                }
            } catch (Exception) { /* logging must never break the app */ }
        }
        internal static void Error(string where, Exception e) {
            Write(where + " " + e.GetType().Name + ": " + e.GetBaseException().Message);
        }
    }
}
