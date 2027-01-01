using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace HMSTHModdingTool.Collision
{
    static class BoyCol
    {
        const string ObjName = "BOY_collider.obj";
        const double Scale = 0.01;
        const uint Func = 0x18D850;
        static readonly uint[] Caves = { 0x241300, 0x241200, 0x241100, 0x241380 };

        public static bool IsExtract(string[] args)
        {
            if (args.Length < 4) return false;
            string name = Path.GetFileName(args[2]).ToUpperInvariant();
            return name.StartsWith("BOY_") && name.EndsWith(".RDTB");
        }

        public static bool IsCreate(string[] args)
        {
            return args.Length >= 4 && File.Exists(Path.Combine(args[1], ObjName));
        }

        static int Off(uint va) { return (int)(va - 0x100000 + 0x80); }
        static uint Rd(byte[] d, uint va) { return BitConverter.ToUInt32(d, Off(va)); }
        static void Wr(byte[] d, uint va, uint w) { BitConverter.GetBytes(w).CopyTo(d, Off(va)); }

        static byte[] Load(string slus)
        {
            byte[] d = File.ReadAllBytes(slus);
            if (d.Length < Off(0x241400) || BitConverter.ToUInt32(d, 0) != 0x464C457F ||
                Rd(d, Func) != 0x27BDFDA0)
                throw new InvalidDataException("not a USA SLUS_202.51");
            return d;
        }

        // finds our hook if present, otherwise a safe place for it
        static bool FindHook(byte[] d, out uint hook, out uint cave)
        {
            for (uint a = 0x18D85C; a < 0x18D890; a += 4)
            {
                foreach (uint c in Caves)
                    if (Rd(d, a) == (0x08000000 | (c >> 2)))
                    {
                        hook = a; cave = c;
                        return true;
                    }
                if ((Rd(d, a) & 0xFFE00000) == 0x7FA00000 &&
                    (Rd(d, a + 4) & 0xFFE00000) == 0x7FA00000)
                {
                    hook = a; cave = 0;
                    return false;
                }
            }
            throw new InvalidDataException("no safe hook place, nothing written");
        }

        static string Num(double v)
        {
            string s = v.ToString("F6", CultureInfo.InvariantCulture);
            return v < 0 && s == "0.000000" ? "-" + s : s;
        }

        public static void Extract(string slus, string outFolder)
        {
            byte[] d = Load(slus);
            uint hook, cave;
            float r = 32f;
            if (FindHook(d, out hook, out cave))
            {
                uint bits = (Rd(d, cave + 20) << 16) | (Rd(d, cave + 24) & 0xFFFF);
                r = BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
            }

            Directory.CreateDirectory(outFolder);
            string path = Path.Combine(outFolder, ObjName);
            const int n = 24;
            using (var f = new StreamWriter(path))
            {
                f.WriteLine("o BOY_COLLIDER");
                foreach (double y in new[] { 0.0, 96.0 })
                    for (int i = 0; i < n; i++)
                    {
                        double a = 2 * Math.PI * i / n;
                        f.WriteLine("v " + Num(r * Math.Cos(a) * Scale) + " " +
                                    Num(y * Scale) + " " + Num(r * Math.Sin(a) * Scale));
                    }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    f.WriteLine("f {0} {1} {2} {3}", i + 1, i + n + 1, j + n + 1, j + 1);
                }
            }
            Console.WriteLine("WROTE " + path + "  radius " + r);
        }

        static float ObjRadius(string path)
        {
            var x = new List<double>();
            var z = new List<double>();
            foreach (string line in File.ReadAllLines(path))
            {
                if (!line.StartsWith("v ")) continue;
                string[] p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                x.Add(double.Parse(p[1], CultureInfo.InvariantCulture));
                z.Add(double.Parse(p[3], CultureInfo.InvariantCulture));
            }
            if (x.Count == 0) throw new InvalidDataException("no vertices in " + path);
            x.Sort();
            z.Sort();
            double rx = (x[x.Count - 1] - x[0]) / 2 / Scale;
            double rz = (z[z.Count - 1] - z[0]) / 2 / Scale;
            if (Math.Abs(rx - rz) > 1)
                Console.WriteLine("note: not round, using the average");
            return (float)((rx + rz) / 2);
        }

        public static void Create(string folder, string slus, string outFolder)
        {
            float r = ObjRadius(Path.Combine(folder, ObjName));
            if (!(r >= 4 && r <= 200))
                throw new InvalidDataException("radius " + r + " is outside 4..200");
            uint bits = BitConverter.ToUInt32(BitConverter.GetBytes(r), 0);

            byte[] d = Load(slus);
            uint hook, cave, orig = 0;
            if (FindHook(d, out hook, out cave))
                orig = Rd(d, cave + 32);
            else
            {
                orig = Rd(d, hook);
                foreach (uint c in Caves)
                {
                    bool free = true;
                    for (uint i = 0; i < 64; i += 4)
                        if (Rd(d, c + i) != 0) free = false;
                    if (free) { cave = c; break; }
                }
                if (cave == 0)
                    throw new InvalidDataException("no empty space found, nothing written");
            }

            uint[] code =
            {
                0x3C190043, 0x8F383650, 0x3C014200, 0x17010004, 0x00000000,
                0x3C180000 | (bits >> 16), 0x37180000 | (bits & 0xFFFF), 0xAF383650,
                orig, 0x08000000 | ((hook + 8) >> 2), 0x00000000
            };
            for (int i = 0; i < code.Length; i++) Wr(d, cave + (uint)i * 4, code[i]);
            Wr(d, hook, 0x08000000 | (cave >> 2));

            Directory.CreateDirectory(outFolder);
            string path = Path.Combine(outFolder, Path.GetFileName(slus));
            File.WriteAllBytes(path, d);
            Console.WriteLine("WROTE " + path + "  BOY radius " + r);
        }
    }
}
