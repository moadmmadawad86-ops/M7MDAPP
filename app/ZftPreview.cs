// Read a loose ZFT resource (or the converter's decoded .zft.bin + metadata pair) for the 3D viewer.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Czft
{
    static class ZftPreview
    {
        public static Scene Open(string path)
        {
            byte[] file = File.ReadAllBytes(path), data;
            int virt;
            if (file.Length > 16 && Encoding.ASCII.GetString(file, 0, 4) == "RSC8")
            {
                uint v = BitConverter.ToUInt32(file, 8);
                virt = checked((int)(v & 0xFFFFFFF0));
                if (virt <= 0 || virt >= file.Length - 16) throw new Failure("ملف ZFT تالف أو غير مدعوم");
                data = new byte[file.Length - 16]; Buffer.BlockCopy(file, 16, data, 0, data.Length);
            }
            else
            {
                string meta = path.EndsWith(".zft.bin", StringComparison.OrdinalIgnoreCase)
                    ? path.Substring(0, path.Length - 8) + ".json" : Path.ChangeExtension(path, ".json");
                if (!File.Exists(meta)) throw new Failure("ملف BIN يحتاج ملف JSON المرافق الذي يحتوي على virt و rsc");
                var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(meta, Encoding.UTF8));
                virt = Convert.ToInt32(j["virt"]);
                data = file;
            }
            if (virt <= 0 || virt >= data.Length) throw new Failure("بيانات ملف ZFT غير مكتملة");
            var res = new Res(data, virt);
            int drawable = Zft.Drawable(res);
            if (drawable < 0) throw new Failure("ما لقيت مجسم سيارة داخل ملف ZFT");
            var solids = new List<Solid>();
            var lo = new[] { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity };
            var hi = new[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
            foreach (var g in Zft.Geometries(res, drawable))
            {
                Part part = Part.Read(res, g);
                if (part.Points == null || part.Tris == null || part.Tris.Length == 0) continue;
                for (int i = 0; i < part.Points.Length / 3; i++)
                    for (int a = 0; a < 3; a++) { lo[a] = Math.Min(lo[a], part.Points[i * 3 + a]); hi[a] = Math.Max(hi[a], part.Points[i * 3 + a]); }
                uint hash = Zft.ShaderHash(res, drawable, g.Shader);
                Color color = ColorFor(hash);
                solids.Add(new Solid { Colour = color, P = part.Points, N = Normals.OfFaces(part.Points, part.Tris), T = part.Tris });
            }
            if (solids.Count == 0 || double.IsInfinity(lo[0])) throw new Failure("ما قدرت أقرأ مجسمات ملف ZFT");
            return new Scene { Solids = solids, Lo = lo, Hi = hi, Ground = lo[2] };
        }

        static Color ColorFor(uint hash)
        {
            switch (hash)
            {
                case 0x4aa38282: case 0x476ac73a: return Color.FromArgb(226, 88, 34);
                case 0xfa9cc069: return Color.FromArgb(145, 180, 215, 235);
                case 0x389206d1: return Color.FromArgb(255, 205, 65);
                case 0x03b27476: return Color.FromArgb(215, 220, 228);
                case 0x29648098: return Color.FromArgb(235, 240, 225, 190);
                default: return Color.FromArgb(90, 96, 108);
            }
        }
    }
}
