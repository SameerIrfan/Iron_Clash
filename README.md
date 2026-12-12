# IRON CLASH

**A robot-combat game for Android phones** (iOS later), made in Unity. Two players, or a crowd of bots, drive armoured
fighting robots around an industrial arena and try to wreck each other, then finish the fight with a timed **Final Blow**.
Between fights they repair, upgrade, paint and collect robots, weapons and parts.

This file is the only document in the project. It explains the idea, how the game should feel, what is built, what is wrong
right now, what still has to be done before release and what is planned for later, how the project is laid out, and how to
build and test it. The detailed rules, technical design, art direction, screen map and credits are the appendices at the end.

Last updated: 6 December 2026.

---

## Contents

1. [The idea](#1-the-idea)
2. [How the game should feel](#2-how-the-game-should-feel)
3. [Builds to play right now](#3-builds-to-play-right-now)
4. [Where everything is (folder map)](#4-where-everything-is-folder-map)
5. [What is built](#5-what-is-built)
6. [Phone test, 6 December 2026](#6-phone-test-6-december-2026)
7. [Known issues and what needs fixing](#7-known-issues-and-what-needs-fixing)
8. [What must be added before release](#8-what-must-be-added-before-release)
9. [What is left for later](#9-what-is-left-for-later)
10. [Decisions waiting on the owner](#10-decisions-waiting-on-the-owner)
11. [How to work on the project](#11-how-to-work-on-the-project)
- Appendix A: [Game rules in detail](#appendix-a-game-rules-in-detail)
- Appendix B: [Technical design](#appendix-b-technical-design)
- Appendix C: [Art direction](#appendix-c-art-direction)
- Appendix D: [Screen map](#appendix-d-screen-map)
- Appendix E: [The owner's art packs: what is used where](#appendix-e-the-owners-art-packs-what-is-used-where)
- Appendix F: [Pay-to-win audit](#appendix-f-pay-to-win-audit)
- Appendix G: [Sound and effect credits](#appendix-g-sound-and-effect-credits)
- Appendix H: [Developer handbook: every command](#appendix-h-developer-handbook-every-command)

---

## 1. The idea

IRON CLASH is a **one-against-one online robot-combat game** in the spirit of televised robot fighting: two home-built
machines in a steel-and-polycarbonate box, hazards that come up out of the floor, a crowd, and a finishing move.

- **Fights are short** (about 70 seconds, 3 minutes at most) and readable on a phone: a joystick to drive, a button for the
  robot's built-in weapon, one for its add-on weapons, one for boost.
- **Where you hit matters.** Hits on the sides do 20% more, hits from behind 50% more. Shields cover the front or the sides
  and rear. Good players drive round their opponent; this is the skill at the heart of the game.
- **Every robot is different:** 8 robots, each with its own base weapon built into the chassis (claws, lance, forks,
  hammer, wedge, ram, buzz saw), two add-on slots (5 add-on weapons, 2 shields), and every weapon has its own trait (Drain,
  Charge, Wall Slam...).
- **The Final Blow.** When a robot is knocked out, the winner gets one timed tap. The better the timing (Missed, Good,
  Excellent, Perfect), the more of the loser flies apart in a slow-motion film with its own finishing move per weapon. It
  never changes the result; it is the moment players remember and share.
- **Damage lasts.** Half of a fight's damage stays on the robot. Robots wear out by area (weapon mechanism, drive, power
  pack, armour), misbehave when worn, and go to the **workshop** for timed repairs. The starter robot always repairs free,
  so nobody is ever stuck.
- **A garage to care about:** upgrades, paint jobs, stickers, race numbers, victory poses, parts, saved loadouts, fusion
  of add-ons, a parts shop, a community market.
- **Reasons to come back:** daily rewards and missions, first win of the day, win streaks, levels, achievements, 12 named
  rival bot drivers, a daily challenge with an odd rule, and **Scrap Rumble**, a six-robot free-for-all.
- **Fair:** money will only ever buy time and looks, never power. A free player can earn everything that affects a fight
  (Appendix F).

The business model is free-to-play on Google Play: Special Cash (premium currency) shortens repairs and buys cosmetics;
coins come from playing.

**Words used in this file:** *GDD* is the owner's original game design document, and *the workflow document* is the
owner's production plan (*IRON CLASH — Production Workflow*); both live outside this project. *Phases* (0 to 12) and *gates*
(G1, G2...) are the production steps from that plan. *Corner* means the player's side in a fight: red is always the player,
blue the opponent. *Tier* is a rarity: Common, Uncommon, Rare, Epic (Mythic for add-ons).

---

## 2. How the game should feel

**Heavy, mechanical, loud and fair.** These are the tests for every change:

- **Like a live TV event, not an arcade.** Broadcast-style HUD (chrome frames, portraits, a timer plate), a countdown with an
  air horn, a crowd behind the glass, hazard sirens, a real arena box with kick plates, polycarbonate walls and spikes. The art
  direction is called **Industrial Street**: realistic, worn industrial machinery with street-art branding (graffiti logo on
  the floor, team colours, sparks and fire). See Appendix C.
- **Weighty robots.** Robots steer like tanks (they turn toward the stick, never reverse), have grip by drive type, and get
  knocked back by hits that read as impacts. Heavy robots are slow and hit hard; light ones are fast and fragile.
- **Every hit is felt.** Each weapon has its own hit effect, sound, camera shake, hold and phone vibration. Damage numbers,
  call-outs ("REAR HIT!", "WALL SLAM!", "DRAINED!") and badges tell the player what just happened and why.
- **Skill over luck.** Positioning (side and rear hits), timing (wind-ups, combos within a second, counters after a shield
  block), reading the hazards (they always warn for a full second). The simulation has no randomness: the same inputs always
  give the same fight, so online matches and replays are exact.
- **The Final Blow is the payoff.** Slow motion, a low circling camera, letterbox bars, a heartbeat, a freeze-frame on the hit,
  the wreck flying apart. It must stay smooth at 60 fps on a phone.
- **Damage you can see.** Paint chips to dark primer, scorch, grime, side plates thrown off below half and a quarter health,
  smoke and sparks from worn areas, jams and stalls that feel like the robot's fault, not lag.
- **Short sessions.** A match is about a minute; a session is about five matches. Nothing makes the player wait to play:
  the starter robot's repair is free and takes at most 2 minutes.
- **Readable on a small screen.** Big shapes, the player's robot always red, the opponent blue; text large enough to read in a
  hurry. The screen stays on while the game is open.
- **Friendly, never predatory.** No pay-to-win, no dark patterns, clear prices, achievements and missions that reward playing.

---

## 3. Builds to play right now

The project makes two Android APKs for testing with friends. Neither is for Google Play.

| APK (in `IronClash/Builds/Android/`) | Who it is for | What is different |
| --- | --- | --- |
| `IronClash-Friends.apk` | Friends testing the game on their own phones | Built like the store version: no "Development Build" mark, no on-screen error console, no development log, no test screens. A new player still starts with the First Fight and Bolt, but with **250,000 coins, 5,000 Special Cash, 2,000 Metal Scraps, 500 Power Cells, 500 Gear Components and 200 Weapon Cores**, so every robot, add-on, upgrade, paint job and part can be bought and tried. |
| `IronClash-Admin.apk` | The owner's own phone | The friends build plus: **every robot and add-on owned**, and a wallet that **refills itself** (any currency that drops below half of 10,000,000 coins, 1,000,000 Special Cash or 100,000 of each material is topped up again). Settings > Account > **Start over** gives a fresh new-player profile. Like the friends build, it can play other phones on the same Wi-Fi (section 3). |

**Install on a phone:** copy the APK to the phone (USB, Google Drive, a messaging app), open it and allow installs from that
app when Android asks. Or, with the phone on USB debugging:

```powershell
& "G:\Unity\6000.3.29f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe" install -r IronClash/Builds/Android/IronClash-Admin.apk
```

Both APKs use the same package name (`com.ironclash.game`) and are signed with Unity's debug key, so one replaces the other
and the profile on the phone is kept. Uninstalling removes the profile.

**What friends can do:** everything against bots (the First Fight, Quick Match against the 12 named rivals, Scrap Rumble,
Practice and the training dummy, the Daily Challenge, test drives, the whole garage, workshop, shop, market, rewards and
profile), and **fight each other on the same Wi-Fi** through the match server on this PC (below). Online play over the
internet needs real game servers, which do not exist yet (section 8).

### Playing together on the same Wi-Fi

The phones do not connect to each other directly: they all connect to the **match server**, a small program
(`DotNet/GameServer`) that runs on this PC and referees every fight, exactly as the real servers will.

1. **Connect the PC and every phone to the same Wi-Fi network** (not a guest network, which usually keeps devices apart). The
   PC may be on a network cable to the same router.
2. **Start the server on the PC**, from the `Iron_Clash` folder:

   ```powershell
   powershell -ExecutionPolicy Bypass -File Tools/start_lan_server.ps1
   ```

   It prints a line such as `On a phone on the same Wi-Fi: Play > Local match > 192.168.1.20`. That number is the address the
   phones type. Leave the window open while you play; Ctrl+C stops the server.
3. **The first time only,** Windows asks whether to let the server through the firewall: tick **Private networks** only and
   allow. (If Windows lists your Wi-Fi as a *Public* network, change it to *Private* in Windows Settings > Network, or the
   phones cannot reach the PC.)
4. **On each phone, choose how to meet:**
   - **Local match** (Play > Local match at the bottom of the mode screen): type the address and press Join. The first two
     players waiting are put in a fight together, each with their selected robot and add-ons, in a random arena.
   - **Friendly match with a room code** (Friends > Play with a friend): one player types the address and makes a room, then
     reads out the 6-character code; the other types the same address and the code. Both press Ready. Play again goes back to
     the same room, so the same two can keep fighting.
5. Play. A dropped connection (a phone locking, Wi-Fi blinking, the app closed and opened again) can rejoin within 15 seconds;
   longer loses the fight.

Good to know:
- Online fights pay no coins, leave no lasting damage and change no rank: they are for testing the multiplayer.
- To let one person try it alone, start the server with an AI that joins after 15 seconds:
  `powershell -ExecutionPolicy Bypass -File Tools/start_lan_server.ps1 -Bot 15`.
- More than two phones can play at once: they are paired two by two as they join.
- Every phone needs the friends or admin APK built on 6 Dec 2026 at 11:40 or later: earlier copies have no Local match
  button. Phones whose game rules differ from the server's (a different version) are turned away; give them the newest APK.
- The server has no encryption and no sign-in. Use it only on your own network: never forward its port (7777) on the router
  or open it to the internet.
- The server window shows who is waiting and each match's result, which helps when something goes wrong.

Rebuild both APKs (about 5 minutes each):

```powershell
& "G:\Unity\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidFriendsApk -logFile Tools/logs/build_friends.log
& "G:\Unity\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidAdminApk -logFile Tools/logs/build_admin.log
```

How the editions work: `BuildScript` adds the scripting define `IRONCLASH_PLAYTEST` (friends) or `IRONCLASH_PLAYTEST;IRONCLASH_ADMIN`
(admin) for that one build and removes it afterwards, so the store build never carries them. The code that reads them is
`IronClash/Assets/_Game/Code/Client/Flow/Edition.cs` (starting wallet and top-up) and `LocalPlayer.PrototypeGrantAll`
(everything owned). Other builds: `AndroidDevApk` (development build for automated tests, section 11), `AndroidRelease` (the
Google Play App Bundle), `WindowsDev` and `WindowsRelease` (the game on this PC, for automated tests and store screenshots).

---

## 4. Where everything is (folder map)

```
Iron_Clash/
├── README.md                 this file, the only document
├── IronClash/                THE UNITY PROJECT (open this folder in Unity 6000.3.29f1)
│   ├── Assets/
│   │   ├── _Game/
│   │   │   ├── Code/
│   │   │   │   ├── Client/       the game on the phone (C#, assembly IronClash.Client)
│   │   │   │   │   ├── Flow/         game flow, player profile and save, editions, tutorial, stats, tuning file
│   │   │   │   │   ├── UI/           menu kit (UiKit), screen router, every menu screen (UI/Screens), name tags, damage numbers
│   │   │   │   │   └── *.cs          battle: robots, camera, HUD, effects, Final Blow film, arenas, input, audio, autoplay
│   │   │   │   └── Editor/       Unity editor tools: builds (BuildScript), project setup, art importer, reports
│   │   │   ├── Art/              imported 3D models: Robots, Weapons, Shields, Arenas, Branding, AppIcon
│   │   │   ├── Resources/        everything loaded at run time: prefabs, UI and HUD art, audio, fonts, localisation (en.json),
│   │   │   │                     paint art, VFX sheets, shaders, legal texts (credits)
│   │   │   ├── Scenes/Main.unity the only scene; everything else is built from code
│   │   │   ├── Settings/         render pipeline settings for Low, Medium and High
│   │   │   └── Shaders/          robot wear-and-damage shader and others
│   │   └── (URP global settings)
│   ├── Packages/             Unity packages; Core is linked as a local package (com.ironclash.core)
│   ├── ProjectSettings/      Unity project settings (Android, quality, input)
│   └── Builds/               build output (not in git): the APKs land in Builds/Android
├── Core/                     SHARED GAME RULES (C#, no Unity): one copy used by the game, the server, tests and simulators
│   └── Runtime/
│       ├── Combat/               simulation (50 ticks a second), weapons, hit zones, shields, traits, combos, malfunctions,
│       │                         hazards, bots (BotBrain), Final Blow judge, Scrap Rumble, aim help, battle statistics
│       ├── Data/                 robots, weapons, add-ons, arenas, parts catalogue (GameData, Definitions)
│       ├── Economy/              wallet and transactions, shop prices, repairs, rewards, market, parts garage, tuning
│       ├── Progression/          upgrades, fusion, levels, achievements, missions, daily rewards, cosmetics, loadouts
│       ├── Matchmaking/          ratings, bot opponents, named rivals, daily challenge
│       ├── Net/                  online play: protocol, snapshots, match client (prediction, reconnection) and server
│       ├── Social/               player tags, friends, blocking, account links, room codes
│       ├── Analytics/            the closed list of analytics events
│       ├── Services/             interfaces for live services (accounts, friends) with local stand-ins
│       └── Numerics/             deterministic maths
├── DotNet/                   .NET PROGRAMS THAT USE Core OUTSIDE UNITY
│   ├── IronClash.Core/           builds Core as a .NET library
│   ├── Core.Tests/               313 automated tests of the rules
│   ├── GameServer/               the dedicated match server (development only)
│   ├── SoakTest/                 thousands of random bot matches looking for crashes and impossible states
│   ├── BalanceSim/               plays AI fights to measure balance; writes Docs/balance/
│   ├── EconomySim/               simulated players over 30 days; writes Docs/economy/
│   └── StatsReport/              turns playtest event files into a dashboard page
├── ArtSource/                SOURCES FOR ALL ART AND SOUND, AND THE SCRIPTS THAT MAKE THEM
│   ├── OwnerArtPacks/            the owner's art packs, exactly as supplied (never edited)
│   │   ├── Iron-Clash-Broadcast-Art-Pack/    HUD frames, arenas, store graphics, launcher icon art
│   │   └── Iron-Clash-Expansion-Pack/        robot and weapon model sheets, portraits, banners, menu kit, effects, supplement
│   ├── AppIcon/                  the current app icon masters (6 Dec 2026)
│   ├── blender/                  Blender scripts that build every robot, weapon, shield and arena piece
│   ├── tools/                    Python scripts: import the art packs, textures, paint art, store pictures, credits
│   ├── audio/                    sound and music build scripts; raw/ holds the downloaded recordings (not in git)
│   ├── vfx/sheets/               effect flipbook sheets (Unity Labs, CC0)
│   └── legal/                    licence texts and AudioCredits.md (read by the credits and audio scripts)
├── Docs/                     GENERATED REPORTS AND STORE MATERIAL (no hand-written documents)
│   ├── balance/                  balance and Scrap Rumble reports, win-rate matrices (from BalanceSim)
│   ├── economy/                  economy spreadsheet and repair simulation (from EconomySim)
│   ├── screen-flow/index.html    clickable picture of the screen map
│   └── store/                    Google Play icon, feature graphic, screenshots, store texts draft
└── Tools/                    HELPER SCRIPTS
    ├── play_check.py             checks the App Bundle against Google Play's technical rules
    ├── net_check.sh              plays a whole online match unattended (server and two clients)
    ├── economy/                  builds the economy spreadsheet
    └── logs/, shots/             output of builds and automated runs (not in git; safe to delete)
```

Where to look for a feature:

| You want | Look in |
| --- | --- |
| A fight rule or number (damage, reach, hazards, combos, rumble) | `Core/Runtime/Combat/`, numbers in `Core/Runtime/Data/GameData.cs` |
| What the bots do | `Core/Runtime/Combat/BotBrain.cs`, rivals in `Core/Runtime/Matchmaking/Rivals.cs` |
| Prices, rewards, repairs | `Core/Runtime/Economy/`, `Core/Runtime/Progression/` |
| A menu screen | `IronClash/Assets/_Game/Code/Client/UI/Screens/` (one class per screen, built from `UiKit`) |
| Any player-facing text | `IronClash/Assets/_Game/Resources/Localization/en.json` |
| The player's save, starting items | `Client/Flow/LocalPlayer.cs`, `Client/Flow/Edition.cs` |
| How a match is started and ended | `Client/Flow/GameFlow.cs`, `Client/PracticeSession.cs` |
| Battle HUD, call-outs, Final Blow bar | `Client/BattleHud.cs`, `Client/BattleOverlay.cs`, `Client/Hud.cs` |
| Final Blow film, finishing moves | `Client/Showdown.cs`, `Client/Finisher.cs` |
| Effects and sounds | `Client/Fx.cs`, `Client/WeaponFeel.cs`, `Client/GameAudio.cs` |
| Builds | `IronClash/Assets/_Game/Code/Editor/BuildScript.cs` |

---

## 5. What is built

Everything below runs on Windows and on Android phones (tested on a Galaxy S25 Ultra, section 6).

**Fighting**
- 8 robots: Bolt, Dart, Yard Dog (Common), Anvil, IronCrusher (Uncommon), Riveter, RoboRage (Rare), Bulwark (Epic).
- 7 base weapons, 5 add-on weapons, 2 shields, a trait for every weapon, hit zones (front, sides, rear), shields that break.
- Combos (+15% to +30%) and counters, wear and malfunctions by area (jams, stalls, power cuts), hazards (edge spikes, floor
  saws, flame vents) that always warn first, a 3-minute clock with a points decision, forfeits.
- The Final Blow: timing bar, slow-motion film, a finishing move per weapon, robots that break apart by rating, victory poses.
- Bots at three skills that play to the weapons' traits, built to the player's power; 12 named rivals with four fighting styles.
- Touch controls (floating joystick, movable buttons, aim help), keyboard and gamepad; vibration by hit strength.
- Two arenas (Scrap Yard, Furnace Pit) plus The Scrapheap for Scrap Rumble; graphics levels Low, Medium and High.

**Modes:** the First Fight (forced tutorial with a coach), Quick Match (against bots until servers exist), **Scrap Rumble**
(six robots, drop-ins every 12 s, pits open late, paid by place), Practice (pick opponent, arena, difficulty), the training
dummy, the Daily Challenge (six odd rules, one a day), test drives from the shop. Ranked is shown, locked. Online matches,
friendly rooms by code and reconnection work through the match server on the home network (friends, admin and
development builds; section 3).

**Garage and economy:** robots given and bought, upgrades, paint (16 colours, 3 finishes, 10 patterns, 20 stickers, race
numbers), victory poses, three saved loadouts per robot and Equip best, parts in four areas (take out, swap, fit), the
workshop with timed repairs by area and speed-ups, fusion of add-ons, the parts garage (new stock every 6 hours, a daily deal),
the community market (simulated sellers until the online market), an inventory with room upgrades, the shop with compare and
test drive, six currencies with duplicate-proof transactions.

**Keeping players:** daily login calendar and free spin, three daily missions, first win of the day, win streaks, levels with
rewards, 20 achievements with badges, rival bounties and rematches, battle statistics, the guided first steps after the
tutorial (repair, upgrade, paint, play).

**Menus:** every screen in Appendix D: Home, Mode select, Garage, Workshop, Inventory, Crafting, Parts, Parts garage, Market,
Shop, Daily rewards, Friends, Profile, Rivals, Settings (Game, Controls, Accessibility, Account, About), Pause, Results with
fight statistics. Text size setting, battery saver (30 fps in menus), 30/60 fps, quality levels, left-handed controls.

**Sound and look:** sound effects mixed from real recordings (Mixkit, Pixabay), three music pieces, the owner's art packs for
the HUD, menus, portraits, banners and icons, script-built 3D robots and arenas following the owner's model sheets, a
wear-and-damage shader, effect flipbooks, the owner's app icon (new art 6 Dec 2026).

**Behind the scenes:** a deterministic simulation shared by phone and server, a .NET match server with prediction, lag
compensation and reconnection, 313 automated tests, a soak test, balance and economy simulators, balance numbers that can
change without an update (`Tuning`), analytics events (kept on the device in development builds only), an autoplay mode that
plays and photographs the whole game unattended, a check of the release bundle against Google Play's rules.

---

## 6. Phone test, 6 December 2026

The first run on a real phone: Samsung Galaxy S25 Ultra (Android 17, 3120 × 1440), development build, High quality, with
the autoplay mode driving every screen and every mode (menu tour, Quick Match, Scrap Rumble, the First Fight and guided steps,
Daily Challenge, training dummy, test drive with the pause menu, Perfect Final Blow).

**Result:** every screen and mode works, with no errors in the log. Frame rate a steady 60 fps (16.7 ms a frame, the worst
1% of frames 17.5 ms) in duels and in six-robot rumbles; memory about 300 MB; about 31 °C on a charger.

**Fixed after the test:**
- An error for every primitive shape (phone builds strip the physics code, so Unity's `CreatePrimitive` failed): shapes are
  now built without colliders (`Greybox.Primitive`).
- Grey subtitles under screen titles were hard to read over busy backgrounds: text placed straight on a screen background
  now gets a dark outline.
- A call-out ("WEAPON FAILING") could still show through the FINAL BLOW and VICTORY banners: call-outs now clear at once
  when a banner comes up.
- Achievement messages covered cards, stats and buttons on most screens: they now show over the top bar.
- The screen now stays on while the game is open (menus too); the phone sleeps normally once the game is left.
- The new app icon from the owner is used.
- No menu button answered a real tap (the game had no EventSystem; automated runs press buttons from code, so they never
  noticed). Found by the owner on Name your robot team; fixed in `GameBootstrap`.

**Not yet checked on a phone** (section 7): a cheap phone, a 30-minute session for heat and battery, real people's thumbs
(aim help, combos, moved buttons, how the breakdowns feel), online play at real network latency.

---

## 7. Known issues and what needs fixing

None of these stops the game from being played; they are what to look at next.

**Phones**
- Small text: some labels are about 1.5 mm tall on a 6.9-inch phone. Settings > Accessibility has a text size up to 130%;
  consider a larger default on phones after friends have played.
- Six robots on screen use up to 274 draw calls (the budget, set for a cheap phone, is 120). Fine on a flagship; check a cheap
  phone and lower the rumble's cost if needed.
- Not yet tried: a cheap phone, the 30-minute heat test, how the Final Blow film feels at 60 fps in hand.

**Balance** (from the bot simulators; human play decides the final numbers)
- Scrap Rumble: the two robots that start win 13-14% instead of a fair 20%; Bulwark (1.42 of its share) and IronCrusher (1.32)
  are strong in a crowd, RoboRage (0.58) and Yard Dog (0.60) weak; eight-robot rumbles run out of time 39% of the time (the
  game uses six: 11%).
- Wrap Armour wins 38% of bot fights, below the 40-60% band.
- The power rating overrates shields: two shields have the highest rating but come last in bot fights, so a player with two
  shields meets a stronger bot in Quick Match. Recalibrate `PowerRating` against fight results.
- Anvil against Riveter is the hardest matchup at 25%.
- Wall Slam is rare in bot fights; watch it with players.

**Rough edges**
- Robot footprints are flat boxes: from the side, a tall robot over a low prong (Riveter) can show a 10-20 cm gap when touching.
- In Scrap Rumble the camera does not show a drop-in landing away from the player; there is no podium with the top three's
  poses and no kill feed.
- The battle HUD does not show shield state.
- Utility and defence slots from the original plan are not in the UI.

**To judge with players** (cannot be judged by bots or on a PC): aim help numbers (40° cone, 60% bend, 20° cap are first
guesses), combo call-out frequency and whether +15% is noticed, whether Drain is noticed, whether players can tell the rivals'
styles apart, whether jams and stalls read as damage rather than lag, moved buttons, Wall Slam frequency.

---

## 8. What must be added before release

| What | Why | Needs the owner |
| --- | --- | --- |
| Accounts and sign-in (Google Play Games, Facebook, guest) | Cloud saves, matchmaking, friends and purchases all need them | Unity Gaming Services (or another backend), Play Console, Facebook developer app |
| Server decides rewards, repairs and timers | Today the phone and its clock are trusted; an edited save or changed clock can cheat | Backend account |
| Encryption and sign-in on the match server | Must come before any server faces the internet | Hosting choice |
| Match server hosting and a real matchmaker | Real Quick Match, Ranked and every online mode; today Quick Match finds only bots | Hosting provider (for example Edgegap) and budget |
| Privacy policy, support address, data deletion | Google Play requires them; Settings > About shows "coming" | Two addresses, policy text |
| Upload key, permanent package name, approved store texts, store screenshots from a phone | Needed to publish; the package name `com.ironclash.game` is a placeholder and can never change after the first upload | Approval; keep the key safe |
| Crash reports | A crash on a player's phone is invisible today | Unity or Firebase account |
| Name filter word list | Names are checked for shape only | Word lists (several languages) |
| Leaving by closing the app | Avoids the loss until a server keeps score | Backend |
| Content rating (IARC questionnaire) | Required by Google Play; chat and purchases change the answers | Play Console |
| Remote Config for balance numbers; analytics with consent | Change numbers without updates; learn what players do | Accounts |
| Google Play Billing and the Special Cash shop | Income; check the pay-to-win rules again (Appendix F) | Billing account, prices |

---

## 9. What is left for later

Ordered by what would help most. Size: S up to a day, M a few days, L a week or two, XL a month or more.

1. **Friends and phones first:** watch friends play the friends build; fix what they trip over.
2. **More modes against bots** (no servers needed): Gauntlet (bots one after another with one repair, weekly score), Meltdown
   (eight robots, the floor closes in), King of the Hill, Push Out (no weapons, shove others off a platform), Circuit (a career
   ladder with stars), Best of three (the HUD already says ROUND 1), practice against any robot and a dummy that fights back.
3. **Online for real** once accounts and servers exist: Quick Match against people with bots filling slow queues, Tag Team 2v2
   and Team Brawl 3v3 (the simulation's teams are ready), parties of friends, friendly rooms in store builds, online Scrap
   Rumble (network snapshots and the server for more than two robots), replays and watching friends (a fight replays exactly
   from its inputs), an online market.
4. **Social:** lobby chat with Region, Club, Friends and Party tabs; quick chat in fights (fixed safe phrases); safety tools
   (filters, report, block, mute) required by Google Play for chat; moderation tools; clubs of up to 30 with weekly goals and
   club wars; player profiles with a robot showcase; sharing a Final Blow clip.
5. **Live operations:** seasons of about six weeks, a season pass (looks and convenience only), ranked leagues, tournaments,
   weekly missions, robot mastery, collections, welcome-back gifts, push reminders (off unless wanted), an events calendar,
   a news inbox, A/B tests.
6. **Content:** from 8 to 12 robots (then one a season), from 2 to 4 arenas (the electric floor is in the rules, unused), a
   second finishing move per weapon, robot abilities (the button now used by Boost), cosmetics that show in fights (horns,
   flags, underglow, trails), more music, a commentator, Boss Brawl (players together against a giant arena boss).
7. **Finish:** menu animations and button sounds everywhere, gamepad in menus, colour-blind corner colours, more languages
   (all text is in one table), faster loading, offline messages and retries, iOS.

---

## 10. Decisions waiting on the owner

- **Condition in battle:** a robot starts a fight at its current condition (as built), or at full health with condition only
  limiting which robots can play?
- **Base weapon for each robot:** confirm the mapping in Appendix A, section 4 (for example Bolt's glowing claws are Shock
  Claws, IronCrusher's ramp is a Flip Wedge).
- **Android backup:** the phone may copy the profile to the player's Google backup and bring back an old one later. Keep it?
- **Robot abilities, comeback energy, season pass contents and prices, ads or none, the age of players and what chat they get,
  which robots and arenas come next, the permanent package name.**

Already decided: art direction Industrial Street (25 Nov 2026); 50% of fight damage persists and the starter's free repair is
capped at 2 minutes (26 Nov 2026); each robot has a base weapon and up to two add-ons (25 Nov 2026); robot prices (2 Dec
2026); the first win of the day pays double (3 Dec 2026); the screen stays on while the game is open (6 Dec 2026).

---

## 11. How to work on the project

**Tools:** Unity 6000.3.29f1 with Android support (`G:\Unity\6000.3.29f1`), .NET 9 SDK, Python 3 with Pillow, Blender 5.2
(`D:\Blender`), Git with LFS. Run every command from the `Iron_Clash` folder.

**Open the game:** open `IronClash/` in Unity, load `Assets/_Game/Scenes/Main.unity`, press Play. Keyboard: WASD drive, J
attack, K add-on weapons, Shift boost, Space for the Final Blow tap.

**Before changing anything, and after:** run the tests (about 35 seconds):

```powershell
dotnet run --project DotNet/Core.Tests -- --noresult
```

**The rules for changes:**
- Fight rules live in `Core`, never in the Unity code, so the phone, the server and the tests agree. Anything in a fight must be
  deterministic: no `Random`, no frame time.
- Numbers players see go in `en.json`; numbers that tune the game go in `GameData`/`Tuning` so they can change without an update.
- The owner's art is used exactly as supplied; resizing for the store is the only change allowed.
- Sounds are mixed from the licensed recordings, credited in Appendix G; no synthesised stand-ins.
- Never open the development match server to the internet.

Every other command (builds, autoplay checks on PC and phone, the match server, balance and economy tools, the art and audio
pipelines, store pictures, playtest statistics) is in Appendix H.

---


## Appendix A: Game rules in detail

Every system with its numbers, as built. Numbers live in `Core/Runtime` (most in `GameData.cs`) and many can be changed by the tuning file.

Status: Phase 1 draft for owner sign-off (gate G1). Numbers are the tuned values in `Core/Runtime` as of 25 Nov 2026. Each section ends with how it is verified. Items marked **Decision** need the owner's call.

### 1. Match flow

| Rule | Value |
| --- | --- |
| Simulation rate | 50 ticks per second, server-authoritative |
| Countdown | 3 s |
| Fight timer | 180 s |
| Win by | Knockout (health reaches 0), or points when the timer ends, or the opponent leaves |
| Timeout points | 50% remaining health share + 35% share of damage dealt + 15% share of time spent pressing the opponent |
| Final Blow window | 3 s after a knockout; taps in the first 0.3 s are ignored |

The result is fixed at the knockout. The Final Blow only rates the finish (Missed, Good, Excellent, Perfect) and adds a bonus.
The finishing move is show only (`Finisher.cs`), done by the weapon that scored the knockout (the base weapon if none did), and every weapon has its own: Iron Rain (hammer), Grinder Finale (buzz saw), Thunder Break (claws), Full Pressure (rammer), Run Through (lance), Sky Toss (wedge), Dead Lift (forks), Inferno (flamethrower), Cut in Half (chainsaw), Shredder (spinning blade), Overload (shocker). Missed: a tap, nothing comes off. Good: plates, shields, two wheels. Excellent: all wheels, weapons and half the bodywork. Perfect: everything but a burnt-out hulk.

It plays as a short film (3 Dec 2026). From the knockout, behind the timing bar, the action drops to 0.3x slow motion (`Showdown.cs`): the loser reels, sparking and smoking, the winner rolls in with its weapon raised, the camera drops low and circles them, the arena darkens, black bars slide in, a drone and a quickening heartbeat play under ducked music. After the tap: a low tracking shot on the way in, time slowing to 0.1x (Perfect) to 0.24x (Good) into the hit, a freeze-frame of 0.1 to 0.22 s with a white flash, then the wreck flying apart in slow motion while the camera circles and pulls back, sound slowed and deepened throughout. The simulation keeps real time, so the timing bar and online matches are never slowed.
Verified by `SimulationTests` (countdown, timeout formula, draw, forfeit, Final Blow cannot change the winner, loser cannot trigger it).

### 2. Movement

Tank steering: the joystick sets a direction; the robot turns toward it and drives forward. Robots do not reverse.

- Turn rate = 2.2 + 0.12 x acceleration (radians per second).
- Speed scales with how closely the robot faces the joystick direction (35% minimum).
- Grip removes sideways slide: wheels 6, treads 9, hover 3.
- Boost: forward burst of 1.6 x top speed, costs 20 energy, 4 s cooldown.
- Knockback is a separate velocity that fades at 4 per second, so hits read as impacts.

### 3. Robots (MVP)

Each robot has a **base weapon** built into its chassis (as drawn in the owner's robot art) and **2 add-on slots**.
The roster follows the owner's expansion art pack.

| Robot | Archetype | Tier | Drive | Base weapon | Health | Speed (m/s) | Armour | Strength | Stability | Add-on capacity |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Bolt | Brawler | Common | Wheels | Shock Claws | 2,700 | 5.8 | 45 | 100 | 110 | Heavy |
| Dart | Striker | Common | Wheels | Spike Lance | 2,400 | 7.6 | 40 | 95 | 70 | Medium |
| Yard Dog | Trickster | Common | Wheels | Lifter Forks | 2,500 | 6.3 | 46 | 130 | 130 | Medium |
| Anvil | Juggernaut | Uncommon | Treads | Sledge Hammer | 2,950 | 4.4 | 52 | 150 | 160 | Heavy |
| IronCrusher | Vanguard | Uncommon | Wheels | Flip Wedge | 2,500 | 5.6 | 50 | 150 | 150 | Heavy |
| Riveter | Brawler | Rare | Treads | Piston Ram | 2,750 | 5.6 | 52 | 120 | 120 | Heavy |
| RoboRage | Ripper | Rare | Wheels | Buzz Saw | 2,750 | 6.4 | 48 | 110 | 110 | Medium |
| Bulwark | Juggernaut | Epic | Treads | Flip Wedge | 3,350 | 4.6 | 60 | 160 | 160 | Heavy |

Damage taken = raw damage x zone multiplier (section 4b), less any shield's share, then x 100 / (100 + armour).
Upgrades add 4% health, armour and strength per level (speed 1.5%, acceleration 2%, stability and energy 3%).
The base weapon is at the robot's own tier and levels with the robot.

**Footprints.** Each robot's shape on the floor is measured from its model (`RobotDef.Body`, and `RobotDef.Nose` for a
weapon that sits low at the front: claws, wedges, lance, saw, forks): one or two boxes that turn with it. Robots stop
where their footprints touch, so the models never pass into each other, and they meet the walls the same way. A robot
pinned against a wall cannot give way, so the one pushing it is stopped instead.

### 4. Weapons

#### Base weapons (Primary button; Common-tier numbers, +12% damage per tier)

**Reach** is measured from the front of the robot carrying the weapon (its footprint's front edge), so it is exactly
the distance the weapon's strike travels on screen past the nose: a hammer lands 0.45 m out, a saw or wedge is a contact
weapon. A target is hit if any part of its footprint lies inside the strike (reach and arc), so the robot being swung at
can back out or turn aside in the wind-up and the weapon visibly misses.

| Weapon | Robot | Damage | Rhythm | Reach past the front (m) | Arc | Trait |
| --- | --- | --- | --- | --- | --- | --- |
| Shock Claws | Bolt | 128 per hit | 0.15 s wind-up, 1.4 s cycle, 14 energy | 0.45 | 40° | **Drain:** each hit takes 20 energy from the target; the attacker gets two thirds |
| Spike Lance | Dart | 92 per hit | 0.12 s wind-up, 1.2 s cycle | 0.5 | 16° | Ignores 35% of armour. **Charge:** x0.9 from a standstill up to x1.5 driving straight in at full speed |
| Lifter Forks | Yard Dog | 70 per hit | 0.2 s wind-up, 1.5 s cycle | 0.1 | 40° | Knockback 8. **Unbalance:** the target turns at half speed for 2 s |
| Sledge Hammer | Anvil | 102 per hit | 0.45 s wind-up, 1.8 s cycle | 0.45 | 36° | Knockback 7. **Interrupt:** cancels the target's wind-up (its cooldown still runs) and stops a boost under way |
| Flip Wedge | IronCrusher, Bulwark | 64 per hit | 0.1 s wind-up, 1.6 s cycle | 0.08 | 70° | Knockback 9. **Expose:** for 1.5 s the target's next weapon hit lands as a rear hit (cutting and flames count as rear the whole time) |
| Piston Ram | Riveter | 58 per hit | 0.2 s wind-up, 1.6 s cycle | 0.5 | 30° | Knockback 8. **Wall Slam:** a target that meets a wall at 1.2 m/s or more within 0.9 s takes 25% of the hit again |
| Buzz Saw | RoboRage | 76 per second | Continuous, no energy | 0.08 | 30° | **Bite:** damage rises the longer it stays on the same robot, up to +40% after 1.5 s; any break starts over |

#### Add-on weapons (Secondary button)

An add-on weapon is a smaller, auxiliary version: **42% of the weapon's damage and effect strength**, and it costs
top speed by weight (Light 2%, Medium 4%, Heavy 6%). With two add-on weapons fitted, Secondary fires both.

| Weapon | Class | Full damage | Rhythm | Reach past the front (m) | Arc | Effect (full) |
| --- | --- | --- | --- | --- | --- | --- |
| Sledge Hammer | Heavy | 102 per hit | 0.45 s wind-up, 1.8 s cycle | 0.45 | 36° | Knockback 7. **Interrupt** (as the base hammer) |
| Flamethrower | Medium | 58 per second | 18 energy/s (regen 15/s) | 2.0 | 30° | Burn 10/s for 2 s; ignores 20% of armour |
| Chainsaw | Medium | 59 per second | No energy | 0.15 | 40° | Slows 30% (the only slowing weapon) |
| Electric Shocker | Light | 78 per hit | 0.15 s wind-up, 2.0 s cycle, 25 energy | 0.4 | 40° | Stun 1.0 s (the only stunning weapon) |
| Spinning Blade | Medium | 67 per second | No energy | 0.15 | 140° (the disc's front edge) | Repeated small knockback. **Gyro:** the carrier takes 40% less weapon knockback but turns 20% slower (not scaled down as an add-on) |

**Traits:** every weapon has one (`WeaponEffect`, strength in `WeaponDef.EffectStrength`, fixed parts in `SimConstants`).
Each one names itself with a call-out when it goes off (WALL SLAM!, DRAINED!, EXPOSED!, ...), gold when it is yours and
red when it is done to you, with its own effect and sound on top of the weapon's hit. The rule and its numbers show in
the garage (base weapon), the new-robot screen and the inventory detail, all read from the weapon data.

**Bots play to the traits** (`BotBrain.PlayTraits`; on 25% of decisions for Easy, 60% Normal, 90% Hard). Their own:
the ram comes at its target from the open side so hits drive it toward a wall, and boosts in when it is lined up; the
lance strikes as it arrives at speed, drives straight in when it has room for a run-up and boosts to add to the charge;
the hammer swings into a robot boosting at it; the saw stays on and pushes in while it bites; the claws press a target
they have drained dry; the blade's carrier takes knocks instead of dodging half the time. Anyone follows up: hits an
exposed robot with whatever is ready, and works round a lifted one. The opponent's: off the wall when a ram is near,
out of a charging lance's line, no boosting into a waiting hammer, and out of reach while exposed to a ready weapon.
Damage numbers above were retuned with the bots playing this way, again for footprint reach, and again once worn areas
started to malfunction (section 6b): robots 45-55% against the roster, add-ons 42-58%, fights about 70 s.

**Stuns:** after a stun ends the robot is immune to stuns for 1 s, so no weapon can stun-lock.

### 4b. Hit zones, shields and add-ons

**Hit zones.** Every hit is judged from the target's heading: **front** within 50° of its nose, **rear** within 40° of
straight behind, **sides** in between (ramming counts too). Damage taken by zone:

| Zone | Standard robots | Wedge robots (IronCrusher, Bulwark) |
| --- | --- | --- |
| Front | x1.0 | x0.9 |
| Sides | x1.2 | x1.2 |
| Rear | x1.5 | x1.5 |

Burn and arena hazards have no direction and ignore shields.

**Shields** (add-ons). A shield soaks its share of every hit on the zones it covers, until the damage it has soaked
reaches its health; then it breaks and falls off for the rest of the match.

| Shield | Class | Covers | Soaks | Breaks after | Speed |
| --- | --- | --- | --- | --- | --- |
| Front Shield | Medium | Front | 65% | 1,300 | -4% |
| Wrap Armour | Medium | Both sides and rear | 85% | 2,200 | -1% |

So a robot with a Front Shield hit from behind takes x1.5 damage with nothing soaked, while the same hit on its
shielded front does x1.0 with 65% soaked: about four times less.

**Add-on rules** (`GameData.ValidateAddOns`, checked by the server): at most 2; each within the robot's add-on capacity
(Light < Medium < Heavy); no add-on twice. Any mix is allowed: two weapons, two shields, or one of each.

**AI:** Normal and Hard bots sometimes go round to the target's side or rear (more often when it has a Front Shield).

Balance targets and results (`Docs/balance/balance-report.md`, 213,600 AI fights, Normal and Hard AI in an even rotation):
- Every add-on wins 45-57% against the others on the same robot (target 40-60%; no must-have).
- Average fight lasts 68 s (target 60-120 s); every fight ends by knockout.
- Roster win rates rise with tier but no tier is a guaranteed win: Common 45%, Uncommon 45-53%, Rare 52-56%, Epic 59% (before the December 2026 pass: 31-77%).
- Robots of the same tier beat each other 40-60% of the time; no pairing of any tiers is outside 25-75%.
- Damage lands 70% on fronts, 26% on sides and 4% on rears in AI play; human players should flank more.

**Known limits:** AI fights are close to damage races, so small number changes swing single matchups (Anvil against
Riveter stays the hardest at 25%). Human playtests in Phase 2 decide final numbers.

### 5. Arenas and hazards

| Arena | Hazards | Cycle (idle / warning / active) | Damage |
| --- | --- | --- | --- |
| Scrap Yard | Edge spikes all round (1.2 m band) | 4 s / 1 s / 1.5 s | 120 per second, pushes toward the centre |
| | Two floor-blade strips | 5 s / 1 s / 2 s, offset | 160 per second |
| Furnace Pit | Edge spikes | 4 s / 1 s / 1.5 s | 120 per second |
| | Four flame vents firing in turn | 5 s / 1 s / 2 s | 140 per second plus burn |

Hazard state depends only on fight time, so phone and server always agree. Every hazard warns for at least 1 s (`Hazards_always_warn_for_at_least_one_second`).

**Look (from the owner's arena pictures).** Each arena is assembled in game from the arena kit around this exact hazard layout, so the art always matches the rules:

| Arena | Based on | Perimeter and props | Light |
| --- | --- | --- | --- |
| Scrap Yard | Freight Night | Chain-link barriers with a red top rail and blue LED strip, stacked shipping containers, floodlight towers | Cool night light with blue fill |
| Furnace Pit | Foundry | Yellow-and-black hazard walls with red post lights, two glowing furnaces, floodlight towers | Warm light with orange furnace glow |

Both share a worn steel floor (5 m tiles), the logo painted at the centre and stands with the crowd from the pictures.
Hazards read the same everywhere: the striped floor flashes yellow during the 1 s warning and glows red while active.
Edge spikes rise from a ring of spike blocks, floor blades are saws that rise out of three pits per strip and spin, and
flame vents are grates that glow and pour fire. Championship Cage (the third picture) is a possible later arena.

### 6. Persistent damage and repair

| Condition | State | Effect |
| --- | --- | --- |
| 75% and above | Operational | |
| 50-74% | Damaged | |
| 25-49% | Heavily Damaged | |
| Below 25% | Critical | Cannot enter competitive matches |

A robot starts each competitive match at its current condition. Repair time follows the GDD bands (minor 1-3 min, moderate 5-10, severe 15-30, critical 30-60), timed by the server's clock. Cost = health missing x tier rate (Common 0.07 coins per health point, up to Mythic 0.40). Speed-ups: Special Cash (1 per 5 minutes left), or a rewarded ad (removes 15 minutes or a third of the time). One paid workshop slot at the start; the starter robot has its own free bay.

**Decision 1: how much fight damage persists.** In balanced fights the winner keeps only about 22% health and the loser is knocked out. If all of it persists (GDD as written), nearly every match sends a robot to the workshop as Critical. The economy model (`Docs/economy/IronClash-Economy-Model.xlsx`) shows:

| Design | Waiting per day | Matches on the free starter (of 15) | Income spent on repairs |
| --- | --- | --- | --- |
| 100% persists, starter free in 2 min (GDD) | 8 min | 11 | 50% |
| 100% persists, starter free in up to 10 min | 32 min | 11 | 52% |
| **50% persists, starter free in up to 10 min (recommended)** | **0 min** | **7** | **48%** |

Recommended: 50% of fight damage stays on the robot, and the starter's free repair takes up to 10 minutes. Robots still wear down over a session and need the workshop, but players are never stuck, and their collection matters.

**Repairs by area** (`AreaRepair`, 3 Dec 2026). The workshop repairs five areas separately: the body (the condition above) and
the four parts (section 6c). The player ticks the areas to fix; each shows its damage, price and time, and they are worked one
after another. A part's price is its wear x a rate for the robot's tier (Common 260 coins for a fully worn part, up to Mythic
1,480) x the area's share x (1 + 0.25 x the part's tier):

| Area | Price share | Time when fully worn |
| --- | --- | --- |
| Weapon mechanism | 1.4 (precision work) | 30 min |
| Power pack | 1.2 | 20 min |
| Drive | 1.0 | 15 min |
| Armour | 0.7 (bolt on new plates) | 8 min |

Every area takes at least 30 s. The starter robot is still repaired free, and its whole job stays within its 2-minute cap.

### 6b. Wear and malfunctions

Hits wear the area they land on (`Combat.Malfunctions`): a front hit wears the **weapon mechanism**, a side hit the **drive**, a
rear hit the **power pack**, and every hit wears the **armour** at 35% of that. Burns wear the power pack and arena hazards the
drive, at half rate. Wear = damage taken / maximum health x 0.9 (`wear.per_health`) x the part's wear rate. Half of a match's
wear stays on the part afterwards, like damage (section 6). Better parts wear more slowly (6% less per tier).

| Area | Damaged (40% worn) | Failing (75% worn) |
| --- | --- | --- |
| Weapon mechanism | Base weapon winds up 30% slower and reloads 12% slower | 60% slower wind-up, 30% slower reload; one strike in three jams (no hit); a held saw, flamer or blade cuts out for 0.4 s every 2.5 s |
| Drive | 10% slower; pulls to the side it was hit on | 20% slower, pulls harder; locks up for 0.45 s about every 3.5 s while moving |
| Power pack | Energy comes back 35% slower; boosting costs 25% more | Energy comes back 65% slower; cuts out for 0.55 s about every 4.5 s (no driving, no weapons) |
| Armour | 20% less armour | 45% less armour; knocked about 33% further |

The robot's breakdowns are worked out from the match tick, not luck the server and phone could disagree on, so online matches
and replays stay exact. In the fight: a callout when an area becomes damaged or failing and when it acts up (gold when it is the
opponent's, red when it is yours), badges under each health bar (amber damaged, blinking red failing, white while acting up),
smoke and sparks from the area, and its own sound. Bots aim for the sides more often once the opponent's drive or power pack is
damaged.

### 6c. Parts

Every robot has a part in each of the four areas (`PartCatalogue`). A new robot comes with its stock parts (no bonus). Parts
change stats only, never the model. A part can be taken out (it goes to the inventory, worn as it is) and another fitted from the
inventory; a robot with an empty area cannot fight. Parts fit by drive and weight, or by base weapon:

| Area | Families (what they fit) | Bonus per tier |
| --- | --- | --- |
| Weapon mechanism | Claw Coils (Shock Claws), Lance Spring (Spike Lance), Fork Rams (Lifter Forks), Hammer Actuator (Sledge Hammer), Wedge Hydraulics (Flip Wedge), Ram Piston (Piston Ram), Saw Spindle (Buzz Saw) | Base weapon damage and speed |
| Drive | Hub Motors (light wheeled), Heavy Hubs (heavy wheeled), Track Drive (treads), Sprint Gearbox (any wheels, Uncommon up) | Speed and acceleration |
| Power pack | Compact Cell Pack (light), Power Cell Bank (heavy), Capacitor Bank (any, Rare up) | Energy and its regeneration |
| Armour | Light Plating, Heavy Plating, Reactive Plating (treads, Rare up) | Armour and health |

Tiers run Common to Epic. Each part has a level (+10% of its bonus per level), its wear and the paint of the robot it came
from. Every screen that shows a part lists which robots it fits.

### 6d. Parts garage, community market and inventory

**Parts garage** (`PartsGarage`). Six items at a time (at least four parts, Common to Epic; the rest parts or Common and
Uncommon add-ons), new stock every 6 hours, the same for everyone. Once a UTC day, at an hour nobody knows in advance, a **deal of the day** appears for 4 hours: an Epic
part, a Rare or Epic add-on or a Rare-and-up robot at 45% off. Each item can be bought once.

**Community market** (`Market`). Players list parts, add-ons and robots for coins at 25% to 400% of what the item is worth
(value falls with wear: a fully worn part is worth 35% of a new one). Separate New and Used windows (used = has fought or is
worn, damaged parts included); filters for parts, add-ons and robots. Every listing shows its damage, level, tier, colour,
stats, which robots it fits, and the seller. The market keeps 10% of each sale; up to 8 listings for 72 hours, after which an
unsold item comes back. The starter, the robot in use, the last robot and anything fitted, locked or in the workshop cannot be
sold. Coins only: Special Cash never changes hands. Until the online market (Phase 5), other sellers are simulated
(`MarketStandIn`: new listings every 3 hours; the player's listings sell in about 4 hours at their value, longer when priced
higher).

**Inventory room** (`InventoryLimit`). 30 places for loose parts and add-ons not fitted to a robot (robots have their own bays).
Buying, winning or taking out an item needs a free place. Each upgrade adds 5 places for 10 Special Cash, 5 more each time, up
to 14 upgrades (100 places).
### 6e. Loadouts, equip best and the test drive

**Saved loadouts** (`Progression.Loadouts`, 5 Dec 2026). Each robot keeps three sets of add-ons, picked with the 1, 2 and 3
buttons under its slots in the garage. What the robot has fitted is always the set that is picked: changing an add-on changes
that set. A set starts empty, except that the first takes what an older save had fitted. Switching fits the set as it was saved;
an add-on sold, fused or on the market since is left out, and a message says how many. One add-on may be in several sets and on
several robots, since only one robot fights at a time.

**Equip best** fits the strongest add-ons the player owns by a rule they can predict: each kind already fitted stays, as the
strongest copy owned (highest tier, then level); an empty slot gets a weapon when the robot carries no add-on weapon, otherwise a
shield when it has none, otherwise another weapon. Only what the robot can carry, never two of a kind, and never a second shield
of its own choosing. It does not go by power rating. In bot fights between add-on sets of the same robot (5 Dec 2026; every pair against
a panel of five sets, both corners, eight seeds), the two shields together, which have the highest power rating on every robot,
came last of all pairs on six of the eight robots (20-29% won) while the best pair won 78-98%; and the best weapon changes
from robot to robot. So which kinds to carry stays the player's choice.

**Compare and test drive** (shop, Robots tab). Tapping a robot opens its details: its numbers new at level 1 beside the
selected robot's as it is (health, armour, speed, strength, stability, the heaviest add-on it carries, base weapon, highest
level, power of the robot alone), better in green and worse in red. **Test drive** plays a free Practice fight in it: level 1,
stock parts, the player's paint, and the add-ons Equip best would give it from what the player owns, against another robot of
its tier at Normal skill in a random arena. Nothing is recorded: no XP, coins, missions, wins, achievements' counts, lasting
damage or wear. The results offer Play again (the same test drive) and the shop.

### 6f. Battle statistics, aim help and practice helpers

**Battle statistics** (`Combat.BattleTally`, 5 Dec 2026). The fight keeps, for each robot, the damage it dealt with each weapon
(a Piston Ram's wall slam counts as the ram), by ramming and by the fire a flamethrower left burning; the damage it dealt to the
opponent's front, sides and rear; the damage it took on its own front, sides and rear, from fire and wall slams, and from the
arena; and what its shields soaked. It adds up exactly to the fight's damage dealt and taken (tested). The results' **Fight
stats** show it for the fight, and the Profile's **Battle stats** for every fight played against the AI. It changes nothing in
the fight and is not sent over the network: online fights wait for the server to keep the numbers.

**Aim help** (`Combat.AimHelp`, a setting, on by default on phones). While an attack button is held and the opponent is within
the longest weapon's reach plus 2 m: a stick pointing within 40 degrees of the opponent is turned 60% of the way towards them,
at most 20 degrees; with the stick let go, a robot already facing within 40 degrees turns to face them, edging forward at 12% of
its speed. It changes only the player's own stick before the command is sent, so it can do nothing a steady thumb could not,
and the server sees an ordinary command.

**Practice helpers**. Training against the dummy draws the base weapon's reach on the floor (from the robot's nose to the end
of its strike, across its arc; brighter while the dummy is in reach), the add-on weapons' longest reach as a blue edge, and the
dummy's hit zones as a ring: front grey (50 degrees each way), sides amber, rear red (40 degrees each way), from the same numbers
the fight uses.

**Battery saver**. The frame-rate setting has a third choice, 60 in fights and 30 in the menus, the default on phones.

### 6g. Combos, victory poses and moving the buttons

**Combos** (6 Dec 2026, in the shared simulation, so the server referees them). Three kinds of hit: the base weapon, an
add-on weapon, and a blow taken on one's own shield. A weapon hit landing within **1.0 s** of a hit of another kind is a
combo: it does **+15%** damage, each further link in an open chain another **+5%**, at most **+30%**; the chain ends when 1 s
passes without a link. A strike straight after one's shield took a blow (and not after the other weapon) is a **counter**.
A running weapon (chainsaw, buzz saw, flamer) only opens a combo when it starts cutting, not every moment it keeps cutting;
rams, wall slams and fire left burning are not part of combos, so robots with only their base weapon never combo and the
roster's balance is unchanged (bot fights, Docs/balance). With two add-on weapons bots make about 22 combos a minute
between them, so the call-out shows the player's two-hit combos at most once every 8 s; three links and more, and every
counter, always show, and the opponent's from three links. Effects: a gold flare (white for a counter), a camera kick, a
rising tone. The tally counts combos and the best chain (Fight stats). Numbers are tuning keys (`combo.window`,
`combo.bonus`, `combo.step`, `combo.max_bonus`). Online protocol version 10.

**Victory poses** (`Cosmetics.Poses`, the paint shop's Victory tab): salute (three flourishes of the base weapon), spin (two
turns on the spot), hop (two hops) and rear up (nose in the air, then a slam). The winner plays theirs for 2.4 s before the
results (a tap skips it) and then stands high on the screen above the results panel. Not after a forfeit or in training.
Poses cross the wire with the paint; each rival style has its own.

**Move the buttons** (Settings > Controls). The fight's attack, add-on and boost buttons can be dragged where the thumbs
rest; each place is saved as it is dropped, kept on screen and out of the joystick's side, and scales with the control
size. Reset puts them back.

### 6h. Scrap Rumble

Built 6 Dec 2026, against bots (Mode select ▸ Scrap Rumble). Our own name: "Royal Rumble" is a trademarked wrestling event.
Every robot for itself; the rules are in the shared simulation (`Combat.Rumble`, `RumbleRules`), so a rumble replays exactly
and a server could referee it. The simulation takes 3 to 8 robots; the game uses **six**: the player and five different
named rivals, each in one of their own robots built to the player's power (like Quick Match), at Quick Match's skill with
every other bot a step easier when that would be Hard.

**The Scrapheap**, the rumble's own arena: 28 × 28 m (the duel arenas are 20 × 20), two spinning-blade strips and two flame
vents on the diagonals, no robot ever starting or landing on a hazard.

**Drop-ins.** The player and the first rival start at the centre line. The other four come in one every **12 s** (0:12, 0:24,
0:36, 0:48), each at the free spot furthest from everyone and clear of hazards and pits, shown on the floor 3 s before it
lands. With one robot or none left in the arena, the next one comes within 3 s.

**Out.** A robot is out when destroyed or when it is driven over a pit. The pits open along every wall from **80 s** (never
sooner than 15 s after the last drop-in), after a 3 s flashing warning, and widen over 45 s to **6.8 m** in from each wall,
leaving a floor of 14.4 × 14.4 m with every hazard still on solid ground (wider pits ended rumbles no more often). A robot
going out is the knockout of the last robot that hurt it in the 6 s before (fire and wall slams count).

**Keeping it fair to the robots that started early** (without these the late arrivals won far more than their share):
- a knockout repairs its scorer by **50%** of its full health;
- each drop-in repairs every robot already fighting by **30%**;
- a robot unhurt for 3 s patches itself up by 1.5% a second, up to 80%, until the pits open;
- bots pick targets by distance, keep the one they have, and turn on whoever just hit them; they never gang up on the
  weakest (that made the starting pair lose most).

**The end.** The last robot in wins and strikes the Final Blow if it destroyed the last one; when the last one fell, there is
no Final Blow. At 3:30 the robots still in are placed by health left, then damage dealt. Places run from 1st to 6th in the
order robots went out. Once the player is out, the fight is watched for 3 s and then decided at once, so the results come
straight up.

**Rewards** (tuning keys `rumble.first_coins`, `second_coins`, `third_coins`, `other_coins`, `knockout_coins`): 1st **70** coins, 2nd 45, 3rd 30, 4th to 6th 15, plus **8** for each knockout (at
most 5 paid); never more than twice a Quick Match win against a bot, which also costs repairs. XP as Quick Match (30 for a
win, 15 otherwise). **No lasting damage**, no first-win doubling and no streak; daily missions count it. The profile keeps
rumbles played, won and knockouts apart from the duel record.

**In the fight:** the HUD's right-hand frame follows the opponent nearest the player (after the player is out, the robot doing
best); ROUND gives way to "N LEFT"; names and small health bars float over the other robots in their corner colours (red is
always the player, then blue, yellow, green, purple, cyan); damage numbers only for hits the player deals or takes;
call-outs for drop-ins, the player's knockouts, others going out and the floor giving way. A robot dropping in falls the last
9 m with dust, a shockwave and a thud; a destroyed one smokes and sinks away; one in a pit tips over the edge and falls.
**Results:** the place ("3rd of 6"), knockouts and a standings card of all six with their knockouts.

**Balance** (`DotNet/BalanceSim N --rumble`, Docs/balance/rumble-report.md, 1,200 bot rumbles of 3 to 8 robots): six-robot
rumbles last 166 s on average and 89% end by knockout. Still open (Backlog): the starting pair wins 13–14% against a fair 20%
and the last ones in a little more than their share; Bulwark (1.42 of its share) and IronCrusher (1.32) are strong and
RoboRage (0.58) and Yard Dog (0.60) weak in a crowd; eight-robot rumbles run out of time 39% of the time. The player always
starts, so for them the order matters least.

### 7. Upgrades

| Tier | Max level | Level 1 cost (coins) | Cost to max (coins) | Time to max for an engaged player |
| --- | --- | --- | --- | --- |
| Common | 5 | 400 | about 3,300 | about 5 days |
| Uncommon | 8 | 700 | about 13,900 | about 3 weeks |
| Rare | 12 | 1,200 | about 65,000 | about 3 months |
| Epic | 16 | 2,000 | about 276,000 | long-term goal |

Each level costs 25% more than the last. Upper half of each track also needs Gear Components; all levels need Metal Scraps.

### 8. Rewards and economy

| Source | Coins |
| --- | --- |
| Quick Match win / loss | 120 / 40 |
| Final Blow bonus | Good 10, Excellent 25, Perfect 50 |
| Bot backfill match | 60% of the above |
| Friendly Match | 20, first 5 per day only |
| Practice | 0 |
| Daily login, average | 100 |
| Daily free spin, average | 80 |
| First win of the day (Quick Match, Ranked, bot match) | The match's coins again, once a UTC day (owner's choice, 3 Dec 2026: keep double) |
| Wins in a row | 20 at three, 10 more for each win after, up to 100 (60% against a bot) |
| New level | 100 + 10 × the level and 1 Special Cash; every fifth level also 20 Metal Scraps, 2 Gear Components |
| Achievements, once each | Easy and medium: 100 to 400 coins and materials (Fuse two add-ons pays a Weapon Core). Hard: 25 to 50 Special Cash and a Rare weapon (an Epic part for level 20) |
| Rival bounty | 60 for the first win over each of the 12 named rivals (720 in all, once each) |
| Daily challenge | 150 coins and 2 Power Cells for the first win of the UTC day (`challenge.coins`, `challenge.power_cells`); the match itself pays nothing more |
| Daily missions | Easy 50 coins, medium 10 Metal Scraps, hard 100 coins; all three in a day 3 Power Cells |

**Achievements** (20): easy: finish the First Fight, win a match, send a robot to repair, paint a robot, fit a new part. Medium:
win 10, a Perfect Final Blow, win with 3 robots, level 5, fuse, sell 3 on the market, repair 10 areas, beat 4 different rivals
(300 coins, 15 Metal Scraps). Hard: win 50 (Rare Sledge Hammer), 10 Perfect Final Blows (Rare Flamethrower), 10 wins in a row
(Rare Shocker), level 20 (Epic Capacitor Bank), own every robot (Rare Spinning Blade), sell 25 on the market (Rare Chainsaw), beat
all 12 rivals (30 Special Cash, Rare Sledge Hammer). The profile shows bronze, silver and gold trophies.

Leaving a match early pays none of these. Achievements reached before 3 Dec 2026 stay unpaid. All amounts are in the tuning file
(`level.*`, `achievement.*`, `first_win.extra`, `streak.*`, `mission.*`, `rival.*`, `challenge.*`).

**Daily missions** (`DailyMissions`, 3 Dec 2026). Three a UTC day on the Daily Rewards screen, one of each level, picked from the
day and the player's seed so the server can give the same ones. Each is paid once, the moment a match finishes it (a message after
the results); finishing all three pays a bonus. Only Quick Match, Ranked and bot matches count, never Practice, Friendly, online test
matches or a match left early. Goals come from AI fights (a robot deals about 2,300 damage a match, 630 of it to the sides and 160 to
the rear):

| Level | One of |
| --- | --- |
| Easy | Play 3 matches; deal 5,000 damage; deal 1,000 damage to the sides |
| Medium | Win 2 matches; deal 300 damage from behind; win by knockout |
| Hard | Win with another robot you own (only with two or more); land a Perfect Final Blow; win with 40% health left |

An engaged player (3 sessions of 5 matches) earns about 1,560 coins a day from matches and daily rewards, spends about half on repairs
and saves about 740 for upgrades. The rewards above add about 370 a day (`EconomySim`, scenario G): 26% more coins in the first week,
16% after, so repairs take about 40% of the income instead of half. Level 9 on day 7, level 19 on day 30. Daily missions add about
100 coins a day more, besides the materials; an engaged player finishes 2.5 of the 3 a day (scenario H). Every transaction has a unique id, and applying the same id twice does nothing (`Same_transaction_never_pays_twice`).

### 9. Fusion (MVP)

Deterministic: two identical items plus materials give one item of the next tier. The confirm screen lists exactly what is consumed and produced. Equipped or locked items cannot be consumed. Chance-based fusion is post-launch and switchable by region.

### 10. Matchmaking

- Power rating from robot stats, condition, armour and weapon damage per second (a damaged robot rates lower).
- Skill rating: Elo (K = 32) for now; Glicko-2 before Ranked mode.
- Allowed gaps widen with waiting: skill 100 + 25 per second, power 10% + 2% per second.
- Same region first; any region after 12 s.
- Bot backfill after 20 s, built to the player's power (`BotOpponent`: another robot within one tier, as many add-ons, the level, add-on tier and condition that come closest). It fights Easy in the first two matches and after two losses in a row, Hard after three wins in a row, Normal otherwise. Labelled as a bot match: 60% rewards, no rank change.
- Leaving a match early is a loss: no coins, no XP, and the robot keeps the fight's damage.

### 10b. Named rivals

Every bot in a Quick Match is driven by one of twelve named rivals (`Matchmaking.Rivals`, 5 Dec 2026) instead of a plain "Bot
opponent". Each has a name, a paint job of their own (from the paint shop's lists), two robots they drive (every robot has three
drivers) and a way of fighting (`BotStyle`):

| Style | Drivers | How it fights |
| --- | --- | --- |
| All-rounder | Torque, Rivet Rosa, Smokestack | The plain bot: attacks, circles and backs off in turn |
| Rusher | Ironjaw, Grinder Gus, Hatchet Hal | Attacks more and longer, boosts in about twice as often, swings early, dodges less |
| Flanker | Sparky Mae, Nova Vex, Coil | Goes round to the sides and rear more often and wider, so more of its damage lands there |
| Counter-puncher | Brickwall, Volta, Dozer | Waits just out of reach while the opponent's weapon is ready (up to 1.1 s), then goes in for 1.6 s; takes an opening at once; dodges more and reacts a quarter sooner; stops waiting when behind |

The bot's skill (Easy, Normal, Hard) still comes from the player's record; the style only changes how it fights. Against the
plain bot on the same robots (Hard, 192 matches each, both ways round) the rusher wins 54%, the flanker 56%, the counter-puncher
43% and the plain bot itself 46% (`RivalTests`). The driver is picked from the bot robot's three, leaving out the last four met.
A rival who beats the player may come back for a rematch: 35% of the next Quick Matches until the player beats them
(`rival.rematch_chance`). The first win over each pays a bounty of 60 coins (`rival.bounty`). The versus intro shows the rival,
their style, the record against them (or the bounty on a first meeting) and a line they say; the fight shows their name over
the robot's; the results add the bounty. The profile's Rivals page lists all twelve with their robots, paint, record and bounty.
Practice fights and online matches have no rivals (the daily challenge has one, with no bounty).

### 10c. Daily challenge

One odd fight a UTC day, the same for everyone (`Matchmaking.DailyChallenge`, 5 Dec 2026), on the mode select screen beside
Quick Match; Home names the day's rule while its reward is still there. The day picks a rule, a rival, one of the rival's robots
and the arena. The player brings the selected robot; the rival's robot is built to the player's power (the same way as a Quick
Match bot, but always that robot, even a mirror match) and fights at Normal skill in the rival's style.

| Rule | What changes |
| --- | --- |
| Bare Metal | No add-ons on either robot |
| Heavy Hitters | Weapon hits knock robots twice as far |
| Hazard Storm | The arena's hazards come round twice as often (same warning and active time) |
| Overcharged | Energy comes back twice as fast |
| Glass Cannons | Every hit does half as much again |
| Sudden Death | Both robots start at half health; 90-second clock |

The rules go round in a shuffled order, every rule once in each six days, never the same two days running. The first win of the
day pays 150 coins and 2 Power Cells; it can be played again as often as wanted for nothing more. It counts as Practice for
everything else: no lasting damage, no match coins, no daily missions, no wins in a row or bot skill, no rival record; it does
earn a real match's XP (30 for a win, 15 for a loss). It adds up to 150 coins and 2 Power Cells a day.

### 11. Social

| Rule | Value |
| --- | --- |
| Player tag | Name#1234; name 3-16 letters, digits or underscores; not case-sensitive |
| Friend limit | 200; up to 50 pending outgoing requests |
| Request privacy | Everyone / Friends of friends (Facebook and Play Games links also count) / Nobody |
| Blocking | Ends friendship and pending requests both ways; blocked players see only "not allowed" |
| Account links | Google Play Games and Facebook; the last remaining sign-in cannot be unlinked |
| Link conflict | Player chooses which account's progress to keep; the other account keeps its other sign-ins |
| Room code | 6 characters with no I, O, 0 or 1; invites expire after 60 s |
| Friendly Match | No rank change, no persistent damage, 20 coins for the first 5 a day |

Verified by `SocialTests` (tags, room codes, friend graph, account linking, the Facebook import flow).

### 12. Decisions for the owner

1. ~~Persistent damage~~: decided on 26 Nov 2026: 50% of fight damage persists (`Persistence.Share` in Core). The starter's free repair stays capped at the GDD's 2 minutes (`Repair.StarterMaxSeconds`), also the owner's choice on 26 Nov 2026 over the 10-minute cap the economy model suggested.
2. ~~Art direction~~: decided on 25 Nov 2026: Industrial Street (realistic industrial machinery with street-art branding). See Appendix C.
3. **Condition in battle:** a robot starts at its current condition (GDD intent). The alternative is full health in battle, with condition only limiting availability.
4. ~~Loadouts~~: decided on 25 Nov 2026: each robot has a base weapon and up to 2 add-ons (weapon or shield); damage depends on where the robot is hit (section 4b).
5. **Base weapons per robot:** section 4 maps each robot's drawn weapon to a base weapon (for example Bolt's glowing claws are Shock Claws, IronCrusher's ramp is a Flip Wedge). Confirm or change.


---

## Appendix B: Technical design

Status: Phase 1 draft. Describes what is built and the plan for what is not.

### 1. Architecture

| Part | Technology | Status |
| --- | --- | --- |
| Shared game logic (`Core/`) | Plain C# 9, no engine references. Combat simulation, AI, rules, economy, social, netcode | Built, 300 tests |
| Unity client (`IronClash/`) | Unity 6.3 LTS, URP, Input System | Practice mode playable |
| Game server (`DotNet/GameServer`) | .NET console app hosting the same simulation over UDP, Docker on Edgegap | Development server built 2 Dec 2026; hosting, sign-in and encryption in Phase 5 |
| Backend | Unity Gaming Services: Authentication, Friends, Cloud Code (C#), Cloud Save, Economy, Remote Config | Interfaces and local stand-ins built; live in Phase 5 |
| Tools (`DotNet/`) | Balance simulator, economy simulator, test runner | Built |

The same `Core` source compiles into the client (as the Unity package `com.ironclash.core`), the server and the tools, so there is one copy of every rule.

### 2. Authority model

| Decided by the server | Predicted on the phone |
| --- | --- |
| Positions, damage, hazards, knockouts, match result, Final Blow rating | The player's own robot movement and weapon start-up, so controls feel instant |
| Robot loadout and condition (loaded from the backend, never from the phone) | Effects and sounds from predicted events |
| Coins, items, repairs, upgrades (Cloud Code only) | Nothing in the economy |

Phones send only input: joystick X and Y plus a button byte, 50 times a second.

### 3. Netcode

**Built (2 Dec 2026)** in `Core/Runtime/Net` (all five points below):

- `NetMatchServer` referees one match: inputs in, snapshots out, forfeits after 15 s of silence or a goodbye. `NetMatchClient`
  predicts, reconciles and builds the view the game shows. Neither knows about sockets; `IPacketLink` is the only seam.
- Transport is plain UDP (`UdpLink`) instead of LiteNetLib: every packet stands alone (12 ticks of inputs, whole state, events
  until acknowledged), so reliable channels are not needed. LiteNetLib or another transport can replace it behind `IPacketLink`.
  **Not encrypted and no sign-in**: development and local playtests only.
- Each input is for a numbered tick. Snapshots tell the client how early its inputs arrive, and its clock speeds up or skips a
  tick to keep them about two ticks early; after a hitch it catches up at once.
- The client always sees itself as robot 0. Its swings and boosts show at once; hits, shields and results wait for the server.
- Measured in tests (AI against AI): corrections average 0.4 to 1.5 cm from 50 to 200 ms ping; occasional corrections of about a
  metre come from being hit, which cannot be predicted. 7-8 KB/s down per player, snapshots under 500 bytes.
- Lag compensation: each input packet says how far in the past the opponent was on that player's screen, and the server judges
  weapon reach and hit zone against the opponent's position then, at most 150 ms back (`RewindSeconds`; a bigger claim is cut to
  it). Knockback, ramming, hazards and everything else use the present. An AI opponent and Practice are never rewound. Measured
  with AI players (agreement between the verdict and the attacker's screen, and hits where the target's own screen showed the
  attacker out of reach):

  | Ping | Agreement, off | Agreement, 150 ms | Target saw itself out of reach, off | Same, 150 ms |
  |---|---|---|---|---|
  | 50 ms | 89.6% | 96.8% | 15% | 14% |
  | 100 ms | 85.8% | 95.4% | 22% | 24% |
  | 150 ms | 83.7% | 91.0% | 24% | 33% |

  A longer rewind (250 ms) would agree 95-99% but costs the player being hit more; tune it after the phone playtests.
- `NetLobby` holds the waiting players: strangers are paired in order of arrival; private rooms pair two players who share a
  6-character code once both are Ready. A quiet (3 s) or leaving player frees the seat and the other's Ready is taken back. A
  rematch returns to the same code. Names from the network are shown only if they are valid player names.
- Reconnection, built: the server keeps a dropped player's seat for 15 s (the robot stands still), then the other wins by
  forfeit. Snapshots carry how long the other player has been silent, so both screens count down. While dropped the phone
  reopens its socket every second and when the app returns to the front, so a move between Wi-Fi and mobile data keeps the
  seat (the seat belongs to the token, not the address). The token is saved with the profile; if the app was closed, it goes
  straight back in on the next start. Coming back after the match is over gets `match_over`, never a new place in the queue.
  Anyone who learns a token could take that seat: to be closed by encryption and sign-in.
- Paint jobs cross the wire as indices into fixed lists (`Cosmetics`: colours, finishes, patterns, stickers) and a race number
  of up to three digits, so no player-made text or picture reaches another player.
- Protocol version 10 (combo state since 6 Dec 2026): phones and server must be from builds of the same version; an older one gets no answer.
- Players join from Play > Local match (`JoinScreen`), which only development builds show.
- Until the backend exists the server plays every robot at level 1 and full condition, and nothing is paid or damaged.

The plan:

1. The server runs `Simulation.Step` at 50 Hz with both players' latest inputs.
2. It sends snapshots at 20-25 Hz: tick, robot positions, velocities, headings, health, energy, timers, and events since the last snapshot.
3. The phone keeps its own sent inputs. On each snapshot it takes the server state for its own robot, replays its unacknowledged inputs with `Simulation.Step` (rollback and replay; `MatchState.Clone` exists for this, tested by `Cloned_state_replays_identically`), and blends any correction over about 100 ms.
4. The opponent is drawn about 100 ms in the past, interpolated between snapshots.
5. Hits are decided on the server's state. Lag compensation for melee reach is limited to 150 ms rewind.

The simulation uses floats, not fixed-point. That is acceptable because the server is the authority and phones only predict their own robot, then correct.

### 4. Match lifecycle and results

1. Matchmaker pairs tickets (or a bot) and allocates a server in the closest region.
2. Server loads both loadouts and conditions from Cloud Save.
3. Match runs; the server records inputs for replay and dispute checks.
4. Server signs the result (match id, winner, reason, damage, Final Blow rating) and posts it to Cloud Code.
5. Cloud Code applies condition loss, coins and XP as transactions keyed by match id, so a retry can never pay twice.

Reconnection: 15 s to rejoin while the robot stands still (built, section 3). Leaving counts as a loss with full damage (not yet: nothing is paid or damaged online). Repeat leavers get lower queue priority (not yet).

### 5. Threats and defences

| Threat | Defence |
| --- | --- |
| Modified app sends fake positions or damage | The server ignores everything except input; impossible input (stick outside the unit circle, button spam above tick rate) is clamped |
| Fake robot or upgrades | Loadouts come from Cloud Save, never from the phone (not yet: today's development server takes the phone's loadout, refuses items and tiers that do not exist, and plays every robot at level 1) |
| Edited save | The server's copy decides (not yet). The local copy is cut back to the rules on loading (`ProfileCheck`): impossible levels, conditions, items, repairs and balances go; possible but unearned ones pass |
| Replayed or duplicated results | Results are signed by the server and applied once per match id |
| Changing the phone clock to finish repairs | Repair timers use server time only (not yet: the local stand-in uses the phone's clock) |
| Purchase fraud | Receipts validated by Cloud Code with the Google Play Developer API; refunds reversed from the voided-purchases list |
| Modified clients in general | Play Integrity verdict checked at sign-in and before purchases |

### 6. Save data (per player, Cloud Save)

```
profile:    { playerId, tag, level, xp, requestPolicy, linkedProviders[] }
robots:     [ { instanceId, defId, level, condition, addOnIds[2], partIds[4], paint{...}, used, locked, isStarter,
                loadouts: [ { addOnIds[2] } ×3 ], activeLoadout } ]   (addOnIds is always the active loadout)
weapons:    [ { instanceId, defId, level, used, locked } ]
parts:      [ { instanceId, defId, level, wear, colour, used, locked } ]
inventory:  { upgrades }   (room = 30 + 5 per upgrade; only loose parts and add-ons not fitted take room)
market:     { myListings[], bought[], garageBought[], sales }   (server-side listings in Phase 5)
rivals:     { records: [ { id, wins, losses, draws, bountyPaid } ], recent[4], nemesis }
challenge:  { wonDay, wins }   (the day's challenge itself is computed from the date, so server and phones agree)
workshop:   { slots, jobs: [ { robotInstanceId, areas (bit mask: body, weapon, drive, power, armour), startUnix, durationSeconds, skippedSeconds, isStarter } ] }
wallet:     UGS Economy balances (coins, special cash, materials) + transaction log
stats:      { matches, wins, damageDealt, finalBlows{...}, friendlyRewardedToday, lastDailyClaimUnix }
```

Until then the profile is one JSON file on the device. It is written beside the old one and swapped in, with the last one kept
as `.bak`, so closing the app at any moment does not lose it. A file nobody can read is set aside as `.bad`, not written over.

### 7. Content data

Robots, weapons and arenas are defined in `Core/Runtime/Data/GameData.cs` and `Core/Runtime/Combat/Arena.cs` for the MVP. `Core/Runtime/Data/Tuning.cs` lists the numbers that can change without an app update and replaces them from a text; Remote Config will deliver that text (see Tuning). New robots and weapons still need an app update.

A robot's footprint (`RobotDef.Body`, `RobotDef.Nose`: half width, back and front in metres from its centre) is measured
from its model with the editor command `IronClash.EditorTools.ReachReport.Run`; a changed model needs its numbers
copied back into `GameData.cs`. `Combat.Hull` turns them into boxes for robot-to-robot and wall collisions and for weapon
reach (a weapon's `Range` counts from the robot's front). The client's weapon poses read the same numbers, so a weapon
at full stretch lands exactly at the reach the simulation uses (`RobotView.StrikeReach`).

Parts (`Core/Runtime/Data/Parts.cs`) are generated from families x tiers; each changes a robot's stats only. A match carries
the player's parts in `LoadoutSpec` (part ids, levels and wear, checked by the server: an unknown part or one that does not fit
refuses the match; an empty area takes the stock part). Wear and the breakdown timers travel in the state snapshot, and
breakdowns come from a hash of the tick, robot and area rather than the shared random stream, so prediction, rollback and
replays agree. The parts garage stock and its daily deal are computed from the clock (period and day), so the server and
every phone list the same items; the market's values and price band are in `Economy/Trading.cs` for Cloud Code to reuse.

### 8. Performance plan

- Robot models arrive with one material per paint zone. Before Phase 9 they move to one material and one 1024 px texture set per robot (paint zones in a mask texture), for draw calls within budget.
- Effects use the Particle System (not VFX Graph, which needs compute shaders) and share one live-particle budget of 300.
  Explosion, fire, flame and smoke play filmed flipbook sheets (Unity Labs, CC0; `Resources/Vfx`, sources in `ArtSource/vfx`);
  sparks, flashes, electric arcs and debris are drawn in code (`Fx`).
  Each weapon's hit and grind is its own mix of these (`Fx.WeaponHit`, `WeaponFeel`); at most two short point-light
  flashes at a time, none on Low.
- Weapon traits (`WeaponEffect`) are rules in the shared simulation, so the server referees them like damage. Their
  state (exposed, unbalanced and wall-slam timers per robot, the buzz saw's bite time per weapon) travels in every
  snapshot and is copied for prediction; protocol version 8. A trait going off is a `SimEventType.Trait` event (Weapon
  says which), which the client turns into a call-out, an effect and a sound. Bots play to the traits in
  `BotBrain.PlayTraits` (same deterministic random stream, so bot matches still replay exactly); `PlaysTraits = false`
  turns it off to measure what it is worth (`BotTraitTests`).
- Battle lettering (call-outs, damage numbers) is uGUI Text with one mesh effect, `BannerLettering`: a per-letter colour
  ramp, an eight-way outline and a shadow in a single pass (about 10 copies of each glyph quad; a few dozen glyphs at most).
- Slow motion (the Final Blow) is `Time.timeScale` for the picture only: the simulation steps on unscaled time, so the
  Final Blow timing and online matches keep the true clock. Sound pitch follows (`GameAudio.SlowMo`).
- Fights with more robots (6 Dec 2026): `MatchState.Robots` holds 2 to 8 robots, each with a `Team` (a duel is slot 0
  against slot 1). `Simulation.Step(state, inputs[])` takes one input per robot; the old two-input `Step` wraps it, and a
  duel steps and replays exactly as before (BalanceSim's duel report is unchanged). Robots act in slot order; strikes land
  on the nearest enemy in reach; damage remembers who dealt it (`LastHitBy`), so a knockout can be credited. Scrap Rumble's
  rules (`Combat.Rumble`, `RumbleRules`) run inside the step: drop-ins first, the eliminations and places after. The client
  (`PracticeSession`) draws any number of robots; `NameTags` floats names and health over them. The online protocol (10) and
  the match server still carry exactly two robots: a rumble is offline only for now.
- The `-autoplay` mode on the Windows and Android builds plays AI matches unattended, logs results and frame rate, and takes screenshots. It is the base for soak tests on phones. `-rumble` plays Scrap Rumbles and photographs the drop-ins, the crowd and the pits.

### Performance

Measured with `-autoplay -perf` on Windows, 2 December 2026, 1920 x 1080, two matches (Bolt v Anvil in Scrap Yard, Riveter v
Bulwark in Furnace Pit). Draws, triangles and particles are the same on a phone; frame times and memory are not, and have not
been measured on one. Worst frame of a match:

| | Budget | Low | Medium | High | Before (all levels) |
| --- | --- | --- | --- | --- | --- |
| Draw calls | 120 | 89 | 113 | 126 | about 1,040 (mean) |
| Triangles, shadows included | 150,000 | 68,000 | 87,000 | 136,000 | 141,000 (mean) |
| Live particles | 300 | 103 | 182 | 230 | 513 |

- **ZoneBaker.** The models have a material per paint zone, each a draw call. At match start the zones of a robot part are merged
  into one mesh whose vertices carry colour, shine, glow and wear (`_ZONES` in Robot.shader); the still arena becomes one mesh a
  side, the spikes one. Models are imported readable for this. Patterned body paint and the hulk of a wreck keep their materials.
- **Graphics levels** (`ProjectSetup.Graphics` makes the assets; `GameSettings.Apply` uses them):

| | Low | Medium | High |
| --- | --- | --- | --- |
| Shadows | Dark disc under each robot | Robots, hard, 1024 | Robots and arena, soft, 2048 |
| Edge smoothing | Off | 2x | 4x |
| Arena lights | Per vertex | Per pixel | Per pixel |
| 3D drawn at, at most | 720 lines | 900 | 1080 |
| Particles at most | 135 | 225 | 300 |
| Default frame rate | 30 | 60 | 60 |

- High is a little above the draw call budget; it is for strong phones, and the budgets are for the low-end one.
- **Detail levels.** Robots, add-on weapons and shields carry a second, lighter mesh (Appendix C, section 6). `DetailBuilder` joins it to the
  full one on import, ZoneBaker keeps both, and `RobotView.UpdateDetail` uses the light one when a metre is drawn smaller than 85
  lines: the whole fight on Low and Medium, the far side on High, never the Final Blow close-up or the menus. Unity's own
  mesh detail levels were tried and left out: they dropped whole small parts (the Flamethrower's tank). The arena is one
  distance away, so its walls and spike blocks were made lighter instead (1,244 to 640 triangles a wall, 256 to 104 a block).

#### On a phone (6 Dec 2026)

First runs on a real phone: Samsung Galaxy S25 Ultra (Android 17, 3120 x 1440), development build, High, `-autoplay -perf
-touchui`. Frame times leave out the frames in which the test saves a screenshot (each stalls about 70 ms at this size).

| | Duel (Bolt v RoboRage) | Scrap Rumble, six robots |
| --- | --- | --- |
| Mean frame | 17.2 ms (60 fps) | 16.7 ms (60 fps) |
| Worst 1% of frames | about 17.5 ms | 17.5 ms |
| Draw calls, worst | 145 | 274 |
| Triangles, worst | 138,000 | 204,000 |
| Memory, worst | 299 MB | 296 MB |

Six robots go well past the draw call budget, which is set for a cheap phone; a cheap phone and the 30-minute heat test are
still to do. Found and fixed on the phone:

- **Stripped colliders.** Release and phone builds strip unused engine code, physics included, so `GameObject.CreatePrimitive`
  logged an error for every primitive (its MeshCollider no longer exists). `Greybox.Primitive` builds them from the built-in
  meshes with no collider; use it, never `CreatePrimitive`, in game code.
- **Screen kept on.** `GameFlow.Init` sets `Screen.sleepTimeout = SleepTimeout.NeverSleep` for as long as the game is open,
  menus included (the owner's choice); Android lets the phone sleep again once the game is left or closed.
- **Text over pictures.** Text placed straight on a screen's background gets a dark outline (`UiKit.Label` for any parent in
  `UiKit.ScreenRoots`); grey subtitles were lost on busy backgrounds.
- **Autoplay screenshots** on Android are given relative to the app's folder (`AutoPlay.Capture`); an absolute path came out
  doubled and nothing was saved.

### Analytics

The events are a closed list in Core (`Analytics/GameEvents.cs`, `EventSchema`): an unknown event or field, or a value that is
not an id, a word or a number, is refused, so nothing personal can be recorded by mistake. The client's `Stats` writes them to
the device in development builds only. The live version replaces the file with the analytics service behind `EventLog`, and
needs the player's consent and the privacy policy and data safety form first. `EventStats` adds them up and `DotNet/StatsReport`
draws the page.

### Tuning (Remote Config)

`Tuning.Apply(text)` replaces built-in numbers: robot stats, weapons, shields, hazards, prices, upgrade, fusion and repair costs,
match rewards, the login calendar and the spin, the parts garage (`garage.refresh_hours`, `garage.deal_hours`,
`garage.deal_discount`), the market (`market.fee`, `market.max_listings`), inventory room (`inventory.base_slots`), wear
(`wear.per_health`) and the Special Cash per level (`level.special_cash`). Fight numbers stay within half to double the built-in value and amounts within a
quarter to four times; the spin's percents must add up to 100, because players are shown them as odds. A text with any mistake
changes nothing. Hazard timing, what each tier and upgrade level adds, and how long non-starter repairs take are not in the list.

Numbers that decide a fight make up `Tuning.Fingerprint`. It travels in the Hello, and the match server turns away a player whose
fingerprint differs, since their screen would predict a different fight. An app that lacks a key refuses the whole text, so
Remote Config needs one text per app version. Apply it at the start of a session, never during a match.

Development builds read `tuning.txt` from the device and the game server takes `--tuning`. The live version fetches the text
from Remote Config (account needed), and Cloud Code must use the same one for prices and rewards.

### Release builds and size

`BuildScript.AndroidRelease` makes the App Bundle for Google Play and `Tools/play_check.py` checks it: target API, 64-bit, 16 KB
memory pages, permissions (only INTERNET and VIBRATE), not debuggable, download size. Measured 2 Dec 2026: 58.4 MB download,
budget 150 MB. In a release build the local-match screen, Start over, the event file and `tuning.txt` are off, and a new
player starts with Bolt and two add-ons.

Android pictures are ASTC (menu backgrounds in 6x6 blocks): 32 MB in memory instead of 46, because ETC2 left every picture whose
sides are not multiples of 4 uncompressed. The development APK is 69 MB; it used to grow to 118 MB from holes that incremental
packaging left in the file, so the build now starts it anew.

The app icon is the owner's (new art 6 Dec 2026, adaptive layers on Android; masters in `ArtSource/AppIcon/2026-12-06`):
`ProjectSetup.SetupIcon`.

`BuildScript.AndroidTesterApk` makes `Builds/Android/IronClash-test.apk` to hand to friends: built like the store version (no
"Development Build" mark, no on-screen error console, no autoplay or test screens, a new player starts as players will) but as
an APK signed with Unity's debug key, so it installs straight from the file. The development APK is only for autoplay runs.

Open: the upload key, and whether Android's automatic backup should copy the profile to the
player's Google account (it does now, by default; the live accounts replace it).


---

## Appendix C: Art direction

Status: art direction chosen by the owner on 25 Nov 2026: **Industrial Street**, revised the same day (v2: more realism, a stadium arena, a sharper logo and HUD; v3: deeper colours, denser wear, a 3D crowd, a grimier arena, chrome-edged HUD). Every asset is generated by a script in `ArtSource/`; this document is the brief those scripts follow.

### 0. Target: the owner's concept art

On 25 Nov 2026 the owner supplied concept art and asked for the game to look like it. That image is now the target; everything below serves it.

Later the same day the owner supplied the broadcast art pack (`ArtSource/OwnerArtPacks/Iron-Clash-Broadcast-Art-Pack/`, concept at `concept/Iron-Clash-Broadcast-Concept.jpg`). Its art is used wherever it covers a need: the battle HUD already uses its frames. Appendix E lists what it covers and what is still to be supplied.

Recreated with our own scripted assets in `ArtSource/blender/style_reference.py` and `ArtSource/tools/hud_reference.py`. Output: `ArtSource/out/StyleReference/hud_reference.png`.

| Element | In the concept | Our asset |
| --- | --- | --- |
| Red robot | Long, low saw-bot, faceted armour, exposed wheels, flame graphics | RoboRage (`build_robot_roborage.py`) |
| Blue robot | Low wedge-bot, layered steel ramp, exposed wheels, blue LEDs | IronCrusher (`build_robot_ironcrusher.py`) |
| Logo | Graffiti IRON CLASH with a gold crown and a paint burst, sprayed on the floor | `make_logo_v2` with `crown()` in `graffiti.py` |
| Arena | Scuffed steel floor, red and blue painted lines, round saw pits in hazard frames, chevron barriers with red posts, railings, flames on one wall, a dark crowd and lighting rigs | `style_reference.py` |
| HUD | Hexagonal chrome portraits, names on dark plates, long green health bars, chrome timer with a round label | `hud_reference.py` |
| Camera | Elevated view from a corner across the arena diagonal, robots large in the foreground | `style_reference.py`; the in-game camera follows this framing |

The Industrial Street rules below still apply to all new assets.

### 1. Direction: Industrial Street

**Realistic industrial machinery, street-art branding.** Robots and arenas are grounded and mechanically believable: worn paint over steel, bare metal on edges, bolts, hydraulics, scuffed steel floor plates, hazard stripes, rigging. Graffiti, bold colours and energetic effects (sparks, fire, glow) give the game its own personality.

Reference renders: `ArtSource/out/StyleIndustrial/` (`arena.png` gameplay camera, `hero.png` close-up, `hud_mock.png` battle HUD). Regenerate with `blender -b --factory-startup -P ArtSource/blender/style_industrial.py -- --out .` then `python ArtSource/tools/hud_mock.py`.

| Layer | Grounded (realistic industrial) | Street (branding and energy) |
| --- | --- | --- |
| Robots | Glossy clear-coated paint that chips to bare steel on edges, panel seams, dents, grime in recesses, fine scratches, polished steel weapons | Team colour paint, hot-rod flame paint jobs, graffiti tags, team LED strips and underglow |
| Arena | A real robot-combat box: dark steel floor plates with seams, scuffs, oil stains, skid marks, scorch and debris; a steel kick plate along the floor; tall clear polycarbonate panels, scratched and clouded low down, in a bolted steel frame with braces behind; heavy corner columns; steel entry gates; saws rising from floor slots, chrome spikes along the walls; bright, even TV lighting | Giant sprayed IRON CLASH logo on the floor, team corner markings, LED strips in team colours, red-lit corner posts, a 3D crowd in team colours on tiered stands right behind the fence |
| Effects | Physically plausible sparks, volumetric flame jets, light haze, depth of field in close-ups | Bloom, bold colour, saturated fire |
| UI | Brushed-metal and chrome plates, bolted frames, hazard stripes | Clean bold letterforms for names and numbers, team colour on plates and portrait frames, graffiti logo |

#### Colour and wear rules learned from the style frames

- **Wear exposes dark primer, not silver.** Chipped patches show dark primer; only the sharpest edges and thin scratches show bright steel. Silver mixed into red paint averages to pink, so heavy silver wear destroys the red team read.
- **No large light-coloured graphics on top surfaces.** Flames and tags go on the sides and skirts. A big pale decal on a robot's top reads as a pale robot from the gameplay camera.
- **Soft sheen, not mirror gloss.** A mirror clear coat reflects the overhead light panels and washes the paint out. Use coat roughness around 0.3.
- **Tone mapping:** AgX with the Punchy look at -0.5 exposure keeps team colours saturated under stadium lighting. The in-game URP colour grading should target the same result.

#### Logo and lettering

- **Logo:** chiselled block letters with sharp mitred corners and arrowhead spikes, chrome fill on IRON and hot-metal fill on CLASH, a deep extrusion, a black, white and colour triple outline, light grunge, and an explosive magenta, cyan and yellow paint burst behind. The cog-and-lightning emblem tops it. Generated by `make_logo_v2` in `ArtSource/tools/graffiti.py`; the first version is kept as `logo_v1.png`.
- **UI lettering:** the same hand-built alphabet without spikes or grunge, in white with a dark outline, for names, timers and labels. The in-game body text will use an open-licence font.
- **Battle lettering:** call-outs and damage numbers echo the banners: slanted brush capitals (the open-licence font
  Bangers), a yellow-to-orange ramp for good news, warm white for plain hits, red for damage taken, steel blue for
  shield hits, all with a thick near-black outline and a drop shadow. A call-out sits on a bolted gunmetal plate with
  hazard-stripe ends over a magenta and cyan paint burst (`ArtSource/tools/make_callout_plate.py`).
- **Robot paint graphics:** hot-rod flames (`flames_blue.png`, `flames_red.png`) run from the nose backwards; tags and slashes for variety.

#### Originality rules

Robot combat as a genre (robots fighting in a hazard arena) is the inspiration. Nothing identifiable from any existing show or game is used:

- Robot silhouettes, weapon designs and names are our own (`ArtSource/blender/`).
- The IRON CLASH logo, its letterforms and the cog-and-lightning emblem are drawn from scratch by `ArtSource/tools/graffiti.py`. No fonts, logos or marks from anyone else.
- Arena layout, hazards (saw pits, edge spikes, flame jets) and presentation are designed for IRON CLASH's rules.
- No real show names, presenter likenesses, trophies or slogans anywhere in the game or store listing.

#### How the look reaches a phone

The style frames use Cycles path tracing. On the phone the same look comes from baked textures:

- Each robot's wear (edges, grime, scratches) is baked from the same procedural shader into one 1024 px texture set. Paint stays recolourable through a mask channel.
- Floors use tiling steel-plate textures plus a projected logo decal. Hazard stripes use one shared tiling texture.
- Lighting is baked into lightmaps. Only the two robots get real-time shadows.
- Bloom on sparks, fire and LEDs runs on Medium and High quality only. Low quality uses bright additive particles without bloom.

### 2. Shape language by archetype

Players must tell robot types apart by silhouette alone (GDD 2.1).

| Archetype | Silhouette | Proportions | Signature parts |
| --- | --- | --- | --- |
| Brawler | Balanced box, front-heavy | Footprint about 1.6 x 1.6 m, height about 1.0 m | Ram bumper, raised weapon ring, four wheels or short treads |
| Juggernaut | Wide and low, full-width ramp wedge | Footprint 2.3 m or more, height 0.9-1.1 m | Wedge across the whole front, bolted deck plates, rear engine block with stacks, treads |
| Striker | Narrow, long, forward-leaning | Footprint about 1.3 x 1.9 m, height under 0.8 m | Pointed nose, spoiler, big rear wheels |
| Ripper, Vanguard, Trickster | After launch | | |

Robot size always matches the simulation radius in `Core/Runtime/Data/GameData.cs` (footprint is about 2 x radius).

### 3. Colour

| Use | Colour | Rule |
| --- | --- | --- |
| Player corner | Blue `#1E6EFF` | The local player's robot paint, underglow, LED strips, HUD plate accent, portrait frame and corner markings |
| Opponent corner | Red `#E61E14` | Opponents always show red in battle, whatever their own paint, so the target is never ambiguous |
| Graffiti accents | Magenta `#FF2D95`, cyan `#21D4FD`, yellow `#FFCC00`, orange `#FF7A00` | Logo, tags, splatter and UI highlights. Never on hazards |
| Hazards | Yellow `#F2AD05` and black stripes | Lethal edges, saw pits, barrier caps. Warning flashes yellow, active turns red |
| VFX: fire | Orange to deep red | Flamethrower, flame jets, burn |
| VFX: electric | Cyan `#59D9FF` | Shocker, stun, electric zones |
| VFX: sparks | White core, orange tail | Every metal-on-metal hit |
| Health bars | Green above 60%, yellow above 30%, red below | Health reads by state, the same for both robots; team colour stays on the plates and frames around the bar |
| Weapon tier trim | Common hazard yellow, Uncommon white paint, Rare brushed steel with white lights, Epic black chrome with yellow lights | Add-on weapons only. Each tier also adds hardware (`TIER_1` to `TIER_3` in the model), so it reads by shape; never the rarity or corner colours. Built by `WeaponLook.cs`; check sheet `-autoplay -tiershot` |
| Rarity frames | Common grey, Uncommon green, Rare blue, Epic purple, Legendary orange, Mythic red | UI only, never on the robots |

Team colour must dominate each robot's top surfaces, because the gameplay camera mostly sees robots from above. Hazards differ by shape as well as colour, for colour-blind players.

### 4. Materials and paint zones

Each part belongs to one zone. Zones are material slots in previews and a vertex-colour mask in game (`PaintMask`: red channel = primary, green = secondary, blue = accent), so one shader recolours any robot.

| Zone | Default | Recolourable by players |
| --- | --- | --- |
| primary | Team colour, satin paint | Yes |
| secondary | Dark charcoal | Yes |
| accent | Bright metal trim (bolts, rings, bumpers) | Yes |
| metal | Bare steel (pistons, exhausts, spikes) | No |
| rubber | Tyres and treads | No |
| light | Headlights, small emissive | No |
| hazard | Yellow and black stripes | No |

### 5. Damage states (persistent damage made visible)

Driven by one shader value from the robot's condition, plus geometry changes:

| Condition | Look |
| --- | --- |
| Operational (75% and above) | Light wear only: chipped edges, fine scratches |
| Damaged (50-74%) | Scratches on edges, light scorch around weapon mounts |
| Heavily Damaged (25-49%) | Paint stripped in patches, scorch and grime, one side plate detached, sparks from sockets |
| Critical (below 25%) | Heavy wear, both plates gone, smoke from FX_Smoke sockets |

**Built (27 Nov 2026).** The shader is `IronClash/Robot` (`Assets/_Game/Shaders/Robot.shader`), applied on import to every
paint-zone material on robots, weapons, shields and the arena kit. It reads one tileable mask texture (`T_Wear`, made by
`ArtSource/tools/make_wear_textures.py`: chips, scratches, grime, scorch) projected from three sides in object space, so the
models need no UVs. `_Wear` is the everyday wear (robots 0.3, shields 0.4, arena kit 0.55); `_Damage` is set per robot from
health (which starts at the robot's condition), so the garage shows a robot's condition and the wear grows during a fight.
Chips show dark primer and only on paint (dark steel parts barely chip), scratches show bright steel, grime darkens and gathers
low, scorch spreads past 25% damage. Glow strips never wear and rubber only a little. Check sheet:
`IronClash.exe -autoplay -wearshot <robot id>`.

#### Paint jobs

Patterns, race numbers and stickers are drawn by the same shader (`_PAINTJOB`), under the wear, on the body paint only. Rules:

- The body stays red or blue. Patterns cover less than half of it and use only darker or stronger colours
  (`Cosmetics.ForPattern`); white, sand and yellow are for trim only.
- Numbers and stickers go on top, where the battle camera sees them, small and outlined in black. Their places are found
  from each model by `paint_layout.py`, clear of bolted-on parts, the base weapon and the add-on mounts.
- A pattern sticks to its part: a torn-off plate or wreck piece keeps its own piece of the picture.
- Check sheet: `IronClash.exe -autoplay -paintshot`.

**Side plates (27 Nov 2026).** Every robot has a bolt-on armour plate over each side's wheels (`Plate_L`, `Plate_R`,
made by `robot_kit.side_plates`: team colour with hazard stripes and bolts; Bulwark's are dark steel, Dart's cover its
rear deck). Below 50% health one plate is thrown off (either side) and lands in the arena; below 25% the other goes too.
Underneath stay the mount brackets with torn bolt stubs, and they spark every half second or so. Smoke comes from the
`FX_Smoke` sockets. A robot whose condition is already below the line shows up without the plate in the garage.

### 6. Budgets (from workflow Appendix B)

| Item | Budget | Current |
| --- | --- | --- |
| Robot with weapons, close-up detail | 10,000 triangles | Bolt body 4,920 + hammer 1,014; Anvil body 3,756 + blade 1,084 |
| Robot from far away | 4,000 triangles | Bodies 1,924 to 3,348; add-ons 464 to 820, shields 216 to 240 |
| Robot textures | One 1024 px set, ASTC | Not textured yet (materials only) |
| Visible arena | 80,000 triangles | Greybox |
| Draw calls in battle | 120 | Not measured yet |

The far-away robot is not a separate model: `robot_common.py` runs the same build again with `P.DISTANT` on (no small bevels,
fewer facets, the same parts and colours) and puts the meshes in the same FBX as `X_LOW`. Never add those by hand.

### 7. Modelling conventions

- 1 Blender unit = 1 metre, Z up. Robots face -Y in Blender; the exporter turns that into Unity +Z.
- Left and right are the robot's own sides: facing -Y, its left is +X.
- Everything a robot exports sits under one root empty named `RB_<Archetype>_<Name>`. The build fails if anything is outside it.
- Wheels and treads are separate objects so they can spin or scroll. Side plates are separate (`Plate_L`, `Plate_R`) so they can come off in damage states.
- Every part that moves on its own (the base weapon `WEAPON_Base`, an add-on's `MOVE`, a `SPIN_*` disc, wheels, plates) is a mesh
  directly under the root with its origin on its pivot or axle. Never a mesh under an empty: Unity imports those turned over
  (until 28 Nov 2026 every base weapon sat a metre under the floor in game because of this).
- Sockets are empties: `SOCKET_Primary`, `SOCKET_Secondary`, `SOCKET_Utility`, `FX_Smoke*`, `DECAL_Plate`. Weapons, effects and decals attach to them.
- Hard-surface parts only, from `ArtSource/blender/parts.py`. No faces, cloth or hand-sculpted detail; the crowd is silhouettes.

#### Weapons must reach (3 Dec 2026)

A weapon's strike in game has to land on a robot standing at its reach, so players see why it hit or missed:

- The base hammer swings down onto the robot in front of it; the Anvil's arm was lengthened so the head reaches past the
  robot's front. The swing stops when the head meets the target or comes down to 0.42 m off the floor, and never comes back
  through the robot's own body.
- Worn areas show it (section on parts in Appendix A, 6b): a failing area trails smoke and spits sparks from where it sits (the
  weapon at the front, the drive low on the side it pulls to, the power pack at the back); a jam smokes at the weapon, a stall
  scrapes sparks and dust, a power cut crackles. Parts change no model: their look is a painted plate with the area's icon.
- Jab weapons (claws, lance, ram, forks, add-on shocker) slide out on a rod or piston drawn behind them, so they never float
  free of the body.
- Add-on weapons sit on a bracket and clamp at the robot's front, pitched so their strike lands at the height of an
  average opponent; the flamethrower's nozzle is aimed at the target's centre.
- After changing a robot model, run `ReachReport` and photograph `-reachshot` and `-reachshot addons`: every weapon
  must touch the Riveter it faces, and no robot may pass into another.

### 7b. Menu robot in the background art

The Home and Garage screens show the player's robot standing in the owner's background paintings rather than in a 3D room:
on `Bg_garage` it stands on the painted turntable, on `Bg_title` on the arena floor in front of the cage. The camera copies
each painting's low eye level and scale (`Showcase.StageFor`: the ground point in the picture, a floor width there in
metres, the camera tilt), a soft contact shadow (`Resources/Shaders/ContactShadow.shader`) grounds the robot, and red and
blue rim lights match the painted corner lights. A new background with a floor needs one line in `StageFor`.

### 7c. The combat box (28 Nov 2026)

Both arenas wall the fight in the way real robot-combat arenas do (the genre, not any one show): 2 m wall modules
(`AK_ArenaWall`) of a 0.62 m steel kick plate under two polycarbonate panels in a steel frame, 4 m high; the camera
side uses `AK_ArenaWallLow` (one panel, 2 m) so it never hides a robot. Corner columns carry the corner colours:
red at the player's end, blue at the far end. An entry gate halfway along the west (red) and east (blue) walls. The
polycarbonate uses its own shader (`IronClash/Glass`): nearly clear, a Fresnel rim, a sharp highlight from the key
light and scuffs from the shared wear mask, heavier near the floor. Hazards: saws rise through slotted floor plates,
the edge spikes are chrome on bare steel blocks. Outside the box the venue dressing (containers, furnaces, stands,
light towers) follows the owner's pictures as before.

### 8. Review checklist (every asset)

- [ ] Silhouette identifies the archetype when it fills a quarter of the screen.
- [ ] Within its triangle and texture budget.
- [ ] Names, scale, pivot, sides and sockets follow section 7.
- [ ] Nothing pokes through another part (check the hero and front renders).
- [ ] Recolours correctly through the paint zones.
- [ ] Approved by the owner from the review sheet, and checked in game on the low-end phone.


---

## Appendix D: Screen map

Every screen in GDD section 18, plus the screens the rest of the GDD and the social requirements need, and how
each one is reached. **Status: approved by the owner on 26 Nov 2026** with the recommended choices (section 4).

Art comes from the owner's packs (`ArtSource/OwnerArtPacks/Iron-Clash-Broadcast-Art-Pack`, `ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack`).

**Built** (uGUI, `IronClash/Assets/_Game/Code/Client/UI/Screens`): every screen in the table below (Friendly lobby, Local match and Back to your match in friends, admin and development builds only).
Splash, the forced First Fight (a coach teaches driving, attacking, rear hits, hazards and the Final Blow), Name your
robot, Home, Mode select, Searching, Practice setup, Versus intro, Battle, Pause, Results, Garage (add-on picker,
upgrade, paint: trim, finish, pattern, stickers, race number, parts), Workshop, Inventory, Crafting, Parts garage, Market, Shop, Daily Rewards, Friends, Profile and
Settings. In battle the body stays the corner's red or blue so the two robots are always easy to tell apart. Quick Match fights a bot at the player's level until the game servers are live. Features that need the live
accounts, servers, billing or ads (friend requests, room codes, Facebook, real-money packs, rewarded ads) show greyed
out with the reason.
The player's profile is saved on the device (`Flow/LocalPlayer.cs`) until the live backend replaces it; for testing,
a new profile owns every robot and add-on (`LocalPlayer.PrototypeGrantAll`, to switch off before release; Settings > Account >
Start over in a test build gives the real new-player start).

### 1. The map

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

### 2. Screens

| # | Screen | Purpose | Reached from | Leads to | MVP | Pack art |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Splash | Logo while the game loads (target under 10 s cold start) | Launch | First Fight or Home | Yes | Floor graffiti logo, title background |
| 2 | First Fight | Scripted 90 s tutorial: move, attack, dodge a hazard, Final Blow | First launch only | Name your robot | Yes | Battle HUD set |
| 3 | Name your robot | Pick a player name (Name#1234 tag) and see your starter robot | After First Fight | Home, with the guided first steps | Yes | Panel, buttons, avatars |
| 4 | **Home** | Hub: big PLAY button, the current robot in 3D, every other screen one tap away | Everything returns here | All hub screens | Yes | Title background, menu icons, notification dot, challenge rule icon, primary button, currencies |
| 5 | Mode select | Quick Match, Daily Challenge (the day's rule, rival, arena, reward and time left), Scrap Rumble (what 1st and a knockout pay), Practice; Ranked shown locked; Local match (development builds only) | Home ▸ Play | Searching, Versus intro (challenge), Practice setup or Local match | Yes | Tabs, primary and disabled buttons, play and lock icons, challenge rule icon |
| 6 | Searching | Matchmaking with a cancel button and a time estimate | Mode select | Versus intro | Yes | Panel |
| 6b | Local match (friends, admin and development builds) | Type a match server's address, join, wait for an opponent, cancel | Mode select | Battle | Yes | Panel, tab as text field |
| 6c | Back to your match (friends, admin and development builds) | The app was closed during an online match: rejoins it, or says it is over | App start, on reaching Home | Battle or Home | Yes | Panel |
| 7 | Practice setup | Choose opponent robot, arena and AI difficulty, or a training dummy | Mode select | Battle | Yes | Selection pictures, arena plates |
| 8 | Versus intro | Both robots and names, red vs blue, 2–3 s while the arena loads; in the daily challenge its rule across the top, and TEST DRIVE on a test drive; against a bot, the named rival with their style, your record against them (or the bounty) and a line they say, and REMATCH when they come back; in Scrap Rumble the player against the line-up of five rivals with their robots and when each drops in | Searching, Mode select (Scrap Rumble, daily challenge), Practice setup, Friendly lobby, Shop (test drive) | Battle | Yes | Portraits, rival portrait, challenge rule icon, selection pictures |
| 9 | **Battle** | The fight (done: concept HUD, banners, controls). Training against the dummy shows the weapon's reach on the floor in front of the robot, brighter when it would land, and the dummy's hit zones as a ring (front grey, sides amber, rear red), with a key in the training panel | Versus intro | Results; Pause ▸ Settings / Quit | Yes | All battle art |
| 10 | **Results** | After the winner's victory pose (a tap skips it): victory or defeat, stats, coins and XP counting up with the first win's and the streak's extra, level-up with a card of what the level paid, win streak, condition, repair, Final Blow rating; on points, the breakdown of both scores; after a test drive, a note that nothing was recorded and Shop in place of Garage; Fight stats (against the AI): damage by weapon, by side dealt and taken, and what the shields soaked, combos and the best chain; after Scrap Rumble, the place ("3rd of 6"), knockouts and a standings card of all six | Battle | Play again, Workshop, Garage (Shop after a test drive), Home | Yes | Banners, results background, currencies |
| 11 | **Garage** | 3D robot to rotate and inspect; base weapon and 2 add-on slots; loadout 1, 2 or 3 (saved add-on sets) and Equip best; upgrade; paint; parts (the worst area's state); condition; switch robot; robots not owned shown dimmed with their price | Home, Results | Add-on picker, Upgrade, Paint, Workshop, Shop (a locked robot) | Yes | Garage background, selection pictures, rarity badges, add-on and shield pictures, trait icons, lock icon |
| 12 | Add-on picker | Choose a weapon or shield for a slot, with a live preview on the robot | Garage | Garage | Yes | Weapon inventory pictures |
| 13 | Upgrade | Robot level-up: cost, before/after stats | Garage, Inventory | Garage | Yes | Upgrade icon, currencies |
| 14 | Paint | Tabs: trim colour and finish, pattern and its colour, stickers in three places, race number, victory pose (salute, spin, hop, rear up; tapping one plays it) (cosmetic only, free). The robot leans back so its top shows, except on the Victory tab | Garage | Garage | Yes | Panel, tabs |
| 14b | Parts | The robot's four areas: the part in each, its wear and what the wear does in a fight; details, remove, swap (loose parts listed with what they fit) | Garage, Inventory | Parts garage, Market, Workshop | Yes | Workshop background, part plates with area icons, wear bars |
| 15 | **Workshop** | Every robot that needs work in a list to scroll: a chip per area (body, weapon mechanism, drive, power pack, armour) with its damage, price and time, tick the ones to repair; repair queue: time left, what is being worked on, cost, speed-up (special cash or ad) | Home, Garage, Results | Home | Yes | Workshop background, wrench, area, repair clock and speed-up icons |
| 16 | **Shop** | Tabs: Featured, Robots, Add-ons, Materials, Special Cash; robots cost coins; a robot's card opens its details: its numbers beside the selected robot's, buy, and a free test drive; a robot bought or given after the first match is shown on the New robot screen (Use it now / Later) | Home, top bar currencies, Garage (a locked robot), Results (after a test drive) | Purchase sheet, New robot, Versus intro (test drive) | Yes | Shop background, currencies, rarity |
| 17 | **Inventory** | Tabs: Robots, Parts, Add-ons, Materials; room used and the room upgrade (Special Cash); item detail (a part: open its robot, or sell it) | Home | Item detail ▸ Upgrade / Equip / Fuse | Yes | Workshop background, add-on and shield pictures, trait icons, part area icons, rarity, currencies |
| 18 | **Crafting** | Fusion: pick two items, see result, tier and odds before confirming | Home, Inventory | Reward pop-up | Yes (basic) | Workshop background, panel, rarity badges |
| 18b | **Parts garage** | Six items with new stock every 6 hours (countdown); the deal of the day when it is on, or when to come back; item detail and buy | Home, Parts | Item detail | Yes | Part plates, rarity badges, currencies |
| 18c | **Market** | Tabs: New, Used, Sell, My listings; filters for parts, add-ons and robots; item detail (damage, level, tier, colour, stats, fits, seller) and buy; sell with a price, the fee and what comes back; take back a listing | Home, Parts, Inventory | Item detail | Yes | Part plates, rarity badges, coins |
| 19 | **Daily Rewards** | 7-day login calendar, daily spin with odds shown, optional rewarded ad, today's three missions with progress, rewards and the time until new ones | Home (badge when ready) | Reward pop-up | Yes | Crew room background, currencies, panel |
| 20 | Friends | Friends list, requests, add by tag, Facebook friends, invite to a friendly match, room code | Home | Friendly lobby | Yes (owner requirement) | Crew room background, add friend and invite icons, avatars |
| 21 | Friendly lobby | Both players ready up; no rank or damage at stake | Friends, invite link | Battle | Yes | Crew room background, panel, portraits |
| 22 | **Profile** | Level, XP, rank, stats with the best winning streak, Battle stats (the Fight stats over every fight against the AI), collection, achievements with what each pays, linked accounts | Home, top bar | Linked accounts, Rivals | Yes | Crew room background, avatars, achievement badges |
| 22b | Rivals | The twelve named rivals: style, the two robots they drive, their paint, what they say, your record and the bounty; tap a card for how they fight; the one waiting for a rematch is marked | Profile | – | Yes | Crew room background, rival portraits, robot pictures |
| 23 | **Settings** | See section 3 | Top bar, Pause | Back | Yes | Settings icon, panel, tabs |
| 23b | Credits and licences | Music, sounds, font and engine credits and the licences they ask to show, in a list to scroll | Settings ▸ About | Back | Yes | Panel |
| 24 | Pause | In battle (button, Back, or the app was left): resume, settings, leave (a loss without coins or XP, the damage stays; free in Practice; not in the First Fight). Fights against bots stop, online ones run on | Battle | Battle, Settings, Home | Yes | Pause icon |
| — | Ranked | Shown locked in Mode select | — | — | After launch | — |

### 3. Settings contents

Graphics quality (auto-detected, can be changed) · 30, 60, or 60 in fights and 30 in the menus (the battery saver, the default
on phones) · Music and effects volume · Haptics on/off · Control size · Left-handed layout · Move the buttons (drag the attack, add-on and boost buttons where the thumbs rest; Reset) · Aim help (a light turn towards the
opponent while attacking; on by default on phones) · Language (English at launch) · Text size · Reduce screen shake · Link Google Play Games ·
Link Facebook · Privacy policy · Support contact · Delete account (Google Play requirement) · Credits and licences.

Five tabs: Game, Controls, Accessibility, Account, About (version, privacy policy, support, credits). The privacy policy and the
support address say they come with the store listing.

### 4. Decisions (approved 26 Nov 2026)

1. **Home layout:** big PLAY button bottom-right with the 3D robot centre stage.
2. **GDD "special ability" button:** Boost fills that slot (no per-robot ability for now; can be revisited).
3. **Friends** is its own button on Home.
4. **First Fight** is forced on first launch. After it, a card leads to a free repair, an upgrade, a paint job and the first
   match. Nothing in the card is forced: it can be closed, and it goes once a match has been played.
5. **Orientation:** landscape only, menus included.

A clickable picture of this map: `Docs/screen-flow/index.html`.


---

## Appendix E: The owner's art packs: what is used where

Two packs from the owner, imported into the Unity project by scripts that can be re-run whenever a pack changes:

```
python ArtSource/tools/import_broadcast_pack.py
python ArtSource/tools/import_expansion_pack.py
```

Both write to `IronClash/Assets/_Game/Resources/HUD/Pack/`. Pack files the game does not use yet stay in the pack
folders until the screens that use them are built.

### In the game now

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
| Shield pictures: Front Shield, Wrap Armour | Supplement | Wherever add-ons are shown: garage slots, add-on picker, inventory, shop, market. |
| Part area icons: weapon mechanism, drive, power pack, armour plating | Supplement | Part plates (Parts, Parts Garage, inventory) and the Workshop's per-area chips. |
| Menu icons: lock, notification dot, repair clock, speed up, add friend, invite | Supplement | Lock: robots not owned and Ranked. Dot: the "new" badge on Home. Clock: time left on a running repair. Speed up: the Workshop's "Finish now" button. Add friend and Invite: Friends. |
| Rival portraits, 12 | Supplement | Rivals page (greyed until met) and the versus intro beside the rival's robot. |
| Daily challenge rule icons, 6 | Supplement | Home hint, the mode select card and the versus banner. |
| Weapon trait icons, 8 | Supplement | Fight call-outs (Burning, Stunned and Slowed use the status icons), the base weapon line in the garage and new-robot screen, and inventory weapon cards. |
| Achievement badges, 20 | Supplement | Profile (greyed until earned) and the toast when one is earned. |
| Workshop / repair bay and crew room backgrounds | Supplement | Workshop: Workshop, Inventory, Crafting, Parts. Crew room: Daily Rewards, Friends, Profile, Rivals, Friendly match. |
| Primary and disabled buttons (9-slice) | Supplement | Primary: main actions (PLAY, Find a match, Upgrade, Repair and others). Disabled: every button that cannot be pressed. |

### Used next (no new art needed)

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

### Still needed

Nothing from the requested list: the supplement of 5 Dec 2026 covered all of it, and every piece is on screen (above).

Not used, on purpose:

- **Avatar frame** (`menus/avatar-frame`): it is a hexagon and the rival portraits are square, so the portraits get a plain
  dark rim instead. The player's own avatar keeps its frame.
- **Shield HUD icons** (intact and broken) were not requested in the end: the fight HUD does not show shield state yet.

### Not artwork, but also missing

- **Facebook and Google Play Games buttons:** do not draw these. Their brand rules require the official buttons and logos from Meta's and Google's brand resources. They get downloaded when those accounts are set up.
- **Sound:** music and sound effects.
- `hud-controls/guard.png` has no action in the game (there is no guard move). It stays unused unless a guard move is added.


### Supplemental delivery, 5 Dec 2026

All 62 requested PNGs, including the two optional buttons, came in the expansion pack
(`ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/Iron Clash Expansion/supplemental-assets-manifest.json` lists paths, sizes and resource names).
The expansion importer copies them to `Resources/UI`, and they are all used as drawn: see "In the game now".


---

## Appendix F: Pay-to-win audit

The rule (GDD principle 10, gate G7): a free player can earn every item that affects combat. Checked on 2 December 2026
against the code as it is. `DotNet/Core.Tests/PayToWinTests.cs` repeats the check on every test run, so a price or cost that
breaks the rule fails the tests.

**Result: passes, for what is built.** Real money can buy nothing that changes a fight, because billing does not exist yet and
Special Cash only shortens repairs. Purchases, ads and paid spins have to be checked again when they are added (last section).

### What changes a fight, and how a free player gets it

| Thing | How |
| --- | --- |
| Bolt, Chainsaw, Front Shield | Given at the start |
| Dart | Given after the first match |
| The other six robots | Shop, coins |
| Robot upgrades | Coins and materials; every material is sold for coins |
| Common add-ons | Shop, coins |
| Uncommon to Mythic add-ons | Fusion: two of the tier below, coins and Weapon Cores (sold for coins) |
| Repairs | Coins; the starter robot's are free |

Coins come from matches, the login calendar and the free daily spin. Paint changes nothing in a fight and is free.

### Robot prices

Approved by the owner on 2 December 2026. Set from the economy model's schedule (`Core/Runtime/Economy/ShopCatalogue.cs`).

| Tier | Price | Robots |
| --- | --- | --- |
| Common | 800 | Yard Dog (Bolt and Dart are given) |
| Uncommon | 1,500 | Anvil, IronCrusher |
| Rare | 3,500 | Riveter, RoboRage |
| Epic | 6,000 | Bulwark |

In the model (15 online matches a day, half won) a player can buy an Uncommon by day 2, a Rare by day 7 and an Epic by day 14
with a quarter of the coins left for upgrades. The whole roster costs 16,800 coins: 22 days if nothing else is bought, at the
690 coins a day left after repairs late in the month. The model's starter robot takes up to 10 minutes to repair; the game's takes
2, so real repair bills should be a little lower. Until the game servers are live, matches against bots pay 60%, so all of
this takes longer.

### How long the top takes

Everything bought with coins, materials included, at 690 coins a day:

| What | Coins | Days |
| --- | --- | --- |
| Common robot, fully upgraded | 6,583 | 10 |
| Uncommon robot | 18,689 | 27 |
| Rare robot | 72,851 | 106 |
| Epic robot | 290,017 | 420 |
| Add-on to Rare | about 7,000 | 10 |
| Add-on to Epic | about 19,000 | 28 |
| Add-on to Mythic | 110,600 to 120,200 | 160 to 174 |

These are upper limits: materials also come from the calendar and spins, and fused add-ons can start from discounted copies.
They are long, but the same for everyone. The player who plays most is ahead, not the one who pays; matchmaking's power band
keeps the two apart.

### To check again

- **Special Cash packs (billing).** Special Cash must stay out of upgrades, fusion, robots, add-ons and materials. If a pack ever
  includes coins or materials, the months above become a shortcut for sale, and this audit no longer passes as written.
- **Starter bundle.** Keep it cosmetic, or to things everyone has within the first week.
- **Premium spins.** The plan gives a guaranteed high-tier reward for Special Cash. If that reward is an add-on or material, it
  sells power by chance. Recommendation: cosmetics only.
- **Rewarded ads.** Double coins and shorter repairs speed up everyone who watches; capped at 10 a day in the plan.
- **Repair speed-ups.** Special Cash lets a payer bring a damaged robot back sooner. The free starter repair (2 minutes at most)
  means nobody is kept out of a match, but a payer can play their best robot more often.


---

## Appendix G: Sound and effect credits

The same list is kept as data in `ArtSource/legal/AudioCredits.md`, which the audio build and the in-game credits read. Keep the two in step.

Every sound effect in the game is mixed by `ArtSource/audio/build_audio.py` from these recordings. None is
shipped as downloaded. The three music pieces are new edits of the Pixabay tracks marked "music" below (the
Pixabay Content License allows modifying them and using them in a game; it forbids selling them on their own).

- **Mixkit**: Mixkit Sound Effects Free License (https://mixkit.co/license/#sfxFree). Commercial use including
  video games, no attribution required. The items may not be redistributed on their own.
- **Pixabay**: Pixabay Content License (https://pixabay.com/service/license-summary/). Commercial use, no
  attribution required. Credited by author anyway. "freesound_community" uploads are Freesound recordings.

| Recording | Source page | Used in |
| --- | --- | --- |
| mixkit-1004 | Mixkit #1004 "Critical alarm" | arena |
| mixkit-1122 | Mixkit #1122 "Metal click" | ui |
| mixkit-1341 | Mixkit #1341 "Intense long fire beam" | loops |
| mixkit-1343 | Mixkit #1343 "Fire explosion" | weapons |
| mixkit-1455 | Mixkit #1455 "Static electric crackles" | machines, weapons |
| mixkit-1458 | Mixkit #1458 "Steam swoosh" | machines, weapons |
| mixkit-1562 | Mixkit #1562 "Car explosion debris" | machines |
| mixkit-1647 | Mixkit #1647 "Basketball buzzer" | arena |
| mixkit-1687 | Mixkit #1687 "Dramatic metal explosion impact" | impacts, weapons |
| mixkit-1701 | Mixkit #1701 "Explosion and glass debris" | impacts, weapons |
| mixkit-1704 | Mixkit #1704 "Explosion hit" | machines |
| mixkit-1808 | Mixkit #1808 "Electric switch" | ui |
| mixkit-2097 | Mixkit #2097 "Ambient sports crowd sound" | arena, music |
| mixkit-2110 | Mixkit #2110 "Crowd yelling at stadium" | arena |
| mixkit-2585 | Mixkit #2585 "On or off light switch tap" | ui |
| mixkit-2599 | Mixkit #2599 "Heavy electric shockwave impact" | machines, weapons |
| mixkit-2603 | Mixkit #2603 "Electric welding and sparkles" | weapons |
| mixkit-2646 | Mixkit #2646 "Spinning electric machine" | machines |
| mixkit-2709 | Mixkit #2709 "Hydraulic bus door" | weapons |
| mixkit-2774 | Mixkit #2774 "Axe hits to a plate" | impacts, music, weapons |
| mixkit-2967 | Mixkit #2967 "Electric fence buzzing" | machines, weapons |
| mixkit-2980 | Mixkit #2980 "Factory metal hard hit" | impacts, machines, music, weapons |
| mixkit-2982 | Mixkit #2982 "Industrial ambience hits" | impacts |
| mixkit-2983 | Mixkit #2983 "Factory hit with echo" | impacts, music, weapons |
| mixkit-3139 | Mixkit #3139 "Warehouse metal hit" | impacts, weapons |
| mixkit-3158 | Mixkit #3158 "Thin metal plate drop" | impacts, weapons |
| mixkit-3178 | Mixkit #3178 "Industrial machine engine hum loop" | loops, weapons |
| mixkit-396 | Mixkit #396 "Messy metal objects falling" | impacts, machines, weapons |
| mixkit-462 | Mixkit #462 "Huge crowd cheering victory" | arena |
| mixkit-720 | Mixkit #720 "Truck horn" | arena |
| mixkit-783 | Mixkit #783 "Submarine metal impact" | impacts, weapons |
| mixkit-809 | Mixkit #809 "Metal Scrape" | impacts, weapons |
| mixkit-824 | Mixkit #824 "Welding and sparks" | machines, weapons |
| mixkit-825 | Mixkit #825 "Electric saw stops" | loops |
| mixkit-833 | Mixkit #833 "Metal hammer hit" | impacts, machines, weapons |
| mixkit-836 | Mixkit #836 "Hammer bounce in the forge" | impacts, machines |
| mixkit-849 | Mixkit #849 "Mechanical gas release alert" | machines |
| mixkit-918 | Mixkit #918 "Sport start bleeps" | arena |
| mixkit-999 | Mixkit #999 "Facility alarm sound" | arena |
| alec_koff-epic-cyber-rock-industrial-metal-493403 | Pixabay, author alec_koff, epic-cyber-rock-industrial-metal-493403 | music |
| alexgrohl-motivation-epic-rock-111444 | Pixabay, author alexgrohl, motivation-epic-rock-111444 | music |
| ikoliks_aj-football-soccer-stadium-background-music-391976 | Pixabay, author ikoliks_aj, football-soccer-stadium-background-music-391976 | music |
| mrclaps-industrial-487142 | Pixabay, author mrclaps, industrial-487142 | music |
| vasilyatsevich-icebreaker-cyberpunk-action-trailer-video-game-330421 | Pixabay, author vasilyatsevich, icebreaker-cyberpunk-action-trailer-video-game-330421 | music |
| arunangshubanerjee-live-football-match-stadium-crowd-cheering-563439 | Pixabay, author arunangshubanerjee, live-football-match-stadium-crowd-cheering-563439 | arena |
| bubba4827-chainsaw-cutting-long-414979 | Pixabay, author bubba4827, chainsaw-cutting-long-414979 | loops, weapons |
| floraphonic-rubber-tire-screech-7-202580 | Pixabay, author floraphonic, rubber-tire-screech-7-202580 | machines |
| freesound_community-angle-grinder-on-metal-66005 | Pixabay, author freesound_community, angle-grinder-on-metal-66005 | loops, weapons |
| freesound_community-blast-flamethrower-cooldown-7142 | Pixabay, author freesound_community, blast-flamethrower-cooldown-7142 | weapons |
| freesound_community-circular-saw-1-25584 | Pixabay, author freesound_community, circular-saw-1-25584 | loops |
| freesound_community-driving-sounds-of-remoted-controlled-toy-car-29656 | Pixabay, author freesound_community, driving-sounds-of-remoted-controlled-toy-car-29656 | machines |
| freesound_community-electric-motor-whir-77588 | Pixabay, author freesound_community, electric-motor-whir-77588 | loops |
| freesound_community-electric-sparks-6130 | Pixabay, author freesound_community, electric-sparks-6130 | machines, weapons |
| freesound_community-electricity-sparks-long-64783 | Pixabay, author freesound_community, electricity-sparks-long-64783 | weapons |
| freesound_community-flamethrower_weapon_long_bursts-70680 | Pixabay, author freesound_community, flamethrower_weapon_long_bursts-70680 | loops |
| freesound_community-hydraulics-87154 | Pixabay, author freesound_community, hydraulics-87154 | machines, weapons |
| freesound_community-metal-crash-44156 | Pixabay, author freesound_community, metal-crash-44156 | impacts, weapons |
| freesound_community-metal-hammer-on-metal-62676 | Pixabay, author freesound_community, metal-hammer-on-metal-62676 | impacts |
| freesound_community-metal-mallet-hits-cement-ground-muffled-ring-31850 | Pixabay, author freesound_community, metal-mallet-hits-cement-ground-muffled-ring-31850 | impacts, weapons |
| freesound_community-pneumatic-71078 | Pixabay, author freesound_community, pneumatic-71078 | weapons |
| freesound_community-release_air_pffft-90813 | Pixabay, author freesound_community, release_air_pffft-90813 | machines, weapons |
| freesound_community-robotic-arm-75154 | Pixabay, author freesound_community, robotic-arm-75154 | weapons |
| freesound_community-servo-motor-103644 | Pixabay, author freesound_community, servo-motor-103644 | weapons |
| fronbondi_skegs-foley-grinding-metal-with-an-angle-grinder-sound-effect-9946 | Pixabay, author fronbondi_skegs, foley-grinding-metal-with-an-angle-grinder-sound-effect-9946 | machines, weapons |
| kai_audio-metal-scrape-478042 | Pixabay, author kai_audio, metal-scrape-478042 | impacts, weapons |
| nematoki-knocking-empty-metal-tank-with-echo-520705 | Pixabay, author nematoki, knocking-empty-metal-tank-with-echo-520705 | impacts, weapons |
| soumages-iron-smash-with-debris-351841 | Pixabay, author soumages, iron-smash-with-debris-351841 | impacts, music, weapons |
| soundeffectsparty-compressed-air-gun-burst-504173 | Pixabay, author soundeffectsparty, compressed-air-gun-burst-504173 | machines, music, weapons |
| soundreality-air-horn-186076 | Pixabay, author soundreality, air-horn-186076 | arena |
| soundreality-crowd-noise-375725 | Pixabay, author soundreality, crowd-noise-375725 | arena |
| spinopel-impact-on-metal-411695 | Pixabay, author spinopel, impact-on-metal-411695 | impacts, machines, music, weapons |
| storegraphic-crowd-cheers-314919 | Pixabay, author storegraphic, crowd-cheers-314919 | arena |
| tanweraman-debris-on-metal-hq-275769 | Pixabay, author tanweraman, debris-on-metal-hq-275769 | impacts, weapons |
| u_3rdmeaw7un-tank-track-ratteling-197409 | Pixabay, author u_3rdmeaw7un, tank-track-ratteling-197409 | loops |
| universfield-crowd-disappointment-reaction-352718 | Pixabay, author universfield, crowd-disappointment-reaction-352718 | arena |
| universfield-crowd-shocked-reaction-352766 | Pixabay, author universfield, crowd-shocked-reaction-352766 | arena |
| universfield-hammer-steel-impact-454390 | Pixabay, author universfield, hammer-steel-impact-454390 | impacts, weapons |
| universfield-metal-hit-153323 | Pixabay, author universfield, metal-hit-153323 | impacts, weapons |

### Effect flipbooks

Downloaded 3 Dec 2026 from Unity Labs' "Free VFX image sequences and flipbooks"
(https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks), released under CC0 1.0 by Unity Technologies.
Credited in the game anyway (Resources/Legal/Credits.txt).

| Download (unity3d.com/files/labs/downloads/vfx/assets01/...) | Sheet | In the game | Used for |
| --- | --- | --- | --- |
| Explosion02/Explosion02-flipbooks.zip | Explosion02_5x5.tga, 1024 px, 25 frames | Resources/Vfx/Vfx_Explosion_5x5.png | Explosions, robots blowing apart (alpha) |
| FireBall01/FireBall01-flipbooks.zip | FireBall01_8x8.tga, 1024 px, 64 frames | Resources/Vfx/Vfx_Fireball_8x8.png | Flamethrower, fireballs (additive) |
| Flame03/Flame03-flipbooks.zip | Flame03_16x4.tga, 1024 × 512 px, 64 frames | Resources/Vfx/Vfx_Flame_16x4.png | Flame vents (additive) |
| WispySmoke01/WispySmoke01-flipbooks.zip | WispySmoke01_8x8.tga, 1024 px, 64 frames | Resources/Vfx/Vfx_Smoke_8x8.png | Smoke from damaged robots, dust (alpha, tinted) |

`ArtSource/vfx/sheets/` has the TGA sheets as unpacked; the game's PNGs
are the same images. Sparks, hit flashes and lightning arcs are drawn in code (Client/Fx.cs).


---

## Appendix H: Developer handbook: every command

### Everyday commands (run from the repository root)

Run the game-logic tests (313 tests, about 35 seconds):

```powershell
dotnet run --project DotNet/Core.Tests -- --noresult
```

Soak test: random bot matches looking for crashes, invalid numbers, robots outside the arena or inside each other, stuck matches and results that do not add up (a few seconds; exit code 1 on any problem). The arguments are the match count and an optional first seed; `1 <seed>` replays one match:

```powershell
dotnet run -c Release --project DotNet/SoakTest -- 500
```

Open the game in Unity: open `IronClash/` with Unity 6000.3.29f1, load `Assets/_Game/Scenes/Main.unity`, press Play.
Keyboard: WASD drive, J attack, K secondary, Shift boost, Space for the Final Blow tap.

Re-apply project settings (render pipeline, Android settings, main scene):

```powershell
& "G:\Unity\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.ProjectSetup.Run -logFile Tools/logs/setup.log
```

Build an Android development APK (installs on your own phones; signed with Unity's debug key):

```powershell
& "G:\Unity\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidDevApk -logFile Tools/logs/build_android.log
```

Build what Google Play will get, a release App Bundle (`IronClash/Builds/Android/IronClash-release.aab`), and check it against Play's technical rules and the size budget. It is signed with Unity's debug key until the upload key exists (Phase 10), so Play will not take it yet. `BuildScript.WindowsRelease` builds the same release game for this computer:

```powershell
& "G:\Unity\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidRelease -logFile Tools/logs/build_aab.log
```

```powershell
python Tools/play_check.py
```

The development APK lands in `IronClash/Builds/Android/IronClash-dev.apk` (for the friends and admin APKs see section 3). Install it with `adb install -r` or by copying it to the phone and allowing installs from unknown sources.

Unattended check: build the Windows player (`BuildScript.WindowsDev`), then run it with `-autoplay`. It plays AI against AI, saves screenshots and logs each result:

```powershell
IronClash/Builds/Windows/IronClash.exe -autoplay -matches 3 -shotdir Tools/shots
```

Extra options: `-finishrating n` starts one hit from the knockout and plays every finishing move as that rating (1 Missed to 4 Perfect), with photographs of the slow-motion standoff (`3_standoff_*.png`) and the finish (`finish_*.png`); add `-finishweapon <WeaponType>` (for example `Flamethrower`) to see that weapon's finishing move, `-fightseconds n` cuts the clock short to see a points result, `-touchui` draws the phone controls on PC, `-tutorial` plays the First Fight and the name screen like a new player and then follows the guided first steps (`guide_*.png`), `-screensshot` photographs every menu screen before the matches (parts, parts garage, market, rivals and shop robot details included, and the garage's Equip best and second loadout), and the long lists when they are full (`full_*.png`), and `-uikitshot` photographs a specimen sheet of the menu kit (panels, buttons, tabs, icons), and `-wearshot <robot id>` photographs that robot at the four damage states (wear, scorch and side plates), and `-tiershot` photographs every add-on weapon at its four tier looks, and `-paintshot` photographs every robot with a pattern, a race number and stickers, and `-reachshot` photographs every robot facing a Riveter just inside its weapon's reach with the weapon held at the end of its strike (`reach_base.png`; `-reachshot addons` for the add-on weapons, `-reachshot base2` or `addon3` for one pair close up; add `-matches 0`). The editor command `IronClash.EditorTools.ReachReport.Run` writes each model's measured footprint and weapon reach to `Tools/logs/reach_report.txt`. `-worn` starts the player's robot with damaged and failing parts, to see the breakdowns. `-training` fights the training dummy for 45 seconds instead of a match. `-perf` logs each match against the performance budgets (draw calls, triangles, particles, memory, frame times; add `-uncapped` for frame times as fast as the machine can draw), `-quality 0..2` sets Low, Medium or High for the run, `-challenge` plays today's daily challenge, `-testdrive` takes robots from the shop for test drives and logs whether the profile stayed the same (`TestDrive: ... unchanged`), `-quickmatch` plays Quick Matches (opponent built to the player's power and driven by a named rival, paid, with lasting damage) instead of Practice, `-pause` opens the pause menu in each fight and resumes, `-newplayer` starts with what a released game gives (Bolt, two add-ons) and ends by photographing the robot given after the first match and one bought in the shop (`robot_*.png`); add `-tutorial` for the whole start. Each match's result line also counts the weapon traits that went off (`traits=me.WallSlam:2,...`), and the first four call-outs are photographed (`trait_*.png`). `-tuning <file>` tries changed balance numbers, `-shotevery n` photographs the fight every n seconds, `-name X` sets the player's name. `-keepprofile` plays on with the autoplay profile as it lies on disk, to try damaged saves. Autoplay uses its own throwaway profile (`player-autoplay.json`), never the player's.

The owner's art packs are copied into the Unity project by two scripts; run them again whenever a pack changes:

```powershell
python ArtSource/tools/import_broadcast_pack.py
python ArtSource/tools/import_expansion_pack.py
```

Player-facing text lives in `IronClash/Assets/_Game/Resources/Localization/en.json`; a new language is a copy of that file with the values translated.

Sound effects are mixed from real recordings: free sound libraries licensed for commercial games (Mixkit, Pixabay),
listed with their licences in Appendix G. The downloads live in `ArtSource/audio/raw/` (git-ignored, never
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

All 8 robots are built from code in Blender, following the owner's model sheets (`ArtSource/OwnerArtPacks/Iron-Clash-Expansion-Pack/robots`).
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
& "G:\Unity\6000.3.29f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.ArtImporter.ReimportAllArt -logFile Tools/logs/reimport.log
```

```powershell
IronClash/Builds/Windows/IronClash.exe -autoplay -wearshot jugg_anvil -shotdir Tools/shots/wear
```

Rebuild the paint patterns, race digits and stickers, and (after changing a robot model) find where they fit on it; the printed rows go into `Client/PaintLayout.cs`:

```powershell
python ArtSource/tools/make_paint_art.py
blender -b --factory-startup -P ArtSource/blender/paint_layout.py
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

### Online matches (development)

Start the match server; by default only this computer can join, `--lan` lets other devices on your network in, and `--bot 10` gives a lone player an AI after 10 seconds:

```powershell
dotnet run -c Release --project DotNet/GameServer -- --bot 10
```

Join it with the Windows build (two copies fight each other). `-netlag 120 -netloss 5` simulates a 120 ms ping with 5% packet loss:

```powershell
IronClash/Builds/Windows/IronClash.exe -connect 127.0.0.1:7777
```

To join from phones, start the server with `--lan`. It prints the address to type under Play > Local match in the game (friends, admin and development builds; section 3 has the step-by-step for phones). Phones and this computer must be on the same network. Windows asks once whether to let the server through the firewall: allow private networks only.

```powershell
dotnet run -c Release --project DotNet/GameServer -- --lan
```

To play a friend in a private room: Friends > Play with a friend, one makes a room and reads out the code, the other types it, both press Ready. Play again goes back to the same room. `bash Tools/net_check.sh room 60 1 room` plays this unattended, with a rematch.

Play a whole AI-driven online match unattended (server and two clients on this computer):

```powershell
bash Tools/net_check.sh bad 120 5
```

To check dropped connections, `EXTRA_A` gives the first player extra flags: `-netcut 8:6` cuts their connection for 6 s, 8 s into the fight (more than 15 s loses the match); `-crashat 10` closes their app 10 s in, and the script starts it again to rejoin. From Git Bash:

```bash
EXTRA_A="-netcut 8:6" bash Tools/net_check.sh cut 60 1
EXTRA_A="-crashat 10" bash Tools/net_check.sh crash 60 1
```

The server is for development: no encryption and no sign-in, so do not expose it to the internet.

### Balance and economy tools

Balance simulator: plays thousands of AI fights on the real combat code and writes `Docs/balance/balance-report.md` (the argument is matches per side, per arena, per pairing):

```powershell
dotnet run -c Release --project DotNet/BalanceSim -- 20
```

#### Trying other numbers

A tuning file changes balance numbers without a new build: one `key = value` a line, `#` for comments. List every number with its built-in value and allowed range, ready to edit:

```powershell
dotnet run -c Release --project DotNet/BalanceSim -- --numbers
```

See what a file does to the balance; the report goes to its own folder, never over the real one:

```powershell
dotnet run -c Release --project DotNet/BalanceSim -- 20 --tuning my-numbers.txt my-report
```

To play with it, save it as `tuning.txt` beside the profile (the folder under Playtest statistics) and start a development build; Settings > Account says how many numbers changed, or what is wrong with the file. For online matches give the server the same file (`--tuning my-numbers.txt`): a player whose fight numbers differ from the server's is turned away. A file with any mistake changes nothing.

Economy simulator: 200 simulated players over 30 days for each persistent-damage design, and the game's rules with and without the level, achievement, first-win and streak rewards and the daily missions; writes `Docs/economy/repair-sim.csv`:

```powershell
dotnet run -c Release --project DotNet/EconomySim
```

Rebuild the economy spreadsheet (`Docs/economy/IronClash-Economy-Model.xlsx`) from that CSV. Formulas calculate when the file opens in Excel or Google Sheets:

```powershell
python Tools/economy/build_economy_model.py
```

### Playtest statistics

Development builds write what happens (matches, coins earned and spent, how far a new player gets) to `events.jsonl` beside the
profile on the device: no names, no device ids, and nothing is sent anywhere. On Windows the folder is
`%USERPROFILE%\AppData\LocalLow\Iron Clash\IRON CLASH`; on a phone connected by USB it is
`Android/data/com.ironclash.game/files` (or `adb pull`). Keep one file per player and make the dashboard from them:

```powershell
dotnet run -c Release --project DotNet/StatsReport -- stats.html <folder with the event files>
```

Settings > Account > Start over keeps the old player's events as a separate file; Delete account erases them all.

### Store pictures

`Docs/store/` holds the Google Play pictures: the owner's icon and feature graphic from the broadcast art pack, unchanged, and six
captioned screenshots. The captures come from the release build (`BuildScript.WindowsRelease`), into the folders `fight`,
`finish` and `menus`:

```powershell
IronClash/Builds/WindowsRelease/IronClash.exe -autoplay -matches 4 -shotevery 2 -touchui -quality 2 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -shotdir C:\captures\fight
IronClash/Builds/WindowsRelease/IronClash.exe -autoplay -matches 4 -finishrating 4 -robot 4 -touchui -quality 2 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -shotdir C:\captures\finish
IronClash/Builds/WindowsRelease/IronClash.exe -autoplay -matches 1 -screensshot -name Sparky -touchui -quality 2 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -shotdir C:\captures\menus
python ArtSource/tools/make_store_pictures.py C:\captures
```

Which capture gets which caption is the list at the top of the script; fights differ from run to run, so choose again. Retake
them on a phone before the store page goes live.

### Autoplay on a phone

A development APK (`BuildScript.AndroidDevApk`) accepts the same autoplay options from adb; the whole shell command is one
quoted string. Screenshots go to `Android/data/com.ironclash.game/files/autoplay` on the phone. From Git Bash set
`MSYS_NO_PATHCONV=1` first, or `/sdcard` paths are rewritten:

```bash
adb shell "am start -n com.ironclash.game/com.unity3d.player.UnityPlayerGameActivity -e unity '-autoplay -screensshot -perf -touchui'"
adb logcat -s Unity | grep "\[AutoPlay\]"
adb pull /sdcard/Android/data/com.ironclash.game/files/autoplay shots
```

`-perf` frame times leave out the frames in which a screenshot is saved (each stalls the phone for about 70 ms).

### Rules learned the hard way

- Phone builds strip unused engine code, physics included: never call `GameObject.CreatePrimitive` in game code (its collider
  no longer exists and every call logs an error); use `Greybox.Primitive`.
- Menu buttons only receive taps and clicks through the EventSystem that `GameBootstrap` creates (Input System UI module).
  Autoplay presses buttons from code, so it cannot catch a menu that ignores real touches: after menu changes, tap through
  the first screens by hand (6 Dec 2026: there was no EventSystem and Name your robot team ignored every tap).
- Unity's screenshot call on Android puts the path under the app's own folder itself; pass a relative path (`AutoPlay.Capture`).
- A phone that vanishes from `adb devices` and from Windows' device list was unplugged or had USB debugging turned off, which
  only the phone's owner can turn back on.
