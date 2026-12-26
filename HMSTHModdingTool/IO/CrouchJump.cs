using System;
using System.Collections.Generic;
using System.IO;
using static HMSTHModdingTool.Crouch.Rg;

// HMSTH Modding Tool - crouch / jump patch (USA SLUS_202.51). Part 3 of 6: jump, camera and horse caves, Caves().
namespace HMSTHModdingTool.Crouch
{
    internal sealed class GSite
    {
        public int Hook; public uint HOrig, DWord; public int Sva; public uint Store; public int Ret; public char Kind;
    }

    internal static partial class CrouchPatch
    {
        // six eye-store stubs of the camera function 0x127300 (inert: the latch is always 0)
        public static readonly GSite[] GSITES = {
            new GSite { Hook = 0x1277C0, HOrig = 0xE424EE20, DWord = 0x46021880, Sva = 0x1277C0, Store = 0xE424EE20, Ret = 0x1277C8, Kind = 'A' },
            new GSite { Hook = 0x1277CC, HOrig = 0xE422EE24, DWord = 0x46000800, Sva = 0x1277CC, Store = 0xE422EE24, Ret = 0x1277D4, Kind = 'A' },
            new GSite { Hook = 0x1277D8, HOrig = 0xE420EE28, DWord = 0x3C010027, Sva = 0x1277D8, Store = 0xE420EE28, Ret = 0x1277E0, Kind = 'A' },
            new GSite { Hook = 0x127E08, HOrig = 0x3C010027, DWord = 0xC7A00140, Sva = 0x127E10, Store = 0xE421EE00, Ret = 0x127E14, Kind = 'C' },
            new GSite { Hook = 0x127E14, HOrig = 0xC6010000, DWord = 0x3C010027, Sva = 0x127E1C, Store = 0xE421EE04, Ret = 0x127E20, Kind = 'C' },
            new GSite { Hook = 0x127E28, HOrig = 0xE421EE08, DWord = 0x3C010027, Sva = 0x127E28, Store = 0xE421EE08, Ret = 0x127E30, Kind = 'A' },
        };

        public static readonly int[] CAM_SITES = { 0x14AEF8, 0x14AF70 };
        public const uint CAM_JAL = 0x0C049060;      // jal 0x124180
        public const int CAM_WORDS = 32;

        // ---- helpers
        private static void ActorBase(Asm a, int idx, int tbl, int outR, int tmp)
        {
            a.Sll(outR, idx, 8); a.Sll(tmp, idx, 7); a.Addu(outR, outR, tmp);
            a.Sll(tmp, idx, 6); a.Addu(outR, outR, tmp); a.Addu(outR, outR, tbl);
        }
        private static void RecSave(Asm a, int off, int bs)
        {
            a.Sw(bs, off, T0);
            a.Lw(T6, 0xC0, bs); a.Sw(T6, off + 4, T0);
            a.Lw(T6, 0xC8, bs); a.Sw(T6, off + 8, T0);
            a.Lw(T6, 0xC4, bs); a.Sw(T6, off + 0xC, T0);
        }

        // ---- camera guard routines
        public static uint[] BuildGuardUpd()
        {
            var a = new Asm(GUARD_UPD);
            a.Lui(T0, 0x24);
            a.Sw(ZERO, 0x0CD0, T0);
            a.Lw(T1, 0x0C38, T0);
            a.Bne(T1, ZERO, "out"); a.Nop();
            a.Lui(T2, 0x84); a.Lhu(T1, -0x2F90, T2);
            a.Sh(T1, 0x0CD4, T0);
            a.Lui(T2, 0x26); a.Lw(T1, 0x7734, T2);
            a.Sw(T1, 0x0CD8, T0);
            a.L("out");
            a.Jr(RA); a.Nop();
            return a.Build();
        }

        public static uint[] BuildGuardSet()
        {
            var a = new Asm(GUARD_SET);
            a.Lui(T0, 0x26); a.Lbu(T1, 0x7734, T0);
            a.Sltiu(T1, T1, 0x0B);
            a.Bne(T1, ZERO, "out"); a.Nop();
            a.Lui(T0, 0x24); a.Lw(T1, 0x0CD8, T0);
            a.Lui(T2, 0x26); a.Lw(T2, 0x7734, T2);
            a.Bne(T1, T2, "out"); a.Nop();
            a.Lhu(T1, 0x0CD4, T0);
            a.Lui(T2, 0x84); a.Sh(T1, -0x2F90, T2);
            a.L("out");
            a.Jr(RA); a.Nop();
            return a.Build();
        }

        public static uint[] BuildGuardExit()
        {
            var a = new Asm(GUARD_EXIT);
            a.Jal(GUARD_SET); a.Nop();
            a.Lq(RA, 0x90, SP); a.Addiu(SP, SP, 0x260); a.Jr(RA); a.Nop();
            return a.Build();
        }

        public static uint[] BuildSceneWrap()
        {
            var a = new Asm(SCENE_WRAP);
            a.Addiu(SP, SP, -0x20); a.Sq(RA, 0, SP);
            a.Jal(SCENE_PROC); a.Nop();
            a.Lui(T0, 0x26); a.Lhu(T1, 0x7750, T0);
            a.Bne(T1, ZERO, "out"); a.Nop();
            a.Lui(T2, 0x24);
            a.Sw(ZERO, 0x0C38, T2);
            a.Sw(ZERO, 0x0CD0, T2);
            a.L("out");
            a.Lq(RA, 0, SP); a.Addiu(SP, SP, 0x20); a.Jr(RA); a.Nop();
            return a.Build();
        }

        public static uint[] BuildGuardStubs()
        {
            var o = new List<uint>();
            for (int k = 0; k < GSITES.Length; k++)
            {
                GSite s = GSITES[k];
                var a = new Asm(GUARD_STUBS + 0x20 * k);
                if (s.Kind == 'C') a.Word(s.HOrig);
                a.Lui(AT, GUARD_LATCH >> 16); a.Lw(AT, GUARD_LATCH & 0xFFFF, AT);
                a.Bne(AT, ZERO, "sk"); a.Lui(AT, 0x27);
                a.Word(s.Store);
                a.L("sk"); a.J(s.Ret); a.Nop();
                while (a.Count < 8) a.Nop();
                if (a.Count != 8) throw new InvalidDataException("INTERNAL: guard stub size");
                o.AddRange(a.Build());
            }
            return o.ToArray();
        }

        public static Dictionary<int, uint> GuardWords()
        {
            var d = new Dictionary<int, uint>();
            for (int k = 0; k < GSITES.Length; k++) d[GSITES[k].Hook] = 0x08000000u | (uint)((GUARD_STUBS + 0x20 * k) >> 2);
            return d;
        }

        private static bool Branchy(uint w)
        {
            uint op = w >> 26;
            if (op == 1 || op == 2 || op == 3 || op == 4 || op == 5 || op == 6 || op == 7
                || op == 0x14 || op == 0x15 || op == 0x16 || op == 0x17) return true;
            if ((op == 0x10 || op == 0x11 || op == 0x12) && ((w >> 21) & 0x1F) == 8) return true;
            if (op == 0 && ((w & 0x3F) == 8 || (w & 0x3F) == 9)) return true;
            return false;
        }

        public static void GuardPrepare(Img b)
        {
            foreach (GSite s in GSITES)
            {
                int h = s.Hook;
                string tail = string.Format(" (site {0:X6}). Nothing written. Use the original ELF.", h);
                if (b.Rd(h) != s.HOrig) throw Abort(string.Format("camera stubs: word at the hook is {0:X8}, expected {1:X8}{2}", b.Rd(h), s.HOrig, tail));
                if (b.Rd(h + 4) != s.DWord) throw Abort(string.Format("camera stubs: word after the hook is {0:X8}, expected {1:X8}{2}", b.Rd(h + 4), s.DWord, tail));
                if (b.Rd(s.Sva) != s.Store) throw Abort(string.Format("camera stubs: store word at {0:X6} is {1:X8}, expected {2:X8}{3}", s.Sva, b.Rd(s.Sva), s.Store, tail));
                if (Branchy(s.DWord)) throw Abort("camera stubs: the delay word is a branch" + tail);
                if (Branchy(b.Rd(h - 4))) throw Abort("camera stubs: a branch or jump sits right before the hook (the hook would be in a delay slot)" + tail);
            }
        }

        // ---- camera height hold routine (position independent)
        public static uint[] BuildCamRoutine()
        {
            var a = new Asm(0);
            a.Addiu(SP, SP, -0x20); a.Sq(RA, 0, SP);
            a.Sw(A1, 0x10, SP);
            a.Jal(0x124180); a.Nop();
            a.Lw(T0, 0x10, SP);
            a.Lui(T1, 0x26); a.Lbu(T2, 0x7734, T1); a.Sltiu(T2, T2, 0x0B);
            a.Bne(T2, ZERO, "out"); a.Nop();
            a.Lhu(T2, 0x7750, T1);
            a.Lui(T1, 0x24); a.Lw(T3, 0x0C38, T1);
            a.Beq(T3, ZERO, "rec"); a.Nop();
            a.Addiu(T3, ZERO, 4);
            a.Bne(T2, T3, "out"); a.Nop();
            a.Lw(T2, 0x0CE0, T1);
            a.Beq(T2, ZERO, "out"); a.Nop();
            a.Sw(T2, 4, T0);
            a.Beq(ZERO, ZERO, "out"); a.Nop();
            a.L("rec");
            a.Lw(T2, 4, T0); a.Sw(T2, 0x0CE0, T1);
            a.L("out");
            a.Lq(RA, 0, SP); a.Addiu(SP, SP, 0x20); a.Jr(RA); a.Nop();
            return a.Build();
        }

        /// <summary>"off" = both sites original, "ok" = both patched with our routine, "bad" = anything else.</summary>
        public static string CamFind(Img b, out int cave)
        {
            cave = 0;
            uint t0 = b.Rd(CAM_SITES[0]), t1 = b.Rd(CAM_SITES[1]);
            if (t0 == CAM_JAL && t1 == CAM_JAL) return "off";
            if (t0 != t1 || (t0 >> 26) != 3) return "bad";
            cave = (int)((t0 & 0x3FFFFFF) << 2);
            if (cave < 0x100000 || Fo(cave + 4 * CAM_WORDS) > b.Len) return "bad";
            uint[] words = BuildCamRoutine();
            for (int i = 0; i < CAM_WORDS; i++)
                if (b.Rd(cave + 4 * i) != (i < words.Length ? words[i] : 0u)) return "bad";
            return "ok";
        }

        public static bool CamStrip(Img b)
        {
            int cave;
            string st = CamFind(b, out cave);
            if (st == "off") return false;
            if (st == "bad") throw Abort("the camera sites 14AEF8 / 14AF70 hold unexpected words. Use the original ELF, SLUS_202.51_OLD_02.");
            for (int i = 0; i < CAM_WORDS; i++) b.Wr(cave + 4 * i, 0);
            foreach (int s in CAM_SITES) b.Wr(s, CAM_JAL);
            return true;
        }

        public static void CamPrepare(Img b)
        {
            foreach (int s in CAM_SITES)
            {
                if (b.Rd(s) != CAM_JAL)
                    throw Abort(string.Format("camera height hold: {0:X6} is {1:X8}, expected jal 0x124180. Nothing written. Use the original ELF.", s, b.Rd(s)));
                if (b.Rd(s + 4) != 0)
                    throw Abort(string.Format("camera height hold: delay slot at {0:X6} is {1:X8}, expected nop. Nothing written.", s + 4, b.Rd(s + 4)));
            }
        }

        /// <summary>The camera routine goes into a NEW segment sized by the routine itself.</summary>
        public static int CamInstall(Img b)
        {
            uint[] words = BuildCamRoutine();
            if (words.Length > CAM_WORDS) throw new InvalidDataException("INTERNAL: camera routine too long");
            int size = GSizeFor(4 * CAM_WORDS);
            GGrow(b, size);
            int cave = SEG_VA + META;
            for (int i = 0; i < CAM_WORDS; i++) b.Wr(cave + 4 * i, i < words.Length ? words[i] : 0u);
            foreach (int s in CAM_SITES) b.Wr(s, 0x0C000000u | (uint)((cave >> 2) & 0x3FFFFFF));
            int c2;
            string st = CamFind(b, out c2);
            if (st != "ok" || c2 != cave) throw Abort("camera height hold: self-check failed. Nothing written.");
            Say(string.Format("camera height hold: new segment {0:X}..{1:X}, routine at {2:X}, heap start now {3:X}",
                SEG_VA, SEG_VA + size, cave, GHeap(b)));
            return cave;
        }

        // ---- extra crouch buttons + jump trigger
        public static uint[] BuildExtra(bool lockOn, int xmask, int jmask, bool inside)
        {
            var a = new Asm(EXTRA_CODE);
            a.Li(T3, F_DATA); a.Li(T0, DATA); a.Li(T4, 0x26F538);
            if (xmask != 0)
            {
                a.Lw(T5, 0, T4); a.Andi(T5, T5, xmask);
                a.Lw(T6, 8, T4); a.Andi(T6, T6, xmask);
                a.Lw(T7, 0x30, T0); a.Sw(T5, 0x30, T0);
                a.Beq(T6, ZERO, "xend"); a.Nop();
                a.Bne(T7, ZERO, "xend"); a.Nop();
                a.Addiu(T2, ZERO, 1); a.Sw(T2, 4, T3);
            }
            a.L("xend");
            if (jmask != 0)
            {
                a.Lw(T5, 0, T4); a.Andi(T5, T5, jmask);
                a.Lw(T6, 8, T4); a.Andi(T6, T6, jmask);
                a.Lw(T7, 0x34, T0); a.Sw(T5, 0x34, T0);
                a.Sw(ZERO, 0x38, T0);
                a.Lui(T1, 0x83); a.Lhu(T2, 0x4058, T1); a.Ori(T8, ZERO, 0xFFFF);
                a.Beq(T2, T8, "ynone"); a.Nop();
                a.Lui(T9, 0x26); a.Lw(T9, 0x7650, T9);
                a.Beq(T9, ZERO, "ynone"); a.Nop();
                ActorBase(a, T2, T9, T8, T1);
                a.Lw(T1, 0xC4, T8);
                a.Lw(T2, 0x80, T0); a.Sw(T1, 0x80, T0);
                a.Subu(T2, T1, T2); a.Addiu(T2, T2, 0x2000); a.Sltiu(T2, T2, 0x4000);
                a.Sw(T2, 0x84, T0);
                a.J("ydone"); a.Nop();
                a.L("ynone");
                a.Sw(ZERO, 0x84, T0);
                a.L("ydone");
                a.Beq(T6, ZERO, "jend"); a.Nop();
                a.Bne(T7, ZERO, "jend"); a.Nop();
                a.Lw(T1, 0x84, T0); a.Beq(T1, ZERO, "jend"); a.Nop();
                a.Li(T1, PAD_FLAG); a.Lw(T1, 0, T1); a.Bne(T1, ZERO, "jend"); a.Nop();
                a.Lw(T1, 0, T0); a.Bne(T1, ZERO, "jend"); a.Nop();
                a.Lw(T1, 0x20, T0); a.Bne(T1, ZERO, "jend"); a.Nop();
                a.Lw(T1, 4, T3); a.Bne(T1, ZERO, "jend"); a.Nop();
                if (!inside)
                {
                    a.Lui(T1, 0x26); a.Lbu(T2, 0x7734, T1);
                    a.Sltiu(T6, T2, 0x0B); a.Beq(T6, ZERO, "jend"); a.Nop();
                }
                a.Lui(T1, 0x83);
                a.Lw(T2, 0x4050, T1); a.Andi(T2, T2, 0x4A8);
                a.Bne(T2, ZERO, "jend"); a.Nop();
                a.Lbu(T2, 0x4056, T1); a.Sltiu(T6, T2, 3);
                a.Bne(T6, ZERO, "sok"); a.Sw(T2, 0x5C, T0);
                a.Addiu(T6, T2, -21); a.Sltiu(T6, T6, 3);
                a.Beq(T6, ZERO, "jend"); a.Addu(T2, ZERO, ZERO);
                a.L("sok");
                a.Sll(T2, T2, 2); a.Addu(T2, T2, T0); a.Lw(T2, 0x50, T2); a.Sw(T2, 0x48, T0);
                a.Lhu(T2, 0x4058, T1); a.Ori(T5, ZERO, 0xFFFF);
                a.Beq(T2, T5, "jend"); a.Nop();
                a.Lui(T3, 0x26); a.Lw(T3, 0x7650, T3);
                a.Beq(T3, ZERO, "jend"); a.Nop();
                ActorBase(a, T2, T3, T5, T6);
                RecSave(a, REC, T5);
                a.Sw(ZERO, REC + 0x10, T0);
                a.Addiu(T2, ZERO, 2); a.Sb(T2, 0x4056, T1);
                a.Addiu(SP, SP, -0x40);
                a.Sq(A0, 0x00, SP); a.Sq(A1, 0x10, SP); a.Sq(A2, 0x20, SP); a.Sq(A3, 0x30, SP);
                a.Lui(T6, 0x42C8); a.Mtc1(T6, 12);
                a.Jal(JUMP_START); a.Addu(A0, ZERO, ZERO);
                a.Lq(A0, 0x00, SP); a.Lq(A1, 0x10, SP); a.Lq(A2, 0x20, SP); a.Lq(A3, 0x30, SP);
                a.Addiu(SP, SP, 0x40);
                a.Lui(T5, 0x26); a.Lhu(T6, 0x7750, T5);
                a.Li(T0, DATA);
                a.Bne(T6, ZERO, "started"); a.Nop();
                a.Lw(T6, 0x5C, T0); a.Lui(T1, 0x83); a.Sb(T6, 0x4056, T1);
                a.J("jend"); a.Nop();
                a.L("started");
                a.Addiu(T2, ZERO, 1); a.Sw(T2, 0x38, T0);
                a.J(GUARD_EXIT); a.Nop();
            }
            a.L("jend");
            a.J(lockOn ? LOCK_CODE : BACK); a.Nop();
            return a.Build();
        }

        // ---- horse jump
        public static uint[] BuildHorse(int hmask, bool inside)
        {
            int blk = StubLabel("blk");
            var a = new Asm(HORSE_CODE);
            a.Word(0x7FBF0090);
            a.Li(T0, DATA); a.Li(T4, 0x26F538);
            a.Sw(ZERO, 0x38, T0);
            a.Lw(T5, 0, T4); a.Lw(T6, 8, T4);
            a.Lw(T1, 0x64, T0); a.And(T2, T5, T1); a.Sw(T2, 0x34, T0);
            a.Andi(T2, T5, hmask); a.Andi(T3, T6, hmask);
            a.Lw(T7, 0x74, T0); a.Sw(T2, 0x74, T0);
            a.Beq(T3, ZERO, "hout"); a.Nop();
            a.Bne(T7, ZERO, "hout"); a.Nop();
            if (!inside)
            {
                a.Lui(T2, 0x26); a.Lbu(T2, 0x7734, T2);
                a.Sltiu(T2, T2, 0x0B); a.Beq(T2, ZERO, "hout"); a.Nop();
            }
            a.Lui(T1, 0x83);
            a.Lw(T2, 0x4050, T1); a.Andi(T2, T2, 0x4A8); a.Addiu(T3, ZERO, 0x80);
            a.Bne(T2, T3, "hout"); a.Nop();
            a.Lhu(T2, 0x3FA0, T1); a.Andi(T2, T2, 0x100); a.Beq(T2, ZERO, "hout"); a.Nop();
            a.Lhu(T2, 0x3DE0, T1); a.Andi(T2, T2, 1); a.Beq(T2, ZERO, "hout"); a.Nop();
            a.Lui(T3, 0x26); a.Lw(T3, 0x7650, T3); a.Beq(T3, ZERO, "hout"); a.Nop();
            a.Lhu(T2, 0x4058, T1); a.Ori(T5, ZERO, 0xFFFF); a.Beq(T2, T5, "hout"); a.Nop();
            ActorBase(a, T2, T3, T5, T6);
            RecSave(a, REC, T5);
            a.Sw(ZERO, REC + 0x10, T0);
            a.Lhu(T2, 0x5158, T1); a.Ori(T5, ZERO, 0xFFFF); a.Beq(T2, T5, "hset"); a.Nop();
            ActorBase(a, T2, T3, T5, T6);
            RecSave(a, REC + 0x10, T5);
            a.L("hset");
            a.Lbu(T2, 0x4056, T1); a.Sw(T2, 0x5C, T0);
            a.Addiu(T3, T2, -0x3A); a.Sltiu(T5, T3, 3);
            a.Beq(T5, ZERO, "hidle"); a.Nop();
            a.Addiu(T3, T3, 1); a.J("hsel"); a.Nop();
            a.L("hidle");
            a.Addu(T3, ZERO, ZERO);
            a.L("hsel");
            a.Sll(T3, T3, 2); a.Addu(T3, T3, T0); a.Lw(T3, 0xC0, T3); a.Sw(T3, 0x48, T0);
            a.Addiu(T2, ZERO, 0x3C); a.Sb(T2, 0x4056, T1);
            a.Addiu(SP, SP, -0x40);
            a.Sq(A0, 0x00, SP); a.Sq(A1, 0x10, SP); a.Sq(A2, 0x20, SP); a.Sq(A3, 0x30, SP);
            a.Lui(T6, 0x42C8); a.Mtc1(T6, 12);
            a.Jal(JUMP_START); a.Addu(A0, ZERO, ZERO);
            a.Lq(A0, 0x00, SP); a.Lq(A1, 0x10, SP); a.Lq(A2, 0x20, SP); a.Lq(A3, 0x30, SP);
            a.Addiu(SP, SP, 0x40);
            a.Lui(T5, 0x26); a.Lhu(T6, 0x7750, T5);
            a.Li(T0, DATA);
            a.Bne(T6, ZERO, "started"); a.Nop();
            a.Lw(T6, 0x5C, T0); a.Lui(T1, 0x83); a.Sb(T6, 0x4056, T1);
            a.Lq(RA, 0x90, SP);
            a.L("hout");
            a.J(blk); a.Nop();
            a.L("started");
            a.Addiu(T2, ZERO, 1); a.Sw(T2, 0x38, T0);
            a.J(GUARD_EXIT); a.Nop();
            return a.Build();
        }

        // ---- mode-4 step scaler
        public static uint[] BuildMode4(bool inside)
        {
            var a = new Asm(MODE4_CODE);
            a.Addiu(SP, SP, -0x30); a.Sq(RA, 0, SP);
            a.Jal(MODE4_ORIG_CALL); a.Nop();
            a.Li(T0, DATA);
            a.Lw(T1, 0x38, T0); a.Beq(T1, ZERO, "nx"); a.Nop();
            a.Addiu(T8, T0, REC); a.Addiu(T9, T0, REC + 0x20);
            a.L("sl");
            a.Lw(T7, 0, T8); a.Beq(T7, ZERO, "sn"); a.Nop();
            a.Lwc1(0, 0xC0, T7); a.Lwc1(1, 4, T8); a.Lwc1(2, 0x48, T0);
            a.Fop(1, 0, 0, 1); a.Fop(2, 0, 0, 2); a.Fop(0, 0, 0, 1);
            a.Lwc1(3, 0xC8, T7); a.Lwc1(4, 8, T8);
            a.Fop(1, 3, 3, 4); a.Fop(2, 3, 3, 2); a.Fop(0, 3, 3, 4);
            a.Swc1(0, 0xC0, T7); a.Swc1(0, 0x30, T7); a.Swc1(0, 0x40, T7); a.Swc1(0, 4, T8);
            a.Swc1(3, 0xC8, T7); a.Swc1(3, 0x38, T7); a.Swc1(3, 0x48, T7); a.Swc1(3, 8, T8);
            a.L("sn");
            a.Addiu(T8, T8, 0x10); a.Bne(T8, T9, "sl"); a.Nop();
            a.Lui(T5, 0x26); a.Lhu(T6, 0x7750, T5); a.Addiu(T6, T6, -4);
            a.Beq(T6, ZERO, "x"); a.Nop();
            a.Addiu(T8, T0, REC);
            if (inside)
            {
                a.Lui(T5, 0x26); a.Lbu(T4, 0x7734, T5); a.Sltiu(T4, T4, 0x0B);
            }
            a.L("rl");
            a.Lw(T7, 0, T8); a.Beq(T7, ZERO, "rn"); a.Nop();
            if (inside)
            {
                a.Bne(T4, ZERO, "rc"); a.Nop();
                a.Lwc1(0, 0xC4, T7); a.Lwc1(1, 0xC, T8);
                a.Fop(1, 1, 1, 0);
                a.Fop(0x24, 1, 1, 0);
                a.Mfc1(T1, 1);
                a.Addiu(T1, T1, -20); a.Sltiu(T1, T1, 61);
                a.Beq(T1, ZERO, "rc"); a.Nop();
                a.Lw(T1, 0xC, T8); a.Sw(T1, 0xC4, T7); a.Sw(T1, 0x34, T7); a.Sw(T1, 0x44, T7);
            }
            a.L("rc");
            a.Sw(ZERO, 0, T8);
            a.L("rn");
            a.Addiu(T8, T8, 0x10); a.Bne(T8, T9, "rl"); a.Nop();
            a.Sw(ZERO, 0x38, T0);
            a.L("x");
            a.Jal(GUARD_SET); a.Nop();
            a.L("nx");
            a.Lq(RA, 0, SP); a.Addiu(SP, SP, 0x30); a.Jr(RA); a.Nop();
            return a.Build();
        }

        // ---- all caves of a build. lockset = null (no lock) | "all" | "bits" | "analog"
        public static SortedDictionary<int, uint[]> Caves(bool circle, bool r3, int hold, string lockset, bool pause,
            int xmask, int jmask, bool inside, int hmask, bool tb = false)
        {
            bool lockOn = lockset != null;
            bool extra = xmask != 0 || jmask != 0;
            if (jmask == 0) hmask = 0;
            var c = new SortedDictionary<int, uint[]>();
            c[PAD_CODE] = BuildPad(lockOn, jmask != 0, tb);
            c[ANIM_CAVE] = BuildAnim();
            c[F_CODE] = BuildF(circle, r3, lockOn, extra, tb);
            c[STUB] = BuildStub(hold, hmask != 0);
            c[BR_CAVE] = BuildBreath();
            if (BR_CAVE + 4 * c[BR_CAVE].Length > BR_END) throw new InvalidDataException("INTERNAL: breath cave too long");
            if (lockOn) c[LOCK_CODE] = BuildLock(lockset, pause);
            if (extra) c[EXTRA_CODE] = BuildExtra(lockOn, xmask, jmask, inside);
            if (jmask != 0)
            {
                c[MODE4_CODE] = BuildMode4(inside);
                c[GUARD_UPD] = BuildGuardUpd();
                c[GUARD_SET] = BuildGuardSet();
                c[GUARD_EXIT] = BuildGuardExit();
                c[SCENE_WRAP] = BuildSceneWrap();
                c[GUARD_STUBS] = BuildGuardStubs();
            }
            if (hmask != 0) c[HORSE_CODE] = BuildHorse(hmask, inside);
            Fit(PAD_CODE + 4 * c[PAD_CODE].Length <= ANIM_CAVE, "pad");
            Fit(ANIM_CAVE + 4 * c[ANIM_CAVE].Length <= F_DATA, "anim");
            Fit(F_CODE + 4 * c[F_CODE].Length <= DATA, "F code");
            Fit(STUB + 4 * c[STUB].Length <= STUB_END, "stub");
            if (lockOn) Fit(LOCK_CODE + 4 * c[LOCK_CODE].Length <= LOCK_END, "lock");
            if (extra) Fit(EXTRA_CODE + 4 * c[EXTRA_CODE].Length <= MODE4_CODE, "extra");
            if (jmask != 0)
            {
                Fit(MODE4_CODE + 4 * c[MODE4_CODE].Length <= MODE4_END, "mode4");
                Fit(GUARD_UPD + 4 * c[GUARD_UPD].Length <= GUARD_SET, "guard upd");
                Fit(GUARD_SET + 4 * c[GUARD_SET].Length <= GUARD_EXIT, "guard set");
                Fit(GUARD_EXIT + 4 * c[GUARD_EXIT].Length <= SCENE_WRAP, "guard exit");
                Fit(SCENE_WRAP + 4 * c[SCENE_WRAP].Length <= GUARD_END, "scene wrap");
                Fit(GUARD_STUBS + 4 * c[GUARD_STUBS].Length <= LOCK2_CAVE, "guard stubs");
            }
            if (hmask != 0) Fit(HORSE_CODE + 4 * c[HORSE_CODE].Length <= HORSE_END, "horse");
            return c;
        }

        private static void Fit(bool ok, string what)
        {
            if (!ok) throw new InvalidDataException("INTERNAL: cave too long: " + what);
        }
    }
}
