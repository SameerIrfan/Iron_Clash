# IRON CLASH MVP backlog

Status as of 25 Nov 2026. Grouped by workflow phase. Moves to GitHub Projects once the repository is on GitHub.

Legend: [x] done · [~] started · [ ] not started · (account) waits for an account you will create

## Phase 0: Foundations
- [x] Toolchain verified (Unity 6.3 LTS with Android, Blender 5.2, .NET, Python, Git LFS)
- [x] Repository, LFS rules, folder layout, build scripts (Android APK, Windows)
- [x] Spike C: script-to-device asset pipeline (Bolt model in game)
- [~] Spike A: netcode feel (simulation ready for prediction; network transport not built)
- [ ] Spike B: backend sign-in and server time (account: Unity Gaming Services)
- [ ] Google Play Console account and permanent package name (account)

## Phase 1: Pre-production
- [x] MVP system specs (`Docs/MVP-Specs.md`)
- [x] Combat balance pass and simulator (`Docs/balance/`)
- [x] Economy model and 30-day player simulation (`Docs/economy/`)
- [x] Technical design (`Docs/TechDesign.md`)
- [x] Art bible draft and three style frames (`Docs/ArtBible.md`)
- [x] Second robot (Anvil)
- [ ] Owner decisions: art direction, persistent damage, condition in battle (see MVP-Specs section 12)

## Phase 2: Networked combat prototype
- [x] Drive model, controls (touch, keyboard, gamepad), camera
- [x] Five MVP weapons, hazards, AI opponent, match flow, Final Blow
- [x] Autoplay soak and screenshot mode
- [ ] Network transport (LiteNetLib), dedicated .NET server, client prediction and reconciliation
- [ ] Playtests on your phones; fun gate G2

## Phase 3: Asset production
- [x] Parts library, robot build pipeline, review sheets, Unity import automation
- [x] Bolt, Anvil
- [x] Dart, Riveter, Bulwark, RoboRage, IronCrusher, Yard Dog
- [~] Weapon models: 5 add-on weapons and 2 shields done; the 4 tier looks not started
- [x] Damage-state shader (wear, chips, grime, scorch from condition and health)
- [x] Detachable side plates in game (thrown off below 50% and 25% health, sparking mounts)
- [x] Arena kits (Scrap Yard, Furnace Pit)
- [x] Realistic combat box: kick plates, polycarbonate walls (glass shader), corner columns, gates, floor-slot saws, chrome spikes
- [x] Music: three new pieces edited from licensed Pixabay tracks (two battle, one menu), quieter, one battle piece per match
- [x] Sound effects mixed from real recordings (Mixkit, Pixabay; credits in Docs/AudioCredits.md): impacts, motors, pneumatics, saws, flames, arena horn/buzzer/alarm, crowd, wall hits
- [x] Garage scene: the menu robot stands on the painted garage turntable (and the title arena floor), matched camera, contact shadow, rim lights
- [x] Base weapons and add-on moving parts import in place (they were under the floor)
- [ ] UI kit, icons, logotype; VFX textures; audio

## Phase 4: Core gameplay
- [x] Robot attributes, archetypes, weapons, hazards, timeout scoring, Final Blow (in Core)
- [ ] Secondary weapon slot in the UI; utility and defence slots
- [ ] Practice mode training dummy
- [ ] Vertical slice gate G3

## Phase 5: Multiplayer and backend
- [x] Matchmaking rules with bot backfill (in Core, tested)
- [x] Social rules and service interfaces with local stand-ins (in Core, tested)
- [ ] Live services: UGS Authentication, Friends, Cloud Code, Cloud Save (account)
- [ ] Google Play Games and Facebook sign-in adapters (account)
- [ ] Friendly Matches over the network, invites, push notifications

## Phase 6: Meta progression
- [x] Condition, repair, workshop, upgrade and wallet rules (in Core, tested)
- [ ] Apply the persistent-damage decision
- [ ] Inventory, garage, workshop and fusion screens wired to the backend

## Phases 7-12
- [ ] See the workflow document; nothing started.
