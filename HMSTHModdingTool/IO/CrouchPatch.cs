using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HMSTHModdingTool.Crouch
{
    // Everything the command line can say (filled in by Parse).
    internal sealed class CrouchOptions
    {
        public List<string> Pos = new List<string>();
        public CrouchSpec Spec = new CrouchSpec();
        public string ButtonText = "circle";
        public int Hold = 8, Cf = 60, Sf = 36, Bf = 10, Unlock = 36;
        public string Lock;                       // null, all, bits, analog
        public bool Pause = true;
        public bool Lock2, SoundAll, SoundNoCross, NoHorsePause, NoFence, KeepFence, NoGrid;
        public int GateFoot = 3, GateHorse = 5;
        public bool GateGiven, NoGate, NoFix;
    }

    internal static partial class CrouchPatch
    {
        // ───────────────────────── buttons ─────────────────────────
        private static readonly string[] PB_N = { "l2", "r2", "l1", "r1", "circle", "cross", "square", "l3", "r3", "up", "right", "down", "left" };
        private static readonly int[] PB_V = { 0x1, 0x2, 0x4, 0x8, 0x20, 0x40, 0x80, 0x200, 0x400, 0x1000, 0x2000, 0x4000, 0x8000 };
        private static readonly string[] PB_REFUSED = { "triangle", "start", "select" };

        private static CultureInfo Inv { get { return CultureInfo.InvariantCulture; } }

        internal static int BtnMask(string tok, string what)
        {
            string t = tok.Trim().ToLowerInvariant();
            int i = Array.IndexOf(PB_N, t);
            if (i >= 0) return PB_V[i];
            if (Array.IndexOf(PB_REFUSED, t) >= 0)
                throw Abort(t + " cannot be the " + what + " button (Triangle = camera centre, Start = pause, Select = map)");
            if (t.StartsWith("0x"))
            {
                int v;
                if (int.TryParse(t.Substring(2), NumberStyles.HexNumber, Inv, out v)
                    && v > 0 && v <= 0x8000 && (v & (v - 1)) == 0 && (v & 0x910) == 0)
                    return v;
            }
            throw Abort("unknown button '" + tok + "' for " + what + ". Use one of: " + string.Join(", ", PB_N) +
                        ", or a single-bit hex mask like 0x200");
        }

        internal static string NamesOf(int mask)
        {
            List<string> n = new List<string>();
            for (int i = 0; i < PB_N.Length; i++) if ((mask & PB_V[i]) != 0) n.Add(PB_N[i]);
            return n.Count == 0 ? "-" : string.Join("+", n.ToArray());
        }

        internal static string BtnLabel(bool circle, bool r3, int xmask)
        {
            List<string> n = new List<string>();
            if (circle) n.Add("circle");
            if (r3) n.Add("r3");
            if (xmask != 0) n.Add(NamesOf(xmask));
            return string.Join("+", n.ToArray());
        }

        // ───────────────────────── text helpers ─────────────────────────
        private static string F2(float v) { return v.ToString("0.00", Inv); }
        private static string Pad(string s, int n) { return s.Length >= n ? s : s + new string(' ', n - s.Length); }

        internal static string Describe(int cf, int sf, int bf)
        {
            if (cf == 0 && sf == 0) return "TBAG mode (no locks, no buffer: every press toggles instantly)";
            return "crouch lock=" + cf + " stand lock=" + sf + " buffer=" + bf + " frames";
        }

        internal static string LockDesc(string lk, int unlock, bool pause)
        {
            if (lk == null) return "off";
            return "ON (" + lk + ", unlock " + unlock + " frames, Start/Select " + (pause ? "free" : "locked") + ", Triangle free)";
        }

        internal static string JumpDesc(int jmask, int hmask, float[] js, float[] hs, bool inside)
        {
            if (jmask == 0) return "off";
            string s = "ON button=" + NamesOf(jmask) + "  scale idle=" + F2(js[0]) + " walk=" + F2(js[1]) + " run=" + F2(js[2]) +
                       "  indoors=" + (inside ? "allowed (indoor height fix)" : "blocked") +
                       "  jump only when standing on something (no stacking)";
            if (hmask != 0)
                s += "  horse: button=" + NamesOf(hmask) + " distance idle=" + F2(hs[0]) + " walk=" + F2(hs[1]) +
                     " trot=" + F2(hs[2]) + " run=" + F2(hs[3]) + " (height = game's own)";
            else s += "  horse: off";
            return s;
        }

        // ───────────────────────── option parsing ─────────────────────────
        private static string OptVal(string[] a, ref int i, string opt)
        {
            if (i + 1 >= a.Length) throw Abort(opt + " needs a value");
            i++;
            return a[i];
        }

        private static int OptInt(string[] a, ref int i, string opt)
        {
            string s = OptVal(a, ref i, opt).Trim();
            int v;
            bool ok = s.StartsWith("0x") || s.StartsWith("0X")
                ? int.TryParse(s.Substring(2), NumberStyles.HexNumber, Inv, out v)
                : int.TryParse(s, NumberStyles.Integer, Inv, out v);
            if (!ok) throw Abort(opt + " needs a whole number, got '" + s + "'");
            return v;
        }

        private static float OptFloat(string[] a, ref int i, string opt)
        {
            string s = OptVal(a, ref i, opt).Trim();
            float v;
            if (!float.TryParse(s, NumberStyles.Float, Inv, out v)) throw Abort(opt + " needs a number, got '" + s + "'");
            if (v < 0.0f || v > 1.5f) throw Abort(opt + " must be 0.0..1.5");
            return v;
        }

        private static bool LooksLikeButton(string t)
        {
            t = t.ToLowerInvariant();
            return Array.IndexOf(PB_N, t) >= 0 || Array.IndexOf(PB_REFUSED, t) >= 0 || t.StartsWith("0x");
        }

        internal static CrouchOptions Parse(string[] a)
        {
            CrouchOptions o = new CrouchOptions();
            CrouchSpec sp = o.Spec;
            string jump = null, hbutton = null;
            bool jumpOpt = false, noHorseJump = false, horseScaleSet = false;
            bool tbag = false;

            for (int i = 0; i < a.Length; i++)
            {
                string t = a[i];
                if (!t.StartsWith("--")) { o.Pos.Add(t); continue; }
                string k = t.ToLowerInvariant();
                switch (k)
                {
                    case "--tbag": tbag = true; break;
                    case "--lock": case "--lock-move": if (o.Lock == null) o.Lock = "all"; break;
                    case "--lock2": o.Lock2 = true; if (o.Lock == null) o.Lock = "all"; break;
                    case "--allow-pause": o.Pause = true; if (o.Lock == null) o.Lock = "all"; break;
                    case "--lock-pause": o.Pause = false; break;
                    case "--lock-set":
                        {
                            string v = OptVal(a, ref i, k).ToLowerInvariant();
                            if (v != "all" && v != "bits" && v != "analog") throw Abort("--lock-set must be all, bits or analog");
                            o.Lock = v; break;
                        }
                    case "--sound-all": o.SoundAll = true; break;
                    case "--sound-no-cross": o.SoundNoCross = true; break;
                    case "--no-horse-pause": o.NoHorsePause = true; break;
                    case "--no-fence-jump": o.NoFence = true; break;
                    case "--keep-fence-jump": o.KeepFence = true; break;
                    case "--jump":
                        if (i + 1 < a.Length && LooksLikeButton(a[i + 1])) { i++; jump = a[i]; }
                        else jump = "l3";
                        break;
                    case "--jump-nogrid": o.NoGrid = true; break;
                    case "--jump-inside": sp.Inside = true; jumpOpt = true; break;
                    case "--no-horse-jump": noHorseJump = true; jumpOpt = true; break;
                    case "--horse-button": hbutton = OptVal(a, ref i, k); jumpOpt = true; break;
                    case "--horse-jump":
                        throw Abort("--horse-jump was replaced by --horse-idle / --horse-walk / --horse-trot / --horse-run");
                    case "--horse-idle": sp.HScale[0] = OptFloat(a, ref i, k); horseScaleSet = jumpOpt = true; break;
                    case "--horse-walk": sp.HScale[1] = OptFloat(a, ref i, k); horseScaleSet = jumpOpt = true; break;
                    case "--horse-trot": sp.HScale[2] = OptFloat(a, ref i, k); horseScaleSet = jumpOpt = true; break;
                    case "--horse-run": sp.HScale[3] = OptFloat(a, ref i, k); horseScaleSet = jumpOpt = true; break;
                    case "--jump-idle": sp.JScale[0] = OptFloat(a, ref i, k); jumpOpt = true; break;
                    case "--jump-walk": sp.JScale[1] = OptFloat(a, ref i, k); jumpOpt = true; break;
                    case "--jump-run": sp.JScale[2] = OptFloat(a, ref i, k); jumpOpt = true; break;
                    case "--button": o.ButtonText = OptVal(a, ref i, k); break;
                    case "--hold": o.Hold = OptInt(a, ref i, k); break;
                    case "--crouch-frames": o.Cf = OptInt(a, ref i, k); break;
                    case "--stand-frames": o.Sf = OptInt(a, ref i, k); break;
                    case "--buffer-frames": o.Bf = OptInt(a, ref i, k); break;
                    case "--unlock-frames": o.Unlock = OptInt(a, ref i, k); break;
                    case "--gate-foot":
                        o.GateFoot = OptInt(a, ref i, k); o.GateGiven = true;
                        if (o.GateFoot < 1 || o.GateFoot > 8) throw Abort("--gate-foot must be 1..8");
                        break;
                    case "--gate-horse":
                        o.GateHorse = OptInt(a, ref i, k); o.GateGiven = true;
                        if (o.GateHorse < 1 || o.GateHorse > 8) throw Abort("--gate-horse must be 1..8");
                        break;
                    case "--no-jump-gate": o.NoGate = true; break;
                    case "--no-exit-fix": o.NoFix = true; break;
                    default: throw Abort("unknown option " + t);
                }
            }

            if (tbag) { o.Cf = 0; o.Sf = 0; o.Bf = 0; }
            if (o.Cf < 0 || o.Cf > 600 || o.Sf < 0 || o.Sf > 600 || o.Bf < 0 || o.Bf > 600)
                throw Abort("--crouch-frames / --stand-frames / --buffer-frames must be 0..600");
            if (o.Hold < 0 || o.Hold > 600) throw Abort("--hold must be 0..600");
            if (o.Unlock < 0 || o.Unlock > 600) throw Abort("--unlock-frames must be 0..600");
            o.Pause = o.Pause && o.Lock != null;

            // crouch buttons
            sp.Circle = false; sp.R3 = false; sp.XMask = 0;
            foreach (string tok in o.ButtonText.Split(','))
            {
                string t = tok.Trim().ToLowerInvariant();
                if (t.Length == 0) throw Abort("--button is empty");
                if (t == "both") { sp.Circle = true; sp.R3 = true; continue; }
                int m = BtnMask(t, "crouch");
                if ((m & 0xF000) != 0) throw Abort("the d-pad cannot be the crouch button (a d-pad press cancels crouch)");
                if (m == 0x20) sp.Circle = true;
                else if (m == 0x400) sp.R3 = true;
                else sp.XMask |= m;
            }

            // jump buttons
            sp.JMask = 0; sp.HMask = 0;
            if (jump != null)
            {
                int jm = BtnMask(jump, "jump");
                int cm = (sp.Circle ? 0x20 : 0) | (sp.R3 ? 0x400 : 0) | sp.XMask;
                if ((jm & cm) != 0) throw Abort("the jump button (" + jump + ") is also a crouch button");
                sp.JMask = jm;
                if (noHorseJump)
                {
                    if (hbutton != null || horseScaleSet)
                        throw Abort("--no-horse-jump cannot be combined with --horse-button or --horse-idle/walk/trot/run");
                    sp.HMask = 0;
                }
                else sp.HMask = hbutton != null ? BtnMask(hbutton, "horse jump") : jm;
            }
            else if (jumpOpt)
                throw Abort("--jump-idle/--jump-walk/--jump-run/--jump-inside/--horse-*/--no-horse-jump need --jump");
            return o;
        }

        // ───────────────────────── file helpers ─────────────────────────
        internal static Img Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("file not found: " + path, path);
            return new Img(File.ReadAllBytes(path));
        }

        private static void Save(string path, Img b)
        {
            byte[] d = b.D;
            if (d.Length != b.Len) { byte[] t = new byte[b.Len]; Array.Copy(d, t, b.Len); d = t; }
            File.WriteAllBytes(path, d);
        }

        private const string USAGE =
            "crouch IN OUT [--lock | --lock2] [--sound-all [--sound-no-cross]] [--no-horse-pause] [--button NAME[,NAME..]] " +
            "[--jump [NAME]] [--jump-idle F] [--jump-walk F] [--jump-run F] [--jump-inside] [--horse-button NAME] " +
            "[--horse-idle F] [--horse-walk F] [--horse-trot F] [--horse-run F] [--no-horse-jump] " +
            "[--no-fence-jump | --keep-fence-jump] [options]";

        // ───────────────────────── crouch IN OUT [options] ─────────────────────────
        internal static void RunApply(string[] argv)
        {
            CrouchOptions o = Parse(argv);
            CrouchSpec sp = o.Spec;
            if (o.Pos.Count != 2) throw new ArgumentException("Usage: " + USAGE);
            string inp = o.Pos[0], outp = o.Pos[1];

            if (o.SoundAll && o.Lock == null) throw new ArgumentException("--sound-all needs --lock");
            if (o.SoundNoCross && !o.SoundAll) throw new ArgumentException("--sound-no-cross needs --sound-all");
            if (o.NoFence && o.KeepFence) throw new ArgumentException("--no-fence-jump and --keep-fence-jump cannot be used together");
            bool dofence = o.NoFence || (sp.JMask != 0 && !o.KeepFence);
            if (string.Equals(Path.GetFullPath(inp), Path.GetFullPath(outp), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("the output file must differ from the input file");

            int smask = 0xCF & ~sp.XMask;
            if (o.SoundNoCross) smask &= ~0x40;

            Img b = Load(inp);
            string inSha = b.Sha();
            bool was = Normalize(b);
            if (sp.JMask != 0)
            {
                GScanRefs(b);
                GuardPrepare(b);
                CamPrepare(b);
            }

            Say("input SHA-1 " + inSha + (inSha == ARROWS_SHA1 ? " (arrows-patched OLD_02)" : "") +
                (was ? " (earlier crouch build, removed first)" : ""));

            bool pause = o.Pause && o.Lock != null;
            Install(b, sp, o.Hold, o.Cf, o.Sf, o.Bf, o.Lock, o.Unlock, pause);

            // self-check: read the build back
            CrouchInfo d = Detect(b);
            bool ok = d.Mode == "final" && d.Circle == sp.Circle && d.R3 == sp.R3 && d.Hold == o.Hold && d.Lock == o.Lock
                      && (o.Lock == null || d.Unlock == o.Unlock) && d.Pause == pause && d.XMask == sp.XMask
                      && d.JMask == sp.JMask && d.Inside == sp.Inside && d.HMask == sp.HMask
                      && d.Cf == o.Cf && d.Sf == o.Sf && d.Bf == o.Bf;
            if (ok && sp.JMask != 0)
                for (int k = 0; k < 3; k++) if (d.JScale[k] != sp.JScale[k]) ok = false;
            if (ok && sp.HMask != 0)
                for (int k = 0; k < 4; k++) if (d.HScale[k] != sp.HScale[k]) ok = false;
            if (!ok) throw Abort("self-check failed after patching");

            Say("crouch core installed  button=" + BtnLabel(sp.Circle, sp.R3, sp.XMask) + " gate hold=" + o.Hold +
                " lock-move=" + LockDesc(o.Lock, o.Unlock, pause) + "  " + Describe(o.Cf, o.Sf, o.Bf));
            Say("jump: " + JumpDesc(sp.JMask, sp.HMask, sp.JScale, sp.HScale, sp.Inside));
            if (sp.JMask != 0)
                Say("camera: ON (indoors: the game's own camera mode kept during the tool's jump + pre-jump height held)");
            else Say("camera: off");
            if (o.NoGrid) Say("note: --jump-nogrid is ignored (the jump always needs the boy to stand on something)");
            Say("fence autojump: " + (dofence ? "REMOVED" : "kept (original)"));

            foreach (CrouchAddon ad in ADDONS)
            {
                if (ad.Optional && !o.SoundAll) continue;
                if (ad.Lock2Only && !o.Lock2) continue;
                if (ad.Fence && !dofence) continue;
                if (ad.Name == "horse pause" && o.NoHorsePause)
                {
                    Say("skipped " + Pad(ad.Name, 26) + " (--no-horse-pause: Start on the horse stays rejected)");
                    continue;
                }
                CrouchAddon use = ad;
                string suffix = "";
                if (ad.Optional)
                {
                    use = SoundVariant(ad, smask);
                    suffix = smask == 0xCF ? "" : (smask == 0x8F ? " (no Cross)" : " (mask 0x" + smask.ToString("X4") + ")");
                }
                if (ad.NoLock.Count > 0 && o.Lock == null)
                {
                    use = NoLockVariant(ad);
                    suffix = " (horse only)";
                }
                AdState st = AddonState(b, use);
                if (st.S != "clean")
                {
                    string why = st.S == "ctx" ? string.Join(", ", st.Bad.ToArray())
                               : (ad.Note != null ? ad.Note : "input already contains this patch or other code");
                    throw Abort(ad.Name + ": state '" + st.S + "' - " + why + ". Use the original ELF. Nothing written.");
                }
                AddonApply(b, use);
                Say("added " + Pad(ad.Name + suffix, 36) + " SHA-1 " + b.Sha());
            }

            if (sp.JMask != 0)
            {
                CamInstall(b);
                Say("added camera height hold  SHA-1 " + b.Sha());
            }

            Save(outp, b);
            Say("wrote " + outp + "  size " + b.Len + "  SHA-1 " + b.Sha());
            Say("options: lock=" + (o.Lock == null ? "off" : o.Lock) + " lock2(left stick + d-pad stand up)=" + (o.Lock2 ? "ON" : "off") +
                " sound-all=" + (o.SoundAll ? "ON" : "off") + " sound-no-cross=" + (o.SoundNoCross ? "ON" : "off") +
                " horse-pause=" + (o.NoHorsePause ? "off" : "ON") +
                " horse-idle-on-pause=ON triangle=FREE L3/R3 reject sound=OFF");

            bool doFix = sp.JMask != 0 && !o.NoFix;
            bool doGate = sp.JMask != 0 && !o.NoGate;
            if (doFix || doGate) RunExtra(outp, doFix, doGate, o.GateFoot, o.GateHorse);
            else if (sp.JMask == 0 && o.GateGiven)
                Say("note: --gate-foot/--gate-horse are ignored without --jump");
        }

        // Adds the exit fix and the jump gate to the file just written. If that fails the file is deleted,
        // because a --jump build without them is not what was asked for.
        private static void RunExtra(string outp, bool fix, bool gate, int rf, int rh)
        {
            try
            {
                Img x = Load(outp);
                XExtra(x, fix, gate, rf, rh);
                Save(outp, x);
                Say("wrote " + outp + "  size " + x.Len + "  SHA-1 " + x.Sha());
            }
            catch (Exception)
            {
                try { File.Delete(outp); } catch (Exception) { }
                Say("the build " + outp + " was deleted (it would lack the exit fix / jump gate)");
                throw;
            }
        }

        // ───────────────────────── ccrouch ELF ─────────────────────────
        internal static void RunCheck(string path)
        {
            Img b = Load(path);
            List<string> notes;
            Img c = XStrip(b, out notes);
            XState fx = XFixState(b);
            XState gt = XGateState(b);

            Say(path + "  SHA-1 " + b.Sha());
            Say("ELF growth: " + GDescribe(c));
            foreach (CrouchAddon ad in ADDONS)
                Say("  " + Pad(ad.Name, 26) + " " + AddonLabel(c, ad));

            Img d = c.Clone();
            StripAddons(d);
            int cave;
            string cs = CamFind(d, out cave);
            if (cs == "ok") CamStrip(d);
            CrouchInfo info = Detect(d);

            if (info.Mode == "final")
            {
                Say("crouch core OK, button=" + BtnLabel(info.Circle, info.R3, info.XMask) + " gate hold=" + info.Hold +
                    " lock-move=" + LockDesc(info.Lock, info.Unlock, info.Pause) + "  " + Describe(info.Cf, info.Sf, info.Bf));
                Say("jump: " + JumpDesc(info.JMask, info.HMask, info.JScale, info.HScale, info.Inside));
                if (info.JMask == 0) Say("camera: off");
                else if (cs == "ok") Say("camera: OK (mode kept + height hold, routine at " + cave.ToString("X6") + ")");
                else if (cs == "off") Say("camera height hold: MISSING (jump build without it)");
                else Say("camera height hold: DIFFERS (unexpected words at 14AEF8 / 14AF70)");
            }
            else Say("crouch core: " + info.Mode);

            Say("exit fix: " + (fx.S == "fixed" ? "installed" : "not present"));
            Say("jump gate: " + (gt.S == "gated" ? "installed, " + gt.Msg : "not present"));
        }

        // ───────────────────────── rcrouch IN OUT ─────────────────────────
        internal static void RunRestore(string inp, string outp)
        {
            Img b = Load(inp);
            List<string> notes;
            Img c = XStrip(b, out notes);
            if (notes.Count > 0) Say("removed first: " + string.Join(", ", notes.ToArray()));
            StripAddons(c);
            Normalize(c);
            Save(outp, c);
            Say("wrote " + outp + "  SHA-1 " + c.Sha());
        }

        // ───────────────────────── help text ─────────────────────────
        private static void HHead(string s) { Console.ForegroundColor = ConsoleColor.Magenta; Console.WriteLine(s); Console.ResetColor(); }
        private static void HLine(string s) { Console.ForegroundColor = ConsoleColor.DarkGray; Console.WriteLine("  " + s); Console.ResetColor(); }
        private static void HOpt(string name, params string[] lines)
        {
            Console.ForegroundColor = ConsoleColor.Gray; Console.WriteLine("  " + name);
            Console.ForegroundColor = ConsoleColor.DarkGray;
            foreach (string l in lines) Console.WriteLine("      " + l);
            Console.ResetColor();
        }
        private static void HEx(string s) { Console.ForegroundColor = ConsoleColor.DarkYellow; Console.WriteLine("  " + s); Console.ResetColor(); }

        internal static void PrintHelp()
        {
            HHead("=== Crouch + Jump (USA SLUS_202.51 only) ===");
            HLine("crouch  IN OUT [options]   build a crouch (and optional jump) ELF from IN");
            HLine("ccrouch ELF                check what an ELF contains");
            HLine("rcrouch IN OUT             take a crouch build back to the original ELF");
            HLine("IN may be the original ELF or an earlier crouch build of this tool (it is cleaned first).");
            HLine("Original SHA-1 59c9c0535023bf592bf4203217733899ec818e5b. OUT must differ from IN.");
            Console.WriteLine();
            HHead("Always on (no option needed)");
            HLine("Crouch from the idle (looking-around) pose holds; stand-up returns to the breathing animations");
            HLine("and resets the idle timer, so he does not drop back into the idle pose.");
            HLine("Crouch is refused on the horse, while holding something, at the dish, talking, at the TV.");
            HLine("Start (pause) and the map work while crouched. Start works on the horse. The horse goes idle");
            HLine("when the pause menu or map opens. The item window gives the game's 'unavailable' sound on the");
            HLine("horse (and while crouched with --lock). Triangle (camera centre) is never touched.");
            Console.WriteLine();
            HHead("Crouch options");
            HOpt("--button NAME[,NAME..]", "Crouch button(s): l2 r2 l1 r1 circle cross square l3 r3, or a single-bit hex mask like 0x200.",
                 "'both' = circle,r3. Default circle. Triangle, Start, Select, the d-pad and the sticks are refused.");
            HOpt("--hold N", "Gate counter (default 8): how many frames the button must be held before the crouch toggles.");
            HOpt("--crouch-frames N / --stand-frames N", "Frames the crouch / stand-up animation is locked (default 60 / 36).");
            HOpt("--buffer-frames N", "A press during the lock is remembered for N frames (default 10).");
            HOpt("--tbag", "Sets crouch/stand/buffer to 0: no locks, every press toggles instantly.",
                 "After standing up he returns to the breathing animation 36 frames later (no input is blocked).");
            Console.WriteLine();
            HHead("Movement lock while crouched");
            HOpt("--lock", "Movement is locked while crouched. Start, Select and Triangle stay free.",
                 "Also blocks the pause-menu item window while crouched.");
            HOpt("--lock2", "Implies --lock. Left analog stick or d-pad while crouched = stand up first, then move.");
            HOpt("--lock-set all|bits|analog", "Which inputs the lock blocks (default all with --lock).");
            HOpt("--unlock-frames N", "Frames the lock stays after stand-up input (default 36).");
            HOpt("--lock-pause", "Also lock Start/Select while crouched (default: free).");
            HOpt("--sound-all", "Plays the game's reject sound (id 3) on blocked buttons L2 R2 L1 R1 Cross Square",
                 "(minus the crouch button). Needs --lock with lock-set all or analog.");
            HOpt("--sound-no-cross", "With --sound-all: no sound on Cross.");
            HOpt("--no-horse-pause", "Do not enable Start on the horse (it stays rejected as in the original game).");
            Console.WriteLine();
            HHead("Jump (only with --jump)");
            HOpt("--jump [NAME]", "The game's own jump on a button (default l3; the d-pad is allowed).",
                 "Free-roam only, same gate as crouch, never while crouched, never indoors (area id 0x0B or higher)",
                 "unless --jump-inside. Accepted only when the boy's height was unchanged since the last frame",
                 "(no mid-air stacking). Turns the fence autojump off. The same button also does the horse jump",
                 "unless --no-horse-jump. Camera: indoors the camera mode is kept and the pre-jump height is held",
                 "during the jump; outdoors it is unchanged.",
                 "A jump build also gets the exit fix and the jump gate automatically (see below).");
            HOpt("--jump-idle F / --jump-walk F / --jump-run F", "Jump distance as a factor of the fence-jump distance (1.0).",
                 "Defaults 0.15 / 0.55 / 1.00. Range 0.0..1.5.");
            HOpt("--jump-inside", "Allow the jump indoors. If the boy lands 20..80 units higher than he started,",
                 "the start height is written back after landing (indoor height fix).");
            HOpt("--horse-button NAME", "Separate button for the horse jump (default: the jump button).");
            HOpt("--horse-idle F / --horse-walk F / --horse-trot F / --horse-run F",
                 "Horse jump distance (defaults 0.25 / 0.70 / 0.85 / 1.00). Height is always the game's own.");
            HOpt("--no-horse-jump", "No horse jump. Cannot be combined with --horse-button or --horse-* distances.");
            HOpt("--no-fence-jump", "Removes the automatic fence jump (5 call sites, the horse included).",
                 "Implied by --jump.");
            HOpt("--keep-fence-jump", "With --jump: keep the automatic fence jump.");
            HOpt("--gate-foot N / --gate-horse N", "Jump gate radius in cells, 1..8 (default 3 and 5).");
            HOpt("--no-jump-gate", "Do not add the jump gate (the check that stops jumps into blocked cells).");
            HOpt("--no-exit-fix", "Do not add the exit fix (a scene request held back during the jump is sent when it ends).");
            Console.WriteLine();
            HHead("Checking and restoring");
            HOpt("ccrouch ELF", "Shows every add-on, the buttons, lock, jump, camera, exit fix and jump gate.");
            HOpt("rcrouch IN OUT", "Removes gate, exit fix, add-ons and the crouch core. Result is the original ELF.");
            Console.WriteLine();
            HEx("Examples:");
            HEx("  crouch SLUS_202.51_game_original SLUS_202.51_crouch --button r3");
            HEx("  crouch SLUS_202.51_game_original SLUS_202.51_crouch --button r3 --lock");
            HEx("  crouch SLUS_202.51_game_original SLUS_202.51_crouch --button r3 --lock2 --jump l3");
            HEx("  ccrouch SLUS_202.51_crouch");
            HEx("  rcrouch SLUS_202.51_crouch SLUS_202.51_restored");
            Console.WriteLine();
        }
    }
}
