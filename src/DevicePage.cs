using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace OnboardLite
{
    // Second-level page for one device: left menu (性能 / 按键 / 配置管理 / 设备信息), section content, save bar.
    sealed partial class MainWindow
    {
        static readonly string[] ButtonNamesZh = { "左键", "右键", "中键", "后侧键", "前侧键" };
        static readonly string[] ButtonNamesEn = { "Left", "Right", "Middle", "Back side", "Front side" };

        TextBlock devName, devSub, batteryText, sectionTitle, sectionSub, bannerText, saveText, navFoot, dpiNow;
        Border devGlyph, batteryTrack, banner, saveBar;
        FrameworkElement batteryRow;
        StackPanel profileBar;
        ContentControl sectionHost;
        ScrollViewer sectionScroll;
        Button bannerBtn, btnSave, btnRevert;
        Ellipse saveDot;
        RadioButton navPerf, navLight;
        Border lightPreview;
        DispatcherTimer savedTimer;
        string section = "perf", barMarks = "";
        bool building, justSaved;
        Action bannerAction;

        void InitDevicePage()
        {
            devName = F<TextBlock>(device, "DevName");
            devSub = F<TextBlock>(device, "DevSub");
            batteryText = F<TextBlock>(device, "BatteryText");
            sectionTitle = F<TextBlock>(device, "SectionTitle");
            sectionSub = F<TextBlock>(device, "SectionSub");
            bannerText = F<TextBlock>(device, "BannerText");
            saveText = F<TextBlock>(device, "SaveText");
            navFoot = F<TextBlock>(device, "NavFoot");
            devGlyph = F<Border>(device, "DevGlyph");
            batteryTrack = F<Border>(device, "BatteryTrack");
            banner = F<Border>(device, "Banner");
            saveBar = F<Border>(device, "SaveBar");
            batteryRow = F<FrameworkElement>(device, "BatteryRow");
            profileBar = F<StackPanel>(device, "ProfileBar");
            sectionHost = F<ContentControl>(device, "SectionHost");
            sectionScroll = F<ScrollViewer>(device, "SectionScroll");
            bannerBtn = F<Button>(device, "BannerBtn");
            btnSave = F<Button>(device, "BtnSave");
            btnRevert = F<Button>(device, "BtnRevert");
            saveDot = F<Ellipse>(device, "SaveDot");
            navPerf = F<RadioButton>(device, "NavPerf");
            navLight = F<RadioButton>(device, "NavLight");

            foreach (var name in new[] { "NavPerf", "NavButtons", "NavLight", "NavProfiles", "NavInfo" })
            {
                var rb = F<RadioButton>(device, name);
                rb.Checked += (s, e) =>
                {
                    if (building) return;
                    section = (string)((RadioButton)s).Tag;
                    RenderSection(true);
                };
            }
            btnSave.Click += (s, e) => Save();
            btnRevert.Click += (s, e) => Revert();
            bannerBtn.Click += (s, e) => { if (bannerAction != null) bannerAction(); };
            savedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            savedTimer.Tick += (s, e) => { savedTimer.Stop(); justSaved = false; UpdateSaveBar(); };
        }

        void EnterDevice()
        {
            SetDeviceBusy(cur, false);
            section = "perf";
            justSaved = false;
            building = true;
            navPerf.IsChecked = true;
            navLight.Visibility = cur.Dev.LightFeature != 0 ? Visibility.Visible : Visibility.Collapsed;
            building = false;
            barMarks = "";
            RenderDevCard();
            RenderProfileBar(true);
            RenderBanner();
            RenderSection(true);
            UpdateSaveBar();
        }

        // Redraws everything on the device page, e.g. after a language switch.
        void RefreshDevicePage()
        {
            barMarks = "";
            RenderDevCard();
            RenderProfileBar(true);
            RenderBanner();
            RenderSection(false);
            UpdateSaveBar();
        }

        // ---------- chrome around the sections ----------

        void RenderDevCard()
        {
            var s = cur;
            if (s == null) return;
            devGlyph.Child = Glyph(26, "Accent");
            devName.Text = s.Dev.Name;
            devSub.Text = (s.Dev.Wireless ? Lang.T("无线 · 接收器") : Lang.T("有线 · USB")) + (s.Offline ? Lang.T(" · 休眠中") : "");
            var b = s.Battery;
            batteryRow.Visibility = b != null && b.Percent >= 0 ? Visibility.Visible : Visibility.Collapsed;
            if (b != null && b.Percent >= 0)
            {
                var fill = new Grid();
                fill.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1, b.Percent), GridUnitType.Star) });
                fill.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0, 100 - b.Percent), GridUnitType.Star) });
                fill.Children.Add(Brushed(new Border { CornerRadius = new CornerRadius(3) }, Border.BackgroundProperty, b.Percent <= 15 && !b.Charging ? "Danger" : "Good"));
                batteryTrack.Child = fill;
                batteryText.Text = (b.Charging ? Lang.T("充电中 ") : b.Full ? Lang.T("已充满 ") : "") + b.Percent + "%";
            }
            navFoot.Text = s.Mode == 2 ? Lang.T("主机模式：设置由 G HUB 等软件实时控制") : Lang.T("板载模式：设置保存在设备里，换电脑也生效");
        }

        void RenderBanner()
        {
            var s = cur;
            bannerAction = null;
            bannerBtn.Visibility = Visibility.Collapsed;
            if (s.Mode == 2)
            {
                bannerText.Text = Lang.T("设备处于主机模式，由 G HUB 等软件实时控制，板载配置暂不生效。");
                bannerBtn.Content = Lang.T("切换到板载模式");
                bannerBtn.Visibility = Visibility.Visible;
                bannerAction = SwitchToOnboard;
            }
            else if (s.Offline) bannerText.Text = Lang.T("设备在休眠或信号中断。动一下鼠标唤醒后才能保存。");
            else { banner.Visibility = Visibility.Collapsed; return; }
            banner.Visibility = Visibility.Visible;
        }

        void RenderProfileBar(bool force)
        {
            var s = cur;
            string marks = section + "|" + string.Join(",", s.Profiles.Select((p, i) =>
                (i == s.Selected ? "s" : "") + (s.Enabled(p) ? "e" : "") + (p.Dirty ? "d" : "") + (p.Sector == s.Active ? "a" : "") + s.Title(p)));
            if (!force && marks == barMarks) return;
            barMarks = marks;

            building = true;
            profileBar.Children.Clear();
            profileBar.Children.Add(Txt(Lang.T("配置"), "Hint", new Thickness(0, 0, 4, 0)));
            for (int i = 0; i < s.Profiles.Count; i++)
            {
                var p = s.Profiles[i];
                int index = i;
                bool on = s.Enabled(p), live = p.Sector == s.Active && s.Mode != 2;
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(new TextBlock { Text = (i + 1).ToString(), FontWeight = FontWeights.SemiBold });
                if (live) content.Children.Add(Dot("Good"));
                if (p.Dirty) content.Children.Add(Dot("Amber"));
                var rb = new RadioButton
                {
                    Style = St("Pill"), GroupName = "profile", Content = content, IsChecked = i == s.Selected, Opacity = on ? 1 : 0.5,
                    ToolTip = s.Title(p) + (on ? "" : Lang.T(" · 未启用")) + (live ? Lang.T(" · 正在使用") : "") + (p.Dirty ? Lang.T(" · 有未保存的更改") : "")
                };
                rb.Checked += (o, e) => { if (!building) SelectProfile(index); };
                profileBar.Children.Add(rb);
            }
            building = false;
        }

        Ellipse Dot(string brush)
        {
            return Brushed(new Ellipse { Width = 6, Height = 6, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }, Shape.FillProperty, brush);
        }

        void RenderSection(bool scrollTop)
        {
            var s = cur;
            if (s == null) return;
            bool perProfile = section == "perf" || section == "buttons" || section == "light";
            profileBar.Visibility = perProfile ? Visibility.Visible : Visibility.Collapsed;
            RenderProfileBar(true);
            string editing = Lang.T("正在编辑：") + s.Title(s.Current);
            FrameworkElement content;
            switch (section)
            {
                case "buttons":
                    sectionTitle.Text = Lang.T("按键");
                    sectionSub.Text = Lang.T("为每个按键指定功能 · ") + editing;
                    content = ButtonsSection();
                    break;
                case "light":
                    sectionTitle.Text = Lang.T("灯光");
                    sectionSub.Text = Lang.T("灯光效果与颜色 · ") + editing;
                    content = LightSection();
                    break;
                case "profiles":
                    sectionTitle.Text = Lang.T("配置管理");
                    sectionSub.Text = Lang.T("设备最多保存 ") + s.Profiles.Count + Lang.T(" 套配置，“切换配置”按键会在已启用的配置之间循环");
                    content = ProfilesSection();
                    break;
                case "info":
                    sectionTitle.Text = Lang.T("设备信息");
                    sectionSub.Text = Lang.T("连接、固件与板载内存");
                    content = InfoSection();
                    break;
                default:
                    sectionTitle.Text = Lang.T("性能");
                    sectionSub.Text = Lang.T("DPI、回报率与移动 · ") + editing;
                    content = PerfSection();
                    break;
            }
            sectionHost.Content = content;
            if (scrollTop) sectionScroll.ScrollToTop();
        }

        Border Card(string title, string sub, FrameworkElement right, FrameworkElement body)
        {
            var card = new Border { Style = St("Card"), Margin = new Thickness(0, 0, 0, 16) };
            var sp = new StackPanel();
            if (title != null)
            {
                var head = new DockPanel();
                if (right != null)
                {
                    DockPanel.SetDock(right, Dock.Right);
                    right.VerticalAlignment = VerticalAlignment.Center;
                    head.Children.Add(right);
                }
                var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                titles.Children.Add(new TextBlock { Text = title, Style = St("H2") });
                if (sub != null) titles.Children.Add(Txt(sub, "Hint", new Thickness(0, 5, 16, 0)));
                head.Children.Add(titles);
                sp.Children.Add(head);
            }
            if (body != null)
            {
                if (title != null) body.Margin = new Thickness(0, 18, 0, 0);
                sp.Children.Add(body);
            }
            card.Child = sp;
            return card;
        }

        Border Divider()
        {
            return Brushed(new Border { Height = 1, Margin = new Thickness(0, 12, 0, 12) }, Border.BackgroundProperty, "Line");
        }

        Border Badge(string text)
        {
            var b = Brushed(new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left }, Border.BackgroundProperty, "Surface2");
            b.Child = Brushed(new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, TextBlock.ForegroundProperty, "Muted");
            return b;
        }

        // ---------- editing ----------

        void Changed()
        {
            UpdateSaveBar();
            if (cur != null && (section == "perf" || section == "buttons" || section == "light")) RenderProfileBar(false);
        }

        void UpdateSaveBar()
        {
            var s = cur;
            if (s == null) return;
            if (s.HasChanges)
            {
                justSaved = false;
                var names = s.Profiles.Where(p => p.Dirty).Select(s.Title).ToList();
                if (!Crc.SameBody(s.Dir, s.DirBase)) names.Add(Lang.T("启用状态"));
                saveText.Text = s.Busy ? (Lang.En ? "Communicating with device…" : "正在与设备通信…") : Lang.T("有未保存的更改：") + string.Join(Lang.T("、"), names);
                saveDot.SetResourceReference(Shape.FillProperty, "Amber");
                btnSave.Visibility = btnRevert.Visibility = Visibility.Visible;
                btnSave.IsEnabled = btnRevert.IsEnabled = !s.Busy;
                saveBar.Visibility = Visibility.Visible;
            }
            else if (justSaved)
            {
                saveText.Text = Lang.T("已保存到设备");
                saveDot.SetResourceReference(Shape.FillProperty, "Good");
                btnSave.Visibility = btnRevert.Visibility = Visibility.Collapsed;
                saveBar.Visibility = Visibility.Visible;
            }
            else saveBar.Visibility = Visibility.Collapsed;
        }

        void SelectProfile(int index)
        {
            cur.Selected = index;
            RenderSection(false);
        }

        // Switches the device to the selected profile when it already knows that profile as enabled.
        async void ActivateSelected()
        {
            var s = cur;
            var p = s.Current;
            if (s.Busy || p.Sector == s.Active) return;
            if (!s.CanActivate(p))
            {
                Toast(Lang.T("这个配置还没保存为启用状态，保存后才能切换"), true);
                return;
            }
            SetDeviceBusy(s, true);
            try
            {
                int act = -1, idx = -1;
                await Task.Run(() => { s.Dev.SetActiveSector(p.Sector); act = s.Dev.GetActiveSector(); idx = s.Dev.GetDpiIndex(); });
                s.Active = act;
                s.DpiIndex = idx;
                if (cur != s) return;
                RenderProfileBar(true);
                if (section == "profiles") RenderSection(false);
                UpdateDpiNow();
                Toast(Lang.T("已切换到“") + s.Title(p) + Lang.T("”"));
            }
            catch (Exception ex) { Toast(Lang.T("切换配置失败：") + ex.Message, true); }
            finally { SetDeviceBusy(s, false); }
        }

        void Revert()
        {
            if (cur == null || cur.Busy) return;
            cur.Revert();
            RenderSection(false);
            UpdateSaveBar();
            Toast(Lang.T("已撤销所有未保存的更改"));
        }

        async void FactoryReset(Profile p)
        {
            var s = cur;
            if (s == null || s.Busy) return;
            if (!Confirm(Lang.T("把“") + s.Title(p) + Lang.T("”恢复为设备内置的出厂设置？\nDPI、回报率、按键和名称都会重置，点“保存到设备”后才会写入。"))) return;
            SetDeviceBusy(s, true);
            try
            {
                var rom = await Task.Run(() => s.Dev.ReadFactoryProfile(p.Sector));
                p.Factory = (byte[])rom.Clone();
                p.Raw = rom;
                Toast(Lang.T("已载入出厂设置，保存后生效"));
            }
            catch (Exception ex) { Toast(Lang.T("读取出厂设置失败：") + ex.Message, true); }
            finally { SetDeviceBusy(s, false); }
            if (cur == s) { RenderSection(false); UpdateSaveBar(); }
        }

        async void SwitchToOnboard()
        {
            var s = cur;
            if (s == null || s.Busy) return;
            var p = s.Current;
            SetDeviceBusy(s, true);
            try
            {
                int m = -1, act = -1;
                await Task.Run(() =>
                {
                    s.Dev.SetMode(1);
                    if (p != null && s.CanActivateIgnoringMode(p)) s.Dev.SetActiveSector(p.Sector);
                    m = s.Dev.GetMode();
                    act = s.Dev.GetActiveSector();
                });
                s.Mode = m;
                s.Active = act;
                Toast(Lang.T("已切换到板载模式"));
            }
            catch (Exception ex) { Toast(Lang.T("切换失败：") + ex.Message, true); }
            finally { SetDeviceBusy(s, false); }
            if (cur == s) { RenderDevCard(); RenderBanner(); RenderSection(false); }
        }

        // Serialize multi-command operations, including the interval between a UI click and its continuation.
        void SetDeviceBusy(Session s, bool busy)
        {
            s.Busy = busy;
            if (cur != s) return;
            sectionHost.IsEnabled = profileBar.IsEnabled = btnBack.IsEnabled = bannerBtn.IsEnabled = !busy;
            UpdateSaveBar();
        }

        async void Save()
        {
            var s = cur;
            if (s == null || s.Busy) return;
            btnSave.Focus();   // commits a DPI value still being typed
            if (!s.HasChanges) return;
            SetDeviceBusy(s, true);
            SaveResult result;
            try { result = await Task.Run(() => s.Save()); }
            catch (Exception ex) { result = new SaveResult { Error = ex }; }
            finally { SetDeviceBusy(s, false); }
            if (result.Error != null && IsVisible)
                MessageBox.Show(this, result.Describe(), Lang.En ? "Save interrupted" : "保存未全部完成",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            if (cur != s) return;
            if (result.Error == null)
            {
                justSaved = true;
                savedTimer.Stop();
                savedTimer.Start();
                if (result.BackupDir != null) Toast(Lang.T("已保存。原配置已备份，可在“设备信息”里打开备份文件夹"));
            }
            RenderDevCard();
            RenderSection(false);
            UpdateSaveBar();
        }

        async Task PollCurrent()
        {
            var s = cur;
            if (s == null || s.Busy || !s.Loaded) return;
            var r = await Task.Run(() => s.Poll());
            if (s.Busy) return;
            bool moved = r.Ok && (r.Active != s.Active || r.Mode != s.Mode);
            bool wasOffline = s.Offline;
            s.Apply(r);
            if (cur != s) return;
            RenderDevCard();
            if (moved || wasOffline != s.Offline)
            {
                RenderBanner();
                if (section == "profiles" || section == "info") RenderSection(false);
                else RenderProfileBar(true);
            }
            UpdateDpiNow();
        }
    }
}
