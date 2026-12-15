using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace TaskbarStack
{
    // Shown when the downloaded program is run: installs it into Program Files,
    // adds it to the Start menu and opens the installed copy.
    class InstallWindow : Window
    {
        readonly string selfExe;
        readonly StackPanel root = new StackPanel();
        TextBlock status;
        bool working;

        public InstallWindow(string exe)
        {
            selfExe = exe;
            Title = AppInfo.Name;
            Width = 460;
            SizeToContent = SizeToContent.Height;
            Background = Ui.Card;
            FontFamily = Ui.Font;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            root.Margin = new Thickness(24);
            Content = root;
            Render();
        }

        void Render()
        {
            bool update = File.Exists(Installer.MainExe);
            root.Children.Clear();
            root.FlowDirection = L.Flow;

            FrameworkElement logo = Brand.Logo(56);
            logo.HorizontalAlignment = HorizontalAlignment.Left;
            root.Children.Add(logo);

            TextBlock h = Ui.Label(L.T("install_title"), 20, Ui.Text);
            h.FontWeight = FontWeights.SemiBold;
            h.Margin = new Thickness(0, 16, 0, 6);
            root.Children.Add(h);

            TextBlock p = Ui.Label(L.T(update ? "install_update_text" : "install_text"), 13, Ui.Dim);
            p.TextWrapping = TextWrapping.Wrap;
            p.LineHeight = 21;
            root.Children.Add(p);

            status = Ui.Label("", 12, Ui.Dim);
            status.TextWrapping = TextWrapping.Wrap;
            status.Margin = new Thickness(0, 12, 0, 0);
            status.MinHeight = 18;
            root.Children.Add(status);

            Border go = Ui.TextButton(L.T(update ? "update" : "install"), true, Install);
            go.Height = 36;
            go.Margin = new Thickness(0, 8, 0, 0);
            root.Children.Add(go);

            Border line = Ui.Separator();
            line.Margin = new Thickness(0, 20, 0, 12);
            root.Children.Add(line);
            DockPanel foot = new DockPanel();
            foot.LastChildFill = false;
            FrameworkElement dev = Brand.DeveloperLine();
            DockPanel.SetDock(dev, Dock.Left);
            foot.Children.Add(dev);
            TextBlock other = Brand.Action(L.IsArabic ? "English" : "العربية", delegate
            {
                if (working) return;
                L.Set(L.IsArabic ? "en" : "ar");
                Render();
            });
            DockPanel.SetDock(other, Dock.Right);
            foot.Children.Add(other);
            root.Children.Add(foot);
        }

        void Install()
        {
            if (working) return;
            working = true;
            status.Text = L.T("installing");
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                if (!Installer.RunElevated(selfExe, "--install-files", true) || !File.Exists(Installer.MainExe))
                {
                    working = false;
                    status.Text = L.T("install_failed");
                    return;
                }
                Installer.RegisterInstall();
                try { Process.Start(Installer.MainExe); } catch { }
                Close();
            }));
        }
    }

    // The installed program's own window: the groups, with a way to open, create and delete them.
    class ManagerWindow : Window
    {
        readonly string selfExe;
        readonly StackPanel root = new StackPanel();

        public ManagerWindow(string exe)
        {
            selfExe = exe;
            Title = AppInfo.Name;
            Width = 520;
            SizeToContent = SizeToContent.Height;
            Background = Ui.Card;
            FontFamily = Ui.Font;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            root.Margin = new Thickness(24);
            Content = root;

            Installer.RefreshGroups();
            Render();

            // Groups can be created or deleted from their own menus while this window is open.
            Activated += delegate { Render(); };
            Loaded += delegate
            {
                // Straight after installing there is nothing to show yet: start the first group.
                if (Installer.GroupNames().Count == 0)
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(NewGroup));
            };
        }

        void Render()
        {
            root.Children.Clear();
            root.FlowDirection = L.Flow;

            DockPanel head = new DockPanel();
            Border add = Ui.TextButton(L.T("new_group"), true, NewGroup);
            add.Height = 36;
            add.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(add, Dock.Right);
            head.Children.Add(add);
            FrameworkElement logo = Brand.Logo(44);
            DockPanel.SetDock(logo, Dock.Left);
            head.Children.Add(logo);
            StackPanel titles = new StackPanel();
            titles.Margin = new Thickness(12, 0, 12, 0);
            titles.VerticalAlignment = VerticalAlignment.Center;
            TextBlock name = Ui.Label(AppInfo.Name, 18, Ui.Text);
            name.FontWeight = FontWeights.SemiBold;
            titles.Children.Add(name);
            titles.Children.Add(Ui.Label(L.T("groups_title"), 12, Ui.Dim));
            head.Children.Add(titles);
            root.Children.Add(head);

            StackPanel list = new StackPanel();
            List<string> groups = Installer.GroupNames();
            foreach (string group in groups) list.Children.Add(GroupRow(group));
            if (groups.Count == 0)
            {
                TextBlock empty = Ui.Label(L.T("no_groups"), 13, Ui.Dim);
                empty.Margin = new Thickness(0, 12, 0, 12);
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                list.Children.Add(empty);
            }
            ScrollViewer sv = new ScrollViewer();
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            sv.MaxHeight = 380;
            sv.Margin = new Thickness(0, 20, 0, 0);
            sv.Content = list;
            root.Children.Add(sv);

            Border line = Ui.Separator();
            line.Margin = new Thickness(0, 20, 0, 12);
            root.Children.Add(line);

            DockPanel foot = new DockPanel();
            foot.LastChildFill = false;
            FrameworkElement dev = Brand.DeveloperLine();
            DockPanel.SetDock(dev, Dock.Left);
            foot.Children.Add(dev);
            root.Children.Add(foot);

            StackPanel links = new StackPanel();
            links.Orientation = Orientation.Horizontal;
            links.Margin = new Thickness(0, 10, 0, 0);
            links.Children.Add(Brand.Action(L.T("language") + L.PrefName, delegate
            {
                L.Set(L.Pref == "auto" ? "ar" : (L.Pref == "ar" ? "en" : "auto"));
                Render();
            }));
            links.Children.Add(Gap());
            links.Children.Add(Brand.Action(L.T("menu_about"), delegate
            {
                AboutWindow about = new AboutWindow();
                about.Owner = this;
                about.ShowDialog();
            }));
            links.Children.Add(Gap());
            links.Children.Add(Brand.Action(L.T("uninstall"), delegate
            {
                try { Process.Start(selfExe, "--uninstall"); } catch { }
                Close();
            }));
            root.Children.Add(links);
        }

        static FrameworkElement Gap()
        {
            Border b = new Border();
            b.Width = 20;
            return b;
        }

        FrameworkElement GroupRow(string group)
        {
            Config cfg = Config.Load(group);
            DockPanel dp = new DockPanel();

            Border del = Ui.TextButton(L.T("delete"), false, delegate { DeleteGroup(group, cfg.Name); });
            del.Margin = new Thickness(8, 0, 0, 0);
            del.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(del, Dock.Right);
            dp.Children.Add(del);

            Border open = Ui.TextButton(L.T("open"), false, delegate
            {
                try { Process.Start(Installer.ExeFor(group)); } catch { }
            });
            open.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(open, Dock.Right);
            dp.Children.Add(open);

            FrameworkElement logo = Brand.Logo(32);
            DockPanel.SetDock(logo, Dock.Left);
            dp.Children.Add(logo);

            StackPanel texts = new StackPanel();
            texts.Margin = new Thickness(12, 0, 12, 0);
            texts.VerticalAlignment = VerticalAlignment.Center;
            TextBlock name = Ui.Label(cfg.Name, 14, Ui.Text);
            name.FontWeight = FontWeights.SemiBold;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            texts.Children.Add(name);
            texts.Children.Add(Ui.Label(string.Format(L.T("apps_count"), cfg.Items.Count), 12, Ui.Dim));
            dp.Children.Add(texts);

            Border row = new Border();
            row.Background = Ui.Field;
            row.CornerRadius = new CornerRadius(6);
            row.Padding = new Thickness(12);
            row.Margin = new Thickness(0, 0, 0, 8);
            row.Child = dp;
            return row;
        }

        void NewGroup()
        {
            SetupWindow setup = new SetupWindow(selfExe);
            setup.Owner = this;
            setup.ShowDialog();
            Render();
        }

        void DeleteGroup(string group, string shownName)
        {
            MessageBoxResult r = MessageBox.Show(this, string.Format(L.T("delete_group_confirm"), shownName),
                AppInfo.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) return;
            if (Installer.DeleteGroup(group, Installer.ExeFor(group), false))
                MessageBox.Show(this, L.T("unpin_hint"), AppInfo.Name);
            Render();
        }
    }
}
