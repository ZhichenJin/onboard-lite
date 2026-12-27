using System;
using System.IO;
using System.Linq;

namespace OnboardLite
{
    static class ProfileValidator
    {
        public static bool Binding(byte[] b)
        {
            if (b.All(v => v == 255) || Actions.Find(b) != null) return true;
            if (b[0] == 0x90) return b[1] < 18 && b[1] != 13 && b[2] == 0 && b[3] == 0;
            if (b[0] != 0x80) return false;
            if (b[1] == 2) return Keys.KnownUsage(b[3]) || (b[2] != 0 && b[3] == 0);
            int mask = b[2] * 256 + b[3];
            return b[1] == 1 && mask != 0 && (mask & (mask - 1)) == 0;
        }

        public static void Core(MouseDevice d, Profile p)
        {
            if (!d.Editable || p.Raw.Length != d.SectorSize) throw new InvalidDataException();
            var stages = p.Dpis;
            if (!d.RatesMs.Contains(p.RateMs) || stages.Count == 0 ||
                stages.Any(v => d.Snap(v) != v) || p.DefaultIndex >= stages.Count ||
                (p.ShiftIndex != 255 && p.ShiftIndex >= stages.Count) ||
                !Enumerable.Range(0, Math.Min(d.ButtonCount, Profile.MaxButtons))
                    .Any(i => p.GetButton(i).SequenceEqual(Actions.LeftClick)))
                throw new InvalidDataException(Lang.En ? "Check DPI, rate and left click." : "请检查 DPI 档位、回报率和左键。");
        }

        // Preserve opaque device fields, but never introduce unsupported bindings or effects.
        public static void Changes(MouseDevice d, Profile p, byte[] baseline, byte[] factory = null)
        {
            Core(d, p);
            var rom = factory == null ? null : new Profile { Raw = factory };
            var old = new Profile { Raw = baseline };
            for (int i = 0; i < 32; i++)
            {
                byte[] b = p.GetButton(i);
                if (!old.GetButton(i).SequenceEqual(b) && (rom == null || !rom.GetButton(i).SequenceEqual(b)) && !Binding(b)) throw new InvalidDataException();
            }
            int slots = d.LightFeature == 0x8071 ? 4 : d.LightFeature == 0x8070 ? 2 : 0;
            for (int i = 0; i < slots; i++)
            {
                int at = 0xD0 + i * LightEffect.Size;
                var b = p.Raw.Skip(at).Take(LightEffect.Size).ToArray();
                if (b.SequenceEqual(baseline.Skip(at).Take(b.Length)) || b.All(v => v == 255) ||
                    (factory != null && b.SequenceEqual(factory.Skip(at).Take(b.Length)))) continue;
                var fx = LightEffect.Read(b, 0);
                if (!fx.Known) throw new InvalidDataException();
                if (fx.HasSpeed &&
                    (fx.Period < 1000 || fx.Period > 20000)) throw new InvalidDataException();
                if (!fx.Bytes(false).SequenceEqual(b)) throw new InvalidDataException();
            }
            if (slots == 4 && p.Raw[252] != baseline[252] && (factory == null || p.Raw[252] != factory[252]) && p.Raw[252] != 0 && p.Raw[252] != 255)
                throw new InvalidDataException();
        }
    }
}
