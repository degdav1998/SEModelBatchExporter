# SEModel & SEAnim Batch to GLB Pipeline

This tool combines separate Call of Duty weapon models and viewhands exported from Greyhound into a single, fully animated `.glb` model. It also extracts animation sound triggers and builds an animation list for game development.

## What It Does
1. **Merges Skeletons:** Snaps the weapon (`j_gun`) perfectly onto the hands attachment socket (`tag_weapon`).
2. **Combines Assets:** Merges the hand mesh, weapon mesh, and textures into one `.glb` file.
3. **Filters Animations:** Automatically scans your animations folder and only extracts animations meant for the weapon you are exporting.
4. **Outputs Cues:** Spits out a text file with exact timestamps for reload/sound cues, and a JSON file mapping track IDs to animation names.

---

## How to Use It

You can run the program by passing your folder paths as arguments in a terminal, or by running the executable with no arguments to use the interactive setup wizard.

### PowerShell Command Examples

#### Option A: Running via `dotnet run` (From project directory)
```powershell
dotnet run -- `
  <path_to_greyhound_exports>\xmodels\viewhands_marine_sniper" `
  "<path_to_greyhound_exports>\xmodels\viewmodel_ump45" `
  "<path_to_greyhound_exports>\xanims"
```
  
#### Option B: Running the .exe Directly
```powershell
& "<path_to_exe>\SEModelBatchExporter.exe" `
  "<path_to_greyhound_exports>\xmodels\viewhands_marine_sniper" `
  "<path_to_greyhound_exports>\xmodels\viewmodel_wa2000" `
  "<path_to_greyhound_exports>\xanims"
```

#### Output

The tool automatically creates a new folder named <weapon>_<hands> in your output directory containing three files:
```
ump45_marine_sniper/
├── ump45_marine_sniper.glb       <-- Combined 3D model with all animations
├── ump45_animation_triggers.txt  <-- List of frames/timestamps for sounds/actions
└── ump45_animation_map.json      <-- JSON list mapping "animation 1": "name"
```

#### Outuput Previews

ump45_animation_map.json:
```
{
  "animation 1": "mp_ump45_reload",
  "animation 2": "mp_ump45_shot_single"
}
```

ump45_animation_triggers.txt:
```
Animation Track: mp_ump45_reload (30 FPS)
  [00:00.233] (Frame    7): btag_clipout
  [00:01.166] (Frame   35): btag_clipin
```
