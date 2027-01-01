using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace HMSTHModdingTool.Collision
{
    public class MapPair
    {
        public string Name;
        public byte[] Original;
        public byte[] Modded;
    }
    public static class ShapeCollision
    {
        public static bool BoyFix = true;   // --noboycol turns it off
        public static float Head = 92f;     // head ball height during jumps

        public static bool Overwrite = false;

        class Batch { public byte[] Raw; public List<int[]> Blocks; public byte[] Shape; public int Model; public int Index; }
        class Tri { public uint Off; public float[] Lo; public float[] Hi; }
        const int TOT = 0, VB = 12, VC = 16, BEST = 20, NRM = 32, AGE = 56, NHIT = 60, IDX = 64,
                  CUR = 112, REC = 116, NREC = 120, HITS = 128, LIST = 640;
        const int TABSIZE = 16 + 8192 * 16;
        static uint U32(byte[] d, long o) { return BitConverter.ToUInt32(d, checked((int)o)); }
        static void P32(byte[] d, long o, uint v) { Array.Copy(BitConverter.GetBytes(v), 0, d, o, 4); }
        static int At(uint va) { return (int)(0x80 + va - 0x100000); }
        static byte[] Slice(byte[] d, long a, long b)
        {
            a = Math.Min(a, d.Length);
            b = Math.Max(a, Math.Min(b, d.Length));
            var r = new byte[b - a];
            Array.Copy(d, a, r, 0, r.Length);
            return r;
        }
        static List<Batch> Batches(byte[] d)
        {
            var found = new List<Batch>();
            int n = 0;
            for (int i = 0; i + 4 <= d.Length; i += 4)
            {
                if (d[i] != 'R' || d[i + 1] != 'D' || d[i + 2] != 'T' || d[i + 3] != 'B') continue;
                if (i + 72 > d.Length) continue;
                int model = n++;
                uint rel = U32(d, i + 0x10 + 11 * 4);
                long c11 = (long)i + rel;
                if (rel == 0xFFFFFFFF || c11 + 4 > d.Length) continue;
                long count = U32(d, c11) / 4;
                if (count <= 0 || count >= 2048 || c11 + count * 4 > d.Length) continue;
                var ptr = new long[count];
                for (int k = 0; k < count; k++) ptr[k] = U32(d, c11 + k * 4);
                for (int bi = 0; bi < count; bi++)
                {
                    long p = ptr[bi], start = c11 + p;
                    long end = d.Length, best = long.MaxValue;
                    foreach (long q in ptr) if (q > p && q < best) best = q;
                    if (best != long.MaxValue) end = c11 + best;
                    long pos = start;
                    var blocks = new List<int[]>();
                    while (pos + 16 <= end && pos + 16 <= d.Length && d[pos + 1] == 0x80 &&
                           d[pos + 3] == 0x6C && d[pos + 4] >= 1 && d[pos + 4] <= 96)
                    {
                        int vc = d[pos + 4];
                        blocks.Add(new[] { (int)(pos - start), vc });
                        pos += 32 + 48 * vc;
                        if (pos + 16 <= end && pos + 4 <= d.Length && U32(d, pos) == 0x70000000) pos += 16;
                    }
                    if (blocks.Count == 0) continue;
                    var shape = new List<byte>();
                    foreach (var b in blocks)
                        shape.AddRange(Slice(d, start + b[0] + 16, start + b[0] + 16 + b[1] * 16));
                    found.Add(new Batch
                    {
                        Raw = Slice(d, start, pos),
                        Blocks = blocks,
                        Shape = shape.ToArray(),
                        Model = model,
                        Index = bi
                    });
                }
            }
            return found;
        }
        static byte[] Node(List<Tri> ts)
        {
            var low = (float[])ts[0].Lo.Clone();
            var high = (float[])ts[0].Hi.Clone();
            foreach (var t in ts)
                for (int a = 0; a < 3; a++)
                {
                    if (t.Lo[a] < low[a]) low[a] = t.Lo[a];
                    if (t.Hi[a] > high[a]) high[a] = t.Hi[a];
                }
            var body = new MemoryStream();
            int count = 0;
            if (ts.Count <= 8)
            {
                foreach (var t in ts) body.Write(BitConverter.GetBytes(t.Off), 0, 4);
                count = ts.Count;
            }
            else
            {
                int ax = 0;
                double widest = (double)high[0] - low[0];
                for (int a = 1; a < 3; a++)
                    if ((double)high[a] - low[a] > widest) { widest = (double)high[a] - low[a]; ax = a; }
                var sorted = ts.OrderBy(t => (double)t.Lo[ax] + t.Hi[ax]).ToList();
                int half = sorted.Count / 2;
                var l = Node(sorted.GetRange(0, half));
                var r = Node(sorted.GetRange(half, sorted.Count - half));
                body.Write(l, 0, l.Length);
                body.Write(r, 0, r.Length);
            }
            var o = new MemoryStream();
            var w = new BinaryWriter(o);
            foreach (float f in low) w.Write(f);
            foreach (float f in high) w.Write(f);
            w.Write((uint)(32 + body.Length));
            w.Write((uint)count);
            w.Write(body.ToArray());
            return o.ToArray();
        }
        public static void CheckSlus(byte[] elf)
        {
            bool ok = elf.Length >= 0x50000 &&
                U32(elf, At(0x100060)) >> 16 == 0x3C04 && U32(elf, At(0x100068)) >> 16 == 0x2484;
            if (ok)
            {
                uint a = U32(elf, At(0x12A384)), b = U32(elf, At(0x124E74));
                bool clean = a == 0x0C04A25C && b == 0x0C04A9A4;
                bool patched = a >> 26 == 3 && b >> 26 == 3 && (a & 0x3FFFFFF) << 2 >= 0x400000;
                ok = clean || patched;
            }
            if (!ok) throw new ArgumentException("UNKNOWN GAME VERSION - NOTHING WRITTEN");
        }
        static string Key(uint index, byte[] head) { return index + "|" + Convert.ToBase64String(head); }
        public static void Build(string slusPath, List<MapPair> maps, string outFolder)
        {
            string output = Overwrite
                ? Path.GetFullPath(slusPath)
                : Path.Combine(Path.GetFullPath(outFolder), "SLUS_202.51");
            if (!Overwrite && string.Equals(output, Path.GetFullPath(slusPath), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("CHOOSE ANOTHER OUT FOLDER");
            byte[] elf = File.ReadAllBytes(slusPath);
            CheckSlus(elf);
            int ph = (int)U32(elf, 0x1C) + 32;
            uint off = U32(elf, ph + 4), addr = U32(elf, ph + 8);
            uint fsz = U32(elf, ph + 16), msz = U32(elf, ph + 20);
            bool patched = U32(elf, At(0x12A384)) != 0x0C04A25C;
            var kept = new List<byte[]>();
            uint BASE;
            if (patched)
            {
                const string BAD = "PATCHED SLUS HAS AN UNKNOWN LAYOUT - NOTHING WRITTEN";
                BASE = (U32(elf, At(0x12A384)) & 0x3FFFFFF) << 2;
                long blobAt = (long)off + BASE - addr;
                if (BASE < addr || (long)off + fsz != elf.Length || blobAt + 8 > elf.Length)
                    throw new ArgumentException(BAD);
                uint w0 = U32(elf, blobAt), w1 = U32(elf, blobAt + 4);
                if (w0 >> 16 != 0x3C17 || w1 >> 16 != 0x36F7) throw new ArgumentException(BAD);
                uint dataAt = (w0 << 16) | (w1 & 0xFFFF);
                long dataPos = blobAt + (dataAt - BASE);
                if (dataPos + 200 > elf.Length) throw new ArgumentException(BAD);
                // older builds start the list at 128, newer ones at 640
                long pos = dataPos + (U32(elf, dataPos + 128 + 68) != 0 ? 128 : LIST);
                while (pos + 72 <= elf.Length)
                {
                    uint size = U32(elf, pos + 68);
                    if (size == 0) break;
                    if (size < 72 || pos + size > elf.Length) throw new ArgumentException(BAD);
                    kept.Add(Slice(elf, pos, pos + size));
                    pos += size;
                }
                if (pos + 72 != elf.Length) throw new ArgumentException(BAD);
                elf = Slice(elf, 0, blobAt);
            }
            else
            {
                uint low = U32(elf, 0xE8) & 0xFFFF;
                uint heapNow = ((U32(elf, 0xE0) & 0xFFFF) << 16) + low - (low >= 0x8000 ? 0x10000u : 0u);
                BASE = (heapNow + 0xFFF) & ~0xFFFu;
            }
            var entries = new MemoryStream();
            var seen = new HashSet<string>();
            int total = 0;
            foreach (var m in maps.OrderBy(x => x.Name, StringComparer.Ordinal))
            {
                var old = Batches(m.Original).ToDictionary(b => ((long)b.Model << 32) | (uint)b.Index);
                foreach (var b in Batches(m.Modded))
                {
                    Batch o;
                    if (old.TryGetValue(((long)b.Model << 32) | (uint)b.Index, out o) &&
                        o.Shape.SequenceEqual(b.Shape)) continue;
                    var tris = new List<Tri>();
                    foreach (var blk in b.Blocks)
                        for (int i = 0; i < blk[1] - 2; i++)
                        {
                            int v = blk[0] + 16 + i * 16;
                            var lo = new float[3];
                            var hi = new float[3];
                            for (int k = 0; k < 3; k++)
                                for (int a = 0; a < 3; a++)
                                {
                                    float q = BitConverter.ToSingle(b.Raw, v + 4 + k * 16 + a * 4);
                                    if (k == 0 || q < lo[a]) lo[a] = q;
                                    if (k == 0 || q > hi[a]) hi[a] = q;
                                }
                            tris.Add(new Tri { Off = (uint)v, Lo = lo, Hi = hi });
                        }
                    if (tris.Count < 2) continue;
                    var head = Slice(b.Raw, 0, 64);
                    if (!seen.Add(Key((uint)b.Index, head))) continue;
                    var tree = Node(tris);
                    var w = new BinaryWriter(entries);
                    w.Write(head);
                    w.Write((uint)b.Index);
                    w.Write((uint)(72 + tree.Length));
                    w.Write(tree);
                    total++;
                    Console.WriteLine("{0}  model {1}  batch {2}  triangles {3}",
                        m.Name, b.Model, b.Index, tris.Count);
                }
            }
            if (total == 0)
                throw new ArgumentException("NO CHANGED BATCHES FOUND - NOTHING WRITTEN");
            int carried = 0;
            foreach (var k in kept)
                if (seen.Add(Key(U32(k, 64), Slice(k, 0, 64))))
                {
                    entries.Write(k, 0, k.Length);
                    carried++;
                }
            entries.Write(new byte[72], 0, 72);
            var asm = new Asm();
            int tableHook, meshHook, drawHook;
            int ground = Generate(asm, out tableHook, out meshHook, out drawHook);
            byte[] blob = asm.Link(BASE, entries.ToArray());
            var file = new List<byte>(elf);
            if (patched)
            {
                P32(elf, ph + 16, BASE - addr + (uint)blob.Length);
                P32(elf, ph + 20, BASE - addr + (uint)blob.Length);
            }
            else if (fsz == 0)
            {
                while (file.Count % 16 != 0) file.Add(0);
                uint start = (uint)file.Count;
                elf = file.ToArray();
                uint[] h = { 1, start, BASE, BASE, (uint)blob.Length, (uint)blob.Length, 7, 16 };
                for (int i = 0; i < 8; i++) P32(elf, ph + i * 4, h[i]);
            }
            else if (off + fsz == elf.Length && fsz == msz && addr + fsz <= BASE)
            {
                uint gap = BASE - addr - fsz;
                file.AddRange(new byte[gap]);
                elf = file.ToArray();
                P32(elf, ph + 16, fsz + gap + (uint)blob.Length);
                P32(elf, ph + 20, msz + gap + (uint)blob.Length);
            }
            else throw new ArgumentException("UNKNOWN SLUS LAYOUT - NOTHING WRITTEN");
            uint heap = (BASE + (uint)blob.Length + 0xFFF) & ~0xFFFu;
            P32(elf, At(0x100060), 0x3C040000 | ((heap + 0x8000) >> 16));
            P32(elf, At(0x100068), 0x24840000 | (heap & 0xFFFF));
            P32(elf, At(0x12A384), 0x0C000000 | (BASE >> 2));
            P32(elf, At(0x124E74), 0x0C000000 | ((BASE + (uint)ground * 4) >> 2));
            P32(elf, At(0x159A54), 0x0C000000 | ((BASE + (uint)tableHook * 4) >> 2));
            P32(elf, At(0x1597D4), 0x0C000000 | ((BASE + (uint)meshHook * 4) >> 2));
            P32(elf, At(0x12039C), 0x0C000000 | ((BASE + (uint)drawHook * 4) >> 2));
            P32(elf, At(0x1203B8), 0x0C000000 | ((BASE + (uint)drawHook * 4) >> 2));
            Directory.CreateDirectory(outFolder);
            using (var fs = File.Create(output))
            {
                fs.Write(elf, 0, elf.Length);
                fs.Write(blob, 0, blob.Length);
            }
            Console.WriteLine("{0} new batches, {1} kept from before, added {2} bytes, heap now starts at 0x{3:X}",
                total, carried, blob.Length, heap);
            Console.WriteLine("WROTE " + output);
        }
        // shapecol SLUS ORIGINAL MODDED OUT
        public static void RunDirect(string[] args)
        {
            var a = args.Skip(1).Where(x => x != "--addcol" && x != "--addonly").ToArray();
            if (a.Length != 4)
                throw new ArgumentException(
                    "Usage: shapecol <SLUS> <ORIGINAL_MAP> <MODDED_MAP> <OUT_FOLDER> [--addcol]");
            var maps = new List<MapPair>();
            bool folder = Directory.Exists(a[2]);
            var files = folder
                ? Directory.GetFiles(a[2]).Where(f =>
                      f.EndsWith(".srdb", StringComparison.OrdinalIgnoreCase) ||
                      f.EndsWith(".rdtb", StringComparison.OrdinalIgnoreCase)).ToArray()
                : new[] { a[2] };
            foreach (var f in files)
            {
                string orig = folder ? Path.Combine(a[1], Path.GetFileName(f)) : a[1];
                if (!File.Exists(orig))
                {
                    Console.WriteLine("SKIPPED, no original: " + Path.GetFileName(f));
                    continue;
                }
                maps.Add(new MapPair
                {
                    Name = Path.GetFileName(f),
                    Original = File.ReadAllBytes(orig),
                    Modded = File.ReadAllBytes(f)
                });
            }
            Build(a[0], maps, a[3]);
        }
        // ───────────────────────── MIPS generator ─────────────────────────
        class Asm
        {
            static readonly string[] N = ("zero at v0 v1 a0 a1 a2 a3 t0 t1 t2 t3 t4 t5 t6 t7 " +
                "s0 s1 s2 s3 s4 s5 s6 s7 t8 t9 k0 k1 gp sp fp ra").Split(' ');
            public readonly List<uint> Code = new List<uint>();
            readonly Dictionary<string, int> labels = new Dictionary<string, int>();
            readonly List<Tuple<int, int, string>> fix = new List<Tuple<int, int, string>>();
            public string P = "";
            static uint R(string n) { return (uint)Array.IndexOf(N, n); }
            public void E(uint w) { Code.Add(w); }
            public void L(string n) { labels[P + n] = Code.Count; }
            void I(uint op, string rt, string rs, int imm)
            { E(op << 26 | R(rs) << 21 | R(rt) << 16 | ((uint)imm & 0xFFFF)); }
            public void lw(string t, int o, string b) { I(0x23, t, b, o); }
            public void sw(string t, int o, string b) { I(0x2B, t, b, o); }
            public void lq(string t, int o, string b) { I(0x1E, t, b, o); }
            public void sq(string t, int o, string b) { I(0x1F, t, b, o); }
            public void addiu(string t, string s, int i) { I(0x09, t, s, i); }
            public void sltiu(string t, string s, int i) { I(0x0B, t, s, i); }
            public void andi(string t, string s, int i) { I(0x0C, t, s, i); }
            public void ori(string t, string s, int i) { I(0x0D, t, s, i); }
            public void lui(string t, int i) { I(0x0F, t, "zero", i); }
            public void lwc1(int f, int o, string b)
            { E(0x31u << 26 | R(b) << 21 | (uint)f << 16 | ((uint)o & 0xFFFF)); }
            public void swc1(int f, int o, string b)
            { E(0x39u << 26 | R(b) << 21 | (uint)f << 16 | ((uint)o & 0xFFFF)); }
            void Reg(uint fn, string d, string s, string t)
            { E(R(s) << 21 | R(t) << 16 | R(d) << 11 | fn); }
            public void addu(string d, string s, string t) { Reg(0x21, d, s, t); }
            public void subu(string d, string s, string t) { Reg(0x23, d, s, t); }
            public void and_(string d, string s, string t) { Reg(0x24, d, s, t); }
            public void sltu(string d, string s, string t) { Reg(0x2B, d, s, t); }
            public void sll(string d, string t, int sh) { E(R(t) << 16 | R(d) << 11 | (uint)sh << 6); }
            public void jr(string a) { E(R(a) << 21 | 8); }
            void Fop(uint fn, int fd, int fs, int ft)
            { E(0x46000000 | (uint)ft << 16 | (uint)fs << 11 | (uint)fd << 6 | fn); }
            public void add(int d, int a, int b) { Fop(0, d, a, b); }
            public void sub(int d, int a, int b) { Fop(1, d, a, b); }
            public void mul(int d, int a, int b) { Fop(2, d, a, b); }
            public void div(int d, int a, int b) { Fop(3, d, a, b); }
            public void sqrt(int a, int b) { Fop(4, a, 0, b); }
            public void mov(int a, int b) { Fop(6, a, b, 0); }
            public void fmax(int d, int a, int b) { Fop(0x28, d, a, b); }
            public void fmin(int d, int a, int b) { Fop(0x29, d, a, b); }
            public void mtc1(string t, int f) { E(0x44800000 | R(t) << 16 | (uint)f << 11); }
            void Branch(uint w, string label)
            { fix.Add(Tuple.Create(Code.Count, 0, P + label)); E(w); E(0); }
            public void j(string label)
            { fix.Add(Tuple.Create(Code.Count, 1, P + label)); E(0); E(0); }
            public void beq(string a, string b, string l) { Branch(4u << 26 | R(a) << 21 | R(b) << 16, l); }
            public void bne(string a, string b, string l) { Branch(5u << 26 | R(a) << 21 | R(b) << 16, l); }
            public void blez(string a, string l) { Branch(6u << 26 | R(a) << 21, l); }
            void Cmp(uint fn, int a, int b) { Fop(fn, 0, a, b); E(0); }
            public void unless_lt(int a, int b, string l) { Cmp(0x34, a, b); Branch(0x45000000, l); }
            public void unless_le(int a, int b, string l) { Cmp(0x36, a, b); Branch(0x45000000, l); }
            public void if_lt(int a, int b, string l) { Cmp(0x34, a, b); Branch(0x45010000, l); }
            public void fconst(int f, uint bits)
            {
                lui("at", (int)(bits >> 16));
                ori("at", "at", (int)(bits & 0xFFFF));
                mtc1("at", f);
            }
            public void data_addr()
            {
                fix.Add(Tuple.Create(Code.Count, 2, "")); E(0);
                fix.Add(Tuple.Create(Code.Count, 3, "")); E(0);
            }
            public void tab_addr(string r)
            {
                fix.Add(Tuple.Create(Code.Count, 4, r)); E(0);
                fix.Add(Tuple.Create(Code.Count, 5, r)); E(0);
            }
            public byte[] Link(uint BASE, byte[] entries)
            {
                uint tabAt = (BASE + (uint)Code.Count * 4 + 15) & ~15u;
                uint dataAt = (tabAt + TABSIZE + 0xFFF) & ~0xFFFu;
                foreach (var f in fix)
                {
                    int n = f.Item1;
                    if (f.Item2 == 0) Code[n] |= (uint)(labels[f.Item3] - (n + 1)) & 0xFFFF;
                    else if (f.Item2 == 1) Code[n] = 0x08000000 | ((BASE + (uint)labels[f.Item3] * 4) >> 2);
                    else if (f.Item2 == 2) Code[n] = 0x3C000000 | R("s7") << 16 | dataAt >> 16;
                    else if (f.Item2 == 3) Code[n] = 0x34000000 | R("s7") << 21 | R("s7") << 16 | (dataAt & 0xFFFF);
                    else if (f.Item2 == 4) Code[n] = 0x3C000000 | R(f.Item3) << 16 | tabAt >> 16;
                    else Code[n] = 0x34000000 | R(f.Item3) << 21 | R(f.Item3) << 16 | (tabAt & 0xFFFF);
                }
                var o = new MemoryStream();
                foreach (uint w in Code) o.Write(BitConverter.GetBytes(w), 0, 4);
                var pad = new byte[dataAt - BASE - (uint)Code.Count * 4 + LIST];
                o.Write(pad, 0, pad.Length);
                o.Write(entries, 0, entries.Length);
                return o.ToArray();
            }
        }
        static int Generate(Asm c, out int tableHook, out int meshHook, out int drawHook)
        {
            Action<string, int, string> inRam = (rg, align, fail) =>
            {
                c.lui("t6", 0x1FFF); c.ori("t6", "t6", 0xFFFF); c.and_(rg, rg, "t6");
                c.lui("t6", 0x0010); c.subu("t5", rg, "t6");
                c.lui("t6", 0x01E0); c.sltu("t5", "t5", "t6"); c.beq("t5", "zero", fail);
                c.andi("t5", rg, align - 1); c.bne("t5", "zero", fail);
            };
            Action<string, int> count = (r, o) =>
            {
                c.lw(r, o, "s7"); c.addiu(r, r, 1); c.sw(r, o, "s7");
            };
            // full search only every 256 checks, over the game's own two draw lists
            // short list of records that own one of our batches; 64 other records are looked at per check
            Action<string, string, string, bool> check = (tag, noEnt, noRec, live) =>
            {
                c.lw("t2", 0x170, "t0"); inRam("t2", 4, noRec);
                c.lw("t5", 0, "t2"); c.sltiu("t4", "t5", 0x2000); c.beq("t4", "zero", noRec);
                c.lw("t9", 64, "t3"); c.sll("t9", "t9", 2);
                c.sltu("t4", "t9", "t5"); c.beq("t4", "zero", noEnt);
                c.addu("t4", "t2", "t9"); c.lw("t5", 0, "t4"); c.beq("t5", "zero", noEnt);
                c.addu("s0", "t2", "t5"); inRam("s0", 4, noEnt);
                if (live) { c.lw("t4", 0x1A0, "t0"); inRam("t4", 4, noEnt); c.bne("t4", "s0", noEnt); }
                c.addiu("t6", "zero", 16); c.addu("t7", "s0", "zero"); c.addu("t8", "t3", "zero");
                c.L(tag);
                c.lw("t4", 0, "t7"); c.lw("t5", 0, "t8"); c.bne("t4", "t5", noEnt);
                c.addiu("t7", "t7", 4); c.addiu("t8", "t8", 4); c.addiu("t6", "t6", -1);
                c.bne("t6", "zero", tag);
                if (live) { c.lw("s4", 0xFC, "t0"); inRam("s4", 16, noRec); }
            };
            Action record = () =>   // t0 = address of record number t2
            {
                c.sll("t0", "t2", 9); c.sll("t4", "t2", 6); c.subu("t0", "t0", "t4");
                c.lui("t4", 0x26); c.lw("t4", 0x7644, "t4"); c.addu("t0", "t0", "t4");
                c.addiu("t4", "s7", LIST); c.sw("t4", CUR, "s7");
            };
            Action nextEntry = () =>
            {
                c.lw("t3", CUR, "s7"); c.lw("t4", 68, "t3"); c.addu("t3", "t3", "t4"); c.sw("t3", CUR, "s7");
            };
            Action nextTarget = () => { nextEntry(); c.j("entry"); };
            Action<string> findModel = done =>
            {
                c.L("scanned");
                c.sw("zero", IDX, "s7");
                c.L("target");
                c.lw("t2", IDX, "s7"); c.lw("t4", NHIT, "s7"); c.beq("t2", "t4", done);
                c.sll("t4", "t2", 2); c.addu("t4", "t4", "s7"); c.lw("t2", HITS, "t4");
                record(); c.sw("t0", REC, "s7");
                c.L("entry");
                c.lw("t0", REC, "s7");
                c.lw("t3", CUR, "s7"); c.lw("t4", 68, "t3"); c.beq("t4", "zero", "nextrec");
                check("sig2", "miss", "nextrec", true);
                c.j("found");
                c.L("miss");
                nextEntry(); c.j("entry");
                c.L("nextrec");
                c.lw("t2", IDX, "s7"); c.addiu("t2", "t2", 1); c.sw("t2", IDX, "s7");
                c.j("target");
            };
            Action<string, string, int> toModel = (pt, mat, mo) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    c.lwc1(5 + i, mo + 48 + i * 4, mat);
                    for (int row = 0; row < 3; row++)
                    {
                        c.lwc1(0, row * 4, pt); c.lwc1(1, mo + row * 16 + i * 4, mat);
                        c.mul(2, 0, 1); c.add(5 + i, 5 + i, 2);
                    }
                    c.lwc1(0, 48 + i * 4, "s4"); c.sub(5 + i, 5 + i, 0);
                }
                for (int row = 0; row < 3; row++)
                {
                    c.mtc1("zero", 9 + row);
                    for (int i = 0; i < 3; i++)
                    {
                        c.lwc1(0, row * 16 + i * 4, "s4"); c.mul(0, 0, 5 + i); c.add(9 + row, 9 + row, 0);
                    }
                    c.lwc1(0, 48 + row * 4, "t0"); c.sub(9 + row, 9 + row, 0);
                }
            };
            Action<int, int, int> dot = (o, a, b) =>
            {
                c.mul(o, a, b); c.mul(16, a + 1, b + 1); c.add(o, o, 16);
                c.mul(16, a + 2, b + 2); c.add(o, o, 16);
            };
            Action<Action> triangles = onHit =>
            {
                c.mul(21, 20, 20); c.mtc1("zero", 22); c.fconst(23, 0x3F800000);
                c.lw("t3", CUR, "s7"); c.lw("t4", 68, "t3"); c.addiu("s1", "t3", 72); c.addu("t3", "t3", "t4");
                c.L("node");
                c.beq("s1", "t3", "walked");
                for (int ax = 0; ax < 3; ax++)
                {
                    c.lwc1(12, ax * 4, "s1"); c.add(13, 9 + ax, 20); c.if_lt(13, 12, "skip");
                    c.lwc1(12, 12 + ax * 4, "s1"); c.sub(13, 9 + ax, 20); c.if_lt(12, 13, "skip");
                }
                c.lw("t1", 28, "s1"); c.addiu("s2", "s1", 32);
                c.sll("t2", "t1", 2); c.addu("s1", "s2", "t2");
                c.L("tri");
                c.blez("t1", "node");
                c.lw("t0", 0, "s2"); c.addu("t0", "s0", "t0");
                for (int k = 0; k < 9; k++) c.lwc1(k, (k / 3) * 16 + 4 + (k % 3) * 4, "t0");
                for (int ax = 0; ax < 3; ax++)
                {
                    c.fmin(12, ax, ax + 3); c.fmin(12, 12, ax + 6); c.add(13, 9 + ax, 20); c.if_lt(13, 12, "nexttri");
                    c.fmax(12, ax, ax + 3); c.fmax(12, 12, ax + 6); c.sub(13, 9 + ax, 20); c.if_lt(12, 13, "nexttri");
                }
                count("t4", 52);
                for (int k = 0; k < 3; k++) { c.sub(3 + k, 3 + k, k); c.sub(6 + k, 6 + k, k); }
                c.mtc1("zero", 14);
                foreach (var ab in new[] { new[] { 1, 2 }, new[] { 2, 0 }, new[] { 0, 1 } })
                {
                    int a = ab[0], b = ab[1];
                    c.mul(12, 3 + a, 6 + b); c.mul(13, 3 + b, 6 + a); c.sub(12, 12, 13);
                    c.mul(12, 12, 12); c.add(14, 14, 12);
                }
                c.fconst(12, 0x3C23D70A); c.if_lt(14, 12, "nexttri");
                for (int k = 0; k < 3; k++) c.sub(k, 9 + k, k);
                dot(12, 3, 0); dot(13, 6, 0); dot(14, 3, 3); dot(15, 3, 6); dot(19, 6, 6);
                c.sub(16, 12, 14); c.sub(17, 13, 15); c.sub(18, 12, 15); c.sub(19, 13, 19);
                c.unless_le(12, 22, "tB"); c.unless_le(13, 22, "tB");
                c.mov(14, 22); c.mov(15, 22); c.j("have");
                c.L("tB");
                c.unless_le(22, 16, "tAB"); c.unless_le(17, 16, "tAB");
                c.mov(14, 23); c.mov(15, 22); c.j("have");
                c.L("tAB");
                c.mul(14, 12, 17); c.mul(15, 16, 13); c.sub(14, 14, 15); c.swc1(14, VC, "s7");
                c.unless_le(14, 22, "tC"); c.unless_le(22, 12, "tC"); c.unless_le(16, 22, "tC");
                c.sub(14, 12, 16); c.div(14, 12, 14); c.mov(15, 22); c.j("have");
                c.L("tC");
                c.unless_le(22, 19, "tAC"); c.unless_le(18, 19, "tAC");
                c.mov(14, 22); c.mov(15, 23); c.j("have");
                c.L("tAC");
                c.mul(14, 18, 13); c.mul(15, 12, 19); c.sub(14, 14, 15); c.swc1(14, VB, "s7");
                c.unless_le(14, 22, "tBC"); c.unless_le(22, 13, "tBC"); c.unless_le(19, 22, "tBC");
                c.sub(15, 13, 19); c.div(15, 13, 15); c.mov(14, 22); c.j("have");
                c.L("tBC");
                c.mul(14, 16, 19); c.mul(15, 18, 17); c.sub(14, 14, 15);
                c.sub(12, 17, 16); c.sub(13, 18, 19);
                c.unless_le(14, 22, "inside"); c.unless_le(22, 12, "inside"); c.unless_le(22, 13, "inside");
                c.add(13, 12, 13); c.div(15, 12, 13); c.sub(14, 23, 15); c.j("have");
                c.L("inside");
                c.lwc1(12, VB, "s7"); c.lwc1(13, VC, "s7"); c.add(14, 14, 12); c.add(14, 14, 13);
                c.div(15, 13, 14); c.div(14, 12, 14);
                c.L("have");
                for (int k = 0; k < 3; k++)
                {
                    c.mul(12, 14, 3 + k); c.sub(k, k, 12); c.mul(12, 15, 6 + k); c.sub(k, k, 12);
                }
                dot(12, 0, 0); c.unless_lt(12, 21, "nexttri");
                c.sqrt(13, 12); c.fconst(14, 0x3A83126F); c.unless_lt(14, 13, "nexttri");
                onHit();
                c.L("nexttri");
                c.addiu("s2", "s2", 4); c.addiu("t1", "t1", -1); c.j("tri");
                c.L("skip");
                c.lw("t2", 24, "s1"); c.addu("s1", "s1", "t2"); c.j("node");
                c.L("walked");
            };
            // ===== 1: PUSH OUT =====
            c.P = "push_";
            c.data_addr(); count("t0", 44); findModel("exit");
            c.L("found");
            toModel("s6", "sp", 0xF0);
            c.mtc1("zero", 0);
            for (int i = 0; i < 3; i++) c.swc1(0, TOT + i * 4, "s7");
            triangles(() =>
            {
                c.sub(17, 20, 13); c.sub(14, 20, 13); c.div(14, 14, 13);
                for (int k = 0; k < 3; k++) c.mul(k, k, 14);
                c.mtc1("zero", 12);
                for (int k = 0; k < 3; k++) { c.lwc1(13, k * 16 + 4, "s4"); c.mul(13, 13, k); c.add(12, 12, 13); }
                c.fconst(13, 0x3F000000); c.mul(13, 13, 17); c.mtc1("zero", 16); c.sub(16, 16, 12);
                c.unless_lt(13, 16, "steep");
                c.mul(16, 17, 17); c.div(16, 16, 12);
                for (int k = 0; k < 3; k++) { c.lwc1(13, k * 16 + 4, "s4"); c.mul(k, 13, 16); }
                c.j("notdown");
                c.L("steep");
                c.mtc1("zero", 13); c.unless_lt(13, 12, "notdown"); c.fconst(13, 0x3F000000); c.mul(13, 13, 17); c.if_lt(13, 12, "notdown");
                for (int k = 0; k < 3; k++) { c.lwc1(13, k * 16 + 4, "s4"); c.mul(13, 13, 12); c.sub(k, k, 13); }
                c.L("notdown");
                for (int k = 0; k < 3; k++)
                {
                    c.add(9 + k, 9 + k, k); c.lwc1(12, TOT + k * 4, "s7");
                    c.add(12, 12, k); c.swc1(12, TOT + k * 4, "s7");
                }
                c.addiu("s3", "zero", 1);
            });

            // ----- head ball, only while jumping (mode 4) -----
            if (BoyFix)
            {
                c.lui("t4", 0x26); c.lw("t4", 0x7750, "t4"); c.andi("t4", "t4", 0xFFFF);
                c.addiu("t4", "t4", -4); c.bne("t4", "zero", "nohead");
                c.fconst(13, BitConverter.ToUInt32(BitConverter.GetBytes(Head), 0));
                for (int k = 0; k < 3; k++)
                {
                    c.lwc1(12, k * 16 + 4, "s4"); c.mul(12, 12, 13); c.sub(9 + k, 9 + k, 12);
                }
                c.P = "head_";
                triangles(() =>
                {
                    c.sub(14, 20, 13); c.div(14, 14, 13);
                    for (int k = 0; k < 3; k++)
                    {
                        c.mul(k, k, 14); c.add(9 + k, 9 + k, k);
                        c.lwc1(12, TOT + k * 4, "s7"); c.add(12, 12, k); c.swc1(12, TOT + k * 4, "s7");
                    }
                    c.addiu("s3", "zero", 1);
                });
                c.P = "push_";
                c.L("nohead");
            }

            for (int i = 0; i < 3; i++)
            {
                c.mtc1("zero", 5);
                for (int row = 0; row < 3; row++)
                {
                    c.lwc1(0, TOT + row * 4, "s7"); c.lwc1(1, row * 16 + i * 4, "s4");
                    c.mul(0, 0, 1); c.add(5, 5, 0);
                }
                c.lwc1(0, 0x190 + i * 4, "sp"); c.sub(0, 0, 5); c.swc1(0, 0x190 + i * 4, "sp");
            }
            c.L("next"); nextTarget();
            c.L("exit");
            c.E(0x08000000 | (0x128970 >> 2)); c.E(0);
            // ===== 2: GROUND ANSWER =====
            int ground = c.Code.Count;
            c.P = "gnd_";
            string[] sreg = { "s0", "s1", "s2", "s4", "s7", "ra" };
            c.addiu("sp", "sp", -0x90);
            for (int n = 0; n < sreg.Length; n++) c.sq(sreg[n], n * 16, "sp");
            for (int n = 0; n < 4; n++) c.swc1(20 + n, 0x60 + n * 4, "sp");
            c.sw("a0", 0x70, "sp"); c.sw("a1", 0x74, "sp"); c.sw("a2", 0x78, "sp"); c.swc1(12, 0x7C, "sp");
            c.E(0x0C000000 | (0x12A690 >> 2)); c.E(0);
            c.andi("v0", "v0", 0xFF);
            c.bne("v0", "zero", "leave");
            c.data_addr(); count("t0", 48);
            c.lwc1(20, 0x7C, "sp"); c.fconst(12, 0x40000000); c.add(20, 20, 12);
            c.fconst(0, 0xBF000000); c.swc1(0, BEST, "s7");
            findModel("done");
            c.L("found");
            c.lw("t2", 0x78, "sp"); c.lw("t3", 0x74, "sp");
            toModel("t2", "t3", 0);
            triangles(() =>
            {
                c.lwc1(16, 4, "s4"); c.mul(16, 16, 0);
                c.lwc1(17, 20, "s4"); c.mul(17, 17, 1); c.add(16, 16, 17);
                c.lwc1(17, 36, "s4"); c.mul(17, 17, 2); c.add(16, 16, 17); c.div(16, 16, 13);
                c.lwc1(17, BEST, "s7"); c.unless_lt(16, 17, "nexttri");
                c.swc1(16, BEST, "s7");
                for (int i = 0; i < 3; i++)
                {
                    c.mtc1("zero", 5);
                    for (int row = 0; row < 3; row++)
                    {
                        c.lwc1(17, row * 16 + i * 4, "s4"); c.mul(17, 17, row); c.add(5, 5, 17);
                    }
                    c.div(5, 5, 13); c.swc1(5, NRM + i * 4, "s7");
                }
            });
            c.L("next"); nextTarget();
            c.L("done");
            c.lwc1(0, BEST, "s7"); c.fconst(1, 0xBF000000);
            c.unless_lt(0, 1, "none");
            c.lw("t0", 0x70, "sp");
            for (int i = 0; i < 3; i++)
            {
                c.lwc1(5, NRM + i * 4, "s7");
                if (i == 1) { c.mtc1("zero", 0); c.sub(5, 0, 5); }
                c.swc1(5, i * 4, "t0");
            }
            c.addiu("v0", "zero", 1);
            c.j("leave");
            c.L("none");
            c.addiu("v0", "zero", 0);
            c.L("leave");
            for (int n = 0; n < 4; n++) c.lwc1(20 + n, 0x60 + n * 4, "sp");
            for (int n = 0; n < sreg.Length; n++) c.lq(sreg[n], n * 16, "sp");
            c.jr("ra"); c.addiu("sp", "sp", 0x90);
            // mark a record as a model (uses only at, v0, v1: t0-t3 carry arguments)
            Action<string, uint> register = (prefix, target) =>
            {
                c.P = prefix;
                c.andi("v1", "a0", 0xFFFF); c.sltiu("v0", "v1", 0x2000); c.beq("v0", "zero", "out");
                c.tab_addr("at"); c.sll("v0", "v1", 4); c.addu("v0", "at", "v0");
                c.lw("at", 28, "v0"); c.bne("at", "zero", "out");
                c.addiu("at", "zero", 1); c.sw("at", 28, "v0");
                c.tab_addr("at"); c.lw("v0", 0, "at"); c.addiu("v1", "v1", 1);
                c.sltu("v0", "v0", "v1"); c.beq("v0", "zero", "out");
                c.sw("v1", 0, "at");
                c.L("out");
                c.E(0x08000000 | (target >> 2)); c.E(0);
            };
            tableHook = c.Code.Count; register("tab_", 0x11F640);
            meshHook = c.Code.Count; register("mesh_", 0x11F770);
            // the game is drawing this model (a1 = record + 0x1A0): attach its collision now
            drawHook = c.Code.Count;
            c.P = "draw_";
            string[] keep = { "at", "t0", "t1", "t2", "t3", "t4", "t5", "t6", "t7", "t8", "t9", "s0", "s4", "s7" };
            c.addiu("sp", "sp", -0xE0);
            for (int n = 0; n < keep.Length; n++) c.sq(keep[n], n * 16, "sp");
            c.data_addr();
            c.addiu("t0", "a1", -0x1A0);
            c.addiu("t3", "s7", LIST);
            c.L("match");
            c.lw("t4", 68, "t3"); c.beq("t4", "zero", "out");
            check("sigd", "nextent", "out", true);
            c.j("add");
            c.L("nextent");
            c.lw("t4", 68, "t3"); c.addu("t3", "t3", "t4"); c.j("match");
            c.L("add");
            c.lui("t4", 0x26); c.lw("t4", 0x7644, "t4"); c.subu("t2", "t0", "t4");
            c.E(0x000A5182);                       // srl t2, t2, 6
            c.lui("t4", 0xB6DB); c.ori("t4", "t4", 0x6DB7);
            c.E(0x014C0019); c.E(0x00005012);      // t2 = t2 / 7
            c.sltiu("t4", "t2", 0x2000); c.beq("t4", "zero", "out");
            c.lw("t5", NHIT, "s7"); c.addu("t6", "s7", "zero");
            c.L("find");
            c.beq("t5", "zero", "new");
            c.lw("t4", HITS, "t6"); c.beq("t4", "t2", "out");
            c.addiu("t6", "t6", 4); c.addiu("t5", "t5", -1); c.j("find");
            c.L("new");
            c.lw("t5", NHIT, "s7"); c.sltiu("t4", "t5", 128); c.bne("t4", "zero", "room");
            c.addu("t5", "zero", "zero");
            c.L("room");
            c.sll("t4", "t5", 2); c.addu("t4", "t4", "s7"); c.sw("t2", HITS, "t4");
            c.addiu("t5", "t5", 1); c.sw("t5", NHIT, "s7");
            c.L("out");
            for (int n = 0; n < keep.Length; n++) c.lq(keep[n], n * 16, "sp");
            c.addiu("sp", "sp", 0xE0);
            c.E(0x08000000 | (0x121AA0 >> 2)); c.E(0);
            return ground;
        }
    }
}
