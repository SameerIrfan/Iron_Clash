# Owner's art packs: what is used and what is still needed

Two packs from the owner, imported into the Unity project by scripts that can be re-run whenever a pack changes:

```
python ArtSource/tools/import_broadcast_pack.py
python ArtSource/tools/import_expansion_pack.py
```

Both write to `IronClash/Assets/_Game/Resources/HUD/Pack/`. Pack files the game does not use yet stay in the pack
folders until the screens that use them are built.

## In the game now

| Art | Pack | Where |
| --- | --- | --- |
| Red and blue player frames, timer frame, health fill | Broadcast | Battle HUD (`BattleHud.cs`). Live names, health, time and round go into the frames' dark fields, measured by the import script. |
| Portraits, 8 robots in red and blue | Expansion | Battle HUD; the colour follows the corner. |
| Status icons: Burning, Stunned, Slowed | Expansion | Under each player's frame while the effect lasts. |
| Banners: 3, 2, 1, FIGHT!, FINAL BLOW!, PERFECT, EXCELLENT, GOOD, HAZARD!, VICTORY, DEFEAT, DRAW | Expansion | `BattleOverlay.cs`: countdown, fight start, hazard warning, Final Blow, rating, then the result above the results panel. |
| Energy bar frame and fill | Expansion | Above the attack button on phones, bottom centre on PC. |
| Final Blow track and needle | Expansion | During your Final Blow. The track's zones were repainted to the game's real timing windows (Perfect ±4%, Excellent ±10%, Good ±22%). |
| Attack, Secondary, Final Blow, joystick base and knob | Expansion | Touch controls. |
| Boost | Broadcast | Touch control. |

## Used next (no new art needed)

| Art | Pack | Plan |
| --- | --- | --- |
| Robot model sheets (front, side, back, top) | Expansion | Build the 8 robots' 3D models. |
| Weapon model sheets and inventory pictures | Expansion | Build the 5 weapons' 3D models; loadout screen. |
| Arena pictures and hazard close-ups | Both | Build the 3D arenas and hazards. |
| Effects (sparks, electricity, dust, flame, boost trail, dust ring, explosion, smoke, debris, crack, scorch, hit flash) | Both | Particle effects and floor decals. |
| Selection pictures, 8 robots in red and blue | Expansion | Robot selection screen. |
| Garage, title, results and shop backgrounds | Both | Those screens. |
| Menu kit: buttons, panel, tabs (9-slice), 13 icons, avatar frame and 5 avatars | Expansion | Menus (Phase 7). |
| Currencies (6) and rarity badges (6) | Expansion | Economy screens. |
| Control icons: steering, pause, wrench, trophy | Broadcast | Pause, repair, rank. |
| Floor graffiti logo | Broadcast | Arena floor and title screen. |
| Launcher icon and Google Play graphics | Broadcast | Android build and the store listing. |

## Still needed (please create)

Menu icons, 128 x 128 or larger, same style as `menus/icons/`:
- Add friend
- Invite (to a friendly match)
- Repair timer (a clock)
- Speed up (finish a repair now)
- Lock (locked robot, weapon or arena)
- Notification dot (the red "new" badge on an icon)

Shields (new add-on type, see `Docs/MVP-Specs.md` section 4b), same style as `weapons/`:
- **Front Shield**: a plate that bolts across a robot's nose. Inventory picture (768 x 768) and a front/side/back/top model sheet.
- **Wrap Armour**: plates that cover both sides and the rear. Inventory picture and model sheet.
- HUD icons, 128 x 128, one per shield, in an intact and a broken state (shown under the player frame).

Optional:
- Disabled button. Without one the game greys out the normal button.
- A hazard-yellow primary button, if you want the main action ("FIGHT") to stand out from the other buttons.

## Not artwork, but also missing

- **Facebook and Google Play Games buttons:** do not draw these. Their brand rules require the official buttons and logos from Meta's and Google's brand resources. They get downloaded when those accounts are set up.
- **Sound:** music and sound effects.
- `hud-controls/guard.png` has no action in the game (there is no guard move). It stays unused unless a guard move is added.
