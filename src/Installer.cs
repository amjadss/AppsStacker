using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace TaskbarStack
{
    static class AppInfo
    {
        public const string Name = "Taskbar Stack";
        public const string Developer = "Amjad";
        public const string DeveloperUrl = "https://github.com/amjadss";
        public const string ProjectUrl = "https://github.com/amjadss/TaskbarStack";

        public static string VersionText
        {
            get
            {
                System.Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }
    }

    // Undocumented shell interface behind "Pin to taskbar". Only Modify is used;
    // the other entries exist to keep it at the right position.
    [ComImport]
    [Guid("0DD79AE2-D156-45D4-9EEB-3B549769E940")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPinnedList3
    {
        void EnumObjects();
        void GetPinnableInfo();
        void IsPinnable();
        void Resolve();
        void LegacyModify();
        void GetChangeCount();
        void IsPinned();
        void GetPinnedItem();
        void GetAppIDForPinnedItem();
        void ItemChangeNotify();
        void UpdateForRemovedItemsAsNecessary();
        void PinShellLink();
        void GetPinnedItemForAppID();
        [PreserveSig]
        int Modify(IntPtr unpin, IntPtr pin, int caller);
    }

    [ComImport]
    [Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        [PreserveSig]
        int BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);
        void GetParent();
        void GetDisplayName();
        void GetAttributes();
        void Compare();
    }

    static class Installer
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHCreateItemFromParsingName")]
        static extern int CreateShellItem(string path, IntPtr pbc, ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        [DllImport("shell32.dll")]
        static extern int SHDoDragDrop(IntPtr hwnd, [MarshalAs(UnmanagedType.Interface)] object data,
            IntPtr dropSource, int effects, out int effect);

        [DllImport("user32.dll")]
        static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        static extern void mouse_event(int flags, int dx, int dy, int data, IntPtr extra);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindow(string cls, string title);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd, out Native.RECT rect);

        const int MouseMove = 1, MouseLeftDown = 2, MouseLeftUp = 4;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr ILCreateFromPathW(string path);

        [DllImport("shell32.dll")]
        static extern void ILFree(IntPtr pidl);

        [DllImport("kernel32.dll")]
        static extern int SetErrorMode(int mode);

        public static string InstallDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskbarStack");
            }
        }

        public static string PinnedDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Microsoft\\Internet Explorer\\Quick Launch\\User Pinned\\TaskBar");
            }
        }

        public static string ExeFor(string name)
        {
            return Path.Combine(InstallDir, name + ".exe");
        }

        public static string StartMenuLink(string name)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), name + ".lnk");
        }

        public static string CleanName(string raw)
        {
            string name = raw == null ? "" : raw;
            foreach (char ch in Path.GetInvalidFileNameChars()) name = name.Replace(ch.ToString(), "");
            return name.Trim().TrimEnd('.');
        }

        public static bool IsInstalledCopy(string exe)
        {
            try
            {
                string a = Path.GetFullPath(Path.GetDirectoryName(exe)).TrimEnd('\\');
                string b = Path.GetFullPath(InstallDir).TrimEnd('\\');
                return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        // Copies this program under the group's name and gives it a Start menu shortcut.
        public static void Install(string name, string sourceExe)
        {
            Directory.CreateDirectory(InstallDir);
            string dest = ExeFor(name);
            if (!string.Equals(Path.GetFullPath(sourceExe), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                File.Copy(sourceExe, dest, true);

            dynamic wsh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic sc = wsh.CreateShortcut(StartMenuLink(name));
            sc.TargetPath = dest;
            sc.WorkingDirectory = InstallDir;
            sc.Description = AppInfo.Name;
            sc.IconLocation = dest + ",0";
            sc.Save();
        }

        // Windows gives programs no supported way to pin themselves, so this is a best effort:
        // the attempt runs in a separate process (a failure there cannot take the setup down),
        // and the result is judged only by whether the pin really appeared.
        public static bool TryPin(string selfExe, string lnk, string targetExe)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(selfExe, "--pin \"" + lnk + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(10000))
                    {
                        try { p.Kill(); } catch { }
                    }
                }
            }
            catch { }

            for (int i = 0; i < 12; i++)
            {
                if (IsPinned(targetExe)) return true;
                Thread.Sleep(250);
            }
            return false;
        }

        public static bool IsPinned(string exe)
        {
            try
            {
                if (!Directory.Exists(PinnedDir)) return false;
                dynamic wsh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                foreach (string lnk in Directory.GetFiles(PinnedDir, "*.lnk"))
                {
                    dynamic sc = wsh.CreateShortcut(lnk);
                    string target = sc.TargetPath;
                    if (string.Equals(target, exe, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch { }
            return false;
        }

        // Starts a real shell drag of a file, exactly as if it were dragged out of Explorer.
        // Returns when the drag ends (dropped or cancelled).
        public static void DragFile(IntPtr ownerWindow, string path)
        {
            try
            {
                Guid shellItem = typeof(IShellItem).GUID;
                IShellItem item;
                if (CreateShellItem(path, IntPtr.Zero, ref shellItem, out item) != 0 || item == null) return;
                Guid dataObjectHandler = new Guid("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4");
                Guid dataObject = new Guid("0000010e-0000-0000-C000-000000000046");
                object data;
                if (item.BindToHandler(IntPtr.Zero, ref dataObjectHandler, ref dataObject, out data) != 0 || data == null) return;
                int effect;
                SHDoDragDrop(ownerWindow, data, IntPtr.Zero, 1 | 4, out effect);
            }
            catch { }
        }

        // A point on the taskbar that is normally free of icons, in screen pixels.
        public static bool TaskbarDropPoint(out int x, out int y)
        {
            x = 0; y = 0;
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            Native.RECT r;
            if (tray == IntPtr.Zero || !GetWindowRect(tray, out r)) return false;
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (w <= 0 || h <= 0) return false;

            if (h > w)
            {
                // Vertical taskbar (Windows 10 only).
                x = r.Left + w / 2;
                y = r.Top + (int)(h * 0.7);
                return true;
            }

            y = r.Top + h / 2;
            if (WindowsBuild() >= 22000)
            {
                // Windows 11: icons are centred unless the user chose left alignment.
                object al = Microsoft.Win32.Registry.GetValue(
                    "HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced", "TaskbarAl", 1);
                bool left = al is int && (int)al == 0;
                x = r.Left + (int)(w * (left ? 0.70 : 0.22));
                return true;
            }

            // Windows 10: the far end of the running-apps strip.
            IntPtr rebar = FindWindowEx(tray, IntPtr.Zero, "ReBarWindow32", null);
            IntPtr sw = rebar == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(rebar, IntPtr.Zero, "MSTaskSwWClass", null);
            IntPtr list = sw == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(sw, IntPtr.Zero, "MSTaskListWClass", null);
            Native.RECT lr;
            if (list != IntPtr.Zero && GetWindowRect(list, out lr) && lr.Right - lr.Left > 80) x = lr.Right - 40;
            else x = r.Left + (int)(w * 0.6);
            return true;
        }

        static int WindowsBuild()
        {
            try
            {
                object v = Microsoft.Win32.Registry.GetValue(
                    "HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", "CurrentBuildNumber", "0");
                return int.Parse(v.ToString());
            }
            catch { return 0; }
        }

        // Moves the real mouse: press at (fromX, fromY), carry to the taskbar, release.
        // Call from a background thread; the window under the start point must begin a drag
        // when the pressed mouse moves. The cursor is put back where it was.
        public static void SimulateDragToTaskbar(int fromX, int fromY)
        {
            int toX, toY;
            if (!TaskbarDropPoint(out toX, out toY)) return;
            Native.POINT original;
            Native.GetCursorPos(out original);
            bool down = false;
            try
            {
                Glide(fromX, fromY);
                Thread.Sleep(200);
                mouse_event(MouseLeftDown, 0, 0, 0, IntPtr.Zero);
                down = true;
                Thread.Sleep(200);
                for (int i = 1; i <= 8; i++)
                {
                    Glide(fromX + i * 4, fromY + i * 3);
                    Thread.Sleep(30);
                }
                Thread.Sleep(300);

                const int steps = 30;
                int sx = fromX + 32, sy = fromY + 24;
                for (int i = 1; i <= steps; i++)
                {
                    Glide(sx + (toX - sx) * i / steps, sy + (toY - sy) * i / steps);
                    Thread.Sleep(20);
                }

                // An auto-hidden taskbar slides in once the pointer reaches it: aim again.
                Thread.Sleep(400);
                TaskbarDropPoint(out toX, out toY);
                for (int i = 0; i < 8; i++)
                {
                    Glide(toX + (i % 2 == 0 ? 3 : -3), toY);
                    Thread.Sleep(110);
                }
            }
            finally
            {
                if (down) mouse_event(MouseLeftUp, 0, 0, 0, IntPtr.Zero);
                Thread.Sleep(250);
                SetCursorPos(original.X, original.Y);
            }
        }

        static void Glide(int x, int y)
        {
            SetCursorPos(x, y);
            mouse_event(MouseMove, 0, 0, 0, IntPtr.Zero);
        }

        // Runs in the helper process started by TryPin.
        public static void PinFromHelper(string lnk)
        {
            SetErrorMode(1 | 2);   // fail quietly: no crash dialog
            IntPtr pidl = IntPtr.Zero;
            try
            {
                Type t = Type.GetTypeFromCLSID(new Guid("90AA3A4E-1CBA-4233-B8BB-535773D48449"));
                IPinnedList3 list = (IPinnedList3)Activator.CreateInstance(t);
                pidl = ILCreateFromPathW(lnk);
                if (pidl != IntPtr.Zero) list.Modify(IntPtr.Zero, pidl, 4);
            }
            catch { }
            finally
            {
                if (pidl != IntPtr.Zero) ILFree(pidl);
            }
        }
    }
}
