using System;
using System.Collections.Generic;
using System.Text;

namespace HMSTHModdingTool.Crouch
{
    // State of the exit fix / jump gate in an ELF.
    // S: none | bad | ready | fixed | gated
    internal sealed class XState
    {
        public string S = "none";
        public string Msg = "";
        public int Rf, Rh;
        public List<int> Sites = new List<int>();
    }

    internal static partial class CrouchPatch
    {
        // ───────────────────────── constants ─────────────────────────
        private const int X_ELF = 1472560;
        private const int X_SEG = 0x860000;
        private const int X_BASE = 0x100;      // segment size of a plain --jump build (camera routine)
        private const int X_BMAP = 0x100;      // 32-byte blocked-tag bitmap
        private const int X_CODE = 0x120;      // gate code
        private const int X_JSTART = 0x19B290; // the game's jump start routine
        private const int X_HSPLIT = 0x241B00; // call sites below = boy, at/above = horse
        private const int X_HOOK = 0x1A9618;   // exit-fix hook (a jal)
        private const int X_FIXOFF = 0xC0;     // exit-fix wrapper offset in the segment
        private const int X_FOOT = X_SEG + X_CODE;
        private const int X_HORSE = X_SEG + X_CODE + 8;
        private const int X_PH = 0x54;         // program header 1

        private static readonly int[] X_TAGS = {
            0xC5, 0xB6, 0xB2, 0x8E, 0x56, 0x59, 0x52, 0x96, 0x54, 0x8B, 0x87, 0x84, 0x80,
            0x7F, 0x7E, 0x64, 0x63, 0x5F, 0x5E, 0x49, 0x48, 0x47, 0x13, 0x0D, 0x0C, 0x09 };

        // ───────────────────────── raw access helpers ─────────────────────────
        private static int XO(int va) { return X_ELF + (va - X_SEG); }   // segment VA -> file offset

        private static uint XGet32(Img b, int off) { return BitConverter.ToUInt32(b.D, off); }

        private static void XPut32(Img b, int off, uint v)
        {
            byte[] t = BitConverter.GetBytes(v);
            Array.Copy(t, 0, b.D, off, 4);
        }

        private static uint XRd(Img b, int va) { return va >= X_SEG ? XGet32(b, XO(va)) : b.Rd(va); }
        private static void XWr(Img b, int va, uint v)
        {
            if (va >= X_SEG) XPut32(b, XO(va), v); else b.Wr(va, v);
        }

        private static uint XJal(int target) { return 0x0C000000u | (uint)((target >> 2) & 0x3FFFFFF); }

        // segment size from the 'HMGROW01' header, or -1
        private static int XSegSize(Img b)
        {
            if (b.Len < X_ELF + 16) return -1;
            byte[] m = Encoding.ASCII.GetBytes("HMGROW01");
            for (int i = 0; i < 8; i++) if (b.D[X_ELF + i] != m[i]) return -1;
            return unchecked((int)XGet32(b, X_ELF + 8));
        }

        private static byte[] XBitmap()
        {
            byte[] m = new byte[32];
            foreach (int t in X_TAGS) m[t >> 3] |= (byte)(1 << (t & 7));
            return m;
        }

        private static uint[] XHeap(int size)
        {
            int h = X_SEG + size;
            return new uint[] {
                0x3C040000u | (uint)(((h + 0x8000) >> 16) & 0xFFFF),
                0x24840000u | (uint)(h & 0xFFFF) };
        }

        private static void XSetLen(Img b, int newLen)
        {
            if (newLen > b.Len) b.Extend(newLen - b.Len);
            else if (newLen < b.Len) b.Cut(newLen);
            if (b.Len != newLen) throw Abort("INTERNAL: resize failed (length " + b.Len + ", wanted " + newLen + ")");
        }

        // changes the grown segment size: program header, header size field, heap words, file length
        private static void XResize(Img b, int oldS, int newS)
        {
            uint[] ph = new uint[8];
            for (int i = 0; i < 8; i++) ph[i] = XGet32(b, X_PH + 4 * i);
            if (ph[0] != 1 || ph[1] != (uint)X_ELF || ph[2] != (uint)X_SEG || ph[4] != (uint)oldS || ph[5] != (uint)oldS)
                throw Abort("program header 1 is not the expected grown layout");
            uint[] ho = XHeap(oldS);
            if (b.Rd(0x100060) != ho[0] || b.Rd(0x100068) != ho[1])
                throw Abort("heap start words are not the expected ones for segment size 0x" + oldS.ToString("X"));
            XSetLen(b, X_ELF + newS);
            XPut32(b, X_PH + 16, (uint)newS);
            XPut32(b, X_PH + 20, (uint)newS);
            XPut32(b, X_ELF + 8, (uint)newS);
            uint[] hn = XHeap(newS);
            b.Wr(0x100060, hn[0]);
            b.Wr(0x100068, hn[1]);
        }

        // ───────────────────────── mini assembler ─────────────────────────
        private static readonly string[] XREGN = {
            "zero","at","v0","v1","a0","a1","a2","a3","t0","t1","t2","t3","t4","t5","t6","t7",
            "s0","s1","s2","s3","s4","s5","s6","s7","t8","t9","k0","k1","gp","sp","fp","ra" };

        private static int XR(string s)
        {
            int i = Array.IndexOf(XREGN, s.Trim().ToLowerInvariant());
            if (i < 0) throw Abort("INTERNAL: assembler: unknown register '" + s + "'");
            return i;
        }

        private static int XF(string s)
        {
            s = s.Trim().ToLowerInvariant();
            int n;
            if (!s.StartsWith("f") || !int.TryParse(s.Substring(1), out n) || n < 0 || n > 31)
                throw Abort("INTERNAL: assembler: unknown FPU register '" + s + "'");
            return n;
        }

        private static long XImm(string s)
        {
            s = s.Trim();
            bool neg = false;
            if (s.StartsWith("-")) { neg = true; s = s.Substring(1); }
            long v;
            if (s.StartsWith("0x") || s.StartsWith("0X")) v = Convert.ToInt64(s.Substring(2), 16);
            else v = long.Parse(s, CultureInfo_Inv());
            return neg ? -v : v;
        }

        private static System.Globalization.CultureInfo CultureInfo_Inv()
        {
            return System.Globalization.CultureInfo.InvariantCulture;
        }

        private static void XMem(string s, out long off, out int baseReg)
        {
            int p = s.IndexOf('(');
            if (p < 0) throw Abort("INTERNAL: assembler: bad memory operand '" + s + "'");
            string o = s.Substring(0, p).Trim();
            off = o.Length == 0 ? 0 : XImm(o);
            baseReg = XR(s.Substring(p + 1).TrimEnd(')', ' '));
        }

        private static int XTarget(string s, Dictionary<string, int> labels)
        {
            int v;
            if (labels.TryGetValue(s.Trim(), out v)) return v;
            return (int)XImm(s);
        }

        private static uint XI(int op, int rs, int rt, long imm)
        {
            return unchecked((uint)((op << 26) | (rs << 21) | (rt << 16) | ((int)imm & 0xFFFF)));
        }

        private static uint XRt(int rs, int rt, int rd, int fn)
        {
            return unchecked((uint)((rs << 21) | (rt << 16) | (rd << 11) | fn));
        }

        private static uint XEnc(string line, int pc, Dictionary<string, int> labels)
        {
            line = line.Trim();
            int sp = line.IndexOf(' ');
            string op = sp < 0 ? line : line.Substring(0, sp);
            string[] a = sp < 0 ? new string[0] : line.Substring(sp + 1).Split(',');
            for (int i = 0; i < a.Length; i++) a[i] = a[i].Trim();
            long off; int bs;
            unchecked
            {
                switch (op)
                {
                    case "nop": return 0;
                    case "addiu": return XI(0x09, XR(a[1]), XR(a[0]), XImm(a[2]));
                    case "ori": return XI(0x0D, XR(a[1]), XR(a[0]), XImm(a[2]));
                    case "andi": return XI(0x0C, XR(a[1]), XR(a[0]), XImm(a[2]));
                    case "lui": return XI(0x0F, 0, XR(a[0]), XImm(a[1]));
                    case "lhu": XMem(a[1], out off, out bs); return XI(0x25, bs, XR(a[0]), off);
                    case "lbu": XMem(a[1], out off, out bs); return XI(0x24, bs, XR(a[0]), off);
                    case "sq": XMem(a[1], out off, out bs); return XI(0x1F, bs, XR(a[0]), off);
                    case "lq": XMem(a[1], out off, out bs); return XI(0x1E, bs, XR(a[0]), off);
                    case "lwc1": XMem(a[1], out off, out bs); return XI(0x31, bs, XF(a[0]), off);
                    case "swc1": XMem(a[1], out off, out bs); return XI(0x39, bs, XF(a[0]), off);
                    case "beq": return XI(0x04, XR(a[0]), XR(a[1]), (XTarget(a[2], labels) - (pc + 4)) >> 2);
                    case "bne": return XI(0x05, XR(a[0]), XR(a[1]), (XTarget(a[2], labels) - (pc + 4)) >> 2);
                    case "j": return 0x08000000u | (uint)((XTarget(a[0], labels) >> 2) & 0x3FFFFFF);
                    case "jal": return 0x0C000000u | (uint)((XTarget(a[0], labels) >> 2) & 0x3FFFFFF);
                    case "jr": return (uint)((XR(a[0]) << 21) | 8);
                    case "addu": return XRt(XR(a[1]), XR(a[2]), XR(a[0]), 0x21);
                    case "subu": return XRt(XR(a[1]), XR(a[2]), XR(a[0]), 0x23);
                    case "slt": return XRt(XR(a[1]), XR(a[2]), XR(a[0]), 0x2A);
                    case "srl": return (uint)((XR(a[1]) << 16) | (XR(a[0]) << 11) | ((int)XImm(a[2]) << 6) | 2);
                    case "srlv": return (uint)((XR(a[2]) << 21) | (XR(a[1]) << 16) | (XR(a[0]) << 11) | 6);
                    case "mtc1": return (uint)(0x44800000 | (XR(a[0]) << 16) | (XF(a[1]) << 11));
                    case "cvt.s.w": return (uint)(0x46800020 | (XF(a[1]) << 11) | (XF(a[0]) << 6));
                    case "add.s": return (uint)(0x46000000 | (XF(a[2]) << 16) | (XF(a[1]) << 11) | (XF(a[0]) << 6));
                    case "mul.s": return (uint)(0x46000002 | (XF(a[2]) << 16) | (XF(a[1]) << 11) | (XF(a[0]) << 6));
                }
            }
            throw Abort("INTERNAL: assembler: unknown instruction '" + op + "'");
        }

        private static void XSelfTest()
        {
            string[][] t = {
                new[] { "sq ra,0x20(sp)", "7FBF0020" }, new[] { "lq s0,0x0(sp)", "7BB00000" },
                new[] { "addiu sp,sp,-0x10", "27BDFFF0" }, new[] { "mtc1 v0,f0", "44820000" },
                new[] { "cvt.s.w f1,f0", "46800060" }, new[] { "lui v0,0x23", "3C020023" },
                new[] { "lbu v0,-0x77BC(gp)", "93828844" }, new[] { "andi v0,v0,0xFF", "304200FF" },
                new[] { "addu v0,v0,v1", "00431021" }, new[] { "jr ra", "03E00008" },
                new[] { "jal 0x14F600", "0C053D80" }, new[] { "lwc1 f3,0x0(v1)", "C4630000" },
                new[] { "swc1 f3,0x0(v0)", "E4430000" } };
            Dictionary<string, int> none = new Dictionary<string, int>();
            foreach (string[] p in t)
            {
                uint w = XEnc(p[0], 0x100000, none);
                if (w.ToString("X8") != p[1])
                    throw Abort("jump gate: assembler self-test failed: '" + p[0] + "' gave " + w.ToString("X8") + ", expected " + p[1]);
            }
            uint bw = XEnc("beq v1,v0,0x13B4BC", 0x13B474, none);
            if (bw != 0x10620011u)
                throw Abort("jump gate: assembler self-test failed: beq gave " + bw.ToString("X8") + ", expected 10620011");
        }

        // The gate: for every cell of a square around the boy (or horse) it asks the game's own
        // collision lookup (0x14F600) for the tag of the cell; a tag in the bitmap = blocked.
        private const string X_SRC = @"
FOOT:
j COMMON
addiu t0,zero,@RF
HORSE:
j COMMON
addiu t0,zero,@RH
COMMON:
addiu sp,sp,-0x90
sq ra,0x20(sp)
sq s0,0x30(sp)
sq s1,0x40(sp)
sq s2,0x50(sp)
sq s3,0x60(sp)
sq s4,0x70(sp)
swc1 f12,0x80(sp)
addu s4,a0,zero
addu s3,t0,zero
lui t1,0x83
lhu a0,0x4058(t1)
ori t2,zero,0xFFFF
beq a0,t2,ALLOW
nop
addiu a1,sp,0
jal 0x124180
nop
subu s1,zero,s3
LZ:
subu s2,zero,s3
LX:
lwc1 f0,0(sp)
mtc1 s2,f1
nop
cvt.s.w f1,f1
lui t3,0x4300
mtc1 t3,f2
nop
mul.s f1,f1,f2
add.s f0,f0,f1
swc1 f0,0x10(sp)
lwc1 f0,4(sp)
swc1 f0,0x14(sp)
lwc1 f0,0xC(sp)
swc1 f0,0x1C(sp)
lwc1 f0,8(sp)
mtc1 s1,f1
nop
cvt.s.w f1,f1
mul.s f1,f1,f2
add.s f0,f0,f1
swc1 f0,0x18(sp)
addiu a0,sp,0x10
jal 0x14F600
nop
andi v0,v0,0xFF
srl t0,v0,3
lui t1,0x86
addu t1,t1,t0
lbu t2,0x100(t1)
andi t3,v0,7
srlv t2,t2,t3
andi t2,t2,1
bne t2,zero,BLOCK
nop
addiu s2,s2,1
slt t4,s3,s2
beq t4,zero,LX
nop
addiu s1,s1,1
slt t4,s3,s1
beq t4,zero,LZ
nop
ALLOW:
lwc1 f12,0x80(sp)
addu a0,s4,zero
lq ra,0x20(sp)
lq s0,0x30(sp)
lq s1,0x40(sp)
lq s2,0x50(sp)
lq s3,0x60(sp)
lq s4,0x70(sp)
j 0x19B290
addiu sp,sp,0x90
BLOCK:
addu v0,zero,zero
lq ra,0x20(sp)
lq s0,0x30(sp)
lq s1,0x40(sp)
lq s2,0x50(sp)
lq s3,0x60(sp)
lq s4,0x70(sp)
jr ra
addiu sp,sp,0x90
";

        internal static uint[] XAssemble(int rf, int rh)
        {
            string src = X_SRC.Replace("@RF", rf.ToString()).Replace("@RH", rh.ToString());
            Dictionary<string, int> labels = new Dictionary<string, int>();
            List<KeyValuePair<int, string>> ins = new List<KeyValuePair<int, string>>();
            int pc = X_SEG + X_CODE;
            foreach (string raw in src.Split('\n'))
            {
                string ln = raw.Trim();
                if (ln.Length == 0) continue;
                if (ln.EndsWith(":")) { labels[ln.Substring(0, ln.Length - 1)] = pc; continue; }
                ins.Add(new KeyValuePair<int, string>(pc, ln));
                pc += 4;
            }
            uint[] w = new uint[ins.Count];
            for (int i = 0; i < w.Length; i++) w[i] = XEnc(ins[i].Value, ins[i].Key, labels);
            return w;
        }

        // ───────────────────────── exit fix ─────────────────────────
        // When a mode-4 action ends, a scene request that was held back is sent now.
        private static uint[] XWordsFix(uint inner)
        {
            return new uint[] {
                0x27BDFFF0, 0x7FBF0000, inner, 0x00000000,
                0x3C090026, 0x952A7750, 0x912B7904, 0x15400005,
                0x912478A8, 0x11600003, 0x912578AC, XJal(0x150460),
                0xA1207904, 0x7BBF0000, 0x03E00008, 0x27BD0010 };
        }

        internal static XState XFixState(Img b)
        {
            XState r = new XState();
            int S = XSegSize(b);
            if (S < X_BASE || b.Len != X_ELF + S)
            {
                r.S = "bad";
                r.Msg = S < 0 ? "no grown segment (the exit fix needs a --jump build)" : "grown segment has an unexpected size";
                return r;
            }
            uint hook = b.Rd(X_HOOK);
            int wrap = X_SEG + X_FIXOFF;
            if (hook == XJal(wrap))
            {
                uint[] cur = new uint[16];
                for (int i = 0; i < 16; i++) cur[i] = XRd(b, wrap + 4 * i);
                uint[] want = XWordsFix(cur[2]);
                for (int i = 0; i < 16; i++)
                    if (cur[i] != want[i]) { r.S = "bad"; r.Msg = "exit-fix wrapper words differ"; return r; }
                r.S = "fixed"; r.Msg = "installed";
                return r;
            }
            if ((hook >> 26) != 3) { r.S = "bad"; r.Msg = "hook word " + hook.ToString("X8") + " at " + X_HOOK.ToString("X6") + " is not a jal"; return r; }
            long t = (long)(hook & 0x3FFFFFF) << 2;
            if (t < 0x240800 || t >= 0x241D00) { r.S = "bad"; r.Msg = "hook jal does not point into the crouch caves"; return r; }
            for (int i = X_ELF + X_FIXOFF; i < X_ELF + X_BASE; i++)
                if (b.D[i] != 0) { r.S = "bad"; r.Msg = "segment bytes 0xC0..0x100 are not empty"; return r; }
            r.S = "ready"; r.Msg = "ready";
            return r;
        }

        private static void XFixApply(Img b)
        {
            uint inner = b.Rd(X_HOOK);
            int wrap = X_SEG + X_FIXOFF;
            uint[] w = XWordsFix(inner);
            for (int i = 0; i < 16; i++) XWr(b, wrap + 4 * i, w[i]);
            b.Wr(X_HOOK, XJal(wrap));
        }

        private static void XFixStrip(Img b)
        {
            int wrap = X_SEG + X_FIXOFF;
            uint inner = XRd(b, wrap + 8);
            b.Wr(X_HOOK, inner);
            for (int i = 0; i < 16; i++) XWr(b, wrap + 4 * i, 0);
        }

        // ───────────────────────── jump gate ─────────────────────────
        private static List<int> XScanJal(Img b, uint word)
        {
            List<int> r = new List<int>();
            for (int a = 0x240800; a < 0x241D00; a += 4) if (b.Rd(a) == word) r.Add(a);
            return r;
        }

        internal static XState XGateState(Img b)
        {
            XState r = new XState();
            int S = XSegSize(b);
            if (S < 0 || b.Len != X_ELF + S) { r.S = "none"; r.Msg = "no grown segment (needs a --jump build)"; return r; }
            if (S < X_BASE) { r.S = "bad"; r.Msg = "grown segment is smaller than 0x100"; return r; }

            if (S == X_BASE)
            {
                List<int> sites = XScanJal(b, XJal(X_JSTART));
                int lo = 0, hi = 0;
                foreach (int s in sites) { if (s < X_HSPLIT) lo++; else hi++; }
                if (sites.Count < 1 || sites.Count > 2 || lo > 1 || hi > 1)
                {
                    r.S = "bad";
                    r.Msg = "found " + sites.Count + " jump-start call sites (expected 1 or 2, at most one for the boy and one for the horse)";
                    return r;
                }
                r.S = "ready"; r.Msg = "ready"; r.Sites = sites;
                return r;
            }

            if (S < X_CODE + 8) { r.S = "bad"; r.Msg = "grown segment too small for the gate"; return r; }
            int rf = (int)(XGet32(b, XO(X_FOOT + 4)) & 0xFFFF);
            int rh = (int)(XGet32(b, XO(X_FOOT + 12)) & 0xFFFF);
            uint[] w = XAssemble(rf, rh);
            if (X_CODE + 4 * w.Length > S) { r.S = "bad"; r.Msg = "gate code does not fit the segment"; return r; }
            for (int i = 0; i < w.Length; i++)
                if (XGet32(b, XO(X_FOOT + 4 * i)) != w[i]) { r.S = "bad"; r.Msg = "gate code differs at word " + i; return r; }
            byte[] bm = XBitmap();
            for (int i = 0; i < 32; i++)
                if (b.D[X_ELF + X_BMAP + i] != bm[i]) { r.S = "bad"; r.Msg = "gate bitmap differs"; return r; }
            List<int> sf = XScanJal(b, XJal(X_FOOT));
            List<int> sh = XScanJal(b, XJal(X_HORSE));
            if (sf.Count > 1 || sh.Count > 1 || sf.Count + sh.Count < 1)
            {
                r.S = "bad"; r.Msg = "gate hook sites: " + sf.Count + " boy, " + sh.Count + " horse"; return r;
            }
            r.S = "gated"; r.Rf = rf; r.Rh = rh;
            r.Msg = "boy radius " + rf + " cells, horse radius " + rh + " cells";
            r.Sites.AddRange(sf); r.Sites.AddRange(sh);
            return r;
        }

        private static void XGateApply(Img b, int rf, int rh, List<int> sites)
        {
            uint[] w = XAssemble(rf, rh);
            int newS = (X_CODE + 4 * w.Length + 0xFF) / 0x100 * 0x100;
            XResize(b, X_BASE, newS);
            byte[] bm = XBitmap();
            Array.Copy(bm, 0, b.D, X_ELF + X_BMAP, 32);
            for (int i = 0; i < w.Length; i++) XPut32(b, XO(X_FOOT + 4 * i), w[i]);
            foreach (int s in sites) b.Wr(s, XJal(s < X_HSPLIT ? X_FOOT : X_HORSE));
        }

        private static void XGateStrip(Img b, XState st)
        {
            int S = XSegSize(b);
            foreach (int s in st.Sites) b.Wr(s, XJal(X_JSTART));
            Array.Clear(b.D, X_ELF + X_BASE, S - X_BASE);
            XResize(b, S, X_BASE);
        }

        // ───────────────────────── entry points for Part 6 ─────────────────────────
        // Returns a stripped COPY (gate off, exit fix off); notes says what was removed.
        internal static Img XStrip(Img b, out List<string> notes)
        {
            notes = new List<string>();
            Img c = b.Clone();
            XState g = XGateState(c);
            if (g.S == "gated") { XGateStrip(c, g); notes.Add("jump gate"); }
            XState f = XFixState(c);
            if (f.S == "fixed") { XFixStrip(c); notes.Add("exit fix"); }
            return c;
        }

        // Adds the exit fix and/or the jump gate to a finished --jump build (in memory).
        // Throws Abort(...) on any problem; Part 6 then deletes the output file.
        internal static void XExtra(Img b, bool fix, bool gate, int rf, int rh)
        {
            if (fix)
            {
                XState st = XFixState(b);
                if (st.S != "ready") throw Abort("exit fix: " + st.Msg);
                XFixApply(b);
                Say("added exit fix (pending scene request is sent when a mode-4 action ends)  SHA-1 " + b.Sha());
            }
            if (gate)
            {
                XState st = XGateState(b);
                if (st.S != "ready") throw Abort("jump gate: " + st.Msg);
                XSelfTest();
                if (b.Rd(0x14F600) != 0x27BDFFB0)
                    throw Abort("jump gate: 0x14F600 does not look as expected");
                bool found = false;
                for (int a = 0x14F6A0; a <= 0x14F740; a += 4)
                    if (b.Rd(a) == 0xC7A00038) { found = true; break; }
                if (!found) throw Abort("jump gate: 0x14F600 does not look as expected");
                uint[] w = XAssemble(rf, rh);
                XGateApply(b, rf, rh, st.Sites);
                Say("added jump gate: " + w.Length + " words, segment 0x" + XSegSize(b).ToString("X") +
                    ", boy radius " + rf + " cells, horse radius " + rh + " cells  SHA-1 " + b.Sha());
            }
        }
    }
}
