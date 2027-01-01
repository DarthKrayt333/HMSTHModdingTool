using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
namespace HMSTHModdingTool.ReturnMenu
{
    internal static class ReturnMenuPatch
    {
        const int HdaSize = 4400;
        const string HdaMd5 = "390171ebbf29a77518d6a1627009cea4";
        const string Usage = @"use: returnmenu SLUS_202.51 [options]
what happens after Return to Main Menu (pick one or none):
  (none)              full reboot with logos (default)
  --startdog          skip logos: dog scene, then the menu
  --start             skip logos and dog scene: straight to the menu
mod options:
  --yesdefault        Yes/No window starts on Yes (default: No)
  --icon X Y W H      icon position and size (default: 65 345 72 100)
  --hand X Y          hand offset from the icon (default: -25 10)
  --hdamax KB         memory reserved for RETURN.HDA (default: 64, max 1024)
  --nohda             do not create RETURN.HDA while patching
other:
  --makehda           only create RETURN.HDA in the current folder
  --help              show this help
ISO:
  1. put the patched SLUS_202.51 back in the ISO root (replace the old one)
  2. add RETURN.HDA as CGDATA/COMMON/RETURN.HDA (the game reads it from there)
";
        const string Marker = "-hmret\0";
        // all addresses of the mod, filled in by Place()
        static uint NewBase, Cave, IconCave, CloseCave, Data, IconCopy, Wrap, Mute, Restart,
            PathStr, Mark, Argv, Skip, LoadCave, Names, SHdr, SBody, Last, Out, Pages, Sec, HdaBuf, Hi;
        // Data + 0x10 load state (0 not tried, 1 ok, 2 failed), +0x14 file size,
        // +0x20 saved text pointers, +0x30 text header, +0x34 text body
        static readonly uint[] Gdtb = new uint[2];
        static void Place(uint b)
        {
            NewBase = Cave = b;
            IconCave = b + 0x8000; IconCopy = IconCave + 0x800;
            CloseCave = b + 0x9000; Wrap = CloseCave + 0x400; Mute = CloseCave + 0x600;
            Restart = CloseCave + 0x680; PathStr = CloseCave + 0x700; Mark = CloseCave + 0x720;
            Argv = CloseCave + 0x740; Skip = CloseCave + 0x800;
            LoadCave = b + 0xA000; Names = b + 0xB000;
            Data = b + 0x10000; SHdr = Data + 0x400; SBody = Data + 0x440; Hi = Data >> 16;
            Gdtb[0] = b + 0x13000; Gdtb[1] = b + 0x14800;
            Last = b + 0x16800; Out = b + 0x16820; Pages = b + 0x16F00;
            Sec = b + 0x17000; HdaBuf = b + 0x18000;
        }
        static readonly uint[] TextPtrs = { 0x833FCC, 0x833FD0, 0x833DFC, 0x833E00 };
        const uint Hook = 0x1E0E18, Orig = 0x0C0783B8, Close = 0x1E1D70;
        const uint PawHide = 0x15BFB0;
        const uint MenuFade = 0x1E0640, FadeIn = 0x1DF340, SeStop = 0x218FC0;
        const uint BgmFade = 0x2196D0, BgmFree = 0x219830, ReadSec = 0x12C830;
        const uint Step1Call = 0x216ED0, Step1 = 0x217020, OpenMenu = 0x216D80, Leave = 0x217AA0;
        const uint Args = 0x267B00;
        const uint Spr = 0x1F0, Obj = 0x280, Draw = 0xE00, Tex = 0xF0;
        static uint Jal(uint a) { return 0x0C000000u | (a >> 2); }
        static uint Jump(uint a) { return 0x08000000u | (a >> 2); }
        static uint Bits(float f) { return BitConverter.ToUInt32(BitConverter.GetBytes(f), 0); }
        static uint I(int op, int rs, int rt, int imm)
        {
            return ((uint)op << 26) | ((uint)rs << 21) | ((uint)rt << 16) | (uint)(imm & 0xFFFF);
        }
        static uint R(int rs, int rt, int rd, int sa, int fn)
        {
            return (uint)((rs << 21) | (rt << 16) | (rd << 11) | (sa << 6) | fn);
        }
        static uint[] LiWords(int r, uint v)
        {
            return new[] { I(0x0F, 0, r, (int)(v >> 16)), I(0x0D, r, r, (int)(v & 0xFFFF)) };
        }
        class Asm
        {
            readonly List<uint> code = new List<uint>();
            readonly Dictionary<string, int> labels = new Dictionary<string, int>();
            readonly List<KeyValuePair<int, string>> fix = new List<KeyValuePair<int, string>>();
            public void E(params uint[] w) { code.AddRange(w); }
            public void L(string n) { labels[n] = code.Count; }
            public void Br(uint op, string n)
            {
                fix.Add(new KeyValuePair<int, string>(code.Count, n));
                E(op, 0);
            }
            public void Li(int r, uint v) { E(LiWords(r, v)); }
            public void Call(uint f, params uint[] args)
            {
                for (int r = 0; r < args.Length; r++) Li(4 + r, args[r]);
                E(Jal(f), 0);
            }
            public uint[] Done()
            {
                foreach (var p in fix)
                    code[p.Key] |= (uint)((labels[p.Value] - p.Key - 1) & 0xFFFF);
                return code.ToArray();
            }
        }
        // ---------- input, dialog, return ----------
        static uint[] BuildCross(bool yesDefault)
        {
            var a = new Asm();
            uint luiFlag = 0x3C0A0000u | Hi;
            void Sound(uint i) { a.E(Jal(0x218EA0), 0x24040000u | i); }
            void Pressed(uint mask) { a.E(0x0000202D, Jal(0x12E170), 0x24050000u | mask); }
            void Flag(uint v)
            {
                a.E(luiFlag);
                if (v == 0) a.E(0xAD400000);
                else a.E(0x240B0000u | v, 0xAD4B0000);
            }
            void Window() { a.E(0x3C080083, 0x35083DE0); }
            void PawShow(bool on) { a.Call(on ? 0x15BF20u : 0x15BFB0u, 0x108); }
            // keep or give back the game's own text pointers
            void Texts(bool save)
            {
                a.E(I(0x0F, 0, 8, (int)Hi));
                for (int k = 0; k < TextPtrs.Length; k++)
                {
                    a.E(I(0x0F, 0, 9, (int)(TextPtrs[k] >> 16)));
                    int low = (int)(TextPtrs[k] & 0xFFFF);
                    if (save) a.E(I(0x23, 9, 10, low), I(0x2B, 8, 10, 0x20 + k * 4));
                    else a.E(I(0x23, 8, 10, 0x20 + k * 4), I(0x2B, 9, 10, low));
                }
            }
            a.E(0x27BDFFF0, 0xFFBF0000);
            // no RETURN.HDA loaded: leave the pause menu as it was
            a.E(I(0x0F, 0, 8, (int)Hi), I(0x23, 8, 8, 0x10), I(9, 0, 9, 1));
            a.Br(I(5, 8, 9, 0), "orig");
            a.E(0x8F888B08, 0x91090005, luiFlag, 0x8D4B0000);
            a.E(0x240C0004); a.Br(0x116C0000, "fade");
            a.E(0x240C0001); a.Br(0x116C0000, "focus");
            a.E(0x240C0005); a.Br(0x116C0000, "opening");
            a.Br(0x15600000, "dialog");
            a.E(0x312C0011);
            a.Br(0x11800000, "orig");
            Flag(1); Sound(2); a.Br(0x10000000, "place");
            a.L("focus");
            a.E(0x312C0022);
            a.Br(0x15800000, "right");
            Pressed(0x40); a.Br(0x14400000, "open");
            Pressed(0x20); a.Br(0x14400000, "back");
            a.Br(0x10000000, "place");
            a.L("open");
            Sound(0);
            Flag(5); a.Br(0x10000000, "place");
            a.L("opening");
            Texts(true);
            a.E(Jal(0x1DF680), 0);              // dialog at the bottom
            a.E(I(0x0F, 0, 8, (int)Hi), I(0x23, 8, 5, 0x34), I(0x23, 8, 6, 0x30));
            a.E(Jal(0x152ED0), 0x0000202D);
            a.Li(6, SBody); a.Li(7, SHdr); a.E(0x0000202D, Jal(0x15E9B0), 0x24050000);
            a.E(0x0000202D, 0x24050000, Jal(0x15EAA0), 0x24060060);
            PawShow(true);
            Flag(2); a.Br(0x10000000, "eat");
            a.L("dialog");
            a.E(Jal(0x15EE20), 0x0000202D);
            a.Br(0x14400000, "busy");
            PawShow(false);
            Window(); a.E(0x95090002, 0x240A0001);
            a.Br(0x112A0000, "yes");
            a.E(Jal(0x15C550), 0x24040005);
            Texts(false);
            Flag(1); a.Br(0x10000000, "place");
            a.L("busy");
            Pressed(0x20); a.Br(0x14400000, "cancel");
            PawShow(true);
            Window(); a.E(0x95090000, 0x3129FFFB, 0xA5090000);
            a.E(0x95090000, 0x31290008);
            a.Br(0x11200000, "eat");
            a.E(luiFlag, 0x8D4B0000, 0x240C0002);
            a.Br(0x156C0000, "eat");
            Flag(3);
            // starting choice: 0 = Yes, 1 = No
            a.E(yesDefault ? 0x24090000u : 0x24090001u, 0xA1090008);
            // hand height: 0.0 = Yes, -24.0 = No
            a.E(0x44806000, yesDefault ? 0x3C020000u : 0x3C02C1C0u, 0x44826800, 0x44807000);
            a.E(Jal(0x15CF30), 0x24040005);
            a.Br(0x10000000, "eat");
            a.L("cancel");
            Sound(1);
            PawShow(false);
            a.E(Jal(0x15ECA0), 0x0000202D);
            a.E(Jal(0x1532E0), 0x0000202D);
            Texts(false);
            a.Br(0x10000000, "eat");
            a.L("yes");
            a.E(Jal(BgmFade), 0x0000202D);
            a.E(Jal(BgmFade), 0x24040001);
            a.E(Jal(Mute), 0);
            a.E(Jal(0x1DF400), 0);              // fade to black
            Flag(4); a.Br(0x10000000, "eat");
            a.L("fade");
            a.E(Jal(Mute), 0);                  // keep effects silent while fading
            a.E(Jal(0x1DF430), 0);
            a.Br(0x10400000, "eat");
            Flag(0);
            a.E(Jal(Close), 0);
            a.E(Jal(Restart), 0);
            a.Br(0x10000000, "eat");
            a.L("back");
            Flag(0); Sound(1); a.Br(0x10000000, "tab");
            a.L("right");
            a.E(0xAD400000);
            Sound(2);
            a.L("tab");
            a.E(0x8F888B08, 0, Jal(0x1E1EC0), 0x91040004);
            a.Br(0x10000000, "eat");
            a.L("orig");
            a.E(Jal(0x1E0EE0), 0);
            a.Br(0x10000000, "end");
            a.L("place");
            a.E(luiFlag, 0xC54C0004, 0xC54D0008, 0x3C0247C3, 0x34424800, 0x44827000);
            a.E(Jal(0x15CD00), 0x24040005);
            a.L("eat");
            a.E(0x24020001);
            a.L("end");
            a.E(0xDFBF0000, 0x03E00008, 0x27BD0010);
            return a.Done();
        }
        // ---------- read CGDATA/COMMON/RETURN.HDA from the disc ----------
        static uint[] BuildLoad(uint max)
        {
            var a = new Asm();
            // s0 = sector, s1 = size, s2 = sector in folder, s3 = record, s4 = name
            a.E(I(9, 29, 29, -0x70), I(0x1F, 29, 31, 0));
            for (int r = 0; r < 5; r++) a.E(I(0x1F, 29, 16 + r, 0x10 + r * 0x10));
            a.Li(8, Data);
            a.E(I(0x23, 8, 9, 0x10));
            a.Br(I(5, 9, 0, 0), "end");                     // already tried
            a.E(I(9, 0, 9, 2), I(0x2B, 8, 9, 0x10));        // failed until done
            a.Call(ReadSec, 16, 1, Sec);                    // volume descriptor
            a.Li(8, Sec);
            a.E(I(0x24, 8, 9, 1), I(9, 0, 10, 'C'));
            a.Br(I(5, 9, 10, 0), "end");
            a.E(I(0x22, 8, 16, 161), I(0x26, 8, 16, 158));  // root folder sector
            a.E(I(0x22, 8, 17, 169), I(0x26, 8, 17, 166));  // root folder size
            a.Li(20, Names);
            a.L("dir");
            a.E(R(0, 0, 18, 0, 0x21));
            a.L("sector");
            a.E(R(0, 18, 8, 11, 0), R(8, 17, 1, 0, 0x2B));
            a.Br(I(4, 1, 0, 0), "end");                     // not found
            a.E(R(16, 18, 4, 0, 0x21));
            a.Li(5, 1); a.Li(6, Sec);
            a.E(Jal(ReadSec), 0);
            a.E(R(0, 0, 19, 0, 0x21));
            a.L("record");
            a.E(I(0x0B, 19, 1, 0x800 - 33));
            a.Br(I(4, 1, 0, 0), "next_sector");
            a.Li(8, Sec);
            a.E(R(8, 19, 8, 0, 0x21), I(0x24, 8, 9, 0));    // t1 = record length
            a.Br(I(4, 9, 0, 0), "next_sector");
            a.E(I(0x24, 8, 10, 32));                        // t2 = name length
            a.E(R(20, 0, 11, 0, 0x21), I(9, 0, 12, 0));
            a.L("cmp");
            a.E(I(0x24, 11, 13, 0));
            a.Br(I(4, 13, 0, 0), "ended");
            a.E(R(12, 10, 1, 0, 0x2B));
            a.Br(I(4, 1, 0, 0), "next_record");
            a.E(R(8, 12, 14, 0, 0x21), I(0x24, 14, 14, 33));
            a.E(I(9, 14, 15, -'a'), I(0x0B, 15, 1, 26));
            a.Br(I(4, 1, 0, 0), "upper");
            a.E(I(9, 14, 14, -32));
            a.L("upper");
            a.Br(I(5, 13, 14, 0), "next_record");
            a.E(I(9, 11, 11, 1), I(9, 12, 12, 1));
            a.Br(0x10000000, "cmp");
            a.L("ended");
            a.Br(I(4, 12, 10, 0), "match");
            a.E(R(8, 12, 14, 0, 0x21), I(0x24, 14, 14, 33), I(9, 0, 15, ';'));
            a.Br(I(4, 14, 15, 0), "match");
            a.L("next_record");
            a.E(R(19, 9, 19, 0, 0x21));
            a.Br(0x10000000, "record");
            a.L("next_sector");
            a.E(I(9, 18, 18, 1));
            a.Br(0x10000000, "sector");
            a.L("match");
            a.E(I(0x22, 8, 16, 5), I(0x26, 8, 16, 2));
            a.E(I(0x22, 8, 17, 13), I(0x26, 8, 17, 10));
            a.E(I(9, 11, 20, 1), I(0x24, 20, 13, 0));
            a.Br(I(5, 13, 0, 0), "dir");                    // next part of the path
            a.Li(8, Data);
            a.E(I(0x2B, 8, 17, 0x14));
            a.Li(8, max);
            a.E(R(8, 17, 1, 0, 0x2B));
            a.Br(I(5, 1, 0, 0), "end");                     // file too big
            a.Br(I(4, 17, 0, 0), "end");
            a.E(R(16, 0, 4, 0, 0x21), I(9, 17, 5, 0x7FF), R(0, 5, 5, 11, 2));
            a.Li(6, HdaBuf);
            a.E(Jal(ReadSec), 0);
            // check the 4 entries (0,1 icons, 2,3 texts)
            a.Li(8, HdaBuf);
            a.E(I(0x23, 8, 9, 0), I(9, 0, 10, 0x10));
            a.Br(I(5, 9, 10, 0), "end");
            for (int i = 0; i < 4; i++)
            {
                a.E(I(0x23, 8, 9, 0x10 + i * 4));
                a.Br(I(4, 9, 0, 0), "end");
                a.E(R(9, 17, 1, 0, 0x2B));
                a.Br(I(4, 1, 0, 0), "end");
                a.E(R(8, 9, 10, 0, 0x21));
                if (i < 2)
                {
                    a.E(I(0x23, 10, 11, 0x14), I(0x0B, 11, 1, 0x1801));
                    a.Br(I(4, 1, 0, 0), "end");             // picture too big
                }
                else
                {
                    a.E(I(0x23, 10, 11, 0x10));
                    a.Br(I(5, 11, 0, 0), "end");            // text must not be compressed
                    a.Li(12, Data);
                    a.E(I(9, 10, 11, 0x20), I(0x2B, 12, 11, i == 3 ? 0x30 : 0x34));
                }
            }
            a.Li(8, Data);
            a.E(I(9, 0, 9, 1), I(0x2B, 8, 9, 0x10));
            a.L("end");
            for (int r = 0; r < 5; r++) a.E(I(0x1E, 29, 16 + r, 0x10 + r * 0x10));
            a.E(I(0x1E, 29, 31, 0), 0x03E00008, I(9, 29, 29, 0x70));
            return a.Done();
        }
        // ---------- skip logos, once, after Return ----------
        static uint[] BuildSkip(string mode)
        {
            var a = new Asm();
            a.E(0x27BDFFF0, 0xAFBF0000);
            a.Li(8, Args);
            a.E(I(0x23, 8, 9, 0), I(0x0B, 9, 1, 9));    // t1 = argc
            a.Br(I(4, 1, 0, 0), "normal");
            a.E(I(9, 0, 10, 0));
            a.L("loop");
            a.Br(I(4, 10, 9, 0), "normal");
            a.E(R(0, 10, 11, 2, 0), R(8, 11, 11, 0, 0x21), I(0x23, 11, 11, 4));
            a.Br(I(4, 11, 0, 0), "next");
            for (int k = 0; k < Marker.Length; k++)
            {
                a.E(I(0x24, 11, 12, k), I(9, 0, 13, Marker[k]));
                a.Br(I(5, 12, 13, 0), "next");
            }
            a.E(I(0x28, 11, 0, 0));                     // use the marker only once
            if (mode == "start")
            {
                a.E(Jal(OpenMenu), 0);                  // title menu
            }
            else
            {
                a.E(0x8F828B80, 0x24030004, 0xA4430008); // next = dog scene
                a.E(Jal(Leave), 0);                      // same as after the logos
            }
            a.Br(0x10000000, "end");
            a.L("next");
            a.E(I(9, 10, 10, 1));
            a.Br(0x10000000, "loop");
            a.L("normal");
            a.E(Jal(Step1), 0);
            a.L("end");
            a.E(0x8FBF0000, 0x03E00008, 0x27BD0010);
            return a.Done();
        }
        // ---------- icon ----------
        static void FindPages(Asm a)
        {
            void Lw(int rt, int off, int b) { a.E(I(0x23, b, rt, off)); }
            void Overlap()
            {
                a.E(R(0, 5, 5, 5, 2), R(0, 5, 5, 5, 0), R(0, 4, 4, 5, 2), R(0, 4, 4, 5, 0));
                a.E(I(9, 10, 6, 0x20), R(4, 6, 1, 0, 0x2B), R(10, 5, 6, 0, 0x2B), R(1, 6, 1, 0, 0x24));
                a.Br(I(5, 1, 0, 0), "used");
            }
            a.Li(10, 0x3FE0);
            a.E(I(9, 0, 13, 0));
            a.L("next_page");
            a.Li(8, 0x26763C); Lw(8, 0, 8);
            a.E(I(9, 0, 9, 0));
            a.L("tex");
            a.E(I(9, 9, 1, -(int)Tex), I(0x0B, 1, 1, 2)); a.Br(I(5, 1, 0, 0), "skip");
            Lw(2, 0x34, 8); a.Br(I(4, 2, 0, 0), "skip");
            Lw(2, 0x1C, 8); a.E(I(9, 2, 3, -0x13), I(0x0B, 3, 1, 2)); a.Br(I(4, 1, 0, 0), "skip");
            Lw(4, 0x28, 8); a.E(I(0x0C, 4, 5, 0xFF), R(0, 4, 6, 16, 2));
            a.E(I(0x0B, 5, 1, 11)); a.Br(I(4, 1, 0, 0), "skip");
            a.E(I(0x0B, 6, 1, 11)); a.Br(I(4, 1, 0, 0), "skip");
            a.E(R(5, 6, 5, 0, 0x21), I(9, 0, 7, 1), R(5, 7, 7, 0, 4));
            a.E(R(0, 7, 7, 2, 2), R(3, 7, 7, 0, 6), I(9, 7, 7, 63), R(0, 7, 7, 6, 2));
            Lw(4, 0x18, 8); a.E(R(4, 7, 5, 0, 0x21), I(9, 5, 5, 31)); Overlap();
            Lw(4, 0x30, 8); a.E(I(9, 4, 5, 35)); Overlap();
            a.L("skip");
            a.E(I(9, 9, 9, 1), I(9, 8, 8, 0x48), I(0x0B, 9, 1, 0x100));
            a.Br(I(5, 1, 0, 0), "tex");
            a.Li(1, Pages);
            a.E(R(0, 13, 2, 2, 0), R(1, 2, 1, 0, 0x21), I(0x2B, 1, 10, 0), I(9, 13, 13, 1));
            a.E(I(0x0B, 13, 1, 2)); a.Br(I(4, 1, 0, 0), "found");
            a.L("used");
            a.E(I(9, 10, 10, -0x20), I(0x0B, 10, 1, 0x1C01));
            a.Br(I(4, 1, 0, 0), "next_page");
            a.Br(0x10000000, "done");
            a.L("found");
        }
        static uint[] BuildIcon(int[] layout)
        {
            int x = layout[0], y = layout[1], w = layout[2], h = layout[3];
            var a = new Asm();
            void Mtc1(int freg, float v)
            {
                a.Li(1, Bits(v));
                a.E(0x44800000u | (1u << 16) | ((uint)freg << 11));
            }
            // keep ra and a0-a3 for the game
            a.E(0x27BDFFE0, 0xAFBF0000, 0xAFA40004, 0xAFA50008, 0xAFA6000C, 0xAFA70010);
            a.Li(9, 0x80DCC0 + Spr * 0x130);
            a.E(0x95280000, 0x340AFFFF);
            a.Br(0x150A0000, "state");
            a.E(Jal(LoadCave), 0);
            a.Li(8, Data);
            a.E(I(0x23, 8, 9, 0x10), I(9, 0, 10, 1));
            a.Br(I(5, 9, 10, 0), "done");
            FindPages(a);
            for (uint i = 0; i < 2; i++)                // the 2 icon pictures
            {
                a.Call(0x1361F0, i, HdaBuf, Gdtb[i]);
                a.Li(1, Pages + i * 4);
                a.E(I(0x23, 1, 2, 0), R(0, 2, 8, 6, 0), I(9, 8, 7, 0x400));
                a.Call(0x148E20, Out, Gdtb[i], Tex + i);
                a.Call(0x15BCD0, Spr + i, Obj + i, Draw + i, Tex + i);
                Mtc1(12, 1f); Mtc1(13, 0f); Mtc1(14, 0f); Mtc1(15, 1f);
                a.Call(0x15AE30, Spr + i, (uint)w, (uint)h);
                Mtc1(12, x - 320f); Mtc1(13, 224f - y); Mtc1(14, 100000f);
                a.Call(0x15C040, Spr + i);
                a.Call(0x15BFB0, Spr + i);
            }
            a.Li(9, Last); a.Li(8, 0xFFFFFFFF); a.E(0xAD280000);
            a.L("state");
            a.Li(9, Data);
            a.E(0x8D280000, 0x0008402B);
            a.Li(9, Last);
            a.E(0x8D2A0000);
            a.Br(0x110A0000, "done");
            a.E(0xAD280000);
            a.Br(0x11000000, "normal");
            a.Call(0x15BFB0, Spr);
            a.Call(0x15BF20, Spr + 1);
            a.Br(0x10000000, "done");
            a.L("normal");
            a.Call(0x15BFB0, Spr + 1);
            a.Call(0x15BF20, Spr);
            a.L("done");
            a.E(0x8FBF0000, 0x8FA40004, 0x8FA50008, 0x8FA6000C, 0x8FA70010,
                0x27BD0020, Jump(Cave), 0);
            return a.Done();
        }
        // ---------- helpers ----------
        static uint[] BuildClose(uint w0, uint w1)
        {
            var a = new Asm();
            a.E(0x3C010000u | Hi, 0xAC200000,
                0x27BDFFE0, 0xAFBF0000, 0xAFA40004, 0xAFA50008, 0xAFA6000C, 0xAFA70010);
            for (uint i = 0; i < 2; i++)
                a.E(Jal(0x15BE60), 0x24040000u | (Spr + i));
            a.E(0x8FBF0000, 0x8FA40004, 0x8FA50008, 0x8FA6000C, 0x8FA70010,
                0x27BD0020, w0, Jump(Close + 8), w1);
            return a.Done();
        }
        static uint[] BuildWrap()
        {
            return new uint[] {
                0x27BDFFD0, 0xAFBF0000, 0xAFA40004, 0xAFA50008, 0xAFA6000C, 0xAFA70010,
                0xE7AC0014, 0xE7AD0018, 0xE7AE001C,
                Jal(IconCopy), 0,
                0x8FA40004, 0x8FA50008, 0x8FA6000C, 0x8FA70010,
                0xC7AC0014, 0xC7AD0018, 0xC7AE001C,
                0x8FBF0000, 0x27BD0030, Jump(FadeIn), 0 };
        }
        static uint[] BuildMute()
        {
            return new uint[] {
                0x27BDFFE0, 0xAFBF0000, 0x7FB00010, 0x24100000,
                Jal(SeStop), 0x02002021, 0x26100001, 0x2A010030, 0x1420FFFB, 0,
                0x8FBF0000, 0x7BB00010, 0x03E00008, 0x27BD0020 };
        }
        static uint[] BuildRestart(string mode)
        {
            var a = new Asm();
            a.E(Jal(Mute), 0,
                Jal(BgmFree), 0x24040000,
                Jal(BgmFree), 0x24040001,
                // short wait for the sound driver
                0x3C080040, 0x2508FFFF, 0, 0, 0, 0, 0, 0x1500FFF9, 0);
            a.Li(4, PathStr);
            // a1 = number of arguments, a2 = argument list
            if (mode != null) { a.E(0x24050001); a.Li(6, Argv); }
            else a.E(0x24050000, 0x24060000);
            // LoadExecPS2
            a.E(0x24030006, 0x0000000C, 0x1000FFFF, 0);
            return a.Done();
        }
        static uint[] BuildKeep(uint first, uint second)
        {
            var a = new Asm();
            a.E(I(9, 0, 1, 0x108));
            a.Br(I(5, 4, 1, 0), "hide");                // not the paw
            a.E(I(0x0F, 0, 24, (int)Hi), I(0x23, 24, 25, 0), I(9, 25, 25, -2), I(0x0B, 25, 25, 2));
            a.Br(I(4, 25, 0, 0), "hide");               // Return dialog not open
            a.E(I(0x0F, 0, 25, (int)(NewBase >> 16)), R(31, 25, 1, 0, 0x2B));
            a.Br(I(4, 1, 0, 0), "hide");                // the mod itself is hiding it
            a.E(0x03E00008, 0);
            a.L("hide");
            a.E(first, second, Jump(PawHide + 8), 0);
            return a.Done();
        }
        // ---------- files ----------
        static Exception Fail(string message) { return new InvalidOperationException(message); }
        static uint U32(byte[] b, long pos) { return BitConverter.ToUInt32(b, checked((int)pos)); }
        static void SetU32(byte[] b, long pos, uint v)
        {
            BitConverter.GetBytes(v).CopyTo(b, pos);
        }
        static List<uint[]> Segments(byte[] elf)
        {
            if (elf.Length < 0x34 || elf[0] != 0x7F || elf[1] != 'E' || elf[2] != 'L' || elf[3] != 'F')
                throw Fail("this is not SLUS_202.51 (ELF file)");
            uint phoff = U32(elf, 0x1C);
            int phsize = BitConverter.ToUInt16(elf, 0x2A);
            int phnum = BitConverter.ToUInt16(elf, 0x2C);
            var list = new List<uint[]>();
            for (int i = 0; i < phnum; i++)
            {
                var s = new uint[8];
                for (int k = 0; k < 8; k++) s[k] = U32(elf, phoff + i * phsize + k * 4);
                list.Add(s);
            }
            return list;
        }
        static long Offset(byte[] elf, uint addr)
        {
            foreach (var s in Segments(elf))
                if (s[0] == 1 && s[2] <= addr && addr < s[2] + s[4])
                    return (long)s[1] + addr - s[2];
            throw Fail("address " + addr.ToString("X") + " is not in the ELF");
        }
        static uint R32(byte[] elf, uint addr) { return U32(elf, Offset(elf, addr)); }
        static void CheckHda(byte[] hda)
        {
            if (hda.Length < 0x30 || U32(hda, 0) != 0x10) throw Fail("RETURN.HDA is not a HDA file");
            for (int i = 0; i < 4; i++)
            {
                uint off = U32(hda, 0x10 + i * 4);
                if (off == 0 || off >= hda.Length - 0x20) throw Fail("RETURN.HDA slot " + i + " is empty or bad");
                bool text = i == 2 || i == 3;
                if (!text && U32(hda, 0x14 + off) > 0x1800) throw Fail("RETURN.HDA picture " + i + " is bigger than 6 KB");
                if (text && U32(hda, 0x10 + off) != 0) throw Fail("RETURN.HDA text slots must not be compressed");
            }
        }
        // ---------- SLUS ----------
        static bool HasMod(byte[] elf)
        {
            return Encoding.ASCII.GetString(elf).Contains("CGDATA\0COMMON\0RETURN.HDA");
        }
        static byte[] PatchElf(byte[] data, uint hdaMax, bool yesDefault, string mode, int[] layout)
        {
            var elf = (byte[])data.Clone();
            var segs = Segments(elf);
            uint phoff = U32(elf, 0x1C);
            int phsize = BitConverter.ToUInt16(elf, 0x2A);
            uint hiW = R32(elf, 0x100060), loW = R32(elf, 0x100068);
            if (hiW >> 16 != 0x3C04 || loW >> 16 != 0x2484)
                throw Fail("heap setup code is different, not patching");
            uint top = (uint)((int)(hiW << 16) + (short)(loW & 0xFFFF));
            foreach (var s in segs)
                if (s[0] == 1) top = Math.Max(top, s[2] + s[5]);
            Place(Math.Max((top + 0xFFFF) & ~0xFFFFu, 0x870000u));
            uint[,] expected = {
                { Hook, Orig }, { MenuFade, Jal(FadeIn) }, { Step1Call, Jal(Step1) } };
            for (int i = 0; i < expected.GetLength(0); i++)
                if (R32(elf, expected[i, 0]) != expected[i, 1])
                    throw Fail("unexpected code at " + expected[i, 0].ToString("X") + ", not patching");
            uint w0 = R32(elf, Close), w1 = R32(elf, Close + 4);
            uint op = w1 >> 26;
            if (w0 >> 16 != 0x27BD || (op != 0x1F && op != 0x2B && op != 0x3F))
                throw Fail("menu close code is different, not patching");
            uint blobSize = HdaBuf - NewBase + hdaMax;
            var blob = new byte[blobSize];
            void Put(uint addr, byte[] b) { b.CopyTo(blob, (int)(addr - NewBase)); }
            void Words(uint addr, uint[] code, int limit)
            {
                if (code.Length * 4 > limit)
                    throw Fail("code at " + addr.ToString("X") + " is too long");
                for (int i = 0; i < code.Length; i++)
                    SetU32(blob, addr - NewBase + i * 4, code[i]);
            }
            uint[] icon = BuildIcon(layout);
            var copy = (uint[])icon.Clone();
            copy[copy.Length - 2] = 0x03E00008;         // same code, but returns
            Words(Cave, BuildCross(yesDefault), 0x8000);
            Words(IconCave, icon, 0x800);
            Words(IconCopy, copy, 0x800);
            Words(CloseCave, BuildClose(w0, w1), 0x400);
            Words(Wrap, BuildWrap(), 0x200);
            Words(Mute, BuildMute(), 0x80);
            Words(Restart, BuildRestart(mode), 0x80);
            Words(LoadCave, BuildLoad(hdaMax), 0x1000);
            uint keep = CloseCave + 0xC00;
            uint k0 = R32(elf, PawHide), k1 = R32(elf, PawHide + 4);
            foreach (uint w in new[] { k0, k1 })
            {
                uint o = w >> 26;
                if ((o >= 1 && o <= 7) || (o >= 20 && o <= 23) || (o == 0 && ((w & 0x3F) == 8 || (w & 0x3F) == 9)))
                    throw Fail("paw hide code is different, not patching");
            }
            Words(keep, BuildKeep(k0, k1), 0x100);
            Put(Names, Encoding.ASCII.GetBytes("CGDATA\0COMMON\0RETURN.HDA\0\0"));
            Put(PathStr, Encoding.ASCII.GetBytes("cdrom0:\\SLUS_202.51;1\0"));
            if (mode != null)
            {
                Put(Mark, Encoding.ASCII.GetBytes(Marker));
                Words(Argv, new uint[] { Mark, 0 }, 8);
                Words(Skip, BuildSkip(mode), 0x400);
            }
            int x = layout[0], y = layout[1], hx = layout[4], hy = layout[5];
            Words(Data, new uint[] { 0, Bits(x + hx - 320f), Bits(224f - (y + hy)) }, 12);
            Words(SHdr, new uint[] { 0, 16, 17 }, 12);
            Put(SBody, new byte[] { 0, 0, 0, 0x0A, 1, 0, 2, 0x0B, 0, 1, 0, 0x0B, 1, 2, 0, 0x0C, 0x0C, 0x0C });
            uint heap = NewBase + blobSize;
            void Patch(uint addr, uint value) { SetU32(elf, Offset(elf, addr), value); }
            Patch(Hook, Jal(IconCave));
            Patch(Close, Jump(CloseCave));
            Patch(Close + 4, 0);
            Patch(MenuFade, Jal(Wrap));
            Patch(PawHide, Jump(keep));
            Patch(PawHide + 4, 0);
            Patch(0x100060, 0x3C040000u | ((heap + 0x8000) >> 16));
            Patch(0x100068, 0x24840000u | (heap & 0xFFFF));
            if (mode != null) Patch(Step1Call, Jal(Skip));
            // put the mod at the end of the file
            var last = segs[segs.Count - 1];
            bool extend = segs.Count > 1 && last[0] == 1 && last[4] == last[5]
                && (long)last[1] + last[4] == elf.Length && last[2] < NewBase;
            int blobStart = extend ? (int)(last[1] + NewBase - last[2]) : (elf.Length + 0xFFF) & ~0xFFF;
            var result = new byte[blobStart + blob.Length];
            elf.CopyTo(result, 0);
            blob.CopyTo(result, blobStart);
            if (extend)
            {
                long ph = phoff + (segs.Count - 1) * phsize;
                SetU32(result, ph + 16, (uint)(result.Length - last[1]));
                SetU32(result, ph + 20, (uint)(result.Length - last[1]));
            }
            else
            {
                // write a new program header table at the end of the file
                int tablePos = result.Length;
                Array.Resize(ref result, tablePos + (segs.Count + 1) * phsize);
                Array.Copy(elf, (int)phoff, result, tablePos, segs.Count * phsize);
                int ph = tablePos + segs.Count * phsize;
                uint len = (uint)blob.Length;
                uint[] header = { 1, (uint)blobStart, NewBase, NewBase, len, len, 7, 0x1000 };
                for (int k = 0; k < header.Length; k++) SetU32(result, ph + k * 4, header[k]);
                SetU32(result, 0x1C, (uint)tablePos);
                BitConverter.GetBytes((ushort)(segs.Count + 1)).CopyTo(result, 0x2C);
            }
            return result;
        }
        // ---------- RETURN.HDA ----------
        static byte[] StoredHda()
        {
            byte[] hda;
            using (var input = new MemoryStream(Convert.FromBase64String(ReturnHdaData.Base64)))
            using (var inflate = new DeflateStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                inflate.CopyTo(output);
                hda = output.ToArray();
            }
            string hash;
            using (var md5 = MD5.Create())
                hash = BitConverter.ToString(md5.ComputeHash(hda)).Replace("-", "").ToLowerInvariant();
            if (hda.Length != HdaSize || hash != HdaMd5)
                throw Fail("no good stored RETURN.HDA, nothing was written");
            return hda;
        }
        static void WriteHda(string path, byte[] hda)
        {
            using (var f = new FileStream(path, FileMode.CreateNew))    // never overwrite
                f.Write(hda, 0, hda.Length);
            Console.WriteLine("created " + Path.GetFullPath(path) + " (" + hda.Length + " bytes)");
        }
        // ---------- command line ----------
        public static void Run(string[] args)
        {
            if (args.Length == 2 && args[1].ToLower() == "--makehda")
            {
                if (File.Exists("RETURN.HDA"))
                    throw Fail("RETURN.HDA is already here, it was NOT changed");
                WriteHda(Path.GetFullPath("RETURN.HDA"), StoredHda());
                return;
            }
            // icon X, Y, width, height, hand X, hand Y
            int[] layout = { 65, 345, 72, 100, -25, 10 };
            var files = new List<string>();
            var modes = new HashSet<string>();
            bool yesDefault = false, noHda = false;
            int hdaKb = 64;
            for (int i = 1; i < args.Length; i++)
            {
                string arg = args[i], low = arg.ToLower();
                if (low == "--help" || low == "-h" || low == "help")
                {
                    Console.WriteLine(Usage);
                    return;
                }
                else if (low == "--yesdefault") yesDefault = true;
                else if (low == "--nohda") noHda = true;
                else if (low == "--start" || low == "--startdog") modes.Add(low.Substring(2));
                else if (low == "--hdamax")
                {
                    if (i + 1 >= args.Length || !int.TryParse(args[i + 1], out hdaKb) || hdaKb < 8 || hdaKb > 1024)
                        throw Fail("--hdamax needs a number from 8 to 1024");
                    i++;
                }
                else if (low == "--icon" || low == "--hand")
                {
                    int first = low == "--icon" ? 0 : 4;
                    int count = low == "--icon" ? 4 : 2;
                    for (int k = 0; k < count; k++)
                        if (i + 1 + k >= args.Length || !int.TryParse(args[i + 1 + k], out layout[first + k]))
                            throw Fail(low + " needs " + count + " whole numbers");
                    i += count;
                }
                else if (arg.StartsWith("--")) throw Fail("unknown option " + arg + " (see returnmenu --help)");
                else files.Add(arg);
            }
            if (files.Count != 1)
            {
                Console.WriteLine(Usage);
                return;
            }
            if (modes.Count > 1) throw Fail("use --start or --startdog, not both");
            if (layout[0] < 0 || layout[0] > 640 || layout[1] < 0 || layout[1] > 448 ||
                layout[2] < 1 || layout[2] > 640 || layout[3] < 1 || layout[3] > 448)
                throw Fail("icon must be: X 0-640, Y 0-448, W 1-640, H 1-448");
            string mode = null;
            foreach (string m in modes) mode = m;
            Apply(Path.GetFullPath(files[0]), yesDefault, noHda, mode, layout, (uint)hdaKb * 1024);
        }
        static void Apply(string path, bool yesDefault, bool noHda, string mode, int[] layout, uint hdaMax)
        {
            byte[] data = File.ReadAllBytes(path);
            string backup = path + ".bak";
            bool fresh = !HasMod(data);
            if (!fresh)
            {
                if (!File.Exists(backup)) throw Fail("already modded and no .bak found");
                Console.WriteLine("already modded, rebuilding from " + backup);
                data = File.ReadAllBytes(backup);
            }
            string hdaPath = Path.Combine(Path.GetDirectoryName(path), "RETURN.HDA");
            bool exists = File.Exists(hdaPath);
            byte[] hda = exists ? File.ReadAllBytes(hdaPath) : StoredHda();
            CheckHda(hda);
            if (hda.Length > 1024 * 1024) throw Fail("RETURN.HDA is bigger than 1024 KB");
            // room for your file, in whole disc sectors
            hdaMax = (Math.Max(hdaMax, (uint)hda.Length) + 0x7FF) & ~0x7FFu;
            byte[] elf = PatchElf(data, hdaMax, yesDefault, mode, layout);
            if (fresh) File.Copy(path, backup, true);
            File.WriteAllBytes(path, elf);
            if (!noHda && !exists)
            {
                WriteHda(hdaPath, hda);
            }
            Console.WriteLine("OK: modded " + path + " (" + elf.Length + " bytes)");
            Console.WriteLine("put RETURN.HDA in the ISO as CGDATA/COMMON/RETURN.HDA (up to " + hdaMax / 1024 + " KB)");
            Console.WriteLine("after return: " + (mode == null ? "full reboot"
                : mode == "start" ? "straight to menu" : "dog scene, then menu"));

            Console.WriteLine("dialog starts on: " + (yesDefault ? "Yes" : "No"));
            Console.WriteLine("icon: " + layout[0] + " " + layout[1] + " " + layout[2] + " " + layout[3]
                + "   hand: " + layout[4] + " " + layout[5]);
            Console.WriteLine("run with --help to see all options");
            Console.WriteLine();

            Console.ForegroundColor =
                ConsoleColor.Green;
            Console.WriteLine("Finished.");
            Console.ResetColor();
        }
    }
}
