# Iron Clash: art still needed, and art made as a stand-in

This file is the brief for every piece of art the game still lacks, and for every piece that was assembled in the
game or drawn by script as a stand-in until the real art arrives. Each entry says what the piece is for, where it shows,
its size and the layout the rules need, how it should look, and how to hand it over so the game picks it up.

Everything you have already delivered is in the game (see section 2 and "What is already in" at the end). Pictures
in your packs that are references rather than game art (robot and weapon model sheets, arena pictures, hazard close-ups,
the concept image) stay in `ArtSource/OwnerArtPacks/` for building the 3D art from.

---

## 1. Rules every piece follows

### Style: Industrial Street

Realistic industrial machinery with street-art branding (README, Appendix C):

- **Grounded:** worn paint over steel, bare metal on edges, bolts, hydraulics, scuffed dark steel floor plates with
  seams, oil stains, skid marks and scorch, hazard stripes, rigging, bright even TV lighting.
- **Street:** graffiti, bold colours, sparks, fire and glow. Graffiti never goes on hazards.
- **Wear shows dark primer, not silver.** Only the sharpest edges and thin scratches show bright steel.
- **Soft sheen, not mirror gloss** (roughness around 0.3).

### Colours

| Use | Colour |
| --- | --- |
| Player corner | Blue `#1E6EFF` |
| Opponent corner | Red `#E61E14` |
| Graffiti accents | Magenta `#FF2D95`, cyan `#21D4FD`, yellow `#FFCC00`, orange `#FF7A00` (never on hazards) |
| Hazards | Yellow `#F2AD05` and black diagonal stripes; warnings flash yellow, live turns red |
| Fire | Orange to deep red |
| Electric | Cyan `#59D9FF` |
| Sparks | White core, orange tail |
| Rarity (UI only) | Common grey, Uncommon green, Rare blue, Epic purple, Legendary orange, Mythic red |

### 3D conventions (as in your Scrap Yard and Furnace Pit)

- 1 Blender unit = 1 metre, Z up. The arena's centre is at (0, 0); Blender's (x, y) is the game's (x, y). North is +Y
  (the far end, the blue corner), south is -Y (the camera side, the red corner).
- One root object named `AR_<Name>`. Every moving part is a mesh directly under the root, with its origin on its pivot
  or axle (never a mesh under an empty: Unity turns those over).
- Moving parts are named by what they do, as in your two venues: `MOVE_Spikes` (all edge spikes as one mesh, they rise
  together), `SPIN_Saw_*` (saws on their axles), `MOVE_Grate_*` (grate halves on their hinges), `MOVE_Gate_*`, and
  empties `FX_Vent_*` where flames come out. New names for new parts are listed under each arena below.
- The camera-side wall (south) is low or see-through, so it never hides a robot.
- Budgets: about 80,000 triangles for the whole visible arena; materials that share textures; textures at most 2048 px.
- Deliver as `ArtSource/OwnerArtPacks/Arenas/models/<Name>/<Name>.blend` like the others. `ArtSource/blender/import_owner_arenas.py`
  brings it in; add the arena to its `ARENAS` list.

### 2D conventions

- PNG with a transparent background, sRGB, square unless a size is given. Icons at 256 x 256 (they are shown at 26 to
  150 px), pictures and cards at the size given, full-screen backgrounds at 1920 x 1080.
- Icons follow the pack's own icons: bolted brushed steel, hazard stripes, grime, a dark outline, lit from the top left.
- **No words in any picture.** The game writes every name and number itself, in the player's language. A picture with
  lettering would show the wrong language and could not change.

---

## 2. Arenas, props and pictures

### Still needed: one picture

**Team Brawl's mode picture**, `Mode_team.png`, for the Team Brawl card on the Brawls page, and the Brawls card on days when Team
Brawl is in the spotlight. Until it arrives those show Scrap Rumble's picture.

- **Size:** the same as your other `Mode_*.png` pictures. It is cropped to a strip about 2.7 times as wide as high, so keep
  everything that matters in the middle band.
- **Layout:** two teams of three facing each other in the Scrapheap: warm robots on the left (red in front, orange and yellow
  behind), cold ones on the right (blue, cyan, violet). In the middle a red robot stands guard beside a wrecked, smoking orange
  team-mate, inside a glowing orange ring on the floor with part of it filled in gold.
- **Style:** as your other mode pictures: grimy steel, wet dark floor, sparks, hazard stripes, no words.
- **Hand-over:** put it in `IronClash/Assets/_Game/Resources/UI/`. The game uses it at once; no code change.

### Delivered

Everything the earlier brief asked for (its sections 2 to 4: arenas, other 3D pieces, pictures) arrived in your
industrial pack on 21 Dec 2026 and is in the game.
Where each piece is now:

| Piece | Where it is | Where the game uses it |
| --- | --- | --- |
| Substation | `ArtSource/OwnerArtPacks/Arenas/models/Substation`, `Resources/Venues/AR_Substation.fbx` | Duels. The spikes rise from `MOVE_Spikes`, the four grids and the coil glow over your copper, and the arcs jump between `FX_Terminal_0` and `_1` and down into the coil |
| Championship Cage | `.../ChampionshipCage`, `AR_ChampionshipCage.fbx` | Duels and the Circuit's boss fights. `MOVE_Hammer_W`/`_E` swing down onto their plates, `MOVE_PitDoor_W`/`_E` slide 2.24 m apart, and the flame jets fire from `FX_Jet_0` to `_3` |
| The Scrapheap | `.../Scrapheap`, `AR_Scrapheap.fbx` | Scrap Rumble, King of the Hill, Team Brawl, Boss Brawl, the Circuit's crowd fights. The saws and vents work as in your Scrap Yard. `PIT_0` to `PIT_3` sink 1.7 m, from the outside in, as the pit takes them |
| The Plate | `.../Plate`, `AR_Plate.fbx` | Push Out. `RING_0` to `RING_4` are gone at the start, and `RING_5` to `RING_12` fall away as the edge closes in |
| The Foundry | `.../Foundry`, `AR_Foundry.fbx` | Meltdown. A melted `TILE_col_row` sinks into your molten layer, a tile about to go trembles, and steam comes from `FX_Steam_*` |
| Rumble podium | `.../PR_Podium`, `Resources/Venues/Props/PR_Podium.fbx` | After a crowd fight. `STEP_1` to `STEP_3` rise out of the floor, widened only for a robot too big for them |
| Flag mast | `.../PR_FlagMast`, `Props/PR_FlagMast.fbx` | Every flag a robot flies |
| Titan armour kit | `.../PR_TitanKit`, `Props/PR_TitanKit.fbx` | Boss Brawl's Titan. `Armour_L`, `Armour_R` and `Armour_Rear` are fitted round each robot's hull and wheels, then scaled up with it |
| Crowds | `Resources/Venues/Textures/Crowd_Substation`, `_Scrapheap`, `_Foundry` | Behind the stands in their venues (the Plate uses Scrap Yard's, as you set it) |
| Mode pictures (12) | `Resources/UI/Mode_*.png` | Across the top of each card on Mode select and the Brawls page (the Brawls card shows today's spotlight brawl), and beside the words on Home's PLAY and Weekend buttons and on the Practice, Trials and Circuit buttons |
| Backgrounds (5) | `Resources/UI/Bg_circuit`, `_gauntlet`, `_modes`, `_trials`, `_weekend` | Behind those screens (`Bg_modes` behind Mode select) |
| Titan trophies (8) | `Resources/UI/Trophy_*.png` | The Collection's trophy page (greyed until won), and the results after bringing a Titan down |
| League badges (4) | `Resources/UI/League_0` to `_3` | On the Circuit's league tabs (greyed while locked) |
| Trial pictures (4) | `Resources/UI/Trial_*.png` | On each skill trial's card, with the best medal won on its corner (`Trial_course` on all four dodge courses, beside a plan the game draws) |

The rules in section 1 still apply to anything new.

---

## 3. Art made as a stand-in (yours to replace whenever you like)

These were assembled in the game or drawn by script so the game could ship complete. Each works, follows the theme
and can be replaced by a finished piece with the same name and size; the game picks it up with no code change unless
noted.

### 3.1 The arena kit: removed

All seven arenas are your venues, so the walls, stands, towers and hazard pieces that stood in for them were removed on 22 Dec 2026.

### 3.2 Add-on weapons and shields: complete

Your 51 models of 22 Dec 2026 replaced every generated weapon and shield. Nothing is missing. You chose to leave out Anvil's Chainsaw
and Sledge Hammer, Bolt's Electric Shocker, and RoboRage's Chainsaw and Spinning Blade, so the game does not offer them.

### 3.3 The Cage crowd (`ArtSource/tools/make_arena_textures.py`)

| File | Now | Finished |
| --- | --- | --- |
| `Venues/Textures/Crowd_Cage.png` | A strip cut from your Cage picture | A 2048 x 512 crowd strip of its own, in the Cage's blue light |

### 3.4 Icons and badges drawn by script

All are in the style of the pack's icons.

| File | Script | Now | Finished |
| --- | --- | --- | --- |
| `UI/Icon_calendar.png` | `make_menu_icons.py` | A steel calendar, a hazard-striped header, binder rings, today lit yellow | Same idea, pack quality |
| `UI/Icon_mail.png` | `make_menu_icons.py` | A steel envelope sealed with a yellow bolt | Same |
| `UI/Icon_flag.png` | `make_menu_icons.py` | A steel pole flying a hazard-striped flag | Same |
| `UI/Icon_medal_bronze`, `_silver`, `_gold` | `make_menu_icons.py` | Medals on a striped ribbon | Same, three metals |
| `UI/Mastery_1` to `_6` | `make_mastery_art.py` | Bolted steel hexagons, rank insignia on a dark plate, bronze, silver or gold by tier (Driver to Master) | Same layout, pack quality; 256 x 256 |
| `Flair/Flag_<id>.png` (11) | `make_flag_art.py` | A cloth in the flag's colour, a hem and grommets on the mast side, a trim and one emblem | 256 x 160 each; ids: bolt, chequered, crown, flame, gear, saw, skull, star, target, teeth, wings |
| `UI/Slice_callout.png` and `HUD/Callout_splash.png` | `make_callout_plate.py` | The fight call-out plate (DRAINED!, INTERRUPTED!): a bolted gunmetal plate, striped end tabs, a dark inset, a magenta-and-cyan burst behind | Same, matching your banners. The plate stretches sideways between its ends |

### 3.5 Paint shop art (`ArtSource/tools/make_paint_art.py`)

| File | Now | Finished |
| --- | --- | --- |
| `Paint/P_<pattern>.png` (10) | White masks in alpha, 2.4 m across, left to right is the robot's tail to nose: camo, checker, chevrons, flames, hazard, hexes, lightning, racing, splatter, tiger | Same format: white with the pattern in alpha, tileable where the pattern repeats |
| `Paint/S_Stickers.png` | 8 x 4 cells of 128 px: digits 0 to 9, then 20 stickers in the order of `Core/Runtime/Progression/Cosmetics.cs` | Same grid and order; stickers in the street style, white or full colour |

### 3.6 Drawn in the game (no file)

If you would like pictures for these, deliver them at the size given; each needs a small change in the game to use it.

| Effect | Now | Finished picture |
| --- | --- | --- |
| Hazard warning and live glow on the floor | A soft yellow, then red, wash over the hazard's area | Fine as is |
| King of the Hill ring | A glowing ring in the holder's colour, flashing when contested; the next spot pulses | `Fx_HillRing.png`, 512 x 512: a white ring of chevrons pointing in (the game colours it) |
| Titan slam zone | A red zone and a ring closing in to the middle | `Fx_SlamZone.png`, 512 x 512: a white cracked-floor target with arrows pointing in |
| Dodge course gates | Hazard-yellow rings on the floor | `Fx_Gate.png`, 256 x 256: a hazard-striped ring with arrow notches |
| Meltdown's warning | Flashing hazard stripes on the Foundry tiles about to go (the melted ones sink into your molten layer) | Fine as is |
| Sparks, rings, lightning arcs | Drawn as glowing streaks | Fine as is |

---

## 4. What is already in

Everything you delivered that the game can use is in the game:

- **Both packs' menu kit:** frames, banners, bars, touch controls, status and trait icons, challenge icons, currencies,
  rarity badges, achievements, rival portraits, avatars, backgrounds, 9-slice pieces and icons.
- **Robots:** portraits and selection pictures in both colours (taken from the game's own robots since 23 Dec 2026).
- **Add-ons:** the add-on pictures, and your 51 weapon and shield models (22 Dec 2026, section 3.2).
- **Branding:** the floor graffiti logo and the launcher icon.
- **Your models:** your eight robots, and all seven venues with their textures and crowds (Scrap Yard and Furnace Pit,
  then Substation, Championship Cage, Scrapheap, Plate and Foundry), and the podium, flag mast and Titan kit.
- **The industrial pack of 21 Dec 2026:** see section 2.
- **The twelve effect pictures,** imported on 21 Dec 2026 to `Resources/Vfx/Fx_*.png` by
  `ArtSource/tools/import_expansion_pack.py`. Each is used in the battle:

| Picture | Where |
| --- | --- |
| Hit flash | Heavy blows (hammer, ram, wedge, lance, forks), hits to the weak spot, explosions |
| Collision sparks | Robots crashing together, harder metal-on-metal hits |
| Electrical short | Electric hits, the shock claws and the shocker, a robot caught on a live floor |
| Dust ring | Every slam's shockwave, robots landing from a drop-in, the Titan's slam |
| Hammer crack | Where a sledge hammer, a Cage hammer, the Titan's slam or the Quake finishing move lands |
| Scorch mark | Under explosions and wrecks |
| Metal debris | Scattered round a wrecked robot |
| Smoke | The cloud rolling up off a wreck |
| Explosion | The first burst of every explosion, under the filmed explosion |
| Boost trail | Out of a robot's back when it boosts, pointing the way it streams |
| Tire dust | Kicked up by both rear tyres on a boost |
| Flame jet | The hot core at a flamethrower's nozzle, and the Cage's wall jets |

- **Kept as references, not in the game:** the robot and weapon model sheets, the arena pictures, the hazard close-ups,
  the concept image, the Google Play feature graphic (used for the store listing) and the guard button (the game has no
  guard move).
