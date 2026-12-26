using System;
using System.Collections.Generic;
using System.Linq;

namespace HMSTHModdingTool.Crouch
{
    // ── what the user asked for (filled in by the option parser, Part 6) ──
    internal sealed class CrouchSpec
    {
        public bool Circle = true, R3;
        public int XMask, JMask, HMask;
        public bool Inside;
        public float[] JScale = { 0.15f, 0.55f, 1.0f };
        public float[] HScale = { 0.25f, 0.70f, 0.85f, 1.0f };
    }

    // ── what Detect() found in an ELF ──
    internal sealed class CrouchInfo
    {
        public string Mode;                 // clean / final / other crouch build / unknown
        public bool Circle, R3, Pause, Inside;
        public int Hold, Unlock, XMask, JMask, HMask, Cf, Sf, Bf;
        public string Lock;                 // null, all, bits, analog
        public float[] HScale, JScale;
    }

    internal sealed class AdSite
    {
        public int A; public uint Orig, New;
        public AdSite(int a, uint o, uint n) { A = a; Orig = o; New = n; }
    }

    internal sealed class AdBlk
    {
        public int A; public uint[] W;
        public AdBlk(int a, uint[] w) { A = a; W = w; }
    }

    internal sealed class AdCtx
    {
        public int A; public uint W;
        public AdCtx(int a, uint w) { A = a; W = w; }
    }

    internal sealed class AdState
    {
        public string S;
        public List<string> Bad = new List<string>();
    }

    // One add-on = sites (word swaps), blocks (code written into empty cave space),
    // ctx (words that must already be in place before it may be applied).
    internal sealed class CrouchAddon
    {
        public string Name;
        public List<AdSite> Sites = new List<AdSite>();
        public List<AdBlk> Blocks = new List<AdBlk>();
        public List<AdCtx> Ctx = new List<AdCtx>();
        public Dictionary<int, uint> Alt = new Dictionary<int, uint>();
        public HashSet<int> Wild = new HashSet<int>();
        public Dictionary<int, uint[]> NoLock = new Dictionary<int, uint[]>();
        public bool Optional, Lock2Only, Fence;
        public string Note;

        public CrouchAddon(string name) { Name = name; }
        public CrouchAddon Site(int a, uint o, uint n) { Sites.Add(new AdSite(a, o, n)); return this; }
        public CrouchAddon Block(int a, params uint[] w) { Blocks.Add(new AdBlk(a, w)); return this; }
        public CrouchAddon Need(int a, uint w) { Ctx.Add(new AdCtx(a, w)); return this; }
        public CrouchAddon AltW(int a, uint w) { Alt[a] = w; return this; }
        public CrouchAddon WildW(int a) { Wild.Add(a); return this; }
        public CrouchAddon NoLockW(int a, uint expect, uint repl) { NoLock[a] = new[] { expect, repl }; return this; }

        public CrouchAddon Clone()
        {
            var c = new CrouchAddon(Name);
            foreach (var s in Sites) c.Sites.Add(new AdSite(s.A, s.Orig, s.New));
            foreach (var k in Blocks) c.Blocks.Add(new AdBlk(k.A, (uint[])k.W.Clone()));
            foreach (var x in Ctx) c.Ctx.Add(new AdCtx(x.A, x.W));
            foreach (var kv in Alt) c.Alt[kv.Key] = kv.Value;
            foreach (var w in Wild) c.Wild.Add(w);
            foreach (var kv in NoLock) c.NoLock[kv.Key] = (uint[])kv.Value.Clone();
            c.Optional = Optional; c.Lock2Only = Lock2Only; c.Fence = Fence; c.Note = Note;
            return c;
        }
    }

    internal static partial class CrouchPatch
    {
        // ───────────────────────── the add-on table (order matters) ─────────────────────────
        private static List<CrouchAddon> _addons;
        internal static List<CrouchAddon> ADDONS
        {
            get { if (_addons == null) _addons = MakeAddons(); return _addons; }
        }

        private static uint JW(int addr) { return 0x08000000u | (uint)(addr >> 2); }
        private static uint JALW(int addr) { return 0x0C000000u | (uint)(addr >> 2); }

        private static List<CrouchAddon> MakeAddons()
        {
            var L = new List<CrouchAddon>();

            // 1 ─ Start/pause while crouched: stand-up block
            L.Add(new CrouchAddon("pause stand-up block")
                .Site(0x190564, 0x0C04E338, 0x0C090400)
                .Site(0x190654, 0x0C04E338, 0x0C090400)
                .Block(0x241000, 0x3C080024, 0x8D080800, 0x15000003, 0x00000000,
                                 0x0804E338, 0x00000000, 0x03E00008, 0x00000000)
                .AltW(0x241010, 0x08090540)
                .Need(0x190568, 0).Need(0x190658, 0));

            // 2 ─ pause idle-reset block
            L.Add(new CrouchAddon("pause idle-reset block")
                .Site(0x240A74, 0x15CF0005, 0x15CF0172)
                .Block(0x241040, 0x978F8860, 0x25EDFFF9, 0x2DAD0002, 0x15A0FE8B, 0x00000000,
                                 0x25EDFFF1, 0x2DAD0002, 0x15A0FE87, 0x00000000, 0x080902A3, 0x00000000)
                .Need(0x240A7C, 0x7BBF0030).Need(0x240A8C, 0x270EFFE9));

            // 3 ─ Start on the horse
            L.Add(new CrouchAddon("horse pause")
                .Site(0x190528, 0x1064001C, 0)
                .Need(0x190524, 0x24040080).Need(0x19052C, 0).Need(0x19059C, 0x24040003));

            // 4 ─ item apply-on-close block
            L.Add(new CrouchAddon("item apply-on-close block")
                .NoLockW(0x241108, 0x1500000A, 0)
                .Site(0x19CAD4, 0x93828950, 0x08090440)
                .Block(0x241100, 0x3C080024, 0x8D080800, 0x1500000A, 0x00000000,
                                 0x3C080083, 0x8D084050, 0x31080080, 0x15000005, 0x00000000,
                                 0x93828950, 0x304300FF, 0x080672B7, 0x00000000, 0x080672EC, 0x00000000)
                .Need(0x19CACC, 0x14620038).Need(0x19CAD8, 0x304300FF)
                .Need(0x19CADC, 0x240200FF).Need(0x19CBB0, 0xA7808860));

            // 5 ─ item window reject
            L.Add(new CrouchAddon("item window reject")
                .NoLockW(0x241210, 0x15000006, 0)
                .Site(0x1E26A0, 0x27BDFFA0, 0x08090480)
                .Site(0x1E26A4, 0x7FBF0040, 0)
                .Block(0x241200, 0x27BDFFA0, 0x7FBF0040, 0x3C080024, 0x8D080800,
                                 0x15000006, 0x00000000, 0x3C080083, 0x8D084050,
                                 0x31080080, 0x1100000D, 0x00000000, 0x8F888B08,
                                 0x81090004, 0x15200009, 0x00000000, 0x8109000A,
                                 0x05200004, 0x00000000, 0x8109000B, 0x05210003,
                                 0x00000000, 0x080789C8, 0x00000000, 0x080789AA, 0x00000000));

            // 6 ─ --sound-all (optional)
            {
                var ad = new CrouchAddon("--sound-all")
                    .WildW(0x24130C)
                    .Site(0x240E30, 0x3C0C0026, 0x080904C0)
                    .Site(0x240E34, 0x358CF300, 0)
                    .Block(0x241300, 0x3C080026, 0x3508F540, 0x8D090000, 0x312900CF,
                                     0x3C0A0024, 0x354A13F0, 0x8D4B0000, 0xAD490000,
                                     0x01605827, 0x012B4824, 0x11200014, 0x00000000,
                                     0x27BDFF90, 0x7FBF0000, 0x7FA40010, 0x7FA50020,
                                     0x7FA60030, 0x7FA70040, 0x7FA20050, 0x7FA30060,
                                     0x24040003, 0x0C0863A8, 0x00000000, 0x7BBF0000,
                                     0x7BA40010, 0x7BA50020, 0x7BA60030, 0x7BA70040,
                                     0x7BA20050, 0x7BA30060, 0x27BD0070, 0x3C0C0026,
                                     0x358CF300, 0x0809038E, 0x00000000)
                    .Block(0x2413F0, 0x00000000)
                    .Need(0x240E08, 0x8D090000).Need(0x240F18, 0x08063616);
                ad.Optional = true;
                ad.Note = "needs the lock code with --lock-set all or analog";
                L.Add(ad);
            }

            // 7 ─ the horse goes idle when the pause menu / map opens
            L.Add(new CrouchAddon("horse idle on pause")
                .Site(0x241010, 0x0804E338, 0x08090540)
                .Block(0x241500, 0x27BDFFE0, 0x7FBF0000, 0x0C04E338, 0x00000000,
                                 0x3C080083, 0x8D084050, 0x31080080, 0x11000004, 0x00000000,
                                 0x24040011, 0x0C04E338, 0x00000000, 0x7BBF0000, 0x27BD0020,
                                 0x03E00008, 0x00000000)
                .Need(0x190564, 0x0C090400).Need(0x190654, 0x0C090400)
                .Need(0x241000, 0x3C080024).Need(0x241014, 0));

            // 8 ─ idle timer reset (the idle-pose fix)
            L.Add(new CrouchAddon("idle timer reset (crouch)")
                .Site(IDLE_HOOK, IDLE_HOOK_ORIG, JW(IDLE_RST))
                .Block(IDLE_RST, BuildIdleReset())
                .Need(IDLE_HOOK + 4, 0x3042FFFF));

            // 9 ─ --no-fence-jump
            {
                var ad = new CrouchAddon("--no-fence-jump");
                foreach (int a in new[] { 0x19A71C, 0x19A754, 0x19A790, 0x19A7B0, 0x19A7D0 })
                    ad.Site(a, 0x0C066CA4, 0);
                ad.Need(0x19A720, 0).Need(0x19A724, 0x100002D3)
                  .Need(0x19A758, 0).Need(0x19A75C, 0x100002C5)
                  .Need(0x19A794, 0).Need(0x19A798, 0x100002B6)
                  .Need(0x19A7B4, 0).Need(0x19A7B8, 0x100002AE)
                  .Need(0x19A7D4, 0).Need(0x19A7D8, 0x100002A6);
                ad.Fence = true;
                L.Add(ad);
            }

            // 10 ─ --lock2 (must stay LAST)
            {
                var ad = new CrouchAddon("--lock2")
                    .Site(0x240E00, 0x3C080024, JW(LOCK2_CAVE))
                    .Site(0x240E04, 0x35080800, 0)
                    .Block(LOCK2_CAVE, BuildLock2())
                    .Need(0x240E08, 0x8D090000);
                ad.Lock2Only = true;
                L.Add(ad);
            }
            return L;
        }

        // ───────────────────────── variants ─────────────────────────
        internal static CrouchAddon SoundVariant(CrouchAddon ad, int mask)
        {
            var c = ad.Clone();
            AdBlk blk = c.Blocks.FirstOrDefault(k => k.A == 0x241300);
            if (blk == null || (blk.W[3] >> 16) != 0x3129)
                throw Abort("INTERNAL: sound block word 3 is not 'andi t1,t1,mask'");
            blk.W[3] = 0x31290000u | (uint)(mask & 0xFFFF);
            return c;
        }

        internal static CrouchAddon NoLockVariant(CrouchAddon ad)
        {
            var c = ad.Clone();
            foreach (var kv in ad.NoLock)
            {
                AdBlk blk = c.Blocks.FirstOrDefault(k => kv.Key >= k.A && kv.Key < k.A + 4 * k.W.Length);
                if (blk == null) throw Abort("INTERNAL: no-lock word " + kv.Key.ToString("X6") + " is outside the blocks");
                int i = (kv.Key - blk.A) / 4;
                if (blk.W[i] != kv.Value[0])
                    throw Abort("INTERNAL: no-lock word at " + kv.Key.ToString("X6") + " is not the expected one");
                blk.W[i] = kv.Value[1];
            }
            return c;
        }

        internal static List<KeyValuePair<CrouchAddon, string>> Variants(CrouchAddon ad)
        {
            var r = new List<KeyValuePair<CrouchAddon, string>>();
            r.Add(new KeyValuePair<CrouchAddon, string>(ad, ""));
            if (ad.Optional)
                r.Add(new KeyValuePair<CrouchAddon, string>(SoundVariant(ad, 0x008F), " (Cross reject sound OFF)"));
            if (ad.NoLock.Count > 0)
                r.Add(new KeyValuePair<CrouchAddon, string>(NoLockVariant(ad), " (no lock: horse only)"));
            return r;
        }

        // ───────────────────────── add-on state / apply / strip ─────────────────────────
        private static bool WordOk(CrouchAddon ad, int a, uint x, uint w)
        {
            if (x == w) return true;
            uint alt;
            if (ad.Alt.TryGetValue(a, out alt) && x == alt) return true;
            if (ad.Wild.Contains(a) && (x >> 16) == (w >> 16)) return true;
            return false;
        }

        // "clean" / "patched" / "other" / "ctx" (ctx = context words are not as expected, Bad lists them)
        internal static AdState AddonState(Img b, CrouchAddon ad)
        {
            var r = new AdState();
            foreach (var c in ad.Ctx)
            {
                uint x = b.Rd(c.A);
                if (x != c.W) r.Bad.Add(c.A.ToString("X6") + "=" + x.ToString("X8") + " (expected " + c.W.ToString("X8") + ")");
            }
            if (r.Bad.Count > 0) { r.S = "ctx"; return r; }

            bool clean = true, patched = true;
            foreach (var s in ad.Sites)
            {
                uint x = b.Rd(s.A);
                if (x != s.Orig) clean = false;
                if (x != s.New) patched = false;
            }
            foreach (var k in ad.Blocks)
                for (int i = 0; i < k.W.Length; i++)
                {
                    int a = k.A + 4 * i;
                    uint x = b.Rd(a);
                    if (x != 0) clean = false;
                    if (!WordOk(ad, a, x, k.W[i])) patched = false;
                }
            r.S = clean ? "clean" : (patched ? "patched" : "other");
            return r;
        }

        internal static string AddonLabel(Img b, CrouchAddon ad)
        {
            foreach (var v in Variants(ad))
            {
                if (AddonState(b, v.Key).S == "patched")
                {
                    if (ad.Wild.Count > 0)
                        return "patched (sound mask 0x" + (b.Rd(ad.Wild.Min()) & 0xFFFF).ToString("X4") + ")";
                    return "patched" + v.Value;
                }
            }
            return AddonState(b, ad).S;
        }

        internal static void AddonApply(Img b, CrouchAddon ad)
        {
            foreach (var k in ad.Blocks)
                for (int i = 0; i < k.W.Length; i++) b.Wr(k.A + 4 * i, k.W[i]);
            foreach (var s in ad.Sites) b.Wr(s.A, s.New);
        }

        internal static void AddonStrip(Img b, CrouchAddon ad)
        {
            foreach (var s in ad.Sites) b.Wr(s.A, s.Orig);
            foreach (var k in ad.Blocks)
                for (int i = 0; i < k.W.Length; i++) b.Wr(k.A + 4 * i, 0);
        }

        internal static void StripAddons(Img b)
        {
            for (int n = ADDONS.Count - 1; n >= 0; n--)
            {
                foreach (var v in Variants(ADDONS[n]))
                {
                    if (AddonState(b, v.Key).S == "patched")
                    {
                        AddonStrip(b, v.Key);
                        break;
                    }
                }
            }
        }

        // ───────────────────────── hook recognition ─────────────────────────
        internal static bool IsOurs(uint w)
        {
            if ((w >> 26) != 2) return false;                 // j
            long t = (long)(w & 0x3FFFFFF) << 2;
            return t >= ZERO_LO && t < ZERO_HI;
        }

        internal static bool IsOursJal(uint w)
        {
            if ((w >> 26) != 3) return false;                 // jal
            long t = (long)(w & 0x3FFFFFF) << 2;
            return t >= ZERO_LO && t < ZERO_HI;
        }

        // The guard sites: VA -> original word. (Part 3 holds GSITES.)
        private static List<KeyValuePair<int, uint>> GSiteList()
        {
            var l = new List<KeyValuePair<int, uint>>();
            foreach (GSite s in GSITES)
                l.Add(new KeyValuePair<int, uint>(s.Hook, s.HOrig));
            return l;
        }

        internal static bool RegionZero(Img b)
        {
            int lo = Fo(ZERO_LO), hi = Fo(ZERO_HI);
            for (int i = lo; i < hi; i++) if (b.D[i] != 0) return false;
            return true;
        }

        // Takes any earlier crouch build of this tool back to the original code.
        // Returns true if the input was a crouch build of ours.
        internal static bool Normalize(Img b)
        {
            if (GState(b) == "bad")
                throw Abort("not the USA SLUS_202.51 ELF (size " + b.Len + ", expected " + ELF_SIZE +
                            ", original or grown by this tool)");

            bool ours = CamStrip(b);
            if (GState(b) == "grown")
            {
                GUngrow(b);
                ours = true;
            }

            for (int i = 0; i < HOOK_VA.Length; i++)
            {
                uint cur = b.Rd(HOOK_VA[i]);
                if (cur == HOOK_ORIG[i]) continue;
                if (IsOurs(cur)) { b.Wr(HOOK_VA[i], HOOK_ORIG[i]); ours = true; }
                else throw Abort("unexpected word " + cur.ToString("X8") + " at " + HOOK_VA[i].ToString("X6") +
                                 ". Use the original ELF, SLUS_202.51_OLD_02.");
            }

            uint jc = b.Rd(JHOOK_VA);
            if (jc != JHOOK_ORIG)
            {
                if (IsOursJal(jc)) { b.Wr(JHOOK_VA, JHOOK_ORIG); ours = true; }
                else throw Abort("unexpected word " + jc.ToString("X8") + " at " + JHOOK_VA.ToString("X6") +
                                 ". Use the original ELF, SLUS_202.51_OLD_02.");
            }
            uint sc = b.Rd(SHOOK_VA);
            if (sc != SHOOK_ORIG)
            {
                if (IsOursJal(sc)) { b.Wr(SHOOK_VA, SHOOK_ORIG); ours = true; }
                else throw Abort("unexpected word " + sc.ToString("X8") + " at " + SHOOK_VA.ToString("X6") +
                                 ". Use the original ELF, SLUS_202.51_OLD_02.");
            }

            foreach (var g in GSiteList())
            {
                uint cur = b.Rd(g.Key);
                if (cur == g.Value) continue;
                // accepts a j or a jal into the cave area
                if (IsOurs(cur) || IsOursJal(cur)) { b.Wr(g.Key, g.Value); ours = true; }
                else throw Abort("unexpected word " + cur.ToString("X8") + " at " + g.Key.ToString("X6") +
                                 ". Use the original ELF, SLUS_202.51_OLD_02.");
            }

            if (ours) b.RangeZero(Fo(ZERO_LO), Fo(ZERO_MID));

            if (!RegionZero(b))
                throw Abort("cave area " + ZERO_LO.ToString("X6") + ".." + ZERO_HI.ToString("X6") +
                            " is not empty and is not a crouch build of this tool.");

            for (int i = 0; i < SAN_VA.Length; i++)
            {
                uint x = b.Rd(SAN_VA[i]);
                if (x != SAN_W[i])
                    throw Abort("code at " + SAN_VA[i].ToString("X6") + " is " + x.ToString("X8") +
                                ", expected " + SAN_W[i].ToString("X8") + " (wrong ELF?)");
            }
            return ours;
        }

        // ───────────────────────── install / detect ─────────────────────────
        internal static Dictionary<int, uint> HookWords(int jmask)
        {
            var d = new Dictionary<int, uint>();
            d[0x12E174] = JW(PAD_CODE);
            d[0x123954] = JW(ANIM_CAVE);
            d[0x18D854] = JW(STUB);
            if (jmask != 0)
            {
                d[JHOOK_VA] = JALW(MODE4_CODE);
                d[SHOOK_VA] = JALW(SCENE_WRAP);
            }
            return d;
        }

        internal static void Install(Img b, CrouchSpec sp, int hold, int cf, int sf, int bf,
                                     string lockset, int unlock, bool pause)
        {
            var cv = Caves(sp.Circle, sp.R3, hold, lockset, pause, sp.XMask, sp.JMask, sp.Inside, sp.HMask, sf == 0);
            foreach (var kv in cv)
                for (int i = 0; i < kv.Value.Length; i++) b.Wr(kv.Key + 4 * i, kv.Value[i]);

            b.Wr(DATA + 4, (uint)cf);
            b.Wr(DATA + 8, (uint)sf);
            b.Wr(DATA + 0x14, (uint)bf);
            if (lockset != null) b.Wr(DATA + 0x24, (uint)unlock);
            if (sp.XMask != 0) b.Wr(DATA + 0x60, (uint)sp.XMask);
            if (sp.JMask != 0)
            {
                b.Wr(DATA + 0x64, (uint)sp.JMask);
                b.Wr(DATA + 0x68, sp.Inside ? 1u : 0u);
                b.Wr(DATA + 0x6C, (uint)sp.HMask);
                for (int k = 0; k < 3; k++) b.Wr(DATA + 0x50 + 4 * k, Fbits(sp.JScale[k]));
                if (sp.HMask != 0)
                    for (int k = 0; k < 4; k++) b.Wr(DATA + 0xC0 + 4 * k, Fbits(sp.HScale[k]));
            }
            foreach (var kv in HookWords(sp.JMask)) b.Wr(kv.Key, kv.Value);
            if (sp.JMask != 0)
                foreach (var kv in GuardWords()) b.Wr(kv.Key, kv.Value);
        }

        // The gate counter (hold) is the immediate of the first "addiu v1,zero,N"-style word in the stub.
        internal static int StubHold(Img b)
        {
            for (int a = STUB; a < STUB_END; a += 4)
            {
                uint w = b.Rd(a);
                if ((w >> 16) == 0x2403) return (int)(w & 0xFFFF);
            }
            return -1;
        }

        private static bool CavesMatch(Img b, SortedDictionary<int, uint[]> cv)
        {
            foreach (var kv in cv)
                for (int i = 0; i < kv.Value.Length; i++)
                    if (b.Rd(kv.Key + 4 * i) != kv.Value[i]) return false;
            return true;
        }

        internal static CrouchInfo Detect(Img b)
        {
            var r = new CrouchInfo();

            bool allOrig = true;
            for (int i = 0; i < HOOK_VA.Length; i++)
                if (b.Rd(HOOK_VA[i]) != HOOK_ORIG[i]) allOrig = false;
            if (b.Rd(JHOOK_VA) != JHOOK_ORIG) allOrig = false;
            if (b.Rd(SHOOK_VA) != SHOOK_ORIG) allOrig = false;
            foreach (var g in GSiteList())
                if (b.Rd(g.Key) != g.Value) allOrig = false;
            if (allOrig)
            {
                r.Mode = RegionZero(b) ? "clean" : "unknown";
                return r;
            }

            uint xm = b.Rd(DATA + 0x60), jm = b.Rd(DATA + 0x64), ins = b.Rd(DATA + 0x68);
            uint hm = b.Rd(DATA + 0x6C), old = b.Rd(DATA + 0x70);
            if (xm > 0xFFFF || jm > 0xFFFF || hm > 0xFFFF || ins > 1 || old != 0 || (hm != 0 && jm == 0))
            {
                r.Mode = "unknown";
                return r;
            }
            int xmask = (int)xm, jmask = (int)jm, hmask = (int)hm;

            bool hooksOk = true;
            foreach (var kv in HookWords(jmask))
                if (b.Rd(kv.Key) != kv.Value) hooksOk = false;
            if (jmask != 0)
            {
                foreach (var kv in GuardWords())
                    if (b.Rd(kv.Key) != kv.Value) hooksOk = false;
            }
            else
            {
                foreach (var g in GSiteList())
                    if (b.Rd(g.Key) != g.Value) hooksOk = false;
            }
            if (!hooksOk) { r.Mode = "unknown"; return r; }

            bool tb = b.Rd(DATA + 8) == 0;

            int hold = StubHold(b);
            if (hold >= 0)
            {
                string[] locks = { null, "all", "bits", "analog" };
                bool[][] pairs = { new[] { true, true }, new[] { true, false },
                                   new[] { false, true }, new[] { false, false } };
                foreach (string lk in locks)
                {
                    bool[] ps = lk != null ? new[] { false, true } : new[] { false };
                    foreach (bool p in ps)
                        foreach (var pr in pairs)
                        {
                            var cv = Caves(pr[0], pr[1], hold, lk, p, xmask, jmask, ins != 0, hmask, tb);
                            if (!CavesMatch(b, cv)) continue;
                            r.Mode = "final";
                            r.Circle = pr[0]; r.R3 = pr[1];
                            r.Hold = hold; r.Lock = lk;
                            r.Unlock = (int)b.Rd(DATA + 0x24);
                            r.Pause = p;
                            r.XMask = xmask; r.JMask = jmask; r.Inside = ins != 0; r.HMask = hmask;
                            r.Cf = (int)b.Rd(DATA + 4);
                            r.Sf = (int)b.Rd(DATA + 8);
                            r.Bf = (int)b.Rd(DATA + 0x14);
                            r.HScale = new float[4];
                            for (int k = 0; k < 4; k++) r.HScale[k] = Bitsf(b.Rd(DATA + 0xC0 + 4 * k));
                            r.JScale = new float[3];
                            for (int k = 0; k < 3; k++) r.JScale[k] = Bitsf(b.Rd(DATA + 0x50 + 4 * k));
                            return r;
                        }
                }
            }
            r.Mode = "other crouch build";
            return r;
        }
    }
}
