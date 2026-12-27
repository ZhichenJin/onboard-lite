using System;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

namespace OnboardLite
{
    static class ProfileFile
    {
        // Only transfer known fields. Never include the unit ID, directory or sector number.
        static string Header(MouseDevice d)
        {
            if (string.IsNullOrWhiteSpace(d.Name) || d.Name.IndexOf("receiver", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidDataException();
            return string.Join("|", "OBL1", d.Name, d.Format, d.ButtonCount, d.LightFeature, d.SectorSize);
        }

        static int Lights(MouseDevice d)
        {
            return d.LightFeature == 0x8071 ? 45 : d.LightFeature == 0x8070 ? 22 : 0;
        }

        static void Validate(MouseDevice d, Profile p)
        {
            var stages = p.Dpis;
            if (!d.RatesMs.Contains(p.RateMs) || stages.Count == 0 ||
                stages.Any(v => d.Snap(v) != v) || p.DefaultIndex >= stages.Count ||
                (p.ShiftIndex != 255 && p.ShiftIndex >= stages.Count) ||
                !Enumerable.Range(0, Math.Min(d.ButtonCount, 16)).Any(i => p.GetButton(i).SequenceEqual(Actions.LeftClick)))
                throw new InvalidDataException();
        }

        public static byte[] Encode(MouseDevice d, Profile p)
        {
            Validate(d, p);
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Header(d));
                w.Write(p.Raw, 0, 13);
                w.Write(p.Raw, 0x20, 128);
                w.Write(p.Raw, 0xA0, 48 + Lights(d));
                w.Write((ushort)0);
                var bytes = stream.ToArray();
                Crc.Seal(bytes);
                return bytes;
            }
        }

        public static byte[] Decode(MouseDevice d, Profile target, byte[] bytes, out bool skipped)
        {
            skipped = false;
            if (bytes.Length < 190 || bytes.Length > 4096 || !Crc.Valid(bytes)) throw new InvalidDataException();
            using (var stream = new MemoryStream(bytes))
            using (var r = new BinaryReader(stream))
            {
                if (r.ReadString() != Header(d) || stream.Length - stream.Position != 191 + Lights(d))
                    throw new InvalidDataException();
                var copy = new Profile { Raw = (byte[])target.Raw.Clone() };
                r.Read(copy.Raw, 0, 13);
                for (int i = 0; i < 32; i++)
                {
                    var b = r.ReadBytes(4);
                    if (i % 16 >= d.ButtonCount) continue;
                    if (b[0] == 0x80 || b[0] == 0x90 || b.All(x => x == 255))
                        copy.SetButton(i, b);
                    else if (!copy.GetButton(i).SequenceEqual(b)) skipped = true;
                }
                r.Read(copy.Raw, 0xA0, 48 + Lights(d));
                Validate(d, copy);
                return copy.Raw;
            }
        }
    }

    sealed partial class MainWindow
    {
        void TransferProfile(Session session, Profile p, bool import)
        {
            if (session != cur || session.Busy) return;
            FileDialog dialog = import ? (FileDialog)new OpenFileDialog() :
                new SaveFileDialog { FileName = "Profile-" + p.Sector + ".obl" };
            dialog.Filter = "Onboard Lite (*.obl)|*.obl";
            dialog.DefaultExt = ".obl";
            try
            {
                if (dialog.ShowDialog(this) != true || session != cur || session.Busy || !session.Profiles.Contains(p)) return;
                if (!import)
                {
                    File.WriteAllBytes(dialog.FileName, ProfileFile.Encode(session.Dev, p));
                    Toast(Lang.En ? "Profile exported" : "配置已导出", false);
                    return;
                }
                bool skipped;
                byte[] next;
                using (var r = new BinaryReader(File.OpenRead(dialog.FileName)))
                    next = ProfileFile.Decode(session.Dev, p, r.ReadBytes(4097), out skipped);
                var message = (Lang.En ? "Replace edits in profile " : "替换此配置的当前内容及未保存的修改？槽位 ") +
                    p.Sector + " · " + session.Title(p) + "\n" +
                    (Lang.En ? "Review before saving to the device." : "导入后可检查或撤销，保存到设备后才生效。");
                if (skipped) message += Lang.En ? "\nMacro or unknown bindings will keep their target values." : "\n宏或未知按键映射将保留目标配置的原值。";
                if (MessageBox.Show(this, message, "Onboard Lite", MessageBoxButton.OKCancel,
                    MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK ||
                    session != cur || session.Busy || !session.Profiles.Contains(p)) return;
                p.Raw = next;
                session.Selected = session.Profiles.IndexOf(p);
                RenderSection(false);
                UpdateSaveBar();
                Toast(Lang.En ? "Profile imported" : "配置已导入", false);
            }
            catch (Exception ex)
            {
                Toast(ex is InvalidDataException || ex is EndOfStreamException ?
                    (Lang.En ? "Invalid profile or incompatible mouse settings" : "配置无效、型号不匹配或鼠标不支持这些设置") : ex.Message, true);
            }
        }
    }
}
