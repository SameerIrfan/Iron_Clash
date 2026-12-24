# IRON CLASH

**A robot-combat game for Android phones** (iOS later), made in Unity. Two players, or a crowd of bots, drive armoured
fighting robots around an industrial arena and try to wreck each other, then finish the fight with a timed **Final Blow**.
Between fights they repair, upgrade, paint and collect robots, weapons and parts.

This file is the only document in the project. It explains the idea, how the game should feel, what is built, what is wrong
right now, what still has to be done before release and what is planned for later, how the project is laid out, and how to
build and test it. The detailed rules, technical design, art direction, screen map and credits are the appendices at the end.

Last updated: 12 December 2026.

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
  rival bot drivers, a daily challenge with an odd rule, **Scrap Rumble**, a six-robot free-for-all, **the Gauntlet**, seven
  rivals in a row with a weekly best and weekly prizes, and **robot mastery**, ten ranks for every robot.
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
& "D:\Unity\6000.3.7f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe" install -r IronClash/Builds/Android/IronClash-Admin.apk
```

Both APKs use the same package name (`com.ironclash.game`) and are signed with Unity's debug key, so one replaces the other
and the profile on the phone is kept. Uninstalling removes the profile. The debug key belongs to the
PC: an APK built before the project moved (6 Dec 2026 and earlier) must be uninstalled first, or the phone refuses the new one.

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
& "D:\Unity\6000.3.7f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidFriendsApk -logFile Tools/logs/build_friends.log
& "D:\Unity\6000.3.7f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidAdminApk -logFile Tools/logs/build_admin.log
```

How the editions work: `BuildScript` adds the scripting define `IRONCLASH_PLAYTEST` (friends) or `IRONCLASH_PLAYTEST;IRONCLASH_ADMIN`
(admin) for that one build and removes it afterwards, so the store build never carries them. The code that reads them is
`IronClash/Assets/_Game/Code/Client/Flow/Edition.cs` (starting wallet and top-up) and `LocalPlayer.PrototypeGrantAll`
(everything owned). Other builds: `AndroidDevApk` (development build for automated tests, section 11), `AndroidRelease` (the
Google Play App Bundle), `WindowsDev` and `WindowsRelease` (the game on this PC, for automated tests and store screenshots).

**Developer mode in the store build (13 Dec 2026).** There is now one build for Google Play, and the owner's tools are hidden
inside it (`Flow/DevMode.cs`). To unlock them on a phone: Settings ▸ About, tap the version line seven times quickly, type the
developer code and press Unlock. The code is in `Tools/DEVELOPER_CODE.txt` on the build PC (kept out of git; the game holds
only a salted PBKDF2 hash of it, so it cannot be read out of the app). Five wrong codes lock the box for ten minutes. Once
unlocked a **Developer** tab appears in Settings, on that phone only:

| Tool | What it does |
| --- | --- |
| Play developer profile / Play real profile | Switches between a separate developer save (`player_dev.json`: every robot and add-on owned, the wallet refills to 10,000,000 coins and 1,000,000 of everything else) and the real one, which is never touched |
| Fill wallet, Own everything, Max all upgrades, Repair everything | On the developer profile only |
| Show FPS and memory | Frames a second, the worst frame of the last two seconds, memory and graphics level along the bottom of the screen |
| Phone report | Model, Android version, memory, processor, graphics chip, screen, graphics level |
| Error log, Copy report and log | The last 60 warnings, errors and exceptions since the game started (kept even before unlocking), and both copied for pasting into a message |
| Clock: skip a day, Clock: back to today | Developer profile only: the game's clock runs a day further ahead at each press (up to 28), to try what a later day brings (a weekend event on a weekday, tomorrow's challenge and rewards). A toast names the day shown. The real profile always keeps the true date, and locking the tools puts the clock back |
| Start over | The first fight again on a fresh profile |
| Lock tools | Hides the tab again and goes back to the real profile |

Other players cannot tell: the developer profile carries the same name and tag as the real one, nothing about developer mode
is sent in a match, and nothing on screen marks it. (A developer profile with every upgrade is stronger than most players in
Quick Match; play the real profile when the fight should be fair.) The developer profile has its own analytics file, so test
play does not count in the numbers. The friends and admin APKs above still build, for phones without Google Play.

**Phones the game supports (13 Dec 2026).** Android 7.1 (API 25) and newer, the oldest Unity 6.3 supports (it was 8.0), on
32-bit and 64-bit ARM phones (it was 64-bit only; many cheap phones with 1 to 2 GB of memory are 32-bit). Google Play
shows the game only to phones it can run on. The first time the home screen opens on a phone short of what the game needs,
a message says what it lacks and what to expect (`DeviceCheck.cs`): less than 3 GB of memory (under 2 GB it may be closed
by Android), Android older than 8.0, fewer than 4 processor cores, or an older graphics chip; "you may get low frame rates,
and the game may close unexpectedly". It shows again only if the list changes. Such phones start on Low graphics; with less
than 3 GB of memory the 3D textures load at half size (a quarter of the memory; the menu art stays sharp) and the 3D is drawn
at 600 lines; and when Android says memory is short the game frees what it can.

---

## 4. Where everything is (folder map)

```
Iron_Clash/
├── README.md                 this file, the main document
├── IronClash/                THE UNITY PROJECT (open this folder in Unity 6000.3.7f1)
│   ├── Assets/
│   │   ├── _Game/
│   │   │   ├── Code/
│   │   │   │   ├── Client/       the game on the phone (C#, assembly IronClash.Client)
│   │   │   │   │   ├── Flow/         game flow, player profile and save, editions, tutorial, stats, tuning file
│   │   │   │   │   ├── UI/           menu kit (UiKit), screen router, every menu screen (UI/Screens), name tags, damage numbers
│   │   │   │   │   └── *.cs          battle: robots, camera, HUD, effects, Final Blow film, arenas, input, audio, autoplay
│   │   │   │   └── Editor/       Unity editor tools: builds (BuildScript), project setup, art importer, reports
│   │   │   ├── Art/              imported 3D models: Robots, AddOns, AppIcon (the venues are in Resources/Venues)
│   │   │   ├── Resources/        everything loaded at run time: prefabs, UI and HUD art, audio, fonts, localisation (en.json),
│   │   │   │                     paint art, VFX sheets, shaders, legal texts (credits)
│   │   │   ├── Scenes/Main.unity the only scene; everything else is built from code
│   │   │   ├── Settings/         render pipeline settings for Low, Medium and High
│   │   │   └── Shaders/          the robot wear-and-damage shader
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
│   ├── Core.Tests/               593 automated tests of the rules
│   ├── GameServer/               the dedicated match server (development only)
│   ├── SoakTest/                 thousands of random bot matches looking for crashes and impossible states
│   ├── BalanceSim/               plays AI fights to measure balance; writes Docs/balance/
│   ├── EconomySim/               simulated players over 30 days; writes Docs/economy/
│   └── StatsReport/              turns playtest event files into a dashboard page
├── ArtSource/                SOURCES FOR ALL ART AND SOUND, AND THE SCRIPTS THAT MAKE THEM
│   ├── OwnerArtPacks/            the owner's art packs, exactly as supplied (never edited)
│   │   ├── Iron-Clash-Broadcast-Art-Pack/    HUD frames, arenas, store graphics, launcher icon art
│   │   ├── Iron-Clash-Expansion-Pack/        robot and weapon model sheets, portraits, banners, menu kit, effects, supplement
│   │   ├── Robots/models/                    THE ROBOTS: <Name>/<Name>_Red.blend and _Blue.blend (import_owner_robots.py)
│   │   ├── Robots/maps/                      the textures packed in those files
│   │   ├── Arenas/models/                    THE VENUES AND PROPS: <Name>/<Name>.blend for all seven venues (import_owner_arenas.py)
│   │   │                                     and PR_Podium, PR_FlagMast, PR_TitanKit (import_owner_props.py)
│   │   ├── Arenas/maps/, Arenas/notes/       the textures packed in those files; the pack's own notes and materials patch
│   │   └── Weapons/                          THE WEAPONS AND SHIELDS (22 Dec 2026): FBX, Layouts and Textures are what the game reads;
│   │                                         Blender/ is the editable masters, Assembled/ the robots with each part on,
│   │                                         Arrangements/ the parts laid out on both colours of every robot (not read by the game; kept for refitting)
│   ├── AppIcon/                  the current app icon masters (6 Dec 2026)
│   ├── blender/                  Blender scripts that bring the owner's models into the game, and make the effects (make_vfx_*)
│   ├── tools/                    Python scripts: import the art packs, textures, paint art, store pictures, credits
│   ├── audio/                    sound and music build scripts; raw/ holds the downloaded recordings (not in git)
│   ├── vfx/                      the scorch marks' sprites (Kenney, CC0)
│   └── legal/                    licence texts and AudioCredits.md (read by the credits and audio scripts)
├── Docs/                     GENERATED REPORTS AND STORE MATERIAL
│   ├── ArtNeeded.md              the art list: what is in, what is a stand-in, what is still to come
│   ├── balance/                  balance and Scrap Rumble reports, win-rate matrices (from BalanceSim)
│   ├── economy/                  economy spreadsheet and repair simulation (from EconomySim)
│   ├── screen-flow/index.html    clickable picture of the screen map
│   └── store/                    Google Play icon, feature graphic, screenshots, store texts draft
└── Tools/                    HELPER SCRIPTS
    ├── play_check.py             checks the App Bundle against Google Play's technical rules
    ├── colour_check.py           the robots' corner colours as colour-blind players see them (7l)
    ├── net_check.sh              plays a whole online match unattended (server and two clients)
    ├── login_check.py            plays every case of Facebook login against a stand-in account service (Appendix A 11)
    ├── ads_check.py              plays every ad case with a stand-in ad (Appendix A 12)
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
| Knockout replay | `Core/Runtime/Combat/MatchRecording.cs`, `Client/PracticeSession.cs` (`BeginReplay`) |
| Sparring dummy | `Core/Runtime/Combat/Sparring.cs`, `Client/Flow/TrainingPanel.cs`, `Client/PracticeHelpers.cs` |
| Menu motion | `Client/UI/UiMotion.cs` (used by `UiRouter` and `UiKit`) |
| Collection book | `Core/Runtime/Progression/Collection.cs`, `Client/UI/Screens/CollectionScreen.cs` |
| Robot horns | `Core/Runtime/Progression/Flair.cs` (`Flair.Horns`), `ArtSource/audio/make_horns.py`, `Resources/Audio/horn_*.wav` |
| Skill trials | `Core/Runtime/Progression/Trials.cs` (rules, medals, the bot's par), `Core/Runtime/Combat/DodgeCourse.cs` (the dodge courses), `Core/Runtime/Combat/CourseGhost.cs` and `Client/GhostView.cs` (the ghost raced on them), `Client/UI/CoursePlan.cs` (their plans), `Client/TrialRun.cs` (the clock and score), `Client/CourseView.cs` (the gates on the floor), `Client/UI/Screens/TrialsScreen.cs` |
| Controller in the menus | `Client/UI/GamepadNav.cs` (attached by `UiRouter`) |
| Inbox | `Core/Runtime/Progression/Inbox.cs`, `Client/UI/Screens/InboxScreen.cs`; icon `ArtSource/tools/make_menu_icons.py` |
| Team Brawl | `Core/Runtime/Combat/TeamBrawl.cs`, `BotBrain.GoRescue`, the rings in `Client/ArenaView.cs` (`Rescue`), the board in `Client/Hud.cs` |
| Events calendar, spotlight brawl | `Core/Runtime/Matchmaking/EventCalendar.cs`, `Client/UI/Screens/CalendarScreen.cs`; icon `ArtSource/tools/make_menu_icons.py` |
| Effects and sounds | `Client/Fx.cs`, `Client/WeaponFeel.cs`, `Client/GameAudio.cs` |
| Builds | `IronClash/Assets/_Game/Code/Editor/BuildScript.cs` |

---

## 5. What is built

Everything below runs on Windows and on Android phones (tested on a Galaxy S25 Ultra, section 6).

**Fighting**
- 8 robots: Bolt, Dart, Yard Dog (Common), Anvil, IronCrusher (Uncommon), Riveter, RoboRage (Rare), Bulwark (Epic).
- 7 base weapons, 5 add-on weapons, 2 shields, a trait for every weapon, hit zones (front, sides, rear), shields that break.
- Combos (+15% to +30%) and counters, wear and malfunctions by area (jams, stalls, power cuts), hazards (edge spikes, floor
  saws, flame vents, an electric floor, hammers, a pit) that always warn first, a 3-minute clock with a points decision, forfeits.
- The Final Blow: timing bar, slow-motion film, two finishing moves per weapon (the second earned with Final Blows), robots that break apart by rating, victory poses.
- Replay KO: after a knockout in a duel against a bot, the last seconds again from a broadcast camera, the knockout slowed.
- The sparring dummy: a training dummy that strikes back after a red warning on the floor, to learn dodging, blocking and punishing.
- Skill trials: four timed drills against the dummy (Dodge, Hit back, Damage race, Dodge course) with bronze, silver and gold medals that each pay once.
- A controller in the menus: the D-pad, stick or arrow keys move a hazard-yellow selection, A chooses, B goes back, Start pauses a fight.
- The inbox: letters from the crew chief (a welcome, what's new, a brief each Monday, some with a small gift) and from the twelve rivals after the first loss to each and the first win over each, in their own voices.
- The events calendar: the week ahead, a column a day (the daily challenge, the brawl in the spotlight, a new week's Titan, Gauntlet and weekly missions), and a daily spotlight brawl that pays half again.
- The Collection book: robots, underglows, trails, flags, horns, finishing moves and Titan trophies in seven sets, with what earns each missing piece and a prize for half a set, a whole set and the whole book.
- Weekend events: Friday to Sunday, a Knockout, Podium or Damage Weekend in turn, five goals paying coins and Power Cells and the last an event flag.
- Colour-blind friendly corner colours (Settings ▸ Accessibility), checked against all three kinds of colour blindness.
- Robot horns: seven horns, earned by playing, sounded when the robot wins and at each knockout it scores in a brawl.
- Menu motion: screens slide in with their parts appearing one after another, pop-ups spring open, buttons press down (Reduce menu motion turns it into a quick fade).
- Bots at three skills that play to the weapons' traits, built to the player's power; 12 named rivals with four fighting styles.
- Touch controls (floating joystick, movable buttons, aim help), keyboard and gamepad; vibration by hit strength.
- Four arenas for duels (Scrap Yard, Furnace Pit, Substation with its electric floor, the Championship Cage with its hammers and pit) plus the Scrapheap, the Plate and the Foundry for the crowd modes; graphics levels Low, Medium and High.

**Modes:** the First Fight (forced tutorial with a coach), Quick Match (against bots until servers exist), **Scrap Rumble**
(six robots, drop-ins every 9 s, pits open late, paid by place, a kill feed), **the Gauntlet** (seven rivals in a row, damage
carried between fights, one pit stop, weekly best and prizes; Appendix A, 10d), **King of the Hill** (four robots fight over a ring that
moves, first to 30 seconds holding it alone wins, wrecks drop back in; Appendix A, 6i), **the Circuit** (a career ladder of 24
hand-made fights in four leagues, three stars each, every star paid once; Appendix A, 10e), **Push Out** (four robots on a
platform with a drop all round, nothing hurts, first to six ring-outs; Appendix A, 6j), **Meltdown** (six robots in the
Foundry, the floor melts tile by tile, last robot standing; Appendix A, 6k), **Boss Brawl** (the player and two allies
against this week's Titan, a giant robot that slams the floor; a trophy for each Titan beaten; Appendix A, 6l), **Team Brawl** (three
against three; a wrecked robot is down until a team-mate gets it running again; Appendix A, 6o), **Best of three** (a rival back for a rematch makes it a grudge match, and Practice can
play one; Appendix A, 10f), Practice (pick opponent, arena, difficulty, one fight or best of three), the training
dummy, the Daily Challenge (six odd rules, one a day), test drives from the shop. Ranked is a locked line in Mode select. Online matches,
friendly rooms by code and reconnection work through the match server on the home network (friends, admin and
development builds; section 3).

**Garage and economy:** robots given and bought, upgrades, paint (16 colours, 3 finishes and 2 more earned by mastering a
robot, 10 patterns, 20 stickers, race numbers), mastery badges seen in every fight, victory poses, **flair** (an underglow, a drive trail and a flag on a mast, seen in every fight, earned by playing, never sold;
Appendix A, 7c), three saved loadouts per robot and Equip best, parts in four areas (take out, swap, fit), the
workshop with timed repairs by area and speed-ups, fusion of add-ons, the parts garage (new stock every 6 hours, a daily deal),
the community market (simulated sellers until the online market), an inventory with room upgrades, the shop with compare and
test drive, six currencies with duplicate-proof transactions.

**Keeping players:** daily login calendar and free spin, three daily and three weekly missions, welcome-back gifts, first win of the day, win streaks, levels with
rewards, 20 achievements with badges, rival bounties and rematches, battle statistics, the guided first steps after the
tutorial (repair, upgrade, paint, play), robot mastery (ten ranks a robot, paid once each, never power; Appendix A, 7b), the
Gauntlet's weekly prizes, Boss Brawl's weekly Titan and its eight trophies, flair to earn (fifteen underglows and trails and ten flags, each with its goal, three of them won at weekend events).

**Menus:** every screen in Appendix D: Home, Mode select, Garage, Workshop, Inventory, Crafting, Parts, Parts garage, Market,
Shop, Daily rewards, Friends, Profile, Rivals, Settings (Game, Controls, Accessibility, Account, About), Pause, Results with
fight statistics. Text size setting, battery saver (30 fps in menus), 30/60 fps, quality levels, left-handed controls.

**Sound and look:** sound effects mixed from real recordings (Mixkit, Pixabay), three music pieces, the owner's art packs for
the HUD, menus, portraits, banners and icons, script-built 3D robots and arenas following the owner's model sheets, a
wear-and-damage shader, effect flipbooks, the owner's app icon (new art 6 Dec 2026).

**Behind the scenes:** a deterministic simulation shared by phone and server, a .NET match server with prediction, lag
compensation and reconnection, 593 automated tests, a soak test, balance and economy simulators, balance numbers that can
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

**Second look, 24 December 2026** (the owner's pictures from the Admin build), fixed:
- A worn robot had flat, see-through brown patches: the primer was let only half through on red paint. Chips are now solid, smaller, with a
  crisp edge, and cover half as much at the worst. Scorch is soot that darkens the paint under it, no longer a flat brown patch.
- Fight sparks and smoke drifted across the garage picture: a robot standing in a menu (`RobotView.Parked`) shows its wear only on its paint.
- Crafting did not show what had just been bought in the Shop: every menu that shows what the player owns is now rebuilt when the
  screen above it closes (`UiScreen.OnShown`). A new screen that shows owned things must do the same.
- The price on a held yellow button was dark on dark: the yellow button stays yellow and only shrinks.
- Shop badges sat on the card's frame, the inventory's room count ran into its button, and the Sledge Hammer's picture showed
  its cut-out square (`ArtSource/tools/clean_picture_film.py`).
- The Cage's pit had a round rim, and a round rule, over the owner's square hatch: both are square now, so what looks open is open.
- Duels start on the pads painted in the arena models (`ArenaDef.Pad`): left and right in Scrap Yard and Furnace Pit, near and far
  in the Cage. Before, every fight started near and far, beside the pads. Win rates did not move (each robot within 2 points).
- A big coloured glow round a rival looked like a power-up. It was the underglow, which is only paint: bots no longer wear one, and
  it is now a thin rim of light round the hull. Garage says "Just for looks: no effect in a fight".
- The sparks of a damaged robot were a few fat orange dots. Sparks are now thin white-hot streaks that curve, bounce and cool to
  red, and every other weak effect was made again: explosion, fire, flames, smoke, dust, steam, lightning, shockwave, hit glint,
  blade slash and flying metal (Appendix G, "Our own effect sheets"). Furnace Pit with two add-ons each, 119 live
  particles on average on Low and 242 on High, holding 30 and 60 frames a second on the PC.

**Clean-up, 24 December 2026.** Every file, picture, sound and text was checked for use, and every mode, arena and screen was run:
- Removed: the unused effect downloads, four avatar pictures nothing shows, a 25 MB file the smoke simulation had left in the top
  folder (`make_vfx_sims.py` now cleans up after itself), old test profiles, logs and pictures, and an unused bit of code.
- Dying flames turned into grey ghosts for a moment: their colour now goes dark in step with them (`Fx.BurnOut`).
- An explosion could fill the lens in the Final Blow's close-up: pictures now move at most a quarter of the way to the camera.
- Labels given their text while the battle display was hidden were lettered at the wrong size and looked soft: they are drawn
  again whenever it is shown (`RedrawOnRescale`).
- A long result line ("Best of three: lost 0-2 · on points when time ran out") wrapped out of its box: it shrinks to one line.

**Not yet checked on a phone** (section 7): a cheap phone, a 30-minute session for heat and battery, real people's thumbs
(aim help, combos, moved buttons, how the breakdowns feel), online play at real network latency.

---

## 7. Known issues and what needs fixing

None of these stops the game from being played; they are what to look at next.

**Phones**
- Small text: some labels are about 1.5 mm tall on a 6.9-inch phone. Settings > Accessibility has a text size up to 130%;
  consider a larger default on phones after friends have played.
- On Low, every duel and Scrap Rumble average under the budget of 120 draw calls since 23 Dec 2026 (Appendix B, Performance, `VenueJoiner`); Push Out
  and Meltdown average 123 and 124, with a worst frame of 178. Measured on a computer: check a cheap phone.
- Not yet tried: a cheap phone, the 30-minute heat test, how the Final Blow film feels at 60 fps in hand.

**Balance** (from the bot simulators; human play decides the final numbers)
- The other brawls (King of the Hill, Team Brawl, Meltdown, Push Out) have no crowd numbers: how each robot does there has not been measured.
- Eight-robot rumbles often run out of time (the game uses six).
- Wrap Armour alone wins 37% of bot fights, below the 40-60% band, but it is in the strongest pairs (up to 80%): it covers what
  another add-on leaves open. Raising it alone would make those pairs must-haves.
- Pairs that send a weapon to the back stay weakest (Flamethrower + Chainsaw 25%): bots hardly ever land a hit with it. Quick
  Match allows for it (section 10 of Appendix A), so a player with such a pair meets opponents they can beat.
- The hardest matchups: Bulwark against Anvil, Anvil against RoboRage and Anvil against Bolt, 31% each.
- Wall Slam is rare in bot fights; watch it with players.

**Rough edges**
- Robot footprints are flat boxes: from the side, a tall robot over a low prong (Riveter) can show a 10-20 cm gap when touching.
- Utility and defence slots from the original plan are not in the UI.

**To judge with players** (cannot be judged by bots or on a PC): aim help numbers (40° cone, 60% bend, 20° cap are first
guesses), combo call-out frequency and whether +15% is noticed, whether Drain is noticed, whether players can tell the rivals'
styles apart, whether jams and stalls read as damage rather than lag, moved buttons, Wall Slam frequency.

---

## 8. What must be added before release

| What | Why | Needs the owner |
| --- | --- | --- |
| Switching Facebook login on (built and tested against a stand-in, Appendix A 11); Google Play Games sign-in | Cloud saves, matchmaking, friends and purchases all need accounts | A Unity Cloud project, a Facebook developer app, Facebook's kit in the build; Play Console |
| Server decides rewards, repairs and timers | Today the phone and its clock are trusted; an edited save or changed clock can cheat | Backend account |
| Encryption and sign-in on the match server | Must come before any server faces the internet | Hosting choice |
| Match server hosting and a real matchmaker | Real Quick Match, Ranked and every online mode; today Quick Match finds only bots | Hosting provider (for example Edgegap) and budget |
| Switching ads on (built and tested with a stand-in, Appendix A 12) | Income; today no real ad can show | An ad network account and its ids, consent and children's settings, the network's kit in the build |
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
2. **More modes against bots** (no servers needed): more drills beyond the sparring dummy and the four dodge courses
   (7j), and friends' ghosts to race once accounts exist.
3. **Online for real** once accounts and servers exist: Quick Match against people with bots filling slow queues, Tag Team 2v2
   and Team Brawl 3v3 with friends (Team Brawl is against bots for now, Appendix A 6o), parties of friends, friendly rooms in store builds, online Scrap
   Rumble (network snapshots and the server for more than two robots), replays of online fights and watching friends (a fight
   replays exactly from its inputs, as the offline knockout replay already does, Appendix A 6m), an online market.
4. **Social:** lobby chat with Region, Club, Friends and Party tabs; quick chat in fights (fixed safe phrases); safety tools
   (filters, report, block, mute) required by Google Play for chat; moderation tools; clubs of up to 30 with weekly goals and
   club wars; player profiles with a robot showcase; sharing a Final Blow clip.
5. **Live operations:** seasons of about six weeks, a season pass (looks and convenience only), ranked leagues, tournaments,
   push reminders (off unless wanted), more timed events beside the weekend events (7k),
   news from a server into the inbox (7h; letters are written on the phone for now), A/B tests.
6. **Content:** from 8 to 12 robots (then one a season), robot abilities (the button now used by Boost), more cosmetics that show in fights (underglows,
   trails, flags and horns are in), more music, a commentator, Boss Brawl with friends online (it is against bots and with bot allies for now).
7. **Finish:** more languages
   (all text is in one table), faster loading, offline messages and retries, iOS.

---

## 10. Decisions waiting on the owner

- **Condition in battle:** a robot starts a fight at its current condition (as built), or at full health with condition only
  limiting which robots can play?
- **Base weapon for each robot:** confirm the mapping in Appendix A, section 4 (for example Bolt's glowing claws are Shock
  Claws, IronCrusher's ramp is a Flip Wedge).
- **Android backup:** the phone may copy the profile to the player's Google backup and bring back an old one later. Keep it?
- **Robot abilities, comeback energy, season pass contents and prices, the age of players and what chat they get,
  which robots and arenas come next, the permanent package name.**

Already decided: art direction Industrial Street (25 Nov 2026); 50% of fight damage persists and the starter's free repair is
capped at 2 minutes (26 Nov 2026); each robot has a base weapon and up to two add-ons (25 Nov 2026); robot prices (2 Dec
2026); the first win of the day pays double (3 Dec 2026); the screen stays on while the game is open (6 Dec 2026).

---

## 11. How to work on the project

**Tools:** Unity 6000.3.7f1 (`D:\Unity\6000.3.7f1`; see the note below), .NET 9 SDK, Python 3 with Pillow, Blender 5.2
(`D:\Blender`), Git with LFS. Run every command from the `Iron_Clash` folder.

**Unity version (12 Dec 2026):** the project moved to a home PC that has Unity 6000.3.7f1, the same 6000.3 line (URP 17.3) as the
6000.3.29f1 it was made with. Opening it there changed only what an older editor writes: `ProjectVersion.txt`, the package lock
(older Burst and Collections), some texture `.meta` files, and `UniversalRenderPipelineGlobalSettings.asset`, whose
`m_AssetVersion` was set back from 10 to 9 so this URP will build (29f1's URP upgrades it again by itself). Only Windows build
support is installed on this PC: add Android in Unity Hub (Installs > 6000.3.7f1 > Add modules > Android Build Support) before
building the APKs. Batch-mode commands need the editor licence to be active in Unity Hub.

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
The finishing move is show only (`Finisher.cs`), done by the weapon that scored the knockout (the base weapon if none did), and every weapon has its own: Iron Rain (hammer), Grinder Finale (buzz saw), Thunder Break (claws), Full Pressure (rammer), Run Through (lance), Sky Toss (wedge), Dead Lift (forks), Inferno (flamethrower), Cut in Half (chainsaw), Shredder (spinning blade), Overload (shocker). Each weapon also has a second move, earned with Final Blows (section 7d). Missed: a tap, nothing comes off. Good: plates, shields, two wheels. Excellent: all wheels, weapons and half the bodywork. Perfect: everything but a burnt-out hulk.

It plays as a short film (3 Dec 2026). From the knockout, behind the timing bar, the action drops to 0.3x slow motion (`Showdown.cs`): the loser reels, sparking and smoking, the winner rolls in with its weapon raised, the camera drops low and circles them, the arena darkens, black bars slide in, a drone and a quickening heartbeat play under ducked music. After the tap: a low tracking shot on the way in, time slowing to 0.1x (Perfect) to 0.24x (Good) into the hit, a freeze-frame of 0.1 to 0.22 s with a white flash, then the wreck flying apart in slow motion while the camera circles and pulls back, sound slowed and deepened throughout. The simulation keeps real time, so the timing bar and online matches are never slowed.
Verified by `SimulationTests` (countdown, timeout formula, draw, forfeit, Final Blow cannot change the winner, loser cannot trigger it).

### 2. Movement

Tank steering: the joystick sets a direction; the robot turns toward it and drives forward. Robots do not reverse.

- Turn rate = 2.2 + 0.12 x acceleration (radians per second).
- Speed scales with how closely the robot faces the joystick direction (35% minimum).
- Grip removes sideways slide: wheels 6, heavy tyres 9 (as treads were), hover 3. Riveter, Anvil and Bulwark ran on treads until 17 Dec 2026; they are on heavy tyres now, to match the owner's models, and handle exactly as before.
- Boost: forward burst of 1.6 x top speed, costs 20 energy, 4 s cooldown.
- Knockback is a separate velocity that fades at 4 per second, so hits read as impacts.

### 3. Robots (MVP)

Each robot has a **base weapon** built into its chassis (as drawn in the owner's robot art) and **2 add-on slots**.
The roster follows the owner's expansion art pack.

| Robot | Archetype | Tier | Drive | Base weapon | Health | Speed (m/s) | Armour | Strength | Stability | Add-on capacity |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Bolt | Brawler | Common | Wheels | Shock Claws | 2,700 | 5.8 | 45 | 100 | 110 | Heavy |
| Dart | Striker | Common | Wheels | Spike Lance | 2,400 | 7.6 | 40 | 95 | 70 | Medium |
| Yard Dog | Trickster | Common | Wheels | Lifter Forks | 2,550 | 6.3 | 46 | 130 | 130 | Medium |
| Anvil | Juggernaut | Uncommon | Heavy tyres | Sledge Hammer | 2,750 | 4.4 | 47 | 150 | 160 | Heavy |
| IronCrusher | Vanguard | Uncommon | Wheels | Flip Wedge | 2,700 | 5.6 | 50 | 150 | 150 | Heavy |
| Riveter | Brawler | Rare | Heavy tyres | Piston Ram | 2,750 | 5.6 | 52 | 120 | 120 | Heavy |
| RoboRage | Ripper | Rare | Wheels | Buzz Saw | 2,750 | 6.4 | 48 | 110 | 110 | Medium |
| Bulwark | Juggernaut | Epic | Heavy tyres | Flip Wedge | 3,150 | 4.6 | 60 | 160 | 160 | Heavy |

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
| Shock Claws | Bolt | 120 per hit | 0.15 s wind-up, 1.4 s cycle, 14 energy | 0.45 | 40° | **Drain:** each hit takes 20 energy from the target; the attacker gets two thirds |
| Spike Lance | Dart | 86 per hit | 0.12 s wind-up, 1.2 s cycle | 0.5 | 16° | Ignores 35% of armour. **Charge:** x0.9 from a standstill up to x1.5 driving straight in at full speed |
| Lifter Forks | Yard Dog | 98 per hit | 0.2 s wind-up, 1.5 s cycle | 0.1 | 40° | Knockback 8. **Unbalance:** the target turns at half speed for 2 s |
| Sledge Hammer | Anvil | 102 per hit | 0.45 s wind-up, 1.8 s cycle | 0.45 | 36° | Knockback 7. **Interrupt:** cancels the target's wind-up (its cooldown still runs) and stops a boost under way |
| Flip Wedge | IronCrusher, Bulwark | 44 per hit | 0.1 s wind-up, 1.6 s cycle | 0.15 | 70° | Knockback 9. **Expose:** for 1.5 s the target's next weapon hit lands as a rear hit (cutting and flames count as rear the whole time) |
| Piston Ram | Riveter | 60 per hit | 0.2 s wind-up, 1.6 s cycle | 0.5 | 30° | Knockback 8. **Wall Slam:** a target that meets a wall at 1.2 m/s or more within 0.9 s takes 25% of the hit again |
| Buzz Saw | RoboRage | 51 per second | Continuous, no energy | 0.08 | 30° | **Bite:** damage rises the longer it stays on the same robot, up to +30% after 1.5 s; any break starts over |

#### Add-on weapons (Secondary button)

An add-on weapon is a smaller, auxiliary version: **35% of the weapon's damage and effect strength**, and it costs
top speed by weight (Light 2%, Medium 4%, Heavy 6%). With two add-on weapons fitted, Secondary fires both
(with one at each end, the end facing the opponent, section 7n).
An add-on never uses the last of the energy a base weapon needs for its next strike (`Simulation.KeptBack`; only Bolt's claws use
energy). Before this rule a flamethrower drank everything the claws live on, and Bolt lost most fights with one fitted.
The reach below is the least a weapon has: on a robot whose model reaches further, it hits as far as the model does, and a
weapon carried at the back hits behind the robot (section 7n).

| Weapon | Class | Full damage | Rhythm | Reach past the front (m) | Arc | Effect (full) |
| --- | --- | --- | --- | --- | --- | --- |
| Sledge Hammer | Heavy | 102 per hit | 0.45 s wind-up, 1.8 s cycle | 0.45 | 36° | Knockback 7. **Interrupt** (as the base hammer) |
| Flamethrower | Medium | 45 per second | 18 energy/s (regen 15/s) | 2.0 | 30° | Burn 10/s for 2 s; ignores 20% of armour |
| Chainsaw | Medium | 37 per second | No energy | 0.15 | 40° | Slows 25% (the only slowing weapon) |
| Electric Shocker | Light | 72 per hit | 0.15 s wind-up, 2.0 s cycle, 25 energy | 0.4 | 40° | Stun 1.0 s (the only stunning weapon) |
| Spinning Blade | Medium | 48 per second | No energy | 0.15 | 140° (the disc's front edge) | Repeated small knockback. **Gyro:** the carrier takes 40% less weapon knockback but turns 20% slower (not scaled down as an add-on) |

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
| Wrap Armour | Medium | Both sides and rear | 95% | 2,600 | -1% |

So a robot with a Front Shield hit from behind takes x1.5 damage with nothing soaked, while the same hit on its
shielded front does x1.0 with 65% soaked: about four times less.

**Add-on rules** (`GameData.ValidateAddOns`, checked by the server): at most 2; each within the robot's add-on capacity
(Light < Medium < Heavy) and with a model made for that robot (section 7n); no add-on twice. Any mix is allowed: two weapons, two shields, or one of each.

**AI:** Normal and Hard bots sometimes go round to the target's side or rear (more often when it has a Front Shield).

Balance targets and results (`Docs/balance/balance-report.md`, 30,400 AI fights on 23 Dec 2026, Normal and Hard AI in an even rotation):
- **Robots without add-ons win between 48% and 53% against the roster** (target 40-60%). Each was tuned mostly through its own
  weapon. The most lopsided pairings are Bulwark against Anvil
  and RoboRage, Anvil and Bolt (31% each).
- **The Flip Wedge was retuned on 23 Dec 2026.** Bulwark beat Anvil only 14% of the time: the hammer reaches 0.45 m and throws, the
  wedge reached 0.08 m, so Bulwark landed 8 of its 17 swings a minute. It now reaches 0.15 m and hits for 44 instead of 64.
  Tried and left out: a steadier Bulwark (it then beat everyone else), and bots saving the flip for the hammer's wind-up.
- **Saws and blades were retuned on 23 Dec 2026.** Bots used to press their attack button afresh at every decision, letting go now
  and then, and each time RoboRage's saw lost its bite. That hid how strong it was: with the button simply held, as any player
  would, RoboRage won 89% of its fights even at three quarters of its damage. Bots past Easy now keep a saw or a blade running from just before it touches, and hold it while
  it bites; the Buzz Saw went from 96 to 54 (now 51) per second (its bite from +40% to +30%), the Spinning Blade from 60 to 48 and the
  Chainsaw from 43 to 40 (now 37).
- Add-ons against the others on the same robot (target 40-60%, no must-have): Chainsaw 60%, Spinning Blade 58%, Flamethrower 57%,
  Electric Shocker 50%, Sledge Hammer 44%, Front Shield 44%, Wrap Armour 37% (alone; see the pairs).
- **Pairs** (`Docs/balance/pairs-report.md`, `BalanceSim 2 --pairs`): Wrap Armour is in the three strongest. The weakest are those that
  send a weapon to the robot's back: bots hardly ever land a hit with it. More damage for rear weapons was tried, up to double,
  and changed nothing, so there is no such rule.
- Average fight lasts 73 s (target 60-120 s); every fight ends by knockout.
- Damage lands 72% on fronts, 18% on sides and 9% on rears in AI play; human players should flank more.

**Known limits:** AI fights are close to damage races, so small number changes swing single matchups. Human playtests in Phase 2 decide final numbers.

### 5. Arenas and hazards

**Where robots start.** A duel starts on the painted pads, player on red, rival straight across on blue: 7.28 m either side of the
middle (west and east) in Scrap Yard and Furnace Pit, 8 m (south and north) in the Cage; Substation has no pads, 6 m south and
north. Training and trials keep the dummy at its post 6 m north, with room all round it: the dodge courses are laid out for it.

| Arena | Hazards | Cycle (idle / warning / active) | Damage |
| --- | --- | --- | --- |
| Scrap Yard | Edge spikes all round (1.2 m band) | 4 s / 1 s / 1.5 s | 120 per second, pushes toward the centre |
| | Two floor-blade strips | 5 s / 1 s / 2 s, offset | 160 per second |
| Furnace Pit | Edge spikes | 4 s / 1 s / 1.5 s | 120 per second |
| | Four flame vents firing in turn | 5 s / 1 s / 2 s | 140 per second plus burn |
| Substation | Edge spikes | 4 s / 1 s / 1.5 s | 120 per second |
| | Four floor grids (3.2 m square) in the corners, live in diagonal pairs (north-east with south-west, 4 s later the other two) | 5.5 s / 1.2 s / 1.3 s | 100 per second, a throw off the grid and a jolt |
| | The coil, a round plate 3 m across in the middle | 9 s / 1.5 s / 1 s | 110 per second, a harder throw and a jolt |
| Championship Cage | Two hammers on swing arms over round plates (3 m across) by the east and west walls, slamming in turn about 3.4 s apart | 5.3 s / 1.2 s / 0.35 s | 220 per second (about 75 a slam), a throw off the plate and a 0.5 s daze |
| | The pit, 4.4 m square in the middle: shut, then opens 45 s into the fight (3 s warning) and stays open | once | A robot that falls in is out at once |

**Electric floor (Substation, 13 Dec 2026).** A live grid or the coil hurts, throws the robot off it and jolts it still for
0.6 s, once a discharge: after a jolt the robot cannot be stunned again (by the floor or a weapon) until the discharge is
over, so the floor never stun-locks. Two grids are never live with the other two, so there is always a corner to fight in.
Bots keep off live and warning grids and steer away from the coil (out from the middle, not toward it as from other
hazards; Hard bots move early). In bot fights the floor does about 7% of the damage (`SubstationTests`). The Circuit's
Live Wire (Volta) and Blackout (Sparky) are fought here; Quick Match, Practice, the Gauntlet and the daily challenge pick it
like the others. Online, an arena crosses the wire by its place in the list, so the protocol is now version 12.

**Championship Cage (13 Dec 2026).** The fourth duel arena, for title fights: no spikes, just the cage. Two hammers slam
down on plates by the side walls in turn (never both at once); a slam hurts, throws the robot off the plate and dazes it
once, so a hammer is a punish, not a killer (in bot fights the hammers do about 1% of the damage). The pit in the middle
is shut for the first 45 seconds, warns for 3 (the doors slide apart, the flame jets fire and the HUD calls THE PIT IS
OPENING!) and then stays open: a robot whose middle goes over the hole falls in and loses at once, with no Final Blow
(the results say "into the pit"). In training the dummy's pit lifts the robot back to its start instead. Bots keep
off the plates and, from 2.5 s before the pit opens, round its rim (Easy bots cut it closest), so they never drive in on
their own; a robot only falls if it is pushed or driven there (`CageTests`). The Circuit's Steel Boss and Titan Boss are
fought here; Practice, Quick Match, the Gauntlet and the daily challenge pick it like the others (Hazard Storm leaves the
pit's time alone). A robot that fell crosses the wire in its flags, so the protocol is now version 13.

Hazard state depends only on fight time, so phone and server always agree. Every hazard warns for at least 1 s (`Hazards_always_warn_for_at_least_one_second`).

**Octagon walls (16 Dec 2026).** Scrap Yard and Furnace Pit are octagons, as the owner built them: four more walls cut the
square's corners off, each 10 m from the centre like the others (`ArenaDef.Octagon`). Robots stop at the corner walls and
bounce off them like the straight ones (a Piston Ram's wall slam counts there too), the edge spikes run along all eight
walls, and bots measure their distance to the nearest of the eight. Wreck pieces, the Final Blow's staging and the wall-hit
sound follow the same walls. The Substation and the Cage stay square. `OctagonTests`.

**The owner's venues (16 Dec 2026).** Scrap Yard and Furnace Pit are now the owner's finished arenas
(`ArtSource/OwnerArtPacks/Arenas/models/<Name>/<Name>.blend`): floor, octagon walls, stands, crowd, floodlights and the logo, with the owner's
own textures and materials. The owner built them to the game's hazard layout, so the game drives their moving parts: the edge
spikes (sunk in the floor as modelled) peek out in the warning and stab up when live, Scrap Yard's six saws rise out of their
slots and spin, and Furnace Pit's grates rattle in the warning and swing open on their hinges while the flames come up
through them. The hazard glow is drawn over the floor as before (along the eight walls for the spikes). Since 21 Dec 2026
all seven arenas are the owner's (Appendix H); the arena kit that stood in for them was removed on 22 Dec 2026.

| Arena | Light |
| --- | --- |
| Scrap Yard | Cool night light with blue fill |
| Furnace Pit, the Foundry | Warm light with orange furnace glow |
| Substation | Cold teal night with cyan light at the pylons; arcs jump between their terminals every few seconds, and down into the coil when it fires |
| Championship Cage | Dark arena with blue light; four flame jets on the far wall (a sweep every 9-15 s, all at once as the pit opens and on a pit knockout) |

Hazards read the same everywhere: the floor flashes yellow during the 1 s warning and glows red while active. The
Substation's grids and coil crackle on and off with stray sparks in the warning; live, they blaze white-cyan with arcs jumping
across them, a flash of light and a zap. The Cage's hammers wind back and shake in the warning, then slam onto their plates
(shockwave, dust, sparks, a camera shake), and its pit is covered by two steel doors that slide apart.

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
opponent's, red when it is yours), badges under each health bar (the menu kit's metal tab with the part's icon, its name and a warning strip in amber when damaged, blinking red when failing, white while acting up; only damaged areas show, two to a row), a gauge for each shield add-on at the start of the status row under the name (the add-on's picture and a blue bar for what it can still soak, amber under 30%, a red flash when it breaks, then greyed out),
smoke and sparks from the area, and its own sound. Bots aim for the sides more often once the opponent's drive or power pack is
damaged.

### 6c. Parts

Every robot has a part in each of the four areas (`PartCatalogue`). A new robot comes with its stock parts (no bonus). Parts
change stats only, never the model. A part can be taken out (it goes to the inventory, worn as it is) and another fitted from the
inventory; a robot with an empty area cannot fight. Parts fit by drive and weight, or by base weapon:

| Area | Families (what they fit) | Bonus per tier |
| --- | --- | --- |
| Weapon mechanism | Claw Coils (Shock Claws), Lance Spring (Spike Lance), Fork Rams (Lifter Forks), Hammer Actuator (Sledge Hammer), Wedge Hydraulics (Flip Wedge), Ram Piston (Piston Ram), Saw Spindle (Buzz Saw) | Base weapon damage and speed |
| Drive | Hub Motors (light wheeled), Heavy Hubs (heavy wheeled), Torque Drive (heavy tyres; called Track Drive before 17 Dec 2026, same parts), Sprint Gearbox (any standard wheels, Uncommon up) | Speed and acceleration |
| Power pack | Compact Cell Pack (light), Power Cell Bank (heavy), Capacitor Bank (any, Rare up) | Energy and its regeneration |
| Armour | Light Plating, Heavy Plating, Reactive Plating (heavy tyres, Rare up) | Armour and health |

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
a panel of five sets, both corners, eight seeds), the two shields together, which then had the highest power rating on every robot,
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
results (a tap skips it) and then stands high on the screen above the results panel. The camera picks a side with no
other robot in the way, and looks higher when a weapon is held up, so nothing stands behind VICTORY or DEFEAT. The Scrap Yard and
the Furnace Pit have no stands behind the fight camera (towards -z), so the pose, the finishing moves and the showdown are
filmed away from that side where they can be (`ArenaView.Bare`). Not after a forfeit or in training.
Poses cross the wire with the paint; each rival style has its own.

**Move the buttons** (Settings > Controls). The fight's attack, add-on and boost buttons can be dragged where the thumbs
rest; each place is saved as it is dropped, kept on screen and out of the joystick's side, and scales with the control
size. Reset puts them back.

### 6h. Scrap Rumble

Built 6 Dec 2026, against bots (Mode select ▸ Brawls ▸ Scrap Rumble). Our own name: "Royal Rumble" is a trademarked wrestling event.
Every robot for itself; the rules are in the shared simulation (`Combat.Rumble`, `RumbleRules`), so a rumble replays exactly
and a server could referee it. The simulation takes 3 to 8 robots; the game uses **six**: the player and five different
named rivals, each in one of their own robots built to the player's power (like Quick Match), at Quick Match's skill with
every other bot a step easier when that would be Hard.

**The Scrapheap**, the rumble's own arena: 28 × 28 m (the duel arenas are 20 × 20), two spinning-blade strips and two flame
vents on the diagonals, no robot ever starting or landing on a hazard.

**Drop-ins.** The player and the first rival start at the centre line. The other four come in one every **9 s** (0:09, 0:18,
0:27, 0:36), each at the free spot furthest from everyone and clear of hazards and pits, shown on the floor 3 s before it
lands. With one robot or none left in the arena, the next one comes within 3 s.

**Out.** A robot is out when destroyed or when it is driven over a pit. The pits open along every wall from **80 s** (never
sooner than 15 s after the last drop-in), after a 3 s flashing warning, and widen over 45 s to **6.8 m** in from each wall,
leaving a floor of 14.4 × 14.4 m with every hazard still on solid ground (wider pits ended rumbles no more often). A robot
going out is the knockout of the last robot that hurt it in the 6 s before (fire and wall slams count).

**Keeping it fair to the robots that started early** (without these the late arrivals won far more than their share):
- the two that open the rumble start with **15%** more health (the mode's card says so);
- a knockout repairs its scorer by **50%** of its full health;
- each drop-in repairs every robot already fighting by **30%**;
- a robot unhurt for 3 s patches itself up by 1.5% a second, up to 80%, until the pits open;
- bots pick targets by distance, keep the one they have, and turn on whoever just hit them; they never gang up on the
  weakest (that made the starting pair lose most).

**The end.** The last robot in wins and strikes the Final Blow if it destroyed the last one; when the last one fell, there is
no Final Blow. At 3:30 the robots still in are placed by health left, then damage dealt. Places run from 1st to 6th in the
order robots went out. Once the player is out, their place is settled and they **spectate** the rest of the fight as it
happens: a bar along the foot of the screen names the robot being watched (the one doing best, or another picked with **Next
robot**) and how many are left; the fight controls, energy meter and their own damage badges go. **Leave** (two taps, or
Leave in the pause menu, which asks first) fights the rest out of sight at once: the robots leave the arena, the HUD and the
kill feed go, there is no podium and the results say only "Knocked out", with no standings, so who won and anyone's place
stay unknown. The player is still paid for their own place, as if they had watched (`PracticeSession.LeaveWhileOut`).

**The podium** (`RumblePodium`). When the last robot is standing, three steel steps rise out of the arena floor, third and
second drop onto theirs (patched up enough to stand, lost plates still missing), the winner lands on the top step and strikes
its victory pose. Each step shows its place in gold, silver or bronze trim and one, two or three lamps on its front, so no
text is needed; behind the results the camera keeps the podium high on the right, clear of the standings and the panel. A tap
skips it.

**Rewards** (tuning keys `rumble.first_coins`, `second_coins`, `third_coins`, `other_coins`, `knockout_coins`): 1st **70** coins, 2nd 45, 3rd 30, 4th to 6th 15, plus **8** for each knockout (at
most 5 paid); never more than twice a Quick Match win against a bot, which also costs repairs. XP as Quick Match (30 for a
win, 15 otherwise). **No lasting damage**, no first-win doubling and no streak; daily missions count it. The profile keeps
rumbles played, won and knockouts apart from the duel record.

**In the fight:** the HUD's right-hand frame follows the opponent nearest the player (after the player is out, the robot doing
best); ROUND gives way to "N LEFT"; names and small health bars float over the other robots in their corner colours (red is
always the player, then blue, yellow, green, purple, cyan); damage numbers only for hits the player deals or takes;
call-outs for drop-ins, the player's knockouts, others going out and the floor giving way. A robot dropping in falls the last
9 m with dust, a shockwave and a thud; a destroyed one smokes and sinks away; one in a pit tips over the edge and falls.
**Results:** the place ("3rd of 6"), knockouts and a standings card of all six with their knockouts (or only "Knocked out"
after leaving while out). Name tags bunched together are stacked clear of each other, and those of robots off the top of the
screen are stacked downward from below the HUD's frames.

A drop-in landing out of the picture gets an arrow at the screen's edge pointing the way to it, in the robot's corner colour
("DROP-IN", or "YOU LAND" for the player's own), as long as the spot is shown (`NameTags.Pointers`).

**Balance** (`DotNet/BalanceSim N --rumble`, Docs/balance/rumble-report.md, 6,000 bot rumbles of 3 to 8 robots, 23 Dec 2026):
six-robot rumbles last 173 s on average and 84% end by knockout. The starting pair, which the player is always in, wins 20% and 19%
against a fair 20% (13 to 14% before drop-ins came every 9 s instead of 12 and the openers got their 15%). The last ones in still win a little more than their
share. **Crowd numbers** (`RobotDef.CrowdDamage`, Scrap Rumble only): the share of every hit a robot takes, because a crowd suits some
far better than a duel. RoboRage 77%, Yard Dog 90%, Riveter 97%, Bulwark and IronCrusher 120%, the others 100%. With them every robot
wins 0.97 to 1.09 of its fair share; before, RoboRage won 0.46 and IronCrusher 1.32. The mode's card tells the player
that crowd specialists take bigger hits, and `RumbleTests` plays 480 rumbles to keep it so.

### 6i. King of the Hill

Built 12 Dec 2026, against bots (Mode select ▸ Brawls ▸ King of the Hill). Four robots, every one for itself, in the Scrapheap: the
player and three named rivals, built and skilled exactly as for Scrap Rumble. The rules are in the shared simulation
(`Combat.Hill`, `HillRules`), built on the rumble's drop-ins, so a fight replays exactly.

**The hill** is a ring of 3.2 m radius, glowing on the floor with a light above it. A robot whose centre is inside it, **alone**,
scores a point a second; two or more inside and nobody scores. **First to 30** wins; after **3:00** the most points win (ties
go to knockouts, then damage dealt). Everyone starts in a corner facing the middle, where the hill starts. Every **40 s** the hill
moves to another of five spots (the middle, north, south and two opposite corners, all clear of the blades and vents); the
next spot pulses on the floor for 5 s first. The ring shows who holds it in their corner colour, white-gold while nobody does,
and flashes red and white while it is fought over.

**Wrecks come back.** A robot destroyed is credited to whoever hurt it last (as in a rumble; the scorer gets 30% of its health
back), smokes and sinks away, and drops back in **5 s** later at full health with its points kept, at the free spot furthest from
everyone and from the hill (the rumble's drop-in, shown on the floor 3 s ahead). No pits, no Final Blow; the robots that rest
patch themselves up a little, as in a rumble.

**Bots** go for the hill: one off the ring makes for it, swinging at whatever is in reach on the way, unless its target is
fighting for the hill or has just hit it; on the ring it sits in the middle until someone comes; a Normal or Hard bot heads for
the next spot in the last 3 s before the hill moves. They pick targets on or near the hill first. In 12 bot fights the hill was held
alone about 40% of the time and the leader reached 18 to 30 points (`HillTests`).

**In the fight:** the round label reads FIRST TO 30; a points board under the clock shows each robot's points as a bar in its
corner colour, the leader's number in gold and the holder's entry pulsing; call-outs when the player takes the hill, loses it to
a fight, when someone else holds it, when it moves, when anyone is 5 short, when the player is wrecked ("BACK IN 3" counts down)
and back. When the player waits to drop back in, the camera watches their landing spot and the hill; off the hill with nobody near,
it keeps the hill in the picture, and an arrow at the screen's edge points to the hill when it is out of the picture. The kill feed
lists knockouts and wrecks. **Results:** the place ("1st of 4"), hill points, knockouts and a standings card with everyone's
points; the podium as in a rumble.

**Rewards** (tuning keys `hill.first_coins`, `second_coins`, `third_coins`, `other_coins`, `knockout_coins`): 1st **65** coins,
2nd 40, 3rd 25, 4th 15, plus **5** a knockout (at most 5 paid), less than a rumble's because wrecks come back. XP as Quick
Match, **no lasting damage**, no first-win doubling, no streak. Daily and weekly missions count it (but not the rumble-only
missions), mastery counts it by place like a rumble, and the profile keeps hill fights played and won and the best points.

### 6j. Push Out

Built 12 Dec 2026, against bots (Mode select ▸ Brawls ▸ Push Out). Four robots, every one for itself, on **the Plate** (a bare yard
floor, 24 m across, with no hazards): the player and three named rivals, built and skilled exactly as for Scrap Rumble. The rules
are in the shared simulation (`Combat.PushOut`, `PushRules`), built on the rumble's drop-ins and pits, so a fight replays exactly.

**Nothing hurts.** No damage of any kind reaches a robot or its shields, so there is no Final Blow and no lasting damage. Weapon
blows and collisions only push, a little harder than usual (×1.2), and weapon traits such as a stun, a slow or a drain
still work. The platform has a **drop all round**: 2.5 m in from every wall at the start, creeping in to 6.5 m over two minutes,
so the platform shrinks from 19 m across to 11 m.

**Ring-outs.** A robot whose centre goes over the edge falls. The last robot to push it (driving into it, or a weapon blow)
within **4 s** scores a **ring-out**; a fall with nobody pushing scores for nobody. A robot that falls drops back in **3 s** later at
the free spot furthest from everyone, kept 2.5 m inside the edge. **First to 6 ring-outs wins**; after **2:30** the most ring-outs
win, then the fewest falls. Everyone starts in a corner facing the middle.

**Bots** go round to the target's middle side (between it and the centre), then drive through it toward its nearest edge and
boost into it from close in, swinging whatever is in reach. They keep clear of the edge themselves (Easy least, Hard most), and a
Normal or Hard bot steps aside from a robot charging at it near the edge. In 18 bot fights every one ended on the target, after
about 50 to 75 s, with ten to thirteen falls a fight, nearly all of them somebody's ring-out (`PushOutTests`).

**In the fight:** the drop is dark with a glowing edge (the rumble's pits); the round label reads 6 RING-OUTS; the hill's board
under the clock shows each robot's ring-outs; no damage numbers. Call-outs: RING-OUT when the player pushes someone off, PUSHED
OFF! BACK SOON with a "BACK IN 3" count when the player falls, back in the fight, someone else going over, and anyone one ring-out
from winning. While the player is off, the camera watches where they will land. The kill feed reads "Torque pushed You off".
**Results:** the place, ring-outs ("2 of 6"), falls and the fight's length instead of damage, a standings card with everyone's
ring-outs, and the podium as in a rumble.

**Rewards** (tuning keys `push.first_coins`, `second_coins`, `third_coins`, `other_coins`, `ringout_coins`): 1st **60** coins,
2nd 40, 3rd 25, 4th 15, plus **4** a ring-out (at most 5 paid). XP as Quick Match, no first-win doubling, no streak. Daily and
weekly missions count it (damage missions cannot move in it), mastery counts it by place like a rumble, and the profile keeps
push fights played and won and the most ring-outs in one.

### 6k. Meltdown

Built 13 Dec 2026, against bots (Mode select ▸ Brawls ▸ Meltdown). Six robots, every one for itself, in **the Foundry** (a bare casting
floor 24 m across with the Furnace Pit's look): the player and five named rivals, built and skilled exactly as for Scrap Rumble,
all starting together round the middle facing in. The rules are in the shared simulation (`Combat.Meltdown`, `MeltRules`),
built on the rumble's rules with no drop-ins and no pits, so a fight replays exactly. Six, not the eight first planned: six
robots are already the most a cheap phone can draw (section 7).

**The floor melts.** It is 8 by 8 tiles of 3 m. From 0:15, five tiles melt every 9 s, the outer ring first and then inwards,
but never quite in order (each fight's seed shuffles them within, and a little across, the rings), so islands and channels
open up. A tile **glows** (flashing hazard stripes, faster as it nears) for **3 s** before it melts. Molten metal burns any
robot whose centre is on it for **12% of its full health a second**, whatever its armour, and sets it alight for a moment. The
middle 2 by 2 tiles (6 m square) never melt; the last wave goes at about 1:54, leaving the core to fight on.

**Knockouts.** A destroyed robot is out and placed, as in a rumble. Shoving counts: a robot pushed or struck within 6 s
before it burns out on the melt is the shover's knockout (salvage: a knockout gives back a quarter of the scorer's health).
Last robot standing wins, with the Final Blow when it destroyed the last; after **2:30** the robots still in are placed by
health left. **Bots** keep off the melt and the glowing tiles (Hard bots look 3 s ahead, Easy ones less than a second and
sometimes wander on) and head for the nearest tile that will stay solid. In 36 bot fights every one ended with one robot left,
after 1:00 to 2:07; the melt did about half the damage among Easy bots and about a fifth among Hard ones (`MeltdownTests`).

**In the fight:** the melt is one floor-sized layer (dark crust broken by glowing cracks, a bright rim against solid floor),
a throbbing heat layer over it and the warning stripes: three quads whatever melts, the masks redrawn only when a tile changes,
and a warm light that grows as more of the floor goes. Call-outs: THE FLOOR IS MELTING! at the first glow, GET OFF THE GLOW!
when the player is on or next to tiles about to go, and someone MELTED!; the hazard warning flashes while the player is on a
glowing or molten tile. The kill feed reads "Torque melted Volta" or "Volta melted". Spectating, leaving while out, the podium
and the standings are the rumble's. **Results:** the place, knockouts and **Burned by the melt** (the damage it did to the
player).

**Rewards** (tuning keys `melt.first_coins`, `second_coins`, `third_coins`, `other_coins`, `knockout_coins`, `fight_seconds`):
1st **65** coins, 2nd 42, 3rd 28, the rest 15, plus **8** a knockout (at most 5 paid). XP as Quick Match, **no lasting damage**,
no first-win doubling, no streak. Daily and weekly missions count it (its knockouts count toward the weekly knockouts, not the
rumble podium), and the profile keeps meltdowns played and won and their knockouts.

### 6l. Boss Brawl

Built 13 Dec 2026, against bots (Mode select ▸ Boss Brawl). **The crew**: the player and two allies (named rivals in their own
robots, built to the player's power), in orange, yellow and pink, against **the Titan**: this week's robot at **1.7 times the
size** (reach, hull and mass grow with it), in blue, called "Titan Riveter" and so on. A new Titan every week, round all eight
robots. The rules are in the shared simulation (`Combat.BossBrawl`, `BossRules`), built on the rumble's rules with no
drop-ins, no pits and no repairs, so a fight replays exactly. It is played in the Scrapheap.

**The Titan.** It has 3.2 times a robot's health, evened out across the eight robots so that every Titan takes the same
damage to destroy, whatever its armour (`Toughness`). Its weapon hits as hard as the robot's own, it moves at 85% of the
robot's speed and is hard to knock about (30% of the knock). Bots drive it at the skill Quick Match would give the player.

**The slam.** From 0:09, whenever a crew robot is within its reach, the Titan winds up a **ground slam**: it stops where it
is, and a red ring 4.6 m across shows where the slam will land, with a closing ring that counts down **1.5 s**. Any crew robot
still inside loses **15% of the Titan's full health** in damage (armour counts as for a normal hit), is thrown out of the
ring and is stunned for 0.6 s. Then it slams again every 11 s. **Enraged** below half health (a slam every 8 s, 15% faster),
**Overdrive** below a quarter (a slam every 6 s, a ring 30% wider); each stage is a roar, a shockwave and the next slam soon
after. Bots get clear of the ring (Hard bots with room to spare; Easy ones sometimes too late).

**The result.** The crew wins by destroying the Titan, with the Final Blow if the player is still in; the Titan wins by
wrecking all three, or by lasting **3:00**. A wrecked crew robot is out; the player then watches the allies (spectating and
leaving as in a rumble; leaving counts as a loss). With a Normal crew against a Normal Titan the crew won about two fights in
three, a Hard crew nearly all, and slams took about 38% of the crew's health (`BossBrawlTests`).

**In the fight:** the slam ring on the floor, a dust-and-shockwave landing with a camera shake, the Titan's health bar on the
right with its stage under the clock (THE TITAN, ENRAGED, OVERDRIVE). Call-outs: GET CLEAR! when the player is in the ring,
SLAMMED! or DODGED!, THE TITAN IS ENRAGED!, OVERDRIVE! WIDER SLAMS!, an ally IS DOWN!, TITAN DOWN!. **Results:** how it went
(brought down in 1:34, or how far down it was), the player's share of the damage, and the crew's shares beside the banner.

**Rewards** (tuning keys `boss.win_coins`, `loss_coins`, `share_coins`, `weekly_coins`, `fight_seconds`): a win pays **70** coins
plus up to **40** for the player's share of the damage; a loss pays 15 plus up to 40 for the share times how far down the Titan
was. The **first win against each week's Titan** pays **150** more, a first win against a Titan adds its **trophy** (eight in
all, shown on its card as "Trophies 3 of 8"), and the fastest win of the week is kept. The trophy and the weekly prize need the
player to have done at least **10%** of the damage (`FairShare`), so nobody is carried to them; the results say so. XP as Quick
Match, **no lasting damage**, no first-win doubling, no streak. Missions count it, and the save keeps Boss Brawls played and won.

### 6m. Knockout replay

Built 14 Dec 2026 (`Combat.MatchRecording`; `PracticeSession.BeginReplay`). A duel against a bot that ends in a knockout can
be watched again: **Replay KO** sits at the top left of the results, opposite Fight stats. Every fight keeps its seed and each
tick's inputs (at most ten minutes, about 0.3 MB at worst); the simulation is deterministic, so playing the inputs back gives
the same fight to the last hit (`RecordingTests`, and autoplay compares the replay's end with the fight's). Only a knockout is
kept: not a points win, a draw, a forfeit, a rumble or brawl, training, or an online fight. A new fight drops the last one.

**What is shown:** from **7 s** before the knockout (or the fight's start), with no controls, energy or pause button; a
**REPLAY** plate with a blinking red light where the controls were, and "Tap to skip" under it. The camera circles the two
robots slowly, low and close, as a broadcast replay would; the last **1.5 s** before the knockout play at **half speed**. Then
the Final Blow as it was played: the timing bar and its needle (no tap prompt), the same rating and the same finishing move
(the second move too, if that was the one played), the wreck and the victory pose. A tap, or Back, skips to the end; either
way it returns to the same results screen.

**Nothing is paid or counted:** the replay runs on its own copy of the fight, pays nothing, saves nothing, counts nothing
toward missions, mastery or the finishing moves, and can be watched as often as the player likes. Analytics:
`replay_watched` (mode, finisher).

### 6n. The sparring dummy

Built 14 Dec 2026 (`Combat.SparringDummy`; Practice ▸ Dummy ▸ The dummy: **Stands still** or **Strikes back**, the default).
The training dummy that strikes back, to learn the other half of a fight: getting out of the way. Training otherwise works as
before (no timer, no knockouts, both robots repaired when left alone, nothing paid, no lasting damage); only the dummy changes.

**How it fights:** it stays bolted to its spot but turns to face the player, at most **110°** a second, slower than any robot
turns, so circling round it works. When the player comes within its base weapon's reach (plus 0.5 m) and the weapon is ready,
it readies a strike for **0.8 s** without turning: its reach lights up **red on the floor**, out past the player's robot,
pulsing faster as the strike comes. Then it strikes (a saw or a flamer runs for 1 s) and rests for 1.2 s. It carries no
add-ons, and its strikes are the robot's real base weapon, with its real damage and effects.

**How each strike went:** **Dodged** (it missed: the player backed off or stepped out of the arc), **Blocked** (a shield took
most of it) or **Hit**; a hit back within **1.2 s** of a dodge, while the dummy's weapon recovers, **punishes** it. Dodges,
blocks and punishes are called out (DODGED!, BLOCKED!, PUNISHED!). The training panel becomes the SPARRING DUMMY panel: the
damage lines as before, then "Dodged · Blocked · Hit", the **run** of strikes dodged or blocked in a row (a hit ends it), the
punishes, and the **best run**, which the save keeps (`SparBest`). A line says what the red means.

No randomness: the same moves get the same strikes (`SparringTests`: the tell comes before the strike, backing off dodges and
a hit back punishes, a front shield blocks, it turns slower than a robot, a drill replays the same). The still dummy behaves
exactly as before. Analytics: the mode is `Sparring`.

### 6o. Team Brawl

Built 22 Dec 2026, against bots (Mode select ▸ Brawls ▸ Team Brawl). **Three against three** in the Scrapheap: the player and two
named rivals in warm colours (red, orange, yellow) against three others in cold ones (blue, cyan, violet), all built to the
player's power, starting side by side at each end. The rules are in the shared simulation (`Combat.TeamBrawl`, `TeamRules`),
built on the rumble's rules with no drop-ins, no pits and no repairs from resting, so a fight replays exactly. Nobody can hurt a team-mate.

**Down, not out.** A wrecked robot lies where it fell, smoking and solid, and does nothing. A team-mate within **3.2 m** gets it
running again in **3 seconds** (2 with both of them there), at **half health** with its shields half mended. While an opponent is
inside the ring too the work stands still; with nobody there it is lost at half the speed it was done. Each robot can be rescued
**twice**; the wreck after that is for good. A knockout still mends 15% of the robot that scored it.

**The result.** A team with nobody running has lost at once, with the Final Blow if the player's team did it and the player is
running. At **3:00** the team with more robots running wins, then the one with more health left, then more damage done.
A player who is out for good spectates (their own team first); leaving then counts as a loss.

**Bots** send the nearest free team-mate to a wreck while the others fight, drive an opponent out of the ring first, finish a
rescue that is nearly done whatever happens, and go for opponents standing by a wreck. Easy ones only go when nobody is close.
The player's team-mates are never Easy.

**In the fight:** a ring in its colour round each robot that is down, a gold band filling it as the rescue goes on, flashing red
while it is fought over; both teams on a board under the clock (health, DOWN or OUT) and how many run on each side; an arrow
marked RESCUE to a team-mate out of the picture; a line in the middle while the player rescues or waits to be rescued.
**Results:** how it went, knockouts and rescues, and both teams with theirs beside the banner.

The victory pose is struck by the player if running, else by the best team-mate still running. In every mode the pose's and
finishing moves' cameras stay inside the arena's walls, going up instead of out (`CameraRig.Cinematic`, `room`).

**Rewards** (tuning keys `team.win_coins`, `loss_coins`, `knockout_coins`, `rescue_coins`, `fight_seconds`): a win pays **65** coins, a
loss 20, plus **5** a knockout (up to 5) and **8** a rescue (up to 3). XP as Quick Match, **no lasting damage**, no first-win
doubling, no streak. Missions, mastery, the weekend events and the spotlight brawl (7g) count it, a win counts as a brawl won
for flair, and the save keeps Team Brawls played and won and team-mates rescued.

`TeamBrawlTests`: the line-up, going down and being rescued, a contested and an abandoned rescue, two rescuers, the last wreck,
winning, losing, time-up, leaving and the pay; and bots against bots, 80 fights a skill: the player's end won 46, 47 and 41
(Easy, Normal, Hard), fights averaged 2:25, 1:53 and 1:28, about two robots were rescued a fight, and about 30 to 45 of the
80 were won by a team that had been behind.

### 7. Upgrades

| Tier | Max level | Level 1 cost (coins) | Cost to max (coins) | Time to max for an engaged player |
| --- | --- | --- | --- | --- |
| Common | 5 | 400 | about 3,300 | about 5 days |
| Uncommon | 8 | 700 | about 13,900 | about 3 weeks |
| Rare | 12 | 1,200 | about 65,000 | about 3 months |
| Epic | 16 | 2,000 | about 276,000 | long-term goal |

Each level costs 25% more than the last. Upper half of each track also needs Gear Components; all levels need Metal Scraps.

### 7b. Robot mastery

Every robot has ten mastery ranks (`Progression.Mastery`, 12 Dec 2026), earned by fighting with it. Mastery is a record of the
time put into a robot, never power: it changes no number in a fight (Appendix F).

| A match with the robot | Points |
| --- | --- |
| Loss / draw / win | 8 / 12 / 20 |
| Win by knockout | +6 |
| Excellent / Perfect Final Blow (on a win) | +5 / +10 |
| Scrap Rumble | 20 for first, 12 for second or third, 6 otherwise, +4 a knockout (up to 5) |

Points come from every match that counts for the daily missions (Quick Match, Ranked, bot matches, Scrap Rumble, the
Gauntlet) and from the daily challenge; not from Practice, test drives, the First Fight or online test matches. A match left
early earns nothing.

| Rank | Points | Title | Pays (once) |
| --- | --- | --- | --- |
| 1 | 60 | Driver | 150 coins |
| 2 | 160 | Driver | 15 Metal Scraps |
| 3 | 300 | Pilot | 250 coins |
| 4 | 480 | Pilot | 3 Gear Components |
| 5 | 700 | Veteran | 10 Special Cash, 3 Power Cells |
| 6 | 960 | Veteran | 400 coins |
| 7 | 1,260 | Ace | 30 Metal Scraps |
| 8 | 1,600 | Ace | 5 Gear Components |
| 9 | 1,980 | Champion | 600 coins |
| 10 | 2,400 | Master | 30 Special Cash, 1 Weapon Core |

About 120 matches master a robot. Rank 0 is a Rookie. The rank and title show on Home (under the robot), in the versus intro
under the player's robot, on the Gauntlet screen and on the results, which add the points the fight earned; a new rank is
announced with what it paid. The points are tunable (`mastery.*`). Verified by `MasteryTests`.

**Badges and mastery finishes** (14 Dec 2026). Each title has a badge: a bolted steel hexagon like the achievement badges with
rank insignia on a dark plate, one bronze chevron for a Driver, two for a Pilot, three silver for a Veteran, a star over two
chevrons for an Ace, a gold star in laurels for a Champion and a crown in laurels in a gold frame for a Master (drawn by
`ArtSource/tools/make_mastery_art.py`, `Resources/UI/Mastery_1` to `6`). A Rookie has none. The badge is pinned to the corner
of each robot's portrait in the fight, sits before each robot's name in the versus intro and over every robot in the brawls,
so a player sees how long the other side has driven that robot. Two finishes in the paint shop are earned, per robot, by
mastering it: **Candy** at rank 5 (Veteran), a deep lacquer that glows faintly, and **Chrome** at rank 10 (Master), a
mirror: the robot shader fakes a studio for it to reflect (the arenas' own reflection is a dim hall, too dark to make a mirror read), tinted by the paint so the
corner colour, stripes and stickers still read. They change nothing in a fight. Locked ones show the lock and the rank
("Mastery 3/5"); reaching rank 5 or 10 announces the finish. The rank goes into a fight with the paint (`Cosmetics.ForFight`,
never saved with it) and crosses the wire with it (protocol version 15); a mastery finish on a robot not mastered that far is
shown as satin, and a packet that claims one is refused. Bots show ranks up to Veteran (about half of them have one, and a
Veteran may wear candy); each named rival has a rank of their own, Pilot to Master, and the Masters drive in chrome. Until
the backend checks ranks against the save, an altered client could show a badge it has not earned. Verified by
`MasteryLookTests`.

### 7c. Flair: underglows, trails and flags

Built 13 Dec 2026 (`Progression.Flair`; Garage ▸ Paint ▸ Flair). Two more parts of a robot's paint job, seen by everyone in
every fight, online too (they cross the wire with the paint; protocol version 11): an **underglow**, a thin soft rim of
coloured light on the floor round the robot that breathes a little and goes out when it is wrecked, and a **trail**, left
behind only while the robot drives at more than about half its top speed. Like all the paint they change nothing in a fight.
Unlike the rest of the paint they are **earned, never sold**: two are free and each of the others has a goal, so there is
always a next one to work toward.

| Underglow | Earned by | Trail | Earned by |
| --- | --- | --- | --- |
| Amber | free | Dust | free |
| Lime | level 3 | Sparks | level 5 |
| Violet | 10 wins | Steam | 25 wins |
| Magenta | 5 achievements | Neon (in the underglow's colour, else gold) | mastery rank 5 with any robot |
| Ember | 1st in 3 brawls (Rumble, Hill, Team, Push Out, Meltdown) | Embers | 1st in 8 brawls |
| Ice White | mastery rank 3 with any robot | Stardust | 10 achievements |
| Teal | 12 Circuit stars | Flames | 3 Titans beaten in Boss Brawl |
| Gold | 1 Titan beaten in Boss Brawl | | |

Corner red and blue are not underglows: they tell the robots apart. Every colour is drawn about as bright as the next, so a
pale one does not wash out the floor. A newly earned piece is announced in the menus ("New flair: Violet underglow!"), once.
About one bot in three wears a trail, so players see what can be earned; bots never wear an underglow (since 24 Dec 2026), as
round a rival it was taken for a power-up. Trails have their own
particles (up to 150, fewer on Low and Medium), so they never take a hit's sparks away. Verified by `FlairTests`.

**Flags** (14 Dec 2026; Garage ▸ Paint ▸ Flag; protocol version 14). A third piece of flair: a flag on a short steel mast
with a gold knob, at the back of the body and a little left of the middle (so a rear weapon keeps clear of it). The cloth is
a small grid moved every frame: it streams away from where the robot is going, flaps faster and lies flatter the faster it
drives, hangs a little when the robot stands still and twists face-up as real cloth does, so the picture reads from the camera
above the arena and not just its edge. When a robot is wrecked hard enough to lose its weapon, the mast is thrown off with
it. In the garage a steady breeze blows (stronger on the Flair and Flag tabs). The pictures are drawn by
`ArtSource/tools/make_flag_art.py` from the paint shop's own stickers (`Resources/Flair/Flag_<id>.png`).

| Flag | Earned by |
| --- | --- |
| Chequered | free |
| Skull | level 4 |
| Bolt | 15 wins |
| Flame | 1st in 5 brawls |
| Gear | 8 achievements |
| Crown | mastery rank 4 with any robot |
| Star | 24 Circuit stars |
| Wings | 2 Titans beaten in Boss Brawl |
| Target | the last goal of a Knockout Weekend (section 7k) |
| Jaws | the last goal of a Podium Weekend |
| Saw Blade | the last goal of a Damage Weekend |

About one bot in three flies a flag. A new one is announced like the rest ("New flair: Skull flag! Fit it in Garage, Paint,
Flag").

### 7d. Second finishing moves

Every weapon with a finishing move has a second one (`Progression.Finishers`, 13 Dec 2026), earned by landing **5 Final
Blows** (Good or better) with that weapon in matches that count for mastery (not Practice, except the daily challenge). It is
a show only, like the first: the rating, the pay and the result are the same whichever move plays, nothing here can be
bought, and the number of blows is tunable (`finisher.unlock_at`).

| Weapon | First move | Second move |
| --- | --- | --- |
| Sledge Hammer | Iron Rain: three blows | Quake: one blow from on high, so hard the loser bounces off the floor |
| Buzz Saw | Grinder Finale: leans on the saw | Ring of Sparks: runs the saw all the way round it |
| Shock Claws | Thunder Break: current through the claws | Lightning Rod: claws clamped on, lightning from above again and again |
| Piston Ram | Full Pressure: backs off and drives through | Bulldozer: drives it back across the floor (into the wall if there is one), then a last shove |
| Spike Lance | Run Through: a long run-up | Skewered: up on the lance's point, then thrown off |
| Flip Wedge | Sky Toss: flipped end over end | Corkscrew: spun away through the air |
| Lifter Forks | Dead Lift: lifted and dropped | Turtled: lifted and turned over onto its back |
| Flamethrower | Inferno: torched from a little way off | Wildfire: circled with the flame, a ring of fire left on the floor |
| Chainsaw | Cut in Half: saws down through the middle | Timber: three chops from on high |
| Spinning Blade | Shredder: caught and spun round on the blade | Sent Flying: sent tumbling across the arena |
| Electric Shocker | Overload: lifted on the current | Short Circuit: the shocker charges until it shines, then one blast |

- **Earning it:** the results announce it ("New finishing move: LIGHTNING ROD! for the Shock Claws!"). The Profile's
  **Finishing moves** screen shows every weapon's two moves, the Final Blows still needed (a bar) and, once earned, which plays:
  **Take turns** (the default, starting with the new one, so it is seen at once), **First** or **Second**.
- **Bots** play either move (the same on every screen for the same match), so players see what there is to earn.
- The Final Blow's call-out names the move that plays. The analytics events `finisher_unlocked` (weapon, how many earned) and
  `finisher_pick` (weapon, pick) record them.
- Tests: `FinisherTests` (five blows earn it and misses do not count, taking turns starts with the new move and a pick sticks,
  bots use both moves, every weapon in the game has two moves, a damaged save is put right).

### 7e. Menu motion

Built 14 Dec 2026 (`UI.UiMotion`). The menus move, briefly, so the game feels made rather than switched:

- **Screens:** a screen opened slides in from 70 px to the right and fades up over 0.26 s, its own parts (panels, cards,
  buttons; the first ten) fading in one after another 0.03 s apart; going back slides the screen underneath in from the left;
  Home after a fight rises a little from below. Closing a pop-up leaves the screen under it as it was.
- **Pop-ups** (dialogs, notices, the fight stats, pop-up screens): the panel springs open from 86% with a small overshoot,
  0.24 s, as its dim fades up.
- **Buttons and cards** press down to 93% under the finger and spring back when let go (not dims or whole screens, and not
  the fight's own buttons or the pause button, which stay as they were). Messages along the top fade in as well as out.
- Everything runs on unscaled time (it works in the pause menu with the fight stopped) and is over in under half a second,
  so nothing ever waits on it, and autoplay's photographs are taken after it.
- **Reduce menu motion** (Settings ▸ Accessibility, off by default): nothing slides, springs or presses; screens and pop-ups
  only fade in, in 0.12 s.

Button sounds were already on every button (`UiKit`).

### 7f. The Collection book

Built 14 Dec 2026 (`Progression.Collection`; Profile ▸ Collection). Everything in the game that is earned by playing, in one
place, so there is always a next thing to go for and a reason to try every mode. Seven sets, 60 pieces (horns added
17 Dec 2026):

| Set | Pieces | How they are earned |
|---|---|---|
| Robots | 8 | bought in the Shop with coins won in fights (the starter is had) |
| Underglows | 8 | amber is free; the rest by level, wins, achievements, mastery, brawl wins, Circuit stars, Titans (7c) |
| Trails | 7 | dust is free; the rest as underglows |
| Flags | 11 | chequered is free; eight as underglows, three at weekend events (7k) |
| Horns | 7 | the klaxon is free; the rest as underglows (7m) |
| Finishing moves | 11 | a weapon's second finishing move, after 5 good Final Blows with it (7d) |
| Titan trophies | 8 | beating each robot's Titan in Boss Brawl (6l) |

**The screen:** the seven sets down the left, each with its count, a bar with a mark at the half-way point and a red marker
when a prize waits; the chosen set on the right: a line on how its pieces are earned, its two prizes, its pieces six to a
row (picture and name; a missing one dimmed, with a lock and what earns it and how far along, "0/10 wins", "Final Blows 3/5";
a tap says it in full), and the whole book's prize along the bottom. The total collected ("15 of 60 collected · 25%") is at
the top.

**Prizes** (each paid once, ever, when the player taps Claim): **half a set** 150 coins; **the whole set** 400 coins and 10
Special Cash; **the whole book** 1,000 coins and 40 Special Cash. Seven sets, so 4,850 coins and 110 Special Cash in all. A
milestone newly reached is announced after the fight ("Collection: Trails, half done! Claim the prize in your Profile."),
and Home's Profile button and the Profile's Collection button carry a marker until it is claimed. The save keeps the
milestones claimed and those announced (`CollectionClaimed`, `CollectionSeen`). Analytics: `collection_claim` (milestone).

Nothing in the book can be bought with real money; Special Cash only comes as a prize here. `CollectionTests`: the seven sets
and their totals, free pieces counted from the start, progress toward a missing piece, half then whole paid once each, a set
finished at once offering both prizes, and the whole book paying once more and then nothing.

### 7g. The events calendar and the spotlight brawl

Built 14 Dec 2026 (`Matchmaking.EventCalendar`; Choose a mode ▸ Calendar). Everything that changes by the day or the week,
laid out ahead, so a player can see what is coming and plan for it ("Glass Cannons on Friday, I'll bring the Dart").

**The screen:** today and the six days after it, a column each: the day and date; on a Monday a "New week!" plate (the new
Titan arrives, the Gauntlet and weekly missions start again), on other days the week's Titan in small; the daily challenge
(rule icon and name, the rival, their robot and the arena, all known ahead because the challenge is made from the date); the
brawl in the spotlight and what first place pays with the bonus; when the day starts ("Starts in 12h 45m", "In 3 days").
Today's column is lit and plays: **Challenge** and **Brawl** (the spotlight brawl). The time to the next day is at the top;
the calendar's rules along the bottom. The calendar's own icon (`Icon_calendar`) is drawn by `make_menu_icons.py` in the
style of the other icons (bolted steel, hazard stripes, grime).

**The spotlight brawl:** each UTC day one of the five brawls (Scrap Rumble, King of the Hill, Push Out, Meltdown, Team Brawl) is in
the spotlight and pays **half again** its coins (`calendar.spotlight_percent`, 50): each of the five once every five days in
a shuffled order, never the same two days running. Only a bonus: nothing is lost by missing a day, and every brawl pays
as usual. Choose a mode's Brawls card names today's spotlight; on the Brawls page the spotlight brawl's card says so; the
results show "Spotlight +27" among the extras.

`CalendarTests`: the spotlight is always a brawl and never the same two days running, each brawl once in every five days,
the bonus (half again, rounded, nothing on nothing), weeks starting on Monday together with the Gauntlet and a new Titan,
and the seven days ahead.

### 7h. The inbox

Built 14 Dec 2026 (`Progression.Inbox`; Home ▸ Inbox, under the left column, with the count of letters waiting). Letters
give the yard a voice between fights, and a reason to look in at the start of a week. Who writes:

| Letter | When | Gift |
|---|---|---|
| Welcome to the crew (Mags, the crew chief) | once the first steps are done | 100 coins (`inbox.welcome_coins`) |
| What's new in the yard | once per version with new things (`Inbox.NewsEdition`; a new player is not sent the current one) | 100 coins (`inbox.news_coins`) |
| This week in the yard | each Monday: the week's Titan and its prize, the Gauntlet's top prize, the seven spotlight brawls | 50 coins (`inbox.week_coins`) |
| A note from a rival | after the first loss to each of the twelve rivals: a taunt in their own voice | none |
| A rival wants a word | after the first win over each: grudging respect (the bounty is already paid) | none |

A letter is sent once, ever (`InboxSent` keeps every id), newest first; 30 are kept, the oldest read ones going first, never
one with a gift waiting. **The screen:** the letters down the left (who wrote it, its title, when; a red dot while unread, a
coin while a gift waits); the chosen letter on the right with the writer's portrait (the crew chief's is a wrench),
the words and the gift's Claim. A rival's letter is announced after the fight ("Hatchet Hal sent you a letter."). Nothing
in a letter asks for money, and nothing is lost by not reading. The icon (`Icon_mail`, a sealed steel envelope) is drawn by
`make_menu_icons.py`. Analytics: `letter_gift` (letter kind). `InboxTests`: a letter sent once even after it is gone,
newest first, the waiting count (unread or a gift unclaimed), a gift paid once, old read letters dropped but gifts kept,
and a rival writing after the first win and the first loss only.

**Toasts and the top bar (14 Dec 2026):** a message now sits in the room between the player's name and the coin counter,
narrowing to fit (a long one sets smaller on two lines), so it never half covers a counter's number.

### 7i. A controller in the menus

Built 14 Dec 2026 (`UI.GamepadNav`, on the menu router). The fights already took a controller (left stick to drive, A or the
right trigger to attack, B or the left trigger for the add-on, the right shoulder or X to boost); now the menus do too, so a
phone with a controller, or the PC, plays from start to finish without touching the screen.

- **Moving:** the D-pad, the left stick or the arrow keys move the selection to the nearest button that way (straight ahead
  counts for more than off to the side), repeating while held. Lists scroll to keep the selection in view.
- **Choosing:** A (or Enter) presses the selected button; **B** goes back (as Escape and Android's back do); **Start** pauses a
  fight and, from the pause menu, resumes it. B in a fight is still the add-on.
- **Where it starts:** a screen's first hazard-yellow button in reading order (PLAY on Home, Quick Match on Choose a mode,
  Resume when paused); **Cancel** in a yes/no dialog, so nothing is confirmed by a stray press; a screen returned to keeps
  its place (back on Home after Parts Garage, Parts Garage is still selected). The selection never leaves the top layer: a
  dialog's buttons while one is open, a modal panel's own buttons, else the screen and the top bar's Back and Settings.
- **Seen:** hazard-yellow corner brackets round the selection (a gentle pulse, which Reduce menu motion stills), shown from
  the first press and gone as soon as the screen is touched or the mouse is used.
- Settings ▸ Controls says so in one line.

Checked with a virtual controller (`-padnav`: the Input System's own test device pressing real buttons): Home, a screen
and back, Choose a mode, a dialog, the inbox's long list scrolling, and Start pausing and resuming a fight
(`pad_*.png`).

### 7j. Skill trials

Built 14 Dec 2026 (`Core.Progression.Trials`, `TrialRun`, `UI.Screens.TrialsScreen`); the dodge course added 17 Dec 2026, two
more on 23 Dec 2026.
Short drills against the training dummy, each teaching one thing the fights reward, with something to aim for: a score, a
personal best, and bronze, silver and gold. Reached from **Choose a mode** (top left, "Trials n/7", across from the
Calendar) and from **Practice** ("Skill trials", under the opponents).

| Trial | Time | The dummy | Counts | Bronze / silver / gold |
|---|---|---|---|---|
| Dodge | 45 s | strikes back | strikes that miss (a shield taking one is no dodge) | 5 / 10 / 14 |
| Hit back | 45 s | strikes back | hits within 1.2 s of a dodge (the sparring dummy's punish) | 2 / 4 / 6 |
| Damage race | 30 s | stands still | damage dealt | half, three quarters, and 95% of the Hard bot's |
| Dodge courses (Scrap Yard, Furnace, Substation) | 45 s, less 3 s a hit | strikes back | gates reached | half, three quarters and all of a plain driver's |

- **Fair targets.** The dummy, the arena and the rules are the same for everyone (the first robot, bare, in the Scrap
  Yard; the Furnace and Substation courses in theirs). The Dodge and Hit back targets come from a scripted perfect player: the dummy throws 18 or 19 strikes in 45 s and
  all can be dodged with any robot; hitting back after each managed 6 to 19 depending on the robot, so gold (6) is in
  reach of all of them. A trial where the robot decided the result (getting behind the dummy: 0 for the Juggernauts, 19
  for Dart) was tried and dropped.
- **The damage race is set for your robot.** Its targets come from the Hard bot driving the player's own robot, as fitted,
  against the same dummy for the same 30 s in the simulation alone, averaged over 5 runs (one run varies a lot: Bulwark
  540 to 1,440). Worked out once for each robot build and kept. A worn robot gets the same targets as a repaired one.
- **The dodge courses** (`Combat.DodgeCourse`, `CourseView`). The first, in the Scrap Yard: eight gates on the Scrap Yard floor, driven through in
  turn, lap after lap: the south-west corner (in the edge spikes' band), over the west floor blades, then three gates in
  the dummy's face (past its left, straight in front, past its right), over the east blades, the south-east corner and the
  south wall (both in the spike band). About 36 m a lap. Each gate is a hazard-yellow ring with four notches; the next one
  is bright with a ring pulsing out from it, the one after plain, the rest faint, and a chevron in front of the robot
  points the way. A gate reached bursts in sparks with a bleep that rises through the lap ("LAP 2 DONE!" at each lap's
  end). **Every hit costs 3 seconds** off the clock: a dummy strike that lands ("STRUCK! -3 s"; a shield that takes most
  of it blocks it at no cost) or a blade or spike catching the robot ("CAUGHT! -3 s"; one contact costs once however long
  it cuts). The blades warn for a second before they cut and the spikes likewise, and the dummy's reach lights red as it
  readies, so the skill is reading them: wait a moment or go round. The panel shows "Gates: 23 · hits 2 (-6 s)" ("no hits" until the first); the
  reach fan and the dummy's hit zones are hidden here. **Targets** are set for the player's robot as fitted, from a plain
  driver (`DodgeCourse.Drive`: full speed at the next gate, boosting on the straights, never waiting) in the simulation
  alone, the average of six runs that set off 0.7 s apart: one run depended on luck, up to a third more or fewer gates for the
  same robot. Gold is that driver's average; the same driver, waiting now and then for a hazard, gets 15 to 42% further on every course, with
  a light robot or a heavy one (`CourseTests`), so gold is in reach of a careful player with any robot. Built because the sparring dummy alone barely threatens a robot that keeps moving (its
  weapons reach 1.3 to 1.9 m): tried first with pads to hold in its reach, which a plain driver beat by simply taking
  the hits, so the timing moved to the hazards, which warn and can always be waited out.
- **The Furnace course** (eight gates, about 43 m a lap) runs clockwise over all four flame vents, which fire in turn, by the west and east walls, the dummy's face and the middle. **The Substation course** (nine gates, about 57 m) crosses the four floor grids and
  the coil; every gate but the coil's stands on safe floor, so there is somewhere to stop until the floor is dead (with the
  gates on the grids themselves, waiting only got the robot hurt).
- **The screen** has two tabs, Drills (three cards) and Dodge courses (four), with how many golds are won on each. A course's card
  shows its plan, drawn from the arena and the gates themselves (`UI.CoursePlan`): the floor, its hazards and the way round.
- **The Cage course** (23 Dec 2026; ten gates, about 48 m) is a figure of eight through both hammers, crossing twice a lap over the pit's
  doors, which stay shut for the 45 seconds a course can last. The hammers' blows are short, so timing them gains less than on the
  other courses (about 8 to 10%) and gold asks for 95% of the plain driver's average instead of all of it.
- **The ghost** (`Combat.CourseGhost`, `GhostView`, 23 Dec 2026). A see-through copy of the player's robot drives the course beside it: that
  robot's best run (blue), or the gold pace (gold) until it has one, the slowest of the runs behind the targets that still wins gold. It touches nothing
  and fades out close to the player's robot. It is timed by the clock used, hits counted, so being level with it is being
  level on the score: a hit sends it three seconds ahead, and it waits where it was hit itself. Each gate says how far ahead or
  behind the player is, and the panel says who is raced. The switch is under the course cards. Each robot has its own ghost on each course; the profile
  keeps the last eight (about 2.5 KB each), and damaged ones are dropped on loading.
- **Medals pay once each**, the first time they are won: bronze +50 coins, silver +100 coins, gold +2 Power Cells (a
  jump straight to gold pays all three). 21 medals, 1,050 coins and 14 Power Cells in all. Nothing to buy, no energy, no
  limit: a trial can be played again any time for a better best.
- **In the fight**, the training panel becomes the trial's: time left, the score, the three medals lighting up as they
  are reached, and what to do. The fight clock counts down the trial's time. At zero ("Time!") the fight stops (a strike
  in the air is judged first) and the result comes up over it: the medal (it pops in, unless Reduce menu motion is on), the
  score, a new best, the targets, what was paid or how many more the next medal needs; **Try again**, **Trials** or
  **Home**. Leaving from the pause menu records nothing.
- Saved in the profile (`Trials`: each trial's best score and best medal); analytics `trial_end` (trial, robot, score,
  medal, new medals).
- Checked with `-trials` or `-trial <id>` (autoplay plays each trial in turn, or that one; with `-samerobot` it keeps its robot and races its own ghost; with the Hard bot driving and logs the score, targets, medal
  and pay) and in the screen tour (`screen_trials`, `screen_trials_courses`, `screen_trials_some`, `screen_trial_result_gold`,
  `screen_trial_result_none`, `screen_practice_trials`).

### 7k. Weekend events

Built December 2026, finished 17 Dec 2026 (`Matchmaking.Weekend`, `UI.Screens.WeekendScreen`; Home ▸ Weekend event). Something
to look forward to at the end of each week, played in whatever mode the player likes, with nothing lost for missing one.

| Event | Counts | Goals | The flag |
| --- | --- | --- | --- |
| Knockout Weekend | robots knocked out: a duel won by knockout, each knockout in a brawl, a Titan brought down | 2, 4, 7, 11, 16 | Target |
| Podium Weekend | brawl podiums: 3 for first, 2 for second, 1 for third (a Titan beaten counts as first) | 3, 7, 12, 18, 25 | Jaws |
| Damage Weekend | damage dealt (a fight deals about 2,400: the flag in about 20 fights) | 5,000 to 48,000 | Saw Blade |

- **When:** Friday 00:00 to Sunday 24:00 UTC, the three events in turn, so each one and its flag come back every third
  weekend. Points count in every mode against bots and in the daily challenge; not in Practice, test drives or fights left
  early. Points start again each weekend (goals are paid as they are reached, so nothing is left to claim).
- **Pay:** goal 1 +100 coins, goal 2 +2 Power Cells, goal 3 +200 coins, goal 4 +3 Power Cells, goal 5 the event's flag
  (`Flair.Need.Event`; fitted in Garage ▸ Paint ▸ Flag). A flag already won pays +5 Power Cells at goal 5 instead. On the
  weekend a flag is won, its goal keeps showing the flag ("Won this weekend!"); the next time round it shows Power Cells
  (`WeekendState.FlagWeek`).
- **The screen:** the event running (or the next one, with "Starts Friday, in 1d 12h"), what counts, the points ("28,000
  damage of 48,000", "Every goal reached: 53,000 damage" once all five are paid), a track with the five goals, what each
  pays and which are reached; the flag on the right, the event flags won (of 3) and the next three weekends. Home's Weekend
  event button carries a "!" while an event runs with goals left; the calendar (7g) shows each weekend day's event.
- **Telling the player:** the crew chief's letter when an event starts (inbox, 7h, no gift: the event pays); the results'
  extras ("Weekend damage +2,179"); a toast for each goal reached and for the last.
- Saved in the profile (`Weekend`: the week, points, goals paid, event flags won); analytics `weekend_goal` (event, goal,
  flag).
- **Trying it on a weekday:** the Developer tab's clock (Clock: skip a day, on the developer profile only), or autoplay's
  `-days n`, which runs the game's clock n days ahead for the whole run (`-quickmatch -days 2` on a Thursday plays
  Saturday's event and shows the points on the results). The screen tour (`-screensshot`; `-only trial,mode_` takes just the pictures whose names contain one of those) moves the clock itself and
  photographs a Wednesday with the next event (`screen_weekend_soon`), a Saturday three goals in (`screen_home_weekend`,
  `screen_weekend_live`, `screen_calendar_weekend`) and a Sunday with every goal and the flag won (`screen_weekend_done`),
  then puts the clock back.

`WeekendTests`: Friday to Sunday and the three events in turn, goals paid once and in order (two at once from a big fight),
the flag kept and shown on the weekend it was won, Power Cells for it the next time round, weekdays counting nothing, and
event flags unlocking only when won.

### 7l. Colour-blind friendly colours

Built 17 Dec 2026 (`GameSettings.ColourBlind`; Settings ▸ Accessibility ▸ Colour-blind friendly colours, off by default).
A duel's red and blue corners are already told apart with any colour blindness, but the brawls put up to eight robots in
eight colours, and Boss Brawl's crew three more. Several of those run together for a colour-blind player: in the standard
set, blue and purple are almost the same colour to a protan. The setting changes the robots' colours from the next fight;
the robot bodies, name tags, King of the Hill bars, kill feed and results standings all follow (they all read
`PracticeSession.CornerOf`).

| Seat | Standard | Colour-blind friendly |
| --- | --- | --- |
| You | red | red (unchanged: the HUD frame and the gate stay yours) |
| Opponent, then the brawl's others | blue, yellow, green, purple, cyan, pink, light grey | blue, yellow, sky blue, reddish purple, bluish green, white, steel grey |
| Boss Brawl crew (the Titan blue) | orange, yellow, pink | orange, yellow, reddish purple |
| Team Brawl: your two team-mates | orange, yellow | orange, yellow |
| Team Brawl: the other three | blue, cyan, violet | blue, sky blue, bluish green |

The others are Okabe and Ito's colours, a set made for colour-blind readers. Orange, their eighth, came too near the
player's red for a deutan and was swapped for steel grey. `Tools/colour_check.py` shows each set as a protan, a deutan and a
tritan sees it (Machado, Oliveira and Fernandes 2009, full strength) and measures the closest two apart (CIELAB; under about
10 is hard to tell):

| | Standard: closest two | Colour-blind: closest two | Your red to the nearest (colour-blind set) |
| --- | --- | --- | --- |
| Protan | 2.2 (blue, purple) | 16.7 | 32.1 |
| Deutan | 8.8 (cyan, pink) | 16.7 | 37.0 |
| Tritan | 12.2 (green, cyan) | 16.1 | 64.5 |

A Team Brawl's six on their own: at least 16.1 apart in the colour-blind set (4.3 in the standard one, blue and violet to a protan), and
your red at least 22.1 from the rest.

Beside the setting, a row of eight swatches shows the colours it gives, the player's first. Hazards already differ by shape
as well as colour (Appendix C, section 3). Checked with autoplay's `-colourblind` (the setting on for that run only, the saved one
untouched) in a Scrap Rumble, a Boss Brawl and the screen tour (`screen_settings_access`).

### 7m. Robot horns

Built 17 Dec 2026 (`Flair.Horns`, `Customisation.HornId`; Garage ▸ Paint ▸ Victory). A fourth piece of flair, and the first
that is heard: the robot's horn sounds when it wins (0.45 s into its victory pose, once the arena's own horn has died away;
on the Rumble podium, the winner's) and at each knockout it scores in a brawl (Scrap Rumble, Hill, Team Brawl, Push Out, Meltdown, Boss
Brawl; panned to where it happened, and never two at once, so a busy brawl does not turn into a traffic jam). Opponents hear
it, online too: it crosses the wire with the paint (protocol version 16). Every robot has the klaxon from the start, old saves
included; "None" keeps the robot quiet.

| Horn | Sound (from the recordings) | Earned by |
| --- | --- | --- |
| Klaxon | the old "a-oo-gah": the truck horn sped up, its pitch winding up and down | free |
| Twin Beep | a car's two-note horn, twice: the clean air horn at two pitches a major third apart | level 6 |
| Steam Whistle | the air horn pitched up into a three-pipe chord that slides up, over a steam swoosh | 40 wins |
| Two-Tone | a works lorry's high-low horn: the air horn with the hockey buzzer's edge under it | 1st in 12 brawls |
| Foghorn | one deep, rough note: the truck horn at half speed (about 54 Hz) | 14 achievements |
| Fanfare | the air horn played as a rising four-note call | 36 Circuit stars |
| Titan Horn | both air horns and the truck horn slowed into one huge low chord | 4 Titans beaten in Boss Brawl |

Each is a little beyond the flag earned the same way, so there is always one more to go for. Horns are never sold. Half the
bots carry the klaxon, the other half an earned horn. A new one is announced after the fight ("New horn: Foghorn! Fit it in
Garage, Paint, Victory") and has its own set in the Collection book (7f).

**The Victory tab:** the four poses in a row, then the horns four to a row, each drawn as its own loudness over time (bars
read from the sound itself: the beep's two blips, the foghorn's long slab). Tapping a horn sounds it, a locked one too, so it
can be heard before it is won, with what earns it. Tapping a pose plays it with the robot's horn.

**The sounds** are mixed by `ArtSource/audio/make_horns.py` from licensed recordings already in `ArtSource/audio/raw/`, as
every sound in the game is: the Mixkit truck horn (#720) and hockey buzzer (#941), the steam swoosh (#1458), the arena's
Pixabay air horn and a second, cleaner Pixabay air horn (waitwhatimsignedin, air-horn-273892), all credited in Appendix G.
Each recording's steady part is held as long as a note needs (crossfaded into itself), re-pitched like a tape played
faster or slower, cut into notes, layered, lightly overdriven and put in the same small hall as the other sounds. It is
plain Python with nothing to install (`build_audio.py` needs numpy); `build_audio.py`'s credits list includes the horns'
recordings. Run it to remake `Resources/Audio/horn_<id>.wav`; it prints each horn's length (1.0 to 2.0 s with the hall's
tail) and level.
`FlairTests` cover the horns' needs, the klaxon for everyone, the wire (a horn past the list is refused) and the bots' horns;
`CollectionTests` the seventh set.

### 7n. The owner's weapon and shield models

Since 22 Dec 2026 every add-on in the game is a model the owner made for one robot (51 models,
`ArtSource/OwnerArtPacks/Weapons`), used exactly as supplied. **A robot can only carry an add-on it has a model for.**

| Robot | Hammer | Flamethrower | Chainsaw | Shocker | Blade | Front Shield | Wrap Armour |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Bulwark, IronCrusher, Riveter | yes | yes | yes | yes | yes | yes | yes |
| Bolt | yes | yes | yes | **no** | yes | yes | yes |
| Dart, Yard Dog | **no** | yes | yes | yes | yes | yes | yes |
| Anvil | **no** | yes | **no** | yes | yes | yes | yes |
| RoboRage | **no** | yes | **no** | yes | **no** | yes | yes |

- **The rule** is `RobotDef.CanMount` (`Fittings.Has`), so it holds in the garage, for bots, Equip best, the market and online.
  An add-on an old save has on such a robot comes off and stays in the inventory.
- **Five combinations do not exist, by the owner's choice** (22 Dec 2026): Anvil's Chainsaw and Sledge Hammer, Bolt's Electric Shocker,
  RoboRage's Chainsaw and Spinning Blade. The add-on picker leaves them out. The hammer is too heavy for Dart, RoboRage and
  Yard Dog; the picker shows it and says so.
- **Where each goes** follows the owner's layouts, alone and in every pair (`Core/Runtime/Data/FittingTable.cs`, written by
  `ArtSource/tools/make_fittings.py`; never edit it by hand).
- **Weapons at the back hit behind the robot,** and are add-ons like any other: a slot, a tier, the Secondary button. The garage
  says "Rear: hits behind" and turns the robot to show it when it is fitted, aim help leaves them alone and practice draws their reach behind.
- **One at each end:** Secondary fires the end the nearest opponent is at (both, if both have somebody in reach), so the other
  does not spend energy on thin air.
- **Bots** keep their tail on an opponent that has got behind them, or that comes after them when they break off. They do not
  turn round just to use the weapon: hits from behind do 50% more, and in trials that lost them most fights.
- **Reach:** a weapon hits at least as far as its model reaches; a flamethrower keeps its own range.
- **Two flamethrowers:** Anvil and RoboRage carry the front one alone or with Wrap Armour, otherwise the rear one. Yard Dog has
  a second one for use with the chainsaw.
- **Anvil** swings the longer hammer supplied with its add-ons whenever it has one on. **Bolt's** claws are hidden behind its
  Front Shield and come back if the shield breaks.
- **Looks:** the models take the robot's paint and wear. The tier shows in the menus only, no longer on the model.
- **Knocked out means no power** (`RobotView._life`): a raised hammer sinks onto whatever is under it, discs coast to a stop. A
  team-mate's rescue brings them back.
- **The chainsaw's chain runs round its bar:** ticking over all the time (0.6 m/s) and fast while it cuts (1.6 m/s). It runs down and
  stops when the robot is knocked out, stunned or without power. Every link travels, so the teeth turn over the nose of the
  bar. `saw_chain.py` numbers the owner's links without reshaping them, `Robot.shader` (`_CHAIN`) carries them round and
  `SawChain.cs` sets the speed.

`FittingTests` cover the table, the reach, the rear weapons and old saves. Check sheets: `-autoplay -fitshot <robot id>`,
and `-autoplay -sawshot` for the running chains (`-sawshot far`: as seen from far away) (Appendix H).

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
| Spotlight brawl | Half again the brawl's own coins, in the one brawl in the day's spotlight (`calendar.spotlight_percent`, 7g) |
| Daily missions | Easy 50 coins, medium 10 Metal Scraps, hard 100 coins; all three in a day 3 Power Cells |
| Weekly missions | Tier 1 250 coins, tier 2 4 Gear Components, tier 3 10 Special Cash; all three in a week 1 Weapon Core |

**Achievements** (20): easy: finish the First Fight, win a match, send a robot to repair, paint a robot, fit a new part. Medium:
win 10, a Perfect Final Blow, win with 3 robots, level 5, fuse, sell 3 on the market, repair 10 areas, beat 4 different rivals
(300 coins, 15 Metal Scraps). Hard: win 50 (Rare Sledge Hammer), 10 Perfect Final Blows (Rare Flamethrower), 10 wins in a row
(Rare Shocker), level 20 (Epic Capacitor Bank), own every robot (Rare Spinning Blade), sell 25 on the market (Rare Chainsaw), beat
all 12 rivals (30 Special Cash, Rare Sledge Hammer). The profile shows bronze, silver and gold trophies.

Leaving a match early pays none of these. Achievements reached before 3 Dec 2026 stay unpaid. All amounts are in the tuning file
(`level.*`, `achievement.*`, `first_win.extra`, `streak.*`, `mission.*`, `weekly.*`, `rival.*`, `challenge.*`).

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
100 coins a day more, besides the materials; an engaged player finishes 2.5 of the 3 a day (scenario H).

**Welcome-back gifts** (`WelcomeBack`, 12 Dec 2026). A player who comes back to the home screen after three days or more away
(and has played at least three matches) finds a pop-up from the crew: a gift, bigger the longer they were gone, and every
robot not already in the workshop repaired, so they can fight straight away. One gift per absence; the last-seen day is never
lowered, so turning the clock back and forward pays nothing more. It stays far below a day of play, so staying away never pays
better than playing, and it is never premium currency (tuning keys `welcome.1.coins` and so on):

| Days away | Gift |
| --- | --- |
| 3-6 | 150 coins, 5 Metal Scraps |
| 7-13 | 300 coins, 2 Power Cells |
| 14 or more | 500 coins, 3 Power Cells, 1 Weapon Core |

**Weekly missions** (`WeeklyMissions`, 12 Dec 2026). Three a week (UTC weeks from Monday, the Gauntlet's week), one from each tier,
picked from the week and the player's seed. They count the same matches as the daily missions (never Practice, Friendly or a match
left early), are paid once the moment a match finishes them, and pay a bonus for all three. The Daily Rewards screen's missions
panel has two tabs, Today and This week; each tab shows how many of the other's are done and when new ones come.

| Tier | One of |
| --- | --- |
| 1 | Play 15 matches; win 7; deal 30,000 damage |
| 2 | Win 6 Gauntlet rounds; finish in the top 3 of 3 Scrap Rumbles; knock out 5 robots (each Rumble knockout counts) |
| 3 | Land 3 Perfect Final Blows; win with 3 different robots (only with three or more owned); win 4 with 40% health left |

Goals are about two to four evenings' play for an engaged player, so a week can be finished without playing every day. A save
edited to claim more progress than the goal, a shorter goal or a week still to come is put right on load (`WeeklyMissions.Clean`).
Every transaction has a unique id, and applying the same id twice does nothing (`Same_transaction_never_pays_twice`).

### 9. Fusion (MVP)

The Crafting screen lists every add-on owned (ready to fuse, copies still needed, or at the max tier) and shows all six tiers in a
row, Common to Mythic, with where the add-on is, what the next fusion gives and which tier is the last. A Mythic says it is finished;
the inventory marks it "Max" too.

Deterministic: two identical items plus materials give one item of the next tier. The confirm screen lists exactly what is consumed and produced. Equipped or locked items cannot be consumed. Chance-based fusion is post-launch and switchable by region.

### 10. Matchmaking

- **Power rating** (`PowerRating`): counted in robot levels, 95 points each, from 2,700 for a bare robot at level 1. What wear, each
  add-on, its tier, pairs of add-ons and each robot are worth was fitted from 120,000 bot fights between random loadouts
  (`BalanceSim 120 --power --fit`, 23 Dec 2026); run it again after a balance change. It used to add up health and damage on
  paper, which counted steady damage and shields far too much: against the bots Quick Match built for them, RoboRage won 7% and
  Dart 79%. Now every robot wins 50% to 58%. Each of the 21 pairs of add-ons has its own worth together (flames and a chainsaw
  4.5 levels less than one and one, a hammer and a front shield nothing less): pairs win 46% to 65%, where a
  common allowance for any two weapons left 34% to 78% (`BalanceSim 50 --power`, Docs/balance/power-report.md; `MetaTests` keeps both so).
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
(`rival.rematch_chance`), and a rematch is a best-of-three grudge match (10f). The first win over each pays a bounty of 60 coins (`rival.bounty`). The versus intro shows the rival,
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

### 10d. The Gauntlet

Seven named rivals one after another (`Matchmaking.Gauntlet`, 12 Dec 2026), on the mode select screen and its own ladder
screen. A run is fought with one robot, the one selected when it starts.

| Round | Skill | Bot built to the player's power times | Pays |
| --- | --- | --- | --- |
| 1-2 | Easy | 1.00, 1.05 | 20, 25 coins |
| 3-5 | Normal | 1.10, 1.15, 1.20 | 30, 35, 45 coins |
| 6-7 (final) | Hard | 1.25, 1.30 | 55, 90 coins |

- Each round brings a rival the run has not met, in one of their own robots; from round 4 the bot carries at least one add-on.
- **Damage carries:** the robot starts each round with the health it ended the last one with, plus a quarter of full health
  patched up between rounds (`gauntlet.heal`). One **pit stop** a run puts it back to full; it is used on the ladder between
  rounds.
- **One loss ends the run** (so does a draw, or leaving). What each round paid stays paid. The run is fought at full
  condition and leaves no lasting damage, so a fight pays less than a Quick Match win (300 coins for all seven, about 43 a
  fight against 72).
- **Score:** 100 times the round, +50 for a knockout, the health kept (0-100) and the Final Blow's bonus on a knockout (Good
  10, Excellent 25, Perfect 50).
- **Weekly** (UTC weeks from Monday): the best run (rounds and score) and three prizes, each paid once a week: 3 rounds 15
  Metal Scraps, 5 rounds 3 Gear Components, all 7 rounds 20 Special Cash. Home names the top prize until it is won, or the
  round waiting in a run under way.
- Gauntlet wins and losses count in the player's record and for the daily missions and mastery, but not for wins in a row,
  the first win of the day or the Quick Match bot's skill. XP as a real match. The rivals keep their record against the
  player: the first win over each pays its one-time bounty here too, and a rival who ends a run may come back for a
  rematch in Quick Match. The HUD's round plate shows the Gauntlet round.
- After a won round, Play again goes straight to the next fight, unless the robot is under half health with the pit stop
  unused: then to the ladder, to decide.

Round coins, the patch-up and the power step are tunable (`gauntlet.*`). Verified by `GauntletTests`.

### 10e. The Circuit

A career ladder (`Matchmaking.Circuit`, 12 Dec 2026): something to work through at the player's own pace, with every fight
made by hand. Mode select has it as a yellow bar under the cards, naming the next fight and the stars won; its own screen
has the leagues as tabs, the league's six fights as cards and the chosen fight's goals.

| League | Fights | Skill | Bots built to the player's power times | A new star pays | Prizes at 9 and 18 stars |
| --- | --- | --- | --- | --- | --- |
| Scrapyard | Opening Night, Tin Can Alley, Bare Knuckles, Hot Floor, King of the Yard, Yard Boss | Easy to Normal | 0.85-1.00 | 15 coins | 15 Metal Scraps; 3 Gear Components |
| Iron | Heavy Metal, Glass Jaw, Shove Off, Six-Way Scrap, Live Wire, Iron Boss | Normal | 1.00-1.08 | 20 coins | 3 Power Cells; 15 Special Cash |
| Steel | Last Minute, Wall of Steel, Firestorm, Hold the Line, Paper Armour, Steel Boss | Normal to Hard | 1.05-1.16 | 25 coins | 5 Gear Components; 1 Weapon Core |
| Titan | No Frills, Big Hitters, Grand Rumble, Blackout, Sudden Death, Titan Boss | Hard | 1.10-1.25 | 35 coins | 5 Power Cells; 30 Special Cash |

- **Fights:** most are duels against a named rival in one of their own robots, in a set arena, many under one of the daily
  challenge's six rules (Bare Metal, Hazard Storm and so on). Each league has one crowd fight: King of the Hill (Scrapyard,
  Steel) or Scrap Rumble (Iron, Titan), in the Scrapheap, with the bots at the event's skill and power. The Steel Boss and
  the Titan Boss, the last fight of all, are fought in the Championship Cage.
- **Three goals a fight, a star each.** Duels: win; win by knockout; win with at least 50% health (under Sudden Death, which
  starts at half health: win within 45 seconds instead). Rumbles: finish in the top three; finish first; score two
  knockouts. Hills: finish first or second; finish first; win by reaching the points target. Stars are kept for good, so a
  missing star can be won on a later try; a loss takes nothing away.
- **Opening:** a fight opens once the one before it has a star; a league opens at 10 stars in the one before.
- **Pay:** only new stars pay, once each, plus each league's two prizes, so playing a fight again can never farm coins. The
  whole Circuit pays 1,710 coins and the eight prizes, once. Fought at full condition, no lasting damage. Wins count for
  missions and mastery (crowd fights by place) and in the player's record (duels only), but not for wins in a row, the first
  win of the day or the Quick Match bot's skill. A rival beaten here for the first time pays the usual one-time bounty.
- **Screens:** the versus intro names the league and fight, the rule and its meaning, and the three goals with the stars
  already won; results show the goals with new stars marked NEW, and the main button goes on to the next fight
  (NEXT: ...) once it is open, or tries this one again for the stars still missing.

Star coins are tunable (`circuit.star_coins_1` to `_4`). Verified by `CircuitTests`.

### 10f. Best of three

Built 12 Dec 2026 (`Matchmaking.Series`). A rival back for a rematch in Quick Match challenges the player to a **grudge match,
best of three**, and Practice has a Rounds choice (One fight or Best of three; the dummy is always one). Online matches, the
First Fight, test drives and the crowd modes are single fights.

- Each round is a whole fight: same robots, arena and condition as the round before, both back to full health. First to two
  rounds wins. A drawn round counts for nobody; after five rounds the one with more rounds wins, and level is a draw.
- **The Final Blow only where it can decide the series.** A knockout in a round that cannot end the series (round 1, or a
  round that makes it 1–1) ends at once (`MatchState.SkipFinalBlow`): the wreck smokes, a call-out says ROUND TO YOU! 1–0 or
  ROUND TO COIL: 0–1, and the next round counts down. Once a win would end it, the knockout plays the Final Blow, the victory
  pose and the results as usual, and VICTORY or DEFEAT is the series' result, not the round's.
- The HUD's round plate reads ROUND 2 · 1–0, and from round 2 a call-out gives the score (YOU LEAD, DOWN, LEVEL, or THE
  DECIDER! at 1–1). The versus intro says GRUDGE MATCH · BEST OF THREE (or BEST OF THREE in Practice).
- **Results:** "Best of three: won 2–1 · by knockout", a Rounds row (W L W), All rounds in place of the duration; the stats
  and the Final Blow are the last round's. Every round's damage counts toward the profile's battle statistics.
- **Pay:** the match is paid once, as one Quick Match won or lost (first win, streak, bounty, missions and mastery as
  usual), and winning the series adds half the match's coins again (`series.win_bonus`, 0.5), shown as "Best of three +44".
  Leaving during a series is one loss. The analytics event `series_end` records the mode, rounds, rounds won and lost and the
  result.
- Tests: `SeriesTests` (first to two, drawn rounds and the five-round cap, the Final Blow only at match point, the bonus).

### 11. Social

| Rule | Value |
| --- | --- |
| Player tag | Name#1234; name 3-16 letters, digits or underscores; not case-sensitive |
| Friend limit | 200; up to 50 pending outgoing requests |
| Request privacy | Everyone / Friends of friends (Facebook and Play Games links also count) / Nobody |
| Blocking | Ends friendship and pending requests both ways; blocked players see only "not allowed" |
| Account | Facebook login or guest (below); Google Play Games later |
| Two different saves | The player sees both and chooses which to keep; nothing is replaced without a confirmation |
| Room code | 6 characters with no I, O, 0 or 1; invites expire after 60 s |
| Friendly Match | No rank change, no persistent damage, 20 coins for the first 5 a day |

Verified by `SocialTests` (tags, room codes, friend graph, account linking, the Facebook import flow).

**Facebook login** (the owner's request, 22 Dec 2026). Playing as a guest stays possible and complete.

- **Where:** a new player's first screen (Continue with Facebook, or Play as a guest) and Settings > Account. Both show the login only
  when it can work; until then new players go straight to the First Fight and Settings shows the row greyed out.
- **What it does:** the progress is saved in the account: at login, at most once a minute while something changed, and when the
  game goes to the background. At the start the game looks for newer progress from another phone before it opens Home.
- **Both changed:** a new phone, or one only opened and not played, takes the account's progress. When both were played on, the
  player chooses. A save from a newer version of the game is left alone (`LocalPlayer.SaveFormat`).
- **Logging out** saves first (without a connection it is refused, so nothing is lost) and leaves the phone with a new player, so two
  people can share a phone and neither gets the other's robots. **Delete account** deletes the account, its save and the phone's.
- **How:** the rules are Core's `PlayerAccount` (`PlayerAccountTests`); `Flow/CloudAccounts.cs` speaks to Unity Authentication and
  Unity Cloud Save over their web addresses, without extra packages; `Flow/Account.cs` ties it to the screens. Store, friends, admin
  and development builds each save under their own name, so a test build's riches never reach a real save. The login is
  kept in `account-<profile>.json` beside the save. Only Facebook's `public_profile` is asked for: the name and an id.
- **Not covered:** the phone is still trusted for what it saves, as before (section 8: the server decides). Facebook friends in the Friends
  screen need the friends service, and Facebook's review for `user_friends`.
- **Checked** with `python Tools/login_check.py` (about a minute, Windows build): every case above in the real game, against a
  stand-in service on this computer. Neither Facebook nor Unity's live service has been reached yet.

To switch it on:

1. Unity Cloud (cloud.unity.com): make a project, and link the game to it (Unity: Edit > Project Settings > Services).
2. Facebook (developers.facebook.com): make an app with Facebook Login. Its Android settings need the package name `com.ironclash.game`
   and the key hash of the key each build is signed with (Google Play signs with its own). It also needs a
   privacy policy address and data deletion instructions before the public can log in.
3. Unity's dashboard, Authentication: add Facebook as an identity provider with the app's id and secret. The secret goes there only,
   never into the game or this repository.
4. The game: import Facebook's official SDK for Unity, enter the app id and client token in its settings, and set `Account.Facebook` to
   an `ISocialSignIn` that wraps its login. Add Facebook's official "f" logo to the button, and list what the kit adds to the
   app in `Tools/play_check.py` and in Google Play's data safety form.

### 12. Ads

The owner's request, 22 Dec 2026: ads that earn spins and other prizes, and one after a match, but never so many that people leave.
There are only these two kinds: no banners, none in a fight or before one, none when the game opens.

**Ads the player asks for.** The button says what it pays, and turns off with the reason when no ad is loaded or the day's are used up.

| Where | Prize | A day |
| --- | --- | --- |
| Daily Rewards | An extra spin with the same published odds, after the free one | 2 |
| Results | The match's own coins once more, up to 150; bonuses are not doubled | 2 |
| Workshop | 15 minutes off a repair, or a third of it when that is more; offered from 3 minutes left | 3 |
| Shop, Featured | Free supplies, shown beforehand: 60 coins, then 5 Metal Scraps | 2 |

**The ad after a match** comes only when the player leaves the results for Home, the Garage or the Workshop, with "Quick ad break" shown first.
Play Again never brings one: Google Play forbids full-screen ads at the start of a level. It comes only when all of these hold:

- the player has finished at least 10 matches, and this is not the first match since the game was opened;
- at least 3 matches and 8 minutes have passed since the last ad of either kind, so watching for a prize also puts it off;
- fewer than 6 came today, and one is already loaded: nobody waits for an ad to load.

Practice, trials, test drives and friendly matches do not count. A usual day of 15 matches brings 4 at most.

- **When an ad goes wrong** the game always comes back: an ad that does not come up within 6 seconds is given up. A prize that was earned is
  paid once, even when the network reports it late. An ad closed early pays nothing and does not use up one of the day's.
- **How:** the rules are Core's `AdRules` and `AdDesk` (`AdTests`), the numbers are `ads.*` in `Tuning`; `Flow/Ads.cs` ties them to the screens,
  `UI/AdButton.cs` is the button. Test builds show a card marked TEST AD (`Flow/TestAds.cs`); the store build shows no ads and no ad
  buttons until a real kit is in it.
- **Checked** with `python Tools/ads_check.py` (about two minutes, Windows build): every case above in the real game. No real ad has been shown yet.

To switch real ads on:

1. An account with an ad network; Unity LevelPlay fits this project. Make the app there with one rewarded and one interstitial ad unit.
2. Decide the players' ages. If children may play, the ads must be set as child-directed, and Google Play's Families rules apply.
3. The game: add the network's kit and set `Ads.Kit` to an `IAdKit` that wraps it. Ask for consent where the law requires it (Europe, for
   example) before the kit starts, with a way to change the answer in Settings.
4. The network's dashboard: ads that can be closed after a few seconds, and no gambling or adult categories.
5. Declare ads and what the kit collects in Google Play, and add its permissions to `Tools/play_check.py`.

### 13. Decisions for the owner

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
- Protocol version 18 (robots start on the painted pads and the pit is square since 24 Dec 2026; 17: weapons follow the owner's models; 16 added horns with the paint; 15 added mastery rank and finishes): phones and server must be from builds of the same version; an older one gets no answer.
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
  Explosion, fire, flame and smoke are our own gas simulations, rendered in Blender to flipbook sheets (`Resources/Vfx/Sim_*`,
  Appendix G); the lightning, hit glint, shockwave and blade slash are drawn as light by a script, and the metal chips, bolts, nuts
  and torn plate that fly off are modelled. Sparks are bright points that draw their own path behind them (`Fx.Trail`), so they
  bend as they fall, bounce off the floor and cool from white through orange to red, each burst with a fine spray round it;
  scorch marks are Kenney's (CC0); the owner's twelve effect pictures (Appendix E) add
  hit flashes, spark bursts, shorts, dust rings, floor cracks, wreck marks and smoke, and the boost, tyre-dust and flame-jet
  pictures that are turned to point the way they go (`Fx.Pointed`).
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
- **VenueJoiner** (editor, 23 Dec 2026) joins an owner's arena into two meshes as it is imported, so each material is drawn once
  instead of once a piece: one for everything still, one skinned mesh for everything that moves, with each piece as its own bone. The
  game still moves the pieces by name; one is hidden by scaling it to nothing. Draw calls at 1280 x 720, mean / worst:

| | Low before | Low now | Medium now | High now |
| --- | --- | --- | --- | --- |
| Scrap Yard, duel | 146 / 168 | 114 / 128 | 143 / 158 | 163 / 177 |
| Furnace Pit, duel | 159 / 176 | 111 / 126 | 138 / 160 | 171 / 185 |
| Substation, duel | 140 / 158 | 101 / 115 | | |
| Championship Cage, duel | 154 / 165 | 109 / 117 | | |
| Scrap Rumble | 162 / 188 | 102 / 129 | 135 / 161 | 163 / 200 |
| Push Out | 191 / 239 | 123 / 158 | | |
| Meltdown | 345 / 416 | 124 / 178 | 236 / 369 | 223 / 272 |

  What is left is mostly the robots (about 20 draws each in a duel: wheels, plates and weapons move on their own) and the HUD. `-perf -perfparts`
  logs what each part of the picture costs by hiding it for a moment (a rough figure: the fight goes on meanwhile).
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

Status: art direction chosen by the owner on 25 Nov 2026: **Industrial Street**, revised the same day (v2: more realism, a stadium arena, a sharper logo and HUD; v3: deeper colours, denser wear, a 3D crowd, a grimier arena, chrome-edged HUD). The game's models are the owner's; the art drawn by script in `ArtSource/tools` follows this brief.

### 0. Target: the owner's concept art

On 25 Nov 2026 the owner supplied concept art and asked for the game to look like it. That image is now the target; everything below serves it.

Later the same day the owner supplied the broadcast art pack (`ArtSource/OwnerArtPacks/Iron-Clash-Broadcast-Art-Pack/`, concept at `concept/Iron-Clash-Broadcast-Concept.jpg`). Its art is used wherever it covers a need: the battle HUD already uses its frames. Appendix E lists what it covers and what is still to be supplied.

| Element | In the concept | In the game |
| --- | --- | --- |
| Red robot | Long, low saw-bot, faceted armour, exposed wheels, flame graphics | RoboRage |
| Blue robot | Low wedge-bot, layered steel ramp, exposed wheels, blue LEDs | IronCrusher |
| Logo | Graffiti IRON CLASH with a gold crown and a paint burst, sprayed on the floor | The owner's logo (`UI/Logo`) |
| Arena | Scuffed steel floor, red and blue painted lines, saws in hazard frames, a dark crowd and lighting rigs | The owner's venues |
| HUD | Hexagonal chrome portraits, names on dark plates, long green health bars, chrome timer with a round label | The broadcast pack's frames |
| Camera | Elevated view from a corner across the arena diagonal, robots large in the foreground | The in-game camera follows this framing |

The Industrial Street rules below still apply to all new assets.

### 1. Direction: Industrial Street

**Realistic industrial machinery, street-art branding.** Robots and arenas are grounded and mechanically believable: worn paint over steel, bare metal on edges, bolts, hydraulics, scuffed steel floor plates, hazard stripes, rigging. Graffiti, bold colours and energetic effects (sparks, fire, glow) give the game its own personality.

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
- **Tone mapping:** AgX with the Punchy look at -0.5 exposure keeps team colours saturated under stadium lighting. The game itself has no colour grading; the robots carry the look of the owner's Blender files in their own shader (Appendix H, *The robots' colours*).

#### Logo and lettering

- **Logo:** chiselled block letters with sharp mitred corners and arrowhead spikes, chrome fill on IRON and hot-metal fill on CLASH, a deep extrusion, a black, white and colour triple outline, light grunge, and an explosive magenta, cyan and yellow paint burst behind. The cog-and-lightning emblem tops it. The game uses the owner's (`UI/Logo`).
- **UI lettering:** the same hand-built alphabet without spikes or grunge, in white with a dark outline, for names, timers and labels. The in-game body text will use an open-licence font.
- **Battle lettering:** call-outs and damage numbers echo the banners: slanted brush capitals (the open-licence font
  Bangers), a yellow-to-orange ramp for good news, warm white for plain hits, red for damage taken, steel blue for
  shield hits, all with a thick near-black outline and a drop shadow. A call-out sits on a bolted gunmetal plate with
  hazard-stripe ends over a magenta and cyan paint burst (`ArtSource/tools/make_callout_plate.py`).
- **Robot paint graphics:** hot-rod flames run from the nose backwards; tags and slashes for variety.

#### Originality rules

Robot combat as a genre (robots fighting in a hazard arena) is the inspiration. Nothing identifiable from any existing show or game is used:

- Robot silhouettes, weapon designs and names are our own.
- The IRON CLASH logo, its letterforms and the cog-and-lightning emblem are our own. No fonts, logos or marks from anyone else.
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

**What the metal reflects (17 Dec 2026).** Until then the robots looked washed out, as if under a grey haze: the main scene
still had Unity's default sky as the reflection for every shiny surface (no reflection probe anywhere), a bright blue and
white that has nothing to do with an indoor arena. Most of each robot is part metal (edges 0.88, rims 0.85, iron 0.75, the
corner-colour body 0.32), and seen from the camera above all its top surfaces face that sky, so a colourless sheen lay over
the dark steel, the black rubber and the corner colour alike. No glow was to blame (`IronClash.EditorTools.MaterialReport.Run`
writes every model material's colour, swatch, metal, shine and glow to `Tools/logs/material_report.txt`: only the light strips
glow), nor post-processing (none is on). Now:

- **In the arenas** each arena is photographed once into a reflection probe as it loads (`ArenaView.CaptureReflections`, 128 px
  a face, HDR, the whole venue in its box, under a dim roof in the arena's own colour), so the metal reflects the floor, walls,
  stands and lamps around it. The robots come after it, so they are not in it. Cost: six small renders once per fight.
- **In the menus** the default reflection is a small made-up workshop (`GameBootstrap.Workshop`: dark floor, dim walls, a
  brighter roof with two rows of work lights, mipmapped so rough metal sees it blurred).
- Measured on Bolt and Anvil at the countdown: the dark steel is dark again, the tyres are rubber (a median of about 50 of
  255, the tread tops catching the light), Anvil's blue is rich, and polished blades still shine.
- Autoplay's `-reflect probe|none|sky` picks what the metal reflects for a run (the default `probe`; `none` turns reflections
  off; `sky` is the old look), to compare.

### 5. Damage states (persistent damage made visible)

Driven by one shader value from the robot's condition, plus geometry changes:

| Condition | Look |
| --- | --- |
| Operational (75% and above) | Light wear only: chipped edges, fine scratches |
| Damaged (50-74%) | Scratches on edges, light scorch around weapon mounts |
| Heavily Damaged (25-49%) | Paint stripped in patches, scorch and grime, one side plate detached, sparks from sockets |
| Critical (below 25%) | Heavy wear, both plates gone, smoke from FX_Smoke sockets |

**Built (27 Nov 2026).** The shader is `IronClash/Robot` (`Assets/_Game/Shaders/Robot.shader`), applied on import to every
paint-zone material on robots, weapons and shields. It reads one tileable mask texture (`T_Wear`, made by
`ArtSource/tools/make_wear_textures.py`: chips, scratches, grime, scorch) projected from three sides in object space, so the
models need no UVs. `_Wear` is the everyday wear (0.12 on the owner's textures, which carry their own); `_Damage` is set per robot from
health (which starts at the robot's condition), so the garage shows a robot's condition and the wear grows during a fight.
Chips show dark primer (solid, on any paint colour, up to about a sixth of the surface) and only on paint (dark steel parts barely chip), scratches show bright steel, grime darkens and gathers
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
cut from the owner's models by `import_owner_robots.py`). Below 50% health one plate is thrown off (either side) and lands in the arena; below 25% the other goes too.
Underneath stay the mount brackets with torn bolt stubs, and they spark every half second or so. Smoke comes from the
`FX_Smoke` sockets. A robot whose condition is already below the line shows up without the plate in the garage.

### 6. Budgets (from workflow Appendix B)

| Item | Budget | Current |
| --- | --- | --- |
| Robot with weapons, close-up detail | 10,000 triangles | The owner's robots: about 16,000 each (over: see below); add-ons 464 to 820 |
| Robot from far away | 4,000 triangles | The owner's robots: about 4,000 each; add-ons 464 to 820, shields 216 to 240 |
| Robot textures | One 1024 px set, ASTC | One shared sheet for all robots: 9 swatches of 1024 px and one normal map (`T_Swatches`) |
| Visible arena | 80,000 triangles | The owner's venues: 102,000 (Scrap Yard) and 140,000 (Furnace Pit) on screen with both robots |
| Draw calls in battle | 120 | Low: 101 to 114 in duels on average, 124 at most in brawls (see VenueJoiner under Performance). Medium 143, High 171 |

Measured 16 Dec 2026 with `-perf` on the development PC, which holds 60 frames a second in both. The owner's robots
and venues are over the triangle budgets as supplied; they were thinned only where it cannot be seen (bevels under 1 cm on
robots and 2 cm on venues dropped, the rest one segment, tyres first). Check them on a low-end phone before release.

The far-away robot is not a separate model: the import scripts thin a copy of each part and put it in the same FBX as `X_LOW`.
Never add those by hand.

### 7. Modelling conventions

- 1 Blender unit = 1 metre, Z up. Robots face -Y in Blender; the exporter turns that into Unity +Z.
- Left and right are the robot's own sides: facing -Y, its left is +X.
- Everything a robot exports sits under one root empty named `RB_<Archetype>_<Name>`. The build fails if anything is outside it.
- Wheels and treads are separate objects so they can spin or scroll. Side plates are separate (`Plate_L`, `Plate_R`) so they can come off in damage states.
- Every part that moves on its own (the base weapon `WEAPON_Base`, an add-on's `MOVE`, a `SPIN_*` disc, wheels, plates) is a mesh
  directly under the root with its origin on its pivot or axle. Never a mesh under an empty: Unity imports those turned over
  (until 28 Nov 2026 every base weapon sat a metre under the floor in game because of this).
- Sockets are empties: `SOCKET_Primary`, `SOCKET_Secondary`, `SOCKET_Utility`, `FX_Smoke*`, `DECAL_Plate`. Weapons, effects and decals attach to them.
- Hard-surface parts only. No faces, cloth or hand-sculpted detail; the crowd is silhouettes.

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
- Add-on weapons are the owner's models, each placed on its robot as the owner's layouts show; the rules take their reach from
  the models, so a weapon at the back reaches behind (Appendix A, 7n).
- After changing a robot model, run `ReachReport` and photograph `-reachshot` and `-reachshot addons`: every weapon
  must touch the Riveter it faces, and no robot may pass into another.

### 7b. Menu robot in the background art

The Home and Garage screens show the player's robot standing in the owner's background paintings rather than in a 3D room:
on `Bg_garage` it stands on the painted turntable, on `Bg_title` on the arena floor in front of the cage. The camera copies
each painting's low eye level and scale (`Showcase.StageFor`: the ground point in the picture, a floor width there in
metres, the camera tilt), a soft contact shadow (`Resources/Shaders/ContactShadow.shader`) grounds the robot, and red and
blue rim lights match the painted corner lights. A new background with a floor needs one line in `StageFor`.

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
accounts, servers, billing or ads (friend requests, room codes, Facebook login and friends, real-money packs) show greyed
out with the reason. Ad buttons appear only in a build that has ads (Appendix A 12).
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
| 1b | Welcome | Continue with Facebook, or play as a guest; only once Facebook login is switched on (Appendix A 11) | First launch, after logging out | First Fight, or Home with the account's progress | Yes (owner requirement) | Title background, logo, buttons |
| 1c | Which progress? | This phone's and the account's progress side by side; keep one, or neither for now | Login, Home | Home | Yes (owner requirement) | Crew room background, panels, buttons |
| 2 | First Fight | Scripted 90 s tutorial: move, attack, dodge a hazard, Final Blow | First launch only | Name your robot | Yes | Battle HUD set |
| 3 | Name your robot | Pick a player name (Name#1234 tag) and see your starter robot | After First Fight | Home, with the guided first steps | Yes | Panel, buttons, avatars |
| 4 | **Home** | Hub: big PLAY button, the current robot in 3D, every other screen one tap away; the Inbox under the left column with the count of letters waiting | Everything returns here | All hub screens, Inbox | Yes | Title background, menu icons, notification dot, challenge rule icon, primary button, currencies |
| 4b | Inbox | The letters, newest first (writer, title, when, unread dot, gift coin); the chosen letter with the writer's portrait, its words and its gift to claim | Home | – | Yes | Crew room background, rival portraits, mail and wrench icons, currency icons |
| 5 | Mode select | Five cards: Quick Match, Daily Challenge (the day's rule, rival, arena, reward and time left), Brawls (the most 1st pays; opens 5c), Boss Brawl (this week's Titan, the weekly prize or the week's fastest win, trophies), the Gauntlet; the Circuit as a bar along the bottom (next fight, stars won), Practice as a button bottom left; Ranked as a locked line under the title; Local match (development builds only, bottom right); Calendar (top right, opens 5d); the Brawls card names today's spotlight brawl | Home ▸ Play | Searching, Versus intro (challenge), Practice setup, Calendar or Local match | Yes | Tabs, primary and disabled buttons, play and lock icons, challenge rule icon |
| 5b | The Circuit | Four league tabs with their stars (a lock while shut), the league's six fights as cards (rival's face or the crowd fight's icon, rule, skill, three stars), the chosen fight's goals and star pay, the league's two prizes, Fight and Change robot | Mode select (Circuit bar), Results (after a Circuit fight) | Versus intro | Yes | Tab art as cards, primary and disabled buttons, rival portraits, challenge rule icons, a drawn star |
| 5c | Brawls | Five cards: Scrap Rumble, King of the Hill, Team Brawl, Push Out and Meltdown (what a win and a knockout, rescue or ring-out pay) | Mode select (Brawls) | Versus intro | Yes | Panels, primary buttons |
| 5d | Events calendar | Today and the six days after: each day's challenge (rule, rival, robot, arena), spotlight brawl and what 1st pays with the bonus, the week's Titan or a New week plate, when it starts; today's column plays the challenge or the spotlight brawl | Mode select | Versus intro | Yes | Tab art as columns, challenge rule icons, Titan pictures, calendar and clock icons |
| 6 | Searching | Matchmaking with a cancel button and a time estimate | Mode select | Versus intro | Yes | Panel |
| 6b | Local match (friends, admin and development builds) | Type a match server's address, join, wait for an opponent, cancel | Mode select | Battle | Yes | Panel, tab as text field |
| 6c | Back to your match (friends, admin and development builds) | The app was closed during an online match: rejoins it, or says it is over | App start, on reaching Home | Battle or Home | Yes | Panel |
| 7 | Practice setup | Choose opponent robot, arena and AI difficulty, or a training dummy; rounds: one fight or best of three; with the dummy, instead of rounds: the dummy stands still or strikes back | Mode select | Battle | Yes | Selection pictures, arena plates |
| 8 | Versus intro | Both robots and names, red vs blue, 2–3 s while the arena loads; in the daily challenge its rule across the top, and TEST DRIVE on a test drive; against a bot, the named rival with their style, your record against them (or the bounty) and a line they say, and REMATCH with GRUDGE MATCH · BEST OF THREE across the top when they come back (BEST OF THREE in a Practice series); in Scrap Rumble the player against the line-up of five rivals with their robots and when each drops in; in King of the Hill and Push Out the three rivals and in Meltdown the five, all starting with the player; in Boss Brawl BOSS BRAWL · THIS WEEK'S TITAN across the top, the Titan on the blue side and the player's crew under it; in Team Brawl the other team's three on the right and the player's team-mates under their name | Searching, Mode select (Scrap Rumble, daily challenge), Practice setup, Friendly lobby, Shop (test drive) | Battle | Yes | Portraits, rival portrait, challenge rule icon, selection pictures |
| 9 | **Battle** | The fight (done: concept HUD, banners, controls). Training against the dummy shows the weapon's reach on the floor in front of the robot, brighter when it would land, and the dummy's hit zones as a ring (front grey, sides amber, rear red), with a key in the training panel | Versus intro | Results; Pause ▸ Settings / Quit | Yes | All battle art |
| 10 | **Results** | After the winner's victory pose (a tap skips it): victory or defeat, stats, coins and XP counting up with the first win's and the streak's extra, level-up with a card of what the level paid, win streak, condition, repair, Final Blow rating; on points, the breakdown of both scores; after a test drive, a note that nothing was recorded and Shop in place of Garage; Fight stats (against the AI): damage by weapon, by side dealt and taken, and what the shields soaked, combos and the best chain; after a best of three, the series score, the rounds (W L W) and all rounds' time, and its bonus; after Scrap Rumble, the place ("3rd of 6"), knockouts and a standings card of all six; after a knockout in a duel against a bot, Replay KO (the last seconds again, then back to these results) | Battle | Play again, Workshop, Garage (Shop after a test drive), Home, Battle (Replay KO) | Yes | Banners, results background, currencies |
| 11 | **Garage** | 3D robot to rotate and inspect; base weapon and 2 add-on slots; loadout 1, 2 or 3 (saved add-on sets) and Equip best; upgrade; paint; parts (the worst area's state); condition; switch robot; robots not owned shown dimmed with their price | Home, Results | Add-on picker, Upgrade, Paint, Workshop, Shop (a locked robot) | Yes | Garage background, selection pictures, rarity badges, add-on and shield pictures, trait icons, lock icon |
| 12 | Add-on picker | Choose a weapon or shield for a slot, with a live preview on the robot | Garage | Garage | Yes | Weapon inventory pictures |
| 13 | Upgrade | Robot level-up: cost, before/after stats | Garage, Inventory | Garage | Yes | Upgrade icon, currencies |
| 14 | Paint | Tabs: trim colour and finish (satin, matte, metallic, and candy and chrome once the robot reaches mastery rank 5 and 10, each with its badge in the corner), pattern and its colour, stickers in three places, race number, Victory: the victory pose (salute, spin, hop, rear up; tapping one plays it with the robot's horn) (cosmetic only, free) and the horn (eight, with none; earned like flair; tapping one sounds it, a locked one too, with what earns it), and Flair: nine underglows and eight trails, and Flag: eleven flags (with none), four to a row, each locked one showing what earns it and how far along the player is ("4/10 wins"); tapping a locked one says it in full. The robot leans back so its top shows, except on the Victory, Flair and Flag tabs, where it stands on its wheels with its underglow lit, its trail streaming and its flag flying | Garage | Garage | Yes | Panel, tabs |
| 14b | Parts | The robot's four areas: the part in each, its wear and what the wear does in a fight; details, remove, swap (loose parts listed with what they fit) | Garage, Inventory | Parts garage, Market, Workshop | Yes | Workshop background, part plates with area icons, wear bars |
| 15 | **Workshop** | Every robot that needs work in a list to scroll: a chip per area (body, weapon mechanism, drive, power pack, armour) with its damage, price and time, tick the ones to repair; repair queue: time left, what is being worked on, cost, speed-up (special cash or ad) | Home, Garage, Results | Home | Yes | Workshop background, wrench, area, repair clock and speed-up icons |
| 16 | **Shop** | Tabs: Featured, Robots, Add-ons, Materials, Special Cash; robots cost coins; a robot's card opens its details: its numbers beside the selected robot's, buy, and a free test drive; a robot bought or given after the first match is shown on the New robot screen (Use it now / Later) | Home, top bar currencies, Garage (a locked robot), Results (after a test drive) | Purchase sheet, New robot, Versus intro (test drive) | Yes | Shop background, currencies, rarity |
| 17 | **Inventory** | Tabs: Robots, Parts, Add-ons, Materials; room used and the room upgrade (Special Cash); item detail (a part: open its robot, or sell it) | Home | Item detail ▸ Upgrade / Equip / Fuse | Yes | Workshop background, add-on and shield pictures, trait icons, part area icons, rarity, currencies |
| 18 | **Crafting** | Fusion: pick two items, see result, tier and odds before confirming | Home, Inventory | Reward pop-up | Yes (basic) | Workshop background, panel, rarity badges |
| 18b | **Parts garage** | Six items with new stock every 6 hours (countdown); the deal of the day when it is on, or when to come back; item detail and buy | Home, Parts | Item detail | Yes | Part plates, rarity badges, currencies |
| 18c | **Market** | Tabs: New, Used, Sell, My listings; filters for parts, add-ons and robots; item detail (damage, level, tier, colour, stats, fits, seller) and buy; sell with a price, the fee and what comes back; take back a listing | Home, Parts, Inventory | Item detail | Yes | Part plates, rarity badges, coins |
| 19 | **Daily Rewards** | 7-day login calendar, daily spin with odds shown, up to two more spins for ads, today's three missions with progress, rewards and the time until new ones | Home (badge when ready) | Reward pop-up | Yes | Crew room background, currencies, panel |
| 20 | Friends | Friends list, requests, add by tag, Facebook friends, invite to a friendly match, room code | Home | Friendly lobby | Yes (owner requirement) | Crew room background, add friend and invite icons, avatars |
| 21 | Friendly lobby | Both players ready up; no rank or damage at stake | Friends, invite link | Battle | Yes | Crew room background, panel, portraits |
| 22 | **Profile** | Level, XP, rank, stats with the best winning streak, Battle stats (the Fight stats over every fight against the AI), collection, achievements with what each pays, linked accounts; buttons to the Collection book (with a marker when a prize waits), Rivals and Finishing moves | Home, top bar | Linked accounts, Collection, Rivals, Finishing moves | Yes | Crew room background, avatars, achievement badges |
| 22b | Rivals | The twelve named rivals: style, the two robots they drive, their paint, what they say, your record and the bounty; tap a card for how they fight; the one waiting for a rematch is marked | Profile | – | Yes | Crew room background, rival portraits, robot pictures |
| 22c | Collection | The seven sets of things earned by playing (robots, underglows, trails, flags, horns, finishing moves, Titan trophies) with counts and bars; the chosen set's pieces, what earns each missing one, and its half and whole prizes to claim; the whole book's prize | Profile | Back | Yes | Panel, tab art cards, robot pictures, underglow and flag art, trophy icon |
| 23 | **Settings** | See section 3 | Top bar, Pause | Back | Yes | Settings icon, panel, tabs |
| 23b | Credits and licences | Music, sounds, font and engine credits and the licences they ask to show, in a list to scroll | Settings ▸ About | Back | Yes | Panel |
| 24 | Pause | In battle (button, Back, or the app was left): resume, settings, leave (a loss without coins or XP, the damage stays; free in Practice; not in the First Fight). Fights against bots stop, online ones run on | Battle | Battle, Settings, Home | Yes | Pause icon |
| — | Ranked | A locked line in Mode select | — | — | After launch | — |

### 3. Settings contents

Graphics quality (auto-detected, can be changed) · 30, 60, or 60 in fights and 30 in the menus (the battery saver, the default
on phones) · Music and effects volume · Haptics on/off · Control size · Left-handed layout · Move the buttons (drag the attack, add-on and boost buttons where the thumbs rest; Reset) · Aim help (a light turn towards the
opponent while attacking; on by default on phones) · Language (English at launch) · Text size · Reduce screen shake · Reduce menu motion · Colour-blind friendly colours · a line on using a controller (Controls) · Link Google Play Games ·
Facebook (log in, log out, when the progress was last saved) · Privacy policy · Support contact · Delete account (Google Play requirement) · Credits and licences.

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
| Robot pictures, 8 robots in red and blue, 384 px (battle HUD) and 768 px (menus) | The game's own robots | Battle HUD, garage bar, shop, versus intro and every other menu; the colour follows the corner. They replaced the expansion pack's portraits and selection pictures so that they match the robots in the arena. After a change to the robots or their look: `IronClash.exe -autoplay -matches 0 -portraits -shotdir <folder>`, then `python ArtSource/tools/make_robot_pictures.py <folder>`. |
| Status icons: Burning, Stunned, Slowed | Expansion | Under each player's frame while the effect lasts, after the shield gauges. |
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
| Effects, 12 pictures (hit flash, collision sparks, electrical short, dust ring, hammer crack, scorch mark, metal debris, smoke, explosion, boost trail, tire dust, flame jet) | Both | The battle's effects (`Fx.cs`, `Resources/Vfx/Fx_*`, 21 Dec 2026): heavy blows, crashes, electric hits, slams and landings, cracks under hammers, wrecks, explosions, boosts and the flamethrower's jet. Photographed with `-autoplay -fxshot`. |

### Used next (no new art needed)

| Art | Pack | Plan |
| --- | --- | --- |
| Robot model sheets (front, side, back, top) | Expansion | Build the 8 robots' 3D models. |
| Weapon model sheets and inventory pictures | Expansion | Build the 5 weapons' 3D models; loadout screen. |
| Arena pictures and hazard close-ups | Both | Build the 3D arenas and hazards. |
| Garage, title, results and shop backgrounds | Both | Those screens. |
| Menu kit: buttons, panel, tabs (9-slice), 13 icons, avatar frame and avatar (4 more avatars in the pack are not used yet) | Expansion | Menus (Phase 7). |
| Currencies (6) and rarity badges (6) | Expansion | Economy screens. |
| Control icons: steering, pause, wrench, trophy | Broadcast | Pause, repair, rank. |
| Floor graffiti logo | Broadcast | Arena floor and title screen. |
| Launcher icon and Google Play graphics | Broadcast | Android build and the store listing. |

### Still needed

Nothing from the requested list: the supplement of 5 Dec 2026 covered all of it, and every piece is on screen (above).
The art the game still lacks (finished venues for the Substation, the Cage, the Scrapheap, the Plate and the Foundry,
the podium, mode cards, backgrounds, trophies and badges) and every stand-in made meanwhile are described, with sizes,
layouts and the names the game needs, in [Docs/ArtNeeded.md](Docs/ArtNeeded.md).

Not used, on purpose:

- **Avatar frame** (`menus/avatar-frame`): it is a hexagon and the rival portraits are square, so the portraits get a plain
  dark rim instead. The player's own avatar keeps its frame.
- **Shield HUD icons** (intact and broken) were not requested in the end: the fight HUD's shield gauges use the add-on's own
  picture on the kit's metal tab instead (see the battle HUD).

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
Special Cash only shortens repairs. Purchases and paid spins have to be checked again when they are added (last section).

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
- **Rewarded ads.** Checked on 22 Dec 2026: nine prizes a day at most, open to everyone, worth 630 coins with materials at shop prices,
  less than the 690 a day of playing leaves (`AdTests` keeps it so). They pay coins, materials and time, never a robot or add-on.
- **Repair speed-ups.** Special Cash lets a payer bring a damaged robot back sooner. The free starter repair (2 minutes at most)
  means nobody is kept out of a match, but a payer can play their best robot more often.


---

## Appendix G: Sound and effect credits

The same list is kept as data in `ArtSource/legal/AudioCredits.md`, which the audio build and the in-game credits read. Keep the two in step.

Every sound effect in the game is mixed by `ArtSource/audio/build_audio.py` (the robot horns by `make_horns.py`) from these recordings. None is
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
| mixkit-1458 | Mixkit #1458 "Steam swoosh" | horns, machines, weapons |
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
| mixkit-720 | Mixkit #720 "Truck horn" | arena, horns |
| mixkit-783 | Mixkit #783 "Submarine metal impact" | impacts, weapons |
| mixkit-809 | Mixkit #809 "Metal Scrape" | impacts, weapons |
| mixkit-824 | Mixkit #824 "Welding and sparks" | machines, weapons |
| mixkit-825 | Mixkit #825 "Electric saw stops" | loops |
| mixkit-833 | Mixkit #833 "Metal hammer hit" | impacts, machines, weapons |
| mixkit-836 | Mixkit #836 "Hammer bounce in the forge" | impacts, machines |
| mixkit-849 | Mixkit #849 "Mechanical gas release alert" | machines |
| mixkit-918 | Mixkit #918 "Sport start bleeps" | arena |
| mixkit-941 | Mixkit #941 "Ice hockey sports buzzer" | horns |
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
| soundreality-air-horn-186076 | Pixabay, author soundreality, air-horn-186076 | arena, horns |
| soundreality-crowd-noise-375725 | Pixabay, author soundreality, crowd-noise-375725 | arena |
| spinopel-impact-on-metal-411695 | Pixabay, author spinopel, impact-on-metal-411695 | impacts, machines, music, weapons |
| storegraphic-crowd-cheers-314919 | Pixabay, author storegraphic, crowd-cheers-314919 | arena |
| tanweraman-debris-on-metal-hq-275769 | Pixabay, author tanweraman, debris-on-metal-hq-275769 | impacts, weapons |
| u_3rdmeaw7un-tank-track-ratteling-197409 | Pixabay, author u_3rdmeaw7un, tank-track-ratteling-197409 | loops |
| universfield-crowd-disappointment-reaction-352718 | Pixabay, author universfield, crowd-disappointment-reaction-352718 | arena |
| universfield-crowd-shocked-reaction-352766 | Pixabay, author universfield, crowd-shocked-reaction-352766 | arena |
| universfield-hammer-steel-impact-454390 | Pixabay, author universfield, hammer-steel-impact-454390 | impacts, weapons |
| waitwhatimsignedin-air-horn-273892 | Pixabay, author waitwhatimsignedin, air-horn-273892 | horns |
| universfield-metal-hit-153323 | Pixabay, author universfield, metal-hit-153323 | impacts, weapons |

### Effect flipbooks

Downloaded 3 Dec 2026 from Unity Labs' "Free VFX image sequences and flipbooks"
(https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks), released under CC0 1.0 by Unity Technologies.
Credited in the game anyway (Resources/Legal/Credits.txt).

Replaced on 24 Dec 2026 by our own sheets (below) and removed from the game and the project (they are in the Git history).

### Our own effect sheets (24 Dec 2026)

Made for this game, so there is nobody to credit. All in `Resources/Vfx`:

| File | What it is | Made by |
| --- | --- | --- |
| Sim_Explosion_8x8 | 64 frames: a burst that boils orange, cracks red and rolls up into black smoke | `ArtSource/blender/make_vfx_sims.py` (Mantaflow gas, Cycles) |
| Sim_Fireball_8x4 | 32 frames: a lick of flame that burns out (flamethrower, burning robots) | same |
| Sim_Flame_8x8 | 64 frames that loop: a standing fire (vents) | same |
| Sim_Smoke_8x8 | 64 frames: a pale puff, tinted for smoke, steam and dust | same |
| Sim_Lightning_2x2, Sim_Glint_2x2, Sim_Ring, Sim_Slash | lightning, the glint of a hit, the shockwave, the arc of a blade | `ArtSource/blender/make_vfx_sprites.py` |
| FxScraps.fbx | four chips and four scraps of metal (36 to 148 triangles each) | `ArtSource/blender/make_vfx_scraps.py` |

- Each simulation takes 5 to 10 minutes; `--regrade` only puts the sheet together again from pictures already rendered (colours).
- Phones have no bloom here, so the glow is in the pictures and the hottest effects are lit past white (`Fx.Hot`).
- The two fire sheets hold their light already multiplied in and are blended with `Fx.Burning`; the rest blend normally.
- Pictures that face the camera are moved toward it just enough to clear the floor (`Fx.Clear`), or the floor would slice them.
- Check them with `-autoplay -fxsheet`: every effect beside a robot, five moments each, on six pictures.

### Effect sprites

Downloaded 13 Dec 2026: Kenney's "Particle Pack" (https://kenney.nl/assets/particle-pack, from the mirror at
https://opengameart.org/content/particle-pack-80-sprites, `kenney_particlePack.zip`, 80 sprites at 512 px),
released under CC0 1.0 by Kenney Vleugels. Credited in the game anyway (Resources/Legal/Credits.txt).
The sprites are white on black; the game's copies are white with the brightness as alpha, shrunk to 256 px a frame
(less memory on phones) and packed two by two where a random frame is picked.

| Sprites | In the game | Used for |
| --- | --- | --- |
| scorch_01 to scorch_03, scorch_02 mirrored | Resources/Vfx/Vfx_Scorch_2x2.png | Scorch marks on the floor (tinted dark) |

The lightning, glint and slash sprites were replaced by our own on 24 Dec 2026.

`ArtSource/vfx/kenney_particle_pack/` keeps the sprites still used and the pack's licence.
The soft glow, the thread of a spark and the lightning arcs are drawn in code (Client/Fx.cs).


---

## Appendix H: Developer handbook: every command

### Everyday commands (run from the repository root)

Run the game-logic tests (593 tests, about 35 seconds):

```powershell
dotnet run --project DotNet/Core.Tests -- --noresult
```

Soak test: random bot matches looking for crashes, invalid numbers, robots outside the arena or inside each other, stuck matches and results that do not add up (a few seconds; exit code 1 on any problem). The arguments are the match count and an optional first seed; `1 <seed>` replays one match:

```powershell
dotnet run -c Release --project DotNet/SoakTest -- 500
```

Open the game in Unity: open `IronClash/` with Unity 6000.3.7f1, load `Assets/_Game/Scenes/Main.unity`, press Play.
Keyboard: WASD drive, J attack, K secondary, Shift boost, Space for the Final Blow tap.

Re-apply project settings (render pipeline, Android settings, main scene):

```powershell
& "D:\Unity\6000.3.7f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.ProjectSetup.Run -logFile Tools/logs/setup.log
```

Build an Android development APK (installs on your own phones; signed with Unity's debug key):

```powershell
& "D:\Unity\6000.3.7f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidDevApk -logFile Tools/logs/build_android.log
```

Build what Google Play will get, a release App Bundle (`IronClash/Builds/Android/IronClash-release.aab`), and check it against Play's technical rules and the size budget. It is signed with Unity's debug key until the upload key exists (Phase 10), so Play will not take it yet. `BuildScript.WindowsRelease` builds the same release game for this computer:

```powershell
& "D:\Unity\6000.3.7f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.BuildScript.AndroidRelease -logFile Tools/logs/build_aab.log
```

```powershell
python Tools/play_check.py
```

The development APK lands in `IronClash/Builds/Android/IronClash-dev.apk` (for the friends and admin APKs see section 3). Install it with `adb install -r` or by copying it to the phone and allowing installs from unknown sources.

Unattended check: build the Windows player (`BuildScript.WindowsDev`), then run it with `-autoplay`. It plays AI against AI, saves screenshots and logs each result:

```powershell
IronClash/Builds/Windows/IronClash.exe -autoplay -matches 3 -shotdir Tools/shots
```

Extra options: `-team` plays Team Brawls (pictures `t1_start` to `t11_contested`: robots down, rescues under way, a contested one; rescues and the result are logged), and `-weak` with it leaves the player one hit from a wreck every few seconds, to see them go down, be rescued and go out for good. `-trials` plays the skill trials in turn, one a match, and logs each result (`trial_<id>_fight.png`, `trial_<id>_result.png`). `-padnav` drives the menus with a virtual controller before the fights and pauses the first fight with Start, photographing each step (`pad_*.png`) and logging what is selected. `-finishrating n` starts one hit from the knockout and plays every finishing move as that rating (1 Missed to 4 Perfect), with photographs of the slow-motion standoff (`3_standoff_*.png`) and the finish (`finish_*.png`); add `-finishweapon <WeaponType>` (for example `Flamethrower`) to see that weapon's finishing move and `-finishvariant 1` to see its second move (0 the first; the log names every move played, `[AutoPlay] Finisher: ...`), `-fightseconds n` cuts the clock short to see a points result, `-touchui` draws the phone controls on PC, `-tutorial` plays the First Fight and the name screen like a new player and then follows the guided first steps (`guide_*.png`), `-screensshot` photographs every menu screen before the matches (parts, parts garage, market, rivals and shop robot details included, and the garage's Equip best and second loadout), and the long lists when they are full (`full_*.png`), and `-uikitshot` photographs a specimen sheet of the menu kit (panels, buttons, tabs, icons), and `-wearshot <robot id>` photographs that robot at the four damage states (wear, scorch and side plates), and `-fitshot <robot id>` photographs that robot with every add-on and every pair it can carry (add `-rear` to the id to see it from behind, or a number, `-12`, for one of them close up), and `-paintshot` photographs every robot with a pattern, a race number and stickers, and `-reachshot` photographs every robot facing a Riveter just inside its weapon's reach with the weapon held at the end of its strike (`reach_base.png`; `-reachshot addons` for the add-on weapons, `-reachshot base2` or `addon3` for one pair close up; add `-matches 0`). `-reflect probe|none|sky` picks what the robots' metal reflects (Appendix C, section 4; `sky` is the washed-out look before 17 Dec 2026). The editor command `IronClash.EditorTools.ReachReport.Run` writes each model's measured footprint and weapon reach to `Tools/logs/reach_report.txt`. `-worn` starts the player's robot with damaged and failing parts, to see the breakdowns. `-training` fights the training dummy for 45 seconds instead of a match; `-spar` fights the sparring dummy that strikes back instead, photographs its red warning (`spar_tell_*.png`) and logs its strikes (`[AutoPlay] Sparring: thrown=... dodged=... blocked=... hit=... punished=... best=...`). `-perf` logs each match against the performance budgets (draw calls, triangles, particles, memory, frame times; add `-uncapped` for frame times as fast as the machine can draw), `-quality 0..2` sets Low, Medium or High for the run, `-challenge` plays today's daily challenge, `-testdrive` takes robots from the shop for test drives and logs whether the profile stayed the same (`TestDrive: ... unchanged`), `-gauntlet` plays Gauntlet rounds, one a match, starting a new run when one ends (the result line adds the run's outcome, round, coins, score, health and mastery), `-circuit` plays the Circuit's next fight each match (`-circuitevent <id>`, for example `six_way_scrap`, plays that one, after winning every fight before it in full; the result line adds the goals met, new stars, coins and prizes), `-quickmatch` plays Quick Matches (opponent built to the player's power and driven by a named rival, paid, with lasting damage) instead of Practice, `-pause` opens the pause menu in each fight and resumes, `-newplayer` starts with what a released game gives (Bolt, two add-ons) and ends by photographing the robot given after the first match and one bought in the shop (`robot_*.png`); add `-tutorial` for the whole start. Each match's result line also counts the weapon traits that went off (`traits=me.WallSlam:2,...`), and the first four call-outs are photographed (`trait_*.png`). `-hill` plays King of the Hill and photographs the start, the fight on the hill, the hill moving and later moments (`h1_start.png` to `h6_late.png`), the player wrecked and back (`h7_wrecked.png`, `h8_back.png`), and logs every robot's points and place; `-push` plays Push Out and photographs the start, the shoving and later moments as the platform shrinks (`p1_start.png` to `p6_late.png`), the player pushed off and back (`p7_pushed_off.png`, `p8_back.png`), and logs every robot's ring-outs, falls, place and health (always full); `-bestof 3` plays each duel as a best of three and photographs each round's end (`s1_round_end.png`) and the next round's countdown (`s2_countdown.png`), logging each round (`[AutoPlay] Series: ...`) and the series score, rounds and bonus on the pay line; `-melt` plays Meltdowns and photographs the start, the first glow, the first melt and later as the floor closes in (`x1_start.png` to `x6_late.png`) and the player on the melt (`x7_on_the_melt.png`), and logs every robot's place, knockouts, damage from the melt and health; `-boss` plays Boss Brawls against this week's Titan and photographs the start and later moments (`b1_start.png` to `b4_late.png`), a slam winding up (`b5_slam.png`) and the Titan enraged (`b6_enraged.png`), and logs the outcome, the Titan's health taken and stage, and every robot's damage and share; with `-sitout` the allies carry the fight, to check the fair-share rule; `-rumble` plays Scrap Rumbles; once the player is out it photographs the spectating (`r9_spectating.png`), presses Next robot (`r9b_next.png`) and watches to the end, or with `-leaveout` leaves with two taps (`r9c_leave_sure.png`) to check that only the loss shows; `-arena <id>` fights the duels in that arena (for example `-arena substation` or `-arena cage`); `-pitdive` (with `-arena cage`) skips the fight to just before the pit opens and drives the player into it, to see the fall, the call-outs and the results without a Final Blow; `-devcode <code>` unlocks developer mode with the code and photographs the Developer tab, the phone report and the FPS line, then locks it again (`screen_dev_*.png`); `-lowend` pretends to be a 1.5 GB, Android 7.1, two-core phone and photographs the warning (`screen_device_warning.png`); `-sitout` leaves the player's robot standing still, for a sure knock-out. `-colourblind` turns on the colour-blind friendly corner colours for the run (section 7l). Every horn sounded is logged (`[Horn] <id> at <volume>`). `-days n` runs the game's clock n days ahead (or behind, with a minus) for the whole run, to play a weekend event (section 7k) on a weekday. `-replay` presses Replay KO on each result after a knockout, photographs the replay (`5_replay_*.png`) and the results after it (`5z_after_replay.png`), and logs whether it ended exactly as the fight did (`[AutoPlay] Replay: same end ...`); add `-replayskip` to skip it with a tap after 2.5 s. `-motionshot` photographs the menus' motion frame by frame before the matches: a screen opening (`motion_push_*.png`), a dialog springing open (`motion_pop_*.png`) and going back (`motion_back_*.png`); add `-reducemotion` to see it with Reduce menu motion on, for that run only. `-mastery n` masters the player's robot to rank n (nothing is paid for it) and puts on the best mastery finish it has earned, logging `[AutoPlay] Mastery: ...`; `-flair [n]` dresses the player's robot in each underglow, trail and flag in turn, one a match (starting n along), and logs which; every result line counts the trail puffs left in the match (`trailPuffs=`). The tour (`-screensshot`) also photographs the welcome-back pop-up after eight days away (`screen_welcome.png`), the weekly missions tab (`screen_daily_week.png`) and the Circuit, empty, with some stars, on another league and on a shut one (`screen_circuit*.png`), and Mode select again with the Circuit bar (`screen_mode_circuit.png`), and the Brawls page (`screen_mode_brawls.png`), and Practice with the dummy chosen (`screen_practice_dummy.png`), and the Accessibility settings (`screen_settings_access.png`), the events calendar (`screen_calendar.png`), Home with letters waiting and the inbox on five letters, one gift claimed (`screen_home_inbox.png`, `screen_inbox*.png`), and the Profile with its Collection button and the Collection book on five of its sets (horns too), one prize claimed (`screen_profile_collection.png`, `screen_collection*.png`), and the paint shop's Flair tab with the free underglow and trail on (`screen_paint5.png`) and its Flag tab with the free chequered flag on (`screen_paint6.png`), and the Colours tab with the robot mastered and chrome on, then back with the mastery finishes locked (`screen_paint0_mastered.png`, `screen_paint0_after.png`), and the Finishing moves screen, new and with two second moves earned (`screen_finishers*.png`), and the weekend event on a Wednesday, a Saturday and a Sunday with the clock moved for it (`screen_weekend_*.png`, `screen_home_weekend.png`, `screen_calendar_weekend.png`). `-addons <id>,<id>` fits the player's robot with those add-ons (for example `blade_t0,flamer_t0`), `-tuning <file>` tries changed balance numbers, `-shotevery n` photographs the fight every n seconds, `-name X` sets the player's name. `-keepprofile` plays on with the autoplay profile as it lies on disk, to try damaged saves. Autoplay uses its own throwaway profile (`player-autoplay.json`), never the player's. Every screenshot autoplay takes also checks the text on screen (`TextAudit.cs`): a label that is cut off, spills out of its box or the plate behind it, leaves the screen, or lands on another label is logged as a `[TextAudit]` line naming the screenshot and the label; a clean screen logs `all N labels in place`. Search the log for `[TextAudit]` after a `-screensshot` run.

The owner's art packs are copied into the Unity project by two scripts, and a third takes the faint cut-out film off the copies; run them again whenever a pack changes:

```powershell
python ArtSource/tools/import_broadcast_pack.py
python ArtSource/tools/import_expansion_pack.py
python ArtSource/tools/clean_picture_film.py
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

The robot horns (section 7m) are mixed from the same recordings by their own script, which needs no packages:

```powershell
python ArtSource/audio/make_horns.py
```

The same `build_audio.py` makes the music: three new pieces edited from licensed Pixabay tracks in `ArtSource/audio/raw/music/`
(stereo OGG, levelled quietly under the effects, looping on the beat). Battle A trades 16-bar sections of two 129 BPM
tracks, beat-matched, with real metal hits marking each change; Battle B is an industrial metal track with a second
track's drop punched in through metal impacts and an air blast; the menu is a stadium track over a real stadium crowd.
The game picks one battle piece per match. `build_audio.py` borrows its filters from `make_audio.py`.

**The owner's models (16 Dec 2026).** The 8 robots and two arenas in game are now the owner's own Blender files
(in `ArtSource/OwnerArtPacks`: `Robots/models/<Name>/<Name>_Red.blend`, `Arenas/models/<Name>/<Name>.blend`). Three scripts convert them; run them
again whenever the owner changes a file, then rebuild the game:

```powershell
& "D:\Blender\blender.exe" -b --factory-startup -P ArtSource/blender/import_owner_robots.py -- --out .
& "D:\Blender\blender.exe" -b --factory-startup -P ArtSource/blender/import_owner_arenas.py -- --out .
& "D:\Blender\blender.exe" -b --factory-startup -P ArtSource/blender/import_owner_props.py -- --out .
```

`import_owner_robots.py` (a table at the top says, per robot, which of the owner's groups are the weapon, the saw, and where
the sockets go) joins each robot into the game's parts (`Chassis`, `Wheel_*` on their axles, `WEAPON_Base` on its pivot,
`SPIN_Saw`, `Plate_L/R`), scales it so its wheels span the robot's hull in `Core`, thins it to about 16,000 triangles close
up and 4,000 far away, and exports it over `Art/Robots/<Name>/`. The Anvil's arm is lengthened 0.45 m so the hammer reaches.
The owner's materials become the game's paint zones (Enamel and Blue are the paint, `M_Primary`; Black, Edge, Iron, Rim,
Stripe and Tire keep their own); their textures are the same for all robots, so they are one shared sheet: run
`python ArtSource/tools/make_swatches.py` after the owner changes a texture (`extract_owner_maps.py` saves the packed maps
to `ArtSource/OwnerArtPacks/Robots/maps`). The wear shader tiles each zone's swatch across the owner's UVs, with
the shared normal map, under the paint colour and the wear. The red and blue corners show the owner's Enamel and Blue
textures as they are, so the robots match his `_Red` and `_Blue` renders; any other paint colour tints a grey copy of the
enamel. The game keeps these textures loaded itself (`GameBootstrap`): a shader's global texture is not a reference, and
freeing memory after a fight once threw them away, so every later fight showed white tyres and bare, untextured robots.

**The robots' colours.** The robots look as in the owner's Blender renders wherever they stand, because the robot shader
(`Shaders/Robot.shader`) brings his studio along: the light his three lamps give each side (measured on a white ball in his
file), their soft shine, and his AgX view, baked to a table by `ArtSource/blender/bake_robot_view.py`
(`Resources/Textures/RobotView.bytes`). The studio turns with the camera, and a low camera (garage, home screen, victory
poses) brings some light of its own. The arena's lamp still casts the shadows. Check sheet: `IronClash.exe -autoplay -matches 0
-coloursheet <garage or an arena's id> [-finish metallic] -shotdir <folder>`, then `python ArtSource/tools/compare_colours.py
<folder> <place> sheet.png` puts the game beside his renders and prints both average colours. `-screensshot -plain` tours the
menus in the standard paint.

`import_owner_arenas.py` turns each arena half a turn (so the game's x and y are the owner's), keeps the moving parts as
separate meshes on their pivots (`MOVE_Spikes`, `SPIN_Saw_*`, `MOVE_Grate_*`, `MOVE_Gate_*`, the `FX_Vent_*` points), cuts the
rest in five (`Venue_Floor` inside the walls and one piece a side, so the stands behind the camera are not drawn) and exports
into `Resources/Venues/`. It saves the packed textures to `ArtSource/OwnerArtPacks/Arenas/maps` and the game's copies
(2048 px at most) to `Resources/Venues/Textures`, plus two maps baked from the owner's node trees: the floor's metal-gloss map
(from the Satin roughness map) and the molten metal's glow (the Forged map through the owner's colour ramp). On import the
editor makes one URP Lit material per owner material in `Resources/Venues/Materials` (`VenueMaterials.cs`: the owner's
metallic, roughness, normal strength and glow; menu *Iron Clash > Build Venue Materials*), and `ArenaView` puts them on the
venue by name. The venue's logo is the game's own (`UI/Logo`).

**The industrial pack (21 Dec 2026).** The owner's second arena pack completed every venue: Substation, Championship
Cage, Scrapheap, Plate and Foundry, the three props, the three new crowds, and 33 menu pictures. Its files were sorted
into the project's folders: the `.blend` files and their review FBX under `ArtSource/OwnerArtPacks/Arenas/models/<Name>/`, the menu
pictures under `Resources/UI/` and the crowds under `Resources/Venues/Textures/`. The pack's importer replaced
`import_owner_arenas.py`; add `--square-only` to export just the five square venues, whose named parts (other than the
still arena) are kept as parts on their pivots. Its material patch is applied in `VenueMaterials.cs` (brass, copper,
ceramic, green, see-through glass and the four new crowds). Its notes are in `ArtSource/OwnerArtPacks/Arenas/notes/`.
`ArenaView.Venues.cs` drives the new venues' parts from the game's own rules, so they never disagree with the fight:
the Cage's hammers swing their quarter turn onto the plates and its pit doors slide 2.24 m apart, the Substation's arcs
jump from its terminals, the Scrapheap's floor rings sink as a rumble's pit grows, the Plate's rings fall away as Push
Out's edge closes, and a melted Foundry tile sinks into the molten metal. `import_owner_props.py` exports the podium's
steps (`RumblePodium`), the flag's mast (`RobotView`) and the Titan's bolt-on armour, which the game fits round each
robot's hull and wheels before scaling it up. The menu pictures are on the mode cards and buttons, the five screens'
backgrounds, the Collection's trophies, the Circuit's league tabs and the skill trial cards; every word on them is still
the game's own text, in the player's language. Each piece falls back to what was there before if its file is missing.

The add-on weapons and shields are the owner's models (Appendix A, 7n). Measure them, write the table of where each goes, and
convert them into `Art/AddOns/<Robot>/<ID>.fbx`:

```powershell
& "D:\Blender\blender.exe" -b --factory-startup --disable-autoexec -P ArtSource/blender/import_owner_addons.py
```

`measure_addons.py` prints the sizes `make_fittings.py` reads; both say how to run them at the top.

The Cage's crowd picture is cut from the owner's arena picture by a Python script (the other crowds are the owner's own files):

```powershell
python ArtSource/tools/make_arena_textures.py
```

The models, textures and art made from code before the owner's arrived (robots, weapons, the arena kit, the first logo and HUD,
the style frames) were removed on 22 Dec 2026, with their scripts. They are in the Git history (commit `d9936de`).

Robots, weapons and shields use the wear-and-damage shader `IronClash/Robot`: the importer switches their
materials to it, and the game sets each robot's damage from its health. Regenerate the wear masks, re-import the models after
a shader or importer change (menu *Iron Clash > Reimport All Art*), and photograph one robot at four damage levels:

```powershell
python ArtSource/tools/make_wear_textures.py
```

```powershell
& "D:\Unity\6000.3.7f1\Editor\Unity.exe" -batchmode -quit -projectPath IronClash -executeMethod IronClash.EditorTools.ArtImporter.ReimportAllArt -logFile Tools/logs/reimport.log
```

```powershell
IronClash/Builds/Windows/IronClash.exe -autoplay -wearshot jugg_anvil -shotdir Tools/shots/wear
```

Rebuild the paint patterns, race digits and stickers (then the flags, which use the stickers), and (after changing a robot model) find where they fit on it; the printed rows go into `Client/PaintLayout.cs`:

```powershell
python ArtSource/tools/make_paint_art.py
python ArtSource/tools/make_flag_art.py .
python ArtSource/tools/make_mastery_art.py .
blender -b --factory-startup -P ArtSource/blender/paint_layout.py
```

Unity turns every FBX in `Assets/_Game/Art/Robots/` and `Art/AddOns/` into a prefab under `Resources/` on import, and the game uses it
in place of the greybox. The import scripts share their export steps in `robot_common.py`.
Each robot's base weapon is a mesh named `WEAPON_Base` with its origin on its pivot (a spinning part is a mesh named
`SPIN_*` with its origin on its axle), both direct children of the root; the game
animates it by weapon type: the hammer swings, rams, lances and claws jab, wedges and forks lift, saws spin.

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

Is Quick Match fair whatever robot and add-ons are fitted (`Docs/balance/power-report.md`), and what is each thing worth in a
fight (prints the weights behind `PowerRating`; about 40 s)?

```powershell
dotnet run -c Release --project DotNet/BalanceSim -- 100 --power
```

```powershell
dotnet run -c Release --project DotNet/BalanceSim -- 120 --power --fit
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
