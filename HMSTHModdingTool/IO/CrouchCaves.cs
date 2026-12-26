using System;
using System.Collections.Generic;
using System.IO;
using static HMSTHModdingTool.Crouch.Rg;
// HMSTH Modding Tool - crouch / jump patch (USA SLUS_202.51). Part 2 of 6: crouch core caves.
namespace HMSTHModdingTool.Crouch
{
    internal static partial class CrouchPatch
    {
        // ---- breathing block: stand-up finished, play breathing anim 0, continue in the F code at 'circle'
        public static uint[] BuildBreath()
        {
            var a = new Asm(BR_CAVE);
            a.Lui(T2, 0x24); a.Lw(T2, 0x800, T2); a.Bne(T2, ZERO, "done"); a.Lui(T2, 0x83);
            a.Lhu(T2, 0x4058, T2); a.Xori(T2, T2, 0xFFFF); a.Beq(T2, ZERO, "done"); a.Nop();
            a.Addiu(SP, SP, -0x20);
            a.Sw(A0, 0, SP); a.Sw(A1, 4, SP); a.Sw(A2, 8, SP); a.Sw(A3, 0xC, SP); a.Sw(RA, 0x10, SP);
            a.Addu(A0, ZERO, ZERO); a.Jal(WRAPPER); a.Addu(A1, ZERO, ZERO);
            a.Lw(A0, 0, SP); a.Lw(A1, 4, SP); a.Lw(A2, 8, SP);
            a.Lw(A3, 0xC, SP); a.Lw(RA, 0x10, SP); a.Addiu(SP, SP, 0x20);
            a.L("done");
            a.Lui(T0, 0x24); a.Addiu(T3, T0, 0xB00); a.Addiu(T0, T0, 0xC00);
            a.J(F_CIRC); a.Addu(T2, ZERO, ZERO);
            return a.Build();
        }
        // ---- idle timer reset: zero the game's idle counters while crouched / standing up
        public static uint[] BuildIdleReset()
        {
            var a = new Asm(IDLE_RST);
            a.Lui(V1, 0x24); a.Lw(V0, 0x800, V1); a.Lw(V1, 0xC00, V1);
            a.Or(V0, V0, V1);
            a.Beq(V0, ZERO, "go"); a.Nop();
            a.Sh(ZERO, 0x8A04, GP); a.Sh(ZERO, 0x8A08, GP);
            a.L("go");
            a.Lhu(V0, 0x8A04, GP);
            a.J(IDLE_HOOK + 4); a.Nop();
            return a.Build();
        }
        // ---- pad hook (0x12E174)
        // tb = the stand-up timer is 0 (--tbag): standing up starts a 36-frame breathing countdown (DATA+0x78)
        public static uint[] BuildPad(bool lockOn, bool guard, bool tb = false)
        {
            var a = new Asm(PAD_CODE);
            a.Word(0xAFA40000);
            a.Addiu(SP, SP, -0x50);
            a.Sq(RA, 0x00, SP); a.Sq(A0, 0x10, SP); a.Sq(A1, 0x20, SP);
            a.Sq(A2, 0x30, SP); a.Sq(A3, 0x40, SP);
            a.Li(T0, DATA); a.Li(T4, PAD_FLAG);
            a.Addu(T9, ZERO, ZERO);
            a.Li(T1, 0x26F300);
            a.Lbu(T2, 2, T1); a.Srl(T2, T2, 4); a.Addiu(T3, ZERO, 0xF);
            a.Bne(T2, T3, "cancel"); a.Nop();
            foreach (int off in new[] { 6, 7 })
            {
                a.Lbu(T2, off, T1); a.Addiu(T2, T2, -0x50); a.Sltiu(T2, T2, 0x61);
                a.Beq(T2, ZERO, "cancel"); a.Nop();
            }
            a.J("edge"); a.Nop();
            a.L("cancel");
            if (lockOn) { a.Lw(T2, 0, T4); a.Bne(T2, ZERO, "edge"); a.Nop(); }
            a.Addiu(T9, ZERO, 1);
            a.Sw(ZERO, 0, T4);
            a.Sw(ZERO, 0x00, T0);
            a.Sw(ZERO, 0x0C, T0);
            a.Li(T1, F_DATA + 4); a.Sw(ZERO, 0, T1);
            a.L("edge");
            a.Li(T1, F_DATA + 4); a.Lw(T6, 0, T1); a.Sw(ZERO, 0, T1);
            a.Beq(T6, ZERO, "done"); a.Nop();
            a.Bne(T9, ZERO, "done"); a.Nop();
            a.Li(T1, 0x834058); a.Lhu(T2, 0, T1); a.Ori(T3, ZERO, 0xFFFF);
            a.Beq(T2, T3, "done"); a.Nop();
            a.Lw(T2, 0, T0);
            a.Beq(T2, ZERO, "toggle"); a.Nop();
            a.Lw(T3, 0x14, T0);
            a.Sltu(T5, T3, T2);
            a.Bne(T5, ZERO, "done"); a.Nop();
            a.Addiu(T5, ZERO, 1); a.Sw(T5, 0x0C, T0);
            a.J("done"); a.Nop();
            a.L("toggle");
            a.Lw(T2, 0, T4);
            a.Bne(T2, ZERO, "stand"); a.Nop();
            a.Addiu(T2, ZERO, 1); a.Sw(T2, 0, T4);
            a.Addu(A0, ZERO, ZERO); a.Jal(WRAPPER); a.Addiu(A1, ZERO, 23);
            a.Li(T0, DATA); a.Lw(T2, 4, T0); a.Sw(T2, 0, T0);
            if (tb) a.Sw(ZERO, 0x78, T0);
            a.J("done"); a.Nop();
            a.L("stand");
            a.Sw(ZERO, 0, T4);
            a.Addu(A0, ZERO, ZERO); a.Jal(WRAPPER); a.Addiu(A1, ZERO, 21);
            a.Li(T0, DATA); a.Lw(T2, 8, T0); a.Sw(T2, 0, T0);
            if (tb) { a.Addiu(T5, ZERO, 36); a.Sw(T5, 0x78, T0); }
            if (lockOn) { a.Lw(T2, 0x24, T0); a.Sw(T2, 0x20, T0); }
            a.L("done");
            if (guard) { a.Jal(GUARD_UPD); a.Nop(); }
            a.Lq(RA, 0x00, SP); a.Lq(A0, 0x10, SP); a.Lq(A1, 0x20, SP);
            a.Lq(A2, 0x30, SP); a.Lq(A3, 0x40, SP);
            a.Addiu(SP, SP, 0x50);
            a.J(0x12E178); a.Nop();
            return a.Build();
        }
        // ---- anim hook (0x123954) with the idle-pose fix
        public static uint[] BuildAnim()
        {
            var a = new Asm(ANIM_CAVE);
            a.Word(0x7FBF0030);
            a.Li(T0, 0x834058); a.Lhu(T1, 0, T0); a.Andi(T2, A0, 0xFFFF);
            a.Bne(T1, T2, "out"); a.Nop();
            a.Andi(T8, A1, 0xFFFF);
            a.Li(T3, PAD_FLAG); a.Li(T4, DATA);
            a.Lw(T5, 0, T3); a.Beq(T5, ZERO, "noskip"); a.Nop();
            a.Bne(T8, ZERO, "noskip"); a.Nop();
            a.Lw(T6, 0x50, SP); a.Li(T7, 0x139904);
            a.Bne(T6, T7, "noskip"); a.Nop();
            a.Lw(T6, 0x80, SP);
            a.Li(T7, 0x18DBD4); a.Beq(T6, T7, "skip"); a.Nop();
            a.Li(T7, 0x18E078); a.Bne(T6, T7, "noskip"); a.Nop();
            a.L("skip");
            a.Lq(RA, 0x30, SP); a.Addiu(SP, SP, 0x50); a.Jr(RA); a.Addu(V0, ZERO, ZERO);
            a.L("noskip");
            a.Addiu(T6, T8, -23); a.Sltiu(T6, T6, 3);
            a.Bne(T6, ZERO, "out"); a.Nop();
            a.J("idle"); a.Nop();
            a.L("out");
            a.J(0x12395C); a.Nop();
            a.L("idle");
            a.Addiu(T6, T8, -0x8B); a.Sltiu(T6, T6, 3);
            a.Bne(T6, ZERO, "ichk"); a.Addiu(T6, T8, -0x54);
            a.Bne(T6, ZERO, "icancel"); a.Nop();
            a.L("ichk");
            a.Lw(T6, 0, T3); a.Bne(T6, ZERO, "iskip"); a.Lw(T6, 0, T4);
            a.Beq(T6, ZERO, "icancel"); a.Nop();
            a.L("iskip");
            a.Lq(RA, 0x30, SP); a.Addu(V0, ZERO, ZERO); a.Jr(RA); a.Addiu(SP, SP, 0x50);
            a.L("icancel");
            a.Sw(ZERO, 0, T3); a.Sw(ZERO, 0, T4); a.J(0x12395C); a.Sw(ZERO, 0x0C, T4);
            return a.Build();
        }
        // ---- F code (0x18D854 stub target): timers, crouch button edge
        // tb = the stand-up timer is 0 (--tbag): a separate breathing countdown (DATA+0x78) runs here
        public static uint[] BuildF(bool circle, bool r3, bool lockOn, bool extra, bool tb = false)
        {
            var a = new Asm(F_CODE);
            a.Word(0x7FBF0090);
            a.Li(T0, DATA); a.Li(T3, F_DATA);
            a.Lw(T1, 0x18, T0); a.Addiu(T1, T1, 1); a.Sw(T1, 0x18, T0);
            a.Lw(T1, 0, T0); a.Beq(T1, ZERO, "circle"); a.Nop();
            a.Addiu(T1, T1, -1); a.Sw(T1, 0, T0);
            a.Bne(T1, ZERO, "circle"); a.Nop();
            a.Lw(T2, 0x0C, T0); a.Beq(T2, ZERO, BR_CAVE); a.Nop();
            a.Sw(ZERO, 0x0C, T0); a.Addiu(T2, ZERO, 1); a.Sw(T2, 4, T3);
            a.L("circle");
            a.Li(T4, 0x26F538);
            if (tb)
            {
                a.Lw(T1, 0x78, T0); a.Beq(T1, ZERO, "bd"); a.Nop();
                a.Addiu(T1, T1, -1); a.Sw(T1, 0x78, T0);
                a.Bne(T1, ZERO, "bd"); a.Nop();
                a.J(BR_CAVE); a.Nop();
                a.L("bd");
            }
            if (circle)
            {
                a.Lw(T5, 0, T4); a.Andi(T5, T5, 0x20);
                a.Lw(T6, 8, T4); a.Andi(T6, T6, 0x20);
                a.Lw(T7, 0, T3); a.Sw(T5, 0, T3);
                a.Beq(T6, ZERO, "cend"); a.Nop();
                a.Bne(T7, ZERO, "cend"); a.Nop();
                a.Addiu(T2, ZERO, 1); a.Sw(T2, 4, T3);
            }
            a.L("cend");
            if (r3)
            {
                a.Lw(T5, 0, T4); a.Andi(T5, T5, 0x400);
                a.Lui(T6, 0x24); a.Lw(T7, 0x804, T6); a.Sw(T5, 0x804, T6);
                a.Beq(T5, ZERO, "fend"); a.Nop();
                a.Bne(T7, ZERO, "fend"); a.Nop();
                a.Addiu(T2, ZERO, 1); a.Sw(T2, 4, T3);
            }
            a.L("fend");
            if (a.Lab("circle") != F_CIRC) throw new InvalidDataException("INTERNAL: F_CIRC mismatch");
            a.J(extra ? EXTRA_CODE : (lockOn ? LOCK_CODE : BACK)); a.Nop();
            return a.Build();
        }
        // ---- movement lock. lockset: "all" | "bits" | "analog"
        public static uint[] BuildLock(string lockset, bool pause)
        {
            bool bits = lockset == "all" || lockset == "bits";
            bool analog = lockset == "all" || lockset == "analog";
            var a = new Asm(LOCK_CODE);
            a.Li(T0, PAD_FLAG); a.Lw(T1, 0, T0);
            a.Li(T2, DATA);
            a.Bne(T1, ZERO, "zero"); a.Nop();
            a.Lw(T3, 0x20, T2); a.Beq(T3, ZERO, "norm"); a.Nop();
            a.Addiu(T3, T3, -1); a.Sw(T3, 0x20, T2);
            a.L("zero");
            if (analog)
            {
                foreach (int bs in RAW_BASES)
                {
                    a.Li(T4, bs);
                    if (pause) { a.Lbu(T3, 2, T4); a.Ori(T3, T3, 0xF6); a.Sb(T3, 2, T4); }
                    else { a.Addiu(T3, ZERO, 0xFF); a.Sb(T3, 2, T4); }
                    a.Lbu(T3, 3, T4); a.Ori(T3, T3, 0xEF); a.Sb(T3, 3, T4);
                    a.Addiu(T3, ZERO, 0x80); a.Sb(T3, 6, T4); a.Sb(T3, 7, T4);
                }
                a.Li(T4, DERIVED); a.Sb(ZERO, 0xA, T4); a.Sb(ZERO, 0xB, T4);
            }
            if (bits)
            {
                a.Li(T3, unchecked((int)(pause ? WORD_KEEP_PAUSE : WORD_KEEP)));
                foreach (int va in WORD_ADDRS)
                {
                    a.Li(T4, va); a.Lw(T5, 0, T4); a.And(T5, T5, T3); a.Sw(T5, 0, T4);
                }
            }
            a.L("norm");
            a.J(BACK); a.Nop();
            return a.Build();
        }
        // ---- --lock2 cave: d-pad or left stick while crouched = stand-up request
        public static uint[] BuildLock2()
        {
            var a = new Asm(LOCK2_CAVE);
            a.Li(T0, PAD_FLAG);
            a.Lw(T1, 0, T0);
            a.Beq(T1, ZERO, "out"); a.Nop();
            a.Li(T3, RAW_BASES[0]);
            a.Lbu(T4, 2, T3); a.Srl(T4, T4, 4); a.Addiu(T2, ZERO, 0xF);
            a.Bne(T4, T2, "moved"); a.Nop();
            foreach (int bs in RAW_BASES)
            {
                a.Li(T3, bs);
                foreach (int off in new[] { 6, 7 })
                {
                    a.Lbu(T4, off, T3); a.Addiu(T4, T4, -0x50); a.Sltiu(T4, T4, 0x61);
                    a.Beq(T4, ZERO, "moved"); a.Nop();
                }
            }
            a.J("out"); a.Nop();
            a.L("moved");
            a.Li(T3, F_DATA + 4); a.Addiu(T4, ZERO, 1); a.Sw(T4, 0, T3);
            a.L("out");
            a.J(LOCK_CODE + 8); a.Nop();
            return a.Build();
        }
        // ---- gate stub (0x18D854 hook target). Hand-assembled with word-level branches.
        private sealed class StubFix { public int Idx; public bool Jmp; public uint Op; public int Rs, Rt; public string Lab; }
        private sealed class StubAsm
        {
            public readonly List<uint> W = new List<uint>();
            public readonly Dictionary<string, int> Lb = new Dictionary<string, int>();
            private readonly List<StubFix> fx = new List<StubFix>();
            public int Pc { get { return STUB + 4 * W.Count; } }
            public void E(uint w) { W.Add(w); }
            public void B(uint op, int rs, int rt, string lab)
            {
                fx.Add(new StubFix { Idx = W.Count, Op = op, Rs = rs, Rt = rt, Lab = lab });
                W.Add(0); E(0);
            }
            public void Jx(string lab)
            {
                fx.Add(new StubFix { Idx = W.Count, Jmp = true, Lab = lab });
                W.Add(0); E(0);
            }
            public void L(string n) { Lb[n] = Pc; }
            public uint[] Done()
            {
                foreach (StubFix f in fx)
                {
                    int tg = Lb[f.Lab];
                    if (f.Jmp) W[f.Idx] = 0x08000000u | (((uint)tg >> 2) & 0x3FFFFFF);
                    else
                    {
                        int p = STUB + 4 * f.Idx;
                        int off = (tg - (p + 4)) >> 2;
                        W[f.Idx] = f.Op | ((uint)f.Rs << 21) | ((uint)f.Rt << 16) | (uint)(off & 0xFFFF);
                    }
                }
                return W.ToArray();
            }
        }
        private static uint Ew(uint op, int rs, int rt, int imm)
        {
            return op | ((uint)rs << 21) | ((uint)rt << 16) | (uint)(imm & 0xFFFF);
        }
        private static StubAsm MakeStub(int hold, bool hz)
        {
            var a = new StubAsm();
            a.E(Ew(0x3C000000, 0, V0, 0x0083));
            a.E(Ew(0x8C000000, V0, V1, 0x4050));
            a.E(Ew(0x30000000, V1, V1, SLOT_MASK));
            a.B(0x14000000, V1, 0, hz ? "hz" : "blk");
            a.E(Ew(0x94000000, V0, V1, 0x3FA0));
            a.E(Ew(0x30000000, V1, V1, 0x100));
            a.B(0x10000000, V1, 0, "blk");
            a.E(Ew(0x94000000, V0, V1, 0x3DE0));
            a.E(Ew(0x30000000, V1, V1, 0x1));
            a.B(0x10000000, V1, 0, "blk");
            a.E(Ew(0x3C000000, 0, V0, 0x0024));
            a.E(Ew(0x8C000000, V0, V1, 0x0D00));
            a.B(0x10000000, V1, 0, "open");
            a.E(Ew(0x24000000, V1, V1, 0xFFFF));
            a.E(Ew(0xAC000000, V0, V1, 0x0D00));
            a.Jx("exit");
            a.L("open"); a.Jx("cave");
            a.L("blk");
            a.E(Ew(0x3C000000, 0, V0, 0x0024));
            a.E(Ew(0x24000000, 0, V1, hold & 0xFFFF));
            a.E(Ew(0xAC000000, V0, V1, 0x0D00));
            a.L("exit");
            a.E(0x7FBF0090); a.Jx("back");
            if (hz) { a.L("hz"); a.Jx("horse"); }
            a.Lb["cave"] = F_CODE; a.Lb["back"] = BACK; a.Lb["horse"] = HORSE_CODE;
            return a;
        }
        public static uint[] BuildStub(int hold, bool hz) { return MakeStub(hold, hz).Done(); }
        /// <summary>Address of a stub label (the 'blk' label does not depend on the hold value).</summary>
        public static int StubLabel(string name) { return MakeStub(0, true).Lb[name]; }
    }
}
