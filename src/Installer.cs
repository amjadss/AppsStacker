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

    static class Installer
    {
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
