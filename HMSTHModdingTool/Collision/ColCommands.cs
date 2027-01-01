using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HMSTHModdingTool.RDTB;

namespace HMSTHModdingTool.Collision
{
    public static class ColCommands
    {
        public static bool HasColFlags(string[] args)
        {
            // cbatches SLUS_202.51 <batches_folder> <out_folder>
            if (args.Length >= 4 && Is(args[0].TrimStart('-'), "cbatches") && File.Exists(args[1]) &&
                Path.GetFileName(args[1]).StartsWith("SLUS", StringComparison.OrdinalIgnoreCase))
                return true;

            return args.Any(a => Is(a, "--shapecol") || Is(a, "--colshape") ||
                                 Is(a, "--addcol") || Is(a, "--addonly") || Is(a, "--nocol"));
        }

        static bool Is(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        public static void ColShape(string[] args, Action<string[]> runCommand)
        {
            ShapeCollision.Overwrite = Is(args[0].TrimStart('-'), "cbatches") && args.Any(a => Is(a, "--shapecol"));
            var pos = new List<string>();
            var flags = new List<string>();
            bool noCol = false, addCol = false;
            for (int i = 1; i < args.Length; i++)
            {
                string a = args[i], al = a.ToLower();
                if (al == "--colshape" || al == "--shapecol") continue;
                if (al == "--noboycol" || al == "--boynocol") { ShapeCollision.BoyFix = false; continue; }
                if (al == "--addcol" || al == "--addonly") { addCol = true; continue; }
                if (al == "--nocol") { noCol = true; continue; }
                if (!a.StartsWith("-")) { pos.Add(a); continue; }
                flags.Add(a);
                if ((al == "--normals" || al == "--normals-xyz" || al.EndsWith("normals-copy") ||
                     al.EndsWith("copy-normals")) && i + 1 < args.Length)
                    flags.Add(args[++i]);
            }

            if (noCol)
            {
                if (pos.Count > 0 && File.Exists(pos[0])) pos.RemoveAt(0);
                runCommand(new[] { "cbatches" }.Concat(pos).Concat(flags).ToArray());
                return;
            }
            if (pos.Count < 3)
                throw new ArgumentException(
                    "Usage: c3d <SLUS> <Batches_Folder> <Out_Folder> --colshape [--addcol]");

            string slus = pos[0], input = pos[1], outDir = pos[2];
            string gdtbName = pos.Count >= 4 ? pos[3] : null;
            ShapeCollision.CheckSlus(File.ReadAllBytes(slus));
            if (string.Equals(Path.GetFullPath(input), Path.GetFullPath(outDir), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("CHOOSE ANOTHER OUT FOLDER");
            if (!addCol)
                Console.WriteLine("NOTE: old collision is kept (removing it is not built yet).");

            var folders = new List<string>();
            if (IsSrdb(input) || RDTBBatchFolder.IsBatchFolder(input)) folders.Add(input);
            else
                folders.AddRange(Directory.GetDirectories(input)
                    .Where(d => IsSrdb(d) || RDTBBatchFolder.IsBatchFolder(d))
                    .OrderBy(d => d, StringComparer.Ordinal));
            if (folders.Count == 0)
                throw new ArgumentException("No batch folders found in " + input);

            Directory.CreateDirectory(outDir);
            var maps = new List<MapPair>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var folder in folders)
            {
                bool srdb = IsSrdb(folder);
                string name = SourceName(folder, srdb);
                if (!names.Add(name))
                    throw new ArgumentException("Two folders build the same file: " + name);

                string source = Path.Combine(folder, srdb ? "_source.srdb" : "_source.rdtb");
                if (!srdb)
                {
                    // cbatches overwrites _source.rdtb when batches are added/removed
                    string keep = Path.Combine(folder, "_colshape_original.rdtb");
                    if (!File.Exists(keep)) File.Copy(source, keep);
                    source = keep;
                }
                byte[] original = File.ReadAllBytes(source);

                string built = Path.Combine(outDir, name);
                if (File.Exists(built)) File.Delete(built);

                var cmd = new List<string> { "cbatches", folder, outDir };
                if (srdb) { if (gdtbName != null) cmd.Add(gdtbName); }
                else cmd.AddRange(flags);
                runCommand(cmd.ToArray());

                if (!File.Exists(built))
                    throw new ArgumentException("Build failed, SLUS not written: " + name);
                maps.Add(new MapPair { Name = name, Original = original, Modded = File.ReadAllBytes(built) });
            }
            ShapeCollision.Build(slus, maps, outDir);
        }

        static bool IsSrdb(string folder) { return File.Exists(Path.Combine(folder, "_source.srdb")); }

        static string SourceName(string folder, bool srdb)
        {
            string info = Path.Combine(folder, srdb ? "_srdb_info.txt" : "_info.txt");
            string tag = srdb ? "Source SRDB:" : "Source RDTB:";
            if (File.Exists(info))
                foreach (var line in File.ReadAllLines(info))
                {
                    int i = line.IndexOf(tag, StringComparison.OrdinalIgnoreCase);
                    if (i >= 0) return line.Substring(i + tag.Length).Trim();
                }
            if (!srdb) return "output.rdtb";
            throw new ArgumentException("No 'Source SRDB:' line in " + info);
        }

        public static void PrintHelp()
        {
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine("=== Model Collision (USA SLUS_202.51) ===");
            Console.ResetColor();
            Console.WriteLine("  c3d <SLUS> <Batches_Folder> <Out_Folder> --colshape [--addcol]");
            Console.WriteLine("      (same with cbatches; --nocol builds without collision)");
            Console.WriteLine("  shapecol <SLUS> <Original_Map> <Modded_Map> <Out_Folder> [--addcol]");
            Console.WriteLine("  xcol <BIN_or_Folder> <Out_Folder>");
            Console.WriteLine("  ccol <Obj_Folder> <Original_BIN_or_Folder> <Out_Folder>");
            Console.WriteLine();
        }
    }
}
