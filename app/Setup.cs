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
        internal Setup(string sandbox=null) {
            Folder=sandbox??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MistWallpaper");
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
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try {
                dynamic link=shell.CreateShortcut(path);
                try { return SamePath((string)link.TargetPath,exe) && link.Arguments==args; }
                finally { Marshal.FinalReleaseComObject(link); }
            } finally { Marshal.FinalReleaseComObject(shell); }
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
                internal string Path,Stage,Backup;
                internal bool Installed,HadOriginal;
            }
            readonly System.Collections.Generic.List<Change> changes=new System.Collections.Generic.List<Change>();
            static string Temp(string path,string extension) {
                return Path.Combine(Path.GetDirectoryName(path),".mist-"+Guid.NewGuid().ToString("N")+extension);
            }
            internal string Stage(string path) {
                var change=new Change {Path=path,Stage=Temp(path,Path.GetExtension(path)),Backup=Temp(path,".bak")};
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
                    if(rollback!=null) throw new IOException("保存失败，部分原文件不能自动恢复；已保留同目录的 .mist-*.bak。",new AggregateException(original,rollback));
                    throw;
                }
                foreach(var c in changes) TryDelete(c.Backup);
            }
            static void TryDelete(string path) {
                if(path==null)return;
                try { File.Delete(path); } catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
            public void Dispose() { foreach(var c in changes) TryDelete(c.Stage); }
        }
        internal void Save(Theme theme,bool desktop=false) {
            theme.Validate();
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

            using(var tx=new InstallTransaction()) {
                // Replace only after all staging files have been created and checked.
                if(!shortcutOwned) Link(tx.Stage(Shortcut),exe,"--launch");
                if(desktop && !File.Exists(DesktopLink)) Link(tx.Stage(DesktopLink),exe,"--launch");
                if(theme.Start && !startupOwned) Link(tx.Stage(Startup),exe,"--watch");
                else if(!theme.Start && startupOwned) tx.Delete(Startup);
                theme.Save(tx.Stage(State));
                if(replaceBinary) {
                    var staged=tx.Stage(exe);
                    File.Copy(Binary,staged);
                    if(!Hash(Binary).SequenceEqual(Hash(staged))) throw new IOException("程序副本校验失败。");
                }
                tx.Commit();
            }
        }
        internal void Remove() {
            var copy=Path.Combine(Folder,"Mist.exe");
            using(var tx=new InstallTransaction()) {
                bool hasDesktop=OwnsLink(DesktopLink,copy,"--launch");
                bool hasStartup=OwnsLink(Startup,copy,"--watch");
                bool hasShortcut=OwnsLink(Shortcut,copy,"--launch");
                if(hasDesktop) tx.Delete(DesktopLink);
                if(hasStartup) tx.Delete(Startup);
                if(hasShortcut) tx.Delete(Shortcut);
                tx.Delete(State);
                if(!SamePath(copy,Binary) && File.Exists(copy) &&
                    (Hash(copy).SequenceEqual(Hash(Binary)) || ((hasDesktop||hasStartup||hasShortcut) && IsPriorMist(copy))))
                    tx.Delete(copy);
                tx.Commit();
            }
        }
    }
}
