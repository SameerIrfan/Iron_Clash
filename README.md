# IRON CLASH

Online 1v1 robot-combat game for Android (iOS later), built in Unity 6.3 LTS.
The production plan lives in the workflow document: *IRON CLASH — Production Workflow*.

## Repository layout

| Folder | What it holds |
| --- | --- |
| `Core/` | Shared game logic as the Unity package `com.ironclash.core`: combat simulation, AI, rules, economy, social. No Unity references, so the client, the game server and the tests all use the same code. |
| `DotNet/` | .NET projects that compile `Core/` outside Unity: `IronClash.Core`, the test runner `Core.Tests`, and the `BalanceSim` and `EconomySim` tools. |
| `Docs/` | Design documents, balance report and economy model. |
| `Tools/economy/` | Script that builds the economy spreadsheet. |
| `IronClash/` | The Unity project (URP, Input System). Game code in `Assets/_Game/Code`. |
| `ArtSource/` | Scripts that generate every asset. `blender/` builds 3D models, `tools/` composes review sheets. Renders go to `ArtSource/out/` (not committed). |
| `Tools/logs/` | Logs from batch-mode Unity runs. |

## Everyday commands (run from the repository root)

Run the game-logic tests (104 tests, about 1 second):

```powershell
dotnet run --project DotNet/Core.Tests -- --noresult
```

Open the game in Unity: open `IronClash/` with Unity 6000.3.29f1, load `Assets/_Game/Scenes/Main.unity`, press Play.
Keyboard: WASD drive, J attack, K secondary, Shift boost, Space for the Final Blow tap.

Re-apply project settings (render pipeline, Android settings, main scene):

```powershell
& "D:\Unity\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.ProjectSetup.Run -logFile Tools/logs/setup.log
```

Build an Android development APK (installs on your own phones; signed with Unity's debug key):

```powershell
& "D:\Unity\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidDevApk -logFile Tools/logs/build_android.log
```

The APK lands in `IronClash/Builds/Android/IronClash-dev.apk`. Install it with `adb install -r` or by copying it to the phone and allowing installs from unknown sources.

Unattended check: build the Windows player (`BuildScript.WindowsDev`), then run it with `-autoplay`. It plays AI against AI, saves screenshots and logs each result:

```powershell
IronClash/Builds/Windows/IronClash.exe -autoplay -matches 3 -shotdir Tools/shots
```

Extra options: `-touchui` draws the phone controls on PC, `-tutorial` plays the First Fight and the name screen like a new player, `-screensshot` photographs every menu screen before the matches, and `-uikitshot` photographs a specimen sheet of the menu kit (panels, buttons, tabs, icons), and `-wearshot <robot id>` photographs that robot at the four damage states (wear, scorch and side plates). Autoplay uses its own throwaway profile (`player-autoplay.json`), never the player's.

The owner's art packs are copied into the Unity project by two scripts; run them again whenever a pack changes:

```powershell
python ArtSource/tools/import_broadcast_pack.py
python ArtSource/tools/import_expansion_pack.py
```

Player-facing text lives in `IronClash/Assets/_Game/Resources/Localization/en.json`; a new language is a copy of that file with the values translated.

Sound effects are mixed from real recordings: free sound libraries licensed for commercial games (Mixkit, Pixabay),
listed with their licences in `Docs/AudioCredits.md`. The downloads live in `ArtSource/audio/raw/` (git-ignored, never
shipped as they are); `build_audio.py` trims, layers, levels and loops them into the game's sounds, in three takes for
the common hits, balanced for phone speakers. It skips any optional recording that is not downloaded yet, so rerun it
after adding files:

```powershell
python ArtSource/audio/build_audio.py
```

The same script makes the music: three new pieces edited from licensed Pixabay tracks in `ArtSource/audio/raw/music/`
(stereo OGG, levelled quietly under the effects, looping on the beat). Battle A trades 16-bar sections of two 129 BPM
tracks, beat-matched, with real metal hits marking each change; Battle B is an industrial metal track with a second
track's drop punched in through metal impacts and an air blast; the menu is a stadium track over a real stadium crowd.
The game picks one battle piece per match. The old synthesised music generator (`make_audio.py`) is kept as a fallback.

All 8 robots are built from code in Blender, following the owner's model sheets (`Iron-Clash-Expansion-Pack/robots`).
Each script exports the FBX into the Unity project and renders review images; the compare tool puts them next to the art:

```powershell
foreach ($r in "bolt","riveter","anvil","bulwark","dart","roborage","ironcrusher","yarddog") { & "D:\Blender\blender.exe" -b --factory-startup -P "ArtSource/blender/build_robot_$r.py" -- --out . }
```

```powershell
python ArtSource/tools/compare_robot.py bolt Bolt RB_Brawler_Bolt
```

The five add-on weapons (from the owner's weapon sheets) and the two shields are built by one script into `Art/Weapons` and `Art/Shields`:

```powershell
& "D:\Blender\blender.exe" -b --factory-startup -P ArtSource/blender/build_addons.py -- --out .
```

The arena kit (barriers, containers, light towers, furnaces, stands, and the hazard pieces: spike block, saw pit, flame grate)
is one script into `Art/Arenas/Kit` (name pieces after `--` to rebuild only those, for example `HZ_SpikeBlock`). The floor and
hazard-stripe textures and the crowd strips (cut from the owner's arena pictures) come from a Python script:

```powershell
& "D:\Blender\blender.exe" -b --factory-startup -P ArtSource/blender/build_arena_kit.py -- --out .
```

```powershell
python ArtSource/tools/make_arena_textures.py
```

The game assembles each arena from these pieces around the hazard layout in `Core` (`ArenaView.cs`): Scrap Yard follows
Freight Night, Furnace Pit follows Foundry. A moving part in a kit piece is named `MOVE` or `MOVE_*` (it rises with the
hazard) and a spinning part `SPIN_*`; keep a moving mesh a direct child of the root, because nested children come out of
the FBX export turned over unless their origin is at the world origin.

Robots, weapons, shields and the arena kit use the wear-and-damage shader `IronClash/Robot`: the importer switches their
materials to it, and the game sets each robot's damage from its health. Regenerate the wear masks, re-import the models after
a shader or importer change (menu *Iron Clash > Reimport All Art*), and photograph one robot at four damage levels:

```powershell
python ArtSource/tools/make_wear_textures.py
```

```powershell
& "D:\Unity\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.ArtImporter.ReimportAllArt -logFile Tools/logs/reimport.log
```

```powershell
IronClash/Builds/Windows/IronClash.exe -autoplay -wearshot jugg_anvil -shotdir Tools/shots/wear
```

Unity turns every FBX in `Assets/_Game/Art/Robots/`, `Art/Weapons/`, `Art/Shields/` and `Art/Arenas/` into a prefab under `Resources/` on import, and the game uses it
in place of the greybox. Shared parts live in `parts.py` and `robot_kit.py`, export and review steps in `robot_common.py`.
Each robot's base weapon is a mesh named `WEAPON_Base` with its origin on its pivot (a spinning part is a mesh named
`SPIN_*` with its origin on its axle), both direct children of the root; the game
animates it by weapon type: the hammer swings, rams, lances and claws jab, wedges and forks lift, saws spin.

Branding art (graffiti logo, robot tags, hazard stripes, crowd texture), all drawn from scratch:

```powershell
python ArtSource/tools/graffiti.py
```

Weapon models (Sledge Hammer, Spinning Blade), exported into `Assets/_Game/Art/Weapons/`:

```powershell
& "D:\Blender\blender.exe" -b --factory-startup -P ArtSource/blender/weapons.py -- --out .
```

Industrial Street style frames (Cycles on the GPU, about 45 s; add `--quick` for a fast draft), then the HUD mock-up:

```powershell
& "D:\Blender\blender.exe" -b --factory-startup -P ArtSource/blender/style_industrial.py -- --out .
python ArtSource/tools/hud_mock.py
```

The earlier three-direction comparison (superseded by the owner's choice) can still be rendered:

```powershell
& "D:\Blender\blender.exe" -b --factory-startup -P ArtSource/blender/style_frames.py -- --out .
python ArtSource/tools/style_sheet.py
```

## Balance and economy tools

Balance simulator: plays thousands of AI fights on the real combat code and writes `Docs/balance/balance-report.md` (the argument is matches per side, per arena, per pairing):

```powershell
dotnet run -c Release --project DotNet/BalanceSim -- 20
```

Economy simulator: 200 simulated players over 30 days for each persistent-damage design; writes `Docs/economy/repair-sim.csv`:

```powershell
dotnet run -c Release --project DotNet/EconomySim
```

Rebuild the economy spreadsheet (`Docs/economy/IronClash-Economy-Model.xlsx`) from that CSV. Formulas calculate when the file opens in Excel or Google Sheets:

```powershell
python Tools/economy/build_economy_model.py
```

## Design documents

| File | What it holds |
| --- | --- |
| `Docs/MVP-Specs.md` | Every MVP system with its numbers, plus the decisions waiting on the owner |
| `Docs/ArtBible.md` | Art direction options, shape language, colours, paint zones, damage states, conventions |
| `Docs/TechDesign.md` | Architecture, authority model, netcode plan, security, save data |
| `Docs/Backlog.md` | MVP work by phase, with status |

## What works today

- Practice mode against the AI at three difficulties: 8 robots, 5 weapons, 2 dressed arenas with timed hazards, a 3-minute timer, knockout or points win, and the Final Blow timing finisher.
- Touch controls (floating joystick plus buttons), keyboard and gamepad.
- Rules for persistent damage, repairs, upgrades, the wallet (with duplicate-reward protection), match rewards and matchmaking. All of these are implemented and tested; they are not wired into menus yet.
- Social rules: player tags, friend requests, blocking, privacy settings, a 200-friend limit, Google Play Games and Facebook account linking, friend import, and Friendly Match room codes. They run against local stand-in services.

## Parked until accounts exist

The code talks to interfaces (`IAuthService`, `IFriendsService`, `ISocialSignIn`) with local stand-ins. These need your accounts before the live versions can be switched on:

| Needs | For |
| --- | --- |
| Google Play Console | Play Games sign-in and friends, in-app purchases, store release |
| Facebook for Developers app | Facebook Login and friend import (the friends permission also needs Facebook app review) |
| Unity Gaming Services project | Live accounts, friends, cloud save, economy |
| Edgegap | Hosting the dedicated game server |

The Android package name is a placeholder (`com.ironclash.game`). Choose the permanent one before the first upload; it can never be changed afterwards.
