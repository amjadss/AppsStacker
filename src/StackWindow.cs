using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TaskbarStack
{
    class StackWindow : Window
    {
        const double ShadowMargin = 16;
        const string DragFormat = "TaskbarStackItem";

        readonly Config cfg;
        readonly int anchorX, anchorY;   // where the mouse was when we started (physical pixels)
        readonly string exePath;
        readonly StackPanel body = new StackPanel();
        readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();

        bool edit;
        bool closing;
        int busy;            // > 0 while a dialog or drag is in progress: do not close on focus loss
        Popup menu;
        Point dragStart;
        AppItem dragItem;

        public StackWindow(Config config, int cursorX, int cursorY, string exe, bool openPicker)
        {
            cfg = config;
            anchorX = cursorX;
            anchorY = cursorY;
            exePath = exe;
            edit = cfg.Items.Count == 0;

            Title = cfg.Name;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            FontFamily = Ui.Font;
            UseLayoutRounding = true;
            AllowDrop = true;
            Opacity = 0;   // shown once positioned

            Border card = new Border();
            card.Margin = new Thickness(ShadowMargin);
            card.Background = Ui.Card;
            card.BorderBrush = Ui.Line;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(8);
            card.Padding = new Thickness(12);
            card.Effect = Ui.Shadow();
            card.Child = body;
            Content = card;

            Render();

            Loaded += delegate
            {
                Reposition();
                Activate();
                // Straight after setup: go directly to choosing the apps.
                if (openPicker) Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(AddApps));
            };
            SizeChanged += delegate { Reposition(); };
            Closing += delegate { closing = true; };
            Deactivated += delegate
            {
                if (closing || edit || busy > 0) return;
                Program.MarkClosedByFocusLoss();
                SafeClose();
            };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key != Key.Escape) return;
                if (edit && cfg.Items.Count > 0) FinishEdit(); else SafeClose();
            };
            Drop += OnFileDrop;
        }

        void SafeClose()
        {
            if (closing) return;
            closing = true;
            try { Close(); } catch { }
        }

        // ---------- placement ----------

        void Reposition()
        {
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src == null || src.CompositionTarget == null) return;
            Matrix m = src.CompositionTarget.TransformFromDevice;

            Native.RECT work, mon;
            Native.GetMonitorRects(anchorX, anchorY, out work, out mon);
            Point c = m.Transform(new Point(anchorX, anchorY));
            Point wTopLeft = m.Transform(new Point(work.Left, work.Top));
            Point wBottomRight = m.Transform(new Point(work.Right, work.Bottom));

            double w = ActualWidth, h = ActualHeight, gap = 8;
            double left, top;

            if (work.Bottom < mon.Bottom || (work.Top == mon.Top && work.Left == mon.Left && work.Right == mon.Right))
            {
                // Taskbar at the bottom (or auto-hidden: keep clear of it when opened from the screen edge).
                if (work.Bottom == mon.Bottom && mon.Bottom - anchorY < 64) gap = 56;
                top = wBottomRight.Y - gap - (h - ShadowMargin);
                left = c.X - w / 2;
            }
            else if (work.Top > mon.Top)
            {
                top = wTopLeft.Y + gap - ShadowMargin;
                left = c.X - w / 2;
            }
            else if (work.Left > mon.Left)
            {
                left = wTopLeft.X + gap - ShadowMargin;
                top = c.Y - h / 2;
            }
            else
            {
                left = wBottomRight.X - gap - (w - ShadowMargin);
                top = c.Y - h / 2;
            }

            double minLeft = wTopLeft.X + 8 - ShadowMargin, maxLeft = wBottomRight.X - 8 - w + ShadowMargin;
            double minTop = wTopLeft.Y + 8 - ShadowMargin, maxTop = wBottomRight.Y - 8 - h + ShadowMargin;
            if (left > maxLeft) left = maxLeft;
            if (left < minLeft) left = minLeft;
            if (top > maxTop) top = maxTop;
            if (top < minTop) top = minTop;

            Left = left;
            Top = top;
            Opacity = 1;
        }

        // ---------- rendering ----------

        void Render()
        {
            if (menu != null) menu.IsOpen = false;
            body.Children.Clear();
            body.Children.Add(BuildHeader());

            bool grid = cfg.View != "list";
            int count = cfg.Items.Count + (edit ? 1 : 0);
            double panelWidth;
            Panel panel;

            if (grid)
            {
                int cols = count <= 9 ? 3 : (count <= 16 ? 4 : 5);
                double tile = Math.Max(104, cfg.IconSize + 56);
                panelWidth = cols * tile;
                WrapPanel wp = new WrapPanel();
                wp.Width = panelWidth;
                foreach (AppItem it in cfg.Items) wp.Children.Add(BuildTile(it, tile));
                if (edit) wp.Children.Add(BuildAddTile(tile));
                panel = wp;
            }
            else
            {
                panelWidth = 256;
                StackPanel sp = new StackPanel();
                sp.Width = panelWidth;
                foreach (AppItem it in cfg.Items) sp.Children.Add(BuildRow(it));
                if (edit) sp.Children.Add(BuildAddRow());
                panel = sp;
            }

            ScrollViewer sv = new ScrollViewer();
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            sv.MaxHeight = 480;
            sv.Content = panel;
            body.Children.Add(sv);

            if (edit)
            {
                TextBlock hint = Ui.Label(
                    L.T("edit_hint"), 12, Ui.Dim);
                hint.TextWrapping = TextWrapping.Wrap;
                hint.FlowDirection = L.Flow;
                hint.Width = panelWidth;
                hint.Margin = new Thickness(0, 12, 0, 2);
                body.Children.Add(hint);
            }
        }

        UIElement BuildHeader()
        {
            DockPanel dp = new DockPanel();
            dp.Margin = new Thickness(0, 0, 0, 10);

            if (edit)
            {
                Border done = Ui.TextButton(L.T("done"), true, FinishEdit);
                done.Margin = new Thickness(8, 0, 0, 0);
                DockPanel.SetDock(done, Dock.Right);
                dp.Children.Add(done);

                TextBox name = Ui.Input(cfg.Name);
                name.FontWeight = FontWeights.SemiBold;
                name.Height = 32;
                name.TextChanged += delegate { cfg.Name = name.Text; };
                dp.Children.Add(name);
                return dp;
            }

            Border more = null;
            more = Ui.IconButton(Ui.GlyphMore, L.T("group_settings"), false, delegate { ShowMenu(more); });
            DockPanel.SetDock(more, Dock.Right);
            dp.Children.Add(more);

            Border list = Ui.IconButton(Ui.GlyphList, L.T("list_view"), cfg.View == "list", delegate { SetView("list"); });
            DockPanel.SetDock(list, Dock.Right);
            dp.Children.Add(list);

            Border grid = Ui.IconButton(Ui.GlyphGrid, L.T("grid_view"), cfg.View != "list", delegate { SetView("grid"); });
            DockPanel.SetDock(grid, Dock.Right);
            dp.Children.Add(grid);

            TextBlock title = Ui.Label(cfg.Name, 14, Ui.Text);
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(8, 0, 8, 0);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            dp.Children.Add(title);
            return dp;
        }

        FrameworkElement IconVisual(AppItem item, double size)
        {
            ImageSource src = IconFor(item);
            if (src == null)
            {
                // No icon available: a neutral tile with the first letter.
                Border ph = new Border();
                ph.Width = size;
                ph.Height = size;
                ph.CornerRadius = new CornerRadius(size / 4.5);
                ph.Background = Ui.Line;
                string letter = string.IsNullOrEmpty(item.Name) ? "?" : item.Name.Substring(0, 1).ToUpper();
                TextBlock t = Ui.Label(letter, size * 0.45, Ui.Text);
                t.FontWeight = FontWeights.SemiBold;
                t.HorizontalAlignment = HorizontalAlignment.Center;
                ph.Child = t;
                return ph;
            }
            Image img = new Image();
            img.Width = size;
            img.Height = size;
            img.Source = src;
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        ImageSource IconFor(AppItem item)
        {
            ImageSource cached;
            if (icons.TryGetValue(item.Id, out cached)) return cached;
            BitmapSource bmp = null;
            string png = cfg.IconPath(item.Id);
            if (File.Exists(png)) bmp = ShellUtil.LoadPng(png);
            if (bmp == null)
            {
                bmp = ShellUtil.GetIcon(IconSourceFor(item.Target), 128);
                if (bmp != null) ShellUtil.SavePng(bmp, png);
            }
            icons[item.Id] = bmp;
            return bmp;
        }

        // For a shortcut, take the icon from what it points at (avoids the little shortcut arrow).
        static string IconSourceFor(string target)
        {
            if (target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                string resolved = ShellUtil.ResolveShortcut(target);
                if (!string.IsNullOrEmpty(resolved) && File.Exists(resolved)) return resolved;
            }
            return ShellUtil.ParsingPath(target);
        }

        FrameworkElement BuildTile(AppItem item, double tileWidth)
        {
            double size = cfg.IconSize;
            StackPanel sp = new StackPanel();
            FrameworkElement icon = IconVisual(item, size);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(icon);
            TextBlock name = Ui.Label(item.Name, 12, Ui.Text);
            name.TextAlignment = TextAlignment.Center;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(name);

            Border box = new Border();
            box.CornerRadius = new CornerRadius(6);
            box.Padding = new Thickness(4, 12, 4, 10);
            box.Margin = new Thickness(2);
            box.Background = Ui.Clear;
            box.ToolTip = item.Name;
            box.Child = sp;
            Ui.Hoverable(box, Ui.Clear);

            Grid cell = new Grid();
            cell.Width = tileWidth;
            cell.Children.Add(box);

            if (edit)
            {
                AttachReorder(box, cell, item);
                Border badge = RemoveBadge(item);
                badge.HorizontalAlignment = HorizontalAlignment.Right;
                badge.VerticalAlignment = VerticalAlignment.Top;
                badge.Margin = new Thickness(0, 6, Math.Max(4, (tileWidth - size) / 2 - 12), 0);
                cell.Children.Add(badge);
            }
            else
            {
                box.Cursor = Cursors.Hand;
                Ui.Clickable(box, delegate { Launch(item); });
            }
            return cell;
        }

        FrameworkElement BuildRow(AppItem item)
        {
            double size = Math.Max(20, Math.Round(cfg.IconSize * 0.64));
            DockPanel dp = new DockPanel();
            if (edit)
            {
                Border badge = RemoveBadge(item);
                DockPanel.SetDock(badge, Dock.Right);
                dp.Children.Add(badge);
            }
            FrameworkElement icon = IconVisual(item, size);
            DockPanel.SetDock(icon, Dock.Left);
            dp.Children.Add(icon);
            TextBlock name = Ui.Label(item.Name, 13, Ui.Text);
            name.Margin = new Thickness(12, 0, 8, 0);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            dp.Children.Add(name);

            Border box = new Border();
            box.CornerRadius = new CornerRadius(4);
            box.Padding = new Thickness(8, 6, 8, 6);
            box.Margin = new Thickness(0, 1, 0, 1);
            box.Background = Ui.Clear;
            box.Child = dp;
            Ui.Hoverable(box, Ui.Clear);

            if (edit) AttachReorder(box, box, item);
            else
            {
                box.Cursor = Cursors.Hand;
                Ui.Clickable(box, delegate { Launch(item); });
            }
            return box;
        }

        Border RemoveBadge(AppItem item)
        {
            Border b = new Border();
            b.Width = 20;
            b.Height = 20;
            b.CornerRadius = new CornerRadius(10);
            b.Background = Ui.Badge;
            b.Cursor = Cursors.Hand;
            b.ToolTip = L.T("remove");
            b.Child = Ui.Glyph(Ui.GlyphClose, 8, Ui.OnAccent);
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            Ui.Clickable(b, delegate { RemoveItem(item); });
            return b;
        }

        FrameworkElement BuildAddTile(double tileWidth)
        {
            StackPanel sp = new StackPanel();
            Grid plus = new Grid();
            plus.Width = cfg.IconSize;
            plus.Height = cfg.IconSize;
            plus.Children.Add(Ui.Glyph(Ui.GlyphAdd, 18, Ui.Text));
            sp.Children.Add(plus);
            TextBlock name = Ui.Label(L.T("add_app"), 12, Ui.Text);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(name);

            Border box = new Border();
            box.CornerRadius = new CornerRadius(6);
            box.Padding = new Thickness(4, 12, 4, 10);
            box.Background = Ui.Clear;
            box.Cursor = Cursors.Hand;
            box.Child = sp;
            Ui.Hoverable(box, Ui.Clear);
            Ui.Clickable(box, AddApps);

            System.Windows.Shapes.Rectangle dash = new System.Windows.Shapes.Rectangle();
            dash.Stroke = Ui.Dim;
            dash.StrokeThickness = 1;
            dash.StrokeDashArray = new DoubleCollection(new double[] { 4, 3 });
            dash.RadiusX = 6;
            dash.RadiusY = 6;
            dash.IsHitTestVisible = false;

            Grid cell = new Grid();
            cell.Width = tileWidth - 4;
            cell.Margin = new Thickness(2);
            cell.Children.Add(box);
            cell.Children.Add(dash);
            return cell;
        }

        FrameworkElement BuildAddRow()
        {
            DockPanel dp = new DockPanel();
            TextBlock plus = Ui.Glyph(Ui.GlyphAdd, 14, Ui.Text);
            plus.Width = 28;
            DockPanel.SetDock(plus, Dock.Left);
            dp.Children.Add(plus);
            TextBlock name = Ui.Label(L.T("add_app"), 13, Ui.Text);
            name.Margin = new Thickness(12, 0, 0, 0);
            dp.Children.Add(name);
            Border box = new Border();
            box.CornerRadius = new CornerRadius(4);
            box.Padding = new Thickness(8, 8, 8, 8);
            box.Margin = new Thickness(0, 4, 0, 0);
            box.BorderBrush = Ui.FieldLine;
            box.BorderThickness = new Thickness(1);
            box.Background = Ui.Clear;
            box.Cursor = Cursors.Hand;
            box.Child = dp;
            Ui.Hoverable(box, Ui.Clear);
            Ui.Clickable(box, AddApps);
            return box;
        }

        // ---------- menu ----------

        void ShowMenu(UIElement target)
        {
            StackPanel sp = new StackPanel();
            sp.Width = 232;
            sp.FlowDirection = L.Flow;
            sp.Children.Add(Ui.MenuRow(L.T("menu_add"), false, delegate { CloseMenu(); AddApps(); }));
            sp.Children.Add(Ui.MenuRow(L.T("menu_edit"), false, delegate { CloseMenu(); edit = true; Render(); }));
            sp.Children.Add(Ui.MenuRow(L.T("menu_icon"), false, delegate { CloseMenu(); ChangeIcon(); }));
            sp.Children.Add(Ui.Separator());
            sp.Children.Add(Ui.MenuRow(L.T("menu_view_grid"), cfg.View != "list", delegate { CloseMenu(); SetView("grid"); }));
            sp.Children.Add(Ui.MenuRow(L.T("menu_view_list"), cfg.View == "list", delegate { CloseMenu(); SetView("list"); }));
            string sizeName = cfg.IconSize <= 32 ? L.T("size_small") : (cfg.IconSize >= 56 ? L.T("size_large") : L.T("size_medium"));
            sp.Children.Add(Ui.MenuRow(L.T("icon_size") + sizeName, false, delegate { CloseMenu(); CycleIconSize(); }));
            sp.Children.Add(Ui.Separator());
            sp.Children.Add(Ui.MenuRow(L.T("language") + L.PrefName, false, delegate { CloseMenu(); CycleLanguage(); }));
            sp.Children.Add(Ui.MenuRow(L.T("menu_new"), false, delegate { CloseMenu(); NewGroup(); }));
            if (File.Exists(Installer.MainExe))
                sp.Children.Add(Ui.MenuRow(L.T("menu_manage"), false, delegate { CloseMenu(); ManageGroups(); }));
            sp.Children.Add(Ui.MenuRow(L.T("menu_delete_group"), false, delegate { CloseMenu(); DeleteThisGroup(); }));
            sp.Children.Add(Ui.MenuRow(L.T("menu_about"), false, delegate { CloseMenu(); ShowAbout(); }));

            Border card = new Border();
            card.Margin = new Thickness(12);
            card.Background = Ui.Card;
            card.BorderBrush = Ui.Line;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(8);
            card.Padding = new Thickness(4);
            card.Effect = Ui.Shadow();
            card.Child = sp;

            menu = new Popup();
            menu.Child = card;
            menu.PlacementTarget = target;
            menu.Placement = PlacementMode.Top;
            menu.AllowsTransparency = true;
            menu.StaysOpen = false;
            menu.IsOpen = true;
        }

        void CloseMenu()
        {
            if (menu != null) menu.IsOpen = false;
        }

        // ---------- actions ----------

        void Launch(AppItem item)
        {
            try
            {
                ShellUtil.Launch(item.Target);
            }
            catch (Exception ex)
            {
                busy++;
                MessageBox.Show(this, L.T("cant_open") + item.Name + "\n\n" + ex.Message, cfg.Name);
                busy--;
            }
            SafeClose();
        }

        void SetView(string view)
        {
            cfg.View = view;
            cfg.Save();
            Render();
        }

        void CycleIconSize()
        {
            cfg.IconSize = cfg.IconSize <= 32 ? 44 : (cfg.IconSize >= 56 ? 32 : 56);
            cfg.Save();
            Render();
        }

        void CycleLanguage()
        {
            L.Set(L.Pref == "auto" ? "ar" : (L.Pref == "ar" ? "en" : "auto"));
            Render();
        }

        void FinishEdit()
        {
            if (cfg.Name == null || cfg.Name.Trim().Length == 0) cfg.Name = cfg.Group;
            cfg.Save();
            edit = false;
            Title = cfg.Name;
            Render();
            Activate();
        }

        void AddApps()
        {
            edit = true;
            busy++;
            try
            {
                AppPicker picker = new AppPicker();
                picker.Owner = this;
                if (picker.ShowDialog() == true)
                {
                    foreach (KeyValuePair<string, string> app in picker.PickedApps)
                        AddItem(app.Key, ShellUtil.AppsPrefix + app.Value);
                    foreach (string file in picker.PickedFiles)
                        AddItem(ShellUtil.FriendlyName(file), file);
                    cfg.Save();
                }
            }
            finally
            {
                busy--;
            }
            Render();
            Activate();
        }

        void AddItem(string name, string target)
        {
            foreach (AppItem existing in cfg.Items)
                if (string.Equals(existing.Target, target, StringComparison.OrdinalIgnoreCase)) return;
            AppItem it = new AppItem();
            it.Id = Guid.NewGuid().ToString("N");
            it.Name = name;
            it.Target = target;
            cfg.Items.Add(it);
        }

        void RemoveItem(AppItem item)
        {
            cfg.Items.Remove(item);
            try { File.Delete(cfg.IconPath(item.Id)); } catch { }
            cfg.Save();
            Render();
        }

        void OnFileDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            foreach (string f in files) AddItem(ShellUtil.FriendlyName(f), f);
            cfg.Save();
            e.Handled = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Render));
        }

        void AttachReorder(Border handle, FrameworkElement dropTarget, AppItem item)
        {
            handle.Cursor = Cursors.SizeAll;
            handle.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                dragStart = e.GetPosition(this);
                dragItem = item;
            };
            handle.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (e.LeftButton != MouseButtonState.Pressed || dragItem != item) return;
                Point p = e.GetPosition(this);
                if (Math.Abs(p.X - dragStart.X) < 6 && Math.Abs(p.Y - dragStart.Y) < 6) return;
                dragItem = null;
                busy++;
                try { DragDrop.DoDragDrop(handle, new DataObject(DragFormat, item.Id), DragDropEffects.Move); }
                finally { busy--; }
            };
            dropTarget.AllowDrop = true;
            dropTarget.Drop += delegate(object s, DragEventArgs e)
            {
                if (!e.Data.GetDataPresent(DragFormat)) return;
                e.Handled = true;
                string id = e.Data.GetData(DragFormat) as string;
                MoveItem(id, item);
            };
        }

        void MoveItem(string id, AppItem target)
        {
            int from = cfg.Items.FindIndex(delegate(AppItem x) { return x.Id == id; });
            int to = cfg.Items.IndexOf(target);
            if (from < 0 || to < 0 || from == to) return;
            AppItem moved = cfg.Items[from];
            cfg.Items.RemoveAt(from);
            cfg.Items.Insert(to, moved);
            cfg.Save();
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Render));
        }

        void ChangeIcon()
        {
            busy++;
            try
            {
                Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog();
                d.Filter = "Icons|*.ico;*.exe;*.dll|All files|*.*";
                if (d.ShowDialog(this) != true) return;
                if (!ShellUtil.SetPinnedIcon(exePath, d.FileName))
                {
                    MessageBox.Show(this,
                        L.T("not_pinned"), cfg.Name);
                    return;
                }
                MessageBoxResult r = MessageBox.Show(this,
                    L.T("icon_changed"),
                    cfg.Name, MessageBoxButton.YesNo);
                if (r == MessageBoxResult.Yes) ShellUtil.RestartExplorer();
            }
            finally
            {
                busy--;
                Activate();
            }
        }

        // A new group goes through the same setup window as the first one.
        void NewGroup()
        {
            try { Process.Start(exePath, "--new"); }
            catch (Exception ex)
            {
                busy++;
                MessageBox.Show(this, ex.Message, cfg.Name);
                busy--;
                return;
            }
            SafeClose();
        }

        void ManageGroups()
        {
            try { Process.Start(Installer.MainExe); } catch { }
            SafeClose();
        }

        void DeleteThisGroup()
        {
            busy++;
            try
            {
                MessageBoxResult r = MessageBox.Show(this, string.Format(L.T("delete_group_confirm"), cfg.Name),
                    cfg.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (r != MessageBoxResult.Yes) return;
                Program.GroupDeleted = true;
                if (Installer.DeleteGroup(cfg.Group, exePath, true))
                    MessageBox.Show(this, L.T("unpin_hint"), cfg.Name);
            }
            finally
            {
                busy--;
            }
            if (!Program.GroupDeleted)
            {
                Activate();
                return;
            }
            Installer.DeleteLater(exePath);
            SafeClose();
        }

        void ShowAbout()
        {
            busy++;
            try
            {
                AboutWindow about = new AboutWindow();
                about.Owner = this;
                about.ShowDialog();
            }
            finally
            {
                busy--;
                Activate();
            }
        }
    }
}
