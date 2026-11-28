# Screen flow (Phase 7) — for the owner's approval

Every screen in GDD section 18, plus the screens the rest of the GDD and the social requirements need, and how
each one is reached. **Status: approved by the owner on 26 Nov 2026** with the recommended choices (section 4).

Art comes from the owner's packs (`Iron-Clash-Broadcast-Art-Pack`, `Iron-Clash-Expansion-Pack`).

**Built** (uGUI, `IronClash/Assets/_Game/Code/Client/UI/Screens`): every screen in the table below except Friendly lobby.
Splash, the forced First Fight (a coach teaches driving, attacking, rear hits, hazards and the Final Blow), Name your
robot, Home, Mode select, Searching, Practice setup, Versus intro, Battle, Pause, Results, Garage (add-on picker,
upgrade, paint: trim colour and finish), Workshop, Inventory, Crafting, Shop, Daily Rewards, Friends, Profile and
Settings. In battle the body stays the corner's red or blue so the two robots are always easy to tell apart. Quick Match fights a bot at the player's level until the game servers are live. Features that need the live
accounts, servers, billing or ads (friend requests, room codes, Facebook, real-money packs, rewarded ads) show greyed
out with the reason.
The player's profile is saved on the device (`Flow/LocalPlayer.cs`) until the live backend replaces it; for testing,
a new profile owns every robot and add-on (`LocalPlayer.PrototypeGrantAll`, to switch off before release).

## 1. The map

```
Launch ─► Splash ─► (first launch only) First Fight tutorial ─► Name your robot ─┐
                                                                                  ▼
                       ┌──────────────────────── HOME (main menu) ◄───────────────┘
                       │  top bar on every hub screen: profile · coins · special cash · settings
   ┌──────────┬────────┼──────────┬───────────┬──────────┬───────────┬──────────┬──────────┐
   ▼          ▼        ▼          ▼           ▼          ▼           ▼          ▼          ▼
  PLAY     GARAGE  WORKSHOP     SHOP     INVENTORY  CRAFTING   DAILY REWARDS  FRIENDS   PROFILE
   │          │        ▲          │           │          ▲           │          │          │
   │          ├─ Equip add-on ─► Add-on picker│          │           ├─ Daily spin         └─► Linked accounts
   │          ├─ Upgrade                      ├──────────┘ (Fuse)    └─ Watch ad (optional)
   │          ├─ Paint                        └─► Item detail ─► Upgrade / Equip / Fuse
   │          └─ Repair ─► WORKSHOP
   ▼
 Mode select ─► Quick Match ─► Searching ─► Versus intro ─► BATTLE ─► Final Blow ─► RESULTS
           ├──► Practice ─► Practice setup (opponent, arena, difficulty) ─► BATTLE ──► RESULTS
           └──► Ranked (locked: "after launch")
 FRIENDS ─► Invite friend / Room code ─► Friendly lobby ─► BATTLE ─► RESULTS

 RESULTS ─► Play again (same mode) · Repair (WORKSHOP) · Garage · Home

 SETTINGS (from the top bar, and Pause in battle): graphics, sound, haptics, controls, language,
          accessibility, account linking, privacy policy, support, delete account, credits
```

Global overlays, on any screen: confirm dialog, reward pop-up, purchase sheet, error / offline, "update required",
loading veil, toast messages.

## 2. Screens

| # | Screen | Purpose | Reached from | Leads to | MVP | Pack art |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Splash | Logo while the game loads (target under 10 s cold start) | Launch | First Fight or Home | Yes | Floor graffiti logo, title background |
| 2 | First Fight | Scripted 90 s tutorial: move, attack, dodge a hazard, Final Blow | First launch only | Name your robot | Yes | Battle HUD set |
| 3 | Name your robot | Pick a player name (Name#1234 tag) and see your starter robot | After First Fight | Home | Yes | Panel, buttons, avatars |
| 4 | **Home** | Hub: big PLAY button, the current robot in 3D, every other screen one tap away | Everything returns here | All hub screens | Yes | Title background, menu icons, currencies |
| 5 | Mode select | Quick Match, Practice; Ranked shown locked | Home ▸ Play | Searching or Practice setup | Yes | Tabs, buttons, play icon |
| 6 | Searching | Matchmaking with a cancel button and a time estimate | Mode select | Versus intro | Yes | Panel |
| 7 | Practice setup | Choose opponent robot, arena and AI difficulty | Mode select | Battle | Yes | Selection pictures, arena plates |
| 8 | Versus intro | Both robots and names, red vs blue, 2–3 s while the arena loads | Searching, Practice setup, Friendly lobby | Battle | Yes | Portraits, selection pictures |
| 9 | **Battle** | The fight (done: concept HUD, banners, controls) | Versus intro | Results; Pause ▸ Settings / Quit | Yes | All battle art |
| 10 | **Results** | Victory or defeat, stats, rewards, condition, repair, Final Blow rating | Battle | Play again, Workshop, Garage, Home | Yes | Banners, results background, currencies |
| 11 | **Garage** | 3D robot to rotate and inspect; base weapon and 2 add-on slots; upgrade; paint; condition; switch robot | Home, Results | Add-on picker, Upgrade, Paint, Workshop | Yes | Garage background, selection pictures, rarity badges |
| 12 | Add-on picker | Choose a weapon or shield for a slot, with a live preview on the robot | Garage | Garage | Yes | Weapon inventory pictures |
| 13 | Upgrade | Robot level-up: cost, before/after stats | Garage, Inventory | Garage | Yes | Upgrade icon, currencies |
| 14 | Paint | Colours, patterns, finish, decals, number plate (cosmetic only) | Garage | Garage | Yes | Panel, tabs |
| 15 | **Workshop** | Repair queue: time left, cost, speed-up (special cash or ad) | Home, Garage, Results | Home | Yes | Wrench icon, garage background |
| 16 | **Shop** | Tabs: Robots, Weapons, Cosmetics, Currency, Repair; rotating featured items | Home, top bar currencies | Purchase sheet | Yes | Shop background, currencies, rarity |
| 17 | **Inventory** | Tabs: Robots, Add-ons, Materials; item detail | Home | Item detail ▸ Upgrade / Equip / Fuse | Yes | Inventory icon, rarity, currencies |
| 18 | **Crafting** | Fusion: pick two items, see result, tier and odds before confirming | Home, Inventory | Reward pop-up | Yes (basic) | Panel, rarity badges |
| 19 | **Daily Rewards** | 7-day login calendar, daily spin with odds shown, optional rewarded ad | Home (badge when ready) | Reward pop-up | Yes | Currencies, panel |
| 20 | Friends | Friends list, requests, add by tag, Facebook friends, invite to a friendly match, room code | Home | Friendly lobby | Yes (owner requirement) | Friends icon, avatars |
| 21 | Friendly lobby | Both players ready up; no rank or damage at stake | Friends, invite link | Battle | Yes | Panel, portraits |
| 22 | **Profile** | Level, XP, rank, stats, collection, achievements, linked accounts | Home, top bar | Linked accounts | Yes | Avatars, leaderboards icon |
| 23 | **Settings** | See section 3 | Top bar, Pause | Back | Yes | Settings icon, panel, tabs |
| 24 | Pause | In battle: resume, settings, leave (counts as a loss online) | Battle | Battle, Settings, Home | Yes | Pause icon |
| — | Ranked | Shown locked in Mode select | — | — | After launch | — |

## 3. Settings contents

Graphics quality (auto-detected, can be changed) · Music and effects volume · Haptics on/off · Control size ·
Left-handed layout · Language (English at launch) · Text size · Reduce screen shake · Link Google Play Games ·
Link Facebook · Privacy policy · Support contact · Delete account (Google Play requirement) · Credits and licences.

## 4. Decisions (approved 26 Nov 2026)

1. **Home layout:** big PLAY button bottom-right with the 3D robot centre stage.
2. **GDD "special ability" button:** Boost fills that slot (no per-robot ability for now; can be revisited).
3. **Friends** is its own button on Home.
4. **First Fight** is forced on first launch.
5. **Orientation:** landscape only, menus included.
