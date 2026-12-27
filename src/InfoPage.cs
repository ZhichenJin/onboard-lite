using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        // ---------- 设备信息 ----------

        FrameworkElement InfoSection()
        {
            var s = cur;
            var d = s.Dev;
            var list = new StackPanel();
            Action<string, string, FrameworkElement> add = (k, v, extra) =>
            {
                if (list.Children.Count > 0) list.Children.Add(Divider());
                var row = new DockPanel();
                if (extra != null) { DockPanel.SetDock(extra, Dock.Right); row.Children.Add(extra); }
                var key = Txt(k, "Hint");
                key.Width = 120;
                key.FontSize = 13.5;
                row.Children.Add(key);
                row.Children.Add(new TextBlock { Text = v, Style = St("Body"), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
                list.Children.Add(row);
            };

            add(Lang.T("名称"), d.Name, null);
            add(Lang.T("连接方式"), d.Wireless ? Lang.T("无线（LIGHTSPEED 接收器）") : Lang.T("有线（USB）"), null);
            if (d.Firmware.Length > 0) add(Lang.T("固件版本"), d.Firmware, null);
            if (d.UnitId.Length > 0) add(Lang.T("序列号"), d.UnitId, null);
            if (s.Battery != null && s.Battery.Percent >= 0)
                add(Lang.T("电量"), s.Battery.Percent + "%" + (s.Battery.Charging ? Lang.T("，充电中") : s.Battery.Full ? Lang.T("，已充满") : ""), null);
            Button toOnboard = null;
            if (s.Mode == 2)
            {
                toOnboard = new Button { Style = St("Ghost"), Content = Lang.T("切换到板载模式") };
                toOnboard.Click += (o, e) => SwitchToOnboard();
            }
            add(Lang.T("工作模式"), s.Mode == 2 ? Lang.T("主机模式（由软件实时控制）") : Lang.T("板载模式（使用设备里保存的配置）"), toOnboard);
            add(Lang.T("板载内存"), Lang.T("格式 ") + d.Format + " · " + d.ProfileCount + Lang.T(" 个配置槽 · 每扇区 ") + d.SectorSize + Lang.T(" 字节"), null);
            add(Lang.T("按键数量"), d.ButtonCount.ToString(), null);
            add(Lang.T("DPI 范围"), d.DpiMin + "–" + d.DpiMax + (d.DpiList == null ? Lang.T("，步进 ") + d.DpiStep : ""), null);
            add(Lang.T("回报率"), string.Join(" / ", d.RatesMs.Select(ms => (1000 / ms).ToString())) + " Hz", null);
            var open = new Button { Style = St("Ghost"), Content = Lang.T("打开文件夹") };
            open.Click += (o, e) => OpenBackups();
            add(Lang.T("备份"), Lang.En ? "A snapshot is saved before every write." : "每次保存前自动备份当前配置。", open);
            var restore = new Button { Style = St("Ghost"), Content = Lang.En ? "Restore…" : "恢复备份…",
                IsEnabled = !string.IsNullOrWhiteSpace(d.UnitId) && s.Loaded };
            restore.Click += (o, e) => RestoreBackup(s);
            add(Lang.En ? "Restore" : "恢复配置", string.IsNullOrWhiteSpace(d.UnitId)
                ? (Lang.En ? "Device ID unavailable." : "无法识别序列号，已禁用恢复。")
                : (Lang.En ? "Select sector_0000.bin in a dated folder." : "在日期文件夹中选择 sector_0000.bin。"), restore);
            return Card(null, null, null, list);
        }

        void RestoreBackup(Session s)
        {
            if (s != cur || s.Busy) return;
            try
            {
                var store = BackupStore.For(s.Dev);
                if (!Directory.Exists(store.Folder))
                {
                    Toast(Lang.En ? "No backups for this mouse." : "这只鼠标还没有备份。", true);
                    return;
                }
                var dialog = new Microsoft.Win32.OpenFileDialog { InitialDirectory = store.Folder,
                    Filter = "Onboard Lite|sector_0000.bin", Title = Lang.En ? "Select a backup" : "选择备份" };
                if (dialog.ShowDialog(this) != true || cur != s || s.Busy) return;
                if (!string.Equals(System.IO.Path.GetFileName(dialog.FileName), "sector_0000.bin", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                var dir = System.IO.Path.GetDirectoryName(dialog.FileName);
                int skipped;
                var apply = store.Prepare(s, dir, out skipped);
                var prompt = (Lang.En ? "Replace unsaved edits with this backup? Review before saving." :
                    "用此备份替换所有未保存的编辑？可先检查或撤销，保存到设备后才生效。") + "\n" + dir;
                if (skipped > 0) prompt += "\n" + (Lang.En ? "Slots with skipped data: " : "跳过空槽或不支持的按键映射，涉及槽位数：") + skipped;
                if (!Confirm(prompt) || cur != s || s.Busy) return;
                apply();
                RenderSection(false);
                UpdateSaveBar();
                Toast(Lang.En ? "Backup loaded for review." : "已载入备份，请核对配置。");
            }
            catch (Exception ex)
            {
                Toast(Lang.En ? "Cannot load backup: " + ex.Message : "无法载入备份：" + ex.Message, true);
            }
        }

        void OpenBackups()
        {
            var dir = BackupStore.For(cur.Dev).Folder;
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { Toast(Lang.T("打不开备份文件夹：") + ex.Message, true); }
        }
    }
}
