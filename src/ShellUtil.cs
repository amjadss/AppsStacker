using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace TaskbarStack
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int cx; public int cy; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT p);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromPoint(POINT pt, int flags);

        [DllImport("user32.dll")]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr h);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern int SHCreateItemFromParsingName(
            string path, IntPtr pbc, ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

        public static void GetMonitorRects(int x, int y, out RECT work, out RECT monitor)
        {
            POINT p; p.X = x; p.Y = y;
            IntPtr h = MonitorFromPoint(p, 2);
            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            GetMonitorInfo(h, ref mi);
            work = mi.rcWork;
            monitor = mi.rcMonitor;
        }
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(Native.SIZE size, int flags, out IntPtr phbm);
    }

    static class ShellUtil
    {
        public const string AppsPrefix = "apps:";

        // The name Windows itself understands for a target (used to fetch its icon).
        public static string ParsingPath(string target)
        {
            if (target.StartsWith(AppsPrefix)) return "shell:AppsFolder\\" + target.Substring(AppsPrefix.Length);
            return target;
        }

        public static BitmapSource GetIcon(string parsingPath, int px)
        {
            IntPtr hbm = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                IShellItemImageFactory factory;
                int hr = Native.SHCreateItemFromParsingName(parsingPath, IntPtr.Zero, ref iid, out factory);
                if (hr != 0 || factory == null) return null;
                Native.SIZE size; size.cx = px; size.cy = px;
                hr = factory.GetImage(size, 4 /* icon only */, out hbm);
                Marshal.ReleaseComObject(factory);
                if (hr != 0 || hbm == IntPtr.Zero) return null;
                BitmapSource bs = Imaging.CreateBitmapSourceFromHBitmap(
                    hbm, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bs.Freeze();
                return bs;
            }
            catch { return null; }
            finally { if (hbm != IntPtr.Zero) Native.DeleteObject(hbm); }
        }

        public static void SavePng(BitmapSource bmp, string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                PngBitmapEncoder enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (FileStream fs = File.Create(path)) enc.Save(fs);
            }
            catch { }
        }

        public static BitmapSource LoadPng(string path)
        {
            try
            {
                BitmapImage bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(path);
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        // Everything listed in Windows' "Applications" folder: desktop programs and Store apps alike.
        public static List<KeyValuePair<string, string>> InstalledApps()
        {
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                dynamic folder = shell.NameSpace("shell:AppsFolder");
                foreach (dynamic it in folder.Items())
                {
                    string name = it.Name;
                    string path = it.Path;
                    if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(path))
                        list.Add(new KeyValuePair<string, string>(name, path));
                }
            }
            catch { }
            list.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b)
            {
                return string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase);
            });
            return list;
        }

        public static string ResolveShortcut(string lnkPath)
        {
            try
            {
                dynamic wsh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic sc = wsh.CreateShortcut(lnkPath);
                string t = sc.TargetPath;
                return t;
            }
            catch { return null; }
        }

        public static string FriendlyName(string path)
        {
            try
            {
                if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    string d = FileVersionInfo.GetVersionInfo(path).FileDescription;
                    if (!string.IsNullOrEmpty(d) && d.Trim().Length > 0) return d.Trim();
                }
            }
            catch { }
            return Path.GetFileNameWithoutExtension(path);
        }

        public static void Launch(string target)
        {
            if (target.StartsWith(AppsPrefix))
            {
                Process.Start("explorer.exe", "\"shell:AppsFolder\\" + target.Substring(AppsPrefix.Length) + "\"");
                return;
            }
            ProcessStartInfo psi = new ProcessStartInfo(target);
            psi.UseShellExecute = true;
            try { psi.WorkingDirectory = Path.GetDirectoryName(target); } catch { }
            Process.Start(psi);
        }

        // Changes the icon of the taskbar pin that points at this exe. Returns false when no pin was found.
        public static bool SetPinnedIcon(string exePath, string iconFile)
        {
            bool found = false;
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Microsoft\\Internet Explorer\\Quick Launch\\User Pinned\\TaskBar");
                if (!Directory.Exists(dir)) return false;
                dynamic wsh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                foreach (string lnk in Directory.GetFiles(dir, "*.lnk"))
                {
                    dynamic sc = wsh.CreateShortcut(lnk);
                    string t = sc.TargetPath;
                    if (string.Equals(t, exePath, StringComparison.OrdinalIgnoreCase))
                    {
                        sc.IconLocation = iconFile + ",0";
                        sc.Save();
                        found = true;
                    }
                }
            }
            catch { }
            return found;
        }

        public static void RestartExplorer()
        {
            foreach (Process p in Process.GetProcessesByName("explorer"))
            {
                try { p.Kill(); } catch { }
            }
            Thread.Sleep(2000);
            if (Process.GetProcessesByName("explorer").Length == 0)
            {
                try { Process.Start("explorer.exe"); } catch { }
            }
        }
    }
}
