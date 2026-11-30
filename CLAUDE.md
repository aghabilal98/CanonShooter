# Cannon City — project notes

Read this first. It records what the game is, what was decided, what this project took from Ricochet Rush and the
kung fu project, and what each milestone chat has to do. Last updated 2026-11-30.

## What this is

A cartoon **multiplayer battle royale** for the web (Poki first, then other portals and Playgama; Steam later with
better characters and buildings). 16 fighters are fired out of cannons over a toy city, land within 5–10 s, loot guns,
throwables and cars, and the last one standing wins a 6–8 minute match. A high three-quarter camera, portrait on
phones.

- **Design document (GDD v0.1):** Claude Doc "Cannon City — Game Design (v0.1)",
  https://claude.ai/artifact/XP6Z4yFAAbjGjvuQuuH5y5 . Read it with the docs tools, never by web fetch. A PDF copy is
  `Docs/CannonCity_GDD_v0.1.pdf`. **The owner cannot open claude.ai docs in the app's browser** (and has no Chrome
  here), so after changing the doc, export it again (docs `export`, pdf, `pictures: "fit"`), decode it over the PDF
  and send it with SendUserFile `display: "render"`. Keep the doc, the PDF and these notes in step.
- **Status (2026-11-30):** **M0 done** (session 2). **M1 playable** (session 3, below): the offline slice is in
  code and runs in a Poki WebGL build (home, cannon deck, cannon aim, flight, landing, loot, four guns, grenades,
  zone, knockouts, 15 bots, results), every input going through the Local backend's net session. The M1 gate (fun
  against bots, 30 fps on a mid-range phone in portrait) still needs the owner's playtest; see "Next". Nothing of
  M0 or M1 is committed yet (the owner says when).
- **Way of working (owner):** each milestone runs in its own chat to save tokens. Update the status, the session log
  and the "next" list here at the end of every chat.

## Decisions (owner, 2026-11-27)

| Question | Decision |
| --- | --- |
| Name | Cannon City (check portals for name clashes before launch) |
| Multiplayer | From the start, **modular**: one game build that links to several backends (Local/offline first, Poki's free peer-to-peer library for M2, Playgama's multiplayer later — Playgama will give access, dedicated servers for Steam) |
| Platforms | Web first, Poki the priority; Steam later |
| Lobby size | 16 for now, a value in the settings ScriptableObject so it can grow |
| Bots | Player-style names, presented and counted as players (keep a `labelBots` setting as a fallback if a portal requires it) |
| Camera | A high three-quarter view from above and behind (about 55°, fixed heading on the street grid), as in the owner's reference screenshot of 2026-11-27, which replaced third person; buildings in the way fade. Portrait on phones, landscape forced only if portrait does not perform |
| Touch aim | Aim help on by default; in portrait, auto-aim at the closest enemy inside a set range |
| Arrival | Fired from a cannon, landing within 5–10 s |
| Map 1 | Fights outdoors only (streets, plazas, roofs); buildings improved later |
| Theme | Cars to get into and crash, bazookas, explosions are core; cartoon, **no blood** |
| Art | Ricochet Rush's city and characters (Pocket Sniper art); animations from the kung fu project (UFE) and Mixamo |
| Project | This folder, its own git repo (branch `main`, no remote yet; the owner creates it) |
| Ricochet Rush | Its schedule is discussed later |

Design switches and tunables belong in the settings asset (`CannonSettings`, `Resources/CannonSettings.asset`, menu
Cannon City/Settings, read through `.Current` at use time like Ricochet Rush's `RicochetSettings`), not in constants
or `#if`s.

## Source projects (read only)

| Project | Path | What we take |
| --- | --- | --- |
| Ricochet Rush | `C:\Users\farman.TERAFORTLHR\Downloads\RicochetRush` | Settings, URP setup, art (its `ThirdParty`), UI kit, shaders, and in M0 the code framework. Its `CLAUDE.md` documents all of it |
| Kung fu (UFE) | `D:\kung-fu-new` | Humanoid animation clips. Its editor is often open; only read files, never open it in our editor |
| Pocket Sniper | `C:\Users\farman.TERAFORTLHR\Downloads\Pocket Sniper` | The original art source (already in `ThirdParty`); never open or edit it |
| Mixamo locomotion | `C:\Users\farman.TERAFORTLHR\Downloads\Locomotion Pack` | Walk, run, strafes, turns, jump, idle FBX clips |
| Fun-Factory | `D:\Fun-Factory` (Unity 6000.0.82f1) | Humanoid clips (owner, 2026-11-30: "you can use locomotion animations from this project too"): Invector-3rdPersonController's shooter, locomotion, ladder and melee sets, Unity Starter Assets' locomotion, a Mixamo punch. Only read files, never open it in an editor |

Copy files in, never link or edit them in place. Copied code moves to namespace **`CannonCity`**.

## Project setup (2026-11-27)

- Unity **6000.0.82f1**, URP **17.0.4**, active target **WebGL**. `ProjectSettings/` and `Packages/` (manifest and
  lock) are copies of Ricochet Rush's: legacy Input Manager only, trimmed engine modules, WebGL code optimization and
  stripping as Ricochet Rush set them, MCP-for-Unity package.
- Changed from Ricochet Rush: product name **Cannon City**, a new `productGUID`, application id
  `com.DefaultCompany.CannonCity` (company name still undecided, shared with Ricochet Rush), WebGL define
  `PLATFORM_POKI`. Since M0 the portal templates are in `Assets/WebGLTemplates` (each build picks its own through
  `PlatformBuildHub.ApplyPlatform`) and the build list holds `Assets/CannonCity/Scenes/Main.unity`.
- Git: Ricochet Rush's `.gitignore` and `.gitattributes` (LFS for binaries) plus `*.anim` in LFS (the humanoid clips are
  large YAML). `git lfs install --local` done.

### What is in Assets

| Path | From | Notes |
| --- | --- | --- |
| `ThirdParty/` | Ricochet Rush `Assets/ThirdParty` (GUIDs kept) | Polygon Mini City, buildings, Simple Vehicle Pack (separate-part cars), Low Poly Guns (11 guns + bullets/casings), Breakable Windows, Epic Toon FX and the stylized explosions (converted to URP), Pocket Sniper audio, characters and Mixamo clips (`Up_Animations`), GUI Mobile Hyper-Casual kit, Pocket Sniper UI art. `BloodSplatCritical.prefab` left out (no blood). Third-party scripts that came along: BreakableWindow, ETFXRotation, ETFXPitchRandomizer, destroyMe |
| `TextMesh Pro/` | Ricochet Rush | TMP shaders and settings only; default font is Russo One SDF in `CannonCity/Resources/FoxUI` |
| `UniversalRenderPipelineGlobalSettings.asset`, `DefaultVolumeProfile.asset` | Ricochet Rush | |
| `CannonCity/Rendering/` | Ricochet Rush `Rendering` | `PC_RPAsset`, `Mobile_RPAsset`, their renderers, `PostFX.asset` (grade), `CannonPostProcessData.asset` (renamed from `RicochetPostProcessData`; no film-grain textures, so **keep Film Grain at 0**). Graphics/Quality settings point here by GUID |
| `CannonCity/Generated/` | Ricochet Rush `Generated` | Bright toon copies of the pack materials (`Look/`), character materials, `Pedestrian.controller`, `Sky.mat`, `Bumpo SDF.asset`. Made by `CityKitBuilder`/`UiKitBuilder`, ported in M0 and pointed at this folder (not run yet) |
| `CannonCity/Resources/FoxUI`, `Resources/Shaders` | Ricochet Rush | Fonts (Russo One SDF), icons, frames; `RushToonLit`, `RushSoftParticle`, `RushHologram`, `RushOutline` shaders, renamed `CannonCity/ToonLit` etc. in M0 (materials find them by GUID; code by these names) |
| `CannonCity/Animations/UFE/RobotKyle` (59), `UFE/Ethan` (37) | `D:\kung-fu-new` UFE demo characters | All Humanoid: punches, kicks, hit reactions, knock-back, fall down, stand up, take-off, landing, crouch, dash, walks |
| `CannonCity/Animations/UFE/Extras` (13) | `D:\kung-fu-new/Assets/Anims` | Humanoid: `Rolling_Front` (landing roll), YMCA, Northern Soul Spin, two other dances, idles, attack combos |
| `CannonCity/Animations/Mixamo/LocomotionPack` (12 FBX) | `Downloads/Locomotion Pack` | Idle, walking, running, strafes, turns, jump; skeleton only. Humanoid, avatar from each file, cycles loop, no materials (`MixamoImportSetup`, M0). `Remy.fbx` (28 MB character) left out |
| `CannonCity/Scripts`, `Editor`, `Plugins`, `Scenes/Main.unity`, `Resources/CannonSettings.asset`, `link.xml` | M0 (Ricochet Rush framework + new code) | See "Code layout" below |
| `PlatformSDK/`, `Poki/`, `CrazySDK/`, `Plugins/*.jslib`, `WebGLTemplates/` | Ricochet Rush (GUIDs kept), M0 | Portal SDKs and the five page templates (rebranded CANNON CITY, new loading tips, "LOADING THE CANNON"). Kept at the Assets root like Ricochet Rush; an `.asmref` in each SDK's `Scripts` puts them in `CannonCity.Portal` |

| `CannonCity/Animations/Invector/{Shooter, BasicLocomotion, Melee}` (8 FBX, 96 clips) | `D:\Fun-Factory` Invector-3rdPersonController (Asset Store pack), metas kept | `Shooter_StrafeMoveset` (aimed idle, 4-way walk, crouch walk, run), `Shooter_Shot&Reload` (shots and reloads for rifle, pistol, shotgun, sniper, RPG; `Grenade_aim`, `Grenade_throw`), `Basic_StrafeMoveset`, `Basic_FreeMovement`, `Basic_Actions`, `Ladder_Action_Animation_L/R` (idle, climb, enter and exit top and bottom, jump off), `Melee_StrafeMoveset`. Clip splits as Invector made them; avatar now made from each file (they copied V-Bot's, which we do not have) |
| `CannonCity/Animations/StarterAssets` (8 `.anim.fbx` + `license.txt`) | `D:\Fun-Factory` Unity Starter Assets (Unity Companion License) | Idle, walk, two runs (`Run_N`, `Run_S`), jump, in air, walk and run landings; avatar now made from each file (they copied the Armature's) |
| `CannonCity/Animations/Mixamo/Extras/Standing Melee Punch.fbx` | `D:\Fun-Factory/Character/NewCharacters/Locomotion Pack` | Mixamo punch. `Character/Breathing Idle.fbx` was left out: 35 MB with a whole character mesh, and we have a Mixamo idle |

Not usable: UFE's Mike and Mecanim Bot clips are Generic (3ds Max biped bones), so they were not copied.

## Code layout (M0, M1)

Everything in namespace `CannonCity` (editor tools `CannonCity.EditorTools`). Framework classes kept their Ricochet
Rush names (`RushAudio`, `RushVfx`, `RushHud`, `FoxUiKit`...); copies came from Ricochet Rush commit `6003d90`
(its uncommitted changes are game code only). One assembly per GDD layer, plus `CannonCity.Core`:

| Assembly (`Assets/CannonCity/Scripts/...`) | References (ours) | Holds |
| --- | --- | --- |
| `CannonCity.Core` (`Core/`) | — | `CannonSettings` (Resources asset, `.Current`) with every M1 tunable: match flow (`lobbySeconds` 15, `offlineLobbySeconds` 6, launch window 10 s), cannon flight (5–10 s, 15 m steer, dive), fighters (100/100, walk 3 / run 5.5 / sprint 7 / crouch 2, jump 1.2 m), the gun table (`GunStats[]`: Revolver, Uzi, Shotgun, AK-47 from the GDD), grenade, heals and vests, loot odds, the five zone phases (`ZonePhase[]`), bot skills (`BotSkillStats[]`: reaction, aim error, throws, share), netcode (`snapshotRate` 15, `interpolationMs` 100, lag compensation 200 ms), the Local backend's `simLatencyMs`/`simJitterMs`/`simLossPercent`, camera (55°, 16 m / 40° landscape, 24 m / 64° portrait, lead, scope lean, see-through radius), touch aim help. Enums `NetBackendKind`, `GunKind`, `AmmoKind`, `BotSkill` |
| `CannonCity.Sim` (`Sim/`) | Core | The rules, headless. `World/MapCollision` (the sim's own collision: axis-aligned solids in a 10 m grid; cylinder push-out, ground height, grid-walking raycasts; never Unity physics), `World/MapLayout` (Map 1 generated in code from a fixed seed: 5×5 blocks of 70 m, 20 m streets, 139 buildings, eight named places, the pier and 24 cannons, 213 loot spots; `MapLayout.Map1` shared), `World/NavGrid` (2 m street-level grid, A* with line-of-sight smoothing), `SimTypes` (`FighterInput` 17 bytes a tick, `MatchPhase`, `FighterMode`, `ItemType`, `Pickup`, `Projectile`, `SimEvent`), `Fighter` + `FighterMotor` (movement shared by the authority and the predicting client) + `FlightPath`, `Zone` (circles from the seed, times from the match clock), `LootSystem` (initial loot from the seed, the same ids on every machine), `MatchSim` (+ `.Combat`: hitscan with a flat aim line and automatic height, lag-compensated rewind, pellets, falloff, head shots, fists, grenades, blasts and flinging, damage, knockouts; `.Items`: slots, reloads, heals, vests, walk-over pickups, gun swap with Use, the piñata drop), `Bots/BotBrain` (`BotDirector`: plan / tactics / hands, landing choice, A* paths, a sight-ray budget, hearing, aim error that tightens over a burst, grenades; `BotNames`). **Must not reference presentation or UI** |
| `CannonCity.Net` (`Net/`) | Core, Sim | The backend interfaces from M0, plus the net session: `NetBuffer` (writer/reader, cm positions, 16-bit angles, varints), `NetMessages` (`NetMsg` Hello/Welcome/Input/Snapshot/Events, `SnapFighter`, `PrivateState`, events with a presence mask), `MatchHost` (runs `MatchSim` and the bots, one input per player per tick with catch-up, events reliable every tick, snapshots unreliable at `snapshotRate` with the receiver's private block), `MatchClient` (sends each input with the two before it, predicts its own fighter on foot and replays unacked inputs, interpolates the others 100 ms back, holds others' events until their tick, pickups from the seed plus events, the zone from the seed) and `NetSession` (routes messages to the host and client halves) |
| `CannonCity.Net.Local` (`Net.Local/`) | Core, Net | `LocalBackend` (offline loopback, now with the lag simulator: half the round trip each way, jitter, unreliable messages dropped, reliable ones a round trip late and in order; `?lag=`, `?jitter=`, `?loss=` on a web build), `LocalMatchmaker`, `LocalIdentity`, `LocalInvite` |
| `CannonCity.Net.PokiP2P` / `.Playgama` / `.Server` | Core, Net | Empty; define constraints `NET_POKI_P2P` / `NET_PLAYGAMA` / `NET_SERVER`, so an adapter compiles only into builds that define it |
| `CannonCity.Portal` (`Portal/` + `.asmref` in `PlatformSDK/Scripts`, `Poki/Scripts`, `CrazySDK/Scripts`) | Core | `WebPortalBridge` (unchanged apart from `SetGameContext(mode, map, fighters)`), `IPortal` + `WebPortal` (`Portals.Current`), `GameEvents` (events stamped with match number and id; `[CC-EVENT]` console lines, `window.cannonCityEvents`, `cannoncity:event`, dataLayer `cc_*`). CrazySDK's editor scripts got their own `CrazyGames.Editor.asmdef` |
| `CannonCity.Game` (`Game/`) | Core, Sim, Net, Portal (+ URP, TMP, uGUI) | `CannonGame` (scene entry: camera, sun, PostFX, audio, backend, the `MatchRunner`), `Match/MatchRunner` (the session, the fixed 30 Hz loop: controls → client input → host tick; views, camera modes, kill feed, knockout and win state, `match_start`/`match_end` events, gameplay start/stop), `Match/PlayerControls` (+ `TouchControls`, written by the UI: WASD and mouse, sticks, aim help and portrait auto-aim with sight rays, cannon drag-and-release, grenade hold-and-release), `Camera/FollowCamera` (55°, fixed heading, lead, portrait distance, cannon/flight/spectate modes, shake; sets `_CCSeeThrough`), `World/MapView` (dresses `MapLayout` as a toon blockout and merges it into about one mesh per material and 120 m chunk; box colliders for ragdolls only; cannons with turning barrels), `World/FighterView` (fat guy + `Outfits` + the fighter animator, the gun on the right hand pointing along the aim, name tag, umbrella, ragdoll, hit flash; a toy figure without the kit), `World/FighterKit` (+ runtime `Ragdoll`), `World/MatchViews` (pickups near the camera, grenades, gas wall and next circle, landing ring and arc, throw circle, aim-lock ring), `World/Outfits` (from Ricochet Rush), `Visuals/GreyboxKit` (from Ricochet Rush, own lathe and world font), `Visuals/MatchEffects` (procedural RushVfx bursts, tracers, sounds by distance), `Audio/`, `Display/`, `World/CityKit` |
| `CannonCity.UI` (`UI/`) | Core, Sim, Net, Portal, Game (+ TMP, uGUI) | `RushHud` (home: title, name, PLAY, SOUND, controls line; dev line with `?fps=1`: fps, ping, KB/s, prediction correction), `RushHud.Match` (fighters left, KOs, gas timer, kill feed, minimap with the zone rings, phase banners, health and armour, weapon slots with ammo, items, pick-up prompt, reload and heal progress, gas tint, hit flash, spectating line), `RushHud.Touch` (floating sticks, FIRE/JUMP/CROUCH/SCOPE/NADE/RELOAD/HEAL/PICK UP/DIVE, cannon drag; the results card with PLAY AGAIN behind a commercial break; `HoldButton`), `FoxUiKit`, `UiKit`, `RushHudPrimitives` |

UI reads the game (the HUD finds `CannonGame.Instance`); the game never references UI. Scripts outside any asmdef
(the third-party art scripts, `PlatformSDK/Editor`, `Poki/Editor`, `CannonCity/Editor`) compile into the predefined
assemblies, which see all of ours. `link.xml` keeps all our assemblies whole (JS `SendMessage` into the portal SDKs,
self-registering adapters, JsonUtility).

**Shader:** `CannonCity/ToonLit` got `_SeeThrough` (per material) and the global `_CCSeeThrough` (the followed
fighter in view space): see-through materials cut a dithered hole round the fighter where they stand in front of
them, in the colour and depth passes (shadows stay). MapView gives buildings, canopies, tree tops, containers and
awnings see-through materials.

**Editor tools** (`Assets/CannonCity/Editor`, menu Cannon City): `CannonProjectSetup.ApplyAll` (player settings,
settings asset, TMP font, Main scene with `CannonGame` + `Hud`, animation import, fighter kit), `CannonSettingsMenu`,
`CannonBatchBuild` (`BuildAll`, `BuildPoki`, `BuildPokiTest`, `BuildPokiDebug`, `BuildCrazyGames`, `BuildYouTube`,
`BuildWeb`; `BuildAll` switches the project back to Poki at the end; refreshes the UI, City and Fighter kits that
exist), `UrpSetup`, `CityKitBuilder` and `UiKitBuilder` (**not run yet**), `FighterKitBuilder` (M1: writes
`Resources/FighterKit.asset`: the fat guy made readable and scaled to 1.8 m (×1.24), the outfit material,
Revolver/Uzi/Shotgun/AK-47 measured with a grip point; and `Generated/Fighter/Fighter.controller` + `UpperBody.mask`:
an unarmed Invector free/strafe blend tree with mirrored left strafes, an armed Invector shooter strafe tree, an aimed
crouch tree, sprint, falling, the landing roll; an upper-body layer with rifle or pistol shots and reloads (by the
`Heavy` parameter), the grenade throw and the Mixamo punch; sets loop on the locomotion clips), `M1Probe` (`RunAll` =
the kit, then `Run`: Map 1's numbers, two bot-only matches, a lagged net session with a scripted player, preview
renders, all written to `Builds/Previews/m1_*`), `RushFontAssetBuilder`, `AnimationImportSetup`, `RetargetProbe`.
Not ported: `AssetContactSheet`, `LevelPreview`, `IntroProbe` (Ricochet-specific).

**Checks:** `bash Tools/compile_check.sh` (or `python Tools/compile_check.py`) compiles every asmdef on its own with
only its declared references, in dependency order, and checks the layering rules on the asmdef files (Sim → Core
only, and so on); `... webgl` does the runtime assemblies once per portal define; `EXTRA_DEFINES="NET_POKI_P2P"`
compiles an adapter in. Needs `Library/ScriptAssemblies` from an import. Headless M1 check: `Unity.exe -batchmode
-quit -projectPath . -buildTarget WebGL -executeMethod CannonCity.EditorTools.M1Probe.Run -logFile Logs/m1_probe.log`
(a few minutes; not `-nographics`, it renders). `.claude/launch.json`: `cannon-poki` serves `Builds/WebGL_Poki` on
**127.0.0.1:8775** (8776 YouTube, 8777 Poki debug; Ricochet Rush uses 8765–8767). `python Tools/build_sizes.py`
(Poki budget 20 MB from the GDD), `python Tools/zip_build.py` (writes `Builds/CannonCity_Poki_<date-time>.zip`),
`python Tools/youtube_split_build.py Builds/WebGL_YouTube`.

## Next: finish M1 (its own chat) and then M2

M1's list from the GDD (high follow camera, portrait and landscape, cannon launch, 4 guns and a frag grenade, Map 1
blockout, zone, knockouts, 15 bots, every input through the Local backend with lag) is in code since session 3.
**Gate still open:** fun against bots, and 30 fps on a mid-range phone in portrait. To do, roughly in this order:

1. **Play it.** Owner playtest on desktop and a phone (portrait). Watch: camera distance and lead in portrait, touch
   sticks and auto-aim, cannon drag, match pace (bot-only matches end in 3–5 min against the GDD's 6–8: bots fight
   from the first seconds; tune `botSightRange`, bot skills and the loot odds in the settings asset), the see-through
   hole, name tags, HUD layout on a notched phone.
2. **Phone performance:** measure fps on a mid-range phone (`?fps=1`); the city is about 60 merged renderers, 16
   skinned fighters with shadows; if needed lower shadow distance or turn fighter shadows off on the low tier.
3. **Missing from M1 so far:** roof ladders (the Invector ladder set is copied; roofs are reached by landing or crate
   stairs); a 2 s kill cam (now the camera follows whoever knocked you out); the other fighters' landing dots on the
   cannon view; UFE hit, blast and emote clips (blasts use Invector falling, there is no flinch clip); local shot
   effects ahead of the authority (with lag on, your own tracer waits a round trip).
4. **Art:** port Ricochet Rush's `CityBuilder` grid mode or dress the blockout with City Kit pieces (run Build City Kit
   then; mind the Poki 20 MB budget), and run Build UI Kit for the HUD pills.
5. Replace Jet Rush's music and effect recipes in `RushSynth` when the game has its own sounds; fix the three
   `enableWordWrapping` obsolete warnings in `RushHudPrimitives` when touching it.

M2 (online over Poki's peer-to-peer library) builds on the net session as it is: add the adapter, a settings hash in
the welcome, the full pickup list in the welcome for late joiners, snapshot deltas and relevancy (GDD: under
20 KB/s at 24 fighters; M1 sends every fighter every snapshot, about 4 KB/s at 16), and shots on the unreliable
channel.

## Working conventions (from Ricochet Rush)

- Plain `MonoBehaviour` singletons, public inspector fields, partial classes for big managers; every tunable in the
  settings asset, read at use time.
- **Multiplayer rules from day one:** all play goes through input commands (players and bots alike); rules live only
  in the simulation; presentation only reads; every random number from the match's seeded generator; no
  `Time.timeScale` during play; everything that changes in a match has a network id.
- Portal calls only through `WebPortalBridge`; no break before the session's first match; every rewarded button says
  what it pays.
- Verify with the compile check, then the editor, then a WebGL build on localhost; say which were done.
- A batch build or import holds the project lock (`Temp/UnityLockfile`): tell the owner first, and never start one while
  an editor has this project open. This machine has 16 GB RAM and often other editors open; check free memory first.
  `Start-Process -Wait` hangs on Unity's child processes; call Unity.exe directly or use `-PassThru` + `WaitForExit()`.

## Session log

### Session 1 (2026-11-27, in the Ricochet Rush chat) — design and project creation

- GDD v0.1 written (16 sections, milestones and architecture diagrams); owner answered the open questions the same day.
- This folder created with `git init`, settings and assets copied as above. First commit `c1e41bb` (3,598 files,
  912 of them in LFS, about 141 MB); not pushed, there is no remote yet.
- **Verified:** first headless import (`Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -logFile
  Logs/first_import.log`) exited 0 after a 151 s asset refresh: 32 packages resolved (MCP-for-Unity included), scripts
  compiled (only the four third-party scripts exist), no missing references. Two FBX rig errors ("Invalid Avatar Rig
  Configuration") on `ThirdParty/Models 1/DrawFightChar/characters/stonemonster_color.fbx` and `skeleton.fbx` come from
  the Pocket Sniper models and also appear in Ricochet Rush; those models are not planned for use.
- **Not verified:** opening the project in the Unity editor with a window, any scene, any build.

### Session 2 (2026-11-30, M0 chat, started from the Ricochet Rush chat) — M0

All four M0 items done; see "Code layout" above for what exists. Nothing committed (waiting for the owner).

1. **Framework copied** from Ricochet Rush (`Tools/` scripts too). `compile_check.sh` was rewritten as
   `compile_check.py` (the `.sh` calls it) because Ricochet Rush's version compiles everything as one assembly and
   could not see asmdef boundaries.
2. **Assemblies and backend interfaces** as in "Code layout". The portal SDKs needed `.asmref` files: an asmdef
   assembly cannot reference Assembly-CSharp, so code left there would be out of reach of `WebPortalBridge`.
3. **Main scene and builds.** `CannonProjectSetup.ApplyAll` ran headless (exit 0, no compile errors in Unity; only
   the obsolete-API warnings that Ricochet Rush has too) and made `Resources/CannonSettings.asset` and
   `Scenes/Main.unity` (CannonGame with the PostFX profile, Hud). `CannonBatchBuild.BuildAll` (about 15 min, DiskSize):

   | Build | Size | Notes |
   | --- | --- | --- |
   | CrazyGames (brotli) | **7.90 MB** (7.53 MiB): wasm 5.83 MB, data 1.91 MB, framework 0.08 MB | Gate "empty build near 8 MB": **met**. Ricochet Rush's empty build was 8.35 MB |
   | YouTube (brotli + JS fallback, split) | 7.99 MB | `youtube_split_build.py`: 4 data parts, 12 wasm parts |
   | Poki (uncompressed for Poki's CDN) | 32.0 MB on disk (wasm 23.9, data 7.6), gzip estimate 10.5 MB | With brotli on Poki's CDN it is about the CrazyGames figure |

   Smoke test of the Poki build on 127.0.0.1:8775 (served like `cannon-poki`, browser pane): loads (the rebranded loading screen
   was not caught on screen), `[PlatformManager] Platform: Poki`, Poki SDK initialised, the framework-check card reports Poki with
   rewarded ads, Local backend, a room with 16 seats and **loopback OK**, a guest player, landscape; the toon cannon
   renders under URP with the PostFX volume; `window.cannonCityEvents` has `session_start`; TEST REWARD ran Poki's local
   rewarded break (game paused and muted, `reward = True`, `measure(ad, m0_test, rewarded-granted)`); portrait at
   375x812 lays out (60 fps there). Console: only URP's usual "Hidden/CoreSRP/CoreCopy" and "HDRDebugView" not-supported
   lines. The card overlapped the subtitle in landscape and the cannon was too close in portrait; both fixed, the
   three builds made again (sizes within a few KB of the first run) and checked again: landscape 1280x720 at 60 fps, a
   portrait-shaped pane, AD BREAK ("BREAK FINISHED": the first break of a session is skipped by design), SOUND
   on/off, and the guest name kept across reloads. The project was left on Poki (template, `PLATFORM_POKI`,
   uncompressed); `BuildAll` now does that itself.
4. **Retargeting.** `MixamoImportSetup` (now `AnimationImportSetup`) set all 12 Mixamo FBX to Humanoid; every avatar is valid. `RetargetProbe`
   (headless, ~1 min) plays clips on `ThirdParty/Models 1/fatGuy_riggrd.fbx` (avatar human and valid) and writes
   `Builds/Previews/retarget_sheet.png` (three-quarter front), `retarget_side.png` (profile) and `retarget_probe.txt`.
   Result: **the clips retarget cleanly.** Mixamo running and walking look like the reference Mixamo run made on this
   model (`FatGuy1@Goofy Running`, which Ricochet Rush's citizens use); the jump's crouch and the UFE `Run_Loop`,
   `Rolling_Front` (full roll on the ground), `KnockBack` and `PunchStandingHeavy` play with no twisted joints, the feet
   on the ground and the hips in place. **To handle in M1:** the UFE fighting clips keep a fighting game's side-on
   stance (the body turned about 90° from the facing; the roll starts and ends turned too), so give them an
   orientation offset in the clip settings, or pick clips per use. The fat guy is small at import scale (head bone
   0.81 m, hips 0.42 m); Ricochet Rush scales its characters in `CityKitBuilder`. (The first sheets showed the arms
   stuck in the model's bind pose: the probe renders every pose inside one editor frame and skinning ran once a
   frame. Fixed later the same day with `forceMatrixRecalculationPerRender`; the sheets were rendered again and the
   arms swing, punch and jump as they should.)

**Fun-Factory clips (same day, asked by the Ricochet Rush chat for the owner).** Copied the Invector, Starter Assets
and Mixamo-punch clips listed in the asset table with their metas (no GUID clashes). Every file had copied its
avatar from a model we do not have, so `AnimationImportSetup` switched all 17 to an avatar made from their own
skeleton; the headless import logged one "Copied Avatar Rig Configuration mis-match" for the punch before the switch
and none after; all 29 FBX in the Mixamo, Invector and Starter Assets folders now have a valid humanoid avatar.
`RetargetProbe.RunBorrowed` (`Builds/Previews/retarget_ff_*` on the fat guy, `retarget_ff_hero_*` on Pocket Sniper's
hero) plays `AimedWalkLeft`, `Reload_Rifle`, `Grenade_throw`, `ClimbLadder_Left`, `Crouch_WalkBack`, Starter Assets
`Run_N` and the punch, next to `FatGuy1@Jogging With Box` (arms forward, made on this model) as the reference. All
retarget cleanly: the rifle is held up at the shoulder, the hands work at the chest for the reload, the throw goes
overhead, the ladder climb reaches hand over hand, and the run and punch read. Hand positions from the chest match
between the fat guy and the hero within a few centimetres; the baked meshes follow the bones. Not done: an animator
using them, root-motion settings per clip, the right-hand ladder set and the other Invector clips by eye.

- **Not verified:** the project opened in the Unity editor with a window (all Unity runs were headless), the
  CrazyGames build in a browser (its template needs CrazyGames' servers), the YouTube build in the Yoola tester, a
  real (not first) commercial break, touch input, the editor tools that write kits (`UrpSetup`, `CityKitBuilder`,
  `UiKitBuilder`; compiled only).
- Ports: Ricochet Rush's port 8765 is also taken on this machine by another process; Cannon City uses 8775–8777 bound
  to 127.0.0.1. The browser pane can only use the launch config of the session's own folder, so a session opened in
  the Ricochet Rush folder serves Cannon City's build with `python -m http.server 8775 --bind 127.0.0.1 --directory
  Builds/WebGL_Poki` from the CannonCity folder and opens it by URL.

### Session 3 (2026-11-30, M1 chat) — M1 offline slice, playable

Everything in "Code layout" marked M1 was written this session (about 8,000 lines across Sim, Net, Net.Local, Game,
UI and two editor tools; the toon shader got the see-through hole). Decisions taken on the way:

- **The simulation has its own collision** (`MapCollision`, boxes in a grid) instead of Unity physics, so the rules
  run headless and the predicting client gets the authority's answers. Unity colliders exist only for ragdolls.
- **Map 1 is generated in code** (`MapLayout`, fixed seed) and dressed by `MapView` as a toon blockout, instead of
  porting `CityBuilder` and building the City Kit now (art and download size later). Roofs are reached by landing,
  or by crate stairs at the Construction Site and Rooftop Row; no ladders yet.
- **Aim is flat** with automatic height (GDD): a shot hits the first fighter along the aim line whose chest the
  muzzle can see; a hit near the middle of the body counts as a head shot. Crouching behind a 1 m crate hides you.
- **Loot and the zone come from the seed** on both sides; only pickup changes travel as events.
- **The fighter animator** uses Invector clips for everything on the base layer (unarmed and armed strafe sets,
  aimed crouch, sprint, falling, the roll) instead of the UFE clips, so no per-clip orientation offsets were needed.
- **No `Time.timeScale`, every random number from `MatchRandom`, all play through `FighterInput`** (bots too).

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass.
- Headless `M1Probe.RunAll` (twice): fighter kit built (scale 1.24, 4 guns, every clip found). Map 1: 139 buildings,
  288 props, 459 solids, 213 loot spots (249 pickups for seed 1, 91 of them guns), nav 74% open, all 203
  street-level loot spots reachable from the plaza. Two 16-bot matches finished: 16 launches and landings (landings
  from 16 s to 24 s), 15 knockouts, placements 1 to 16 each once, winners decided in 3.8 to 4.7 minutes, 0.05 ms per
  tick average for bots and rules (editor). Net session over the Local backend with 120 ms round trip, ±20 ms
  jitter, 5% loss: 14 snapshots/s, prediction corrections on foot 0.02 m mean (2.3 m worst), 4 KB/s down.
  Previews (`Builds/Previews/m1_*.png`): the map from above, the portrait street view with fighters holding guns,
  the cannon view. The city merges from 4,173 boxes to 615 renderers.
- Poki WebGL build (`CannonBatchBuild.BuildPoki`, data 8.5 MB and wasm 24.5 MB uncompressed, close to M0's empty
  build) on 127.0.0.1:8775 in the browser pane: loads with no new console errors; home screen over the city; a match
  started (PLAY through `unityInstance.SendMessage('Match','Play')`, see below); the deck with cannons and the HUD;
  the cannon aim view with the landing ring and arc and the auto-fire count; flight and landing on foot with the
  gas timer, the zone rings on the minimap, health and slots; bots knocking each other out (13 left a minute in).
  Found and fixed: before the first match nobody pumped the backend, so PLAY never got a room.
- **The browser pane throttles this page** to about 3 frames a second (Unity's own frame takes about 2 ms; even
  `setTimeout(0)` runs 5 times a second there), so the pane cannot judge frame rate or feel, and the computer tool's
  instant clicks fall between frames (UI buttons need a held press). Play it in a normal browser window.

**Not verified:** playing a match by hand (moving, shooting, picking up, throwing, the results card, PLAY AGAIN and
its commercial break), touch controls on a phone, the frame rate on a phone, the see-through hole in a running
build (only in the probe's render setup), the CrazyGames and YouTube builds (not rebuilt), grenade throws by bots
(0 in both probe matches before their wish for grenades was raised; not measured since).
