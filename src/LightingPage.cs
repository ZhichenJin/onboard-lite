using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OnboardLite
{
    sealed partial class MainWindow
    {
        // ---------- 灯光 ----------

        static readonly int[] LightIds = { LightEffect.Off, LightEffect.Fixed, LightEffect.Breathing, LightEffect.Cycling };
        static readonly string[] LightNamesZh = { "关闭", "常亮", "呼吸", "色彩循环" };
        static readonly string[] LightNamesEn = { "Off", "Static", "Breathing", "Color cycle" };
        static readonly string[] Swatches = { "#FF2D2D", "#FF7A00", "#FFD000", "#3DFF5A", "#00E5FF", "#2D6BFF", "#8A3DFF", "#FF3DAE", "#FFFFFF" };

        // One effect per profile, written to every lighting slot, the way OnboardMemoryManager does it.
        FrameworkElement LightSection()
        {
            var s = cur;
            var fx = s.Current.GetLighting();
            var stack = new StackPanel();

            var seg = new UniformGrid { Rows = 1 };
            building = true;
            for (int i = 0; i < LightIds.Length; i++)
            {
                int id = LightIds[i];
                var rb = new RadioButton { Style = St("Seg"), GroupName = "light-effect", Content = (Lang.En ? LightNamesEn : LightNamesZh)[i], IsChecked = fx.Id == id };
                rb.Checked += (o, e) =>
                {
                    if (building) return;
                    var next = cur.Current.GetLighting();
                    if (!next.Known) next = new LightEffect();
                    next.Id = id;
                    ApplyLight(next);
                    RenderSection(false);
                };
                seg.Children.Add(rb);
            }
            building = false;
            string sub = fx.Id == LightEffect.Unset ? Lang.T("当前为设备默认灯效，选择一种效果后保存即可写入")
                : !fx.Known ? Lang.T("当前是本工具不支持编辑的灯效（例如 G HUB 设置的特殊效果），选择一种效果会替换它")
                : Lang.T("整套配置使用同一种灯效，作用于设备的所有灯区");
            lightPreview = new Border { Width = 132, Height = 46, CornerRadius = new CornerRadius(12) };
            UpdateLightPreview(fx);
            stack.Children.Add(Card(Lang.T("灯光效果"), sub, lightPreview, seg));

            if (fx.HasColor) stack.Children.Add(Card(Lang.T("颜色"), null, null, ColorPicker(fx)));
            if (fx.HasSpeed)
            {
                var sliders = new StackPanel();
                sliders.Children.Add(SliderRow(Lang.T("速度"), 1000, 20000, 500, fx.Period, v => (v / 1000.0).ToString("0.0") + Lang.T(" 秒 / 周期"),
                    v => { var f = cur.Current.GetLighting(); f.Period = v; ApplyLight(f); UpdateLightPreview(f); }));
                sliders.Children.Add(Divider());
                sliders.Children.Add(SliderRow(Lang.T("亮度"), 10, 100, 5, fx.Intensity, v => v + "%",
                    v => { var f = cur.Current.GetLighting(); f.Intensity = v; ApplyLight(f); UpdateLightPreview(f); }));
                stack.Children.Add(Card(Lang.T("速度与亮度"), null, null, sliders));
            }
            string foot = (s.Dev.LightFeature == 0x8071 ? Lang.T("设备进入省电状态时，会自动换成一半亮度的同款灯效。") : "")
                + Lang.T("灯光和其他设置一样，点“保存到设备”后生效。");
            stack.Children.Add(Txt(foot, "Hint", new Thickness(4, 0, 0, 0)));
            return stack;
        }

        void ApplyLight(LightEffect fx)
        {
            cur.Current.SetLighting(fx, cur.Dev.LightFeature);
            Changed();
        }

        static string Hex(byte r, byte g, byte b) { return "#" + r.ToString("X2") + g.ToString("X2") + b.ToString("X2"); }

        static Color FromHue(double h)
        {
            double x = 1 - Math.Abs((h / 60) % 2 - 1);
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = 1; g = x; }
            else if (h < 120) { r = x; g = 1; }
            else if (h < 180) { g = 1; b = x; }
            else if (h < 240) { g = x; b = 1; }
            else if (h < 300) { r = x; b = 1; }
            else { r = 1; b = x; }
            return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
        }

        static double HueOf(byte r, byte g, byte b)
        {
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            if (d == 0) return 0;
            double h = max == r ? ((g - b) / d) % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h *= 60;
            return h < 0 ? h + 360 : h;
        }

        FrameworkElement ColorPicker(LightEffect fx)
        {
            var panel = new StackPanel();
            string now = Hex(fx.R, fx.G, fx.B);
            var swatches = new WrapPanel();
            building = true;
            foreach (var hex in Swatches)
            {
                var c = (Color)ColorConverter.ConvertFromString(hex);
                var rb = new RadioButton
                {
                    Style = St("Swatch"), GroupName = "swatch", Background = new SolidColorBrush(c), ToolTip = hex,
                    IsChecked = string.Equals(hex, now, StringComparison.OrdinalIgnoreCase)
                };
                rb.Checked += (o, e) => { if (!building) SetLightColor(c, true); };
                swatches.Children.Add(rb);
            }
            building = false;
            panel.Children.Add(swatches);

            var row = new Grid { Margin = new Thickness(0, 18, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            var hue = new Slider { Style = St("HueSlider"), Value = HueOf(fx.R, fx.G, fx.B), Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = Lang.T("自定义颜色") };
            var box = new TextBox { Text = now, MaxLength = 7, VerticalAlignment = VerticalAlignment.Center };
            bool sync = false;
            hue.ValueChanged += (o, e) =>
            {
                if (building || sync) return;
                var c = FromHue(hue.Value);
                sync = true;
                box.Text = Hex(c.R, c.G, c.B);
                sync = false;
                SetLightColor(c, false);
            };
            Action commit = () =>
            {
                if (sync) return;
                string text = box.Text.Trim();
                Color c;
                try { c = (Color)ColorConverter.ConvertFromString(text.StartsWith("#") ? text : "#" + text); }
                catch
                {
                    var f = cur.Current.GetLighting();
                    box.Text = Hex(f.R, f.G, f.B);
                    return;
                }
                SetLightColor(c, true);
            };
            box.LostKeyboardFocus += (o, e) => commit();
            box.KeyDown += (o, e) => { if (e.Key == Key.Enter) commit(); };
            Grid.SetColumn(box, 1);
            row.Children.Add(hue);
            row.Children.Add(box);
            panel.Children.Add(row);
            return panel;
        }

        // rerender = false while dragging the hue slider, so the drag is not interrupted.
        void SetLightColor(Color c, bool rerender)
        {
            var fx = cur.Current.GetLighting();
            if (fx.R == c.R && fx.G == c.G && fx.B == c.B) return;
            fx.R = c.R;
            fx.G = c.G;
            fx.B = c.B;
            ApplyLight(fx);
            if (rerender) RenderSection(false);
            else UpdateLightPreview(fx);
        }

        FrameworkElement SliderRow(string label, int min, int max, int step, int value, Func<int, string> format, Action<int> changed)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            var name = new TextBlock { Text = label, Style = St("Body"), VerticalAlignment = VerticalAlignment.Center };
            var slider = new Slider { Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, value)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            var shown = Txt(format((int)slider.Value), "Hint");
            shown.HorizontalAlignment = HorizontalAlignment.Right;
            slider.ValueChanged += (o, e) =>
            {
                int v = (int)(Math.Round(slider.Value / step) * step);
                shown.Text = format(v);
                if (!building) changed(v);
            };
            Grid.SetColumn(slider, 1);
            Grid.SetColumn(shown, 2);
            g.Children.Add(name);
            g.Children.Add(slider);
            g.Children.Add(shown);
            return g;
        }

        // A small animated swatch: breathing pulses, cycling walks the hue wheel over one period.
        void UpdateLightPreview(LightEffect fx)
        {
            var box = lightPreview;
            if (box == null) return;
            box.BeginAnimation(OpacityProperty, null);
            box.Opacity = 1;
            box.Effect = null;
            box.Child = null;
            if (fx.Id == LightEffect.Fixed || fx.Id == LightEffect.Breathing || fx.Id == LightEffect.Cycling)
            {
                var color = Color.FromRgb(fx.R, fx.G, fx.B);
                var brush = new SolidColorBrush(color);
                box.Background = brush;
                var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = color, BlurRadius = 26, ShadowDepth = 0, Opacity = 0.75 };
                box.Effect = glow;
                double peak = fx.Id == LightEffect.Fixed ? 1 : Math.Max(0.3, fx.Intensity / 100.0);
                box.Opacity = peak;
                if (fx.Id == LightEffect.Breathing)
                {
                    var pulse = new DoubleAnimation(peak, 0.12, TimeSpan.FromMilliseconds(Math.Max(300, fx.Period / 2)))
                    {
                        AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
                        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                    };
                    box.BeginAnimation(OpacityProperty, pulse);
                }
                else if (fx.Id == LightEffect.Cycling)
                {
                    var walk = new ColorAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(Math.Max(500, fx.Period)), RepeatBehavior = RepeatBehavior.Forever };
                    for (int i = 0; i <= 6; i++)
                        walk.KeyFrames.Add(new LinearColorKeyFrame(FromHue((i * 60) % 360), KeyTime.FromPercent(i / 6.0)));
                    brush.BeginAnimation(SolidColorBrush.ColorProperty, walk);
                    glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.ColorProperty, walk);
                }
            }
            else
            {
                box.SetResourceReference(Border.BackgroundProperty, "Surface2");
                box.Child = Brushed(new TextBlock
                {
                    Text = fx.Id == LightEffect.Off ? (Lang.En ? "Off" : "已关闭") : fx.Id == LightEffect.Unset ? Lang.T("设备默认") : Lang.T("其他灯效"),
                    FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }, TextBlock.ForegroundProperty, "Muted");
            }
        }
    }
}
