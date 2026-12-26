﻿# HMSTHModdingTool
2026 UPDATED - HDA (un)packer and tool for modding in Harvest Moon: Save the Homeland - As Old Version, HDATextTool made by gdkchan


### As Old Version - HDATextTool by gdkchan
### Updated & Expanded by DarthKrayt333

---

### Stability and workflow improvements (October 2026)

- Interactive mode now exits cleanly when standard input reaches EOF instead of spinning indefinitely.
- Command comparisons use invariant/culture-independent casing.
- GLB writes use a temporary sibling file and atomic replacement so a failed export does not partially overwrite a prior result; the exporter also refuses to overwrite its source OBJ.
- Added `obj2glb <input.obj> [output.glb]` to convert an already-extracted OBJ/MTL/texture set without re-running RDTB/SRDB extraction.
- Added read-only `verify <archive>` validation for HDA, RDTB, GDTB, and SRDB, with optional JSON reports and offset/bounds diagnostics.


## What is this?

HMSTHModdingTool is a modding tool for **Harvest Moon: Save the Homeland** (PS2).
Older Version was created by **gdkchan** as **HDATextTool**, it has been expanded with many
new features to allow deep modding of the game's assets including textures, audio archives, and text.

---

## 3D Model Export (OBJ + GLB)

The `x3dglb` command uses the existing RDTB/SRDB model and GDTB texture parsers, keeps the ordinary OBJ/MTL/textures for editing, and also writes `.glb` files that can be opened directly in Blender, Godot, Unity (via glTF import), and glTF viewers.

```text
tool.exe x3dglb <file.rdtb|file.srdb> <file.gdtb> <base>
tool.exe x3dglb split <file.rdtb> <file.gdtb> <base>
tool.exe obj2glb <input.obj> [output.glb]
```

Use `obj2glb` when you already have an OBJ exported by this tool or another application. It reads the associated MTL and relative textures; if the output path is omitted, the GLB is written beside the OBJ with the same base name. The GLB output is written through a temporary file before replacing the final file.

For a model stored inside an HDA archive, first unpack the HDA with the existing command, then point `x3dglb` at the matching RDTB and GDTB entries. Example:

```text
tool.exe xhda DAVID.HDA extracted\DAVID
tool.exe x3dglb extracted\DAVID\DAVID_00000.RDTB extracted\DAVID\DAVID_00001.GDTB DAVID
```

GLB output preserves triangle geometry, UV coordinates, exported normals (or recalculates placeholder/missing normals), material grouping, diffuse colors, and supported diffuse textures. BMP textures extracted from GDTB are converted to PNG and embedded in the GLB, so the `.glb` does not depend on separate texture files. The existing OBJ, MTL, and texture files remain available next to the model.

This exporter currently produces **static meshes**. It does not export skeleton hierarchy, skin weights, or animation clips; the model parser's reconstructed mesh positions are used as the exported geometry.

---

## Mods Showcase

### v1.4.6-Beta: Shrek BOY Head Swap

<img width="1020" height="548" alt="BOY with Shrek head — created using v1.4.6 head swap feature" src="https://github.com/user-attachments/assets/05ecbb49-693f-4de0-8c12-86447e4bab9a" />

*Custom Shrek head replacing player character — created
with the new `xbatches`/`cbatches` per-batch workflow.*

---

### v1.4.6-Beta: Custom Player Model v1

<img width="1094" height="605" alt="Custom player model with swapped head and modded textures" src="https://github.com/user-attachments/assets/7f8d7107-b644-4e41-ba1d-c9e4c6034245" />

*Custom player model — swapped head and modded textures.*

---

## Changelog

### Version v1.6.1-Beta
- **Fixed** Bad Ending Remover bugs
- **Added** Crouch + Jump for the USA ELF (`SLUS_202.51`):
  `crouch`, `ccrouch`, `rcrouch` commands. These add the
  crouch (and optional jump) functions directly into the
  PS2 main executable
- **Added** Naming Screen Arrows + Pages support ported from
  the Japanese HMSTH version to the USA version
  (`fixarrows`, `aarrows`, `varrows`, `rarrows`)
- **Added** No 5 AM Auto-Sleep + BGM fix
  (`fixnosleep`, `anosleep`, `vnosleep`, `rnosleep`).
  You are no longer teleported to your house at 5 AM.
  Time runs on to 6 AM, when the new day starts, and the
  day music is restarted at 6 AM
- **Found** BOY's tool menu icons are located (see
  "Menu Icons" section below)

---

### Version v1.4.8-Beta

- **Fixed** SRDB modding — embedded RDTB texture
  assignments in the `_obj` folder output now
  correctly align to their real material IDs from
  the RDTB material table. Previously, only the
  first batch got the correct texture and all
  other batches fell back to `mat_00`. Fix works
  for both standalone `.rdtb` files AND `.srdb`
  extracted embeds. Applies automatically after
  `x3d` — no new commands needed.
- **Fixed** Scaling & moving unchanged-vertex
  batches — when you scale or move a batch in
  Blender without changing its vertex count, the
  edit now correctly applies in-game. Previously
  the tool would skip these batches entirely
  because it only detected vertex-count changes.
  New standalone in-place XYZ overwrite runs
  automatically after `cbatches`, preserves all
  VIF structure (headers, GIF tags, EOF
  terminators, bone weights, normals, UVs), and
  works across BIG, SMALL, MIRRORED RDTBs, and
  SRDB embedded RDTBs. Silent no-op when no
  scale/move edits detected — zero risk to
  unedited batches.
- **Added** `fixps2logo` — replicates Disc Patcher
  v3.0 functionality directly inside the tool
  (fixes PS2 logo + Master Disc markers so PS2
  BIOS accepts modded ISOs)
- **Added** `fixiso` — all-in-one auto-fix command
  that runs 3 operations in order: repairs ISO
  structure, patches PS2 logo, fixes LBA table
  in SLUS_202.51
- **Added** `fixisoonly` — renamed from old
  `fixiso` (structure repair only, without logo
  patch or LBA fix)
- **Added** `fixps2logo` supports both `.iso`
  (2048 bytes/sector) and `.bin` (2352 bytes
  /sector) formats automatically
- **Added** ISO format preservation — 2048 ISOs
  stay as 2048 ISO after patching, 2352 BINs
  stay as 2352 BIN (no forced conversion)
- **Added** `fakeyear` command — changes year on
  all files inside the ISO/BIN with year > 2001
  to your specified year. Files with year ≤ 2001
  are left unchanged
- **Added** `fakeyear` also patches the ISO's own
  PVD dates (Creation, Modification, Expiration,
  Effective) using the same year > 2001 rule
- **Added** `fakeyear` also updates Windows
  Explorer file timestamps (Created, Modified,
  Accessed) so the ISO appears with the fake
  year in Windows as well
- **Added** `fakeyear` defaults to year 2001 if
  no year is specified (e.g., `fakeyear
  HMSTH.iso` uses 2001 automatically)
- **Added** Master Disc marker application
  (CDVDGEN 1.20, PlayStation Master Disc 2
  identifiers) via `fixps2logo` — replicates
  Sony's official master disc format
- **Added** `cmusic` auto-detects the VAG's
  sample rate and patches the HD file accordingly
  (2 bytes at offset 0x68). Previously the HD
  was hardcoded to 22050 Hz regardless of input
- **Added** `cmusic` PS2 hardware limit
  protection — caps sample rate at 48000 Hz
  (PS2 SPU2 maximum) with a warning message if
  the input VAG exceeds this
- **Added** Fully self-contained tool — embedded
  logo blobs and ECC data directly inside the
  .exe as Base64 (no external `embedded_blobs.
  bin` or `ecc_data.bin` files needed)
- **Added** Universal batch swapping — you can
  now swap ANY batch in an RDTB with a custom
  3D model, including BOY's tools, NPCs,
  animated hair, and body parts (previously
  only batch_0005 head swap was safe)
- **Fixed** All non-head batches now render
  correctly in game with custom meshes
  (animated hair, body parts, tools when held/
  used, NPC parts, items)
- **Fixed** BOY's tools now render correctly
  in-game with swapped 3D models when he holds
  or uses them (previously would render doubled
  or incorrectly)
- **Known Issue** Tool inventory MENU ICONS still showed the
  ORIGINAL 3D model even after swap. The in-game tool (when BOY
  holds/uses it) renders correctly with the new mesh, but the
  inventory/menu icon is a separate model.
  *(Solved in v1.6.1: the icons are separate RDTB files inside
  `ITEMOTHE.HDA`. See "Menu Icons — Location Found".)*

---

### Version v1.4.6-Beta

- **Added** Per-batch 3D model swapping —
  you can now swap individual 3D model batches
  inside an RDTB instead of replacing the
  entire model archive
- **Added** Batch folder workflow (`xbatches` /
  `cbatches`) — extracts every batch as its own
  OBJ file organized by texture into model_NN
  folders for clean Blender editing
- **Added** Player head swap fully working —
  you can now replace BOY's head (batch_0005)
  with any custom 3D model (Shrek, Mario, custom
  characters, anything) and it works correctly
  in game with animations, lighting, and bone
  attachment preserved
- **Added** Auto-hide siblings option (`--all`) —
  when replacing a batch, automatically hides
  other batches in the same model group (useful
  for head swaps to remove the original hair
  and ponytail)
- **Added** Normal copying modes (`--normals
  match` default, `--normals zero`, `--normals
  up`, `--normals-xyz X,Y,Z`) — preserves
  original lighting by copying normals from the
  closest original vertex
- **Added** RDTB format converters:
  - `big2small` — convert big RDTB (14 chunks,
    3 LOD meshes) to small RDTB (10 chunks,
    single mesh)
  - `small2big` — convert small RDTB to big
    RDTB with duplicated LOD data
  - `big2mirror` — convert to mirrored format
    (smaller file, works in big-RDTB slots)
  - `mirror2big` — convert mirrored to full big
  - `small2mirror` / `mirror2small` — convert
    between small and mirrored
  - `fmtrdtb` — detect and show RDTB format
    (BIG / SMALL / MIRRORED / UNKNOWN)
- **Added** Format flags for `c3d` and
  `cbatches` commands — output as `--small`,
  `--mirrored` (default), or `--big`
- **Added** `scanbatch` command — find which
  model group a batch belongs to and lists all
  sibling batches
- **Added** `xbatch` / `extractbatch` command —
  extract a single batch as standalone OBJ
- **Added** `xmodel` / `extractmodel` command —
  extract all batches in a model group as
  combined OBJ
- **Added** Fixed small RDTB batch extraction
  (FLAT, DAVID, animals, items, etc.) — now
  correctly identifies mesh chunks vs material
  chunks regardless of chunk count
- **Added** Globally-sorted pointer lookup for
  small RDTBs — handles unsorted pointer tables
  where batch order doesn't match file order
- **Added** Mesh chunk auto-detection by VIF
  block scanning — finds the real mesh chunk
  even when chunk indices vary between RDTB
  types
- **Changed** Default output format for `c3d`
  and `cbatches` is now MIRRORED (smaller
  files, works in any slot, easier to mod)
- **Fixed** Only player head batch
  (batch_0005) is currently safe to swap for
  3D model mods — other batches (animated hair,
  tools, body parts) may render incorrectly
  when swapped due to bone-skinning data still
  being researched
- **Known Issue** Menu icons in inventory still showed the original
  3D model when only the in-game batch was swapped (items have a
  separate menu model).
  *(Solved in v1.6.1: see "Menu Icons — Location Found".)*

---

### Version v1.4.5-Beta
- **Added** Full SRDB extractor and creator
  (`xsrdb3d` / `csrdb3d`) — extracts ALL embedded
  RDTBs from SRDB archives with textures, supports
  per-embedded OBJ/DAE output and combined output
- **Added** 3D model editing now fully working —
  you can edit vertex positions in Blender and
  reimport with byte-perfect roundtrip when no
  edits made
- **Added** 3D model upscaling — use `--scale N`
  on `c3d` to scale models up or down
- **Added** Automatic 3D model size optimization
  on extract — oversized items (blueberry,
  large map props, etc.) automatically scale
  down to ~100 units for comfortable Blender
  viewing, then auto-restore to original game
  size on rebuild
- **Added** Smart `.BD` audio file detection —
  recognizes PS2 ADPCM audio body files even
  though they have no magic header, using
  archive context (`.HD` presence) + structural
  ADPCM validation
- **Added** Embedded RDTB texture assignment
  fix — small RDTBs inside SRDBs now get
  proper per-batch texture mapping matching
  SRDB extractor output
- **Added** Single combined OBJ output for
  embedded RDTBs (matches SRDB format with
  per-batch `usemtl` references)
- **Added** Auto-detect file type for `x3d`
  command — automatically routes to SRDB or
  RDTB extractor based on file magic
- **Added** Auto-detect manifest type for `c3d`
  command — routes to SRDB or RDTB creator
  based on rebuild_manifest.json contents
- **Fixed** `.BD` audio file recognition when
  extracting `.HDA` archives (no longer
  labeled `.bin`)
- **Fixed** Texture assignment for embedded
  RDTBs (dog house, small props) — batches
  now correctly map to their assigned
  textures instead of all using texture 0
- **Fixed** SRDB byte-perfect roundtrip when
  no edits made (was previously off by ~49KB
  due to auto-scale not being reversed)
- **Changed** Console output formatting —
  slot numbers and filenames now nicely
  aligned in extraction output
- **Known Issue** Cannot yet change the
  number of vertices in 3D models (must
  keep same vertex count when editing)

---

### Version v1.4.4-Beta
- **Fixed** Hex codes going to wrong positions when translating text
- **Fixed** Hex codes appearing inside translated sentences instead of correct positions
- **Fixed** Hex codes after [dialog] tag being placed incorrectly on rebuild
- **Fixed** [end] bug when removing trailing empty rows from .txt files
- **Added** Hex mode as default text export — all tokens visible inline as [varNN] / [hexNN_MM]
- **Added** Dat/Clean mode for text export — hidden tokens stored in companion .dat file
- **Added** Smart anchor system for hidden hex codes (ControlIndex + LineIndex)
- **Added** Backward compatibility with old .dat files
- **Changed** Default `-xtxt` / `-ctxt` now exports/imports in hex mode (no .dat needed)
- **Changed** Use `-xtxt -dat` or `-xtxt -clean` for .dat mode
- **Fixed** Tools/items 3D models now properly centered
  at world origin when exported (no longer crossing
  through each other or off-center in Blender)
- **Fixed** Tools/items spacing now bounds-aware
  (items separated by their actual width + gap,
  not a fixed offset)
- **Added** 3D Model Extractor (`-x3d`)
- **Added** 3D Model Creator (`-c3d`)
- **Added** Per-texture model files
- **Added** Combined model files (body + tools separate)
- **Added** Skeleton extraction to CSV on RDTB extract
- **Added** RDTB manifest JSON for rebuild tracking
- **Added** RDTB diagnostic tools (diag through diag19)
- **Added** SLUS LBA table analyzer (`-slus`)
- **Added** SLUS LBA updater (`-lbaupdate`)
- **Added** Cross-character mesh wrap (`-x3d_dual`) experimental
- **Added** Native layout mode (`-x3dnative`)
- **Added** Single chunk extractor (`-x3dchunk`)
- **Known Issue** Body 3D model positions still corrupted
- **Known Issue** Some NPC models appear as tube/cylinder shape
- **Known Issue** Cross-character mesh transplant not yet working
- **Working On** Correct world-space vertex positions
- **Working On** Skeleton export with mesh for Blender rigging
- **Working On** Full mesh replacement into game
- **Working On** .SRDB map model archive exporter

---

### Version v1.4.3-Beta
- **Added** BOY Advanced Bone Scaler & Height Tool (`-boyscale`)
- **Added** BOY Mod Presets - apply pre-made skeleton mods instantly
- **Added** BoyModV2 - Taller Player Mod - Default Farmer Version (`-boymodv2`)
- **Added** BoyModV3 - Taller Player Mod - Uptight Farmer Version (`-boymodv3`)
- **Added** BoyOriginal / BoyBack / BoyOrig / BoyRestore - restore BOY to original vanilla skeleton
- **Added** Auto file-type detection for BOY mod commands (detects `.rdtb` or `.bin` automatically)
- **Added** Individual bone XYZ scaling - scale any bone without affecting anything else
- **Added** Bone safety system - warns when scaling bones that would move hair or face
- **Added** Full group scaling support (spine, neck, arms, legs, ankles, feet etc.)
- **Added** Pair aliases (both sides at once: ankles, arms, legs, thighs etc.)

---

### Version v1.4.2-Beta
- **Renamed** HDATextTool -> HMSTHModdingTool
- **Fixed** File compressor to handle game memory limits - Now it's available, usage by Default -chda or chda to make Compressed files inside .HDA
- **Fixed** a bug where NPC text was not exporting and importing correctly
- **Fixed** a bug where SHOP Text had empty [end] character inside text, which wasn't importing into BODY File correctly.
- **Added** double-click interactive mode (tool now opens when double clicked in Windows)
- **Added** full .GDTB texture archive support (export, import, replace, info)
- **Added** PS2 BMP converter (PS2 <-> Windows format)
- **Added** BMP raw palette extractor and importer
- **Added** smart .HDA file recognition (GDTB, RDTB, SRDB, BD, HD, SQ auto-detected)
- **Added** commands now work with or without "-" prefix
- **Known Bug** SHOP.HDA text export has a remaining issue, workaround below
- **Known Bug** No compressor yet, some files may exceed game memory limit
- **Working On** .RDTB 3D model archive exporter (BOY.HDA player model, NPC models)
- **Working On** .SRDB map model archive exporter

---

## Known Bugs & Workarounds

### File Size / Memory Limit
Some edited files may become too large for the game's memory limit.
A compressor is now available. Usage to make compressed files inside .HDA is by Default
-chda <folder_name> <new_file_name.hda> or chda <folder_name> <new_file_name.hda>.

---

### 3D Model Upscaling & Downscaling ✅ WORKING
You CAN upscale or downscale 3D models freely
and have them appear correctly in game:

1. Extract with `x3d` (or `xbatches`)
2. Open the OBJ in Blender or any 3D program
3. Scale the model up or down (any size you want)
4. Save the OBJ
5. Rebuild with `c3d` (or `cbatches`)
6. Repack with `chda`

The upscaled/downscaled model will appear at
the new size in game. This works for any
character or item (BOY, NPCs, animals, props).

You can also use the `--scale N` flag on `c3d`
to scale during rebuild:

-c3d BOY_obj BOY_NEW --scale 1.5    (50% bigger)

-c3d BOY_obj BOY_NEW --scale 0.5    (half size)

---

### 3D Model Export Positions ⚠️ NOT YET CORRECT
Body 3D model vertices are currently exported with
incorrect world-space positions. The geometry shape
is extracted correctly and you can edit vertex
positions of the same character without issues,
but the body part positions relative to each other
in the extracted OBJ files are not yet matching
their true world-space positions.

This is caused by PS2 VIF bone transform data
not yet being fully decoded.

Tools/items (model_05) are exported correctly and
centered at the world origin with proper separation.

**What this means for modders:**
- ✅ You CAN edit existing vertices (move, scale,
  reshape any part of the model)
- ✅ You CAN upscale/downscale entire models
- ✅ You CAN replace textures freely
- ✅ You CAN swap the player's head batch
  (batch_0005) with a completely new mesh
- ❌ Extracted body part positions don't match
  the in-game positions (parts appear separated
  in Blender but render correctly in game)

---

### 3D Model Skeleton & Animation Export ⚠️ IN PROGRESS
Currently the tool extracts SOLID 3D models
(geometry + UVs + normals + textures), which
is enough for:

- ✅ Texture editing
- ✅ Vertex position editing
- ✅ Model upscaling/downscaling
- ✅ Player head swap

What is NOT yet exported alongside the mesh:

- ❌ Skeleton/bones (visible in 3D program for rigging)
- ❌ Animation data (idle pose, walk, run, etc.)
- ❌ Bone weights (which vertex belongs to which bone)

**Working on:** Full skeleton + animation export
so you can open the model in Blender already
rigged and posed (idle style), see exactly how
it animates in game, and edit animations.

This is the next major feature being developed.
Until then, you can still mod meshes — just
without skeleton visibility in Blender.

---

### 3D Model Per-Batch Swapping (Updated v1.4.7)
As of v1.4.7, batch swapping works for ALL batches
in the RDTB — you can replace animated hair, body
parts, NPC batches, tools (when used in-game), and
other items with custom 3D models successfully.

**What works for ANY batch (v1.4.7):**
- ✅ Swapping with a completely new mesh
- ✅ Changing vertex count
- ✅ Editing existing vertex positions
- ✅ Modifying UVs and textures
- ✅ Scaling models with `--scale N`
- ✅ Upscaling/downscaling for in-game changes
- ✅ Replacing textures only
- ✅ BOY's tools when he holds/uses them in-game

**Good to know (menu icons):**
- ℹ️ Tool inventory menu icons are **separate models**, so swapping a
  tool inside `BOY.HDA` changes only the tool in BOY's hand. The icon
  is a different RDTB inside `ITEMOTHE.HDA`.
  See "Menu Icons — Location Found (v1.6.1)" below.

---

### Menu Icons — Location Found (v1.6.1)
When you swap a tool batch inside BOY's RDTB (`Model_05` /
`Texture_05`), the tool in BOY's hand changes, but the
inventory/menu icon still shows the ORIGINAL model.

**This has now been traced.** The tool icons are **duplicated
3D models stored as separate RDTB files inside `ITEMOTHE.HDA`**
(`CGDATA\ITEM\ITEMOTHE.HDA`), together with the other items.

**Where the textures come from:**

| 3D model | Lives in | Texture used |
|----------|----------|--------------|
| BOY's tools (in hand) | `BOY_00000.RDTB`, `model_05` | `BOY_00001.GDTB` → `texture_05.bmp` (most tools) |
| Tool icons (menu) | RDTB files inside `ITEMOTHE.HDA` | `BOY_00001.GDTB` → `texture_05.bmp` (shared, most tools) |
| Some tools, in some cases | same places as above | `ITEMTEX.HDA` → `ITEMTEX_00000.GDTB` → `texture_00.bmp` (as well) |
| Other items (not tools) | RDTB files inside `ITEMOTHE.HDA` | `ITEMTEX.HDA` → `ITEMTEX_00000.GDTB` → `texture_00.bmp` |

> `texture_05` is the **6th** texture, because numbering starts
> at `00` and BOY has `texture_00` to `texture_06` (7 in total).

> Not every tool uses only `texture_05`. Some tools sometimes use
> the `ITEMTEX` texture as well, so check which texture a tool
> really uses before editing.

**What this means for modders:**
- ✅ A tool's in-hand model and its menu icon are two copies of the same model
- ✅ Editing `texture_05.bmp` in `BOY_00001.GDTB` changes the tool
  texture for both the in-hand tool and its icon, since they share it
- ⚠️ Some tools also use `ITEMTEX`. For those, also edit
  `texture_00.bmp` in `ITEMTEX_00000.GDTB`
- ✅ To change a tool's menu icon, edit the matching RDTB inside `ITEMOTHE.HDA`
- ⚠️ To keep the in-hand tool and the icon matching, swap the
  **same** mesh in both places
- ⚠️ The usual limits apply to the icon RDTBs (keep the file small,
  and stay under ~5,000 triangles)

See *"Swap a Tool Model + Its Menu Icon"* in the Examples section.

---

### PS2 Logo Patching
Works on both ISO (2048) and BIN (2352) formats

The logo functionality works even if you don't run fakeyear (they're independent features)

Original ISO format is preserved (won't convert 2048 to 2352 permanently)

---

### Audio Sample Rate Limit
PS2 SPU2 hardware maximum is 48000 Hz

cmusic automatically caps higher rates at 48000 Hz

For proper playback, encode VAGs at 22050-48000 Hz range

22050 Hz or 16000 Hz recommended for smallest file size

---

## Game File Structure

### What is .HDA? (Harvest Data Archive)
`.HDA` is the main archive format of Harvest Moon: Save the Homeland.
It contains all game assets packed together. There are also `.HDA` files
nested inside other `.HDA` files.

**Magic Bytes:** `10 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00`

### Known .HDA Archives in the Game
| Archive | Contents |
|---------|----------|
| `BOY.HDA` | Player character 3D model and textures |
| `COMMON.HDA` | Common game assets shared across the game |
| `SHOP.HDA` | Shop text and assets |
| `BAR.HDA` | Background music (BGM) sound bank |
| `SE.HDA` | Sound effects audio bank |
| `ITEMOTHE.HDA` | Item 3D models (RDTB), including the tool menu icons (`CGDATA\ITEM\`) |
| `ITEMTEX.HDA` | Item textures (non-tool items, and some tools in some cases) |

---

## Supported File Formats (Auto-Detected on HDA Extract)

| Extension | Magic Bytes | Description |
|-----------|-------------|-------------|
| `.GDTB` | `47 44 54 42` | Graphics/Texture Data Archive (BMP textures) |
| `.RDTB` | `52 44 54 42` | 3D Model/Render Data Archive |
| `.SRDB` | `53 52 44 42` | Map/Stage 3D Model Archive |
| `.HDA` | `10 00 00 00...` | Nested HDA Archive |
| `.HD` | `49 45 43 53 73 72 65 56` | PS2 Sound Bank Header |
| `.SQ` | `49 45 43 53 75 71 65 53` | PS2 MIDI Sequence File |
| `.BD` | (auto-detected) | PS2 Sound Bank Body (VAG audio data) |
| `.bin` | unknown | Unrecognized file (preserved in order) |

---

## File Format Details

### .GDTB (Graphics/Texture Data Table Binary)
**Magic:** `47 44 54 42` ("GDTB")

The `.GDTB` format is a texture archive containing PS2 style `.BMP` images.
These textures are used for everything visible in the game:
- Map textures (CGDATA\MAP)
- Player character (CGDATA\CHARA\BOY.HDA)
- NPCs (CGDATA\CHARA\)
- Animals (CGDATA\CHARA\ANIMALS)
- Houses and buildings (CGDATA\MAP)
- Items and inventory
- Water, grass, sky (CGDATA\MAP)
- TV screens (CGDATA\MAP)
- UI elements (CGDATA\MAP)

The tool handles all PS2 BMP quirks automatically:
- **8-bit BMP** - PS2 uses a specific swizzled palette order
- **4-bit BMP** - PS2 uses reversed nibble order

You can edit textures freely in **Photoshop**, **GIMP**, or **Paint**
without worrying about palette conversion or bit order.
The tool handles it all on import and export.

`.GDTB` works together with `.RDTB` which tells it how the textures
are mapped onto the 3D models.

---

### .RDTB (Render/3D Model Data Table Binary)
**Magic:** `52 44 54 42` ("RDTB")

The `.RDTB` format is a 3D model archive. It works together with `.GDTB`:
- `.RDTB` contains the 3D model geometry
- `.GDTB` contains the BMP textures
- `.RDTB` tells `.GDTB` how the textures are applied to the models

**RDTB Internal Structure:**

| Chunk | Label | Contents |
|-------|-------|----------|
| 0 | skeleton | Bone pointer array + bone records |
| 1 | mesh_idx | Index buffer + sub-pointers |
| 2 | mesh_main | Main vertex/normal/UV data |
| 3-6 | mesh_grp1-4 | Mesh groups (LOD/body parts) |
| 7-10 | idx_tbl_0-3 | Small index/lookup tables |
| 11 | mesh_lod0 | VIF mesh - highest detail (1066 VIF blocks in BOY) |
| 12 | mesh_lod1 | VIF mesh - medium detail  (774 VIF blocks in BOY)  |
| 13 | mesh_lod2 | VIF mesh - lowest detail  (612 VIF blocks in BOY)  |

**Texture to body part map (BOY):**

| Texture | Body Part |
|---------|-----------|
| texture_00 | Legs, hands, backpack |
| texture_01 | Torso, arms, forearms |
| texture_02 | Head, cap, hair, ears, neck |
| texture_03 | Eyes (animated, 4-bit) |
| texture_04 | Mouth |
| texture_05 | Tools (in hand), shared by the tool menu icons. Some tools also use `ITEMTEX` (separate file) |
| texture_06 | Shoes and ankles |

**Status:** Basic extraction working.
Vertex positions still being researched.
Skeleton export with mesh in progress.

---

### 3D Model Tools
> 3D Mesh by DarthKrayt333

-xbatches <file.rdtb> <file.gdtb> <base_name>

    Extract 3D models batches with textures.
    
    Creates 1 output folder:
    
      <base_name>_3d_batches_obj/       moddable OBJ files

-cbatches <models_batches_folder> <output_folder>

    Rebuild RDTB + GDTB from edited model files.
    
    Reads model_NN.obj files
    
    Builds new RDTB + GDTB in the output folder.

-xbatches <file.srdb> <file.gdtb> <base_name>

    Extract 3D models batches with textures.
    
    Creates 1 output folder:
    
      <base_name>_3d_batches_obj/       moddable OBJ files

-cbatches <models_batches_folder> <output_folder>

    Rebuild SRDB + GDTB from edited model files.
    
    Reads model_NN.obj files
    
    Builds new SRDB + GDTB in the output folder.

-x3d <file.rdtb> <file.gdtb> <base_name>

    Extract 3D models with textures

    Creates 2 output folders:

      <base_name>_3d_batches_obj/       moddable OBJ files
      <base_name>_all_obj/       not moddable OBJ files - view only (Extraction's still a bit corrupted)


What works:

  ✅ Texture replacement
  
  ✅ Skeleton scaling (boyscale etc.)
  
  ✅ Editing existing vertices of any character/model
  
  ✅ Tools/items exported centered and separated
  
  ✅ Body part positions correctly placed in world space
  
  ✅ SRDB archive extraction with per-embedded textures
  
  ✅ Auto-scaling for oversized items and map props
  
  ✅ Byte-perfect roundtrip when no edits made
  
  ✅ Edit and reimport modified vertices to game
  
  ✅ **NEW v1.4.7**: Universal batch swap — swap ANY batch (head, hair, body parts, NPCs, tools, items) — full mesh swap now works everywhere
  
  ✅ **NEW**: Per-batch extraction and editing workflow
  
  ✅ **NEW**: RDTB format conversion (big/small/mirrored)
  
  ✅ **NEW**: Auto-hide siblings when replacing batches
  
  ✅ **NEW**: Normal copying for preserved lighting
  
  ✅ Tool menu icons: located in `ITEMOTHE.HDA` (v1.6.1), see "Menu Icons"

---

### .SRDB (Stage/Scene Render Data Binary)
**Magic:** `53 52 44 42` ("SRDB")

The `.SRDB` format is an **archive that contains multiple
RDTB files inside it**. It is NOT only used for maps —
SRDB archives bundle together multiple 3D models (props,
items, terrain pieces, environment objects, characters,
etc.) into a single file with shared GDTB textures.

Each embedded RDTB inside an SRDB has its own:
- Vertex/UV/normal data
- Material/texture assignments
- Bone hierarchy
- Mesh chunks

The SRDB extractor extracts every embedded RDTB as a
separate OBJ/DAE file (`embedded_NN.obj`) and also
produces a combined `<base>_all.obj` containing all
embedded models in one file.

**Status:** Fully working — extraction, editing,
and reimport all supported.

#### SRDB Tools

-xsrdb3d <file.srdb> <file.gdtb> <base_name>

    Extract all 3D models from SRDB archive.
    
    Creates 4 output folders:
    
      <base_name>_embedded_rdtbs_obj/   per-embedded OBJ files
      
      <base_name>_embedded_rdtbs_dae/   per-embedded DAE files
      
      <base_name>_all_obj/              combined OBJ
      
      <base_name>_all_dae/              combined DAE
    
    Each embedded RDTB gets:
    
      embedded_00.obj  (with correct textures)
      
      embedded_01.obj
      
      embedded_NN.obj  ...
    
    Auto-scales oversized models for comfortable
    viewing in Blender. Original scale is preserved
    in the manifest for byte-perfect rebuild.

-csrdb3d <models_folder> <output_folder>

    Rebuild SRDB + GDTB from edited model files.
    
    Reads embedded_NN.obj files and writes back
    to the original SRDB byte positions using the
    .voff sidecar files for byte-perfect injection.
    
    Auto-restores extraction scale during rebuild
    so vertices end up at original game-space
    coordinates regardless of viewing scale.

#### Auto-detection for x3d / c3d

The `x3d` and `c3d` commands automatically detect
whether you're working with a standalone RDTB or
an SRDB archive:

-x3d FRM_MAP_00000.srdb FRM_MAP_00001.gdtb FARMMAP
    → automatically routes to xsrdb3d

-x3d BOY_00000.rdtb BOY_00001.gdtb BOY
    → automatically routes to standard RDTB extractor

-c3d FARMMAP_embedded_rdtbs_obj FARMMAP_OUT
    → automatically routes to csrdb3d

-c3d BOY_obj BOY_OUT
    → automatically routes to standard RDTB creator

---

### PS2 Audio Files (.BD / .HD / .SQ)
The game uses the standard **PS2 Sound Bank** audio format.

| File | Description |
|------|-------------|
| `.BD` | Body file - contains raw PS2 VAG audio samples |
| `.HD` | Header file - contains the sample map and settings for the body |
| `.SQ` | Sequence file - PS2 MIDI file that plays the audio using BD and HD |

**Magic Bytes:**
- `.HD` offset `0x00`: `49 45 43 53 73 72 65 56` ("IECSsreV")
- `.HD` offset `0x10`: `49 45 43 53 73 72 65 56` ("IECSdaeH")
- `.SQ` offset `0x00`: `49 45 43 53 73 72 65 56` ("IECSsreV")
- `.SQ` offset `0x10`: `49 45 43 53 75 71 65 53` ("IECSquoS")

**BGM Audio (BGM_FRM.HDA)** - Music tracks contain all 3 files:
BGM_FRM.BD ← audio sample data
BGM_FRM.HD ← sample header/map
BGM_FRM.SQ ← MIDI sequence



**Sound Effects (SE.HDA)** - SFX contains only 2 files:
SE.BD ← sound effect sample data
SE.HD ← sample header/map



Sound effects have no `.SQ` because they are triggered directly
by the game engine rather than a MIDI sequence.

---

The compressor had a few issues with .BD .HD .SQ Audio files.

Now it's even better, the compressed Audio files must be bigger than the RAW format for now.

But maybe if the file is too large, when making .HDA, try to use -chda uncomp <folder_name> <new_file.HDA> instead.

**v1.4.5 update:** `.BD` audio body files are now
automatically detected on `.HDA` extraction.
Previously they were saved with `.bin` extension
because they have no magic header. The tool now
uses smart detection — if an `.HD` file is present
in the same archive, any 16-byte-aligned binary
file passing PS2 ADPCM structural validation is
correctly labeled `.BD`. Standalone `.BD` files
(without nearby `.HD`) are also detected via
strict ADPCM block-pattern analysis.

---

### PS2 EXE (SLUS_202.51)
The PS2 game executable for the USA version is `SLUS_202.51`.
It is believed to be responsible for:
- 3D model collision data
- Game scripts and events
- Scene management
- Running and coordinating all game systems and files

**File size:** 1,472,560 bytes
**Developer:** Victor Interactive Software
**Publisher:** Natsume / TOYBOX

**SLUS LBA Table (USA):** `0x162460 - 0x162D30`

**Important:** If you change the size of any .HDA
file you must update the LBA table in SLUS_202.51
or the game will crash on load.

-fixelf SLUS_202.51 (lba) (size in decimal) Fix PS2 EXE entry after modding


---


## Installation

1. Download `HMSTHModdingTool.exe`
2. Place it anywhere on your PC
3. **Double click** to open in interactive mode

Requires .NET Framework 4.8 (included in Windows 10/11).

---

## Usage

Commands work **with or without** the `-` prefix:
-xhda game.hda ./output
xhda game.hda ./output



Both work exactly the same.

---

## Commands

### HDA Archive
-xhda <file.hda> <out_folder> Extract HDA archive

-chda <in_folder> <file.hda> Create HDA archive from folder




### 3D Model Commands (SRDB + RDTB) (Older Versions - Before v1-4-6-Beta, c3d no longer supported)

-x3d <file.rdtb_or_srdb> <file.gdtb> <base_name>

    Extract 3D models (auto-detects RDTB or SRDB)

-c3d <models_folder> <output_folder> [--scale N]

    Rebuild 3D models (auto-detects RDTB or SRDB)
    
    Use --scale N to upscale/downscale models

-xsrdb3d <file.srdb> <file.gdtb> <base_name>

    Extract all embedded RDTBs from SRDB archive

-csrdb3d <models_folder> <output_folder>

    Rebuild SRDB from edited embedded RDTB models


### Per-Batch 3D Model Commands (NEW v1.4.6)

-xbatches <file.rdtb> <file.gdtb> <base_name>

    Extract every batch in the RDTB as its own
    OBJ file. Creates a folder structure:
    
      <base>_3d_batches_obj/
        _source.rdtb         (original for rebuild)
        _source.gdtb         (original textures)
        _info.txt            (info about batches)
        model_00/            (texture 0 group)
          texture_00.bmp     (inline texture)
          batch_0000.obj
          batch_0001.obj
          ...
        model_01/            (texture 1 group)
          texture_01.bmp
          batch_0003.obj
          ...
        model_NN/            (additional texture groups)
    
    Each batch is a single OBJ ready for editing
    in Blender. Edit any batch, delete batches
    you want hidden, then rebuild with cbatches.


-cbatches <folder> <out_folder> [flags]

    Rebuild RDTB from per-batch folder. Reads
    every batch_NNNN.obj from each model_XX
    subfolder and writes back to the RDTB.
    
    Flags:
      --normals MODE      match (default), zero,
                          up, keep
      --normals-xyz X,Y,Z custom normal vector
      -all                hide siblings of edited
                          batches in same model
      --small             output as small RDTB
      --mirrored          output as mirrored
                          (DEFAULT)
      --big               output as big RDTB
    
    All flag formats work: 'small', '-small',
    '--small' are equivalent.


-scanbatch <file.rdtb> <batch_index>

    Show which model group a batch belongs to.
    Lists all sibling batches in the same
    texture group. Useful for knowing what to
    hide with --all when replacing one batch.
    
    Example: scanbatch BOY_00000.rdtb 5
    Output:
      Texture ID: 2
      Model name: model_02.obj
      Total batches in this model: 8
      Batch indices: [5, 30, 31, 32, 33, 34, 35, 36]


-xbatch <file.rdtb> <batch_index> <out.obj>

    Extract a single batch as a standalone OBJ
    file (without the folder structure).
    
    Example: xbatch BOY_00000.rdtb 5 head.obj


-xmodel <file.rdtb> <batch_index> <out.obj>

    Extract all batches in the same model group
    (sharing the same texture) as a combined
    OBJ with batch_NNNN groups.
    
    Example: xmodel BOY_00000.rdtb 5 model_02.obj
    (extracts all 8 batches that use texture 2)


### RDTB Format Converters (NEW v1.4.6)

The tool now supports three RDTB formats:
- **BIG** — 14 active chunks with 3 separate
  LOD meshes (high/medium/low quality)
- **SMALL** — 10 active chunks with single
  mesh, slots 9/10/12/13 = 0xFFFFFFFF
- **MIRRORED** — 14 slots but 9/10 share
  offset with 8, 12/13 share offset with 11
  (smaller file size, works in big-RDTB slots)

-fmtrdtb <file.rdtb>

    Detect and show the RDTB format type
    along with full slot table.

-big2small <in.rdtb> <out.rdtb>

    Convert big RDTB (14 chunks, 3 LODs) to
    small RDTB (10 chunks, single mesh).
    Clears bit 7 of chunk 8 flags to tell
    the game "no external LOD chunks".

-small2big <in.rdtb> <out.rdtb>

    Convert small RDTB to big RDTB by
    duplicating the mesh and lookup data
    into chunks 9, 10, 12, 13.

-big2mirror <in.rdtb> <out.rdtb>

    Convert big RDTB to mirrored format
    (smaller file, slots 9/10 point to 8
    and slots 12/13 point to 11).

-mirror2big <in.rdtb> <out.rdtb>

    Convert mirrored RDTB to full big RDTB
    with unique data in all 14 slots.

-small2mirror <in.rdtb> <out.rdtb>

    Convert small RDTB to mirrored format
    (fills slots 9/10 and 12/13 to point at
    existing chunk 8 and 11 data).

-mirror2small <in.rdtb> <out.rdtb>

    Convert mirrored RDTB back to small
    format (sets slots 9/10/12/13 to
    0xFFFFFFFF and fixes chunk 8 flags).


### Text Commands

-xtxt <text.bin> <ptr.bin> <out.txt> Export text to .txt file

-ctxt <in.txt> <text.bin> <ptr.bin> Import text from .txt file


---


### Text Modes Explained

#### Hex Mode (Default)

[hex0B_06][hex09_10]Hey, you don't look

familiar. You can't

possibly be here on[roll]

vacation...Um...[roll][dialog]

[hex0B_00][hex09_51][hex0B_06][hex0C_04][hex03_78]...Oh, so you're that

old farmer guy's

grandson.[end]


Everything is visible. You can translate freely without worrying
about hidden codes — they stay where they are in the text.

#### Dat/Clean Mode

Hey, you don't look

familiar. You can't

possibly be here on[roll]

vacation...Um...[roll][dialog]

...Oh, so you're that

old farmer guy's

grandson.[end]


Hidden codes are stored in a companion `.dat` file.
The .txt looks cleaner but you must keep the .dat file.
The tool automatically places hidden codes at the correct
positions when rebuilding, even if you change the text length.


---


#### Default Mode (Hex — recommended for translation)
All hidden tokens are visible inline in the .txt as `[varNN]` / `[hexNN_MM]` tags.
No companion .dat file needed. What you see is what you get.

-xtxt <text.bin> <ptr.bin> <out.txt> Export text (hex mode, default)

xtxt <text.bin> <ptr.bin> <out.txt> Same without dash

-ctxt <in.txt> <text.bin> <ptr.bin> Import text (hex mode, default)

ctxt <in.txt> <text.bin> <ptr.bin> Same without dash

---


#### Dat/Clean Mode (experimental — hidden hex tokens in .dat file)
Hidden tokens are stripped from the .txt and stored in a companion .dat file.
The .dat file must stay next to the .txt with the same base name.

-xtxt -dat <text.bin> <ptr.bin> <out.txt> Export text + .dat file

-xtxt -clean <text.bin> <ptr.bin> <out.txt> Same as -dat

xtxt dat <text.bin> <ptr.bin> <out.txt> Same without dashes

xtxt clean <text.bin> <ptr.bin> <out.txt> Same without dashes

-ctxt -dat <in.txt> <text.bin> <ptr.bin> Import text using .dat file

-ctxt -clean <in.txt> <text.bin> <ptr.bin> Same as -dat

ctxt dat <in.txt> <text.bin> <ptr.bin> Same without dashes

ctxt clean <in.txt> <text.bin> <ptr.bin> Same without dashes


#### Important Notes
- **Hex mode** (default) is recommended for translation work —
  you can see all control codes directly in the text
- **Dat/Clean mode** gives cleaner .txt files but requires keeping
  the .dat file — if you lose the .dat, you cannot rebuild
- After switching modes, always **re-export** with `-xtxt` before editing
- Trailing empty rows at the end of .txt files are no longer required


---


### ELF Commands
-fixelf SLUS_202.51 (lba) (size in decimal) Fix PS2 EXE entry after modding


---

### PS2 ISO/BIN Commands

```
-fixiso <file.iso>
```

ALL-IN-ONE auto-fix. Runs 3 fixes in order:
1. Repairs ISO structure
2. Patches PS2 logo + Master Disc markers
3. Fixes LBA table in ELF

Now works on `.iso`, `.img`, `.bin`, and `.raw` files.
If `.bin` file is actually a 2048-sector ISO inside,
auto-converts to real BIN + CUE format after fixing.

```
-fixisoonly <file.iso>
```

Only repairs ISO structure + PS2 logo
(no LBA fix)

```
-fixps2logo <file.iso>
```

Replicates Disc Patcher v3.0.
Fixes PS2 logo + Master Disc markers.
Works on both .iso (2048) and .bin (2352).
Preserves the original format.

```
-fakeyear [year] <file.iso>
```

Changes year on all files with year > 2001
to your specified year. Leaves files with
year <= 2001 unchanged. Only year is changed
(month/day/time stay the same). Also patches
the ISO's own PVD dates + Windows file
timestamps.
Default year is 2001 if not specified.

Examples:
```
fakeyear 2000 HMSTH.iso
fakeyear HMSTH.iso   (defaults to 2001)
```

---

### 🔄 Controls Remapper (NEW v1.5.2)

Toggle PS2 controls between original and remapped
formats infinitely. Works on ISO, BIN, IMG, RAW,
and standalone ELF files.

```
controls HMSTH.iso
controls HMSTH.bin
controls SLUS_202.51
controls SLPS_201.04
controls SLPM_601.47
```

- **Auto-detects version** (USA / JAP / DEMO)
- **Auto-detects patch state** — first run
  applies remap, second run reverts, third
  applies again, etc.
- **Only patches 518 exact bytes** — nothing
  else touched, so it's 100% safe
- **Auto-fix runs after patch** (LBA + PS2
  logo + ISO structure repair)

---

### 💿 CD ↔ DVD ISO Converter (NEW v1.5.2)

Convert your HMSTH game between CD and DVD
formats! Perfect for PS2 DVD builds.

```
todvd HMSTH.iso HMSTH_DVD.iso
todvd HMSTH.bin HMSTH_DVD.iso
tocd  HMSTH_DVD.iso HMSTH_CD.iso
tocd  HMSTH_DVD.iso HMSTH_CD.bin
```

**CD → DVD does:**
- Shifts all LBAs (CD:51 → DVD:681)
- Rebuilds path tables (both LE + BE)
- Rewrites directory tree with new LBAs
- Adds UDF Bridge Format markers
  (BEA01/NSR02/TEA01 at sectors 18-20)
- Patches IOP file (CD→DVD mode)
- Adds Z1.Z (1GB) and Z2.Z (500MB) dummies
- Removes Master Disc markers

**DVD → CD does everything in reverse:**
- Removes UDF markers, adds Master Disc
- Removes Z1.Z / Z2.Z dummies
- Shifts LBAs back (DVD:681 → CD:51)
- Restores CD IOP bytes

**Important:** DVD output MUST be `.iso`
format. `.bin` (2352) is CD-specific and
PS2 DVD drives don't understand it. The tool
will show a blue warning if you try `.bin`.

---

### 📀 ISO ↔ BIN/CUE Converter (NEW v1.5.2)

```
convertiso HMSTH.bin HMSTH.iso
convertiso HMSTH.iso HMSTH.bin
```

- **Auto-detects direction** by output extension
  (`.iso` → ISO 2048, `.bin` → BIN 2352 + CUE)
- **Auto-creates `.cue` file** when outputting BIN
- **Auto-fix runs on both** ISO and BIN outputs
  (creates temp ISO, fixes, converts back to BIN)
- **Rejects DVD input** with blue warning
  (only supports CD format — use `tocd` first)

---


### GDTB Texture Archive
-igdtb <file.gdtb> Show archive info

-xgdtb <file.gdtb> <out_folder> Export all textures as BMP

-cgdtb <in_folder> <file.gdtb> Create GDTB from BMP folder

-rgdtb <image_number> <texture.bmp> <file.gdtb> Replace one texture by index

-rfgdtb <images_folder> <file.gdtb> Replace all textures from folder

-rfgdtb <images_folder> <images_number> <file.gdtb> Replace textures from start index

-cngdtb <images_number> <file.gdtb> Change texture slot count




### PS2 BMP Converter
-tops2bmp <image.bmp> Convert Windows BMP to PS2 BMP format

-towinbmp <image.bmp> Convert PS2 BMP to Windows BMP format



Output is saved automatically:
- `texture.bmp` -> `texture_ps2.bmp`
- `texture_ps2.bmp` -> `texture_win.bmp`



### 🎨 BMP Texture Transparency — Important for Modders!

The game uses a **non-standard transparency flag**
in BMP palette entries. If you're editing textures
and need transparent colors (like transparent
backgrounds on items, leaves, fences, etc.), you
**MUST use a hex editor** to set it correctly.

**How it works:**

Each palette entry in a BMP is 4 bytes: `RR GG BB AA`

- `AA = 80` → **transparent** in game
- `AA = 00` → **opaque** (solid) in game
- Standard tools use `FF` for transparency,
  but **this game uses `80` instead**

**Palette sizes:**
- **4-bit BMP** (16 colors): palette is
  16 entries × 4 bytes = **64 bytes**
- **8-bit BMP** (256 colors): palette is
  256 entries × 4 bytes = **1024 bytes**

**Examples:**

| Color | Hex Code | Result in Game |
|-------|----------|----------------|
| Black transparent | `00 00 00 80` | Invisible |
| Black opaque | `00 00 00 00` | Solid black |
| White transparent | `FF FF FF 80` | Invisible |
| White opaque | `FF FF FF 00` | Solid white |
| Red transparent | `FF 00 00 80` | Invisible |
| Red opaque | `FF 00 00 00` | Solid red |

**⚠️ Water textures** may use different alpha
values than `0x80` — always check each texture's
palette individually before modifying.

**How to edit:**
1. Open your `.bmp` file in a hex editor
   (HxD, 010 Editor, or similar)
2. Find the palette section (starts right
   after the BMP header)
3. Look at every 4th byte in each palette
   entry — that's the alpha byte
4. Change it to `80` for transparent or
   `00` for opaque
5. Save and repack with `cgdtb`

**Tip:** The first palette entry (color index 0)
is usually the transparency color. If your
texture has a solid background color that should
be transparent in game, find that color in the
palette and change its 4th byte to `80`.



### BMP Palette
-xbmppal <image.bmp> <palette_name> Export raw palette from BMP

-rbmppal <palette_file> <image.bmp> Import raw palette into BMP


---

### 🌟 Bad Ending Remover (NEW v1.5.3)

Permanently removes the 1-year cap, Year 2
Winter 30 bad ending, and Winter → Spring
transition crash from HMSTH. Standalone
patch — no PNACH file needed.

Works on ELF (SLUS_202.51), ISO (2048 byte
sectors), and BIN (2352 byte sectors).

fixbadend <file> Apply patches

abadend <file> Analyze (preview)

vbadend <file> Verify patches

rbadend <file> Restore from .bak


**Options:**
- `--nobackup` — skip backup creation
  (default: backup is always created)

**Aliases:**
- `fixbadend` / `removebadend` / `applybadend` / `fbe`
- `abadend`  / `analyzebadend` / `abe`
- `vbadend`  / `verifybadend`  / `vbe`
- `rbadend`  / `restorebadend` / `rbe`

**Examples:**

fixbadend SLUS_202.51

fixbadend HMSTH.iso

fixbadend HMSTH.bin

abadend HMSTH.iso (preview only)

vbadend HMSTH.iso (verify)

rbadend HMSTH.iso (restore original)

fixbadend HMSTH.iso --nobackup (skip backup)


**What Gets Patched:**

0x0017800C = 0x1000002B Skip Y2W30 bad-end gate

0x00178040 = 0x00000000 NOP bad-end cutscene call

0x001A1CE4 = 0x30420003 Season wrap #1

0x001A1E24 = 0x30420003 Season wrap #2



**What It Fixes:**
- ✅ **1-Year cap removed** — play unlimited
  years (Year 2, 3, 10, 100+!)
- ✅ **Year 2 Winter 30 bad ending** removed
- ✅ **Winter → Spring transition crash** fixed
- ✅ **All game systems continue working** —
  farming, marriage, festivals, events
- ✅ **Bug fixes in v1.6.1** — Bad Ending Remover bugs fixed

**Also available as standalone tool:**
[HMSTH-Bad-Ending-Remover](https://github.com/DarthKrayt333/HMSTH-Bad-Ending-Remover)
— dedicated GUI version for users who don't
need the full modding toolkit.


---

### 🌙 No 5 AM Auto-Sleep + BGM Fix (NEW v1.6.1)
Removes the 5 AM auto-sleep, where the game teleports you
to your house for the new day. Time now runs on to 6 AM,
when the new day starts, and the day music is restarted
at 6 AM (BGM fix, same command).

Equivalent to the PNACH line `00161CF4 10000038`, but as a
standalone patch, so no PNACH is needed.
Works on ELF, ISO, and BIN.

    fixnosleep <file> [--nobackup]    Apply patch
    anosleep   <file>                 Analyze (preview)
    vnosleep   <file>                 Verify applied
    rnosleep   <file>                 Restore from .bgm.bak

**Aliases:**
- `fixnosleep` / `no5am` / `remove5am` / `nosleep` / `fixbgm` / `fbgm`
- `anosleep` / `analyzenosleep` / `abgm`
- `vnosleep` / `verifynosleep` / `vbgm`
- `rnosleep` / `restorenosleep` / `rbgm`

**Examples:**

    fixnosleep SLUS_202.51
    fixnosleep HMSTH.iso
    anosleep HMSTH.iso      (preview)
    vnosleep HMSTH.iso      (verify)
    rnosleep HMSTH.iso      (restore)

---

### 🧍 Crouch + Jump (NEW v1.6.1) — USA `SLUS_202.51`
Adds crouch (and optional jump) functions directly into the
PS2 main ELF. Currently supports the **USA version**.

    crouch  <in> <out> [options]   Build a crouch (and optional jump) ELF
    ccrouch <elf>                  Show what a crouch build contains
    rcrouch <in> <out>             Take a crouch build back to the original ELF
    crouch help                    Every option, with an explanation

**Controls:**
| Function | Option | Example |
|----------|--------|---------|
| Crouch | `--button` | `--button r3` (R3 = crouch) |
| Jump | `--jump` | `--jump circle` (Circle = jump) |

**Options:**
| Option | What it does |
|--------|--------------|
| `--lock` | Locks the crouch. You get out only by pressing the crouch button again |
| `--lock2` | Locks the crouch. You get out by pressing the crouch button, or by moving with the D-pad or left analog stick |
| `--tbag` | Lets you spam crouch (by default you can't) |
| `--sound-all` | Every button plays a deny sound while locked. Recommended with `--lock` or `--lock2` |
| `--sound-no-cross` | Disables the deny sound for Cross/X, because X is the interaction button. Recommended with `--sound-all` |

> ⚠️ `--lock` and `--lock2` can't be used together. Pick one.

**Recommended commands:**

    crouch SLUS_202.51_game_original SLUS_202.51_crouch --button r3 --jump circle --tbag
    crouch SLUS_202.51_game_original SLUSNEW --lock --sound-all --sound-no-cross --button r3 --jump circle --tbag
    crouch SLUS_202.51_game_original SLUSNEW --lock --sound-all --sound-no-cross --button r3 --jump circle

`--lock` is recommended over `--lock2`. `--tbag` also works together with `--lock`, and it is not bugged. Which combination to use is a matter of taste.

> Always use the **original, unmodified** ELF as `<in>` and keep
> a copy of it. Run `crouch help` for the full option list.

---
### ⌨️ Naming Screen Arrows From JAP / Pages (NEW v1.6.1) — USA `SLUS_202.51`
Ports the naming screen **arrows and pages** support from the
Japanese HMSTH version to the USA version.

    fixarrows <elf> [--nobackup]   Apply (5 regions, each checked by SHA-1)
    aarrows   <elf>                Analyze, nothing is written
    varrows   <elf>                Verify the patch is present
    rarrows   <elf> [original]     Restore (default source: <elf>.arrows.bak)

- **ELF only.**
- **Safe:** unknown code in any region = abort, nothing is written.

**Examples:**

    fixarrows SLUS_202.51
    rarrows SLUS_202.51 SLUS_202.51_game_original

---

### Audio / Music & SFX

-cmusic <input.vag>

    Converts a single looped .VAG file into game-ready .BD / .HD / .SQ
    music files. Creates a subfolder named after the .VAG containing
    all three output files.
    
    Example: -cmusic mysong.vag
    
    Output:  MYSONG\MYSONG.BD    
             MYSONG\MYSONG.HD             
             MYSONG\MYSONG.SQ
             

-xvag <bd_file> <hd_file> <index> [output.vag]

    Extracts a single VAG by index from BD/HD.
    
    Output filename is optional — auto-named by index if omitted.
    
    Example: -xvag SE.BD SE.HD 9          → saves as 009.vag
    
    Example: -xvag SE.BD SE.HD 9 myfx.vag → saves as myfx.vag
    

-xvag all <bd_file> <hd_file> <out_folder>

    Extracts all VAGs from BD/HD into a folder.
    
    Files are named 000.VAG, 001.VAG, 002.VAG, ...
    
    Example: -xvag all SE.BD SE.HD ./sfx


-rvag <index> <input.vag> <bd_file> <hd_file>

    Replaces a single VAG by index in BD/HD.
    
    Works with music BD/HD and SE.HDA BD/HD.
    
    Example: -rvag 9 new.vag SE.BD SE.HD


-rvag all <folder_with_vags> <bd_file> <hd_file>

    Replaces all VAGs from a folder in BD/HD.
    
    Stops at max index if folder has more files.
    
    Replaces only up to folder count if fewer files.
    
    Example: -rvag all ./sfx SE.BD SE.HD


NEW v1.4.7: cmusic now auto-detects the input VAG's
sample rate and patches the HD file accordingly.
Previous versions were hardcoded to 22050 Hz. Now
any sample rate up to 48000 Hz (PS2 hardware max)
is supported automatically.


---

### Important — VAG File Size Guidelines

The game has a memory limit for files and audio files.
To avoid crashes or corrupted audio in-game, follow these steps:

Sample Rate - Use 22050 Hz (matches the game's original audio)

Max file size - Keep .VAG under 800 KB

Ideal file size - Try to keep it similar to the original file size

Audio length - Around 1 minute looped fits comfortably within limits

Format - Convert from .WAV 22050 Hz mono to .VAG before using

### Recommended Workflow

1. Record or prepare your audio track
2. Export as .WAV — 22050 Hz, Mono
3. Convert .WAV to .VAG using a VAG converter tool
4. Check file size — keep it under 800 KB
5. Run: -cmusic mysong.vag
6. Copy output MYSONG\ folder files into the game's HDA

---

### Why 22050 Hz?

To make the Audio file smaller, just in case that it doesn't get
over the game's maximum memory limit.

### Using the same sample rate ensures:

Correct playback speed in-game

No pitch issues

Stays within memory limits

Compatible with the optimized .HD and .SQ templates

### Why keep it under 800 KB?

The PS2 has limited SPU2 audio memory (1 MB total).

The game shares this memory across music and sound effects.

### Keeping your .VAG under 800 KB ensures:

No crashes on music load

Sound effects still work alongside music

No audio corruption in-game

Best practice: Always try to keep your modded audio
similar in size to the original file you are replacing.
The closer to the original size — the safer it is!

---

### BOY Advanced Bone Scaler & Height Tool
> BOY 3D Tools by DarthKrayt333

The BOY Bone Scaler allows you to scale any individual bone of the
BOY player character by X, Y, and Z axes independently, without
affecting any other bones or any other part of the model.

**Bone 0 Y = 64.0 (hex: 00 00 80 42) is always locked.**
This value controls horse mounting and world placement.
It is never changed by any BOY tool command.

---

#### How it works

Each bone can be scaled on its own.
No chain compensation. No cross-effects between bones.
Only the bones you specify are changed.

---

#### Individual Bone Control

-boyscale <00_skeleton.bin> --b<N> <value> Scale bone N on all axes

-boyscale <00_skeleton.bin> --b<N>x <value> Scale bone N X axis only

-boyscale <00_skeleton.bin> --b<N>y <value> Scale bone N Y axis only

-boyscale <00_skeleton.bin> --b<N>z <value> Scale bone N Z axis only


N = bone number (0 to 67)

Values:
- `1.0` = original (no change)
- 
- `> 1.0` = bigger / longer / fatter
- 
- `< 1.0` = smaller / shorter / thinner

---

#### Group Control

Scale multiple bones at once using group names:

-boyscale <00_skeleton.bin> --<group> <value> All axes

-boyscale <00_skeleton.bin> --<group>x <value> X axis only

-boyscale <00_skeleton.bin> --<group>y <value> Y axis only

-boyscale <00_skeleton.bin> --<group>z <value> Z axis only


Available groups:

| Group | Bones |
|-------|-------|
| `spine` | 2, 3, 4 |
| `neck` | 5 |
| `rarm` | 16, 17, 18 |
| `larm` | 33, 34, 35 |
| `rhand` | 19, 20 |
| `lhand` | 36, 37 |
| `rhip` | 50 |
| `lhip` | 59 |
| `rthigh` | 51 |
| `lthigh` | 60 |
| `rshin` | 52 |
| `lshin` | 61 |
| `rankle` | 53 |
| `lankle` | 62 |
| `rfoot` | 54 |
| `lfoot` | 63 |
| `rtoe` | 56 |
| `ltoe` | 65 |

Pair aliases (both sides at once):

| Alias | Groups |
|-------|--------|
| `arms` | larm + rarm |
| `hands` | lhand + rhand |
| `shoulders` | lshldr + rshldr |
| `hips` | lhip + rhip |
| `thighs` | lthigh + rthigh |
| `shins` | lshin + rshin |
| `ankles` | lankle + rankle |
| `feet` | lfoot + rfoot |
| `toes` | ltoe + rtoe |
| `legs` | all leg bones both sides |
| `torso` | spine |

---

#### Safe Bones (will NOT move hair or face)

Spine: --b2 --b3 --b4

Neck: --b5

Shoulder: --b15 --b32

Upper arm: --b17 (R) --b34 (L)

Elbow: --b18 (R) --b35 (L)

Lower arm: --b19 (R) --b36 (L)

Hand: --b20 (R) --b37 (L)

Legs: --b50 to --b67


#### DANGER - Will move hair and head

Chest anchors: --b12 --b13 --b14

Face / Eyes: --b6 to --b11


Use `--b4x` and `--b4z` for wider chest instead of chest anchors.

Use `--b15x` and `--b32x` for wider shoulders.

---

#### BOY Bone Quick Reference

| Bone | Name | Notes |
|------|------|-------|
| 0 | ROOT | Y locked at 64.0 always |
| 2 | SPINE_BASE | Lower back / waist |
| 3 | SPINE_MID | Stomach |
| 4 | SPINE_TOP | Upper chest |
| 5 | NECK | Neck height and width |
| 15 | SHOULDER_R | Right shoulder socket |
| 17 | UPPER_ARM_R | Right upper arm |
| 18 | ELBOW_R | Right elbow |
| 19 | LOWER_ARM_R | Right lower arm |
| 20 | HAND_R | Right hand |
| 32 | SHOULDER_L | Left shoulder socket |
| 34 | UPPER_ARM_L | Left upper arm |
| 35 | ELBOW_L | Left elbow |
| 36 | LOWER_ARM_L | Left lower arm |
| 37 | HAND_L | Left hand |
| 50 | HIP_R | Right hip |
| 51 | THIGH_R | Right thigh |
| 52 | SHIN_R | Right shin |
| 53 | ANKLE_R | Right ankle |
| 54 | FOOT_R | Right foot |
| 59 | HIP_L | Left hip |
| 60 | THIGH_L | Left thigh |
| 61 | SHIN_L | Left shin |
| 62 | ANKLE_L | Left ankle |
| 63 | FOOT_L | Left foot |

---

#### BOY Scaler Examples

Taller spine (20%):
boyscale 00_skeleton.bin --b2y 1.20 --b3y 1.20 --b4y 1.20

Longer ankles:
boyscale 00_skeleton.bin --b53y 1.30 --b62y 1.30

Taller legs + fat arms:
boyscale 00_skeleton.bin --legsy 1.25 --armsy 2.00

Short thick neck:
boyscale 00_skeleton.bin --b5y 0.80 --b5x 1.40 --b5z 1.40

Wider waist:
boyscale 00_skeleton.bin --b2x 1.20 --b2z 1.20 --b3x 1.20 --b3z 1.20

Bigger hands:
boyscale 00_skeleton.bin --b20 1.40 --b37 1.40

Bigger feet:
boyscale 00_skeleton.bin --b54 1.30 --b63 1.30


Full bodybuilder example:

boyscale 00_skeleton.bin --b2y 1.10 --b3y 1.10 --b4y 1.10 --b5y 0.75 --b5x 1.60 --b5z 1.60 --b17y 2.20 --b17z 2.20 --b34y 2.20 --b34z 2.20 --b51x 1.30 --b51z 1.30 --b60x 1.30 --b60z 1.30 --b54 1.20 --b63 1.20


---

#### BOY Mod Presets

Pre-made skeleton mods that can be applied instantly to

`00_skeleton.bin` or directly to `BOY_00000.rdtb`.

Both commands auto-detect the file type from the extension.

---

##### BoyModV2 — Taller Player Mod - Default Farmer Version

boymodv2 00_skeleton.bin

boymodv2 BOY_00000.rdtb

---

##### BoyModV3 — Taller Player Mod - Uptight Farmer Version

boymodv3 00_skeleton.bin

boymodv3 BOY_00000.rdtb

---

##### BoyModV4 — Taller Player Mod - Best Current

boymodv4 00_skeleton.bin

boymodv4 BOY_00000.rdtb

---

##### BoyOriginal — Restore BOY to Original Vanilla Skeleton

All of the following commands do the same thing:

boyoriginal BOY_00000.rdtb

boyorig BOY_00000.rdtb

boyback BOY_00000.rdtb

boyrestore BOY_00000.rdtb

---

#### After applying any BOY mod

If you applied to `00_skeleton.bin`:

HMSTHModdingTool.exe -crdtb <extracted_folder> BOY_00000.rdtb

HMSTHModdingTool.exe -chda BOY BOY.HDA

If you applied directly to `BOY_00000.rdtb`:

HMSTHModdingTool.exe -chda BOY BOY.HDA

---

## Examples

### Player Head Swap (NEW v1.4.6)

**Step 1:** Extract BOY archive and convert to batches:

-xhda BOY.HDA BOY

-xbatches BOY\BOY_00000.RDTB BOY\BOY_00001.GDTB BOY

This creates `BOY_3d_batches_obj/` folder with all batches.

**Step 2:** Find which batch is the head:

-scanbatch BOY\BOY_00000.RDTB 5

Output shows: model_02, batches [5, 30, 31, 32, 33, 34, 35, 36]
(batch 5 = head, batches 30-36 = hair/ponytail)

**Step 3:** Open `BOY_3d_batches_obj/model_02/batch_0005.obj`
in Blender, replace with your custom head mesh,
edit `texture_02.bmp` if needed, save the OBJ.

**Step 4:** Rebuild — use `-all` flag to hide the
original hair batches (30-36) which would clash
with your new head:

-cbatches BOY_3d_batches_obj BOY_NEW -all

**Step 5:** Repack the HDA:

-chda BOY_NEW BOY.HDA

Done! Your custom head is now in the game.

**Note (v1.4.7):** Universal batch swapping works for ALL batches (head, hair,
body parts, NPCs, tools). You can swap any batch with a custom mesh and it
renders correctly in-game.

> ⚠️ Tool menu icons are separate RDTBs inside `ITEMOTHE.HDA`, so swapping a
> tool in `BOY.HDA` does not change its menu icon. See "Menu Icons" above.


### Swap a Tool Model + Its Menu Icon (NEW v1.6.1)
A tool exists twice: once in BOY's RDTB (`model_05`, used in
hand) and once as an RDTB inside `ITEMOTHE.HDA` (used as the
menu icon). Most tools use `texture_05.bmp` from `BOY_00001.GDTB`.
Some tools sometimes use the `ITEMTEX` texture as well.

**Step 1:** Extract BOY and ITEMOTHE:

    xhda BOY.HDA BOY
    xhda ITEMOTHE.HDA ITEMOTHE

**Step 2:** Swap the tool in BOY's `model_05` (as in the head swap):

    xbatches BOY\BOY_00000.RDTB BOY\BOY_00001.GDTB BOY
    cbatches BOY_3d_batches_obj BOY_NEW
    chda BOY_NEW BOY.HDA

**Step 3:** Swap the same tool's icon RDTB in `ITEMOTHE.HDA`.
For most tools, use BOY's `BOY_00001.GDTB` as the texture:

    xbatches ITEMOTHE\<icon>.RDTB BOY\BOY_00001.GDTB TOOLICON
    cbatches TOOLICON_3d_batches_obj TOOLICON_NEW
    chda ITEMOTHE ITEMOTHE.HDA

(Use the same custom mesh as in Step 2, and put the rebuilt
RDTB back in place of the original inside the extracted
`ITEMOTHE` folder before `chda`.)

> If the tool uses the `ITEMTEX` texture instead (some tools, in some
> cases), extract it with `xhda ITEMTEX.HDA ITEMTEX` and use
> `ITEMTEX\ITEMTEX_00000.GDTB` (`texture_00.bmp`) in the `xbatches` command.
> Non-tool items in `ITEMOTHE.HDA` always use `ITEMTEX.HDA` →
> `ITEMTEX_00000.GDTB` → `texture_00.bmp`.


### Extract and repack BOY.HDA (Player textures)
Extract BOY.HDA
-xhda BOY.HDA BOY

This will extract for example:

BOY_00001.GDTB <- textures

BOY_00000.RDTB <- 3D model data

Extract textures from GDTB

-xgdtb BOY_00001.GDTB ./BOY_textures

Edit textures in Photoshop / GIMP / Paint
Then reimport them

-rfgdtb ./BOY_textures BOY_00001.GDTB

Or make a completely new .GDTB File with modded textures
from Folder

-cgdtb ./bmps textures.gdtb

Repack BOY.HDA
-chda BOY BOY.HDA


### Experimental - Extract BOY 3D Models
-x3d BOY_00000.rdtb BOY_00001.gdtb BOY

Output folders:
  BOY_obj/       per-texture OBJ files
  
  BOY_dae/       per-texture DAE files
  
  BOY_all_obj/   body + tools OBJ (2 files)
  
  BOY_all_dae/   combined DAE

Edit models in Blender then rebuild:
-c3d BOY_obj BOY_NEW

-chda BOY BOY.HDA

### Extract Kurt (HAYATO) NPC Models
-xhda HAYATO.HDA HAYATO

-x3d HAYATO_00000.rdtb HAYATO_00001.gdtb KURT

### Analyze SLUS LBA Table
-slus SLUS_202.51

-slus SLUS_202.51 jp

-lbaupdate SLUS_202.51 42 2097152



### Export and edit Pause Menu Texture
Extract COMMON.HDA first
-xhda COMMON.HDA COMMON

-xgdtb COMMON_00000.GDTB ./COMMON_00000

-cgdtb ./COMMON_00000 COMMON_00000_new.GDTB

Pause Menu has 8 bit texture for ex. as COMMON_00000.GDTB
and the other two files 00001 00002 are as well it's palettes.
For now, you can only edit with hex editor this first
palette inside the .bmp file and the other 2 until the next update. 



### Export and edit cutscenes game text
Extract EVTMSG12.HDA first
-xhda EVTMSG12.HDA EVTMSG12

Export text (default hex mode — all codes visible)

-xtxt EVTMSG12_00001.bin EVTMSG12_00002.bin output.txt

Or export with dat/clean mode (codes hidden in .dat file)

-xtxt -dat EVTMSG12_00001.bin EVTMSG12_00002.bin output.txt

-xtxt -clean EVTMSG12_00001.bin EVTMSG12_00002.bin output.txt

Edit output.txt in any text editor

Import text back (must match the mode you exported with)

-ctxt output.txt EVTMSG12_00001new.bin EVTMSG12_00002new.bin

Or if you used dat/clean mode:

-ctxt -dat output.txt EVTMSG12_00001new.bin EVTMSG12_00002new.bin

Repack
-chda EVTMSG12 EVTMSG12.HDA



### Export and edit NPC text
NPC text is located inside a .HDA file inside another .HDA file.

For example: /CGDATA/CHARA/HAYATO.HDA/HAYATO_02.HDA/

-xtxt HAYATO_02_00001.bin HAYATO_02_00000.bin output.txt

Edit output.txt in any text editor

Import NPC text back

-ctxt output.txt HAYATO_02_00001new.bin HAYATO_02_00000new.bin



#### Why Hex Mode is Better for Modding

The hex codes you see in text like `[hex0B_06]`,
`[hex09_10]`, `[hexNN_MM]`, and `[varNN]` are NOT
just text formatting codes — they are **animation
and behavior control codes** for the player and NPCs
during cutscenes and dialogues.

Each hex code tells the game engine to do something,
such as:
- Play an animation on the speaker or listener
- Change facial expressions
- Trigger sound effects or pauses
- Move characters or change camera angles
- Show emotion bubbles
- Substitute variables (player name, item names, etc.)
- And many more behaviors

**The exact meaning of each hex code is currently
unknown / undocumented.** Modders are still
researching what each `[hexNN_MM]` value does in
different contexts. The effects vary by NPC, scene,
and surrounding codes.

#### Why this matters for modders

Because hex codes control animations and behaviors,
you can:
- **Add new animations** to existing dialogue by
  inserting hex codes you find in other lines
- **Create custom cutscene sequences** by moving
  and combining hex codes
- **Make NPCs more expressive** by experimenting
  with codes from other scenes
- **Synchronize animations with translated text**
  when localizing the game
- **Discover what each code does** by testing
  them in PCSX2 emulator
- **Build a community knowledge base** of which
  hex codes trigger which animations

#### Recommendation: use Hex Mode for modding

Dat/Clean mode hides these codes in a companion
`.dat` file. While this looks cleaner for pure
translation work, it's **much harder to mod
animations and behaviors** because you can't see
where the codes are.

**Use Hex Mode (default) when:**
- You want to experiment with animations
- You want to add custom NPC behaviors
- You want full control over cutscene flow
- You want to discover what unknown hex codes do
- You're modding more than just text

**Use Dat/Clean Mode only when:**
- You're doing pure translation with no animation changes
- You want the cleanest possible text file
- You will not lose the `.dat` companion file

#### Experimenting safely

When experimenting with hex codes:
1. **Always back up** the original `.bin` files first
2. **Test in PCSX2** (PS2 emulator) before burning to disc
3. **Try one new hex code at a time** so you know what causes what
4. **Note which codes work where** — keep a personal reference
5. **Copy hex codes from one line to another** to see what they do
6. **Try unused hex values** to discover hidden animations
7. **Share your findings** with the HMSTH modding community
   so we can build a knowledge base of what each
   code does


### Replace a single texture
-rgdtb 3 my_new_texture.bmp textures.gdtb




### Replace all textures from a folder
-rfgdtb ./my_textures textures.gdtb




### Replace textures starting from slot 5
-rfgdtb ./my_textures 5 textures.gdtb




### Convert texture for editing
PS2 -> Windows (for editing in Photoshop/GIMP)
-towinbmp texture_ps2.bmp

Windows -> PS2 (after editing, if later importing in hex editor)
-tops2bmp texture_win.bmp




### Extract BGM files from BAR.HDA
-xhda BAR.HDA BAR

Output:
BAR.BD <- vag audio data
BAR.HD <- header
BAR.SQ <- MIDI sequence



---


### Create custom music from VAG
-cmusic mysong.vag

Output:

MYSONG\MYSONG.BD

MYSONG\MYSONG.HD

MYSONG\MYSONG.SQ

### Extract a single VAG from the music bank:

-xvag BAR.BD BAR.HD 0 mysong.vag

### Extract all VAGs from the music bank into a Folder:

-xvag all MUSIC.BD MUSIC.HD FOLDERNAME

### Replace a single VAG in the music bank:

-rvag 0 mysong.vag BAR.BD BAR.HD

---

### Extract and replace Sound Effects (SE.HDA)
Extract SE.HDA:
-xhda SE.HDA SE

Output:
SE.BD  ← all sound effects
SE.HD  ← header

### Extract all sound effects:
-xvag all SE.BD SE.HD ./sfx

Output: 000.VAG, 001.VAG, 002.VAG, ...

### Extract a single sound effect:
-xvag SE.BD SE.HD 5

Output: 005.vag (auto-named)

### Replace a single sound effect:
-rvag 5 new_sfx.vag SE.BD SE.HD

### Replace all sound effects from a folder:
-rvag all ./sfx SE.BD SE.HD

Repack SE.HDA:
-chda SE SE.HDA

---

### Extract and edit a full map (SRDB)
-xhda FRM_MAPZ.HDA FRM_MAPZ

Extract all 3D models from SRDB:

-x3d FRM_MAPZ_00000.srdb FRM_MAPZ_00001.gdtb mapz_test

(auto-detects SRDB and routes to xsrdb3d)

Output folders:

mapz_test_embedded_rdtbs_obj/   per-embedded OBJ files with textures
                                
mapz_test_embedded_rdtbs_dae/   per-embedded DAE files

mapz_test_all_obj/              combined OBJ (all models)

mapz_test_all_dae/              combined DAE

Edit models in Blender, then rebuild:

-c3d mapz_test_embedded_rdtbs_obj mapz_modded

(auto-detects SRDB folder and routes to csrdb3d)

Repack HDA:

-chda FRM_MAPZ FRM_MAPZ.HDA

---

### Verify SRDB byte-perfect roundtrip
Extract and immediately rebuild without editing:

-x3d FRM_MAPZ_00000.srdb FRM_MAPZ_00001.gdtb test

-c3d test_embedded_rdtbs_obj test_out

-vsrdb FRM_MAPZ_00000.srdb test_out\FRM_MAPZ_00000.srdb

Should print: "IDENTICAL"

This confirms the tool can extract, then rebuild
the exact same bytes when no edits are made.

---

### Auto-scaling for huge items and map props
Some items extract at huge sizes that are awkward
to view in Blender. The tool automatically detects
oversized models and scales them down to ~100 units:

-x3d FRM_MAP_00000.srdb FRM_MAP_00001.gdtb FRM_MAP_TEST

Console will show:

    Auto-scale: 0.0625x (model was 1600 units, scaling to 100)

When you rebuild, the scale is automatically inverted
so your edits go back into the file at the correct
original size:

-c3d FRM_MAP_TEST_obj FRM_MAP_TEST_NEW

(no flags needed — auto-restore happens automatically)

Works for both RDTB items and SRDB embedded map props.
Standard-sized models (under 250 units) are not
affected and extract at their original size.

---

### Remove Bad Ending (NEW v1.5.3)

Permanently remove the 1-year cap and bad
ending from your HMSTH ISO:

**Step 1:** Preview what will change:

abadend HMSTH.iso


**Step 2:** Apply the patches (creates .bak
backup automatically):

fixbadend HMSTH.iso


**Step 3:** Verify patches are applied:

vbadend HMSTH.iso


**Step 4:** Load the patched ISO in PCSX2
— bad ending is now permanently removed!

If you want to undo the patches:

rbadend HMSTH.iso


The tool automatically:
- Creates a `.bak` backup before patching
- Detects the file format (ELF/ISO/BIN)
- Uses sector-aware writes for BIN files
- Verifies patches after applying

**Works on:**
- `SLUS_202.51` (standalone ELF)
- HMSTH ISO files (2048 byte sectors)
- HMSTH BIN files (2352 byte sectors)

---

### HOW TO USE HMSTHModdingTool

DON'T FORGET TO PLACE HMSTHModdingTool.exe
to the same location, where are the
files for working

---


## Interactive Mode

Double click `HMSTHModdingTool.exe` to open interactive mode:

HMSTHModdingTool> -xhda BOY.HDA BOY

HMSTHModdingTool> -xgdtb BOY_00000.GDTB ./textures

HMSTHModdingTool> -xvag all SE.BD SE.HD ./sfx

HMSTHModdingTool> -rvag 5 new.vag SE.BD SE.HD

HMSTHModdingTool> boymodv3 BOY_00000.rdtb

HMSTHModdingTool> boyback BOY_00000.rdtb

HMSTHModdingTool> boyscale 00_skeleton.bin --b2y 1.20 --b3y 1.20

HMSTHModdingTool> controls HMSTH.iso

HMSTHModdingTool> controls SLPS_201.04

HMSTHModdingTool> todvd HMSTH.iso HMSTH_DVD.iso

HMSTHModdingTool> tocd HMSTH_DVD.iso HMSTH_CD.iso

HMSTHModdingTool> convertiso HMSTH.iso HMSTH.bin

HMSTHModdingTool> fixiso HMSTH.bin

HMSTHModdingTool> help

HMSTHModdingTool> cls

HMSTHModdingTool> exit

HMSTHModdingTool> -x3d BOY_00000.rdtb BOY_00001.gdtb BOY

HMSTHModdingTool> -c3d BOY_obj BOY_NEW

HMSTHModdingTool> fixiso HMSTH_MODDED.iso

HMSTHModdingTool> fixps2logo HMSTH.bin

HMSTHModdingTool> fakeyear 2001 HMSTH.iso

HMSTHModdingTool> cmusic mysong.vag

HMSTHModdingTool> fixbadend HMSTH.iso

HMSTHModdingTool> abadend SLUS_202.51

HMSTHModdingTool> vbadend HMSTH.bin

HMSTHModdingTool> rbadend HMSTH.iso

HMSTHModdingTool> fixnosleep SLUS_202.51

HMSTHModdingTool> anosleep SLUS_202.51

HMSTHModdingTool> vnosleep SLUS_202.51

HMSTHModdingTool> rnosleep SLUS_202.51

HMSTHModdingTool> crouch SLUS_202.51_game_original SLUS_202.51_crouch --button r3

HMSTHModdingTool> ccrouch SLUS_202.51_crouch

HMSTHModdingTool> rcrouch SLUS_202.51_crouch SLUS_202.51

HMSTHModdingTool> fixarrows SLUS_202.51

HMSTHModdingTool> varrows SLUS_202.51

HMSTHModdingTool> rarrows SLUS_202.51





Special interactive commands:
| Command | Action |
|---------|--------|
| `help` or `?` | Show all commands |
| `cls` or `clear` | Clear screen |
| `exit`, `quit`, or `q` | Exit the tool |

---

## Credits

| Who | Role |
|-----|------|
| **DarthKrayt333** | HMSTHModdingTool update, new features, file format research |
| **gdkchan** | HDATextTool creator, which this tool is based on |
| **HMSTH Community** | Testing, research, support |

---

## License
**HMSTHModdingTool** by DarthKrayt333.
Based on the Old Version known as **HDATextTool** by gdkchan.


## Batch 3D Export

`batch3d` exports every RDTB/SRDB model discovered in an extracted folder, or unpacks an HDA archive to a temporary workspace and exports its model entries. OBJ output and GLB files are separated, and `manifest.json` records per-model status, source hashes, selected GDTB, geometry counts, texture counts, outputs, and errors. One failed model does not stop the rest of the batch.

```bat
HMSTHModdingTool.exe batch3d extracted_models output_models
HMSTHModdingTool.exe batch3d DAVID.HDA output_models
HMSTHModdingTool.exe batch3d extracted_models output_models --split
HMSTHModdingTool.exe batch3d extracted_models output_models --gdtb shared.GDTB
HMSTHModdingTool.exe batch3d extracted_models output_models --overwrite
```

Pairing uses the RDTB/SRDB/GDTB binary signatures first, then filename family, numeric entry proximity, and directory identity. If several GDTBs match equally well, that model is marked `skipped` rather than pairing a texture archive arbitrarily; pass `--gdtb` to select one explicitly.

The output directory must be separate from the input directory. Existing non-empty output folders are refused unless `--overwrite` is provided. `--overwrite` replaces only this tool's `obj/`, `glb/`, and `manifest.json` outputs and preserves unrelated files in the output root.

### Manifest fields

The manifest is JSON (`schemaVersion: 1`) and contains an overall summary plus an item for each detected model. Item statuses are `success`, `partial`, `failed`, or `skipped`. OBJ vertex/triangle counts are aggregate counts across exportable OBJ files; they may represent multiple related views of the same source model if the parser produces multiple complete OBJ variants.
