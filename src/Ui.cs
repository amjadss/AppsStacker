using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace TaskbarStack
{
    static class Ui
    {
        public static readonly Brush Card = B("#2B2B2B");
        public static readonly Brush Line = B("#454545");
        public static readonly Brush Hover = B("#3D3D3D");
        public static readonly Brush Text = B("#FFFFFF");
        public static readonly Brush Dim = B("#C8C8C8");
        public static readonly Brush Accent = B("#4CC2FF");
        public static readonly Brush OnAccent = B("#0A1A26");
        public static readonly Brush Field = B("#1F1F1F");
        public static readonly Brush FieldLine = B("#5A5A5A");
        public static readonly Brush Selected = B("#1F4E66");
        public static readonly Brush Badge = B("#E5E5E5");
        public static readonly Brush Clear = Brushes.Transparent;

        public static readonly FontFamily Font = new FontFamily("Segoe UI");
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        public const string GlyphGrid = "";
        public const string GlyphList = "";
        public const string GlyphMore = "";
        public const string GlyphAdd = "";
        public const string GlyphClose = "";
        public const string GlyphCheck = "";

        public static Brush B(string hex)
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        public static TextBlock Label(string text, double size, Brush brush)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.FontSize = size;
            t.Foreground = brush;
            t.FontFamily = Font;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        public static TextBlock Glyph(string code, double size, Brush brush)
        {
            TextBlock t = new TextBlock();
            t.Text = code;
            t.FontSize = size;
            t.Foreground = brush;
            t.FontFamily = Icons;
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        public static DropShadowEffect Shadow()
        {
            DropShadowEffect e = new DropShadowEffect();
            e.BlurRadius = 18;
            e.ShadowDepth = 4;
            e.Direction = 270;
            e.Opacity = 0.45;
            e.Color = Colors.Black;
            return e;
        }

        public static void Hoverable(Border b, Brush normal)
        {
            b.MouseEnter += delegate { b.Background = Hover; };
            b.MouseLeave += delegate { b.Background = normal; };
        }

        public static void Clickable(UIElement e, Action action)
        {
            e.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs ev)
            {
                ev.Handled = true;
                action();
            };
        }

        public static Border IconButton(string glyph, string tip, bool active, Action click)
        {
            Border b = new Border();
            b.Width = 32;
            b.Height = 32;
            b.CornerRadius = new CornerRadius(4);
            Brush normal = active ? Line : Clear;
            b.Background = normal;
            b.Cursor = Cursors.Hand;
            b.ToolTip = tip;
            b.Margin = new Thickness(4, 0, 0, 0);
            b.Child = Glyph(glyph, 14, active ? Text : Dim);
            Hoverable(b, normal);
            Clickable(b, click);
            return b;
        }

        public static Border TextButton(string text, bool accent, Action click)
        {
            Border b = new Border();
            b.Height = 32;
            b.MinWidth = 72;
            b.CornerRadius = new CornerRadius(4);
            b.Padding = new Thickness(16, 0, 16, 0);
            b.Cursor = Cursors.Hand;
            b.Background = accent ? Accent : Line;
            TextBlock t = Label(text, 13, accent ? OnAccent : Text);
            t.FontWeight = FontWeights.SemiBold;
            t.HorizontalAlignment = HorizontalAlignment.Center;
            b.Child = t;
            b.MouseEnter += delegate { b.Opacity = 0.85; };
            b.MouseLeave += delegate { b.Opacity = 1; };
            Clickable(b, click);
            return b;
        }

        public static Border MenuRow(string text, bool check, Action click)
        {
            DockPanel dp = new DockPanel();
            if (check)
            {
                TextBlock g = Glyph(GlyphCheck, 12, Accent);
                DockPanel.SetDock(g, Dock.Right);
                dp.Children.Add(g);
            }
            dp.Children.Add(Label(text, 13, Text));
            Border b = new Border();
            b.Padding = new Thickness(12, 8, 12, 8);
            b.CornerRadius = new CornerRadius(4);
            b.Background = Clear;
            b.Cursor = Cursors.Hand;
            b.Child = dp;
            Hoverable(b, Clear);
            Clickable(b, click);
            return b;
        }

        public static Border Separator()
        {
            Border b = new Border();
            b.Height = 1;
            b.Background = Line;
            b.Margin = new Thickness(0, 2, 0, 2);
            return b;
        }

        public static TextBox Input(string text)
        {
            TextBox t = new TextBox();
            t.Text = text;
            t.FontFamily = Font;
            t.FontSize = 14;
            t.Background = Field;
            t.Foreground = Text;
            t.CaretBrush = Text;
            t.BorderBrush = FieldLine;
            t.Padding = new Thickness(6, 4, 6, 4);
            t.VerticalContentAlignment = VerticalAlignment.Center;
            return t;
        }
    }
}
