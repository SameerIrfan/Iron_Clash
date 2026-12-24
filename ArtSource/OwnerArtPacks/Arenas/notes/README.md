# Iron Clash art handoff

The editable Blender files and resource PNGs use the directory layout of the inner Iron_Clash project. All eight Blender 5.2 files include packed textures. The FBXs are separate review exports. They depend on the project's existing venue textures and its material resolver. Use the Blender files for the authored materials and lighting.

## Project state

- The project has the new source files in Industrial/Industrial, 33 UI PNGs and three Arenas PNGs under IronClash/Assets/_Game/Resources, and the updated ArtSource/blender/import_owner_arenas.py.
- Existing battles and menus still use their current assets. No arena selector, game logic, save data or player progress was changed.
- Section 5 of ArtNeeded.md describes working substitutes. Those files remain intact. The new venues have their own geometry for the hazards and scenery.
- The Titan kit has left, right and rear panels. Adjust the panels at the chassis perimeter before applying the boss scale. Check wheels, weapon travel and sockets on each robot. The open side faces Blender -Y.

## Unity handoff

1. From the project root, the included VenueMaterials.patch adds URP glass, metal finishes and crowd bindings to VenueMaterials.cs. It passed git apply --check. It has not been compiled in Unity.
2. The five AR_ exports belong in IronClash/Assets/_Game/Resources/Venues. Regenerate only those five with the command below, or use the FBX copies. The three PR_ files are props and need their own spawn and material bindings. Rebuild venue materials from the Iron Clash menu.
3. Update ArenaView.VenueFor and BuildVenueHazard together. The current edge warning assumes eight sides. Preserve the kit fallback until square overlays, impact effects, gate logic and the crowd-mode floor controllers are connected. Check visibility and frame time on Android.
4. Bind UI/Mode_* on Home and Mode select, UI/Bg_* on their screens, UI/Trophy_* to Collection and boss results, UI/League_0 through UI/League_3 to Circuit, and UI/Trial_* to the skill cards. Use Trophy_YardDog for Yard Dog. Grey locked trophies at runtime. All labels remain localized in Unity.

```powershell
& "D:\Blender\blender.exe" -b --factory-startup -P ArtSource/blender/import_owner_arenas.py -- --out . --square-only
```

## Geometry and controls

Measurements below use Blender metres with +Z up. The arena importer applies the existing half turn for Unity. Named moving parts and markers are direct children of their root. Posed images in the gallery are review renders. The sources contain the rest pose.

| Source | Export triangles | Controls |
| --- | ---: | --- |
| Substation | 41,584 | MOVE_Spikes rises 0.12 m for warning and 0.45 m live. GRID_NE and GRID_SW alternate with GRID_NW and GRID_SE. Link FX_Terminal_0 and _1 to COIL. |
| ChampionshipCage | 15,388 | Rotate MOVE_Hammer_W by +90 degrees around Blender Y and E by -90. Slide MOVE_PitDoor_W and E outward by 2.24 m each. FX_Jet_0 through _3 run west to east. |
| Scrapheap | 30,832 | Lower PIT_0 through PIT_3 outside in, 1.7 m each. Lift SPIN_Saw_0 through _5 by 0.55 m and spin about X. Swing MOVE_Grate halves outward at FX_Vent_0 and _1. |
| Plate | 13,812 | Hide RING_0 through RING_4 at spawn. Remove RING_5 through RING_12 as the edge closes by another 4 m. |
| Foundry | 25,488 | TILE_col_row starts at the southwest corner. Hide or lower a failed tile to expose the molten layer. Keep the four central tiles with both indices in 3 and 4. FX_Steam marks the vents. |
| PR_Podium | 1,116 | Raise STEP_1, STEP_2 and STEP_3 from below the floor to local Z zero. Heights are 1.10, 0.72 and 0.45 m. |
| PR_FlagMast | 752 | The clamp sits at the origin. Attach the waving fabric on the +X side, below the ball cap. |
| PR_TitanKit | 2,192 | Armour_L, Armour_R and Armour_Rear are independent fitting pieces. |

All eight exports passed Blender FBX reimport checks for named child parenting and pivot positions within 2 mm. Game timing, camera occlusion, physics and mobile performance remain untested.
