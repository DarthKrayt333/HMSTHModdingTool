using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

// HMSTH Modding Tool - crouch / jump patch for the USA SLUS_202.51.
// Port of hm_crouch_standalone_usa_final3.py, word for word. Part 1 of 6: registers, assembler, ELF image, ELF growth, layout.
namespace HMSTHModdingTool.Crouch
{
    internal static class Rg
    {
        public const int ZERO = 0, AT = 1, V0 = 2, V1 = 3, A0 = 4, A1 = 5, A2 = 6, A3 = 7,
            T0 = 8, T1 = 9, T2 = 10, T3 = 11, T4 = 12, T5 = 13, T6 = 14, T7 = 15,
            S0 = 16, S1 = 17, S2 = 18, S3 = 19, S4 = 20, S5 = 21, S6 = 22, S7 = 23,
            T8 = 24, T9 = 25, K0 = 26, K1 = 27, GP = 28, SP = 29, FP = 30, RA = 31;
    }

    /// <summary>Tiny MIPS assembler with labels (branches and jumps are resolved in Build).</summary>
    internal sealed class Asm
    {
        private sealed class It { public uint W; public int Kind; public uint Op; public int Rs, Rt, Tg; public string Lab; }
        public readonly int Base;
        private readonly List<It> it = new List<It>();
        private readonly Dictionary<string, int> lab = new Dictionary<string, int>();

        public Asm(int b) { Base = b; }
        public int Count { get { return it.Count; } }
        public int Pc { get { return Base + 4 * it.Count; } }
        public void L(string n) { lab[n] = Pc; }
        public int Lab(string n) { return lab[n]; }
        public void Word(uint x) { it.Add(new It { W = x }); }

        private void I(uint op, int rs, int rt, int imm)
        {
            Word((op << 26) | ((uint)rs << 21) | ((uint)rt << 16) | (uint)(imm & 0xFFFF));
        }
        private void Rr(int rs, int rt, int rd, int sa, uint fn)
        {
            Word(((uint)rs << 21) | ((uint)rt << 16) | ((uint)rd << 11) | ((uint)sa << 6) | fn);
        }

        public void Nop() { Word(0); }
        public void Lui(int rt, int imm) { I(0x0F, 0, rt, imm); }
        public void Ori(int rt, int rs, int imm) { I(0x0D, rs, rt, imm); }
        public void Andi(int rt, int rs, int imm) { I(0x0C, rs, rt, imm); }
        public void Xori(int rt, int rs, int imm) { I(0x0E, rs, rt, imm); }
        public void Addiu(int rt, int rs, int imm) { I(0x09, rs, rt, imm); }
        public void Sltiu(int rt, int rs, int imm) { I(0x0B, rs, rt, imm); }
        public void Sltu(int rd, int rs, int rt) { Rr(rs, rt, rd, 0, 0x2B); }
        public void Addu(int rd, int rs, int rt) { Rr(rs, rt, rd, 0, 0x21); }
        public void Subu(int rd, int rs, int rt) { Rr(rs, rt, rd, 0, 0x23); }
        public void Or(int rd, int rs, int rt) { Rr(rs, rt, rd, 0, 0x25); }
        public void And(int rd, int rs, int rt) { Rr(rs, rt, rd, 0, 0x24); }
        public void Srl(int rd, int rt, int sa) { Rr(0, rt, rd, sa, 0x02); }
        public void Sll(int rd, int rt, int sa) { Rr(0, rt, rd, sa, 0x00); }
        public void Lw(int rt, int off, int rs) { I(0x23, rs, rt, off); }
        public void Sw(int rt, int off, int rs) { I(0x2B, rs, rt, off); }
        public void Sb(int rt, int off, int rs) { I(0x28, rs, rt, off); }
        public void Sh(int rt, int off, int rs) { I(0x29, rs, rt, off); }
        public void Lhu(int rt, int off, int rs) { I(0x25, rs, rt, off); }
        public void Lbu(int rt, int off, int rs) { I(0x24, rs, rt, off); }
        public void Lq(int rt, int off, int rs) { I(0x1E, rs, rt, off); }
        public void Sq(int rt, int off, int rs) { I(0x1F, rs, rt, off); }
        public void Lwc1(int ft, int off, int rs) { I(0x31, rs, ft, off); }
        public void Swc1(int ft, int off, int rs) { I(0x39, rs, ft, off); }
        public void Mtc1(int rt, int fs) { Word(0x44800000u | ((uint)rt << 16) | ((uint)fs << 11)); }
        public void Mfc1(int rt, int fs) { Word(0x44000000u | ((uint)rt << 16) | ((uint)fs << 11)); }
        public void Fop(int fn, int fd, int fs, int ft)
        {
            Word(0x46000000u | ((uint)ft << 16) | ((uint)fs << 11) | ((uint)fd << 6) | (uint)fn);
        }
        public void Jr(int rs) { Rr(rs, 0, 0, 0, 0x08); }
        public void Li(int rt, int v) { Lui(rt, (v >> 16) & 0xFFFF); Ori(rt, rt, v & 0xFFFF); }

        private void Br(uint op, int rs, int rt, string l, int t)
        {
            it.Add(new It { Kind = 1, Op = op, Rs = rs, Rt = rt, Lab = l, Tg = t });
        }
        private void Jp(uint op, string l, int t)
        {
            it.Add(new It { Kind = 2, Op = op, Lab = l, Tg = t });
        }
        public void Beq(int rs, int rt, string l) { Br(4, rs, rt, l, 0); }
        public void Beq(int rs, int rt, int t) { Br(4, rs, rt, null, t); }
        public void Bne(int rs, int rt, string l) { Br(5, rs, rt, l, 0); }
        public void Bne(int rs, int rt, int t) { Br(5, rs, rt, null, t); }
        public void J(string l) { Jp(2, l, 0); }
        public void J(int t) { Jp(2, null, t); }
        public void Jal(string l) { Jp(3, l, 0); }
        public void Jal(int t) { Jp(3, null, t); }

        public uint[] Build()
        {
            var o = new uint[it.Count];
            for (int k = 0; k < it.Count; k++)
            {
                It x = it[k];
                int pc = Base + 4 * k;
                if (x.Kind == 0) { o[k] = x.W; continue; }
                int tg = x.Lab != null ? lab[x.Lab] : x.Tg;
                if (x.Kind == 1)
                {
                    int off = (tg - (pc + 4)) >> 2;
                    if (off < -32768 || off >= 32768) throw new InvalidDataException("INTERNAL: branch out of range at " + pc.ToString("X"));
                    o[k] = (x.Op << 26) | ((uint)x.Rs << 21) | ((uint)x.Rt << 16) | (uint)(off & 0xFFFF);
                }
                else
                {
                    if (tg % 4 != 0) throw new InvalidDataException("INTERNAL: unaligned jump target");
                    o[k] = (x.Op << 26) | (((uint)tg >> 2) & 0x3FFFFFF);
                }
            }
            return o;
        }
    }

    /// <summary>The ELF file in memory (little endian helpers, VA access).</summary>
    internal sealed class Img
    {
        public byte[] D;
        public Img(byte[] d) { D = d; }
        public int Len { get { return D.Length; } }
        public Img Clone() { return new Img((byte[])D.Clone()); }
        public uint U32(int off)
        {
            return (uint)D[off] | ((uint)D[off + 1] << 8) | ((uint)D[off + 2] << 16) | ((uint)D[off + 3] << 24);
        }
        public int U16(int off) { return D[off] | (D[off + 1] << 8); }
        public void P32(int off, uint v)
        {
            D[off] = (byte)v; D[off + 1] = (byte)(v >> 8); D[off + 2] = (byte)(v >> 16); D[off + 3] = (byte)(v >> 24);
        }
        public uint Rd(int va) { return U32(CrouchPatch.Fo(va)); }
        public void Wr(int va, uint v) { P32(CrouchPatch.Fo(va), v); }
        public void Extend(int n) { Array.Resize(ref D, D.Length + n); }
        public void Cut(int newLen) { Array.Resize(ref D, newLen); }
        public string Sha()
        {
            using (var h = SHA1.Create())
            {
                byte[] r = h.ComputeHash(D);
                var sb = new StringBuilder();
                foreach (byte x in r) sb.Append(x.ToString("x2"));
                return sb.ToString();
            }
        }
        public bool RangeZero(int fromOff, int toOff)
        {
            for (int i = fromOff; i < toOff; i++) if (D[i] != 0) return false;
            return true;
        }
    }

    internal static partial class CrouchPatch
    {
        // ---- ELF facts
        public const int ELF_SIZE = 1472560;
        public const string ARROWS_SHA1 = "18e8723d8f5421de7673ca1acdac42ae9453bf06";   // SLUS_202.51_OLD_02
        public const string ORIGINAL_SHA1 = "59c9c0535023bf592bf4203217733899ec818e5b";
        public const int SEG_VA = 0x860000, META = 0x40, PH1 = 0x54;
        public const int HEAP_HI = 0x100060, HEAP_LO = 0x100068, HEAP_ORIG = 0x85F480, CONFLICT_END = 0x862000;
        private static readonly byte[] MAGIC = Encoding.ASCII.GetBytes("HMGROW01");

        // ---- cave layout
        public const int PAD_FLAG = 0x240800, PAD_CODE = 0x240808, ANIM_CAVE = 0x240A00, F_DATA = 0x240B00,
            F_CODE = 0x240B08, DATA = 0x240C00, STUB_DATA = 0x240D00, STUB = 0x240D08, STUB_END = 0x240D90,
            BR_CAVE = 0x240D90, BR_END = 0x240E00, F_CIRC = 0x240B5C,
            LOCK_CODE = 0x240E00, LOCK_END = 0x241000, IDLE_RST = 0x241080, IDLE_HOOK = 0x18D148;
        public const uint IDLE_HOOK_ORIG = 0x97828A04;
        public const int GUARD_LATCH = DATA + 0xD0, GUARD_UPD = 0x241400, GUARD_SET = 0x241450,
            GUARD_EXIT = 0x241490, SCENE_WRAP = 0x2414B0, GUARD_END = 0x241500, GUARD_STUBS = 0x241540,
            LOCK2_CAVE = 0x241600, EXTRA_CODE = 0x241700, MODE4_CODE = 0x241980, MODE4_END = 0x241B00,
            HORSE_CODE = 0x241B00, HORSE_END = 0x241D00;
        public const int ZERO_LO = 0x240800, ZERO_MID = 0x241D00, ZERO_HI = 0x241D00;
        public const int REC = 0x90;
        public const int WRAPPER = 0x139920, BACK = 0x18D858, JUMP_START = 0x19B290,
            MODE4_ORIG_CALL = 0x190880, SCENE_PROC = 0x19F240;
        public const int JHOOK_VA = 0x1A9618, SHOOK_VA = 0x1A97BC;
        public const uint JHOOK_ORIG = 0x0C064220, SHOOK_ORIG = 0x0C067C90;
        public const int SLOT_MASK = 0x480;

        // hooks of the crouch core (VA -> original word)
        public static readonly int[] HOOK_VA = { 0x12E174, 0x123954, 0x18D854 };
        public static readonly uint[] HOOK_ORIG = { 0xAFA40000, 0x7FBF0030, 0x7FBF0090 };
        public static uint HookOrig(int va)
        {
            for (int i = 0; i < HOOK_VA.Length; i++) if (HOOK_VA[i] == va) return HOOK_ORIG[i];
            throw new InvalidDataException("INTERNAL: no hook " + va.ToString("X"));
        }

        // sanity words of the original ELF
        public static readonly int[] SAN_VA = { 0x12E170, 0x12E178, 0x139920, 0x139924, 0x123950, 0x123958,
            0x18D850, 0x18D858, 0x1398FC, 0x18DBCC, 0x18E070, 0x18DBD4, 0x18E078, 0x190880, 0x1A9608 };
        public static readonly uint[] SAN_W = { 0x27BDFFF0, 0xAFA50008, 0x27BDFFE0, 0x7FBF0000, 0x27BDFFB0, 0x7FB20020,
            0x27BDFDA0, 0x7FBE0080, 0x0C04E648, 0x0C04E338, 0x0C04E338, 0x70402628, 0x70402628, 0x27BDFEF0, 0x0C063614 };

        // ---- buttons
        public const uint PAD_RAW0 = 0x26F300, PAD_RAW1 = 0x26F500;
        public static readonly int[] RAW_BASES = { 0x26F300, 0x26F500 };
        public const int DERIVED = 0x26F550;
        public static readonly int[] WORD_ADDRS = { 0x26F538, 0x26F53C, 0x26F540, 0x26F544, 0x26F548, 0x26F54C };
        public const uint WORD_KEEP = 0xFFF00010, WORD_KEEP_PAUSE = 0xFFF00910;

        // ---- helpers
        public static InvalidDataException Abort(string m) { return new InvalidDataException("ABORT: " + m); }
        public static void Say(string s) { Console.WriteLine(s); }
        public static string Sha1Of(byte[] d) { return new Img(d).Sha(); }
        public static int Fo(int va) { return va >= SEG_VA ? ELF_SIZE + va - SEG_VA : va - 0x100000 + 0x80; }
        public static uint Fbits(float x) { return BitConverter.ToUInt32(BitConverter.GetBytes(x), 0); }
        public static float Bitsf(uint w) { return BitConverter.ToSingle(BitConverter.GetBytes(w), 0); }

        // ================================================================ ELF growth (new segment at 0x860000)
        private static uint[][] GPhs(Img b)
        {
            uint phoff = b.U32(0x1C);
            int ent = b.U16(0x2A), num = b.U16(0x2C);
            if (phoff != 0x34 || ent != 32 || num != 2)
                throw Abort(string.Format("program header table {0:X}/{1}/{2}, expected 34/32/2", phoff, ent, num));
            var r = new uint[2][];
            for (int i = 0; i < 2; i++)
            {
                r[i] = new uint[8];
                for (int k = 0; k < 8; k++) r[i][k] = b.U32((int)phoff + 32 * i + 4 * k);
            }
            return r;
        }

        public static int GHeap(Img b)
        {
            uint hi = b.U32(Fo(HEAP_HI)), lo = b.U32(Fo(HEAP_LO));
            int l = (int)(lo & 0xFFFF);
            if ((l & 0x8000) != 0) l -= 0x10000;
            return (int)((hi & 0xFFFF) << 16) + l;
        }

        /// <summary>'bad', 'orig' or 'grown'.</summary>
        public static string GState(Img b)
        {
            if (b.Len < ELF_SIZE) return "bad";
            uint[][] ph = GPhs(b);
            uint[] p0 = ph[0], p1 = ph[1];
            if (!(p0[0] == 1 && p0[1] == 0x80 && p0[2] == 0x100000 && p0[4] == 0x167600 && p0[5] == 0x75F480
                  && p0[6] == 7 && p0[7] == 0x80)) return "bad";
            uint hh = b.U32(Fo(HEAP_HI)), hl = b.U32(Fo(HEAP_LO));
            if (b.Len == ELF_SIZE)
            {
                if (p1[0] == 1 && p1[1] == 0x167680 && p1[2] == HEAP_ORIG && p1[4] == 0 && p1[5] == 0
                    && p1[6] == 6 && p1[7] == 0x10 && hh == 0x3C040086 && hl == 0x2484F480) return "orig";
                return "bad";
            }
            uint n = p1[4];
            if (p1[0] == 1 && p1[1] == ELF_SIZE && p1[2] == SEG_VA && p1[5] == n && p1[6] == 7 && p1[7] == 0x10
                && n >= 0x100 && n % 0x100 == 0 && (long)b.Len == (long)ELF_SIZE + n)
            {
                bool mg = true;
                for (int i = 0; i < 8; i++) if (b.D[ELF_SIZE + i] != MAGIC[i]) mg = false;
                if (mg && b.U32(ELF_SIZE + 8) == n) return "grown";
            }
            return "bad";
        }

        public static string GDescribe(Img b)
        {
            string st = GState(b);
            if (st == "grown")
                return string.Format("grown, new segment {0:X} size {1:X}, heap start {2:X}", SEG_VA, GPhs(b)[1][4], GHeap(b));
            return st;
        }

        /// <summary>Nothing in the old code may refer to the area where the new segment goes.</summary>
        public static void GScanRefs(Img b)
        {
            int n = (0x267600 - 0x100000) / 4;
            var W = new uint[n];
            for (int i = 0; i < n; i++) W[i] = b.U32(0x80 + 4 * i);
            int[] LS = { 0x09, 0x0D, 0x20, 0x21, 0x23, 0x24, 0x25, 0x28, 0x29, 0x2B, 0x31, 0x39, 0x1E, 0x1F, 0x37, 0x3F };
            int known = 0;
            var conflict = new List<string>();
            for (int i = 0; i < n; i++)
            {
                uint w = W[i];
                if ((w >> 26) != 0x0F) continue;
                int imm = (int)(w & 0xFFFF);
                if (imm < 0x85 || imm > 0x1FF) continue;
                int rt = (int)((w >> 16) & 31);
                for (int k = 1; k <= 8; k++)
                {
                    if (i + k >= n) break;
                    uint w2 = W[i + k];
                    int op = (int)(w2 >> 26);
                    if (Array.IndexOf(LS, op) >= 0 && (int)((w2 >> 21) & 31) == rt)
                    {
                        int lo = (int)(w2 & 0xFFFF);
                        int v = (imm << 16) + (op == 0x0D ? lo : (lo >= 0x8000 ? lo - 65536 : lo));
                        int s1 = 0x100000 + 4 * i, s2 = 0x100000 + 4 * (i + k);
                        if (v >= HEAP_ORIG && v < CONFLICT_END)
                        {
                            bool isKnown = ((s1 == 0x10000C && s2 == 0x100014) || (s1 == 0x100060 && s2 == 0x100068)) && v == HEAP_ORIG;
                            if (isKnown) known++;
                            else conflict.Add(string.Format("  lui {0:X6} use {1:X6} -> {2:X8}", s1, s2, v));
                        }
                        break;
                    }
                }
            }
            Say(string.Format("ELF growth: references into {0:X}..{1:X}: boot pairs {2}, others {3}", HEAP_ORIG, CONFLICT_END, known, conflict.Count));
            if (known != 2 || conflict.Count > 0)
            {
                for (int i = 0; i < conflict.Count && i < 20; i++) Say(conflict[i]);
                throw Abort("unexpected references where the new segment goes. Nothing written.");
            }
        }

        public static int GSizeFor(int n) { return (META + n + 0xFF) & ~0xFF; }

        public static void GGrow(Img b, int size)
        {
            if (size % 0x100 != 0 || size < 0x100 || size > 0x2000) throw Abort("segment size must be a multiple of 0x100, 0x100..0x2000");
            if (GState(b) != "orig" || b.Len != ELF_SIZE) throw Abort("not an original-size, ungrown ELF");
            uint[] p0 = GPhs(b)[0];
            var meta = new byte[META];
            Array.Copy(MAGIC, 0, meta, 0, 8);
            new Img(meta).P32(8, (uint)size);
            Array.Copy(b.D, PH1, meta, 12, 32);
            var mi = new Img(meta);
            mi.P32(44, b.U32(Fo(HEAP_HI)));
            mi.P32(48, b.U32(Fo(HEAP_LO)));
            int h = SEG_VA + size;
            b.P32(Fo(HEAP_HI), 0x3C040000u | (uint)(((h + 0x8000) >> 16) & 0xFFFF));
            b.P32(Fo(HEAP_LO), 0x24840000u | (uint)(h & 0xFFFF));
            uint pa = (uint)(SEG_VA + (int)p0[3] - (int)p0[2]);
            uint[] ph = { 1, ELF_SIZE, SEG_VA, pa, (uint)size, (uint)size, 7, 0x10 };
            for (int i = 0; i < 8; i++) b.P32(PH1 + 4 * i, ph[i]);
            b.Extend(size);
            Array.Copy(meta, 0, b.D, ELF_SIZE, META);
        }

        /// <summary>Returns true if a grown segment was removed.</summary>
        public static bool GUngrow(Img b)
        {
            string st = GState(b);
            if (st == "orig") return false;
            if (st != "grown") throw Abort("the ELF is neither original nor grown by this tool");
            var meta = new byte[META];
            Array.Copy(b.D, ELF_SIZE, meta, 0, META);
            if (!b.RangeZero(ELF_SIZE + META, b.Len)) throw Abort("the new segment holds code or data that is not the camera routine.");
            Array.Copy(meta, 12, b.D, PH1, 32);
            var mi = new Img(meta);
            b.P32(Fo(HEAP_HI), mi.U32(44));
            b.P32(Fo(HEAP_LO), mi.U32(48));
            b.Cut(ELF_SIZE);
            if (GState(b) != "orig") throw Abort("restore self-check failed");
            return true;
        }
    }
}
