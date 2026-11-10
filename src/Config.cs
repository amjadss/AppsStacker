using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TaskbarStack
{
    class AppItem
    {
        public string Id;
        public string Name;
        // Either a file path (exe / lnk / anything Windows can open),
        // or "apps:<id>" for an entry of the Windows "Applications" folder (covers Store apps).
        public string Target;
    }

    class Config
    {
        public string Group;
        public string Name;
        public string View = "grid";
        public int IconSize = 44;
        public List<AppItem> Items = new List<AppItem>();

        public string Dir
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(Path.Combine(root, "TaskbarStack"), Group);
            }
        }

        public string ConfigPath { get { return Path.Combine(Dir, "config.txt"); } }
        public string IconDir { get { return Path.Combine(Dir, "icons"); } }
        public string LastClosePath { get { return Path.Combine(Dir, "lastclose.txt"); } }

        public string IconPath(string id)
        {
            return Path.Combine(IconDir, id + ".png");
        }

        public static Config Load(string group)
        {
            Config c = new Config();
            c.Group = group;
            c.Name = group;
            try
            {
                if (!File.Exists(c.ConfigPath)) return c;
                foreach (string raw in File.ReadAllLines(c.ConfigPath, Encoding.UTF8))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq);
                    string val = raw.Substring(eq + 1);
                    if (key == "name") c.Name = val;
                    else if (key == "view") c.View = val == "list" ? "list" : "grid";
                    else if (key == "iconsize")
                    {
                        int n;
                        if (int.TryParse(val, out n) && n >= 24 && n <= 96) c.IconSize = n;
                    }
                    else if (key == "item")
                    {
                        string[] parts = val.Split('\t');
                        if (parts.Length < 3) continue;
                        AppItem it = new AppItem();
                        it.Id = parts[0];
                        it.Name = parts[1];
                        it.Target = parts[2];
                        c.Items.Add(it);
                    }
                }
            }
            catch { }
            return c;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                List<string> lines = new List<string>();
                lines.Add("name=" + Clean(Name));
                lines.Add("view=" + View);
                lines.Add("iconsize=" + IconSize);
                foreach (AppItem it in Items)
                    lines.Add("item=" + it.Id + "\t" + Clean(it.Name) + "\t" + it.Target);
                File.WriteAllLines(ConfigPath, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        static string Clean(string s)
        {
            if (s == null) return "";
            return s.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
        }
    }
}
