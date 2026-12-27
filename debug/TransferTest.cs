using System;
using System.Linq;
using System.IO;
using System.Runtime.Serialization;

namespace OnboardLite
{
    static class TransferTest
    {
        static void Reject(MouseDevice d, Profile p, byte[] file)
        {
            bool ignored;
            try { ProfileFile.Decode(d, p, file, out ignored); }
            catch (InvalidDataException) { return; }
            throw new Exception("Invalid file accepted");
        }

        static void Main()
        {
            var d = (MouseDevice)FormatterServices.GetUninitializedObject(typeof(MouseDevice));
            d.Name = "G604";
            d.Format = 4;
            d.ButtonCount = 15;
            d.SectorSize = 256;
            d.RatesMs = new[] { 1, 2, 4, 8 };
            d.DpiList = new[] { 800, 1600 };
            foreach (int feature in new[] { 0, 0x8070, 0x8071 })
            {
                d.LightFeature = feature;
                var p = new Profile { Raw = new byte[256], RateMs = 2, Name = "游戏" };
                p.SetDpis(d.DpiList);
                p.DefaultIndex = 1;
                p.SetButton(0, Actions.LeftClick);
                p.SetButton(17, Actions.KeyCode(2, 4));
                p.SetButton(2, new byte[] { 0, 2, 3, 4 });
                p.Raw[208] = 3;
                p.Raw[252] = 9;
                var target = new Profile { Raw = new byte[256], AngleSnapping = true };
                target.SetButton(2, Actions.KeyCode(0, 5));
                var bytes = ProfileFile.Encode(d, p);
                bool skipped;
                var q = new Profile { Raw = ProfileFile.Decode(d, target, bytes, out skipped) };
                if (!skipped || !q.AngleSnapping || q.Name != p.Name || q.RateMs != 2 ||
                    !q.Dpis.SequenceEqual(p.Dpis) || q.DefaultIndex != 1 || target.Name != "" ||
                    !q.GetButton(17).SequenceEqual(p.GetButton(17)) || !q.GetButton(2).SequenceEqual(target.GetButton(2)) ||
                    q.Raw[208] != (feature == 0 ? 0 : 3) || q.Raw[252] != (feature == 0x8071 ? 9 : 0))
                    throw new Exception("Round trip failed");
                d.Name = "G502";
                Reject(d, target, bytes);
                d.Name = "G604";
                Reject(d, target, bytes.Take(10).ToArray());
                bytes[30] ^= 1;
                Reject(d, target, bytes);
                Array.Clear(bytes, bytes.Length - 2 - (feature == 0 ? 0 : feature == 0x8071 ? 45 : 22) - 48 - 128, 128);
                Crc.Seal(bytes);
                Reject(d, target, bytes);
            }
            Console.WriteLine("Profile transfer OK");
        }
    }
}
