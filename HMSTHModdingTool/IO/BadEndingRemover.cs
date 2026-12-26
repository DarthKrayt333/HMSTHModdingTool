using System;
using System.IO;
using System.Collections.Generic;

namespace HMSTHModdingTool.BadEndingRemover
{
    // =============================================
    // BAD ENDING REMOVER v1.1.0
    // =============================================
    // Ported from Python HMSTH-Bad-Ending-Remover
    // Original: https://github.com/DarthKrayt333/
    //           HMSTH-Bad-Ending-Remover
    //
    // Removes:
    //   - 1-year cap
    //   - Year 2 Winter 30 bad ending
    //   - Winter -> Spring season transition crash
    //   - Spring 1 (hour 0-5) scene/loader bug and
    //     freeze after waiting through midnight on
    //     Winter 30 without sleeping
    //
    // Supports: ELF, ISO (2048), BIN (2352)
    // =============================================
    public static class BadEndingRemover
    {
        private struct PatchEntry
        {
            public uint Ps2Addr;
            public uint PatchValue;
            public string Description;
        }

        private static readonly PatchEntry[] PATCHES = new PatchEntry[]
        {
            new PatchEntry { Ps2Addr = 0x0017800C, PatchValue = 0x1000002B,
                Description = "Remove 1-year cap / Skip Y2W30 bad-end gate" },
            new PatchEntry { Ps2Addr = 0x00178040, PatchValue = 0x00000000,
                Description = "NOP bad-end cutscene call (safety)" },
            new PatchEntry { Ps2Addr = 0x001A1CE4, PatchValue = 0x30420003,
                Description = "Season wrap #1: sleep first rollover" },
            new PatchEntry { Ps2Addr = 0x001A1E24, PatchValue = 0x30420003,
                Description = "Season wrap #2: sleep Winter->Spring path" },
        };

        // ---------------------------------------------
        // SPRING 1 MIDNIGHT FIX (93 words)
        // ---------------------------------------------
        // At day 1 / hour < 6 the game looks up the
        // PREVIOUS season as (season - 1) = -1 on
        // Spring 1.
        //  A) 11 loader sites: previous season is
        //     clamped to Spring (R - (R != 0)).
        //  B) 60-word block at 0x150314: if the spring
        //     entity has an empty record (this froze
        //     the game) the winter entity is used.
        //  C) 11 words kept from the earlier fix.
        // A word is written only when it holds the
        // original code, the earlier fix, or the new
        // code. Anything else: the whole fix is skipped.
        private struct FixEntry
        {
            public uint Ps2Addr;
            public uint OldValue;
            public uint AltValue;
            public uint NewValue;
        }

        private static FixEntry G(uint addr, uint oldVal, uint altVal, uint newVal)
        {
            FixEntry e;
            e.Ps2Addr = addr;
            e.OldValue = oldVal;
            e.AltValue = altVal;
            e.NewValue = newVal;
            return e;
        }

        private static FixEntry F(uint addr, uint oldVal, uint newVal)
        {
            return G(addr, oldVal, oldVal, newVal);
        }

        // site, R (season reg), D (dest reg),
        // original +4, original +8, earlier fix +4, earlier fix +8
        private static readonly uint[,] SPRING_SITES = new uint[,]
        {
            { 0x14D240, 2, 17, 0x304200FF, 0x2451FFFF, 0x24420003, 0x30510003 },
            { 0x14D278, 4,  2, 0x308200FF, 0x2442FFFF, 0x24820003, 0x30420003 },
            { 0x14D298, 2, 17, 0x304200FF, 0x2451FFFF, 0x24420003, 0x30510003 },
            { 0x14D2BC, 2, 17, 0x304200FF, 0x2451FFFF, 0x24420003, 0x30510003 },
            { 0x14D740, 2,  2, 0x304400FF, 0x2482FFFF, 0x24440003, 0x30820003 },
            { 0x14D7C4, 2,  2, 0x304300FF, 0x2462FFFF, 0x24430003, 0x30620003 },
            { 0x14D8C8, 2,  2, 0x304400FF, 0x2482FFFF, 0x24440003, 0x30820003 },
            { 0x14D94C, 3,  2, 0x306200FF, 0x2442FFFF, 0x24620003, 0x30420003 },
            { 0x14EC2C, 2,  2, 0x304200FF, 0x2442FFFF, 0x24420003, 0x30420003 },
            { 0x1B6298, 2,  2, 0x304200FF, 0x2442FFFF, 0x24420003, 0x30420003 },
            { 0x1B631C, 2,  2, 0x304200FF, 0x2442FFFF, 0x24420003, 0x30420003 },
        };

        private const uint SPRING_B_ADDR = 0x00150314;

        private static readonly uint[] SPRING_B_OLD = new uint[]
        {
            0x9022A2F7, 0x304300FF, 0x24020003, 0x14620038,
            0x00000000, 0x3C010086, 0x9022A2F6, 0x304300FF,
            0x24020001, 0x14620011, 0x00000000, 0x3C010086,
            0x9022A2F5, 0x304200FF, 0x28410006, 0x1020000B,
            0x00000000, 0x93A20060, 0x304300FF, 0x3C020024,
            0x244226B0, 0x00431021, 0x90420000, 0x304200FF,
            0x3050FFFF, 0x1000002A, 0x00000000, 0x93A20060,
            0x304300FF, 0x2402000A, 0x14620005, 0x00000000,
            0x24020056, 0x3050FFFF, 0x10000021, 0x00000000,
            0x93A20060, 0x304300FF, 0x2402000B, 0x10620006,
            0x00000000, 0x93A20060, 0x304300FF, 0x2402000C,
            0x14620005, 0x00000000, 0x24020057, 0x3050FFFF,
            0x10000013, 0x00000000, 0x93A20060, 0x304300FF,
            0x3C020024, 0x244226B0, 0x00431021, 0x90420000,
            0x304200FF, 0x3050FFFF, 0x10000009, 0x00000000,
        };

        private static readonly uint[] SPRING_B_NEW = new uint[]
        {
            0x93A30060, 0x3C010024, 0x242126B0, 0x00230821,
            0x90300000, 0x3C010086, 0x8C22A2F4, 0x00021202,
            0x2448FF00, 0x2D080006, 0x1500001B, 0x00000000,
            0x00024402, 0x24090003, 0x1509002D, 0x00000000,
            0x3048FFFF, 0x2508FF00, 0x2D080006, 0x15000028,
            0x00000000, 0x2408000A, 0x14680005, 0x00000000,
            0x24020056, 0x3050FFFF, 0x10000029, 0x00000000,
            0x2408000B, 0x10680004, 0x00000000, 0x2408000C,
            0x1468001B, 0x00000000, 0x24020057, 0x3050FFFF,
            0x1000001F, 0x00000000, 0x26020001, 0x00024180,
            0x000848C0, 0x01284823, 0x3C010026, 0x8C287650,
            0x01284821, 0x952901A4, 0x3408FFFF, 0x1528000C,
            0x00000000, 0x1000FFE3, 0x00000000, 0x00000000,
            0x00000000, 0x00000000, 0x00000000, 0x00000000,
            0x00000000, 0x00000000, 0x00000000, 0x00000000,
        };

        private static FixEntry[] BuildSpringFix()
        {
            var list = new List<FixEntry>();
            // A) loader sites
            for (int i = 0; i < SPRING_SITES.GetLength(0); i++)
            {
                uint site = SPRING_SITES[i, 0];
                uint r = SPRING_SITES[i, 1];
                uint d = SPRING_SITES[i, 2];
                uint w1 = 0x0000082Bu | (r << 16);                       // sltu at,zero,R
                uint w2 = (r << 21) | (1u << 16) | (d << 11) | 0x23u;    // subu D,R,at
                list.Add(G(site + 4, SPRING_SITES[i, 3], SPRING_SITES[i, 5], w1));
                list.Add(G(site + 8, SPRING_SITES[i, 4], SPRING_SITES[i, 6], w2));
            }
            // C) words kept from the earlier fix
            list.Add(F(0x0014DF7C, 0x2462FFFF, 0x24620003));
            list.Add(F(0x0014DF80, 0xA3A2011D, 0x30420003));
            list.Add(F(0x0014DF84, 0x2402001E, 0xA3A2011D));
            list.Add(F(0x0014DF88, 0xA3A2011E, 0x2402001E));
            list.Add(F(0x0014DF90, 0x00000000, 0xA3A2011E));
            list.Add(F(0x00150928, 0x2603FFFF, 0x26030003));
            list.Add(F(0x0015092C, 0x307000FF, 0x30700003));
            list.Add(F(0x001838C4, 0x2602FFFF, 0x26020003));
            list.Add(F(0x001838C8, 0x305000FF, 0x30500003));
            list.Add(F(0x001AABA8, 0x2482FFFF, 0x24820003));
            list.Add(F(0x001AABAC, 0x3C010086, 0x30420003));
            // B) 60-word block
            for (int i = 0; i < SPRING_B_OLD.Length; i++)
                list.Add(F(SPRING_B_ADDR + 4u * (uint)i, SPRING_B_OLD[i], SPRING_B_NEW[i]));
            return list.ToArray();
        }

        private static readonly FixEntry[] SPRING_FIX = BuildSpringFix();

        private const int ISO_SECTOR_SIZE = 2048;

        private static void P(ConsoleColor c, string s)
        {
            Console.ForegroundColor = c;
            Console.WriteLine(s);
            Console.ResetColor();
        }

        private static void Banner(string title)
        {
            string line = "=============================================";
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine();
            Console.WriteLine(line);
            Console.WriteLine("  Bad Ending Remover - " + title);
            Console.WriteLine(line);
            Console.ResetColor();
            Console.WriteLine();
        }

        // =============================================
        // SECTOR FORMAT
        // =============================================
        private class SectorFormat
        {
            public int SectorSize;
            public int DataSize;
            public int DataOffset;

            public SectorFormat(int sectorSize, int dataSize, int dataOffset)
            {
                SectorSize = sectorSize;
                DataSize = dataSize;
                DataOffset = dataOffset;
            }

            public long LogicalToPhysical(long sectorStartLba, long logicalOffset)
            {
                long sectorInFile = logicalOffset / DataSize;
                long offsetInSectorData = logicalOffset % DataSize;
                long absoluteLba = sectorStartLba + sectorInFile;
                return (absoluteLba * SectorSize) + DataOffset + offsetInSectorData;
            }

            public byte[] ReadLogical(byte[] discData, long sectorStartLba,
                long logicalOffset, int length)
            {
                var result = new List<byte>(length);
                int remaining = length;
                long currentLogical = logicalOffset;
                while (remaining > 0)
                {
                    long offsetInSector = currentLogical % DataSize;
                    int canRead = Math.Min(remaining, DataSize - (int)offsetInSector);
                    long physicalPos = LogicalToPhysical(sectorStartLba, currentLogical);
                    if (physicalPos + canRead > discData.Length)
                        break;
                    for (int i = 0; i < canRead; i++)
                        result.Add(discData[physicalPos + i]);
                    currentLogical += canRead;
                    remaining -= canRead;
                }
                return result.ToArray();
            }

            public void WriteLogical(string filePath, long sectorStartLba,
                long logicalOffset, byte[] data, byte[] mirror = null)
            {
                int remaining = data.Length;
                long currentLogical = logicalOffset;
                int dataPos = 0;
                using (var fs = new FileStream(filePath, FileMode.Open,
                    FileAccess.Write, FileShare.None))
                {
                    while (remaining > 0)
                    {
                        long offsetInSector = currentLogical % DataSize;
                        int canWrite = Math.Min(remaining, DataSize - (int)offsetInSector);
                        long physicalPos = LogicalToPhysical(sectorStartLba, currentLogical);
                        fs.Seek(physicalPos, SeekOrigin.Begin);
                        fs.Write(data, dataPos, canWrite);
                        // keep the in-memory copy in sync (no re-read)
                        if (mirror != null && physicalPos + canWrite <= mirror.Length)
                            Array.Copy(data, (long)dataPos, mirror, physicalPos, (long)canWrite);
                        currentLogical += canWrite;
                        dataPos += canWrite;
                        remaining -= canWrite;
                    }
                }
            }
        }

        private static readonly SectorFormat FORMAT_2048 = new SectorFormat(2048, 2048, 0);
        private static readonly SectorFormat FORMAT_2352_MODE1 = new SectorFormat(2352, 2048, 16);
        private static readonly SectorFormat FORMAT_2352_MODE2 = new SectorFormat(2352, 2048, 24);

        // =============================================
        // DETECT DISC FORMAT
        // =============================================
        private static SectorFormat DetectDiscFormat(byte[] data)
        {
            var formatsToTest = new[]
            {
                new { Fmt = FORMAT_2048, Start = 16 * 2048 },
                new { Fmt = FORMAT_2352_MODE2, Start = 16 * 2352 },
                new { Fmt = FORMAT_2352_MODE1, Start = 16 * 2352 },
            };
            foreach (var test in formatsToTest)
            {
                int checkPos = test.Start + test.Fmt.DataOffset + 1;
                if (checkPos + 5 <= data.Length)
                {
                    if (data[checkPos] == 'C' && data[checkPos + 1] == 'D' &&
                        data[checkPos + 2] == '0' && data[checkPos + 3] == '0' &&
                        data[checkPos + 4] == '1')
                        return test.Fmt;
                }
            }
            // Check sync pattern for BIN
            byte[] syncPattern = new byte[]
            {
                0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
                0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00
            };
            if (data.Length >= 12)
            {
                bool matchSync = true;
                for (int i = 0; i < 12; i++)
                {
                    if (data[i] != syncPattern[i])
                    {
                        matchSync = false;
                        break;
                    }
                }
                if (matchSync)
                    return FORMAT_2352_MODE2;
            }
            return FORMAT_2048;
        }

        // =============================================
        // ELF PARSER
        // =============================================
        private class ElfParser
        {
            public byte[] Data;
            public List<ElfSegment> Segments = new List<ElfSegment>();
            public bool IsElf = false;

            public class ElfSegment
            {
                public uint FileOffset;
                public uint Vaddr;
                public uint FileSize;
                public uint MemSize;
            }

            public ElfParser(byte[] elfData)
            {
                Data = elfData;
                Parse();
            }

            private void Parse()
            {
                if (Data.Length < 4)
                    return;
                if (Data[0] != 0x7F || Data[1] != 0x45 ||
                    Data[2] != 0x4C || Data[3] != 0x46)
                    return;
                IsElf = true;
                uint ePhoff = BitConverter.ToUInt32(Data, 0x1C);
                ushort ePhentsize = BitConverter.ToUInt16(Data, 0x2A);
                ushort ePhnum = BitConverter.ToUInt16(Data, 0x2C);
                for (int i = 0; i < ePhnum; i++)
                {
                    int phStart = (int)(ePhoff + i * ePhentsize);
                    if (phStart + 24 > Data.Length)
                        break;
                    uint pType = BitConverter.ToUInt32(Data, phStart);
                    uint pOffset = BitConverter.ToUInt32(Data, phStart + 4);
                    uint pVaddr = BitConverter.ToUInt32(Data, phStart + 8);
                    uint pFilesz = BitConverter.ToUInt32(Data, phStart + 16);
                    uint pMemsz = BitConverter.ToUInt32(Data, phStart + 20);
                    if (pType == 1)
                    {
                        Segments.Add(new ElfSegment
                        {
                            FileOffset = pOffset,
                            Vaddr = pVaddr,
                            FileSize = pFilesz,
                            MemSize = pMemsz,
                        });
                    }
                }
            }

            public long Ps2ToElfOffset(uint ps2Addr)
            {
                foreach (var seg in Segments)
                {
                    if (seg.Vaddr <= ps2Addr && ps2Addr < seg.Vaddr + seg.FileSize)
                        return seg.FileOffset + (ps2Addr - seg.Vaddr);
                }
                return -1;
            }
        }

        // =============================================
        // DISC LOCATOR (finds SLUS in ISO/BIN)
        // =============================================
        private class DiscLocator
        {
            public byte[] Data;
            public SectorFormat Fmt;
            public long SlusLba = -1;
            public long SlusSize = -1;

            public DiscLocator(byte[] data, SectorFormat fmt)
            {
                Data = data;
                Fmt = fmt;
            }

            public bool FindSlus(out string method)
            {
                method = null;
                long result = TryIso9660();
                if (result >= 0)
                {
                    method = "iso9660";
                    return true;
                }
                result = TrySectorScan();
                if (result >= 0)
                {
                    SlusLba = result;
                    method = "sector_scan";
                    return true;
                }
                return false;
            }

            private byte[] ReadSectorData(long lba, int offsetInSector = 0, int length = -1)
            {
                if (length < 0)
                    length = Fmt.DataSize - offsetInSector;
                long physicalPos = (lba * Fmt.SectorSize) + Fmt.DataOffset + offsetInSector;
                if (physicalPos + length > Data.Length)
                    return null;
                byte[] result = new byte[length];
                Array.Copy(Data, physicalPos, result, 0, length);
                return result;
            }

            private long TryIso9660()
            {
                try
                {
                    byte[] pvd = ReadSectorData(16);
                    if (pvd == null || pvd[0] != 1 || pvd[1] != 'C' ||
                        pvd[2] != 'D' || pvd[3] != '0' ||
                        pvd[4] != '0' || pvd[5] != '1')
                        return -1;
                    uint rootLba = BitConverter.ToUInt32(pvd, 156 + 2);
                    uint rootSize = BitConverter.ToUInt32(pvd, 156 + 10);
                    var rootData = new List<byte>();
                    int sectorsToRead = (int)((rootSize + 2047) / 2048);
                    for (int i = 0; i < sectorsToRead; i++)
                    {
                        byte[] sec = ReadSectorData(rootLba + i);
                        if (sec == null) break;
                        rootData.AddRange(sec);
                    }
                    byte[] rootBytes = rootData.ToArray();
                    int limit = Math.Min(rootBytes.Length, (int)rootSize);
                    int offset = 0;
                    while (offset < limit)
                    {
                        int entryLen = rootBytes[offset];
                        if (entryLen == 0)
                        {
                            offset = ((offset / 2048) + 1) * 2048;
                            if (offset >= limit)
                                break;
                            continue;
                        }
                        if (offset + entryLen > limit) break;
                        if (entryLen < 33)
                        {
                            offset += entryLen;
                            continue;
                        }
                        int nameLen = rootBytes[offset + 32];
                        if (nameLen > 0 && 33 + nameLen <= entryLen)
                        {
                            string name = System.Text.Encoding.ASCII.GetString(
                                rootBytes, offset + 33, nameLen);
                            int semi = name.IndexOf(';');
                            if (semi >= 0)
                                name = name.Substring(0, semi);
                            string upper = name.ToUpper();
                            if (upper.Contains("SLUS_202.51") ||
                                upper.Contains("SLUS_20251") ||
                                upper.Contains("SLUS-20251"))
                            {
                                uint fileLba = BitConverter.ToUInt32(rootBytes, offset + 2);
                                uint fileSize = BitConverter.ToUInt32(rootBytes, offset + 10);
                                SlusLba = fileLba;
                                SlusSize = fileSize;
                                return fileLba;
                            }
                        }
                        offset += entryLen;
                    }
                    return -1;
                }
                catch
                {
                    return -1;
                }
            }

            private long TrySectorScan()
            {
                long totalSectors = Data.Length / Fmt.SectorSize;
                for (long lba = 0; lba < totalSectors; lba++)
                {
                    byte[] sec = ReadSectorData(lba, 0, 32);
                    if (sec == null) break;
                    if (sec[0] == 0x7F && sec[1] == 0x45 &&
                        sec[2] == 0x4C && sec[3] == 0x46)
                    {
                        if (sec.Length >= 0x1C)
                        {
                            ushort eMachine = BitConverter.ToUInt16(sec, 0x12);
                            uint eEntry = BitConverter.ToUInt32(sec, 0x18);
                            if (eMachine == 0x08 && eEntry >= 0x00100000 &&
                                eEntry <= 0x00200000)
                                return lba;
                        }
                    }
                }
                return -1;
            }

            public byte[] ExtractSlusBytes(int maxSize = 2_000_000)
            {
                if (SlusLba < 0) return null;
                int size = SlusSize > 0 ? (int)SlusSize : maxSize;
                return Fmt.ReadLogical(Data, SlusLba, 0, size);
            }
        }

        // =============================================
        // UNIFIED PATCHER
        // =============================================
        private class Patcher
        {
            public string FilePath;
            public byte[] Data;
            public string FileType = "unknown";
            public SectorFormat Fmt;
            public long SlusLba = 0;
            public ElfParser Elf;
            public bool IsDisc = false;

            public Patcher(string filePath)
            {
                FilePath = filePath;
            }

            public bool Load(out string msg)
            {
                msg = null;
                Data = File.ReadAllBytes(FilePath);
                if (Data.Length >= 4 && Data[0] == 0x7F && Data[1] == 0x45 &&
                    Data[2] == 0x4C && Data[3] == 0x46)
                {
                    FileType = "ELF";
                    IsDisc = false;
                    Elf = new ElfParser(Data);
                    msg = "ELF file detected";
                    return true;
                }
                IsDisc = true;
                Fmt = DetectDiscFormat(Data);
                if (Fmt.SectorSize == 2048)
                    FileType = "ISO (2048 byte sectors)";
                else if (Fmt.DataOffset == 24)
                    FileType = "BIN (2352 byte sectors, Mode 2 Form 1)";
                else
                    FileType = "BIN (2352 byte sectors, Mode 1)";
                var locator = new DiscLocator(Data, Fmt);
                string method;
                if (!locator.FindSlus(out method))
                {
                    msg = "SLUS_202.51 not found in " + FileType;
                    return false;
                }
                SlusLba = locator.SlusLba;
                byte[] slusBytes = locator.ExtractSlusBytes();
                if (slusBytes == null || slusBytes.Length < 4 ||
                    slusBytes[0] != 0x7F || slusBytes[1] != 0x45 ||
                    slusBytes[2] != 0x4C || slusBytes[3] != 0x46)
                {
                    msg = "SLUS at LBA " + SlusLba + " but content is not ELF";
                    return false;
                }
                Elf = new ElfParser(slusBytes);
                long physOff = SlusLba * Fmt.SectorSize;
                msg = FileType + " detected. SLUS at LBA " + SlusLba +
                    " (physical offset 0x" + physOff.ToString("X") +
                    ", method: " + method + ")";
                return true;
            }

            public long GetPhysicalOffset(uint ps2Addr)
            {
                if (Elf == null || !Elf.IsElf)
                    return -1;
                long elfOffset = Elf.Ps2ToElfOffset(ps2Addr);
                if (elfOffset < 0) return -1;
                if (!IsDisc)
                    return elfOffset;
                return Fmt.LogicalToPhysical(SlusLba, elfOffset);
            }

            public byte[] ReadPs2(uint ps2Addr, int size)
            {
                if (Elf == null || !Elf.IsElf)
                    return null;
                long elfOffset = Elf.Ps2ToElfOffset(ps2Addr);
                if (elfOffset < 0) return null;
                if (!IsDisc)
                {
                    if (elfOffset + size > Data.Length)
                        return null;
                    byte[] result = new byte[size];
                    Array.Copy(Data, elfOffset, result, 0, size);
                    return result;
                }
                return Fmt.ReadLogical(Data, SlusLba, elfOffset, size);
            }

            public long WritePs2(uint ps2Addr, byte[] data)
            {
                if (Elf == null || !Elf.IsElf)
                    throw new Exception("ELF parser not initialized");
                long elfOffset = Elf.Ps2ToElfOffset(ps2Addr);
                if (elfOffset < 0)
                    throw new Exception("PS2 address 0x" + ps2Addr.ToString("X8") +
                        " not mapped to file");
                if (!IsDisc)
                {
                    using (var fs = new FileStream(FilePath, FileMode.Open,
                        FileAccess.Write, FileShare.None))
                    {
                        fs.Seek(elfOffset, SeekOrigin.Begin);
                        fs.Write(data, 0, data.Length);
                    }
                    Array.Copy(data, 0, Data, elfOffset, data.Length);
                    return elfOffset;
                }
                // writes the file and updates the cached Data in place
                Fmt.WriteLogical(FilePath, SlusLba, elfOffset, data, Data);
                return Fmt.LogicalToPhysical(SlusLba, elfOffset);
            }
        }

        // =============================================
        // SPRING 1 FIX HELPERS
        // =============================================
        // todo = words holding the original code or the earlier fix
        // done = words already holding the new code
        // bad  = words holding anything else
        private static void ClassifySpringFix(Patcher patcher,
            List<FixEntry> todo, out int done, List<string> bad)
        {
            done = 0;
            foreach (var f in SPRING_FIX)
            {
                byte[] cur = patcher.ReadPs2(f.Ps2Addr, 4);
                if (cur == null || cur.Length < 4)
                {
                    bad.Add("0x" + f.Ps2Addr.ToString("X8") + ": not readable");
                    continue;
                }
                uint v = BitConverter.ToUInt32(cur, 0);
                if (v == f.NewValue)
                    done++;
                else if (v == f.OldValue || v == f.AltValue)
                    todo.Add(f);
                else
                    bad.Add("0x" + f.Ps2Addr.ToString("X8") + ": found 0x" +
                        v.ToString("X8") + ", expected 0x" +
                        f.OldValue.ToString("X8") + " or 0x" +
                        f.NewValue.ToString("X8"));
            }
        }

        private static void ApplySpringFix(Patcher patcher, ref int applied, ref int failed)
        {
            var todo = new List<FixEntry>();
            var bad = new List<string>();
            int done;
            ClassifySpringFix(patcher, todo, out done, bad);
            if (bad.Count > 0)
            {
                P(ConsoleColor.Red, "  [FAIL] Spring 1 midnight fix skipped, nothing written for it.");
                P(ConsoleColor.Red, "         " + bad.Count +
                    " word(s) do not match the expected SLUS_202.51 code:");
                for (int i = 0; i < bad.Count && i < 8; i++)
                    Console.WriteLine("         " + bad[i]);
                if (bad.Count > 8)
                    Console.WriteLine("         ...");
                failed++;
                return;
            }
            int written = 0;
            foreach (var f in todo)
            {
                try
                {
                    patcher.WritePs2(f.Ps2Addr, BitConverter.GetBytes(f.NewValue));
                    byte[] verify = patcher.ReadPs2(f.Ps2Addr, 4);
                    if (verify != null && verify.Length == 4 &&
                        BitConverter.ToUInt32(verify, 0) == f.NewValue)
                        written++;
                    else
                    {
                        P(ConsoleColor.Red, "  [FAIL] 0x" + f.Ps2Addr.ToString("X8") +
                            ": verify failed");
                        failed++;
                    }
                }
                catch (Exception ex)
                {
                    P(ConsoleColor.Red, "  [ERR] 0x" + f.Ps2Addr.ToString("X8") +
                        ": " + ex.Message);
                    failed++;
                }
            }
            P(ConsoleColor.Green, "  [OK] Spring 1 midnight fix: " + written +
                " written, " + done + " already present (of " +
                SPRING_FIX.Length + " words)");
            applied += written + done;
        }

        // =============================================
        // PUBLIC API
        // =============================================
        public static void Analyze(string filePath)
        {
            Banner("Analyze File");
            if (!File.Exists(filePath))
            {
                TextOut.PrintError("File not found: " + filePath);
                return;
            }
            var patcher = new Patcher(filePath);
            string msg;
            if (!patcher.Load(out msg))
            {
                P(ConsoleColor.Yellow, "  " + msg);
                return;
            }
            P(ConsoleColor.Green, "  " + msg);
            Console.WriteLine();
            P(ConsoleColor.White, "  ELF Program Headers:");
            for (int i = 0; i < patcher.Elf.Segments.Count; i++)
            {
                var seg = patcher.Elf.Segments[i];
                Console.WriteLine("    Segment " + i + ": file_offset=0x" +
                    seg.FileOffset.ToString("X") + ", vaddr=0x" +
                    seg.Vaddr.ToString("X8") + ", filesz=" + seg.FileSize);
            }
            Console.WriteLine();
            P(ConsoleColor.White, "  Patch Verification (current values):");
            foreach (var patch in PATCHES)
            {
                byte[] current = patcher.ReadPs2(patch.Ps2Addr, 4);
                long physOff = patcher.GetPhysicalOffset(patch.Ps2Addr);
                if (current == null)
                {
                    P(ConsoleColor.Red, "    0x" + patch.Ps2Addr.ToString("X8") +
                        ": READ ERROR");
                    continue;
                }
                uint curVal = BitConverter.ToUInt32(current, 0);
                bool alreadyPatched = curVal == patch.PatchValue;
                Console.WriteLine("    0x" + patch.Ps2Addr.ToString("X8") +
                    " -> physical 0x" + physOff.ToString("X"));
                P(alreadyPatched ? ConsoleColor.Green : ConsoleColor.Yellow,
                    "      Current: 0x" + curVal.ToString("X8") +
                    ", Will patch to: 0x" + patch.PatchValue.ToString("X8") +
                    (alreadyPatched ? " (ALREADY PATCHED)" : ""));
                P(ConsoleColor.DarkGray, "      " + patch.Description);
            }
            Console.WriteLine();
            P(ConsoleColor.White, "  Spring 1 midnight fix (" + SPRING_FIX.Length + " words):");
            var sfTodo = new List<FixEntry>();
            var sfBad = new List<string>();
            int sfDone;
            ClassifySpringFix(patcher, sfTodo, out sfDone, sfBad);
            P((sfTodo.Count == 0 && sfBad.Count == 0)
                ? ConsoleColor.Green : ConsoleColor.Yellow,
                "    already patched: " + sfDone + ", to patch: " +
                sfTodo.Count + ", mismatch: " + sfBad.Count);
            for (int i = 0; i < sfBad.Count && i < 8; i++)
                P(ConsoleColor.Red, "    " + sfBad[i]);
            Console.WriteLine();
            P(ConsoleColor.Green, "  [OK] Analysis complete.");
        }

        public static void Apply(string filePath, bool createBackup = true,
            bool includeSpringFix = true)
        {
            Banner("Apply Patches");
            if (!File.Exists(filePath))
            {
                TextOut.PrintError("File not found: " + filePath);
                return;
            }
            var patcher = new Patcher(filePath);
            string msg;
            if (!patcher.Load(out msg))
            {
                P(ConsoleColor.Yellow, "  " + msg);
                return;
            }
            P(ConsoleColor.Green, "  " + msg);
            Console.WriteLine();

            if (createBackup)
            {
                string backupPath = filePath + ".bak";
                if (!File.Exists(backupPath))
                {
                    P(ConsoleColor.Yellow, "  [*] Creating backup...");
                    try
                    {
                        File.Copy(filePath, backupPath);
                        P(ConsoleColor.Green, "  [OK] Backup: " + Path.GetFileName(backupPath));
                    }
                    catch (Exception ex)
                    {
                        P(ConsoleColor.Yellow, "  [FAIL] Backup failed: " + ex.Message);
                    }
                }
                else
                    P(ConsoleColor.DarkGray, "  [*] Backup exists: " + Path.GetFileName(backupPath));
                Console.WriteLine();
            }

            int applied = 0;
            int failed = 0;
            foreach (var patch in PATCHES)
            {
                try
                {
                    byte[] current = patcher.ReadPs2(patch.Ps2Addr, 4);
                    if (current == null)
                    {
                        P(ConsoleColor.Red, "  [FAIL] 0x" + patch.Ps2Addr.ToString("X8") +
                            ": address not in file");
                        failed++;
                        continue;
                    }
                    byte[] patchBytes = BitConverter.GetBytes(patch.PatchValue);
                    long physOff = patcher.WritePs2(patch.Ps2Addr, patchBytes);
                    byte[] verify = patcher.ReadPs2(patch.Ps2Addr, 4);
                    bool ok = verify != null && verify.Length == 4;
                    for (int i = 0; ok && i < 4; i++)
                        if (verify[i] != patchBytes[i])
                            ok = false;
                    if (ok)
                    {
                        P(ConsoleColor.Green, "  [OK] 0x" + patch.Ps2Addr.ToString("X8") +
                            " (physical 0x" + physOff.ToString("X") + "): " +
                            patch.Description);
                        P(ConsoleColor.DarkGray, "       " +
                            BitConverter.ToString(current).Replace("-", "") + " -> " +
                            BitConverter.ToString(verify).Replace("-", ""));
                        applied++;
                    }
                    else
                    {
                        P(ConsoleColor.Red, "  [FAIL] 0x" + patch.Ps2Addr.ToString("X8") +
                            ": verify failed");
                        failed++;
                    }
                }
                catch (Exception ex)
                {
                    P(ConsoleColor.Red, "  [ERR] 0x" + patch.Ps2Addr.ToString("X8") +
                        ": " + ex.Message);
                    failed++;
                }
            }

            if (includeSpringFix)
                ApplySpringFix(patcher, ref applied, ref failed);
            else
                P(ConsoleColor.DarkGray, "  [SKIP] Spring 1 midnight fix");

            Console.WriteLine();
            P(ConsoleColor.Cyan, "=============================================");
            if (applied > 0 && failed == 0)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("  DONE! Applied " + applied + " patches!");
                Console.WriteLine();
                Console.WriteLine("  The file is fully patched standalone.");
                Console.WriteLine("  No PNACH needed - load directly in PCSX2.");
                if (patcher.IsDisc && patcher.Fmt.SectorSize == 2352)
                {
                    Console.WriteLine();
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("  Note: BIN file was patched with sector-aware writes.");
                    Console.WriteLine("  If PCSX2 does not accept the BIN, try converting to ISO.");
                }
                Console.ResetColor();
            }
            else if (failed > 0)
            {
                P(ConsoleColor.Yellow, "  Partial: Applied " + applied + ", Failed " + failed);
            }
        }

        public static void Verify(string filePath)
        {
            Banner("Verify Patches");
            if (!File.Exists(filePath))
            {
                TextOut.PrintError("File not found: " + filePath);
                return;
            }
            var patcher = new Patcher(filePath);
            string msg;
            if (!patcher.Load(out msg))
            {
                P(ConsoleColor.Yellow, "  " + msg);
                return;
            }
            P(ConsoleColor.Green, "  " + msg);
            Console.WriteLine();
            bool allPatched = true;
            foreach (var patch in PATCHES)
            {
                byte[] current = patcher.ReadPs2(patch.Ps2Addr, 4);
                bool matches = current != null && current.Length == 4 &&
                    BitConverter.ToUInt32(current, 0) == patch.PatchValue;
                if (matches)
                {
                    P(ConsoleColor.Green, "  [OK]  0x" + patch.Ps2Addr.ToString("X8") +
                        ": PATCHED (" + BitConverter.ToString(current).Replace("-", "") + ")");
                }
                else
                {
                    uint curVal = current != null && current.Length == 4
                        ? BitConverter.ToUInt32(current, 0) : 0;
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("  [FAIL] 0x" + patch.Ps2Addr.ToString("X8") +
                        ": NOT PATCHED");
                    Console.WriteLine("         Current: 0x" + curVal.ToString("X8") +
                        ", Expected: 0x" + patch.PatchValue.ToString("X8"));
                    Console.ResetColor();
                    allPatched = false;
                }
            }
            var sfTodo = new List<FixEntry>();
            var sfBad = new List<string>();
            int sfDone;
            ClassifySpringFix(patcher, sfTodo, out sfDone, sfBad);
            if (sfTodo.Count == 0 && sfBad.Count == 0)
            {
                P(ConsoleColor.Green, "  [OK]  Spring 1 midnight fix: all " +
                    SPRING_FIX.Length + " words present");
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("  [FAIL] Spring 1 midnight fix: " + sfDone + " of " +
                    SPRING_FIX.Length + " present, " + sfTodo.Count +
                    " missing, " + sfBad.Count + " mismatch");
                for (int i = 0; i < sfBad.Count && i < 8; i++)
                    Console.WriteLine("         " + sfBad[i]);
                Console.ResetColor();
                allPatched = false;
            }
            Console.WriteLine();
            if (allPatched)
                P(ConsoleColor.Green, "  [OK] All patches present in file!");
            else
                P(ConsoleColor.Yellow, "  [FAIL] Some patches are missing.");
        }

        public static void Restore(string filePath)
        {
            Banner("Restore Backup");
            string backupPath = filePath + ".bak";
            if (!File.Exists(backupPath))
            {
                P(ConsoleColor.Yellow, "  No backup file found: " + backupPath);
                return;
            }
            try
            {
                File.Copy(backupPath, filePath, true);
                P(ConsoleColor.Green, "  [OK] Restored from backup: " +
                    Path.GetFileName(backupPath));
            }
            catch (Exception ex)
            {
                P(ConsoleColor.Red, "  [ERR] Restore failed: " + ex.Message);
            }
        }
    }
}
