using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OnboardLite
{
    sealed class BackupStore
    {
        public readonly string Folder;
        readonly MouseDevice device;
        public BackupStore(MouseDevice d, string root)
        {
            device = d;
            string safe = new string(d.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray());
            Folder = Path.Combine(root, safe + "-" + d.UnitId);
        }

        public static BackupStore For(MouseDevice d)
        {
            return new BackupStore(d, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "OnboardLite", "backups"));
        }

        static string FileName(string dir, int sector)
        {
            return Path.Combine(dir, "sector_" + sector.ToString("X4") + ".bin");
        }

        string Layout()
        {
            return string.Join("|", device.Name, device.UnitId, device.Format, device.SectorSize,
                device.ProfileCount, device.ButtonCount, device.LightFeature);
        }

        public string Save(IDictionary<int, byte[]> snapshot)
        {
            string dir = Path.Combine(Folder, DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff") + "-" +
                Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            foreach (var kv in snapshot) File.WriteAllBytes(FileName(dir, kv.Key), kv.Value);
            File.WriteAllText(Path.Combine(dir, "layout.txt"), Layout());
            return dir;
        }

        byte[] Read(string dir, int sector)
        {
            using (var r = new BinaryReader(File.OpenRead(FileName(dir, sector))))
            {
                if (r.BaseStream.Length != device.SectorSize) throw new InvalidDataException();
                return r.ReadBytes(device.SectorSize);
            }
        }

        // Build the entire edit before changing any state. Never replay raw sectors from disk.
        public Action Prepare(Session s, string dir, out int skipped)
        {
            skipped = 0;
            if (s.Dev != device || string.IsNullOrWhiteSpace(device.UnitId) ||
                !string.Equals(Directory.GetParent(dir).FullName, Path.GetFullPath(Folder), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            string layout = Path.Combine(dir, "layout.txt");
            if (File.Exists(layout) && (new FileInfo(layout).Length > 4096 || File.ReadAllText(layout) != Layout()))
                throw new InvalidDataException();
            var source = Read(dir, 0);
            if (!Crc.Valid(source)) throw new InvalidDataException();
            var entries = ProfileDirectory.Entries(source);
            if (entries.Any(x => !s.Profiles.Any(p => p.Sector == x.Key)) ||
                entries.Select(x => x.Key).Distinct().Count() != entries.Count || !entries.Any(x => x.Value))
                throw new InvalidDataException();
            var next = (byte[])s.DirClean.Clone();
            var edits = new Dictionary<Profile, byte[]>();
            foreach (var p in s.Profiles)
            {
                bool enabled = ProfileDirectory.IsEnabled(source, p.Sector);
                if (enabled || ProfileDirectory.IsEnabled(next, p.Sector))
                    ProfileDirectory.SetEnabled(next, p.Sector, enabled);
                var raw = Read(dir, p.Sector);
                if (!Crc.Valid(raw))
                {
                    if (enabled || !(raw.All(v => v == 255) || raw.All(v => v == 0))) throw new InvalidDataException();
                    edits[p] = (byte[])p.Base.Clone();
                    skipped++;
                    continue;
                }
                var backup = new Profile { Raw = raw };
                bool omitted;
                var restored = new Profile { Raw = ProfileFile.Decode(device, new Profile { Raw = p.Base },
                    ProfileFile.Encode(device, backup), out omitted) };
                if (omitted) skipped++;
                restored.AngleSnapping = backup.AngleSnapping;
                edits[p] = restored.Raw;
            }
            return delegate
            {
                s.Dir = next;
                foreach (var edit in edits) edit.Key.Raw = edit.Value;
            };
        }
    }
}
