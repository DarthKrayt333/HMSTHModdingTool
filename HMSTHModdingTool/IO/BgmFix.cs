using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

namespace HMSTHModdingTool.BgmRestart
{
    // No 5 AM auto-sleep + BGM fix (71 words).
    //  - 0x161CF4 = 10000038 : removes the 5 AM auto-sleep
    //  - hook 0x161B64 -> cave 0x161CFC (37 words): day music
    //    restarts at 6:00 (no track load at 6:00)
    //  - hook 0x219CC4 -> cave 0x161D90 (18 words): at scene load
    //    builds the daytime music layout
    //  - 1 AM reload: block at 0x25C000 (13 words), entered from
    //    the 6 AM cave at 0x161D1C. At 1:00 it reloads the area's
    //    music with the final date (after a season/year rollover
    //    the loaded scene still holds the old tracks), so 6:00
    //    only restarts and never loads from disc.
    public static class BgmFix
    {
        const uint HOOK_6AM = 0x00161B64;
        const uint HOOK_6AM_OLD = 0x938289DC;
        const uint HOOK_6AM_NEW = 0x0C05873F;
        const uint NOSLEEP = 0x00161CF4;
        const uint NOSLEEP_OLD = 0x14620038;
        const uint NOSLEEP_NEW = 0x10000038;
        const uint HOOK_PRE = 0x00219CC4;
        const uint HOOK_PRE_OLD = 0x97A30036;
        const uint HOOK_PRE_NEW = 0x08058764;
        const uint CAVE = 0x00161CFC;
        const int CAVE_6AM_WORDS = 37;
        const uint XBLOCK = 0x0025C000;

        // words that must stay as they are
        static readonly uint[,] GUARDS = new uint[,]
        {
            { 0x00161B68, 0x304200FF },
            { 0x00219CC8, 0x3063FFFF },
            { 0x00219CCC, 0x3C010086 },
            { 0x00219A60, 0x27BDFFB0 }
        };

        // original game words from 0x161CFC (55)
        static readonly uint[] CAVE_OLD = new uint[]
        {
            0x97828860, 0x3043FFFF, 0x24020013, 0x14620019,
            0x00000000, 0x24040026, 0x0C0863F0, 0x00000000,
            0x24040028, 0x0C0863F0, 0x00000000, 0x24040029,
            0x0C0863F0, 0x00000000, 0x2404002A, 0x0C0863F0,
            0x00000000, 0x2404002B, 0x0C0863F0, 0x00000000,
            0x2404002D, 0x0C0863F0, 0x00000000, 0x2404002E,
            0x0C0863F0, 0x00000000, 0x2404002F, 0x0C0863F0,
            0x00000000, 0x70002628, 0x0C049994, 0x00000000,
            0x70002628, 0x0C0499A8, 0x00000000, 0x3C010086,
            0x9022A2F5, 0xA3828990, 0x3C010086, 0x9022A2F4,
            0xA3828991, 0x9782885C, 0x34420001, 0xA782885C,
            0x24040014, 0x0C0579DC, 0x00000000, 0xA7808860,
            0x0C0584C4, 0x00000000, 0x2404001E, 0x0C059CCC,
            0x00000000, 0x0C0869E0, 0x00000000
        };

        // 37-word 6 AM cave + 18-word preload (starts at 0x161D90)
        // index 8 = j 0x25C000, 9 = nop, 25 = nop (reload moved to 1 AM)
        static readonly uint[] CAVE_NEW = new uint[]
        {
            0x27BDFFC0, 0xFFBF0000, 0xFFA40008, 0xFFA50010,
            0xFFA60018, 0xFFA70020, 0x3C010086, 0x9022A2F5,
            0x08097000, 0x00000000, 0x8C22F3AC, 0x30420001,
            0x14400010, 0x8C22F3CC, 0x30420001, 0x10400009,
            0x24040002, 0x00002821, 0x0C04BD10, 0x2406001E,
            0x3C010086, 0x8C23F3CC, 0x2402FFFE, 0x00621024,
            0xAC22F3CC, 0x00000000, 0x93848B94, 0x0C086900,
            0x00000000, 0xDFBF0000, 0xDFA40008, 0xDFA50010,
            0xDFA60018, 0xDFA70020, 0x938289DC, 0x03E00008,
            0x27BD0040,
            0x1220000F, 0x97A40034, 0x3C010086, 0x8C23F3A0,
            0x1083000B, 0x8C22F3AC, 0x8C23F3CC, 0x00431025,
            0x14400007, 0x24050001, 0x0C0864E4, 0x24060004,
            0x97A4003A, 0x24050002, 0x0C0864E4, 0x24060001,
            0x08086732, 0x97A30036
        };

        // words of the earlier 58-word build that changed (upgrade path)
        static uint Mid(int i, uint n)
        {
            if (i == 8) return 0x24030006;
            if (i == 9) return 0x14430013;
            if (i == 25) return 0x0C086698;
            return n;
        }

        // 1 AM block at 0x25C000 (originally zero)
        static readonly uint[] XB_NEW = new uint[]
        {
            0x24030001, 0x10430007, 0x24030006, 0x10430003,
            0x00000000, 0x0805875C, 0x00000000, 0x08058749,
            0x00000000, 0x0C086698, 0x93848B94, 0x0805875C,
            0x00000000
        };

        class W
        {
            public uint A, O, M, N;
            public string Tag;
            public W(uint a, uint o, uint m, uint n, string t)
            { A = a; O = o; M = m; N = n; Tag = t; }
        }

        static List<W> Words()
        {
            var l = new List<W>();
            // block first, hooks last
            for (int i = 0; i < XB_NEW.Length; i++)
                l.Add(new W(XBLOCK + (uint)(4 * i), 0, 0,
                    XB_NEW[i], "cave 1am"));
            for (int i = 0; i < CAVE_NEW.Length; i++)
                l.Add(new W(CAVE + (uint)(4 * i), CAVE_OLD[i],
                    Mid(i, CAVE_NEW[i]), CAVE_NEW[i],
                    i < CAVE_6AM_WORDS ? "cave 6am" : "cave preload"));
            l.Add(new W(HOOK_PRE, HOOK_PRE_OLD, HOOK_PRE_OLD,
                HOOK_PRE_NEW, "hook preload"));
            l.Add(new W(HOOK_6AM, HOOK_6AM_OLD, HOOK_6AM_OLD,
                HOOK_6AM_NEW, "hook 6am"));
            l.Add(new W(NOSLEEP, NOSLEEP_OLD, NOSLEEP_OLD,
                NOSLEEP_NEW, "no5am"));
            return l;
        }

        static void Say(ConsoleColor c, string s)
        {
            Console.ForegroundColor = c;
            Console.WriteLine(s);
            Console.ResetColor();
        }

        static void Head(string title)
        {
            Console.WriteLine();
            Say(ConsoleColor.Cyan, "====================================");
            Say(ConsoleColor.Cyan, "  No 5 AM Sleep + BGM Fix - " + title);
            Say(ConsoleColor.Cyan, "====================================");
            Console.WriteLine();
        }

        // ---------------- disc layout ----------------
        class Disc
        {
            public int Sec = 2048;
            public int DOff = 0;
            public long P(long lba, long off)
            {
                return (lba + off / 2048) * Sec + DOff + off % 2048;
            }
            public byte[] Read(byte[] d, long lba, long off, int len)
            {
                byte[] r = new byte[len];
                int pos = 0;
                while (pos < len)
                {
                    int n = (int)Math.Min(len - pos, 2048 - (off + pos) % 2048);
                    long p = P(lba, off + pos);
                    if (p + n > d.Length) return null;
                    Array.Copy(d, p, r, pos, n);
                    pos += n;
                }
                return r;
            }
            public void Write(string path, byte[] mem, long lba,
                long off, byte[] data)
            {
                using (var fs = new FileStream(path, FileMode.Open,
                    FileAccess.Write, FileShare.None))
                {
                    int pos = 0;
                    while (pos < data.Length)
                    {
                        int n = (int)Math.Min(data.Length - pos,
                            2048 - (off + pos) % 2048);
                        long p = P(lba, off + pos);
                        fs.Seek(p, SeekOrigin.Begin);
                        fs.Write(data, pos, n);
                        if (p + n <= mem.Length)
                            Array.Copy(data, pos, mem, p, n);
                        pos += n;
                    }
                }
            }
        }

        static bool IsElf(byte[] b)
        {
            return b != null && b.Length >= 4 && b[0] == 0x7F &&
                b[1] == 0x45 && b[2] == 0x4C && b[3] == 0x46;
        }

        static Disc DetectDisc(byte[] d)
        {
            int[,] t = { { 2048, 0 }, { 2352, 24 }, { 2352, 16 } };
            for (int i = 0; i < 3; i++)
            {
                int pos = 16 * t[i, 0] + t[i, 1] + 1;
                if (pos + 5 <= d.Length && d[pos] == 'C' &&
                    d[pos + 1] == 'D' && d[pos + 2] == '0' &&
                    d[pos + 3] == '0' && d[pos + 4] == '1')
                {
                    var r = new Disc();
                    r.Sec = t[i, 0];
                    r.DOff = t[i, 1];
                    return r;
                }
            }
            if (d.Length >= 12 && d[0] == 0 && d[11] == 0)
            {
                bool ok = true;
                for (int i = 1; i < 11; i++)
                    if (d[i] != 0xFF) ok = false;
                if (ok)
                {
                    var r = new Disc();
                    r.Sec = 2352;
                    r.DOff = 24;
                    return r;
                }
            }
            return new Disc();
        }

        static long FindSlus(byte[] d, Disc fm)
        {
            byte[] pvd = fm.Read(d, 16, 0, 2048);
            if (pvd != null && pvd[0] == 1 && pvd[1] == 'C' &&
                pvd[2] == 'D' && pvd[3] == '0' && pvd[4] == '0' &&
                pvd[5] == '1')
            {
                uint rl = BitConverter.ToUInt32(pvd, 158);
                uint rs = BitConverter.ToUInt32(pvd, 166);
                int n = (int)((rs + 2047) / 2048);
                byte[] root = new byte[n * 2048];
                bool good = true;
                for (int i = 0; i < n; i++)
                {
                    byte[] s = fm.Read(d, rl + i, 0, 2048);
                    if (s == null) { good = false; break; }
                    Array.Copy(s, 0, root, i * 2048, 2048);
                }
                int limit = Math.Min(root.Length, (int)rs);
                int off = 0;
                while (good && off < limit)
                {
                    int len = root[off];
                    if (len == 0)
                    {
                        off = (off / 2048 + 1) * 2048;
                        continue;
                    }
                    if (off + len > limit) break;
                    if (len >= 33)
                    {
                        int nl = root[off + 32];
                        if (nl > 0 && 33 + nl <= len)
                        {
                            string nm = Encoding.ASCII.GetString(
                                root, off + 33, nl);
                            int sc = nm.IndexOf(';');
                            if (sc >= 0) nm = nm.Substring(0, sc);
                            nm = nm.ToUpper();
                            if (nm.Contains("SLUS_202.51") ||
                                nm.Contains("SLUS_20251") ||
                                nm.Contains("SLUS-20251"))
                                return BitConverter.ToUInt32(root, off + 2);
                        }
                    }
                    off += len;
                }
            }
            long total = d.Length / fm.Sec;
            for (long lba = 0; lba < total; lba++)
            {
                long p = lba * fm.Sec + fm.DOff;
                if (p + 32 > d.Length) break;
                if (d[p] == 0x7F && d[p + 1] == 0x45 &&
                    d[p + 2] == 0x4C && d[p + 3] == 0x46)
                {
                    ushort m = BitConverter.ToUInt16(d, (int)p + 0x12);
                    uint e = BitConverter.ToUInt32(d, (int)p + 0x18);
                    if (m == 8 && e >= 0x100000 && e <= 0x200000)
                        return lba;
                }
            }
            return -1;
        }

        // ---------------- target file ----------------
        class Target
        {
            public string FilePath;
            public byte[] Data;
            public bool IsDisc;
            public Disc D;
            public long Lba;
            public List<long[]> Seg = new List<long[]>();

            public bool Load(string path, out string msg)
            {
                FilePath = path;
                Data = File.ReadAllBytes(path);
                byte[] h;
                if (IsElf(Data))
                {
                    IsDisc = false;
                    h = Data;
                    msg = "ELF file detected";
                }
                else
                {
                    IsDisc = true;
                    D = DetectDisc(Data);
                    Lba = FindSlus(Data, D);
                    if (Lba < 0)
                    {
                        msg = "SLUS_202.51 not found in disc image";
                        return false;
                    }
                    h = D.Read(Data, Lba, 0, 4096);
                    if (!IsElf(h))
                    {
                        msg = "SLUS at LBA " + Lba + " is not an ELF";
                        return false;
                    }
                    msg = "Disc image (sector " + D.Sec +
                        "), SLUS at LBA " + Lba;
                }
                uint phoff = BitConverter.ToUInt32(h, 0x1C);
                int phsz = BitConverter.ToUInt16(h, 0x2A);
                int phn = BitConverter.ToUInt16(h, 0x2C);
                for (int i = 0; i < phn; i++)
                {
                    int s = (int)phoff + i * phsz;
                    if (s + 32 > h.Length) break;
                    if (BitConverter.ToUInt32(h, s) != 1) continue;
                    Seg.Add(new long[] {
                        BitConverter.ToUInt32(h, s + 4),
                        BitConverter.ToUInt32(h, s + 8),
                        BitConverter.ToUInt32(h, s + 16) });
                }
                if (Seg.Count == 0)
                {
                    msg = "no loadable ELF segments";
                    return false;
                }
                return true;
            }

            long ElfOff(uint va)
            {
                foreach (var s in Seg)
                    if (va >= s[1] && va < s[1] + s[2])
                        return s[0] + (va - s[1]);
                return -1;
            }

            public bool Rd(uint va, out uint v)
            {
                v = 0;
                long o = ElfOff(va);
                if (o < 0) return false;
                byte[] b;
                if (IsDisc)
                    b = D.Read(Data, Lba, o, 4);
                else
                {
                    if (o + 4 > Data.Length) return false;
                    b = new byte[4];
                    Array.Copy(Data, o, b, 0, 4);
                }
                if (b == null) return false;
                v = BitConverter.ToUInt32(b, 0);
                return true;
            }

            public void Wr(uint va, uint v)
            {
                long o = ElfOff(va);
                if (o < 0)
                    throw new Exception("0x" + va.ToString("X8") +
                        " not mapped to file");
                byte[] b = BitConverter.GetBytes(v);
                if (IsDisc)
                    D.Write(FilePath, Data, Lba, o, b);
                else
                {
                    using (var fs = new FileStream(FilePath,
                        FileMode.Open, FileAccess.Write, FileShare.None))
                    {
                        fs.Seek(o, SeekOrigin.Begin);
                        fs.Write(b, 0, 4);
                    }
                    Array.Copy(b, 0, Data, o, 4);
                }
            }
        }

        // todo = original or older build, done = patched, bad = other
        static void Classify(Target t, List<W> todo,
            out int done, List<string> bad)
        {
            done = 0;
            for (int i = 0; i < GUARDS.GetLength(0); i++)
            {
                uint ga = GUARDS[i, 0], gv = GUARDS[i, 1];
                uint g;
                if (!t.Rd(ga, out g))
                    bad.Add("0x" + ga.ToString("X8") +
                        " (guard): not readable");
                else if (g != gv)
                    bad.Add("0x" + ga.ToString("X8") +
                        " (guard): found 0x" + g.ToString("X8") +
                        ", expected 0x" + gv.ToString("X8"));
            }
            foreach (var w in Words())
            {
                uint v;
                if (!t.Rd(w.A, out v))
                {
                    bad.Add("0x" + w.A.ToString("X8") + ": not readable");
                    continue;
                }
                if (v == w.N) done++;
                else if (v == w.O || v == w.M) todo.Add(w);
                else
                    bad.Add("0x" + w.A.ToString("X8") + " (" + w.Tag +
                        "): found 0x" + v.ToString("X8") +
                        ", expected 0x" + w.O.ToString("X8") +
                        " or 0x" + w.N.ToString("X8"));
            }
        }

        static void ShowBad(List<string> bad)
        {
            for (int i = 0; i < bad.Count && i < 8; i++)
                Console.WriteLine("         " + bad[i]);
            if (bad.Count > 8) Console.WriteLine("         ...");
            Console.WriteLine("         (an older test build of this" +
                " fix in the file also shows up here: start from the" +
                " original SLUS)");
        }

        static Target Open(string path)
        {
            if (!File.Exists(path))
            {
                TextOut.PrintError("File not found: " + path);
                return null;
            }
            var t = new Target();
            string msg;
            if (!t.Load(path, out msg))
            {
                Say(ConsoleColor.Yellow, "  " + msg);
                return null;
            }
            Say(ConsoleColor.Green, "  " + msg);
            Console.WriteLine();
            return t;
        }

        // ---------------- public API ----------------
        public static void Analyze(string filePath)
        {
            Head("Analyze");
            Target t = Open(filePath);
            if (t == null) return;
            var todo = new List<W>();
            var bad = new List<string>();
            int done;
            Classify(t, todo, out done, bad);
            Console.WriteLine("  words total      : " + Words().Count);
            Console.WriteLine("  already patched  : " + done);
            Console.WriteLine("  to patch         : " + todo.Count);
            Console.WriteLine("  mismatch         : " + bad.Count);
            if (bad.Count > 0)
            {
                Say(ConsoleColor.Red,
                    "  This is not the expected SLUS_202.51 code:");
                ShowBad(bad);
            }
            else
                Say(ConsoleColor.Green, "  [OK] Safe to apply.");
        }

        public static void Apply(string filePath, bool createBackup = true)
        {
            Head("Apply");
            Target t = Open(filePath);
            if (t == null) return;
            if (createBackup)
            {
                string bk = filePath + ".bgm.bak";
                if (!File.Exists(bk))
                {
                    try
                    {
                        File.Copy(filePath, bk);
                        Say(ConsoleColor.Green,
                            "  [OK] Backup: " + Path.GetFileName(bk));
                    }
                    catch (Exception ex)
                    {
                        Say(ConsoleColor.Yellow,
                            "  [FAIL] Backup failed: " + ex.Message);
                    }
                }
                else
                    Say(ConsoleColor.DarkGray,
                        "  [*] Backup exists: " + Path.GetFileName(bk));
                Console.WriteLine();
            }
            var todo = new List<W>();
            var bad = new List<string>();
            int done;
            Classify(t, todo, out done, bad);
            if (bad.Count > 0)
            {
                Say(ConsoleColor.Red,
                    "  [FAIL] Fix skipped, nothing written.");
                Say(ConsoleColor.Red, "         " + bad.Count +
                    " word(s) do not match the expected" +
                    " SLUS_202.51 code:");
                ShowBad(bad);
                return;
            }
            int written = 0, failed = 0;
            foreach (var w in todo)
            {
                try
                {
                    t.Wr(w.A, w.N);
                    uint v;
                    if (t.Rd(w.A, out v) && v == w.N)
                        written++;
                    else
                    {
                        Say(ConsoleColor.Red, "  [FAIL] 0x" +
                            w.A.ToString("X8") + ": verify failed");
                        failed++;
                    }
                }
                catch (Exception ex)
                {
                    Say(ConsoleColor.Red, "  [ERR] " + ex.Message);
                    failed++;
                }
            }
            Console.WriteLine();
            if (failed == 0)
            {
                Say(ConsoleColor.Green,
                    "  [OK] No 5 AM sleep + BGM fix: " + written +
                    " written, " + done + " already present (of " +
                    Words().Count + " words)");
                Say(ConsoleColor.Cyan,
                    "  5 AM auto-sleep removed (0x161CF4 = 10000038).");
                Say(ConsoleColor.Cyan,
                    "  Music is reloaded at 1 AM, 6 AM only restarts it:" +
                    " no lag, right tracks.");
            }
            else
                Say(ConsoleColor.Yellow, "  Partial: " + written +
                    " written, " + failed + " failed");
        }

        public static void Verify(string filePath)
        {
            Head("Verify");
            Target t = Open(filePath);
            if (t == null) return;
            var todo = new List<W>();
            var bad = new List<string>();
            int done;
            Classify(t, todo, out done, bad);
            int total = Words().Count;
            if (todo.Count == 0 && bad.Count == 0)
                Say(ConsoleColor.Green,
                    "  [OK] No 5 AM sleep + BGM fix: all " + total +
                    " words present");
            else
            {
                Say(ConsoleColor.Red,
                    "  [FAIL] No 5 AM sleep + BGM fix: " + done +
                    " of " + total + " present, " + todo.Count +
                    " missing, " + bad.Count + " mismatch");
                ShowBad(bad);
            }
        }

        public static void Restore(string filePath)
        {
            Head("Restore Backup");
            string bk = filePath + ".bgm.bak";
            if (!File.Exists(bk))
            {
                Say(ConsoleColor.Yellow, "  No backup file found: " + bk);
                return;
            }
            try
            {
                File.Copy(bk, filePath, true);
                Say(ConsoleColor.Green,
                    "  [OK] Restored from " + Path.GetFileName(bk));
            }
            catch (Exception ex)
            {
                Say(ConsoleColor.Red, "  [ERR] Restore failed: " + ex.Message);
            }
        }
    }
}
