using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HMSTHModdingTool.Collision
{
    public static class ColBin
    {
        const double SCALE = 0.01;

        struct V
        {
            public double X, Y, Z;
            public V(double x, double y, double z) { X = x; Y = y; Z = z; }
            public static V operator +(V a, V b) { return new V(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
            public static V operator -(V a, V b) { return new V(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
            public static V operator *(V a, double s) { return new V(a.X * s, a.Y * s, a.Z * s); }
            public double Dot(V b) { return X * b.X + Y * b.Y + Z * b.Z; }
            public V Cross(V b) { return new V(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X); }
            public double Len { get { return Math.Sqrt(Dot(this)); } }
        }

        static uint U32(byte[] d, long o) { return BitConverter.ToUInt32(d, checked((int)o)); }
        static float F32(byte[] d, long o) { return BitConverter.ToSingle(d, checked((int)o)); }
        static byte[] Sub(byte[] d, long a, long n)
        {
            var r = new byte[n];
            Array.Copy(d, a, r, 0, n);
            return r;
        }

        static List<string> Files(string p)
        {
            if (File.Exists(p)) return new List<string> { p };
            return Directory.GetFiles(p)
                .Where(f => f.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
        }

        // ── LZO1X ──
        static byte[] Unlzo(byte[] s)
        {
            var o = new List<byte>();
            int ip = 0, state = 0;
            Action<int> lit = n =>
            {
                for (int i = 0; i < n; i++) o.Add(s[ip++]);
                if (o.Count > 0x2000000) throw new InvalidDataException("bad LZO");
            };
            Func<int, int> extend = add =>
            {
                int n = 0;
                while (s[ip] == 0) { n += 255; ip++; if (n > 0x2000000) throw new InvalidDataException("bad LZO"); }
                return n + add + s[ip++];
            };
            if (s[0] > 17) { int t = s[ip++] - 17; lit(t); state = t < 4 ? t : 4; }
            while (true)
            {
                int t = s[ip++], next, len, m;
                if (t < 16)
                {
                    if (state == 0)
                    {
                        if (t == 0) t = extend(15);
                        lit(t + 3); state = 4; continue;
                    }
                    next = t & 3;
                    if (state != 4) { m = o.Count - 1 - (t >> 2) - (s[ip++] << 2); len = 2; }
                    else { m = o.Count - 0x801 - (t >> 2) - (s[ip++] << 2); len = 3; }
                }
                else if (t >= 64)
                {
                    next = t & 3;
                    m = o.Count - 1 - ((t >> 2) & 7) - (s[ip++] << 3);
                    len = (t >> 5) + 1;
                }
                else if (t >= 32)
                {
                    len = (t & 31) + 2;
                    if (len == 2) len += extend(31);
                    int w = s[ip] | s[ip + 1] << 8; ip += 2;
                    m = o.Count - 1 - (w >> 2); next = w & 3;
                }
                else
                {
                    m = o.Count - ((t & 8) << 11);
                    len = (t & 7) + 2;
                    if (len == 2) len += extend(7);
                    int w = s[ip] | s[ip + 1] << 8; ip += 2;
                    m -= w >> 2; next = w & 3;
                    if (m == o.Count) break;
                    m -= 0x4000;
                }
                if (m < 0 || o.Count + len > 0x2000000) throw new InvalidDataException("bad LZO");
                for (int i = 0; i < len; i++) o.Add(o[m + i]);
                state = next;
                lit(next);
            }
            return o.ToArray();
        }

        static byte[] LzoStore(byte[] data)
        {
            var o = new List<byte>();
            int n = data.Length;
            if (n <= 238) o.Add((byte)(17 + n));
            else
            {
                int r = n - 18, z = (r - 1) / 255;
                o.AddRange(new byte[1 + z]);
                o.Add((byte)(r - z * 255));
            }
            o.AddRange(data);
            o.AddRange(new byte[] { 0x11, 0, 0 });
            return o.ToArray();
        }

        // ── container ──
        static bool IsCol(byte[] u)
        {
            if (u.Length < 24) return false;
            long n = U32(u, 0), a = U32(u, 4), b = U32(u, 8), c = U32(u, 12), e = U32(u, 16), f = U32(u, 20);
            return a == 0x18 && n > 0 && n < 100000 && b - a == n * 36 &&
                   b <= c && c <= e && e <= f && f <= u.Length && (c - b) % 36 == 0;
        }

        static SortedDictionary<int, long> Table(byte[] d, out int bas, out int count)
        {
            var r = new SortedDictionary<int, long>();
            bas = 0; count = 0;
            if (d.Length < 8) return r;
            bas = d[0];
            if (bas < 4 || bas + 4 > d.Length) return r;
            long c = U32(d, bas) / 4;
            if (c <= 0 || c >= 2000 || bas + c * 4 > d.Length) return r;
            count = (int)c;
            for (int k = 0; k < count; k++)
            {
                long off = U32(d, bas + 4 * k);
                if (off != 0 && bas + off + 16 <= d.Length) r[k] = bas + off;
            }
            return r;
        }

        static byte[] Payload(byte[] d, long e)
        {
            try
            {
                uint flag = U32(d, e);
                long usize = U32(d, e + 4), psize = U32(d, e + 8);
                if (usize < 24 || usize >= 0x2000000) return null;
                byte[] u = flag == 1 ? Unlzo(Sub(d, e + 16, Math.Min(psize, d.Length - e - 16)))
                                     : Sub(d, e + 16, usize);
                return u.Length == usize && IsCol(u) ? u : null;
            }
            catch (Exception) { return null; }
        }

        // key -1 = the file is a raw collision block
        static SortedDictionary<int, byte[]> Load(byte[] d)
        {
            var r = new SortedDictionary<int, byte[]>();
            if (IsCol(d)) { r[-1] = d; return r; }
            int bas, count;
            foreach (var kv in Table(d, out bas, out count))
            {
                var u = Payload(d, kv.Value);
                if (u != null) r[kv.Key] = u;
            }
            return r;
        }

        // ── block ──
        class Block
        {
            public List<V[]> Tris = new List<V[]>();
            public List<byte[]> Verts = new List<byte[]>(), Lens = new List<byte[]>(), Normals = new List<byte[]>();
            public List<V> Nrm = new List<V>();
            public List<byte[]> Nodes = new List<byte[]>();
            public uint[] Index;
            public byte[] Tail;
        }

        static V ReadV(byte[] d, long o) { return new V(F32(d, o), F32(d, o + 4), F32(d, o + 8)); }

        static Block Parse(byte[] u)
        {
            long n = U32(u, 0), a = U32(u, 4), b = U32(u, 8), c = U32(u, 12), e = U32(u, 16), f = U32(u, 20);
            var r = new Block();
            for (int i = 0; i < n; i++)
            {
                long v = a + 36 * i;
                r.Tris.Add(new[] { ReadV(u, v), ReadV(u, v + 12), ReadV(u, v + 24) });
                r.Verts.Add(Sub(u, v, 36));
                r.Lens.Add(Sub(u, e + 12 * i, 12));
                r.Normals.Add(Sub(u, f + 12 * i, 12));
                r.Nrm.Add(ReadV(u, f + 12 * i));
            }
            for (long o = b; o < c; o += 36) r.Nodes.Add(Sub(u, o, 36));
            r.Index = new uint[(e - c) / 4];
            for (int i = 0; i < r.Index.Length; i++) r.Index[i] = U32(u, c + 4 * i);
            r.Tail = Sub(u, f + 12 * n, u.Length - (f + 12 * n));
            return r;
        }

        static V Cross(V[] p) { return (p[1] - p[0]).Cross(p[2] - p[0]); }

        static int Facing(Block b)
        {
            double sum = 0;
            for (int i = 0; i < b.Tris.Count; i++)
            {
                var x = Cross(b.Tris[i]);
                double len = x.Len;
                if (len > 0.01) sum += x.Dot(b.Nrm[i]) / len;
            }
            return sum >= 0 ? 1 : -1;
        }

        static string Key(V[] p)
        {
            long[] best = null;
            for (int s = 0; s < 3; s++)
            {
                var q = new long[9];
                for (int k = 0; k < 3; k++)
                {
                    V v = p[(s + k) % 3];
                    q[k * 3] = (long)Math.Round(v.X * 8);
                    q[k * 3 + 1] = (long)Math.Round(v.Y * 8);
                    q[k * 3 + 2] = (long)Math.Round(v.Z * 8);
                }
                if (best == null) { best = q; continue; }
                for (int i = 0; i < 9; i++)
                    if (q[i] != best[i]) { if (q[i] < best[i]) best = q; break; }
            }
            return string.Join(",", best);
        }

        static byte[] Floats(params double[] v)
        {
            var r = new byte[v.Length * 4];
            for (int i = 0; i < v.Length; i++)
                Array.Copy(BitConverter.GetBytes((float)v[i]), 0, r, i * 4, 4);
            return r;
        }

        static byte[] Rebuild(byte[] u, List<V[]> obj, int sign, string label)
        {
            var bl = Parse(u);
            var pool = new Dictionary<string, List<V[]>>();
            var order = new List<string>();
            foreach (var t in obj)
            {
                string k = Key(t);
                if (!pool.ContainsKey(k)) { pool[k] = new List<V[]>(); order.Add(k); }
                pool[k].Add(t);
            }
            var remap = new Dictionary<uint, uint>();
            var verts = new List<byte[]>();
            var lens = new List<byte[]>();
            var normals = new List<byte[]>();
            int removed = 0;
            for (int i = 0; i < bl.Tris.Count; i++)
            {
                List<V[]> l;
                if (pool.TryGetValue(Key(bl.Tris[i]), out l) && l.Count > 0) l.RemoveAt(l.Count - 1);
                else if (Cross(bl.Tris[i]).Dot(Cross(bl.Tris[i])) > 1e-4) { removed++; continue; }
                remap[(uint)i] = (uint)verts.Count;
                verts.Add(bl.Verts[i]); lens.Add(bl.Lens[i]); normals.Add(bl.Normals[i]);
            }
            var added = order.SelectMany(k => pool[k]).Where(p => Cross(p).Dot(Cross(p)) > 1e-4).ToList();
            if (added.Count == 0 && removed == 0) return u;

            var leaves = new SortedDictionary<int, List<uint>>();
            for (int k = 0; k < bl.Nodes.Count; k++)
            {
                var node = bl.Nodes[k];
                if (BitConverter.ToInt32(node, 16) != -1) continue;
                int start = BitConverter.ToInt32(node, 24), cnt = BitConverter.ToInt32(node, 28);
                var l = new List<uint>();
                for (int i = start; i < start + cnt; i++)
                {
                    uint ni;
                    if (remap.TryGetValue(bl.Index[i], out ni)) l.Add(ni);
                }
                leaves[k] = l;
            }
            Action<int, uint, V[]> push = null;
            push = (k, i, p) =>
            {
                if (leaves.ContainsKey(k)) { leaves[k].Add(i); return; }
                var node = bl.Nodes[k];
                var pn = ReadV(node, 0);
                double d = F32(node, 12);
                var s = p.Select(v => pn.X * v.X + pn.Y * v.Y + pn.Z * v.Z - d).ToArray();
                if (s.Max() >= -64) push(BitConverter.ToInt32(node, 16), i, p);
                if (s.Min() <= 64) push(BitConverter.ToInt32(node, 20), i, p);
            };
            foreach (var p in added)
            {
                push(0, (uint)verts.Count, p);
                var x = Cross(p);
                double len = x.Len;
                verts.Add(Floats(p[0].X, p[0].Y, p[0].Z, p[1].X, p[1].Y, p[1].Z, p[2].X, p[2].Y, p[2].Z));
                lens.Add(Floats((p[1] - p[0]).Len, (p[2] - p[1]).Len, (p[0] - p[2]).Len));
                normals.Add(Floats(sign * x.X / len, sign * x.Y / len, sign * x.Z / len));
            }
            var index = new List<byte>();
            foreach (var kv in leaves)
            {
                var node = bl.Nodes[kv.Key];
                Array.Copy(BitConverter.GetBytes(index.Count / 4), 0, node, 24, 4);
                Array.Copy(BitConverter.GetBytes(kv.Value.Count), 0, node, 28, 4);
                foreach (uint i in kv.Value) index.AddRange(BitConverter.GetBytes(i));
            }
            var pv = verts.SelectMany(x => x).ToArray();
            var pn2 = bl.Nodes.SelectMany(x => x).ToArray();
            var pl = lens.SelectMany(x => x).ToArray();
            var pr = normals.SelectMany(x => x).ToArray();
            uint a = 0x18, b = a + (uint)pv.Length, c = b + (uint)pn2.Length,
                 e = c + (uint)index.Count, f = e + (uint)pl.Length;
            var o = new List<byte>();
            foreach (uint h in new[] { (uint)verts.Count, a, b, c, e, f }) o.AddRange(BitConverter.GetBytes(h));
            o.AddRange(pv); o.AddRange(pn2); o.AddRange(index); o.AddRange(pl); o.AddRange(pr);
            o.AddRange(bl.Tail);
            while (o.Count % 4 != 0) o.Add(0);
            Console.WriteLine("{0}: removed={1} added={2} total={3} size 0x{4:X} -> 0x{5:X}",
                label, removed, added.Count, verts.Count, u.Length, o.Count);
            return o.ToArray();
        }

        // ── xcol ──
        public static void Extract(string input, string outFolder)
        {
            var files = Files(input);
            Directory.CreateDirectory(outFolder);
            int written = 0;
            foreach (var path in files)
            {
                foreach (var kv in Load(File.ReadAllBytes(path)))
                {
                    var bl = Parse(kv.Value);
                    int sign = Facing(bl);
                    string name = Path.GetFileNameWithoutExtension(path) +
                        (kv.Key < 0 ? "@COL.obj" : "@E" + kv.Key.ToString("D2") + ".obj");
                    using (var w = new StreamWriter(Path.Combine(outFolder, name), false, new UTF8Encoding(false)))
                    {
                        int n = 0;
                        foreach (var t in bl.Tris)
                        {
                            foreach (var p in sign < 0 ? new[] { t[0], t[2], t[1] } : t)
                                w.WriteLine(string.Format(CultureInfo.InvariantCulture,
                                    "v {0:F8} {1:F8} {2:F8}", p.X * SCALE, p.Y * SCALE, p.Z * SCALE));
                            w.WriteLine("f {0} {1} {2}", 3 * n + 1, 3 * n + 2, 3 * n + 3);
                            n++;
                        }
                    }
                    Console.WriteLine(name);
                    written++;
                }
            }
            Console.WriteLine("{0} collision OBJ files written", written);
        }

        // ── face fixing ──
        static List<V[]> ReadObj(string path)
        {
            var verts = new List<V>();
            var faces = new List<V[]>();
            foreach (var line in File.ReadAllLines(path))
            {
                var s = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (s.Length == 0) continue;
                if (s[0] == "v")
                    verts.Add(new V(double.Parse(s[1], CultureInfo.InvariantCulture),
                                    double.Parse(s[2], CultureInfo.InvariantCulture),
                                    double.Parse(s[3], CultureInfo.InvariantCulture)));
                else if (s[0] == "f" && s.Length >= 4)
                    faces.Add(s.Skip(1).Select(t =>
                    {
                        int i = int.Parse(t.Split('/')[0], CultureInfo.InvariantCulture);
                        return verts[i < 0 ? verts.Count + i : i - 1];
                    }).ToArray());
            }
            return faces;
        }

        static bool Same(V[] a, V[] b)
        {
            return a.Length == b.Length && a.All(p => b.Any(q =>
                Math.Abs(p.X - q.X) <= 0.02 && Math.Abs(p.Y - q.Y) <= 0.02 && Math.Abs(p.Z - q.Z) <= 0.02));
        }

        static V? Normal(V[] f)
        {
            var s = new V(0, 0, 0);
            for (int i = 1; i + 1 < f.Length; i++) s += (f[i] - f[0]).Cross(f[i + 1] - f[0]);
            double len = s.Len;
            if (len <= 1e-9) return null;
            return s * (1.0 / len);
        }

        static void FixFaces(List<V[]> orig, List<V[]> edit, string name)
        {
            var fresh = new List<int>();
            for (int i = 0; i < edit.Count; i++)
                if (!orig.Any(o => Same(edit[i], o))) fresh.Add(i);
            if (fresh.Count == 0) return;

            double up = 0;
            foreach (var f in orig)
            {
                var n = Normal(f);
                if (n != null && Math.Abs(n.Value.Y) > 0.9) up += n.Value.Y;
            }
            int sign = up >= 0 ? 1 : -1;

            var tris = new List<V[]>();
            var newFaces = fresh.Select(i => edit[i]).ToList();
            foreach (var f in newFaces)
                for (int i = 1; i + 1 < f.Length; i++)
                    tris.Add(new[] { f[0], f[i] - f[0], f[i + 1] - f[0] });

            var dirs = new V[48];
            for (int i = 0; i < 48; i++)
            {
                double y = 1 - 2 * (i + 0.5) / 48, r = Math.Sqrt(1 - y * y), a = i * 2.399963;
                dirs[i] = new V(r * Math.Cos(a), y, r * Math.Sin(a));
            }

            Func<V, V, bool> blocked = (o, d) =>
            {
                foreach (var t in tris)
                {
                    V p = d.Cross(t[2]);
                    double det = t[1].Dot(p);
                    if (Math.Abs(det) < 1e-10) continue;
                    V tv = o - t[0];
                    double u = tv.Dot(p) / det;
                    if (u < 0 || u > 1) continue;
                    V q = tv.Cross(t[1]);
                    double w = d.Dot(q) / det;
                    if (w < 0 || u + w > 1) continue;
                    if (t[2].Dot(q) / det > 0.002) return true;
                }
                return false;
            };

            var backs = new List<V[]>();
            int turned = 0, zero = 0;
            foreach (int i in fresh)
            {
                var face = edit[i];
                var n = Normal(face);
                if (n == null) { zero++; continue; }
                var c = new V(0, 0, 0);
                foreach (var p in face) c += p;
                c = c * (1.0 / face.Length);
                int[] total = new int[2], open = new int[2];
                foreach (var d in dirs)
                {
                    double dt = d.Dot(n.Value);
                    if (Math.Abs(dt) < 0.2) continue;
                    int side = dt > 0 ? 0 : 1;
                    total[side]++;
                    if (!blocked(c, d)) open[side]++;
                }
                double front = total[0] > 0 ? (double)open[0] / total[0] : 0;
                double back = total[1] > 0 ? (double)open[1] / total[1] : 0;
                if ((sign > 0 ? back : front) > (sign > 0 ? front : back))
                {
                    face = face.Reverse().ToArray();
                    edit[i] = face;
                    turned++;
                }
                if (front > 0.8 && back > 0.8 && newFaces.Count(f => Same(f, newFaces.First(g => Same(g, face)))) < 2)
                    backs.Add(face.Reverse().ToArray());
            }
            edit.AddRange(backs);
            Console.WriteLine("{0} your faces: {1} turned: {2} back sides added: {3} zero-size: {4}",
                name, fresh.Count, turned, backs.Count, zero);
        }

        // ── ccol ──
        static byte[] WriteContainer(byte[] d, Dictionary<int, byte[]> changed)
        {
            byte[] raw;
            if (changed.TryGetValue(-1, out raw)) return raw;
            if (changed.Count == 0) return d;
            int bas, count;
            var table = Table(d, out bas, out count);
            var repl = new Dictionary<long, byte[]>();
            foreach (var kv in changed)
            {
                long e = table[kv.Key];
                uint flag = U32(d, e), usize = U32(d, e + 4), psize = U32(d, e + 8), res = U32(d, e + 12);
                byte[] data = flag == 1 ? LzoStore(kv.Value) : kv.Value;
                if (flag == 1 || psize == usize) psize = (uint)data.Length;
                var o = new List<byte>();
                foreach (uint h in new[] { flag, (uint)kv.Value.Length, psize, res })
                    o.AddRange(BitConverter.GetBytes(h));
                o.AddRange(data);
                repl[e] = o.ToArray();
            }
            var starts = table.Values.Distinct().OrderBy(x => x).ToList();
            int align = 16;
            while (align > 1 && starts.Any(s => s % align != 0)) align /= 2;
            var buf = new List<byte>(Sub(d, 0, starts[0]));
            var moved = new Dictionary<long, long>();
            for (int i = 0; i < starts.Count; i++)
            {
                long e = starts[i], end = i + 1 < starts.Count ? starts[i + 1] : d.Length;
                moved[e] = buf.Count;
                byte[] r;
                if (repl.TryGetValue(e, out r))
                {
                    buf.AddRange(r);
                    while (buf.Count % align != 0) buf.Add(0);
                }
                else buf.AddRange(Sub(d, e, end - e));
            }
            long delta = buf.Count - d.Length;
            var res2 = buf.ToArray();
            for (int k = 0; k < count; k++)
            {
                long off = U32(d, bas + 4 * k), m;
                long val = -1;
                if (moved.TryGetValue(bas + off, out m)) val = m - bas;
                else if (off != 0 && bas + off > starts[starts.Count - 1]) val = off + delta;
                if (val >= 0) Array.Copy(BitConverter.GetBytes((uint)val), 0, res2, bas + 4 * k, 4);
            }
            if (d.Length % 2048 == 0 && res2.Length % 2048 != 0)
                Array.Resize(ref res2, (res2.Length / 2048 + 1) * 2048);
            return res2;
        }

        public static void Create(string objFolder, string original, string outFolder)
        {
            Func<string, string> full = p => Path.GetFullPath(p).TrimEnd('\\', '/').ToLowerInvariant();
            if (full(outFolder) == full(original) ||
                (File.Exists(original) && full(outFolder) == full(Path.GetDirectoryName(Path.GetFullPath(original)))))
                throw new ArgumentException("CHOOSE ANOTHER OUT FOLDER");

            var sources = Files(original).ToDictionary(
                f => Path.GetFileNameWithoutExtension(f), StringComparer.OrdinalIgnoreCase);
            var work = new Dictionary<string, List<Tuple<int, string>>>();
            foreach (var obj in Directory.GetFiles(objFolder)
                         .Where(f => f.EndsWith(".obj", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal))
            {
                string file = Path.GetFileName(obj), stem = null;
                int k = -1;
                int at = file.LastIndexOf('@');
                if (at >= 0)
                {
                    stem = file.Substring(0, at);
                    var m = Regex.Match(file.Substring(at + 1), @"^E(\d+)\.obj$", RegexOptions.IgnoreCase);
                    if (m.Success) k = int.Parse(m.Groups[1].Value);
                }
                else
                {
                    var m = Regex.Match(file, @"E(\d+)\.obj$", RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    string end = "_" + int.Parse(m.Groups[1].Value).ToString("D5");
                    var hits = sources.Keys.Where(s => s.EndsWith(end)).ToList();
                    if (hits.Count == 1) stem = hits[0];
                }
                if (stem == null || !sources.ContainsKey(stem))
                {
                    Console.WriteLine("SKIPPED, no original: " + file);
                    continue;
                }
                if (!work.ContainsKey(stem)) work[stem] = new List<Tuple<int, string>>();
                work[stem].Add(Tuple.Create(k, obj));
            }

            Directory.CreateDirectory(outFolder);
            int filesChanged = 0;
            foreach (var w in work)
            {
                string src = sources[w.Key], name = Path.GetFileName(src);
                byte[] d = File.ReadAllBytes(src);
                var blocks = Load(d);
                var changed = new Dictionary<int, byte[]>();
                foreach (var item in w.Value)
                {
                    byte[] u;
                    if (!blocks.TryGetValue(item.Item1, out u))
                    {
                        Console.WriteLine("SKIPPED, no original: " + Path.GetFileName(item.Item2));
                        continue;
                    }
                    var bl = Parse(u);
                    int sign = Facing(bl);
                    var origFaces = bl.Tris.Select(t => (sign < 0 ? new[] { t[0], t[2], t[1] } : t)
                        .Select(p => new V(Math.Round(p.X * SCALE, 8), Math.Round(p.Y * SCALE, 8),
                                           Math.Round(p.Z * SCALE, 8))).ToArray()).ToList();
                    var edit = ReadObj(item.Item2);
                    FixFaces(origFaces, edit, Path.GetFileName(item.Item2));
                    var tris = new List<V[]>();
                    foreach (var f in edit)
                    {
                        var p = f.Select(v => new V(v.X / SCALE, v.Y / SCALE, v.Z / SCALE)).ToArray();
                        for (int i = 1; i + 1 < p.Length; i++)
                            tris.Add(sign < 0 ? new[] { p[0], p[i + 1], p[i] } : new[] { p[0], p[i], p[i + 1] });
                    }
                    var nu = Rebuild(u, tris, sign, name);
                    if (!ReferenceEquals(nu, u)) changed[item.Item1] = nu;
                }
                var result = WriteContainer(d, changed);
                string dst = Path.Combine(outFolder, name);
                if (result.SequenceEqual(d))
                {
                    if (File.Exists(dst)) File.Delete(dst);
                    continue;
                }
                File.WriteAllBytes(dst, result);
                Console.WriteLine("wrote {0}  {1} -> {2} bytes", name, d.Length, result.Length);
                filesChanged++;
            }
            Console.WriteLine("{0} files changed", filesChanged);
        }
    }
}
