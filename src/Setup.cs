using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TaskbarStack
{
    static class Brand
    {
        // The four-square mark used as the app icon.
        public static FrameworkElement Logo(double size)
        {
            Grid g = new Grid();
            g.Width = size;
            g.Height = size;
            g.FlowDirection = FlowDirection.LeftToRight;
            Border plate = new Border();
            plate.CornerRadius = new CornerRadius(size * 0.22);
            plate.Background = Ui.Hover;
            g.Children.Add(plate);

            string[] colors = { "#19B88C", "#E8855C", "#5B93FF", "#B98CF5" };
            double cell = size * 0.26, gap = size * 0.07, start = (size - 2 * cell - gap) / 2;
            Canvas c = new Canvas();
            for (int i = 0; i < 4; i++)
            {
                Border sq = new Border();
                sq.Width = cell;
                sq.Height = cell;
                sq.CornerRadius = new CornerRadius(cell * 0.25);
                sq.Background = Ui.B(colors[i]);
                Canvas.SetLeft(sq, start + (i % 2) * (cell + gap));
                Canvas.SetTop(sq, start + (i / 2) * (cell + gap));
                c.Children.Add(sq);
            }
            g.Children.Add(c);
            return g;
        }

        public static TextBlock Link(string text, string url)
        {
            TextBlock t = Ui.Label(text, 12, Ui.Accent);
            t.TextDecorations = TextDecorations.Underline;
            t.Cursor = Cursors.Hand;
            t.FlowDirection = FlowDirection.LeftToRight;
            Ui.Clickable(t, delegate
            {
                try { Process.Start(url); } catch { }
            });
            return t;
        }

        // A text link that runs an action.
        public static TextBlock Action(string text, Action action)
        {
            TextBlock t = Ui.Label(text, 12, Ui.Accent);
            t.TextDecorations = TextDecorations.Underline;
            t.Cursor = Cursors.Hand;
            Ui.Clickable(t, action);
            return t;
        }

        public static FrameworkElement DeveloperLine()
        {
            StackPanel sp = new StackPanel();
            sp.Orientation = Orientation.Horizontal;
            sp.Children.Add(Ui.Label(L.T("developed_by") + AppInfo.Developer + "  ·  ", 12, Ui.Dim));
            sp.Children.Add(Link("github.com/amjadss/TaskbarStack", AppInfo.ProjectUrl));
            return sp;
        }
    }

    // First run: asks for the shortcut's name, creates it, puts it on the taskbar,
    // then hands over to the new shortcut so the user can pick its apps.
    class SetupWindow : Window
    {
        readonly string selfExe;
        readonly StackPanel root = new StackPanel();
        TextBox nameBox;
        TextBlock status;
        bool working;

        public SetupWindow(string exe)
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
            ShowNameStep("AI Apps");

            Loaded += delegate
            {
                if (nameBox != null) { nameBox.Focus(); nameBox.SelectAll(); }
            };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && nameBox != null) Create();
            };
        }

        void Header(string title, string text)
        {
            root.Children.Clear();
            root.FlowDirection = L.Flow;
            FrameworkElement logo = Brand.Logo(56);
            logo.HorizontalAlignment = HorizontalAlignment.Left;
            root.Children.Add(logo);

            TextBlock h = Ui.Label(title, 20, Ui.Text);
            h.FontWeight = FontWeights.SemiBold;
            h.Margin = new Thickness(0, 16, 0, 6);
            root.Children.Add(h);

            TextBlock p = Ui.Label(text, 13, Ui.Dim);
            p.TextWrapping = TextWrapping.Wrap;
            p.LineHeight = 21;
            root.Children.Add(p);
        }

        void Footer(bool languageSwitch)
        {
            Border line = Ui.Separator();
            line.Margin = new Thickness(0, 20, 0, 12);
            root.Children.Add(line);

            DockPanel dp = new DockPanel();
            dp.LastChildFill = false;
            FrameworkElement dev = Brand.DeveloperLine();
            DockPanel.SetDock(dev, Dock.Left);
            dp.Children.Add(dev);
            if (languageSwitch)
            {
                // Offers the other language; the choice is remembered for every shortcut.
                TextBlock other = Ui.Label(L.IsArabic ? "English" : "العربية", 12, Ui.Accent);
                other.TextDecorations = TextDecorations.Underline;
                other.Cursor = Cursors.Hand;
                Ui.Clickable(other, delegate
                {
                    string typed = nameBox == null ? "AI Apps" : nameBox.Text;
                    L.Set(L.IsArabic ? "en" : "ar");
                    ShowNameStep(typed);
                    nameBox.Focus();
                });
                DockPanel.SetDock(other, Dock.Right);
                dp.Children.Add(other);
            }
            root.Children.Add(dp);
        }

        void ShowNameStep(string initialName)
        {
            Header(L.T("welcome_title"), L.T("welcome_text"));

            TextBlock label = Ui.Label(L.T("shortcut_name"), 13, Ui.Text);
            label.Margin = new Thickness(0, 20, 0, 6);
            root.Children.Add(label);

            nameBox = Ui.Input(initialName);
            nameBox.Height = 36;
            nameBox.MaxLength = 40;
            root.Children.Add(nameBox);

            status = Ui.Label("", 12, Ui.Dim);
            status.TextWrapping = TextWrapping.Wrap;
            status.Margin = new Thickness(0, 8, 0, 0);
            status.MinHeight = 18;
            root.Children.Add(status);

            Border go = Ui.TextButton(L.T("create_pin"), true, Create);
            go.Height = 36;
            go.Margin = new Thickness(0, 12, 0, 0);
            root.Children.Add(go);
            Footer(true);
        }

        void Create()
        {
            if (working || nameBox == null) return;
            string name = Installer.CleanName(nameBox.Text);
            if (name.Length == 0)
            {
                status.Text = L.T("need_name");
                return;
            }
            string dest = Installer.ExeFor(name);
            if (File.Exists(dest))
            {
                status.Text = L.T("name_exists");
                return;
            }

            working = true;
            nameBox.IsEnabled = false;
            status.Text = L.T("creating");
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                try
                {
                    Installer.Install(name, selfExe);
                }
                catch (Exception ex)
                {
                    working = false;
                    nameBox.IsEnabled = true;
                    status.Text = L.T("create_failed") + ex.Message;
                    return;
                }

                if (Installer.TryPin(selfExe, Installer.StartMenuLink(name), dest))
                {
                    OpenGroup(dest);
                    Close();
                }
                else
                {
                    ShowDragStep(name, dest);
                }
            }));
        }

        // The direct pin was refused. Dragging a file onto the taskbar still pins it, so show an
        // icon that can be dragged there: first the program drags it by moving the mouse itself,
        // and if that does not pin it, the user drags it. Either way the pin is detected and
        // setup carries on by itself.
        void ShowDragStep(string name, string dest)
        {
            nameBox = null;
            Header(L.T("drag_title"), string.Format(L.T("drag_text"), name));

            StackPanel tileBody = new StackPanel();
            FrameworkElement logo = Brand.Logo(56);
            logo.HorizontalAlignment = HorizontalAlignment.Center;
            tileBody.Children.Add(logo);
            TextBlock caption = Ui.Label(name, 13, Ui.Text);
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            caption.Margin = new Thickness(0, 8, 0, 0);
            tileBody.Children.Add(caption);

            Border tile = new Border();
            tile.Width = 150;
            tile.Padding = new Thickness(12, 16, 12, 14);
            tile.Margin = new Thickness(0, 20, 0, 0);
            tile.CornerRadius = new CornerRadius(8);
            tile.Background = Ui.Field;
            tile.BorderBrush = Ui.FieldLine;
            tile.BorderThickness = new Thickness(1);
            tile.Cursor = Cursors.Hand;
            tile.HorizontalAlignment = HorizontalAlignment.Center;
            tile.Child = tileBody;
            root.Children.Add(tile);

            bool dragging = false;
            Point pressedAt = new Point();
            tile.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { pressedAt = e.GetPosition(this); };
            tile.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (dragging || e.LeftButton != MouseButtonState.Pressed) return;
                Point p = e.GetPosition(this);
                if (Math.Abs(p.X - pressedAt.X) < 4 && Math.Abs(p.Y - pressedAt.Y) < 4) return;
                dragging = true;
                try { Installer.DragFile(new System.Windows.Interop.WindowInteropHelper(this).Handle, dest); }
                finally { dragging = false; }
            };

            status = Ui.Label(L.T("auto_drag"), 12, Ui.Dim);
            status.TextWrapping = TextWrapping.Wrap;
            status.TextAlignment = TextAlignment.Center;
            status.Margin = new Thickness(0, 12, 0, 0);
            root.Children.Add(status);

            Border skip = Ui.TextButton(L.T("skip_pin"), false, delegate { Finish(dest); });
            skip.Height = 36;
            skip.HorizontalAlignment = HorizontalAlignment.Center;
            skip.Margin = new Thickness(0, 16, 0, 0);
            root.Children.Add(skip);
            Footer(false);

            // Watch for the pin, whoever makes it.
            watcher = new DispatcherTimer();
            watcher.Interval = TimeSpan.FromMilliseconds(800);
            watcher.Tick += delegate
            {
                if (!dragging && Installer.IsPinned(dest)) Finish(dest);
            };
            watcher.Start();

            // Give the window a moment to settle, then try the drag automatically.
            DispatcherTimer start = new DispatcherTimer();
            start.Interval = TimeSpan.FromMilliseconds(700);
            start.Tick += delegate
            {
                start.Stop();
                if (finished) return;
                Activate();
                Point centre = tile.PointToScreen(new Point(tile.ActualWidth / 2, tile.ActualHeight / 2));
                int fromX = (int)centre.X, fromY = (int)centre.Y;
                System.Threading.Thread worker = new System.Threading.Thread(delegate()
                {
                    try { Installer.SimulateDragToTaskbar(fromX, fromY); } catch { }
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (!finished) status.Text = L.T("drag_manual");
                    }));
                });
                worker.IsBackground = true;
                worker.Start();
            };
            start.Start();
        }

        DispatcherTimer watcher;
        bool finished;

        void Finish(string dest)
        {
            if (finished) return;
            finished = true;
            if (watcher != null) watcher.Stop();
            OpenGroup(dest);
            Close();
        }

        static void OpenGroup(string dest)
        {
            try { Process.Start(dest, "--setup"); } catch { }
        }
    }

    class AboutWindow : Window
    {
        public AboutWindow()
        {
            Title = L.T("about_title");
            Width = 380;
            SizeToContent = SizeToContent.Height;
            Background = Ui.Card;
            FontFamily = Ui.Font;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;

            StackPanel sp = new StackPanel();
            sp.Margin = new Thickness(24);
            sp.FlowDirection = L.Flow;

            FrameworkElement logo = Brand.Logo(48);
            logo.HorizontalAlignment = HorizontalAlignment.Left;
            sp.Children.Add(logo);

            TextBlock name = Ui.Label(AppInfo.Name, 18, Ui.Text);
            name.FontWeight = FontWeights.SemiBold;
            name.Margin = new Thickness(0, 14, 0, 2);
            sp.Children.Add(name);
            sp.Children.Add(Ui.Label(L.T("version") + AppInfo.VersionText, 12, Ui.Dim));

            TextBlock about = Ui.Label(L.T("about_text"), 13, Ui.Text);
            about.TextWrapping = TextWrapping.Wrap;
            about.Margin = new Thickness(0, 14, 0, 14);
            sp.Children.Add(about);

            sp.Children.Add(Brand.DeveloperLine());

            Border close = Ui.TextButton(L.T("close"), false, delegate { Close(); });
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(0, 20, 0, 0);
            sp.Children.Add(close);
            Content = sp;

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) Close();
            };
        }
    }
}
