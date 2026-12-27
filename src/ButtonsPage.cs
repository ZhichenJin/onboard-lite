using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OnboardLite
{
    sealed partial class MainWindow
    {
        // ---------- 按键 ----------

        FrameworkElement ButtonsSection()
        {
            var s = cur;
            var p = s.Current;
            var list = new StackPanel();
            int n = Math.Min(s.Dev.ButtonCount, Profile.MaxButtons);
            building = true;
            for (int i = 0; i < n; i++)
            {
                int index = i;
                if (i > 0) list.Children.Add(Divider());
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
                row.Children.Add(Badge((i + 1).ToString()));
                var label = new TextBlock { Text = i < ButtonNamesZh.Length ? (Lang.En ? ButtonNamesEn : ButtonNamesZh)[i] : Lang.T("按键 ") + (i + 1), Style = St("Body"), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(label, 1);
                row.Children.Add(label);
                var combo = new ComboBox();
                FillActions(combo, p.GetButton(i));
                combo.SelectionChanged += (o, e) => OnActionPicked(combo, index);
                Grid.SetColumn(combo, 2);
                row.Children.Add(combo);
                list.Children.Add(row);
            }
            building = false;
            var stack = new StackPanel();
            stack.Children.Add(Card(null, null, null, list));
            stack.Children.Add(Txt(Lang.T("每个配置至少要保留一个“左键”。键盘按键支持组合键，例如 Ctrl + C。"), "Hint", new Thickness(4, 0, 0, 0)));
            return stack;
        }

        void FillActions(ComboBox combo, byte[] current)
        {
            ComboBoxItem selected = null;
            if (Actions.Find(current) == null)
            {
                selected = new ComboBoxItem { Content = Actions.Describe(current), Tag = current };
                combo.Items.Add(selected);
            }
            string group = null;
            foreach (var a in Actions.Catalog)
            {
                if (a.Group != group) combo.Items.Add(new ComboBoxItem { Content = Lang.T(a.Group), IsEnabled = false, FontSize = 11.5 });
                group = a.Group;
                var item = new ComboBoxItem { Content = Lang.T(a.Label), Tag = a.Code };
                if (selected == null && a.Code.SequenceEqual(current)) selected = item;
                combo.Items.Add(item);
            }
            combo.Items.Add(new ComboBoxItem { Content = Lang.T("键盘按键…"), Tag = "key" });
            combo.SelectedItem = selected;
        }

        void OnActionPicked(ComboBox combo, int index)
        {
            if (building) return;
            var item = combo.SelectedItem as ComboBoxItem;
            var s = cur;
            var p = s == null ? null : s.Current;
            if (item == null || p == null) return;
            bool viaKey = item.Tag as string == "key";
            var code = viaKey ? KeyCapture.Ask(this) : item.Tag as byte[];
            if (code == null) { Dispatcher.BeginInvoke(new Action(() => RenderSection(false))); return; }

            // Never leave a profile without a primary click.
            bool keepsLeft = Enumerable.Range(0, Math.Min(s.Dev.ButtonCount, Profile.MaxButtons))
                .Any(i => (i == index ? code : p.GetButton(i)).SequenceEqual(Actions.LeftClick));
            if (!keepsLeft)
            {
                Toast(Lang.T("每个配置至少要有一个按键保留为“左键”"), true);
                Dispatcher.BeginInvoke(new Action(() => RenderSection(false)));
                return;
            }
            p.SetButton(index, code);
            Changed();
            if (viaKey) Dispatcher.BeginInvoke(new Action(() => RenderSection(false)));
        }
    }
}
