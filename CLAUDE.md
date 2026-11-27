# Cannon City — project notes

Read this first. It records what the game is, what was decided, what this project took from Ricochet Rush and the
kung fu project, and what each milestone chat has to do. Last updated 2026-11-27.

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
- **Status (2026-11-27):** project created, art and animations copied, no code yet. M0 is next.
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

Design switches and tunables belong in the settings asset (planned `CannonSettings`, read through `.Current` like
Ricochet Rush's `RicochetSettings`), not in constants or `#if`s.

## Source projects (read only)

| Project | Path | What we take |
| --- | --- | --- |
| Ricochet Rush | `C:\Users\farman.TERAFORTLHR\Downloads\RicochetRush` | Settings, URP setup, art (its `ThirdParty`), UI kit, shaders, and in M0 the code framework. Its `CLAUDE.md` documents all of it |
| Kung fu (UFE) | `D:\kung-fu-new` | Humanoid animation clips. Its editor is often open; only read files, never open it in our editor |
| Pocket Sniper | `C:\Users\farman.TERAFORTLHR\Downloads\Pocket Sniper` | The original art source (already in `ThirdParty`); never open or edit it |
| Mixamo locomotion | `C:\Users\farman.TERAFORTLHR\Downloads\Locomotion Pack` | Walk, run, strafes, turns, jump, idle FBX clips |

Copy files in, never link or edit them in place. Copied code moves to namespace **`CannonCity`**.

## Project setup (2026-11-27)

- Unity **6000.0.82f1**, URP **17.0.4**, active target **WebGL**. `ProjectSettings/` and `Packages/` (manifest and
  lock) are copies of Ricochet Rush's: legacy Input Manager only, trimmed engine modules, WebGL code optimization and
  stripping as Ricochet Rush set them, MCP-for-Unity package.
- Changed from Ricochet Rush: product name **Cannon City**, a new `productGUID`, application id
  `com.DefaultCompany.CannonCity` (company name still undecided, shared with Ricochet Rush), WebGL define
  `PLATFORM_POKI`, WebGL template `APPLICATION:Default` (the portal templates come in M0), no scenes in the build list.
- Git: Ricochet Rush's `.gitignore` and `.gitattributes` (LFS for binaries) plus `*.anim` in LFS (the humanoid clips are
  large YAML). `git lfs install --local` done.

### What is in Assets

| Path | From | Notes |
| --- | --- | --- |
| `ThirdParty/` | Ricochet Rush `Assets/ThirdParty` (GUIDs kept) | Polygon Mini City, buildings, Simple Vehicle Pack (separate-part cars), Low Poly Guns (11 guns + bullets/casings), Breakable Windows, Epic Toon FX and the stylized explosions (converted to URP), Pocket Sniper audio, characters and Mixamo clips (`Up_Animations`), GUI Mobile Hyper-Casual kit, Pocket Sniper UI art. `BloodSplatCritical.prefab` left out (no blood). Third-party scripts that came along: BreakableWindow, ETFXRotation, ETFXPitchRandomizer, destroyMe |
| `TextMesh Pro/` | Ricochet Rush | TMP shaders and settings only; default font is Russo One SDF in `CannonCity/Resources/FoxUI` |
| `UniversalRenderPipelineGlobalSettings.asset`, `DefaultVolumeProfile.asset` | Ricochet Rush | |
| `CannonCity/Rendering/` | Ricochet Rush `Rendering` | `PC_RPAsset`, `Mobile_RPAsset`, their renderers, `PostFX.asset` (grade), `CannonPostProcessData.asset` (renamed from `RicochetPostProcessData`; no film-grain textures, so **keep Film Grain at 0**). Graphics/Quality settings point here by GUID |
| `CannonCity/Generated/` | Ricochet Rush `Generated` | Bright toon copies of the pack materials (`Look/`), character materials, `Pedestrian.controller`, `Sky.mat`, `Bumpo SDF.asset`. Made by Ricochet Rush's `CityKitBuilder`/`UiKitBuilder`; when those tools are ported, point them at this folder |
| `CannonCity/Resources/FoxUI`, `Resources/Shaders` | Ricochet Rush | Fonts (Russo One SDF), icons, frames; `RushToonLit`, `RushSoftParticle`, `RushHologram`, `RushOutline` shaders (still named `RicochetRush/...` inside; materials find them by GUID, so renaming is safe) |
| `CannonCity/Animations/UFE/RobotKyle` (59), `UFE/Ethan` (37) | `D:\kung-fu-new` UFE demo characters | All Humanoid: punches, kicks, hit reactions, knock-back, fall down, stand up, take-off, landing, crouch, dash, walks |
| `CannonCity/Animations/UFE/Extras` (13) | `D:\kung-fu-new/Assets/Anims` | Humanoid: `Rolling_Front` (landing roll), YMCA, Northern Soul Spin, two other dances, idles, attack combos |
| `CannonCity/Animations/Mixamo/LocomotionPack` (12 FBX) | `Downloads/Locomotion Pack` | Idle, walking, running, strafes, turns, jump. **Import settings not set yet** (rig = Humanoid, create avatar from the file). `Remy.fbx` (28 MB character) left out |
| `CannonCity/Scripts/{Sim, Net, Net.Local, Net.PokiP2P, Net.Playgama, Net.Server, Portal, Game, UI}`, `Editor`, `Plugins`, `Scenes`, `Prefabs` | new | Empty (`.gitkeep`), the assembly layout from the GDD |

Not usable: UFE's Mike and Mecanim Bot clips are Generic (3ds Max biped bones), so they were not copied.

## Next: M0 (its own chat)

From the GDD milestones: "New project and repo; Ricochet Rush framework copied; assemblies and backend interfaces in
place; empty portal builds sized; UFE clips tried on the rig." Gate: empty build near 8 MB, UFE clips retarget cleanly.

1. Copy the framework from Ricochet Rush into `CannonCity/Scripts` (namespace `CannonCity`): portal layer
   (`PlatformSDK`, `Poki`, `CrazySDK`, `Plugins/*.jslib`, `WebGLTemplates` rebranded, `WebPortalBridge`), settings
   pattern (`CannonSettings` with `lobbySize` 16), `RushPerformance`, UI kit code (`FoxUiKit`, `UiKit`, `RushHud`
   primitives, `RushScreenLayout`), audio synth, `RushVfx`, `GameEvents` + `RushEvents.jslib`, editor tools
   (`UrpSetup`, `CityKitBuilder`, `UiKitBuilder`, batch build, project setup), `link.xml`, `Tools/compile_check.sh`,
   `Tools/*.py`. Leave out Ricochet's game code (bullet, contracts, courses, scope).
2. Create the asmdefs (`CannonCity.Sim` must not reference presentation/UI) and the backend interfaces
   (`INetBackend`, `IMatchmaker`, `IIdentity`, `IInvite`, `IPortal`) with the Local adapter stub.
3. Main scene, empty Poki/CrazyGames/YouTube builds, sizes measured.
4. Set the Mixamo FBX import to Humanoid; put a UFE and a Mixamo clip on the fat-guy fighter to check retargeting.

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
