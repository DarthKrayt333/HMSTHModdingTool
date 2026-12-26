using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace HMSTHModdingTool.ArrowsFix
{
    // Naming screen arrows / pages (USA SLUS_202.51), ported from SLUS_202.51_OLD_02.
    // 5 code regions (SHA-1 verified, original or patched) + 1 store word that must hold the original sb v1.
    // The game's own USA code starts the screen on page 2 (English). The early-labels region draws
    // refresh + labels once at the end of state 1, so the screen opens with the final labels, no visible flip.
    public static class ArrowsFix
    {
        private const uint BASE_VA = 0x100000;
        private const int HDR = 0x80;

        // 0x1E8D94: original "sb v1,0(v0)" (page = 2). Old ArrowsFix versions changed it to "sb zero".
        private const uint STORE_VA = 0x1E8D94;
        private const uint STORE_ORIG = 0xA0430000;
        private const uint STORE_LEGACY = 0xA0400000;
        private const int STORE_OFF = (int)(STORE_VA - BASE_VA) + HDR;

        private sealed class Region
        {
            public uint Va;
            public string Name;
            public string OldSha;
            public string NewSha;
            public uint[] Words;

            public Region(uint va, string name, string oldSha, string newSha, string words)
            {
                Va = va; Name = name; OldSha = oldSha; NewSha = newSha;
                Words = Parse(words);
            }

            // SHA-1 values are computed from the word lists (old words = verified original game code).
            public Region(uint va, string name, string oldWords, string newWords)
            {
                Va = va; Name = name;
                Words = Parse(newWords);
                byte[] o = ToBytes(Parse(oldWords));
                byte[] n = ToBytes(Words);
                OldSha = Sha(o, 0, o.Length);
                NewSha = Sha(n, 0, n.Length);
            }

            public int Len { get { return Words.Length * 4; } }
            public int Off { get { return (int)(Va - BASE_VA) + HDR; } }
        }

        private static readonly Region[] REGIONS = new Region[]
        {
            new Region(0x10AC90, "arrows code block A (106 words)",
                "12ada02fbbe907d9179313db2f69c374fbcba661",
                "f2243125d422f3ec313d5473afca6841eb4eff8c",
                "27BDFFF0 7FBF0000 0C07A4EC 00000000 0C042B30 00000000 7BBF0000 27BD0010 " +
                "03E00008 00000000 00000000 00000000 27BDFFF0 7FBF0000 70002628 24050004 " +
                "0C04B85C 00000000 10400013 00000000 24040002 0C0863A8 00000000 24040001 " +
                "0C07A884 00000000 8F838B14 A0620000 0C07A730 00000000 24040001 8F838B14 " +
                "A0640008 2404001E 8F838B14 A0640009 10000041 00000000 70002628 24050008 " +
                "0C04B85C 00000000 10400013 00000000 24040002 0C0863A8 00000000 2404FFFF " +
                "0C07A884 00000000 8F838B14 A0620000 0C07A730 00000000 24040002 8F838B14 " +
                "A0640008 2404001E 8F838B14 A0640009 10000029 00000000 8F838B14 90630008 " +
                "306400FF 24030001 14830007 00000000 70002628 24050004 0C04B848 00000000 " +
                "1440000D 00000000 8F838B14 90630008 306400FF 24030002 14830015 00000000 " +
                "70002628 24050008 0C04B848 00000000 1040000F 00000000 8F848B14 80830009 " +
                "2463FFFF A0830009 00031E3C 00031E3F 00031E3C 00031E3F 1C600007 00000000 " +
                "8F838B14 A0600008 10000003 00000000 8F838B14 A0600008 7BBF0000 27BD0010 " +
                "03E00008 00000000"),
            new Region(0x10B8A0, "arrows code block B (108 words)",
                "ad15f944ddd4fdf4b84453940887015cd5453f8d",
                "4924ee105b654aab236be0b874a55f713e5b0550",
                "27BDFFD0 7FBF0020 7FB20010 7FB10000 305100FF 24040001 0C07A884 00000000 " +
                "0002963C 0012963F 0012163C 0002163F 00021080 2442000D 0002143C 0002143F " +
                "0002843C 0010843F 322300FF 24020001 10620007 00000000 8F828B14 90420008 " +
                "304300FF 24020001 1462000B 00000000 8F828B14 8C420018 24440168 0C07782C " +
                "00000000 26020001 0002843C 0010843F 10000006 00000000 8F828B14 8C420018 " +
                "24440144 0C07782C 00000000 8F848B14 00101C3C 00031C3F 000310C0 00431021 " +
                "00021880 8C820018 00432021 0C07782C 00000000 2404FFFF 0C07A884 00000000 " +
                "0002963C 0012963F 0012163C 0002163F 00021080 2442000F 0002143C 0002143F " +
                "0002843C 0010843F 322300FF 24020002 10620007 00000000 8F828B14 90420008 " +
                "304300FF 24020002 1462000B 00000000 26020001 0002843C 0010843F 8F828B14 " +
                "8C420018 244401B0 0C07782C 00000000 10000006 00000000 8F828B14 8C420018 " +
                "2444018C 0C07782C 00000000 8F848B14 00101C3C 00031C3F 000310C0 00431021 " +
                "00021880 8C820018 00432021 0C07782C 00000000 322300FF 7BB10000 7BB20010 " +
                "7BBF0020 27BD0030 03E00008 00608025"),
            new Region(0x1E9300, "call hook A (jal 0x10AC90)",
                "91d8b87f22ed0b2e9d5a549f130a5291d3bba92a",
                "e2026070d4ca761dfbc2239833c7c7867c15101d",
                "0C042B24"),
            new Region(0x1E9854, "call hook B (jal 0x10B8A0)",
                "4b6982d0a87af37c0074258d0f06291b94117efe",
                "bdb724a0fc0a2f5b7adaeb71deda460b2eb6f1e8",
                "0C042E28"),
            // State-1 tail: refresh tab, draw labels once (Block B, v0=0), set state 2, return.
            // old: li a0,2 ; jal 0x1E9F90-set-state ; nop ; lq ra ; addiu sp ; jr ra ; nop ; nop ; nop
            new Region(0x1E910C, "early labels (state 1 tail, 9 words)",
                "24040002 0C07A7E4 00000000 7BBF0000 27BD0010 03E00008 00000000 00000000 00000000",
                "0C07A730 00000000 0C042E28 00001021 0C07A7E4 24040002 7BBF0000 03E00008 27BD0010")
        };

        // regions + the store word
        private static int Total { get { return REGIONS.Length + 1; } }

        private enum St { Original, Patched, Other }

        // ---------- helpers ----------
        private static uint[] Parse(string words)
        {
            string[] t = words.Split(new char[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            uint[] w = new uint[t.Length];
            for (int i = 0; i < t.Length; i++) w[i] = Convert.ToUInt32(t[i], 16);
            return w;
        }

        private static byte[] ToBytes(uint[] w)
        {
            byte[] b = new byte[w.Length * 4];
            for (int i = 0; i < w.Length; i++) Put(b, i * 4, w[i]);
            return b;
        }

        private static string Sha(byte[] d, int off, int len)
        {
            using (SHA1 s = SHA1.Create())
            {
                byte[] h = s.ComputeHash(d, off, len);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static void Put(byte[] d, int off, uint v)
        {
            d[off] = (byte)(v & 0xFF);
            d[off + 1] = (byte)((v >> 8) & 0xFF);
            d[off + 2] = (byte)((v >> 16) & 0xFF);
            d[off + 3] = (byte)((v >> 24) & 0xFF);
        }

        private static uint Get(byte[] d, int off)
        {
            return (uint)d[off] | ((uint)d[off + 1] << 8) | ((uint)d[off + 2] << 16) | ((uint)d[off + 3] << 24);
        }

        private static void Msg(ConsoleColor c, string s)
        {
            Console.ForegroundColor = c;
            Console.WriteLine(s);
            Console.ResetColor();
        }

        private static byte[] Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("File not found: " + path);
            byte[] d = File.ReadAllBytes(path);
            if (d.Length < 0x1000 || d[0] != 0x7F || d[1] != (byte)'E' || d[2] != (byte)'L' || d[3] != (byte)'F')
                throw new InvalidDataException("Not an ELF file. This command patches the SLUS_202.51 ELF only (no ISO/BIN).");
            foreach (Region r in REGIONS)
                if (r.Off + r.Len > d.Length)
                    throw new InvalidDataException("ELF too small for region " + r.Name);
            if (STORE_OFF + 4 > d.Length)
                throw new InvalidDataException("ELF too small for the store word.");
            return d;
        }

        private static void SelfTest()
        {
            foreach (Region r in REGIONS)
            {
                byte[] b = ToBytes(r.Words);
                if (Sha(b, 0, b.Length) != r.NewSha)
                    throw new InvalidDataException("Internal table error in region " + r.Name + " (embedded words do not match their SHA-1).");
            }
        }

        private static St Status(byte[] d, Region r, out string sha)
        {
            sha = Sha(d, r.Off, r.Len);
            if (sha == r.OldSha) return St.Original;
            if (sha == r.NewSha) return St.Patched;
            return St.Other;
        }

        private static void Count(byte[] d, bool print, out int orig, out int patched, out int other)
        {
            orig = 0; patched = 0; other = 0;
            foreach (Region r in REGIONS)
            {
                string sha;
                St s = Status(d, r, out sha);
                string tag;
                ConsoleColor col;
                if (s == St.Original) { orig++; tag = "original"; col = ConsoleColor.Gray; }
                else if (s == St.Patched) { patched++; tag = "patched"; col = ConsoleColor.Green; }
                else { other++; tag = "MISMATCH (SHA-1 " + sha + ")"; col = ConsoleColor.Red; }
                if (print)
                    Msg(col, "  0x" + r.Va.ToString("X6") + "  " + r.Name + ": " + tag);
            }
            // store word: must be the original sb v1 (page 2 from the first frame)
            uint sw = Get(d, STORE_OFF);
            string st; ConsoleColor sc;
            if (sw == STORE_ORIG) { patched++; st = "sb v1 (original, page 2 from the start): OK"; sc = ConsoleColor.Green; }
            else if (sw == STORE_LEGACY) { orig++; st = "old arrows tweak (sb zero), will be restored to sb v1"; sc = ConsoleColor.Gray; }
            else { other++; st = "MISMATCH (word " + sw.ToString("X8") + ")"; sc = ConsoleColor.Red; }
            if (print)
                Msg(sc, "  0x" + STORE_VA.ToString("X6") + "  store word: " + st);
        }

        // ---------- public API ----------
        public static void PrintHelp()
        {
            Console.WriteLine("Naming screen arrows / pages (USA SLUS_202.51)");
            Console.WriteLine("  fixarrows  ELF [--nobackup]   apply (5 verified regions + store word)");
            Console.WriteLine("  aarrows    ELF                analyze, nothing is written");
            Console.WriteLine("  varrows    ELF                verify the patch is present");
            Console.WriteLine("  rarrows    ELF [ORIGINAL]     restore from ORIGINAL (default: ELF.arrows.bak)");
        }

        public static bool Analyze(string path)
        {
            Console.WriteLine("====================================");
            Console.WriteLine("  Naming Arrows - Analyze");
            Console.WriteLine("====================================");
            byte[] d = Load(path);
            SelfTest();
            int o, p, x;
            Count(d, true, out o, out p, out x);
            Console.WriteLine("  " + o + " original, " + p + " patched, " + x + " mismatch (of " + Total + " items)");
            if (x > 0) { Msg(ConsoleColor.Red, "  Unknown code in a region: Apply would refuse."); return false; }
            if (p == Total) Msg(ConsoleColor.Green, "  Arrows patch is already applied.");
            return true;
        }

        public static bool Apply(string path, bool createBackup)
        {
            Console.WriteLine("====================================");
            Console.WriteLine("  Naming Arrows - Apply");
            Console.WriteLine("====================================");
            byte[] d = Load(path);
            SelfTest();
            int o, p, x;
            Count(d, true, out o, out p, out x);
            if (x > 0)
            {
                Msg(ConsoleColor.Red, "  ABORT: " + x + " item(s) hold code that is neither the original nor the arrows patch. Nothing written.");
                return false;
            }
            if (p == Total)
            {
                Msg(ConsoleColor.Green, "  Already applied, nothing to do.");
                return true;
            }
            if (createBackup)
            {
                string bak = path + ".arrows.bak";
                if (File.Exists(bak)) Msg(ConsoleColor.DarkYellow, "  [..] Backup already exists, kept: " + bak);
                else { File.Copy(path, bak); Msg(ConsoleColor.Green, "  [OK] Backup: " + bak); }
            }
            foreach (Region r in REGIONS)
                for (int i = 0; i < r.Words.Length; i++)
                    Put(d, r.Off + i * 4, r.Words[i]);
            Put(d, STORE_OFF, STORE_ORIG);
            File.WriteAllBytes(path, d);

            byte[] chk = Load(path);
            int o2, p2, x2;
            Count(chk, false, out o2, out p2, out x2);
            if (p2 != Total)
            {
                Msg(ConsoleColor.Red, "  ERROR: verification after writing failed.");
                return false;
            }
            Msg(ConsoleColor.Green, "  [OK] Arrows patch applied: " + (Total - p) + " item(s) written, " + p + " already present.");
            Console.WriteLine("  SHA-1 " + Sha(chk, 0, chk.Length));
            return true;
        }

        public static bool Verify(string path)
        {
            Console.WriteLine("====================================");
            Console.WriteLine("  Naming Arrows - Verify");
            Console.WriteLine("====================================");
            byte[] d = Load(path);
            int o, p, x;
            Count(d, true, out o, out p, out x);
            bool ok = (p == Total);
            if (ok) Msg(ConsoleColor.Green, "  OK: all " + Total + " items carry the arrows patch.");
            else Msg(ConsoleColor.Red, "  NOT fully applied: " + p + " of " + Total + " items patched.");
            return ok;
        }

        public static bool Restore(string path, string sourcePath)
        {
            Console.WriteLine("====================================");
            Console.WriteLine("  Naming Arrows - Restore");
            Console.WriteLine("====================================");
            if (string.IsNullOrEmpty(sourcePath)) sourcePath = path + ".arrows.bak";
            if (!File.Exists(sourcePath))
            {
                Msg(ConsoleColor.Red, "  ERROR: no source file for the original bytes: " + sourcePath);
                Console.WriteLine("  Give the original ELF: rarrows ELF ORIGINAL_ELF");
                return false;
            }
            byte[] d = Load(path);
            byte[] src = Load(sourcePath);
            int bad = 0;
            foreach (Region r in REGIONS)
            {
                string sha = Sha(src, r.Off, r.Len);
                if (sha != r.OldSha)
                {
                    bad++;
                    Msg(ConsoleColor.Red, "  " + r.Name + ": source file does not hold the original bytes (SHA-1 " + sha + ")");
                }
            }
            if (Get(src, STORE_OFF) != STORE_ORIG)
            {
                bad++;
                Msg(ConsoleColor.Red, "  store word 0x" + STORE_VA.ToString("X6") + ": source file does not hold the original sb v1");
            }
            if (bad > 0)
            {
                Msg(ConsoleColor.Red, "  ABORT: source is not an unpatched original in " + bad + " item(s). Nothing written.");
                return false;
            }
            foreach (Region r in REGIONS)
                Buffer.BlockCopy(src, r.Off, d, r.Off, r.Len);
            Buffer.BlockCopy(src, STORE_OFF, d, STORE_OFF, 4);
            File.WriteAllBytes(path, d);
            Msg(ConsoleColor.Green, "  [OK] Arrows patch removed (" + Total + " items restored from " + Path.GetFileName(sourcePath) + ").");
            byte[] chk = File.ReadAllBytes(path);
            Console.WriteLine("  SHA-1 " + Sha(chk, 0, chk.Length));
            return true;
        }
    }
}
