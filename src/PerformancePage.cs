using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace OnboardLite
{
    sealed partial class MainWindow
    {
        // ---------- 性能 ----------

        FrameworkElement PerfSection()
        {
            var s = cur;
            var p = s.Current;
            var d = s.Dev;
            var stack = new StackPanel();

            var rows = new StackPanel();
            BuildDpiRows(rows, p);
            dpiNow = Txt("", "Hint");
            UpdateDpiNow();
            stack.Children.Add(Card(Lang.T("DPI 档位"),
                Lang.T("范围 ") + d.DpiMin + "–" + d.DpiMax + (d.DpiList == null ? Lang.T("，步进 ") + d.DpiStep : "") + Lang.T("，最多 ") + Profile.MaxDpi + Lang.T(" 档。可以拖动滑杆或直接输入数值"),
                dpiNow, rows));

            var seg = new UniformGrid { Rows = 1 };
            building = true;
            foreach (var ms in d.RatesMs)
            {
                int m = ms;
                var rb = new RadioButton { Style = St("Seg"), GroupName = "rate", Content = (1000 / m) + " Hz", IsChecked = p.RateMs == m };
                rb.Checked += (o, e) => { if (building) return; cur.Current.RateMs = m; Changed(); };
                seg.Children.Add(rb);
            }
            building = false;
            stack.Children.Add(Card(Lang.T("回报率"), Lang.T("每秒向电脑报告位置的次数，越高延迟越低、耗电越多"), null, seg));

            var snap = new CheckBox { Style = St("Switch"), IsChecked = p.AngleSnapping };
            snap.Click += (o, e) => { cur.Current.AngleSnapping = snap.IsChecked == true; Changed(); };
            stack.Children.Add(Card(Lang.T("角度捕捉"), Lang.T("把略微倾斜的移动修正成水平或垂直直线，FPS 游戏一般建议关闭"), snap, null));
            return stack;
        }

        void UpdateDpiNow()
        {
            var s = cur;
            if (dpiNow == null || s == null) return;
            var p = s.Current;
            if (p == null || s.Mode == 2 || p.Sector != s.Active || s.Offline) { dpiNow.Text = ""; return; }
            var saved = Profile.ReadDpis(p.Base);
            dpiNow.Text = s.DpiIndex >= 0 && s.DpiIndex < saved.Count ? Lang.T("设备当前：第 ") + (s.DpiIndex + 1) + Lang.T(" 档 · ") + saved[s.DpiIndex] : "";
        }

        void BuildDpiRows(StackPanel rows, Profile p)
        {
            building = true;
            rows.Children.Clear();
            var dpis = p.Dpis;
            for (int i = 0; i < dpis.Count; i++) rows.Children.Add(DpiRow(rows, p, dpis, i));
            if (dpis.Count == 0) rows.Children.Add(Txt(Lang.T("这个配置没有 DPI 档位"), "Hint", new Thickness(0, 0, 0, 8)));

            var foot = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var legend = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            legend.Children.Add(Brushed(new Ellipse { Width = 10, Height = 10, StrokeThickness = 2.5, VerticalAlignment = VerticalAlignment.Center }, Shape.StrokeProperty, "Accent"));
            legend.Children.Add(Txt(Lang.T("默认档位"), "Hint", new Thickness(6, 0, 18, 0)));
            var tag = Brushed(new Border { Width = 18, Height = 15, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center }, Border.BorderBrushProperty, "Amber");
            tag.SetResourceReference(Border.BackgroundProperty, "AmberSoft");
            tag.Child = Brushed(new TextBlock { Text = "S", FontSize = 9, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, TextBlock.ForegroundProperty, "Amber");
            legend.Children.Add(tag);
            legend.Children.Add(Txt(Lang.T("按住 DPI Shift 键时使用"), "Hint", new Thickness(6, 0, 0, 0)));
            if (dpis.Count < Profile.MaxDpi)
            {
                var add = new Button { Style = St("Mini"), Content = Lang.T("+ 添加档位") };
                add.Click += (o, e) =>
                {
                    var list = p.Dpis;
                    list.Add(cur.Dev.Snap(list.Count > 0 ? Math.Min(cur.Dev.DpiMax, list[list.Count - 1] * 2) : 800));
                    p.SetDpis(list);
                    BuildDpiRows(rows, p);
                    Changed();
                };
                DockPanel.SetDock(add, Dock.Right);
                foot.Children.Add(add);
            }
            foot.Children.Add(legend);
            rows.Children.Add(Divider());
            rows.Children.Add(foot);
            building = false;
        }

        FrameworkElement DpiRow(StackPanel rows, Profile p, List<int> dpis, int i)
        {
            var d = cur.Dev;
            var g = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            foreach (var w in new[] { 30.0, 0, 100, 46, 38 })
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });

            var def = new RadioButton { Style = St("Dot"), GroupName = "dpi-default", IsChecked = p.DefaultIndex == i, ToolTip = Lang.T("设为默认档位（开机或切换到此配置时使用）"), VerticalAlignment = VerticalAlignment.Center };
            def.Checked += (o, e) => { if (building) return; p.DefaultIndex = i; Changed(); };

            var slider = new Slider { Minimum = Math.Log(d.DpiMin), Maximum = Math.Log(d.DpiMax), Value = Math.Log(dpis[i]), Margin = new Thickness(10, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
            var box = new TextBox { Text = dpis[i].ToString(), HorizontalContentAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MaxLength = 5 };
            bool sync = false;
            slider.ValueChanged += (o, e) =>
            {
                if (building || sync) return;
                int v = d.Snap((int)Math.Round(Math.Exp(slider.Value)));
                sync = true;
                box.Text = v.ToString();
                sync = false;
                SetDpi(p, i, v);
            };
            Action commit = () =>
            {
                if (sync) return;
                int v;
                if (!int.TryParse(box.Text.Trim(), out v)) v = i < p.Dpis.Count ? p.Dpis[i] : d.DpiMin;
                v = d.Snap(v);
                sync = true;
                box.Text = v.ToString();
                slider.Value = Math.Log(v);
                sync = false;
                SetDpi(p, i, v);
            };
            box.LostKeyboardFocus += (o, e) => commit();
            box.KeyDown += (o, e) => { if (e.Key == Key.Enter) commit(); };
            box.PreviewTextInput += (o, e) => { e.Handled = !e.Text.All(char.IsDigit); };

            var shift = new RadioButton { Style = St("ShiftTag"), GroupName = "dpi-shift", Content = "S", IsChecked = p.ShiftIndex == i, ToolTip = Lang.T("按住 DPI Shift 键时切换到这一档"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            shift.Checked += (o, e) => { if (building) return; p.ShiftIndex = i; Changed(); };

            var del = new Button { Style = St("Mini"), Content = "✕", ToolTip = Lang.T("删除这一档"), VerticalAlignment = VerticalAlignment.Center, Visibility = dpis.Count > 1 ? Visibility.Visible : Visibility.Hidden };
            del.Click += (o, e) =>
            {
                p.RemoveDpi(i);
                BuildDpiRows(rows, p);
                Changed();
            };

            Grid.SetColumn(slider, 1);
            Grid.SetColumn(box, 2);
            Grid.SetColumn(shift, 3);
            Grid.SetColumn(del, 4);
            g.Children.Add(def);
            g.Children.Add(slider);
            g.Children.Add(box);
            g.Children.Add(shift);
            g.Children.Add(del);
            return g;
        }

        void SetDpi(Profile p, int i, int value)
        {
            var list = p.Dpis;
            if (i >= list.Count || list[i] == value) return;
            list[i] = value;
            p.SetDpis(list);
            Changed();
        }
    }
}
