using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OnboardLite
{
    sealed partial class MainWindow
    {
        // ---------- 配置管理 ----------

        FrameworkElement ProfilesSection()
        {
            var s = cur;
            var list = new StackPanel();
            for (int i = 0; i < s.Profiles.Count; i++)
            {
                var p = s.Profiles[i];
                int index = i;
                if (i > 0) list.Children.Add(Divider());
                var row = new DockPanel();

                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var enabled = new CheckBox { Style = St("Switch"), Content = Lang.T("启用"), IsChecked = s.Enabled(p), Margin = new Thickness(16, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
                enabled.Click += (o, e) => ToggleEnabled(p, enabled);
                var use = new Button { Style = St("Mini"), Content = Lang.T("使用"), IsEnabled = s.CanActivate(p) && p.Sector != s.Active, ToolTip = Lang.T("让设备立即切换到这个配置") };
                use.Click += (o, e) => { cur.Selected = index; ActivateSelected(); };
                var reset = new Button { Style = St("Mini"), Content = Lang.T("恢复出厂"), ToolTip = Lang.T("载入设备内置的出厂设置（保存后生效）") };
                reset.Click += (o, e) => FactoryReset(p);
                actions.Children.Add(enabled);
                actions.Children.Add(use);
                actions.Children.Add(reset);
                DockPanel.SetDock(actions, Dock.Right);
                row.Children.Add(actions);

                var badge = Badge((i + 1).ToString());
                badge.Margin = new Thickness(0, 0, 16, 0);
                row.Children.Add(badge);

                var nameBox = new Grid { Width = 240, VerticalAlignment = VerticalAlignment.Center };
                var tb = new TextBox { Text = p.Name, MaxLength = Profile.NameChars, ToolTip = Lang.T("配置名称（最多 24 个字符）") };
                var hint = Brushed(new TextBlock { Text = Lang.T("配置 ") + (i + 1), IsHitTestVisible = false, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = p.Name.Length == 0 ? Visibility.Visible : Visibility.Collapsed }, TextBlock.ForegroundProperty, "Faint");
                tb.TextChanged += (o, e) =>
                {
                    hint.Visibility = tb.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                    p.Name = tb.Text;
                    Changed();
                };
                nameBox.Children.Add(tb);
                nameBox.Children.Add(hint);
                row.Children.Add(nameBox);

                var tags = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
                if (p.Sector == s.Active && s.Mode != 2) tags.Children.Add(Pill(Lang.T("正在使用"), "Good", "GoodSoft"));
                if (p.Blank) tags.Children.Add(Pill(Lang.T("空"), "Muted", "Surface2"));
                row.Children.Add(tags);
                list.Children.Add(row);
                var transfer = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(48, 4, 0, 6) };
                var export = new Button { Style = St("Mini"), Content = Lang.En ? "Export…" : "导出…" };
                var import = new Button { Style = St("Mini"), Content = Lang.En ? "Import…" : "导入…" };
                export.Click += (o, e) => TransferProfile(s, p, false);
                import.Click += (o, e) => TransferProfile(s, p, true);
                transfer.Children.Add(export);
                transfer.Children.Add(import);
                list.Children.Add(transfer);
            }
            var stack = new StackPanel();
            stack.Children.Add(Card(null, null, null, list));
            stack.Children.Add(Txt(Lang.T("至少要保留一个启用的配置。改名、启用和恢复出厂都要点“保存到设备”后才会写入。"), "Hint", new Thickness(4, 0, 0, 0)));
            return stack;
        }

        void ToggleEnabled(Profile p, CheckBox box)
        {
            var s = cur;
            bool on = box.IsChecked == true;
            if (!on && s.Profiles.Count(s.Enabled) <= 1)
            {
                box.IsChecked = true;
                Toast(Lang.T("至少要保留一个启用的配置"), true);
                return;
            }
            ProfileDirectory.SetEnabled(s.Dir, p.Sector, on);
            Changed();
        }
    }
}
