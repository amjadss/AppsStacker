using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TaskbarStack
{
    // Lets the user tick installed apps (desktop and Store) or browse for a file.
    class AppPicker : Window
    {
        class Row
        {
            public string Name;
            public string Path;
            public Border Box;
            public Image Icon;
            public bool On;
        }

        public readonly List<KeyValuePair<string, string>> PickedApps = new List<KeyValuePair<string, string>>();
        public readonly List<string> PickedFiles = new List<string>();

        readonly List<Row> rows = new List<Row>();
        readonly StackPanel list = new StackPanel();
        readonly TextBox search = Ui.Input("");
        int iconIndex;
        bool closed;

        public AppPicker()
        {
            Title = "إضافة تطبيق";
            Width = 420;
            Height = 580;
            Background = Ui.Card;
            FontFamily = Ui.Font;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.CanResize;

            DockPanel root = new DockPanel();
            root.Margin = new Thickness(12);

            TextBlock hint = Ui.Label("اكتب للبحث، واضغط على التطبيقات اللي تبغى تضيفها", 12, Ui.Dim);
            hint.FlowDirection = FlowDirection.RightToLeft;
            hint.Margin = new Thickness(0, 0, 0, 6);
            DockPanel.SetDock(hint, Dock.Top);
            root.Children.Add(hint);

            DockPanel.SetDock(search, Dock.Top);
            search.Margin = new Thickness(0, 0, 0, 8);
            search.TextChanged += delegate { ApplyFilter(); };
            root.Children.Add(search);

            DockPanel buttons = new DockPanel();
            buttons.Margin = new Thickness(0, 10, 0, 0);
            buttons.LastChildFill = false;
            DockPanel.SetDock(buttons, Dock.Bottom);
            Border browse = Ui.TextButton("تصفح ملف…", false, Browse);
            DockPanel.SetDock(browse, Dock.Left);
            buttons.Children.Add(browse);
            Border ok = Ui.TextButton("إضافة", true, Accept);
            DockPanel.SetDock(ok, Dock.Right);
            buttons.Children.Add(ok);
            Border cancel = Ui.TextButton("إلغاء", false, delegate { DialogResult = false; });
            cancel.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(cancel, Dock.Right);
            buttons.Children.Add(cancel);
            root.Children.Add(buttons);

            ScrollViewer sv = new ScrollViewer();
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            sv.Content = list;
            root.Children.Add(sv);

            Content = root;

            list.Children.Add(Ui.Label("جاري تحميل قائمة التطبيقات…", 13, Ui.Dim));
            Loaded += delegate
            {
                search.Focus();
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(LoadApps));
            };
            Closed += delegate { closed = true; };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) DialogResult = false;
            };
        }

        void LoadApps()
        {
            list.Children.Clear();
            foreach (KeyValuePair<string, string> app in ShellUtil.InstalledApps())
            {
                Row r = new Row();
                r.Name = app.Key;
                r.Path = app.Value;
                r.Icon = new Image();
                r.Icon.Width = 24;
                r.Icon.Height = 24;
                RenderOptions.SetBitmapScalingMode(r.Icon, BitmapScalingMode.HighQuality);
                DockPanel dp = new DockPanel();
                DockPanel.SetDock(r.Icon, Dock.Left);
                dp.Children.Add(r.Icon);
                TextBlock name = Ui.Label(r.Name, 13, Ui.Text);
                name.Margin = new Thickness(12, 0, 0, 0);
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                dp.Children.Add(name);
                r.Box = new Border();
                r.Box.Padding = new Thickness(8, 6, 8, 6);
                r.Box.CornerRadius = new CornerRadius(4);
                r.Box.Background = Ui.Clear;
                r.Box.Cursor = Cursors.Hand;
                r.Box.Child = dp;
                Row captured = r;
                r.Box.MouseEnter += delegate { if (!captured.On) captured.Box.Background = Ui.Hover; };
                r.Box.MouseLeave += delegate { captured.Box.Background = captured.On ? Ui.Selected : Ui.Clear; };
                Ui.Clickable(r.Box, delegate
                {
                    captured.On = !captured.On;
                    captured.Box.Background = captured.On ? Ui.Selected : Ui.Hover;
                });
                rows.Add(r);
                list.Children.Add(r.Box);
            }
            if (rows.Count == 0)
                list.Children.Add(Ui.Label("ما قدرت أقرأ قائمة التطبيقات. استخدم زر تصفح ملف.", 13, Ui.Dim));
            ApplyFilter();
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(LoadNextIcon));
        }

        // One icon per idle moment, so the list stays responsive while icons trickle in.
        void LoadNextIcon()
        {
            if (closed || iconIndex >= rows.Count) return;
            Row r = rows[iconIndex++];
            r.Icon.Source = ShellUtil.GetIcon("shell:AppsFolder\\" + r.Path, 48);
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(LoadNextIcon));
        }

        void ApplyFilter()
        {
            string q = search.Text.Trim();
            foreach (Row r in rows)
            {
                bool show = q.Length == 0 || r.On ||
                    r.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
                r.Box.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        void Accept()
        {
            foreach (Row r in rows)
                if (r.On) PickedApps.Add(new KeyValuePair<string, string>(r.Name, r.Path));
            DialogResult = true;
        }

        void Browse()
        {
            Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog();
            d.Multiselect = true;
            d.Filter = "Programs and shortcuts|*.exe;*.lnk;*.url;*.bat;*.cmd|All files|*.*";
            if (d.ShowDialog(this) == true)
            {
                PickedFiles.AddRange(d.FileNames);
                Accept();
            }
        }
    }

    class InputBox : Window
    {
        readonly TextBox box;

        public string Value { get { return box.Text.Trim(); } }

        public InputBox(string title, string prompt, string initial)
        {
            Title = title;
            Width = 360;
            SizeToContent = SizeToContent.Height;
            Background = Ui.Card;
            FontFamily = Ui.Font;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            StackPanel sp = new StackPanel();
            sp.Margin = new Thickness(16);
            TextBlock p = Ui.Label(prompt, 13, Ui.Text);
            p.TextWrapping = TextWrapping.Wrap;
            p.FlowDirection = FlowDirection.RightToLeft;
            p.Margin = new Thickness(0, 0, 0, 8);
            sp.Children.Add(p);
            box = Ui.Input(initial);
            sp.Children.Add(box);

            DockPanel buttons = new DockPanel();
            buttons.LastChildFill = false;
            buttons.Margin = new Thickness(0, 14, 0, 0);
            Border ok = Ui.TextButton("موافق", true, delegate { DialogResult = true; });
            DockPanel.SetDock(ok, Dock.Right);
            buttons.Children.Add(ok);
            Border cancel = Ui.TextButton("إلغاء", false, delegate { DialogResult = false; });
            cancel.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(cancel, Dock.Right);
            buttons.Children.Add(cancel);
            sp.Children.Add(buttons);
            Content = sp;

            Loaded += delegate { box.Focus(); box.SelectAll(); };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) DialogResult = true;
                else if (e.Key == Key.Escape) DialogResult = false;
            };
        }
    }
}
