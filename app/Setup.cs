using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Linq;
using System.Text;

namespace Mist {
    internal class Setup {
        internal readonly string Folder, State, Startup, Shortcut, DesktopLink;
        internal static readonly string Binary=Assembly.GetExecutingAssembly().Location;
        // Set by the live Setup instance so Editor prefs follow the same
        // (possibly sandboxed) folder as theme.json instead of hard-coding
        // LocalAppData.
        internal static string CurrentFolder;
        internal Setup(string sandbox=null) {
            Folder=sandbox??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MistWallpaper");
            CurrentFolder=Folder;
            State=Path.Combine(Folder,"theme.json");
            Startup=Path.Combine(sandbox??Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Mist Wallpaper.lnk");
            Shortcut=Path.Combine(sandbox??Environment.GetFolderPath(Environment.SpecialFolder.Programs),"ChatGPT (Mist).lnk");
            DesktopLink=Path.Combine(sandbox??Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                sandbox==null?"ChatGPT (Mist).lnk":"Desktop (Mist).lnk");
        }
        static byte[] Hash(string file) {
            using(var sha=SHA256.Create())
            using(var input=File.OpenRead(file)) return sha.ComputeHash(input);
        }
        internal static void Link(string path,string exe,string args) {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try {
                dynamic link=shell.CreateShortcut(path);
                try {
                    link.TargetPath=exe;
                    link.WorkingDirectory=Path.GetDirectoryName(exe);
                    link.Arguments=args;
                    link.Description="Mist - ChatGPT 背景";
                    link.IconLocation=exe+",0";
                    link.Save();
                } finally {Marshal.FinalReleaseComObject(link);}
                dynamic check=shell.CreateShortcut(path);
                try {
                    if(!SamePath((string)check.TargetPath,exe) || check.Arguments!=args)
                        throw new IOException("快捷方式保存失败");
                } finally {Marshal.FinalReleaseComObject(check);}
            } finally {Marshal.FinalReleaseComObject(shell);}
        }
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern uint GetLongPathNameW(string shortPath,StringBuilder output,uint capacity);
        static string LongName(string path) {
            var output=new StringBuilder(512);
            var len=GetLongPathNameW(path,output,(uint)output.Capacity);
            if(len>=(uint)output.Capacity && len<32768) {
                output=new StringBuilder((int)len+1);
                len=GetLongPathNameW(path,output,(uint)output.Capacity);
            }
            return len>0 && len<(uint)output.Capacity?output.ToString():null;
        }
        static string CanonicalShortcutPath(string path) {
            if(String.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path))return null;
            var full=Path.GetFullPath(path);
            var existing=LongName(full);
            if(existing!=null)return existing;
            // A staged shortcut may point at a binary not yet installed.
            // The parent exists; expand its alias without guessing a leaf.
            var parent=Path.GetDirectoryName(full);
            var directory=String.IsNullOrEmpty(parent)?null:LongName(parent);
            return directory==null?full:Path.Combine(directory,Path.GetFileName(full));
        }
        static bool SamePath(string a,string b) {
            if(String.IsNullOrWhiteSpace(a)||String.IsNullOrWhiteSpace(b))return false;
            if(String.Equals(a,b,StringComparison.OrdinalIgnoreCase))return true;
            try {
                var left=CanonicalShortcutPath(a);
                var right=CanonicalShortcutPath(b);
                return left!=null&&right!=null&&String.Equals(left,right,StringComparison.OrdinalIgnoreCase);
            } catch(ArgumentException) {return false;}
              catch(NotSupportedException) {return false;}
              catch(PathTooLongException) {return false;}
        }
        static bool OwnsLink(string path,string exe,string args) {
            if(!File.Exists(path)) return false;
            try {
                var type=Type.GetTypeFromProgID("WScript.Shell");
                if(type==null) return false;
                dynamic shell=Activator.CreateInstance(type);
                try {
                    dynamic link=shell.CreateShortcut(path);
                    try { return SamePath((string)link.TargetPath,exe) && link.Arguments==args; }
                    finally { Marshal.FinalReleaseComObject(link); }
                } finally { Marshal.FinalReleaseComObject(shell); }
            } catch(System.Runtime.InteropServices.COMException) { return false; }
              catch(UnauthorizedAccessException) { return false; }
              catch(IOException) { return false; }
        }
        // A filename alone does not establish ownership of a previous version.
        static bool IsPriorMist(string file) {
            try {
                var name=AssemblyName.GetAssemblyName(file);
                var current=Assembly.GetExecutingAssembly().GetName();
                if(name.Name!=current.Name && name.Name!="Mist" && name.Name!="Studio" &&
                    !name.Name.StartsWith("Mist-2.",StringComparison.Ordinal)) return false;
                var size=new FileInfo(file).Length;
                if(size<4096 || size>8*1024*1024) return false;
                var bytes=File.ReadAllBytes(file);
                // Older cross-builds had default assembly versions. Confirm both
                // identities without loading the assembly or locking its file.
                return HasMarker(bytes,@"Local\Mist.Wallpaper.Main") && HasMarker(bytes,"mist-wallpaper-v1");
            } catch(BadImageFormatException) { return false; }
            catch(FileLoadException) { return false; }
            catch(IOException) { return false; }
            catch(UnauthorizedAccessException) { return false; }
            catch(ArgumentException) { return false; }
        }
        static bool HasMarker(byte[] bytes,string text) {
            byte[] pattern=System.Text.Encoding.Unicode.GetBytes(text);
            for(int i=0;i<=bytes.Length-pattern.Length;i++) {
                int p=0;
                while(p<pattern.Length && bytes[i+p]==pattern[p]) p++;
                if(p==pattern.Length) return true;
            }
            return false;
        }
        sealed class InstallTransaction : IDisposable {
            sealed class Change {
                internal string Path,Stage,Backup,KeepBackupAs;
                internal bool Installed,HadOriginal;
            }
            readonly System.Collections.Generic.List<Change> changes=new System.Collections.Generic.List<Change>();
            // Staging must never live in Startup/Programs/Desktop: a staged
            // .lnk there is a working shortcut, and a crash before Commit
            // would leave it to auto-run at next logon. Stage under the data
            // folder instead (same volume in practice; File.Move across
            // volumes still works, only atomicity of Replace is affected --
            // verify Folder and targets share a volume, else fall back).
            internal static string StageDir;
            static string Temp(string path,string extension) {
                var dir=StageDir??Path.GetDirectoryName(path);
                // File.Replace needs staging and target on one volume; a
                // redirected Desktop/Startup on another drive falls back to
                // the target directory (original behaviour) for that file.
                if(!String.Equals(Path.GetPathRoot(dir),Path.GetPathRoot(path),StringComparison.OrdinalIgnoreCase)) {
                    // Never stage a .lnk inside Startup itself (crash residue
                    // would auto-run at logon). Use a sibling temp folder on
                    // the same volume instead.
                    var parent=Path.GetDirectoryName(path);
                    dir=Path.Combine(Path.GetDirectoryName(parent)??parent,".mist-staging");
                }
                Directory.CreateDirectory(dir);
                return Path.Combine(dir,".mist-"+Guid.NewGuid().ToString("N")+extension);
            }
            internal string Stage(string path,string keepBackupAs=null) {
                var change=new Change {Path=path,Stage=Temp(path,Path.GetExtension(path)),Backup=Temp(path,".bak"),KeepBackupAs=keepBackupAs};
                changes.Add(change);
                return change.Stage;
            }
            internal void Delete(string path) {
                if(File.Exists(path)) changes.Add(new Change {Path=path,Backup=Temp(path,".bak")});
            }
            internal void Commit() {
                try {
                    foreach(var c in changes) {
                        c.HadOriginal=File.Exists(c.Path);
                        if(c.Stage==null) {
                            if(!c.HadOriginal) continue;
                            File.Move(c.Path,c.Backup);
                        } else if(c.HadOriginal) File.Replace(c.Stage,c.Path,c.Backup);
                        else File.Move(c.Stage,c.Path);
                        c.Installed=true;
                    }
                } catch(Exception original) {
                    Exception rollback=null;
                    for(int i=changes.Count-1;i>=0;i--) {
                        var c=changes[i];
                        // Also recognize a preserved original if Replace failed after creating its backup.
                        if(!c.Installed && !File.Exists(c.Backup)) continue;
                        try {
                            if(c.HadOriginal) {
                                if(File.Exists(c.Path)) File.Replace(c.Backup,c.Path,null);
                                else File.Move(c.Backup,c.Path);
                            } else File.Delete(c.Path);
                        } catch(Exception ex) { if(rollback==null) rollback=ex; }
                    }
                    if(rollback!=null) throw new IOException("保存失败，部分原文件不能自动恢复；已保留暂存目录中的 .mist-*.bak，请勿删除。",new AggregateException(original,rollback));
                    throw;
                }
                foreach(var c in changes) {
                    // Keep the previous theme.json as theme.json.bak so the
                    // Load fallback always has a recent known-good copy.
                    if(c.KeepBackupAs!=null && c.HadOriginal && File.Exists(c.Backup)) {
                        try {
                            if(File.Exists(c.KeepBackupAs)) File.Replace(c.Backup,c.KeepBackupAs,null);
                            else File.Move(c.Backup,c.KeepBackupAs);
                            continue;
                        } catch(Exception e) {
                            // Keep the preserved original instead of deleting
                            // it: rename beside the target for manual recovery.
                            Log.Error("keep-backup",e);
                            try {
                                string failed=c.KeepBackupAs+".failed-"+
                                    DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+
                                    Guid.NewGuid().ToString("N").Substring(0,6);
                                File.Move(c.Backup,failed);
                                continue;
                            } catch(Exception) {}
                        }
                    }
                    TryDelete(c.Backup);
                }
            }
            static void TryDelete(string path) {
                if(path==null)return;
                try { File.Delete(path); } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
            public void Dispose() { foreach(var c in changes) TryDelete(c.Stage); }
        }
        internal void Save(Theme theme,bool desktop=false) {
            theme.Validate();
            CleanupStaging();
            Directory.CreateDirectory(Folder);
            var exe=Path.Combine(Folder,"Mist.exe");
            bool shortcutOwned=OwnsLink(Shortcut,exe,"--launch");
            bool startupOwned=OwnsLink(Startup,exe,"--watch");
            bool desktopOwned=OwnsLink(DesktopLink,exe,"--launch");
            if(File.Exists(Shortcut) && !shortcutOwned)
                throw new IOException("同名开始菜单快捷方式不属于 Mist，未改动。");
            if(theme.Start && File.Exists(Startup) && !startupOwned)
                throw new IOException("同名登录启动项不属于 Mist，未改动。");
            bool replaceBinary=!File.Exists(exe) || !Hash(Binary).SequenceEqual(Hash(exe));
            if(replaceBinary && File.Exists(exe) && (!(shortcutOwned||startupOwned||desktopOwned)||!IsPriorMist(exe)))
                throw new IOException("现有程序副本无法确认属于 Mist，未覆盖。");

            InstallTransaction.StageDir=Path.Combine(Folder,"staging");
            using(var tx=new InstallTransaction()) {
                // Replace only after all staging files have been created and checked.
                if(!shortcutOwned) Link(tx.Stage(Shortcut),exe,"--launch");
                if(desktop && !File.Exists(DesktopLink)) Link(tx.Stage(DesktopLink),exe,"--launch");
                if(theme.Start && !startupOwned) Link(tx.Stage(Startup),exe,"--watch");
                else if(!theme.Start && startupOwned) tx.Delete(Startup);
                theme.Save(tx.Stage(State,State+".bak"));
                if(replaceBinary) {
                    var staged=tx.Stage(exe);
                    File.Copy(Binary,staged);
                    if(!Hash(Binary).SequenceEqual(Hash(staged))) throw new IOException("程序副本校验失败。");
                }
                tx.Commit();
            }
        }
        void CleanupStaging() {
            try {
                var dir=Path.Combine(Folder,"staging");
                if(!Directory.Exists(dir)) return;
                foreach(var file in Directory.GetFiles(dir,".mist-*")) {
                    try {
                        if(File.GetLastWriteTimeUtc(file)<DateTime.UtcNow.AddDays(-1)) File.Delete(file);
                    } catch(IOException) {} catch(UnauthorizedAccessException) {}
                }
            } catch(Exception) {}
        }
        internal void Remove() {
            var copy=Path.Combine(Folder,"Mist.exe");
            InstallTransaction.StageDir=Path.Combine(Folder,"staging");
            using(var tx=new InstallTransaction()) {
                bool hasDesktop=OwnsLink(DesktopLink,copy,"--launch");
                bool hasStartup=OwnsLink(Startup,copy,"--watch");
                bool hasShortcut=OwnsLink(Shortcut,copy,"--launch");
                if(hasDesktop) tx.Delete(DesktopLink);
                if(hasStartup) tx.Delete(Startup);
                if(hasShortcut) tx.Delete(Shortcut);
                tx.Delete(State);
                tx.Delete(State+".bak");
                tx.Delete(State+".bak.failed");
                try { foreach(var f in Directory.GetFiles(Folder,"theme.json.bak.failed-*")) tx.Delete(f); } catch(Exception) {}
                tx.Delete(Path.Combine(Folder,"prefs.json"));
                if(!SamePath(copy,Binary) && File.Exists(copy) &&
                    (Hash(copy).SequenceEqual(Hash(Binary)) || ((hasDesktop||hasStartup||hasShortcut) && IsPriorMist(copy))))
                    tx.Delete(copy);
                tx.Commit();
            }
        }
    }
}
