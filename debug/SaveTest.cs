using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;

namespace OnboardLite
{
    sealed class SaveTest : ISaveDevice
    {
        int active = 1, failAt = -1, writes, switches;
        readonly System.Collections.Generic.Dictionary<int, byte[]> sectors =
            new System.Collections.Generic.Dictionary<int, byte[]>();

        SaveTest(Session s)
        {
            foreach (var kv in s.Originals) sectors[kv.Key] = (byte[])kv.Value.Clone();
        }

        public byte[] ReadSector(int n) { return sectors[n]; }
        public int GetMode() { return 1; }
        public int GetActiveSector() { return active; }
        public int GetDpiIndex() { return 0; }
        public void SetActiveSector(int n) { switches++; active = n; }
        public void WriteSector(int n, byte[] data)
        {
            writes++;
            if (n == failAt) throw new IOException("Disconnected");
            Crc.Seal(data);
            sectors[n] = (byte[])data.Clone();
        }

        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            Console.WriteLine("OK " + name);
        }

        static Session Example(MouseDevice d)
        {
            var s = new Session(d, "offline") { Loaded = true, Mode = 1, Active = 1, Selected = 2 };
            s.Dir = Enumerable.Repeat((byte)255, d.SectorSize).ToArray();
            for (int i = 1; i <= 3; i++)
            {
                var p = new Profile { Raw = new byte[d.SectorSize], RateMs = 1, Sector = i, Name = "Old" + i };
                p.SetButton(0, Actions.LeftClick);
                p.SetDpis(d.DpiList);
                p.ShiftIndex = 255;
                Crc.Seal(p.Raw);
                p.Base = (byte[])p.Raw.Clone();
                s.Originals[i] = p.Base;
                s.Profiles.Add(p);
                ProfileDirectory.SetEnabled(s.Dir, i, true);
            }
            Crc.Seal(s.Dir);
            s.DirClean = s.DirBase = s.Originals[0] = (byte[])s.Dir.Clone();
            return s;
        }

        public static void Run(MouseDevice d)
        {
            d.UnitId = "TEST";
            d.Firmware = "";
            d.ProfileCount = 3;
            d.DpiMin = 800;
            d.DpiMax = 1600;
            d.DpiStep = 800;
            string root = Path.Combine(Path.GetTempPath(), "OnboardLite-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try { Exercise(d, new BackupStore(d, root)); }
            finally { Directory.Delete(root, true); }
        }

        static void Exercise(MouseDevice d, BackupStore store)
        {
            var s = Example(d);
            var io = new SaveTest(s);
            var p = s.Current;
            p.SetDpis(d.DpiList);
            p.DefaultIndex = 1;
            p.RemoveDpi(0);
            Check(p.ShiftIndex == 255 && p.DefaultIndex == 0 && ProfileFile.Encode(d, p).Length > 0, "Shift sentinel");
            p.SetDpis(d.DpiList);
            p.ShiftIndex = 1;
            p.RemoveDpi(0);
            Check(p.ShiftIndex == 0, "Normal Shift index");
            s.Revert();
            p.Name = "New";
            p.SetButton(1, Actions.KeyCode(2, 0));
            var first = s.Save(io, store);
            Check(first.Error == null && io.switches == 0 && io.active == 1 && io.writes == 1, "Inactive slot stays inactive");
            p.Name = "Later";
            ProfileDirectory.SetEnabled(s.Dir, 1, false);
            var second = s.Save(io, store);
            Check(second.Error == null && io.active == 2 && first.BackupDir != second.BackupDir, "Disabled active slot + separate backups");
            int skipped;
            var apply = store.Prepare(s, second.BackupDir, out skipped);
            Check(p.Name == "Later" && !s.HasChanges, "Restore preview is read only");
            apply();
            Check(p.Name == "New" && s.Enabled(s.Profiles[0]) && s.HasChanges, "Restore latest previous state");
            s.Revert();
            Check(p.Name == "Later" && !s.HasChanges, "Undo restore");
            File.Delete(Path.Combine(first.BackupDir, "layout.txt"));
            store.Prepare(s, first.BackupDir, out skipped)();
            Check(p.Name == "Old3", "Legacy backup");
            s.Revert();
            var file = Path.Combine(first.BackupDir, "sector_0003.bin");
            var bytes = File.ReadAllBytes(file);
            bytes[1] ^= 1;
            File.WriteAllBytes(file, bytes);
            try { store.Prepare(s, first.BackupDir, out skipped); throw new Exception("Bad CRC accepted"); }
            catch (InvalidDataException) { Check(!s.HasChanges, "Corrupt restore is atomic"); }
            d.UnitId = "OTHER";
            try { store.Prepare(s, second.BackupDir, out skipped); throw new Exception("Wrong device accepted"); }
            catch (InvalidDataException) { Check(!s.HasChanges, "Device mismatch"); }
            d.UnitId = "TEST";
            s = Example(d);
            io = new SaveTest(s);
            foreach (var item in s.Profiles) item.Name = "Edited";
            s.Current.ShiftIndex = 254;
            Check(s.Save(io, store).Error != null && io.writes == 0, "Preflight validates last slot before first write");
            s.Current.ShiftIndex = 255;
            s.Current.SetButton(1, new byte[] { 0x90, 255, 0, 0 });
            Check(s.Save(io, store).Error != null && io.writes == 0, "Unsupported action rejected before writing");
            s.Current.SetButton(1, Actions.KeyCode(1, 4));
            io.sectors[1][5] ^= 1;
            Check(s.Save(io, store).Error is IOException && io.writes == 0, "Stale sectors stop the save");
            io.sectors[1][5] ^= 1;
            io.failAt = 2;
            var failure = s.Save(io, store);
            Check(failure.Error is IOException && failure.Verified.SequenceEqual(new[] { 1 }) &&
                failure.InFlight == 2 && failure.Pending.SequenceEqual(new[] { 3 }) &&
                !s.Profiles[0].Dirty && s.Profiles[1].Dirty && failure.Describe().Contains("#2"), "Mid-save disconnect");
            s = Example(d);
            ProfileDirectory.SetEnabled(s.Dir, 3, false);
            io = new SaveTest(s);
            io.failAt = 0;
            Check(s.Save(io, store).InFlight == 0 && s.HasChanges, "Directory disconnect");
            s = Example(d);
            var app = new Application();
            app.Resources = (ResourceDictionary)Program.LoadXaml("theme.xaml");
            Theme.Init();
            Lang.Init();
            var w = new MainWindow();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(MainWindow).GetMethod("OpenDevice", flags).Invoke(w, new object[] { s });
            foreach (string page in new[] { "perf", "light", "buttons", "profiles", "info" })
            {
                typeof(MainWindow).GetField("section", flags).SetValue(w, page);
                typeof(MainWindow).GetMethod("RenderSection", flags).Invoke(w, new object[] { true });
                w.Measure(new Size(1100, 800));
                w.Arrange(new Rect(0, 0, 1100, 800));
                Check(!s.HasChanges, page + " page layout");
            }
        }
    }
}
