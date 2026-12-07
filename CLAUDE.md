# Cannon City — project notes

Read this first. It records what the game is, what was decided, what this project took from Ricochet Rush and the
kung fu project, and what each milestone chat has to do. Last updated 2026-12-07 (session 17).

## What this is

A cartoon **multiplayer battle royale** for the web (Poki first, then other portals and Playgama; Steam later with
better characters and buildings). 16 fighters are fired out of cannons over a toy city, land within 5–10 s, loot guns,
throwables and cars, and the last one standing wins a 6–8 minute match. A high three-quarter camera, portrait on
phones.

- **Design document (GDD v0.1):** Claude Doc "Cannon City — Game Design (v0.1)",
  https://claude.ai/artifact/XP6Z4yFAAbjGjvuQuuH5y5 . Read it with the docs tools, never by web fetch. A PDF copy is
  `Docs/CannonCity_GDD_v0.1.pdf`. **The owner cannot open claude.ai docs in the app's browser** (and has no Chrome
  here), so after changing the doc, export it again (docs `export`, pdf, `pictures: "fit"`), decode it over the PDF
  and send it with SendUserFile `display: "render"`. Keep the doc, the PDF and these notes in step. **Session 7: the
  docs tools and the Artifact tool were refused this link (not found, or not shared with the account Claude Code
  uses), so the doc is behind sessions 5–7**; the owner shares it (edit access) or says to rebuild it as a new doc.
- **Status (2026-12-01):** **M0 done** (session 2). **M1 playable** (session 3, below; sessions 4–5 turned it into a timed brawl after the owner's playtests): the offline slice is in
  code and runs in a Poki WebGL build (home, cannon deck, cannon aim, flight, landing, loot, four guns, grenades,
  zone, knockouts, 15 bots, results), every input going through the Local backend's net session. The M1 gate (fun
  against bots, 30 fps on a mid-range phone in portrait) still needs the owner's playtest; see "Next". Session 4
  answered the owner's first playtest (controls, camera, arcs, crosshair, look, frame rate; see its log). Session 6
  added fair sight, four on-foot camera modes, a new crosshair, off-screen arrows, livelier cannons and the jitter
  fix (see its log). Session 7 kept the crosshair up on foot, faded the minimap over fighters, put both hands on
  the gun, made ground items bigger, added shot markers and bots that choose whom to hunt by ear, and brought in
  art modelled in Blender (cannon, parachute, cartoon effects, city props) with baked AO and a warmer sun (see its
  log). Session 8 made the isometric camera the only one, turned the deck into walking to a cannon and climbing in
  (predicted, no more jitter), made the cannon hold-aim-release with a framed view and a readable path, eased bots
  in at the start of a match, cut bot damage to players (rising over the match) and raised health to 150 (see its
  log). Session 9 sent bots to the players from 30 s on, raised the lobby to 24, forced landscape on touch
  devices and gave every player and bot the same view (see its log). Session 10 fixed the pixelated far view on
  the web (a quality ladder that keeps anti-aliasing and can climb back, PC-level soft shadows, mipmapped atlas,
  sub-pixel detail fades, haze past the focus) and made Kadeo the fighter, recoloured per fighter, behind
  `fighterBody` (see its log). Session 11 fixed the pennants flying round the city, cut large buildings in front of
  the camera down to stubs, stopped bots shooting players from where the player's camera can't see them, made bots
  weaker against players, gave the pickups Blender models, stopped fighters walking on air above the roofs (kit
  buildings fitted by their main roof), and added coins with a rewarded DOUBLE COINS, a third-person build, a
  first-match tutorial, touch lock marks and a longer parachute float (see its log). Large buildings in front of
  the camera now fade rather than being cut to stubs. Session 12 asks for an interstitial after the training and
  after every match (see its log). Session 13 gave the third-person build Fortnite-style locomotion (facing the
  camera and strafing, a sprint along the run, a slower backpedal, stepping round on the spot) and started M1's
  missing list: roof ladders, a 2 s kill cam, the other fighters' landing dots on the cannon view and flinches
  (see its log). Session 14 finished M1's missing list but for the M2-sized parts: climbing onto a ladder from
  its roof, bots taking ladders up to roofs, emotes (B / DANCE, bots dance too) and the winner's victory dance with
  the camera on it, the kill cam's slow motion (and the battle royale's slow-motion finish) drawn from the kept
  snapshots, Invector get-ups after a blast, and own shots shown ahead of the authority (see its log). Session 15
  gave Map 1 a layout pass by shooter level-design rules: three lanes through every ordinary block each way, cover
  every 8–10 m, junction statues and trucks in the lanes against long sightlines, a landmark per named place, crate
  stacks and sheds to climb (`shooterLayout`; see its log). Session 16 made the dressed city load in pieces: the
  city kit (with the five Blender city props and the art pack's effects) is an Addressables bundle in the web
  build's `StreamingAssets/aa`, streamed once the game runs, a lighter one for phones; the city is the box blockout
  until it lands, then dresses at a quiet moment; the Poki first download is 13.07 MB (was 14.39; see its log).
  Sessions 2–16 are committed (`c740d50`, then `9433879` on branch `claude/m1-stream-layout`). Session 17 gave
  session 15's box pieces Blender models (bus shelter, newsstand, walls, statues and their bases, islands, the six
  landmarks; they stream with the city kit), sent bots down roof ladders and built the UI kit; only the Poki
  third-person build is made now (owner; see its log). Not committed. **M1 is closed** (owner, 2026-12-07, session
  18): the gate's own playtest was skipped rather than held against M3; its items are now a polish backlog (see
  "Next"). **M3 (content: guns, throwables, cars, destruction) started in session 18**: guns 11 of 12 and three throwables (frag, smoke, sticky) are in code, compile-checked, with Blender models for Smoke and Sticky; the headless probe and the fighter kit rebuild wait for free memory (see its log). Destruction and cars are next, each in its own session.
  **Session 19 (2026-12-07):** cars are not driven (owner): they **break** (smoke, fire, blow up, a burnt wreck stays as
  cover), and every fighter carries a **skateboard** for travelling (Q / BOARD on and off; firing gets off). In code,
  compile-checked for every portal, with a Blender skateboard; nothing ran in Unity yet (1.1 GB free; see its log).
  **Session 19, second part (owner: "continue whats not started and left except testing"; stopped early, owner low on
  limit):** the 12th gun (a Blender **bazooka**), three throwables (**bounce bomb, fire bomb, flash**), sticky bombs on
  fighters, **crates and barriers that break** (collision switched off), smarter bot throws, bots shooting damaged cars
  beside a target. Compile-checked; **HANDOFF: see "Next", item 0i**.
  **Session 20 (2026-12-07/08, owner away: "continue M3 and finalize it ... continue m4 and commit it and push all the
  work, dont wait for any answers"):** M3's handoff finished (protocol 11, the Blender truck and police car on the
  cars and their wrecks, police checkpoints with sandbags, the throwable swap prompt, probe lists) and **M3 closed**
  in code; **M4 (meta) in code**: XP and levels, three daily missions, a locker of outfits bought with coins and worn
  by the player, the home screen's level badge, MISSIONS and LOCKER panels, the end card's progress line. Committed and
  pushed (`6eff116` M3, then `509d9e7` M4) to `origin/claude/m1-stream-layout`; no Unity run or build yet (owner: "dont build for now").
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

After the first playtest (owner, 2026-11-30):

| Question | Decision |
| --- | --- |
| Camera distance | **Close whenever the player controls the fighter** (on foot and in flight); a far view only while sitting in the cannon. Flight gets a chase camera; modes are settings (`cannonCamera`, `flightCamera`) so others can be tried |
| Facing | Invector free movement: the fighter turns to face where they run and faces the aim only while shooting, aiming or throwing (`facing`, `turnSpeed`, `aimHoldSeconds`); twin-stick stays one switch away |
| Movement | "Invector mechanics": parkour on top of the run and jump — a short wall run, a run up a wall, ledge hang with shimmy, pull-up (the Invector controller itself is single-player Rigidbody code and cannot be predicted over the network, so its mechanics are rebuilt in `FighterMotor`) |
| Cannon arcs | Never through a building |
| Aiming | A crosshair and an aim line; the enemy under the aim is outlined red with a ring and their health bar |
| Look | Futuristic or cartoon, made with shaders; lighting adjusted (nothing can be baked: the city is generated at run time) |
| Inspiration | Level ideas may come from big shooters (e.g. Call of Duty's lanes, cover rhythm, sightline breakers), **never copied**: layouts, art and names stay original |

After the second playtest (owner, 2026-12-01): "this is not how a brawl game should be"; inspiration Super Mario
battle royale and Super Smash Bros.

| Question | Decision |
| --- | --- |
| Match | **A timed brawl** (`matchMode` Brawl, `brawlSeconds` 240): a knocked-out fighter is back in their cannon after `respawnSeconds`, aims (or it fires by itself after `respawnAimSeconds`) and flies back in faster; most knockouts when the clock runs out wins (ties: fewer times knocked out, then damage); the end card shows your total knockouts and the top five. No gas in a brawl. The battle royale stays one setting away |
| Bullets | Visible and dodgeable (`bulletSpeed` per gun, 50 to 85 m/s), with knockback (`knockback` per gun; one tick's hits past `flingKnockback` launch the target, Smash style) |
| Feel | Camera shake on hits and blasts, a kick on your own shots, a zoom punch on a knockout, damage numbers, hit-stop and squash, KA-POW pops |
| Fighters | Drawn bigger than life (`fighterScale` 1.3) with a dark ink outline; the hit radius is 0.5 m |
| Animation | Aiming while running: legs keep to the run, torso and head turn to the aim with the Animator's built-in humanoid IK (`FighterIK`); this does what the Animation Rigging package would, without adding it |
| City | Dressed with the art packs already in the project (Polygon Mini City, the towers pack); higher-detail art would need new assets (the owner decides) |

Session 6 (owner, 2026-12-01): "how come a bot is able to fire at us when he is not in our view?"; livelier cannons at
the start; no jitter while moving; a better crosshair; 2–3 camera modes to test.

| Question | Decision |
| --- | --- |
| Fair sight | **Nobody is shot by someone they cannot see**: each player's game reports what its screen shows round their fighter (`NetMsg.View`); a bot shoots, throws at or locks on to a player only from inside that outline (`fairSight`), and walks in first when it is outside. Bots see each other within a screen's worth (`botView`). Touch auto-aim only locks on to fighters on screen. Shots fly `bulletReach` × range (1.6, was 2.5) |
| Camera modes | Four on-foot cameras in `cameraRigs` (CLOSE, BRAWL, TOP DOWN, ISOMETRIC), **V** or the CAM button cycles them in a match, the choice is kept, `?cam=` picks one. The default is now **BRAWL** (claude's call: with fair sight the close camera's 6 m view would mean point-blank fights); the owner picks after testing |

Session 7 (owner, 2026-12-01): nine requests and a reference picture (a warm, golden cartoon New York street with
brick walk-ups, rooftop water towers, fire escapes, striped awnings, power lines, solar panels).

| Question | Decision |
| --- | --- |
| Crosshair | Up the whole time on foot, running and sprinting too (dimmer and wider when the gun is not up) |
| "Hide the map" | Means the **minimap**: it fades nearly away (with the camera switch under it) while a fighter or the crosshair is under it on screen. Buildings were not to be faded |
| Guns in hand | Both hands on the gun through humanoid IK (`FighterView.HoldGun`, called from `FighterIK`), no Animation Rigging package |
| Ground items | Drawn `pickupScale` 1.8×, guns on their side |
| Shot markers | Every enemy who fires is marked with their distance; red/orange/yellow bands (`shotMarkerBands` 10, 22 m) up to `shotMarkerRange` 45 m |
| Bots and gunfire | Each bot weighs every fighter it hears and picks whom to hunt, players and bots alike (`BotBrain.Hear`) |
| Blender | Blender MCP models the game's own props (cannon, parachute, effect meshes, city props); FBX in `Resources/Props`, painted in game by colour role |
| Lighting | Nothing baked as lightmaps (the city is built at run time and props are placed at any angle): **ambient occlusion baked into the props' vertex colours in Blender**, sun, shadows, cel shading and bloom live in Unity (owner chose this, 2026-12-01) |
| Loading in pieces | Owner's proposal: keep the environment high quality and stream it in pieces. Claude's view: yes, with Addressables (see "Next"); not started |

Session 8 (owner, 2026-12-02): eight requests after a playtest of the deck, the cannon and the first fights.

| Question | Decision |
| --- | --- |
| Camera | **ISOMETRIC is the on-foot camera for now; the other modes are hidden** (`cameraSwitch` off: no V key, no CAM button, the saved choice ignored; `?cam=` still works for testing) |
| Cannon aim | **Hold, aim, release**: press and hold (mouse, finger or Space), drag to draw the flight, let go to fire. A tap (shorter than `cannonMinHold` 0.3 s and under `cannonTapPixels`) does not fire and the HUD says how |
| Aim path | Must read and give a sense of aim: a new framed cannon camera (`CannonCameraMode.Framed`, high behind the shot and 24° to the side, pulled back until the cannon, the whole arc and the ring are on screen), the arc as a ribbon with a dark edge drawn out from the barrel when the hold starts, balls flowing along it, its shadow draped over the roofs, a landing disc as wide as a flight can steer, a bullseye, a beam, the place name and the distance |
| Deck | **Fighters walk to a cannon and climb into that cannon** (Use/E or the ENTER button within `boardRange` 2.6 m, or walking into it within `boardByWalking` 1.9 m). The deck ends as soon as every player is in a cannon (offline: the moment you climb in), at most `offlineLobbySeconds` 25; whoever is still on the deck is put into a free cannon. Players start in the middle of the row. Bots linger 1–5 s, then walk to their cannon and climb in |
| Deck jitter | The own fighter is now predicted on the deck like on foot (it was drawn 100 ms behind from snapshots) |
| Weak bots early | Over the first `botWarmupSeconds` 75 s after the launch bots aim 2.4× worse at players, react 0.8 s slower, count players 2× further away when choosing whom to fight, and prefer bot fights when they hear shots; a player who just landed is left alone for `botLandingGrace` 5 s; landing protection 2.5 s (was 1). A player's first `easyMatches` 5 matches get mostly Rookies (was 3) |
| Bot damage | Bots deal players `botDamageToPlayers` 0.4× their damage at the launch, rising to 0.75× over `botDamageRampSeconds` 250 s. Bot against bot is unchanged |
| Health | `maxHealth` 150 (was 100); bandages 22 up to 112 (were 15 up to 75); bot flee/heal and the low-health flash scale with it |

Session 9 (owner, 2026-12-02): the city felt empty; phones landscape for now; the same view for everyone.

| Question | Decision |
| --- | --- |
| Bots and players | **Bots come to the players**: from `botSeekAfter` 30 s after the launch, the `botSeekers` 2 bots nearest each player (armed, over 40% health, not fighting a bot in sight, within `botSeekRange` 90 m) walk to them, picked again every second; the landing grace and the ease-in still hold. This replaces the GDD's "bots never hunt the player first" |
| Lobby | `lobbySize` **24** (was 16). Map 1 has 24 cannons, so 24 at most (`MatchHost` clamps it) |
| Phones | **Landscape on every touch device for now** (`phoneOrientation` Landscape): the browser is asked to lock it (it allows that only in fullscreen, iOS never) and a TURN YOUR PHONE card covers the game while the device is upright. YouTube Playables (no lock allowed) still play upright |
| Milestone order | **M2 (online over Poki's peer-to-peer library) moves after M3 and M4**: gameplay first (owner: "take this milestone after the gameplay is mostly done"). After M1's gate come M3 (content: guns, throwables, cars, destruction) and M4 (meta, polish), then M2 |
| Kadeo | Try Fun-Factory's Kadeo as the fighter (owner, 2026-12-02), with his own colours per fighter |
| Same view | **Every player and bot has the same screen**: `CannonSettings.StandardView`, the default on-foot camera (isometric) at rest on a `viewAspect` 16:9 screen, inset by `viewMargin`. A bot shoots or throws only when each fighter is on the other's standard screen (and inside what a player's game reports). The bots' 15 × 11 m box (`botView`) and `defaultPlayerView` are gone. The on-foot camera fits the standard view whole on any landscape screen: a narrower one (4:3 tablet) gets a wider lens, a wider one (a 19.5:9 phone) shows a little more at the sides, which fair sight ignores |

Session 10 (owner, 2026-12-02): "the far view is shown too much pixelated in web, how to cover it? ... maybe limit
view area? add fog etc?"; "yes try kadeo".

| Question | Decision |
| --- | --- |
| Pixelated far view | **Fix the causes; fog and a smaller view only hide them** (claude's answer). The main cause was the frame-rate ladder (`RushPerformance`): under 48 fps for 2 s it stepped down and never back up, ending at render scale 0.65 with no anti-aliasing and no shadows. Now every rung keeps anti-aliasing (MSAA, then FXAA), the scale never goes under `minRenderScale` (0.85 desktop, 0.8 phones), and the ladder climbs back when the frame rate recovers (`adaptiveFps` 48/57; a rung that failed waits 60 s, doubling). Desktop web switches to the "PC" quality level (the WebGL default "Mobile" pipeline asset has no soft shadows) with `msaa` 4 and a `shadowMapSize` 4096 map (phones 2048, hard). Also: mipmaps on the Mini City atlas, the city shader fades patterns under `detailFadePixels` 3, the ink outline at least `outlineMinPixels` 1, small dressing culled past `detailCullDistance` 170 m, near clip `nearClipShare` 0.1 of the camera's distance |
| Fog | The haze reaches everything (`hazeEverything`, Unity linear fog matched to the city shader's) but starts at least `hazeBeyondFocus` 60 m past what the camera looks at, so the cannon view keeps its contrast and only the far edge fades (from 90 m it washed out the whole city there) |
| Kadeo | **Kadeo is the fighter** (`fighterBody` Kadeo; `?body=fat` brings the fat guy back on a web build). One skinned mesh (outfit, face, outline hull: 3 draw calls), 1.8 m like the fat guy. The player wears Kadeo's own colours; bots get their `Outfits` look's top, trousers, skin and hair on his sweater, trousers, skin and hair (`_REGIONS` in ToonLit, painted shading kept). The name "Kadeo" is a working name until a trademark check (Fun-Factory's `AGENTS.md`) |

Session 11 (owner, 2026-12-02): "something is continusly flying around the environment"; "Enemies are still too
strong"; "props, med kit, etc are not made properly"; "when character is behind multiple buildings, enemies are able
to shoot, while we are unable to see them"; "no large buildings should appear between camera and player... small
buildings are fine but not larger ones".

| Question | Decision |
| --- | --- |
| Flying things | They were the cannons' pennants: `GreyboxKit.Box` placed parts at world positions, so a part of a moving parent sat far off and swung round the city. Now in the parent's space |
| Cutaway | **Large buildings in front of the camera fade to a ghost** (`cutaway`; first built as sinking to a stub, owner: "squishing is not a good idea, make them invisible... or 80% transparent"): a building at least `cutawayMinHeight` 12 m tall in the way of the camera's view of the fighter or of the street within `cutawayRadius` 9 m keeps `cutawayOpacity` 0.2 of its pixels (a dithered screen, since the city is opaque and static-batched; 0 makes it invisible) after `cutawayFadeSeconds` 0.25 s; everything see-through within `cutawayMargin` 1.5 m of its walls fades too (fire escapes, awnings, roof clutter); its shadow stays. The skyline towers outside the map fade the same way (owner: they blocked the view near the edges). Lower buildings stay whole (the see-through hole still opens in them). On foot and when spectating |
| Fair sight past buildings | `fairSightBuildings`: a bot shoots or throws at a player only when the player's camera (the standard view's, at rest) sees the bot's chest, a faded building counting as seen through (`CameraCut.Sees`; the invisible edge walls do not block it). Bots against bots unchanged |
| Weaker bots | `botDamageToPlayers` 0.3 → 0.55 (was 0.4 → 0.75); `botAimAtPlayers` 1.4: aim error at players for the whole match, on top of the ease-in; `botShootersPerPlayer` 2: at most two bots fire at one player at a time (those already firing keep their turn, then the nearest), the others hang back a few metres further out until a turn frees up |
| Roofs ("gravity is not properly acting... when we cross the roof player does not fall for first 1-2 seconds") | The movement was right (off 2,216 roof edges the fall starts 0.09 s after the body clears the edge); the **drawn roofs were lower than the collision**: each kit building was stretched so its highest point (a penthouse, a steeple, a ridge, a skyscraper's upper tower) met the box top, so fighters walked on air above the real roof. Now each kit building is measured from above (`CityKit.Piece.roof`, `flat`, `raised`) and fitted by its main roof, and only flat-roofed ones dress the city (`kitRoofFlat` 0.6, `kitRoofRaised` 0.2) |
| Rewarded ad ("add atleast 1 rewarded ad instance like double coin or something so i can test it on poki") | **Coins and DOUBLE COINS**: a match pays `coinsPerMatch` 10 + `coinsPerKnockout` 10 a knockout + `coinsWin` 50 / `coinsTopFive` 20, kept on the device (`Coins`, PlayerPrefs), shown on the home card and the end card; the end card's gold button beside PLAY AGAIN ("WATCH AD +N COINS") runs a rewarded break (`double_coins`) and pays the match again when watched through, once (`rewardedDoubleCoins`). Nothing spends coins yet (M4) |
| Two builds ("one with fix isometric camera as is, and other with 3rd person proper camera") | The isometric camera stays the default build. A second Poki build (`CannonBatchBuild.BuildPokiThirdPerson` → `Builds/WebGL_Poki_ThirdPerson`, `?cam=third` on any web build) has a **third-person camera** (`ViewMode.ThirdPerson`, `CameraRig.followsAim`): 5.5 m behind a shoulder, pitch 12°, turned by the mouse with the pointer locked (a click locks it, Esc frees it; unlocked off foot, on cards and during ads) or by the aim stick's sideways push on touch (`lookSensitivity`, `lookStickSpeed`, `lookPitch`), the crosshair in the middle, the shot aimed through it, a spring arm against walls (`CameraCut.Arm`, `lookArmRadius`). Fair sight turns with the fighter for such a rig (`Fighter.InStandardView`, `CameraRig.ClippedOutline`, reach `viewReach` 38 m); the isometric rules are unchanged |
| Tutorial ("a tutorial FTUE, for the first level where player is directly placed in the environment and a gun is placed in front of him... a guide on weapon shifting and on mobile, proper indication that enemy is locked and how aim works visually") | **A training match first** (`tutorial`, until PlayerPrefs `CannonCity_TutorialDone`; `?tutorial=1` forces it, `?tutorial=0` skips): no deck, cannon or clock; the player starts on foot in a quiet north–south street (`MatchSim.TrainingSpot`), a Revolver 4 m ahead and an AK-47 8 m ahead (`tutorialFirstGun`/`SecondGun`, distances), a **PRACTICE DUMMY** bot 14 m ahead that strafes and never fires (`BotBrain.Dummy`, kept at 1 health until the player has switched guns). Five steps on a panel at the top (`RushHud.Tutorial`, words for the isometric mouse, the third-person mouse and touch, `TutorialGuide`): move to the gun, pick it up, aim and shoot (desktop: the crosshair onto the enemy; touch: the right stick, LOCKED and the ring), switch weapons (1/2 or the wheel; tap the glowing slot), knock the dummy out; a gold arrow marks what to go to (`MatchViews.Marker`). The end card says TRAINING DONE with PLAY FOR REAL (a commercial break before the first real match since session 12, `tutorialBreak`). It does not count towards `easyMatches`. **Touch lock marks in every match** (`touchLockMarks`): LOCKED over the locked target, a ring that snaps in when a lock is gained, an aim line from the gun while the right stick is held. Protocol 6 (the welcome's tutorial flag) |
| Parachute ("increase the floating and directing time in parachute to be a little more realistic") | The arc ends `chuteHeight` 24 m over the landing spot, the canopy opens and the fighter floats down at `chuteFallSpeed` 4 m/s (about 6 s; `chuteDiveSpeed` 10 when diving), steering up to `chuteSteer` 30 m off the aim point at `chuteSteerSpeed` 6 m/s (`FlightPath.Floating`, `chuteY`, `Landed`). Flights are that much longer than the GDD's 5–10 s |
| Phone UI | Landscape touch: RELOAD and HEAL moved above SCOPE and NADE (the right cluster is 330 units wide, was 445), the stats bar moves left on narrow screens so it clears the buttons (16:9 phones and 4:3 tablets overlapped), and a touch laptop gets the touch layout from its first touch |
| Pickups | Modelled in Blender (headless, `Tools/Blender/build_items.py`): MedKit, Bandage, Grenade, Vest, AmmoBox, 680–840 triangles each, AO baked, painted per item by `MatchViews.ItemModel` (red crosses, olive grenade, vest blue by tier, ammo can by kind); thrown grenades use the model too |

Session 12 (owner, 2026-12-03): "make an interstitial appear after every level too", and one after the training.

| Question | Decision |
| --- | --- |
| Interstitials | **A commercial break is asked for after the training and after every match**: PLAY FOR REAL on the training's end card (`tutorialBreak`, on) and PLAY AGAIN on every end card (the only way on from a match). `WebPortalBridge` no longer drops the first request of a session (that swallowed the break after the first real match); it refuses breaks only until a match, the training included, has started this session, so there is still none before the first gameplay. Poki and CrazyGames decide whether each request plays an ad; YouTube and GamePix keep the game's own `minSecondsBetweenBreaks` 150 s |
| Mouse on popups ("when UI popups appear, on desktop mouse should be unlocked again") | **Once the match is over the mouse is the player's**: the crosshair goes (it hid the pointer, and in third person sat fixed in the middle, so the end card looked locked) and the third-person camera stops following the mouse (`PlayerControls.LookOff`). The pointer lock itself was already released when the match ended, when knocked out and during ads (`MatchRunner.WantsPointerLock`) |

Session 13 (owner, 2026-12-04): "add proper locomotion movement to the thirdperson version also, start the next
remaining section"; asked which, the owner chose "the one like in fortnite" and "Missing from M1".

| Question | Decision |
| --- | --- |
| Third-person locomotion | **Shooter style, like Fortnite**: the fighter keeps facing where the camera looks and strafes (`lookFacing` Aim, unchanged, so fair sight still turns with the facing); a sprint goes forwards and sideways only (`lookSprintAngle` 110°; further back it is a backpedal) and the body is drawn along the run while sprinting (the gun is down; every build); moving away from the facing is a backpedal at `lookBackpedal` 0.75 of the speed (a rule in `FighterMotor`, third-person builds only, bots too); a standing fighter keeps their feet while the aim turns (torso and head follow by IK, unarmed too) and steps round on Invector's `Turn_90` clips past `turnOnSpotAngle` 50° at `turnOnSpotSpeed` 180°/s (twice past 100°), view only (`turnOnSpot`) |
| Next part | **"Missing from M1"** (item 3 of the Next list), before Load in pieces and M3 |
| Roof ladders | `roofLadders` 40 on houses, shops and warehouses 4–15 m tall (`ladderHeights`), up the middle of a wall with open street at the foot and room on the roof (their own random numbers: the rest of the city is unchanged). Walk (or jump) into the wall at the foot to climb on (`ladderReach` 0.9 m), push in to climb at `ladderSpeed` 2 m/s (Invector's climb clip, which rises 0.55 m/s, plays 3.6× to match), pull back to go down and step off at the foot, jump pushes off, crouch lets go; at the top the ledge's pull-up puts you on the roof. No shooting on a ladder. Bots do not use them (their paths are street-level, like the rest of the parkour). Getting on from the roof is not done |
| Kill cam | **2 s** (`killCamSeconds`): the camera closes in on whoever got you (`killCamZoom` 0.7, a zoom punch), outlines them, and the line under the screen says who, with what and their health left; then it watches them as before. No slow motion: the view runs off snapshots (it would need a replay) |
| Landing dots | While aiming the cannon, the others' aim points (from the launch window on) and where fliers come down show as small orange dots (brighter for fliers). Protocol 7: a fighter in a cannon or in flight carries `SnapFighter.aim` (4 bytes) |
| Flinches | **Drawn in the view**, not UFE clips (they keep a fighting game's side-on stance): a hit tips the body away from the shooter, 6–20° by damage, springing back; punches as a medium hit. Blasts still use Invector's falling clip |

Session 14 (owner, 2026-12-05): "Move forward with remaining tasks of the mds": the rest of "Missing from M1".

| Question | Decision |
| --- | --- |
| Ladder from the roof | **Walking over the roof's edge where a ladder's top is** (pushing outward within `ladderReach` of the spot the pull-up ends on; or Use there) turns the fighter to the wall and steps them back down onto the rungs over `ladderMountSeconds` 0.7 (the pull-up backwards: `MotionFlags.LadderTop`, sent as `SnapFlags.Ladder` + `Climbing`; the view drives Invector's top exit backwards by a time parameter). Jump held walks off instead. `ladderMountSeconds` 0 brings back walking off the edge (claude's call: a player running off a roof at a ladder now climbs down; the owner may want it Use-only) |
| Bots and ladders | **Bots take a ladder to a goal on its roof** (a pickup, a fighter, gunfire heard up there): the path to the foot, Use (bots have no parkour; Use at a ladder's foot or top gets anyone on), push into the wall, the pull-up, then straight across the roof. They come down by walking off the edge (no fall damage) |
| Emotes | **B on desktop, DANCE on touch** (left edge, middle) dances the next of three: YMCA, `danceanimm`, Northern Soul Spin (the kung fu project's Mixamo dances, `FighterKitBuilder.Dances`), `emoteSeconds` 4.5, on the spot facing where it started; moving, any action, a hit or leaving the ground ends it. Bots dance now and then on the deck and, `botEmoteChance` 0.3, after a knockout of their own with nobody in sight. Two input bits (`InputButtons.Emote`), a snapshot byte with `SnapFlags.Emote`; protocol 8 |
| Victory pose | **The winner dances `victoryEmote` 3 (Northern Soul Spin) at the end if on their feet**, held on the spot until the results, and the camera closes in on them (`killCamZoom`) for the 3 s before the card, every mode (training too) |
| Kill cam slow motion | **No replay recorder: the drawn world slows** (`MatchClient.SlowMotion`): everyone drawn from snapshots, their events, the bullets and the ragdolls run at `killCamSlow` 0.3 for `killCamSlowSeconds` 1.2 (easing back), then catch up at up to 2.5×; the snapshot ring holds about 4 s (64). The rules and the own inputs never slow. Unity's physics (ragdolls only) is now stepped by `MatchRunner.StepRagdolls` (`SimulationMode.Script`). The battle royale's win: `finishSlowSeconds` 1.6 (GDD: slow-motion finish) |
| Blasts | **Invector's get-ups, not UFE's** (UFE's keep the side-on stance): a fling tips the drawn body over the way it flies; after a blast the fighter lies and gets up from the back or the front by that tip (`GetUpFromBack`/`Belly`, paced to `blastGetUpSeconds` 0.8, the old stun; `SnapFlags.Down`) |
| Own shots | **Shown when the trigger is pulled** (`predictOwnShots`): the client checks it can fire (on foot, loaded counting unanswered shots, the gun's rate, slot switch delay, no reload, sprint or wall), draws the flash, bullets along the rules' height aim, kick and sound, and skips the authority's Shot events for them; its hits still end the bullets. Matters online (and with `?lag=`) |

Session 15 (owner, 2026-12-05, through the session 14 chat): item 4 of the Next list, "Map and art", run beside
session 16 (loading in pieces).

| Question | Decision |
| --- | --- |
| Three lanes | **Every ordinary block (17) has three lanes through it each way** (claude's reading of "each district": a block): eight lots round a courtyard, an alley (4.5–5 m; GDD 3–5 m) between each corner lot and side lot (the flanks), a 5 m passage through the middle of each side lot (the middle lane), all meeting at the courtyard. Up to two side lots a block are open yards instead, walled off from the alleys by 2.1 m garden walls (climbable) so they stay a lane of their own. The named places keep their own designs |
| Heights | Corner lots tall (16–34 m on the outer ring, 9–20 m inside), side lots low (7–15 m / 4.5–11 m): towers ring the map, low roofs round the fights (GDD) |
| Cover every 8–10 m | Kerb cover with the sides taking turns every `coverSpacing` 8–10 m (parked cars, planters, barriers, hot dog carts, dumpsters, crates); a dumpster or crates half way along every alley and passage; two pieces inside each edge of every courtyard (planters, low walls, crate stacks, dumpsters) |
| Sightlines | A statue (4.6 m wide, on a 7.5 m island) on every junction (cars will have to go round); two lane blockers past the middle of every street on opposite sides (a parked truck, then a second truck or roadworks: a skip and a barrier), reaching from the statues' edge to the parked cars'; bus shelters at the kerb (soft cover: they hide, they stop no bullets); newsstands across the sidewalk on most block corners. The first 30 m of every street stay clear (the training's run) |
| Landmarks | One per named place: a clock tower on City Hall (26 m), a tower crane at the Construction Site (32 m), sign pylons at the Car Lot and the Gas Station, gate arches over both ends of Market Street, an obelisk in Central Park, a billboard on Rooftop Row; gold dots on the minimap. Container Docks gets none (anything tall there stands in every flight's path from the pier). Every courtyard has a centrepiece (fountain, statue, newsstand, container or trees, taking turns down the map) and the junction statues come in four colours |
| Climbing | Crate stacks (2.2 m, in `hangReach`) with a 1.1 m crate as a step, in alleys, courtyards and on kerbs; a stack against every side building low enough to reach from it; a 4 m shed in each yard with crates up onto it; newsstands and kiosks (2.6–2.8 m) and garden walls (2.1 m) |
| Old city | **One setting away**: `shooterLayout` off builds the city of sessions 3–14 (the probe measures both). In the new one every block and street segment draws from its own random numbers, so the named places' insides (the container maze, the car rows) differ from session 14's |
| Left for later | Build UI Kit (it adds sprites to the first download, which session 16 was measuring); the look settings (`neon`, sky, haze) unchanged (nothing to judge them by without a playtest); art for the new pieces (Next, item 4) |

Session 16 (owner, 2026-12-05, through the session 14 chat): item 0b of the Next list, "Load in pieces", run beside
session 15. The owner chose the recommended answer to each question.

| Question | Decision |
| --- | --- |
| How | **Unity Addressables 2.9.1**, "local" groups: on WebGL their bundles and the catalog are files in `StreamingAssets/aa` next to the build, fetched over the network when asked for (no remote server, no separate catalog upload; every portal's zip carries them). The bundles are built with every player build (`BuildAddressablesWithPlayerBuild`), uncompressed for Poki (its CDN compresses, like the rest of the Poki build), LZ4 for the others; the browser keeps them (IndexedDB), so a second visit does not download them again |
| What streams | **The city kit**: the Mini City buildings, cars, trees, street furniture, skyline towers and clouds, the five Blender city props (water towers, power poles, awnings, fire escapes, solar panels) and the art pack's three effects in use (KA-POW, the punch pop, the explosion). Six effects the kit referenced and nothing showed (muzzle, sparks, dust, confetti, sparkles, the shocked emoji) were dropped. No music or sound streams: all of it is synthesised (`RushSynth`) and was 0 KB in the build |
| First download | The engine, the code, the home screen and UI, the city blockout (`MapView`'s boxes), the fighter kit (Kadeo, the fat guy for `?body=fat`, the guns, the animator) and **the gameplay props: cannon, parachute, pickups and effect meshes** (owner: about 0.2 MB; they are needed in the first seconds) |
| Before it lands | **The box blockout** (the city of sessions 3–4), the game's procedural effects; PLAY works at once. On the home screen the dressing **pops in under the card** when it lands (owner) |
| Landing mid-match | **Waits for a quiet moment** (owner; the swap takes about 0.3 s on a desktop): it dresses at once on the home screen, the deck, in the cannon, in flight, when knocked out and on the results; while the own fighter is on foot in a running match it waits (`dressInFights` off). On a very slow phone one match may stay blockout |
| Phone tier | **The city without the skyscraper pack and without the art pack's effects** (owner): phones and tablets (the light quality tier) load `CityKitLite`; Mini City blocks stand in for the tall buildings and the skyline, the procedural effects stay (`phoneArt` Lite; Full and None are one setting away; `?art=full|lite|none` picks one on any device) |

Session 17 (owner, 2026-12-07): "start with point 1 and point 2, except build only after these 2 including art is
finalized" (point 1: what the M1 gate needs from a playtest; point 2: the smaller jobs left: art for session 15's
box pieces, Build UI Kit, the first download, the deck correction, the GDD, bots down ladders, the TMP warnings).

| Question | Decision |
| --- | --- |
| Art for the new pieces | **Blender models**, made headless with the session 7/11 pipeline (`Tools/Blender/build_street.py`): BusShelter, Kiosk, WallLow, WallGarden, Statue, StatueBase, Island, ClockTower, Crane, SignPylon, GateArch, Obelisk, Billboard, each the size of its collision box, in `Streamed/Props` (they stream with both city kits). The cannoneer statue (a figure holding a cannonball up) and the billboard's cannon-and-burst picture are this game's own; no text, no brands |
| Walls | **One piece stretched along each wall** (its brick courses run lengthwise), not tiled modules: hundreds of walls would cost too many triangles on phones |
| Junction monuments | The island (`PropKind.Steps`, square and under 0.5 m) gets the Island model, the statue box the StatueBase with the Statue on it; a courtyard statue is the Statue alone, scaled by its height |
| First download | **Not shrunk** (claude's call): the big textures in the build report cost 10–60 KB each once gzipped; the wasm is the bulk |
| Deck correction | Explained, not changed: bots' friendly shoves on the deck |
| Bots down ladders | **Bots take a ladder down** from the roof they stand on to a goal below, when one's top is within 30 m (`BotBrain.LadderDown`); otherwise they still walk off the edge |
| UI kit | Built (`UiKitBuilder`, `Resources/UiKit.asset`): the HUD's pills, popups and the Bumpo font from the hyper-casual GUI pack |
| GDD | Still refused to this account (not shared); waits for the owner |
| Left out | The deferred items (a real replay, an emote wheel, the game's own sounds) |
| Builds | **Only the Poki third-person build** (`BuildPokiThirdPerson`) until the owner asks for others (owner: "we might be going forward with only that, while the game is not fully done building for all just waste time"). The isometric Poki, CrazyGames, YouTube and web builds are not made |

Session 18 (owner, 2026-12-07): "continue the derived plan of m3 from last session" (the plan in
`~/.claude/plans/jaunty-waddling-wilkinson.md`: Phase A guns, Phase B throwables; destruction and cars later).

| Question | Decision |
| --- | --- |
| Guns | **The art pack's other seven** (Tec-9, Desert Eagle, Double Barrel, M16, Dragunov, Minigun, M79): rows in `guns`, starting numbers (plan's table). The twelfth has no art and waits. New `ItemType` values are **appended after the vests** (so no old byte moves); `Items.IsGun`/`Gun`/`FromGun` handle the two runs |
| M79 | A gun whose bullet **bursts** where it ends (a fighter, a wall or its reach): `GunStats.explosive`, `explodeRadius` 3.5; the blast is `Explode` (splash only, the owner can be hurt, the kill feed names the M79). Its ammo is `AmmoKind.Explosive` ("ROCKETS"), now a pickup (`ItemType.AmmoExplosive`) dropped by the piñata like the others |
| Throwables | **One kind carried at a time, with a count** (`Fighter.throwableKind`, `throwables`): walking over the same kind tops it up; another kind needs **Use** (the carried stack goes down behind, like a gun swap). `ThrowableStats[] throwables` replaces the flat grenade fields: Frag (3 s, 4 m, 100), **Smoke** (pops after 1.5 s, a 5 m cloud for 10 s, no damage), **Sticky** (sticks to the first wall or ground, 1.2 s later a 2.5 m, 130 blast; not to fighters) |
| Smoke | **Bots cannot see through it** (`MatchSim.Smokes`, `BlocksSight`, checked in `BotBrain.Tactics`; authority only, not sent); players see big slow puffs (`SimEventKind.Smoke`). Hearing is unchanged. Bots throw smoke and sticky like a frag for now |
| UI | The touch button reads THROW (was NADE), "G throw" on the home line, the items line names the carried throwable. No prompt for Use-swapping a throwable yet |
| Protocol | 9 |
| Popups and texts (owner: "proper UI and text, like fortnite popups and texts etc so game looks polished") | **Our own words and the UI kit's art, nothing copied** (`RushHud.Popups.cs`): a knockout card low in the middle (KNOCKED OUT, the victim, the gun and your total; DOUBLE/TRIPLE KNOCKOUT within 5 s, with the kit's word art GREAT/EXCELLENT/AWESOME, NICE for a head-shot finish), pickup toasts on the left coloured by rarity (from the inventory's changes: guns, ammo, throwables, heals, vests), announcement ribbons under the top pills (LAUNCH!/BACK IN!, 1 MINUTE LEFT, 30 SECONDS!, 5..1, YOU TOOK THE LEAD!/LEAD LOST), pills behind the kill-feed lines and the instructions, and an end splash for the 3 s before the results card (the crown, the spinning shine and the kit's WIN art; otherwise your place, #N of 24). The old YOU WIN!/TIME UP!/MATCH OVER top banners gave way to it (the training keeps TRAINING DONE!). **Then (owner: "panels and large text meshes are covering the center of screen and enemies")**: nothing in the middle band any more. The knockout card is a small card on the right under the minimap (streaks in its title line; the word art went), toasts small and low on the left, the ribbon a slim band under the top pills, the end splash small at the top; the phase banner Heading (was Title), its line and the pick-up prompt Caption (were Label), the prompt just above the slots (228, was 330), the reload bar gone (the crosshair's ring shows it; the bar is for heals, low). In the world: name tags 2.6 (were 4.5), within 22 m (were 40), never over your own head; damage numbers 3.6/4.8 (were 6/8.5), popping 1.25× (was 1.6×); the knockout's comic pop 0.6 and stars 0.7 of their size |
| Text to the sides (owner: "those text should be moved to side of screens instead") | The phase line, its instructions (on a dark backing) and the announcement band in a column on the left under the kill feed (`LayoutMatchHud`'s `column`); the pick-up and ladder prompt on the right edge between the minimap and the touch buttons; the heal bar low on the left. Nothing of the HUD's text in the middle any more |
| Free cannons (owner: "a visible area should always be in front of empty canons so user can identify them") | While the own fighter is on the deck, every free cannon shows a pulsing green pad where you climb in, a soft column of light over it, and (fixed directions) a ripple of gold dots the way it fires (`MatchViews.FreeCannons`); taken cannons show nothing |
| Respawn on the deck (owner: "dont put him directly in the canon instead he should be able to walk in one himself") | **`respawnOnDeck`** (on): a knocked-out brawler comes back on the deck (a random spot behind the row) and walks into a free cannon of their choosing; still walking after `respawnDeckSeconds` 12 they are put in the nearest free one; once in, it fires by itself after `respawnAimSeconds` as before (`Fighter.deckUntil`, `Seat`). Off: straight into their own cannon (sessions 5-17). Bots board within 0.3-1.5 s |
| Fixed cannon directions (owner: "every canon is supposed to fire in a specific direction so choosing a canon becomes a task as well but keep this functionality on a bool") | **`cannonFixedDirections`** (on): the 24 cannons fan out over the city, the row's ends to `cannonFanWidth` 0.85 of the map's half width either side (`MatchSim.CannonHeading`); a cannon aims along its line at any distance and at most `cannonLaneAngle` 7° either side (`MatchSim.CannonLane`, applied by the rules at the launch and by the cannon view's aim, so the drawn path is the flight). The deck's line names where the cannon in reach fires ("This one fires toward …", `MatchRunner.CannonGoesTo`). Bots pick their landing first and then the free cannon whose line passes nearest it |
| Narrow gaps (owner: "some colliders wrongfully blocking path, while visible there was a path") | **Closed in the layout**: Map 1 had 42 strips of open ground 0.12–1.05 m wide between two solids (24 of them a yard's car 0.7 m off its garden wall; crates 0.57 m off buildings, container maze gaps, kiosk and hot dog cart, planter and shelter, hedge and tree), which look like a way through but are narrower than a fighter (1 m). `MapLayout.CloseNarrowGaps` (new layout only, before the grid is built) slides the smaller prop until it touches the other (or opens the gap to 1.25 m if that would hit something), taking anything stacked on it along; buildings, landmarks, statues and fountains never move. 89 moves, none left |

Session 19 (owner, 2026-12-07): "instead of making cars driveables, lets just make them destroyable and add a skateboard
or cycle type vehicle that user can equip or dequip using a button and for traveling".

| Question | Decision |
| --- | --- |
| Cars | **Not driven: breakable** (replaces the GDD's "cars to get into and crash"). Every parked car and truck (`PropKind.Car`, in `MapLayout.CarProps` order) takes the damage of each bullet that stops at it and of blasts (`blastsOnCars` 2.5 times a fighter's share), smokes under `carSmokeShare` 0.6 of its health, burns under `carBurnShare` 0.3 and blows up `carBurnSeconds` 5 s later, or `carChainDelay` 0.15-0.4 s after it reaches 0 (so a row goes off one after another). The blast (`carBlastRadius` 5.5 m, `carBlastDamage` 95) is measured from the car's nearest point, flings like a frag and credits whoever damaged the car last (the kill feed shows a blast). `carHealth` 260, trucks `truckHealthScale` 1.7x. Nothing breaks on the deck or after the whistle. `carsBreak` off: plain cover |
| Wrecks | **The wreck keeps the car's collision** (claude's call): movement, prediction, the bots' paths and sight lines never change mid-match, and the wreck is still cover. Drawn as the same kit model scorched dark (`MapDresser.Wreck`), thrown up by its blast, settling `wreckSink` 0.25 m low and askew, burning 9 s and smoking 30 s; in the blockout a scorched box |
| What travels | Only the stage changes (`SimEventKind.Car`: whole, smoking, burning, wreck); health stays on the authority. A late joiner (M2) will need the stages in the welcome |
| Skateboard or cycle | **A skateboard** (claude's call): there are no riding clips for a cycle, a board needs only a standing pose; modelled in Blender (`Resources/Props/Skateboard.fbx`, 1,508 tris, painted the fighter's colours) |
| Getting one | **Every fighter carries one** (`board`): **Q** on desktop (Q was a second heal key; H stays), **BOARD / GET OFF** on touch (left edge, above DANCE). A fresh press gets on standing on the street or the deck, or off. **Firing, aiming, throwing or healing gets off** (the gun comes up the same tick), so do a fling, a hit of `boardFallDamage` 30 or more, and riding into a wall faster than `boardCrashSpeed` 7.5 m/s (thrown off, cartoon style). No parkour or ladders on a board; a jump is an ollie |
| Riding | `boardSpeed` 10 m/s (sprint 7), pushing up at `boardAccel` 7 m/s², carving round to the stick at `boardTurnRate` 230°/s (a turn, not a slide), gliding at `boardGlide` 3 m/s² with the stick let go, braking at `boardBrake` 14 with it pulled back. In the motor (`MotionFlags.Board`), so the client predicts it. Drawn side-on on the board (75°), head to where it goes, leaning into carves, gun low |
| Bots | Ride to goals further than `boardBotRide` 45 m with nobody in sight, off within `boardBotOff` 12 m, in a fight (a shot gets them off anyway), to heal or at a ladder; ease off before sharp turns; off when stuck. They step away from burning cars within the blast's reach. They do not shoot cars on purpose yet |
| Protocol | 10 (the snapshot's flags are a varint now: `SnapFlags.Board` is bit 16) |

Session 20 (owner, 2026-12-07, away until the next day): "continue M3 and finalize it", then "continue m4 and commit it
and push all the work, dont wait for any answers". Claude's calls throughout (nobody to ask):

| Question | Decision |
| --- | --- |
| Trucks and police cars | **The Blender models** (session 19's helper) dress them: a `PropKind.Car` over 6 m long is the `Truck`, one with colour byte `MapLayout.PoliceColour` 8 the `PoliceCar` (red and blue bar); both long along x, turned to their box. `MapDresser.CarArt` remembers the prop, turn and colours, so the wreck is the same model scorched (`Wreck` re-places a Blender prop too) |
| Police checkpoints | **A third kind of second lane blocker** (GDD's checkpoint): a sandbag wall (`PropKind.Sandbags`, appended, 3 × 1.1 × 0.8 m, solid cover, the Blender `Sandbags`), a police car (breakable like any car) and a barrier, on 25% of street segments (trucks 45%, roadworks 30%; was 50/50). The layout changes (one more random number a segment); the narrow-gap pass runs after it |
| Throwable swap | The pick-up prompt says **[E] SWAP FOR <title>** (touch: the PICK UP button reads SWAP FOR …) over a throwable of another kind while carrying some |
| Left out of M3 | Open shopfronts (a building is one collision box with a solid model) and breakable windows (no glass the bullets meet): both need new building art first |
| M4 scope | The GDD is still out of reach, so from the notes' list: **XP and levels, daily missions, coins spent on outfits**. Not done: the game's own music and sounds (still `RushSynth`'s Jet Rush recipes), emote picks, a battle pass |
| XP and levels | A match pays `xpPerMatch` 60 + `xpPerKnockout` 25 a knockout + `xpWin` 150 / `xpTopFive` 60 + `xpPerDamage` 0.15 a point; level 2 at `levelXp` 400, each level `levelXpGrowth` 1.12× the last, up to `maxLevel` 100; each level up pays `coinsPerLevel` 40 × (level / 10 + 1). Kept on the device (`Profile`, PlayerPrefs `CannonCity_XP`). The training pays nothing |
| Daily missions | **`dailyMissions` 3 from the settings' pool of 10** (`missions`: knockouts, a win, top-five finishes, matches, damage, pickups, blast knockouts, head-shot knockouts, cars blown up, metres skated), picked by the UTC date (the same set all day), progress at each match's end, paid at once in coins and XP when done (`Profile.Finish`). The runner counts what the events show (`MatchRunner.Stats`, `CountStats`, `SkateMetres`) |
| Locker | **Nine outfits** (`outfits`: KADEO free, then TOMATO 150 to GOLDEN 1,500 coins, unlocking at levels 1 to 20): Kadeo's sweater, trousers, skin and hair in the outfit's colours on the toon regions; bought (`Coins.Spend`) and worn from the home screen; the player's own fighter wears it (`FighterView.OwnColours` off). Only this device sees it: online the outfit must travel in the hello (M2) |
| UI | Home: a level badge top left (LEVEL n, an XP bar, into / need), MISSIONS and LOCKER beside SOUND on the card, each opening a panel over it (missions with bars, rewards and the time to the next set; the locker's tiles with swatches, WEAR / WEARING / price / LOCKED · LEVEL n). The end card: +XP, LEVEL UP! with its coins, MISSION DONE lines (`ProgressLine`) |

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
  stripping as Ricochet Rush set them, MCP-for-Unity package. Session 16 added **Addressables 2.9.1** (the version
  this editor lists; it brings Scriptable Build Pipeline 2.6.1, the AssetBundle modules, profiling.core and
  test-framework); its settings and groups are in `Assets/AddressableAssetsData`.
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
| `CannonCity/Resources/Props` (11 FBX, session 7) | Modelled for this game in Blender (`Downloads/CanonCity.blend`, through the Blender MCP; build scripts in `Tools/Blender`) | `Cannon` (4,972 tris: carriage with spoked wheels, barrel on its trunnions; empties `Carriage`, `Barrel`, `Muzzle`, `FuseTip`), `Parachute` (1,904: 10 gores PanelA/B, lines; empty `Canopy`), `FxPuff`, `FxRing`, `FxBurst`, `FxStreak` (36–390 tris, no colours), `WaterTower`, `UtilityPole` (empties `Wire0..2`), `Awning`, `FireEscape`, `SolarPanel` (these five city props moved to `Streamed/Props` in session 16: they stream with the city kit). One colour role per mesh in its name (`Barrel__Paint`); vertex colours `AO` = ambient occlusion baked in Cycles, remapped 0.45–1. Imported by `PropImportSetup`. **Blender 4.5's FBX export with `bake_space_transform` breaks nodes two levels deep (the cannon's and parachute's meshes): re-export those only with `Tools/Blender/export_fix.py`** |
| `CannonCity/Animations/Mixamo/Extras/Standing Melee Punch.fbx` | `D:\Fun-Factory/Character/NewCharacters/Locomotion Pack` | Mixamo punch. `Character/Breathing Idle.fbx` was left out: 35 MB with a whole character mesh, and we have a Mixamo idle |
| `CannonCity/Characters/Kadeo` (session 10) | `D:\Fun-Factory\Assets\Character\Kadeo` (the owner's character, metas kept: no GUID clash) | `Kadeo.fbx` (Humanoid, avatar from the file, readable, no materials), `Kadeo_Outfit_Main.png`, `Kadeo_Face.png`, `Kadeo_Hair.png`. Sources only: nothing references them in a build. `KadeoKitBuilder` makes `Generated/Kadeo` (`Kadeo.prefab`, `KadeoBody.asset`, `KadeoOutfit.png` 512 DXT1, `KadeoRegions.png` 512 RGBA, `KadeoFace.png` 512×256, two materials), which ship through the fighter kit. The Night and Summer outfits were not copied |
| `CannonCity/Streamed` (session 16) | Moved out of `Resources` (GUIDs kept) | `CityKit.asset` (was `Resources/CityKit.asset`), `CityKitLite.asset` (the phones' copy, made by `CityKitBuilder`), `Props/` (the five Blender city props, and session 17's thirteen street pieces). Nothing here ships in the first download: each kit is an Addressables group (`City`, `CityLite` in `Assets/AddressableAssetsData`) built into one bundle with everything it references |

Not usable: UFE's Mike and Mecanim Bot clips are Generic (3ds Max biped bones), so they were not copied.

## Code layout (M0, M1)

Everything in namespace `CannonCity` (editor tools `CannonCity.EditorTools`). Framework classes kept their Ricochet
Rush names (`RushAudio`, `RushVfx`, `RushHud`, `FoxUiKit`...); copies came from Ricochet Rush commit `6003d90`
(its uncommitted changes are game code only). One assembly per GDD layer, plus `CannonCity.Core`:

| Assembly (`Assets/CannonCity/Scripts/...`) | References (ours) | Holds |
| --- | --- | --- |
| `CannonCity.Core` (`Core/`) | — | `CannonSettings` (Resources asset, `.Current`) with every M1 tunable: match flow (`lobbySeconds` 15, `offlineLobbySeconds` 6, launch window 10 s), cannon flight (5–10 s, 15 m steer, dive), fighters (100/100, walk 3 / run 5.5 / sprint 7 / crouch 2, jump 1.2 m), the gun table (`GunStats[]`: Revolver, Uzi, Shotgun, AK-47 from the GDD), grenade, heals and vests, loot odds, the five zone phases (`ZonePhase[]`), bot skills (`BotSkillStats[]`: reaction, aim error, throws, share), netcode (`snapshotRate` 15, `interpolationMs` 100, lag compensation 200 ms), the Local backend's `simLatencyMs`/`simJitterMs`/`simLossPercent`, camera (50°, 12.5 m / 44° landscape, 18 m / 60° portrait, lead, scope lean, see-through radius; `cannonCamera` behind the cannon or overhead, `flightCamera` chase or high, chase offset and FOV, `landingCameraSeconds`), controls (`facing`, `turnSpeed`, `aimHoldSeconds`, `crosshair`, `highlightTarget`, touch aim help), parkour (`parkour`, `botsParkour` off, wall run, wall climb, wall jump, `hangReach`, `climbSeconds`, `shimmySpeed`, `airControl`), look (`neon` 0..1, sky colours, `haze`, `shadowDistance` 55, desktop `msaa` 2). Enums `NetBackendKind`, `GunKind`, `AmmoKind`, `BotSkill`, `FacingMode`, `CannonCameraMode`, `FlightCameraMode` |
| `CannonCity.Sim` (`Sim/`) | Core | The rules, headless. `World/MapCollision` (the sim's own collision: axis-aligned solids in a 10 m grid; cylinder push-out, ground height, grid-walking raycasts, `WallBeside` for parkour, `MaxTop` of the visible (walkable) solids for flight clearance; never Unity physics), `World/MapLayout` (Map 1 generated in code from a fixed seed: 5×5 blocks of 70 m, 20 m streets, 139 buildings, eight named places, the pier and 24 cannons, 213 loot spots; `MapLayout.Map1` shared), `World/NavGrid` (2 m street-level grid, A* with line-of-sight smoothing), `SimTypes` (`FighterInput` 17 bytes a tick, `MatchPhase`, `FighterMode`, `ItemType`, `Pickup`, `Projectile`, `SimEvent`), `Fighter` + `FighterMotor` (movement shared by the authority and the predicting client, with the parkour states in `FighterMotion`: wall run, wall climb, ledge hang with shimmy, pull-up, wall jump; `MotionFlags` is a ushort) + `FlightPath` (a rounded-box arc over the ground covered, apex raised until it clears every roof, an arc-length table for an even pace, steering blocked into walls), `Zone` (circles from the seed, times from the match clock), `LootSystem` (initial loot from the seed, the same ids on every machine), `MatchSim` (+ `.Combat`: hitscan with a flat aim line and automatic height, lag-compensated rewind, pellets, falloff, head shots, fists, grenades, blasts and flinging, damage, knockouts; `.Items`: slots, reloads, heals, vests, walk-over pickups, gun swap with Use, the piñata drop), `Bots/BotBrain` (`BotDirector`: plan / tactics / hands, landing choice, A* paths, a sight-ray budget, hearing, aim error that tightens over a burst, grenades; `BotNames`). **Must not reference presentation or UI** |
| `CannonCity.Net` (`Net/`) | Core, Sim | The backend interfaces from M0, plus the net session: `NetBuffer` (writer/reader, cm positions, 16-bit angles, varints), `NetMessages` (protocol 2: `NetMsg` Hello/Welcome/Input/Snapshot/Events, `SnapFighter` with ushort `SnapFlags` incl. the parkour states and the wall side, `PrivateState` with the parkour state for prediction, events with a presence mask), `MatchHost` (runs `MatchSim` and the bots, one input per player per tick with catch-up, events reliable every tick, snapshots unreliable at `snapshotRate` with the receiver's private block), `MatchClient` (sends each input with the two before it, predicts its own fighter on foot and replays unacked inputs, draws it between the last two predicted ticks (`TickAlpha`) so it moves every frame, interpolates the others 100 ms back, holds others' events until their tick, pickups from the seed plus events, the zone from the seed) and `NetSession` (routes messages to the host and client halves) |
| `CannonCity.Net.Local` (`Net.Local/`) | Core, Net | `LocalBackend` (offline loopback, now with the lag simulator: half the round trip each way, jitter, unreliable messages dropped, reliable ones a round trip late and in order; `?lag=`, `?jitter=`, `?loss=` on a web build), `LocalMatchmaker`, `LocalIdentity`, `LocalInvite` |
| `CannonCity.Net.PokiP2P` / `.Playgama` / `.Server` | Core, Net | Empty; define constraints `NET_POKI_P2P` / `NET_PLAYGAMA` / `NET_SERVER`, so an adapter compiles only into builds that define it |
| `CannonCity.Portal` (`Portal/` + `.asmref` in `PlatformSDK/Scripts`, `Poki/Scripts`, `CrazySDK/Scripts`) | Core | `WebPortalBridge` (unchanged apart from `SetGameContext(mode, map, fighters)`), `IPortal` + `WebPortal` (`Portals.Current`), `GameEvents` (events stamped with match number and id; `[CC-EVENT]` console lines, `window.cannonCityEvents`, `cannoncity:event`, dataLayer `cc_*`). CrazySDK's editor scripts got their own `CrazyGames.Editor.asmdef` |
| `CannonCity.Game` (`Game/`) | Core, Sim, Net, Portal (+ URP, TMP, uGUI) | `CannonGame` (scene entry: camera, sun, gradient sky, the city shader's globals `_CCCity`/`_CCSkyHorizon` every frame, PostFX, audio, backend, the `MatchRunner`), `Match/MatchRunner` (the session, the fixed 30 Hz loop: `Controls.Poll` every frame, then controls → client input → host tick; views, camera modes, aim line and target highlight, kill feed, knockout and win state, `match_start`/`match_end` events, gameplay start/stop), `Match/PlayerControls` (+ `TouchControls`, written by the UI: presses latched per frame for the next tick; WASD and mouse, Invector-style facing, sticks turned by the camera's heading, aim help and portrait auto-aim with sight rays, the cannon aim behind the barrel (turn and distance) or overhead, grenade hold-and-release, `AimPoint`/`AimTarget` along the mouse), `Camera/FollowCamera` (`Follow` close on a fixed heading, `Cannon` far behind the barrel or overhead, `Flight` chase or high, `Spectate`, `Menu`; blends between modes, `Yaw` for the controls, shake; sets `_CCSeeThrough`), `World/CityMesh` (boxes as vertex-coloured faces in 120 m chunks, one mesh per chunk and shadow setting, kind/face size/see-through in UV1), `World/MapView` (dresses `MapLayout` through `CityMesh` with the one `CityToon` material: 2,740 boxes into 51 renderers; box colliders for ragdolls only; cannons with turning barrels), `World/FighterView` (fat guy + `Outfits` + the fighter animator, smooth turning with a lean into turns and away from the wall on a wall run, the gun held in both hands by IK (session 7: `HoldGun` from `FighterIK`; rifles at the shoulder, pistols out two-handed, low ready while sprinting, in the right palm during reload/throw/punch), name tag, red outline when targeted, the Blender parachute (pops open 18 m above whatever is below, sways, folds on touchdown; the old umbrella without it), a puff trail and speed lines in flight, ragdoll, hit flash; a toy figure without the kit), `World/FighterKit` (+ runtime `Ragdoll`), `World/MatchViews` (pickups near the camera, grenades, gas wall and next circle, landing ring and the flight's own arc, throw circle, target ring, aim line, the target's health bar), `World/Outfits` (from Ricochet Rush), `Visuals/GreyboxKit` (from Ricochet Rush, own lathe and world font), `Visuals/MatchEffects` (procedural RushVfx bursts, tracers, sounds by distance), `Visuals/CartoonFx` (session 7: pooled effects from the Blender meshes: smoke puffs that swell and shrink, glowing shock rings, a muzzle-blast star, speed streaks; `CannonBlast`, `Landing`), `World/PropKit` (session 7: loads `Resources/Props`, paints each mesh by the colour role in its name, AO-reading material copies, `Find` for the empties), `World/MapDresser` (+ session 7: water towers and solar panels on roofs, awnings, fire escapes, power poles with all wires in one mesh), `Audio/`, `Display/`, `World/CityKit` |
| `CannonCity.UI` (`UI/`) | Core, Sim, Net, Portal, Game (+ TMP, uGUI) | `RushHud` (home: title, name, PLAY, SOUND, controls line; dev line with `?fps=1`: fps, ping, KB/s, prediction correction), `RushHud.Match` (fighters left, KOs, gas timer, kill feed, minimap with the zone rings, phase banners, health and armour, weapon slots with ammo, items, pick-up and hang prompts, reload and heal progress, gas tint, hit flash, spectating line, a crosshair on its own canvas that opens with the spread and turns red on an enemy, the cursor hidden under it; session 7: the minimap and camera switch fade while a fighter or the crosshair is under them), `RushHud.Crosshair` (the crosshair, up the whole time on foot; shot markers over shooters' heads and distance arrows at the edge, by `shotMarkerBands`; the camera switch), `RushHud.Touch` (floating sticks, FIRE/JUMP/CROUCH/SCOPE/NADE/RELOAD/HEAL/PICK UP/DIVE, cannon drag; the results card with PLAY AGAIN behind a commercial break; `HoldButton`), `FoxUiKit`, `UiKit`, `RushHudPrimitives` |

**Session 8 additions:** `CannonSettings` (`cameraSwitch`, `boardRange`, `boardByWalking`, `cannonMinHold`,
`cannonTapPixels`, `cannonFraming`, `cannonFramingSide`, `botWarmup*`, `botLandingGrace`, `botDamageToPlayers`,
`botDamageRampSeconds`, `easyMatches`; `CannonCameraMode.Framed`); `MatchSim` (`SeatOrder` from the middle of the
row, `TryBoard`/`Seat`, `EveryoneSeated`, `CannonInReach` and `TakenCannons` shared with the HUD, `LaunchTime` /
`SinceLaunch`, `BotDamageToPlayers` in `Damage`, `SimEventKind.Boarded`, `Launched` carries the cannon in `item`);
`Fighter.landedAt`; protocol 5 (`SnapFighter.cannon`); `MatchClient` predicts the deck (`OnFoot`); `BotBrain`
(deck boarding, `Warm`, `WarmupDelay`, `Spared`); `PlayerControls` (hold/aim/release, `CannonTapAt`, a press carried
in is ignored); `FollowCamera.FramePose` (static, the probe uses it); `MatchViews.Aim` (the path) and `Board` (the
ring and ENTER on the deck); `MapView.ShowClouds` (hidden while aiming); `M1Probe.PlayerMatches` (a scripted player
against 15 bots, old rules against new on the same seeds) and the renders `m1_view_cannon(_far, _portrait)`,
`m1_view_deck`.

**Session 9 additions:** `CannonSettings` (`lobbySize` 24, `botSeekAfter`, `botSeekers`, `botSeekRange`,
`viewAspect`, `phoneOrientation` + enum `PhoneOrientation`, `StandardView`; `botView` and `defaultPlayerView`
removed), `CameraRig.Outline` (what a rig shows round the feet; the probe's `IsoView` uses it); `Fighter.OnScreen`
(standard view, and a player's reported one) + `Fighter.InOutline`; `BotDirector.SendSeekers`, `BotBrain.seek` /
`CanSeek` / `SeenFrom`; `FollowCamera.FitFov`; `RushScreenLayout.WantsLandscape` / `ShouldTurn`; `RushHud`'s turn
card (`BuildTurnCard`); the home subtitle counts `lobbySize`; `M1Probe.PlayerMatches` compares session 8's rules (16,
no seekers) with the current ones and reports how often someone is on the player's screen after 30 s.

**Session 10 additions:** `CannonSettings` ("Render quality (web)": `renderScale`, `minRenderScale`, `shadowMapSize`,
`softShadows`, `adaptiveQuality`, `adaptiveFps`, `nearClipShare`, `detailCullDistance`, `detailMaxSize`,
`detailFadePixels`, `outlineMinPixels`, `hazeEverything`, `hazeBeyondFocus`; `msaa` 4; `fighterBody` + enum
`FighterBody` + `Body` with `?body=`); `RushPerformance` rewritten as a ladder of `RenderTier`s (`BuildLadder`,
`Rung`/`Rungs`/`Tier`, `Preview` for the editor, `?rung=N` pins a rung, `?quality=low` forces the phone ladder; the
"PC"/"Mobile" Quality level per tier); `FollowCamera.ClipPlanes` + `FocusDistance`; `CannonGame.ApplyHaze` (static:
city globals, `_CCOutlineMinPixels`, Unity fog); `MapDresser.DetailLayer` 9 / `CullDetail` (small pieces on that
layer in `Batch`); `CityToon.shader` `Keep()` fades (windows, shop fronts, roof tiles, paving, asphalt, grass
stripes) and a bevel at least a pixel; `RushOutline.shader` minimum pixel width; ToonLit `_REGIONS` (`_RegionMap`,
`_RegionRef`, `_RegionMix`, `_RegionTop/Pants/Skin/Hair`) and `_ALPHATEST_ON` (`_Cutoff`); `Outfits.Regions`;
`FighterKit.kadeoModel`/`kadeoScale`; `FighterView.Create(..., FighterBody? body)`, `_kadeo`, `LookColours` (the hit
flash keeps the colours); `Editor/KadeoKitBuilder` (called by `FighterKitBuilder.Build`); `CityKitBuilder.MipmapAtlas`;
the dev line (`?fps=1`) shows the rung (`q0/7 desktop`); GraphicsSettings fog stripping custom, linear kept.
`M1Probe.RunLook` (`-lookTag NAME`, `-lookStates legacy`: the iso street, iso plaza, cannon and far cannon views
under the desktop/phone top rungs and floors, timed; `Builds/Previews/look/`) and `M1Probe.RunKadeo` (builds the
fighter kit, an animator check, `m1_kadeo_lineup`, `_close`, `_face`, `_face_bot`, `_iso`; also a step of `Run` and
`RunQuick`).

**Session 11 additions:** `CannonSettings` (`fairSightBuildings`, `botAimAtPlayers`, `botShootersPerPlayer`,
`cutaway`, `cutawayMinHeight`, `cutawayRadius`, `cutawayOpacity`, `cutawayFadeSeconds`, `cutawayMargin`,
`CameraRig.Eye`, `StandardEye`; `botDamageToPlayers` 0.3/0.55); `SolidFlags.Building` (the layout's buildings) and
`SolidFlags.Unseen` (the edge walls), `MapCollision.Raycast(..., exclude)`; `Sim/World/CameraCut` (the shared rule:
`Large`, `Samples`, `Cuts`, `Sees`); `Fighter.SeesPast`; `BotBrain.SeenPast` in `InView`, `wantShoot`/`turn`, and
`BotDirector.ShareTurns`; `MapView.Cutaway` (called by `MatchRunner` every frame with the real camera; the layout's
large buildings plus the skyline's boxes, `MapDresser.SkylineBoxes`; globals `_CCCutRect`/`_CCCutKeep`/`_CCCutCount`)
and `CutawayClip` in ToonLit and CityToon (a 4 × 4 dither, see-through materials only, colour and depth passes;
shadows stay whole); the skyline towers are see-through now; `GreyboxKit.Box` in the parent's space; `MatchViews.ItemModel` and the
Blender grenade in flight; `Resources/Props` MedKit, Bandage, Grenade, Vest, AmmoBox (`Tools/Blender/build_items.py`,
`make_items.py`, `check_items.py`, `render_items.py`; `Downloads/CanonCity_items.blend`); `M1Probe.CutawayRenders`
(how many street spots get a fade, `m1_view_cutaway(_off)`, `m1_view_cutaway_edge(_off)` at the west edge), `PlayerMatches` now session 10's bots against the
current ones on eight seeds with damage a minute on foot, the pickups in the props report; `MapDresser.CullDetail`
sets the distances only when they change and no longer sets `layerCullSpherical` (URP does not support it and
logged a warning every frame). Roofs: `CityKit.Piece.roof`/`flat`/`raised`/`FitHeight`, `CityKitBuilder.RoofProfile`
(a 16 × 16 grid of the highest surface over the bounds, from the mesh triangles), `MapDresser.FlatRoof` and the fit by
the main roof in `DressBuilding`, `CannonSettings.kitRoofFlat`/`kitRoofRaised`; `M1Probe.RoofEdges` (runs off every
roof in 8 directions, timing the drop) and `M1Probe.KitRoofs` (each kit building's walls and roof against its
bounds, and whether it dresses the city). Coins: `CannonSettings` `coinsPerMatch`, `coinsPerKnockout`, `coinsWin`,
`coinsTopFive`, `rewardedDoubleCoins`; `Game/Match/Coins` (total in PlayerPrefs `CannonCity_Coins`, `Pay`);
`MatchRunner.MatchCoins`/`CoinsDoubled`/`DoubleCoins` (paid in `EndForMe`, event `coins_doubled`, `coins` on
`match_end`); `RushHud.Touch` `CoinsLine`, the DOUBLE COINS button and `DoubleCoins` (rewarded break `double_coins`);
the home card shows the total. Phone UI: `RushHud.Touch` RELOAD/HEAL positions, `RushHud.Match.LayoutMatchHud`
(the bar's x from the safe area's width), `RushHud.Update` re-lays out when touch turns on. Third person (by a
helper agent): `CameraRig.followsAim`/`pivotHeight`/`shoulder`/`viewReach`/`Arm`/`ClippedOutline`, `StandardTurns`,
`CameraCut.Arm`/`RestEye`, `Fighter.InStandardView`, `FollowCamera.FollowBehind`/`Look`/`TurnsWithPlayer`,
`PlayerControls` mouse and stick look, `UpdatePointer`, `MatchRunner.WantsPointerLock`, the centred crosshair,
`CannonBatchBuild.BuildPokiThirdPerson`, `zip_build.py <folder>`, `m1_view_third`; settings `look*`. Tutorial (by a
helper agent): `Sim/MatchSim.Tutorial.cs`, `BotBrain.Dummy`, `MatchHost.StartMatch(..., tutorial)`,
`MatchClient.Tutorial`, `Game/Match/TutorialGuide.cs`, `UI/RushHud.Tutorial.cs`, `MatchViews.Marker`/`Lock(at,
target, locked)`, `PlayerControls.Locked`; settings `tutorial*`, `touchLockMarks`, `touchLockPulseSeconds`.
Parachute: `FlightPath.chute`/`chuteY`/`Floating`/`Landed`, settings `chute*`; `FighterView` opens the canopy from
`chuteHeight`.

**Session 13 additions:** `CannonSettings` (`lookSprintAngle`, `lookBackpedal`, `turnOnSpot`, `turnOnSpotAngle`,
`turnOnSpotSpeed`, `killCamSeconds`, `killCamZoom`, `roofLadders`, `ladderHeights`, `ladderSpeed`, `ladderReach`);
`FighterMotor.Backpedal` (in `Step` when `StandardTurns`), `TryLadder`, `StepLadder`, `FacesWall` on a ladder;
`MotionFlags.Ladder` (in `OnWall`), `SnapFlags.Ladder`; `Ladder` struct and `MapCollision.ladders`/`LadderAt`;
`MapLayout.BuildLadders`/`LadderFits`/`Ladders`; protocol 7 (`SnapFighter.aim`, `HasAim`, written only in a cannon
or in flight; `MatchHost.ToSnap` fills it); `PlayerControls` drops Sprint past `lookSprintAngle` in third person;
`FighterView` (`Apply(..., turnOnSpot)`, `Planted`, `TurnOnSpot`, the sprint along the run in `Turn`, `OnHit(from,
damage)` and `_flinch`, the unarmed look weight, animator params `TurnLeft`/`TurnRight`/`TurnRate`, `Ladder`/
`LadderRate`); `FighterKitBuilder` (TurnLeft/TurnRight states on `Turn_90_L/R` paced from `turnOnSpotSpeed`, the
Ladder state on `ClimbLadder_Left` paced by its own rise, both clips set to loop); `MapView.Ladders` (rails and
rungs in the city mesh); `MatchViews.OtherAims`; `MatchRunner` (`KillCamUntil`, `KillCamGun`, `InKillCam`, the
killer outlined, `Apply` told `Cam.TurnsWithPlayer`); `FollowCamera.Follow(..., zoom)`; HUD: the kill cam line,
the ladder prompts; `M1Probe.RunFighter` (fighter kit, then `Run`), the ladder checks and the third-person speeds
in `Parkour`, `m1_view_ladder` in `CutawayRenders`.

**Session 14 additions:** `CannonSettings` (`ladderMountSeconds`, `victoryEmote`, `emoteSeconds`, `blastGetUpSeconds`,
`botEmoteChance`, `killCamSlow`, `killCamSlowSeconds`, `finishSlowSeconds`, `predictOwnShots`); `MotionFlags.LadderTop`
(in `OnWall`); `Ladder.roof`/`roofMin`/`roofMax`/`OnRoof`, `MapCollision.LadderTopAt`; `FighterMotor.TryLadder(..., use)`,
`TryLadderTop`, `StepLadderTop`, Use gets anyone on a ladder (bots); `InputButtons.EmoteLow`/`EmoteHigh`/`Emote`,
`FighterInput.Emote`/`SetEmote`; `Fighter.emote`/`emoteUntil`; `MatchSim.StepEmote`, `Victory` (from `EndBrawl`,
`CheckEnd`, the training's end), Damage/KnockOut/Respawn/Seat end a dance, the blast stun from `blastGetUpSeconds`;
`BotBrain` (`LadderTo`, `_ladder`, `_useLadder` in `FollowPath`, no `Unstick` on a wall, no fighting on a ladder;
dances on the deck and after a knockout); protocol 8 (`SnapFlags.Down`, `SnapFlags.Emote` + `SnapFighter.emote`, the
ladder-top pair); `MatchClient` (64 snapshots, `SlowMotion`, `DrawnClock`, `RenderTick` the drawn clock and
`LiveRenderTick` the live one (lag compensation), `ViewRate`, `Seq`/`Acked`, the victory dance held in prediction);
`FighterView` (`TimeScale`, animator params `ClimbDown`/`ClimbDownTime`/`Emote`/`Down`/`DownBack`, the fling tip,
`_flungBack`); `FighterKitBuilder` (states `ClimbDown` on `ExitLadderTop_Left` by a time parameter, `Emote1..3` on the
UFE extras' dances, `GetUpFromBack`/`GetUpFromBelly` from Invector's `Basic_Actions`); `MatchEffects` (`PredictShot`,
`TakePredicted`, `Bang`, the bullets' clock `_now` at `ViewRate`, `Play(..., dt)`); `MatchRunner` (`StepRagdolls`,
`Physics.simulationMode` Script, the slow motions, the victory camera, `FighterView.TimeScale`, `PredictShot` after
each input); `PlayerControls` (B, `TouchControls.EmoteTap`); HUD (the ladder-top prompt, DANCE, "B dance" on the
home line); `M1Probe` (ladders from the roof and without parkour in `Parkour`, ladder climbs and dances in the bot
matches, the slow motion in the net session, `MoveRenders` → `m1_moves_lineup` on a bare lit ground (`BareScene`,
`LitScene`); every step now saves the report, so a run that dies keeps what it did; `RunSim`: the checks and the
moves without the city renders, for when another editor leaves too little memory, report `m1_probe_sim.txt`;
`RunMoves`: one bot match and the moves, a couple of minutes, `m1_probe_moves.txt`).

**Session 15 additions:** `CannonSettings` ("Map 1 layout": `shooterLayout`, `coverSpacing`); `PropKind.Shelter`,
`Kiosk`, `Wall`, `Landmark` (appended) and `LandmarkKind` (kept in the prop's colour byte); `MapLayout` is partial:
`Sim/World/MapLayout.Shooter.cs` (`ShooterBlock`, `SideLot`, `Yard`, `Alley`, `Courtyard`, `CoverPiece`, the `Lot`
frame, `ShooterStreets`, `Junction`, `Corners`, `ShooterSegment`, `StreetProp`, `Free`/`Overlaps`, `ClearSpots`: a
street-level loot spot in or on a prop moves up to 4 m or is dropped; `BlockRandom`/`StreetRandom`), `MapLayout.shooter`,
`MapLayout.Make(bool)` (a city of its own, for the probe); the place builders add their landmarks when `shooter`;
`MapView.PropView` box art for the new kinds and for trucks, `StatueColours`, `WallColours`, `MapView.Landmark`; the
minimap's landmark dots (`RushHud.Match.MinimapTexture`). `Editor/LayoutMeasure.cs` (pure, reads only the layout:
lanes through each block, distance to cover and the gaps between cover along the streets, sightlines at eye height,
climbable props and the roofs props lead up to, landmarks) and `Editor/LayoutProbe.cs` (`Run`, menu Cannon
City/Layout Probe: both cities measured, then on the new one `M1Probe`'s map numbers, the training street, parkour
and ladders, roof edges, arcs and a bot match, and renders `m1_map_top`, `m1_district`, `m1_layout_block`,
`m1_layout_iso`, `m1_layout_street`, each also `_before`; report `m1_probe_layout.txt`); `M1Probe` (`Report`, `Step`,
`MapStats`, `BotMatch`, `Parkour`, `RoofEdges`, `Arcs`, `Render`, `Capture` internal; a Layout step in `Run`,
`RunQuick` and `RunSim`; the clouds hidden for `m1_map_top`).

**Session 16 additions:** `Packages/manifest.json` + `com.unity.addressables` 2.9.1; `CannonCity.Game` references
`Unity.Addressables` and `Unity.ResourceManager`. `CannonSettings` ("Streaming (web)": `streamArt`, `phoneArt` with
enum `ArtTier` Full/Lite/None, `artDelaySeconds`, `dressInFights`; `Art(lightTier)` with `?art=`, `ArtDelay` with
`?artdelay=`, a private `UrlValue`); `Game/World/ArtStream.cs` (`Begin` from `CannonGame.Awake`, keys `CityKit` /
`CityKitLite`, `Tier`, `Seconds`, `Failed`, `Progress`; events `art_streamed` / `art_failed`; in the editor before
the groups exist it falls back to the project's kit); `CityKit` (no longer in Resources: `Current` is the kit once
`Arrive` has run, or `EditorLoad`'s outside play mode; `props` and `Prop(name)` for the streamed Blender props; the
`ResourcePath` const is gone); `PropKit.Load` (Resources first, then the kit's props; a miss is not remembered);
`MapView` (the base mesh, then `Standins` for the buildings and props the dresser has no art for (all of them and
the box skyline before the kit), `Dress()`, `CanDress`; `ShowClouds` keeps its state without clouds);
`MatchRunner.DressWhenQuiet` (top of `Update`) and `OnFootInMatch`; `MatchEffects.UseKit` (the kit's three
effects, again when it lands); `RushVfx.Register` drops the old pool of an effect registered again. Editor:
`StreamSetup` (`[InitializeOnLoad]` sets `CityKit.EditorLoad`; `Apply(platform)` makes the settings, the `City` and
`CityLite` groups (pack together, hashed names, local paths, bundle cache on) and the entries; `Rebuild` = both
kits, the groups and a bundles-only build; `Report(buildDir)` lists the streamed files and fails a build without a
catalog; menu Cannon City/Set Up Streaming); `CityKitBuilder` (`KitPath` in `Streamed`, `LiteKitPath`,
`StreamedPropsDir`, `StreamedProps`, `BuildLiteKit`: a copy without `tallBuildings` and effects and with only the toon
swaps its pieces use; the six unused effects nulled); `CannonBatchBuild.Build` calls `StreamSetup.Apply(platform)`
before the player build and `StreamSetup.Report` after; `CannonProjectSetup.ApplyAll` calls `StreamSetup.Apply`;
`PropImportSetup.StreamedFolder`/`PathOf`; `M1Probe` (a Streaming step in `Run` and `RunQuick`: a map dressed at once
against one built before the kit lands and dressed when it does, the lite kit, where each prop is found);
`Tools/build_sizes.py` (the first download and the desktop and phone streams per build; one build folder lists its
streamed files); `Tools/Blender/ccprops.py` exports the five city props to `Streamed/Props`; `.gitignore` keeps
`Assets/StreamingAssets/aa*` and the content-update state out.

**Session 17 additions:** `MapDresser.DressProp` dresses `Shelter` (open side to the nearest street's middle,
`NearestStreet`), `Kiosk`, `Wall`, square low `Steps` (the Island), `Statue` (with `StatueBase` at junctions) and
`Landmark` (`DressLandmark`: the crane unscaled, turned so its `Jib` empty points over the site, -x) with
`FitProp` (a Blender prop stretched into an axis-aligned box, turned by a multiple of 90°, by its mesh bounds,
`PropBounds`); `MapView`'s `NeonColours`, `CarColours`, `StatueColours`, `WallColours` are internal for it; `PropKit`
roles `Glass`, `Grass`, `Stone`; `BotBrain.LadderDown` and `_ladderDown` in `FollowPath`; TMP `textWrappingMode`
instead of `enableWordWrapping`; `M1Probe` (the 13 new props in `PropNames`, bots' climbs down in the bot matches,
the deck shoves next to the deck corrections). Blender: `build_street.py`, `make_street.py`, `check_street.py`,
`render_street.py` (`Builds/Previews/m1_street_art*.png`), `ccprops` roles and `STREAMED`;
`Downloads/CanonCity_street.blend`. `Resources/UiKit.asset` (built).

**Session 18 additions:** `GunKind` Tech9..M79 and `ThrowableKind` (Core); `GunStats.explosive`/`explodeRadius`,
`ThrowableStats`, `throwables`, `Throwable(kind)` (the flat `grenadeFuse/Radius/Damage`, `maxGrenades` are gone);
`ItemType` Tech9..M79, `AmmoExplosive`, `Smoke`, `Sticky` appended; `Items.IsThrowable`/`Throwable`/`FromThrowable`,
`AmmoItem` for Explosive; `ProjectileKind` Smoke, Sticky; `Projectile.stuck`; `SimEventKind.Smoke`;
`MatchSim.SmokeZone`/`Smokes`/`StepSmokes`/`BlocksSight`/`Stick`/`PopSmoke`, `Explode(..., gun)`, explosive bullets in
`StepBullets`, `TakeThrowable`; `LootSystem` rows for the nine new items; `PrivateState.ammoExplosive`/
`throwableKind`/`throwables`, protocol 9; `BotBrain` smoke sight and throwable wants; `MatchViews.ThrowableModel`/
`ThrowableColour`, the throw ring sized by the carried kind (`Throw(..., radius)`); `MatchEffects.SmokeCloud`, `Kick`/
`Pitch` per gun, an explosion ends its M79 round; `FighterView.Long` (rifle hold for the long guns); `FighterKitBuilder`
loads the seven models; `M1Probe.Content` (every gun and throwable: stats, item round trip, model, in the loot;
in `Run`, `RunQuick`, `RunSim`) and throwable pickups by kind and smoke clouds in the bot matches. Blender:
`build_items.py` `smoke()`/`sticky()`, `Resources/Props/Smoke.fbx` (648 tris) and `Sticky.fbx` (544),
`Builds/Previews/items_blender_m3.png`.

**Session 19 additions:** `CannonSettings` ("Skateboard": `board`, `boardSpeed`, `boardAccel`, `boardGlide`, `boardBrake`,
`boardTurnRate`, `boardCrashSpeed`, `boardFallDamage`, `boardBotRide`, `boardBotOff`; "Breakable cars": `carsBreak`,
`carHealth`, `truckHealthScale`, `carSmokeShare`, `carBurnShare`, `carBurnSeconds`, `carChainDelay`, `carBlastRadius`,
`carBlastDamage`, `blastsOnCars`, `wreckSink`); `InputButtons.Board`, `MotionFlags.Board`/`BoardHeld`, `SimEventKind.Car`,
`CarStage`; `FighterMotor` `BoardToggle`, `Carve`, `BoardWall` (inside `Step`); `MapLayout.PropSolid`, `CarProps`;
`Sim/MatchSim.Cars.cs` (`CarState`, `Cars`, `SetUpCars` from `Begin`, `CarOfSolid`, `ShotSolid`, `DamageCar`, `StepCars`,
`BlastCars`); `Bullet.wallSolid`, hitscan's `endSolid`, `Explode(..., ownSolid)`; `Damage` knocks a rider off; heals
cancelled on a board, no emotes on one; `SnapFlags` is a uint written as a varint, `SnapFlags.Board`, protocol 10;
`MatchClient` draws the own Board and Flung from the prediction; `BotBrain` (`WatchCars`, `Board`, a wider waypoint
reach riding, off when stuck); `PlayerControls` (Q, `TouchControls.BoardTap`); `RushHud.Touch` BOARD/GET OFF, "Q board"
on the home line; `FighterView` (`BuildBoard`, `Ride`, the side-on stance, the lean about the travel, the legs idle,
the low gun); `MapDresser` (`Place`/`FitBox` into another parent, `CarArt`, `Cars`, `Wreck`, `DressProp(p, index)`);
`MapView` partial + `Game/World/MapView.Cars.cs` (`ResetCars`, `SetCarStage`, `StageOf`, `AnimateCars`, `RedrawWrecks`
after `Dress`); `CartoonFx.Puff(..., tint)`; `MatchEffects` flame pop and black smoke on Car events; `MatchRunner`
routes Car events, resets and animates the cars. `M1Probe.Skateboard` (on, speed, carve, glide, brake, off by firing, a
crash into a wall; in `Run`, `RunQuick`, `RunSim`), cars and boards counted in the bot matches, Skateboard in
`PropNames`. Blender: `build_items.py` `skateboard()`, `render_items.py` options `items=`, `fit=`, `low=`,
`Builds/Previews/items_blender_skateboard.png`.

**Shaders in the bundles:** a bundle carries its own copy of every shader its materials use that lives in
`Resources` (ToonLit, the sky, URP Lit for the packs' original materials), compiled with only the variants those
materials need (ToonLit: no keywords). The game finds its shaders with `Shader.Find` once at start and keeps them
(`GreyboxKit`, `MapView.CityMaterial`, `MatchEffects`), before the bundle lands, so new materials use the first
download's copies with every variant (`_REGIONS`, `_ALPHATEST_ON` for the fighters). Code that calls
`Shader.Find("CannonCity/ToonLit")` for the first time after the kit has landed may get the bundle's copy.

UI reads the game (the HUD finds `CannonGame.Instance`); the game never references UI. Scripts outside any asmdef
(the third-party art scripts, `PlatformSDK/Editor`, `Poki/Editor`, `CannonCity/Editor`) compile into the predefined
assemblies, which see all of ours. `link.xml` keeps all our assemblies whole (JS `SendMessage` into the portal SDKs,
self-registering adapters, JsonUtility).

**Shaders:** `CannonCity/ToonLit` got `_SeeThrough` (per material) and the global `_CCSeeThrough` (the followed
fighter in view space): see-through materials cut a dithered hole round the fighter where they stand in front of
them, in the colour and depth passes (shadows stay). `CannonCity/City` (`Resources/Shaders/CityToon.shader`, session
4) draws the whole city: colour from the vertex (converted to linear), surface from a kind in UV1 (walls with
windows, frames, floor lines, shop fronts and sign strips; roofs; asphalt; paving; grass; water; neon trims; road
lines), a toy bevel on box edges, contact shade, toon sun with shadows, haze into the horizon colour, the same
see-through hole per vertex; `_CCCity.x` (`neon`) turns on glowing trims, windows and signs for bloom.
`CannonCity/Sky` (`CitySky.shader`) is the gradient skybox. Bloom threshold is 1.2 (PostFX), desktop renders HDR.
Session 7: ToonLit's `_VertexAO` (0: the vertex colour is paint, as on the outfits; 1: it is ambient occlusion baked
in Blender, which darkens the sky light fully and the sun by 45%); `PropKit` turns it on for the Blender props. The
sun's colour and angles are settings (`sunColor` warm gold, `sunAngles` 42°/-35°), applied every frame.

**Editor tools** (`Assets/CannonCity/Editor`, menu Cannon City): `CannonProjectSetup.ApplyAll` (player settings,
settings asset, TMP font, Main scene with `CannonGame` + `Hud`, animation import, fighter kit), `CannonSettingsMenu`,
`CannonBatchBuild` (`BuildAll`, `BuildPoki`, `BuildPokiTest`, `BuildPokiDebug`, `BuildCrazyGames`, `BuildYouTube`,
`BuildWeb`; `BuildAll` switches the project back to Poki at the end; refreshes the UI, City and Fighter kits that
exist; since session 16 also the Addressables groups for the portal, and it checks the catalog landed next to the
build), `StreamSetup` (session 16: the city kits as Addressables groups, see "Session 16 additions"), `UrpSetup`,
`CityKitBuilder` (writes `Streamed/CityKit.asset` and the phones' `Streamed/CityKitLite.asset`) and `UiKitBuilder`
(**not run yet**), `FighterKitBuilder` (M1: writes
`Resources/FighterKit.asset`: the fat guy made readable and scaled to 1.8 m (×1.24), the outfit material,
Revolver/Uzi/Shotgun/AK-47 measured with a grip point; and `Generated/Fighter/Fighter.controller` + `UpperBody.mask`:
an unarmed Invector free/strafe blend tree with mirrored left strafes, an armed Invector shooter strafe tree, an aimed
crouch tree, sprint, falling, the landing roll, the parkour states (wall run and wall climb on Invector's sprint, the hang on `IdleLadder_Left`, the pull-up on `ExitLadderTop_Left` timed to `climbSeconds`); an upper-body layer with rifle or pistol shots and reloads (by the
`Heavy` parameter), the grenade throw and the Mixamo punch; sets loop on the locomotion clips), `M1Probe` (`RunAll` =
the kit, then `Run`: Map 1's numbers, two bot-only matches, a lagged net session with a scripted player, the
parkour checks (a container climb and a wall run), every cannon arc against the roofs, preview renders including
behind the cannon and the flight chase, all written to `Builds/Previews/m1_*`; `RunQuick` skips the matches, about
a minute; session 7 adds the Blender props report (re-import, tris, roles, empties) and renders of each gun held,
the parachute, the cannon model, the street props and a district), `PropImportSetup` (session 7: the Blender FBX in
`Resources/Props` import without materials or animation, readable, medium compression), `RushFontAssetBuilder`,
`AnimationImportSetup`, `RetargetProbe`.
Not ported: `AssetContactSheet`, `LevelPreview`, `IntroProbe` (Ricochet-specific).

**Checks:** `bash Tools/compile_check.sh` (or `python Tools/compile_check.py`) compiles every asmdef on its own with
only its declared references, in dependency order, and checks the layering rules on the asmdef files (Sim → Core
only, and so on); `... webgl` does the runtime assemblies once per portal define; `EXTRA_DEFINES="NET_POKI_P2P"`
compiles an adapter in. Needs `Library/ScriptAssemblies` from an import. Headless M1 check: `Unity.exe -batchmode
-quit -projectPath . -buildTarget WebGL -executeMethod CannonCity.EditorTools.M1Probe.Run -logFile Logs/m1_probe.log`
(a few minutes; not `-nographics`, it renders). `.claude/launch.json`: `cannon-poki` serves `Builds/WebGL_Poki` on
**127.0.0.1:8775** (8776 YouTube, 8777 Poki debug; Ricochet Rush uses 8765–8767). `python Tools/build_sizes.py`
(Poki budget 20 MB from the GDD, checked against the first download; since session 16 it also gives what a desktop
and a phone stream afterwards; `python Tools/build_sizes.py Builds/WebGL_Poki` lists the streamed files),
`python Tools/zip_build.py` (writes `Builds/CannonCity_Poki_<date-time>.zip`),
`python Tools/youtube_split_build.py Builds/WebGL_YouTube`.

## Next: M3 (content), then M4, then M2 (owner, 2026-12-02: online after the gameplay)

**M1 closed by owner decision (2026-12-07, session 18), gate unplayed:** the owner chose to skip the gate's own
playtest ("fun against bots, 30 fps on a mid-range phone in portrait") rather than hold M3 on it, and will report
any bug found later. Everything below this line (the "Session N follow-ups (play it)" items, items 1–5) is **M1
polish backlog**, not a blocker: play it when there's time, file what's wrong against the session that built it.

M1's list from the GDD (high follow camera, portrait and landscape, cannon launch, 4 guns and a frag grenade, Map 1
blockout, zone, knockouts, 15 bots, every input through the Local backend with lag) is in code since session 3.
Backlog, roughly in this order:

00. **Session 9 follow-ups (play it):** does the city still feel empty after 30 s with 24 fighters and two bots
   sent to you (`botSeekers`, `botSeekRange`, `botSeekAfter`); is it too much once the ease-in ends; the TURN YOUR
   PHONE card on a real phone (Android in and out of fullscreen, iOS Safari) and the landscape touch layout; the
   frame rate with 24 fighters on a phone.
0000. **Session 11 follow-ups (play it):** nothing flies round the city any more (the pennants); the cutaway in a fight (whether 12 m is the right line between small and large, `cutawayRadius`,
   `cutawayOpacity` 0.2 or 0 (invisible), whether the dither pattern reads as transparent or a building coming back
   distracts, whether more than 8 faded buildings are ever needed at once: only 8 fade); whether bots now feel fair (`botDamageToPlayers`, `botAimAtPlayers`,
   `botShootersPerPlayer`) and whether bots waiting for a turn look odd; the new pickup models from the game's camera
   (sizes at `pickupScale` 1.8, colours); walking off roofs (no more walking on air) and whether the city misses the
   left-out kit buildings (City Hall's model, the pitched-roof house, three skyscrapers): a building's collision is
   one box, so a stepped or pitched building would need its own solids in `MapLayout` (M3's map pass). The
   tutorial end to end on desktop (both cameras) and a phone (the street it picks, the arrow, the panel's wording
   wrapping on a phone, LOCKED and the pulse, the dummy, every step completing, not showing twice); the
   third-person camera's feel (mouse and stick look, pointer lock in the browser, the spring arm near walls and
   under canopies, the cutaway from it); the parachute float (6 s, 30 m of steering) and DOUBLE COINS on Poki's
   rewarded break (the training's end card shows it too). Session 12: on Poki, the interstitial on PLAY FOR REAL
   after the training and on PLAY AGAIN after every match (Poki may skip some by its own pacing), and that the
   game pauses and mutes during it and the next match starts after it.
000. **Session 10 follow-ups (play it):** the far view on the web (`?fps=1` shows the quality rung: it should sit at
   q0 on a good desktop and come back up after a dip); whether MSAA 4 and the 4096 shadow map cost too much on a
   weak laptop or a phone (drop `msaa` to 2, `shadowMapSize`); the haze in the cannon view (`hazeBeyondFocus`);
   whether small props popping in at 170 m in the flight shows (`detailCullDistance`). **Kadeo:** how he reads and
   moves in a fight, the gun hold on his slimmer body (`FighterView.HoldGun` offsets are the fat guy's), his hit
   radius (0.5 m against a slimmer body), whether bots in his outfit with other colours are told apart well enough
   (more: the Night/Summer atlases, hats or goggles colours as a fifth region), his face (the bangs hide the eyes
   from above; expressions are fixed at the resting face), and the name until the trademark check.
0. **Session 8 follow-ups (play it):** the walk to a cannon and climbing in (E, the ENTER button, or walking into
   it), the deck without jitter, the hold-drag-release cannon (a tap must not fire) and whether the framed view and
   the path read in landscape and portrait (`cannonFraming`, `cannonFramingSide`), the isometric camera in a fight,
   and whether the first minute against bots now feels fair (`botWarmup*`, `botLandingGrace`, `botDamageToPlayers`,
   `maxHealth`). A Poki build was not made this session.
0a. **Session 6–7 follow-ups:** check the jitter is
   gone with `?fps=1` (the corr number should stay at 0.00 without `?lag=`); by hand: the crosshair while sprinting,
   the minimap fade, the two-handed hold while running, strafing and reloading (IK hand goals are wrist positions
   from the palm measured each frame; tune the grip offsets in `FighterView.HoldGun` if a hand misses), shot markers,
   the parachute, the cannon blast, the props in the warmer light. **The GDD needs access** (see the top): then
   bring in sessions 5–7.
0b. **Load in pieces: done in session 16** (Addressables; see its decisions table and the 0f follow-ups). The wasm
   (engine and code, 8.7 MB of the 13.1 MB) is the bulk of the first download. The textures at the top of the build
   report are big only uncompressed: session 17 measured them gzipped (`KadeoRegions.png` 20 KB, `KadeoFace.png`
   10 KB, `radial_lines.png` about 60 KB, `Hand.png` 27 KB), so shrinking them is not worth it. The web build was
   not rebuilt.

0c. **Session 13 follow-ups (play it):** the third-person build's locomotion (strafing with the camera, a sprint
   sideways turning the body, no backwards sprint, the backpedal at 0.75, the feet stepping round past 50° and
   whether the Turn_90 clips' pace matches the body's turn; `turnOnSpot*`, `lookBackpedal`, `lookSprintAngle`);
   the ladders (finding them, walking into the wall to climb, the climb clip played 3.6× for 2 m/s, the pull-up
   at the top, going down, the prompts, how the rails and rungs look on the kit buildings, fire escapes or awnings
   in the way); the kill cam (2 s close on the killer, the outline, the line with the gun and health, then
   spectating; in third person it zooms the lens too); the landing dots while aiming; the flinch strength.
0d. **Session 14 follow-ups (play it):** walking over a roof's edge at a ladder (does it climb down when you meant
   to drop off? `ladderMountSeconds` 0 turns it off), the climb-down pose (the pull-up played backwards); bots going
   up ladders to you on a roof; the three dances and B / DANCE (where the touch button sits), whether bots dance too
   much (`botEmoteChance`, the deck); the winner's dance and the camera on it before the card; the kill cam's slow
   motion (0.3 for 1.2 s, then the catch-up at 2.5× looks like a fast-forward: too much?) and the ragdoll in it; the
   tip in the air and the get-up after a grenade; with `?lag=150` your own shots flash at once and are never doubled.
   The deck's 0.87 m worst correction (session 14) is a bot's friendly shove (a punch: 5 m/s and a hop), which no
   prediction can know; session 17's probe saw it within a second of a shove. Left as it is.
0e. **Session 15 follow-ups (play it):** the new blocks in a fight (three ways through, alleys 4.5–5 m, passages 5 m,
   cover round the courtyards; too busy for the isometric camera?), the trucks and roadworks in the lanes and the
   junction statues (do they break up the streets without making a maze of them; cars in M3 must get round them),
   the bus shelters (soft cover), climbing the crate stacks onto low roofs and the yards' sheds, the landmarks from
   the cannon view and as gold dots on the minimap, the boxes standing in for their art; bots in the new city (are
   they caught on props?) and the pace (a bot brawl had 84 knockouts against session 14's 102 on the same seed:
   more cover, shorter sightlines, fewer fights; `coverSpacing` and the street blockers are the knobs); the frame rate on a phone with about 1,450 props instead of 288 (about 1,000 more kit
   pieces dressed and static-batched; session 16 times `Dress()`). `shooterLayout` off brings back the old city to
   compare.
0f. **Session 16 follow-ups (play it):** the first visit on a real connection and a phone: how long the blockout
   shows on the home screen (`art_streamed` carries the seconds), whether the pop-in under the card reads well or a
   fade would be better, the swap's hitch (`[MatchRunner] City dressed: N pieces in M ms` in the console: 300 ms on
   this desktop with 2,278 pieces; a phone may take a second); a slow phone where the kit lands mid-fight (it must
   wait for the deck, the cannon, a knockout or the results: `dressInFights`); the phone tier's look (Mini City
   blocks for the tall buildings and the skyline, the procedural effects; `?art=lite` shows it on a desktop) and
   memory; a second visit (the bundles come from the browser cache: seen in the pane); `?art=none` and
   `?artdelay=N` for testing. On Poki: that its upload takes the `StreamingAssets` folder and serves the `.bundle`
   files compressed (its CDN). When other portals are built again (owner's word only): CrazyGames and YouTube bundles
   are LZ4; the YouTube split script leaves `StreamingAssets` alone, and Playables' file rules were not checked.
0g. **Session 17 follow-ups (play it, in the third-person build):** the new street pieces in a fight (the bus
   shelters' glass and the newsstands at the corners, the walls stretched along the yards, the junction monuments
   and their islands, the six landmarks from the cannon and the flight; whether the stretched walls look right at
   20–30 m), the HUD with the UI kit (pills, popups, the Bumpo font; was the plain look better?), bots climbing down
   ladders to you, and the swap's hitch on a phone (`Dress()` is 548 ms in the editor with 2,614 pieces, was 291 ms
   with 2,278).
0h. **Session 19 to run (needs 3+ GB free, no editor on this project):** `Unity.exe -batchmode -quit -projectPath .
   -buildTarget WebGL -executeMethod CannonCity.EditorTools.M1Probe.RunSim -logFile Logs/m1_probe.log` (it imports
   `Skateboard.fbx` and the two new scripts; its Skateboard step and the bot matches' car and board lines are new),
   then `BuildPokiThirdPerson`. **Play it:** Q / BOARD, the speed and the carve (`boardSpeed`, `boardTurnRate`), the
   side-on pose on Kadeo (`FighterView.BoardStance` and the deck height are guesses from the model's numbers, not seen),
   getting off by firing, a crash into a wall; shooting a car until it smokes, burns and goes up, a chain along a
   row of parked cars, the wreck's look (the scorched kit model) and the fire's cost on a phone (at most 6 burning cars
   emit, within 75 m). Then: bots shooting cars near players on purpose, cars in the tutorial's street.
0i. **Done in session 20** (the list below is kept for the record: (1)-(3) and the protocol, probe lists and webgl check
   are done; (4) and (5) skipped as planned; the Unity runs are in session 20's log). Was: **HANDOFF (session 19 stopped here; the owner tests everything at the end):**
   - **Done in code, compile-checked (editor):** `GunKind.Bazooka`/`ItemType.Bazooka` (appended; rocket 30 m/s, 4.5 m
     blast, rarity 3, Explosive ammo, loot weight 0.5/2; `FighterKitBuilder` loads `Resources/Props/Bazooka.fbx` with
     muzzle +Z and its grip (0, -0.119, -0.217); `FighterView.ShowGun` paints a gun without materials; shoulder hold;
     puff trail in `MatchEffects`). `ThrowableKind`/`ItemType`/`ProjectileKind` Impulse, FireBomb, Flash (appended;
     `ThrowableStats` `fling`, `impact`, `fire`/`fireSeconds`/`fireDamage`, `flash`/`flashSeconds`; `MatchSim.Detonate`,
     `PopFire`/`StepFires`/`Fires`/`InFire`, `PopFlash` sets `Fighter.blindUntil` on bots; `Explode(..., fling, down)`;
     events `Fire`, `Flash`; flames in `MatchEffects.UpdateFires`; white screen `RushHud.Match` `_flashWhite` from
     `MatchRunner.FlashStrength/FlashUntil`). `stickToFighters`: `Projectile.stuckTo/stuckAt`, `ThrownInto`.
     Breakables: `MapCollision.SetOff/IsOff/ResetOff` (queries and rays skip off solids), `MapLayout.Breakable`,
     `BreakableProps`, `MatchSim` `SetUpBreakables`/`DamageProp`/`BreakProp` (stacked ones break too, pickups on top
     drop), event `Broke` (the client switches the solid off at once, `MatchClient.ReadEvents`; `ResetOff` on welcome),
     settings `propsBreak`, `crateHealth` 70, `barrierHealth` 110; view `MapView.Break`, `MapDresser.Breakables`,
     blockout crates/barriers as boxes of their own (`BreakableBox`). Bots: `ThrowNow` by kind (smoke at their feet when
     fleeing, sticky close, flash/bounce mid range), not smoke/flash behind cover, blind = no targets (`Tactics`),
     `CarBeside`/`_carShot` (shoot a smoking/burning car within 3.2 m of the target, never one near themselves), fires
     avoided like burning cars. Blender (helper): `Bazooka`, `Impulse`, `FireBomb`, `Flash` in `Resources/Props`
     (`build_items.py`; sheet `Builds/Previews/items_blender_m3b.png`).
   - **Not checked yet:** `compile_check.py webgl` after the second part (only the editor pass ran); the protocol is
     still 10 though events `Fire`, `Flash`, `Broke` and new item/gun bytes were added: **bump `NetProtocol.Version`
     to 11** with a doc line. `M1Probe`: add Bazooka/Impulse/FireBomb/Flash to `PropNames` and its Content step should
     pick them up; count breaks, fires, flashes in `BotMatch`.
   - **`Truck`, `PoliceCar`, `Sandbags` are built** (helper, street pipeline): `Streamed/Props/*.fbx`, CHECK OK, bounds
     equal their boxes (Truck 3 × 2.9 × 8.5, PoliceCar 2.1 × 1.5 × 4.4, Sandbags 3 × 1.1 × 0.8, long along Unity x),
     names in `ccprops.STREAMED`; roles: Truck cab Paint, cargo PanelB; PoliceCar White/Dark body, light bar PanelA (red,
     on its right) and PanelB (blue); Sandbags Paint (khaki) and PanelB ties. Sheets `Builds/Previews/m1_street_art_m3.png`
     and `_top.png`. Not hooked into `MapDresser` yet; rebuild the kits with `StreamSetup.Rebuild` (they stream with the city kit).
   - **Left to do:** (1) hook the truck art: in `MapDresser.DressProp` big cars (`size > 6 m`) use `FitProp("Truck", ...)`
     with the car colour, and `CarArt`/`Wreck` must re-place a Blender prop too (today it re-places a `CityKit.Piece`);
     (2) police checkpoints: a new appended `PropKind.Sandbags` (sandbag wall, `SolidFlags.Solid`, about 1.1 m) and a
     police car as a `PropKind.Car` with colour byte 8 (`MapDresser` -> `FitProp("PoliceCar", red, blue)`; `MapView`
     box colours must handle 8), placed by `MapLayout.ShooterSegment` as a third choice for the second lane blocker
     (sandbags U, a police car, a barrier), map layout change; LayoutMeasure kinds list; (3) the HUD prompt for swapping
     a throwable with Use (`RushHud` pick-up prompt: "E SWAP FOR <title>" when standing on another kind while carrying
     some); (4) open shopfronts: **skip** unless new building art (a building is one collision box and its kit model is
     solid: an open front would let fighters walk into drawn walls); (5) breakable windows: skip (no glass the bullets
     meet: the bus shelters stop no shots); (6) CLAUDE.md decisions table rows for this second part (only this handoff
     records it), and the session 19 log's Verified/Not verified.
   - Then the testing the owner asked to leave to the end: `M1Probe.RunFighter` (rebuilds the fighter kit with the
     bazooka; needs 3+ GB free), `StreamSetup.Rebuild`, `BuildPokiThirdPerson`, play.
1. **Play it.** Owner playtest on desktop and a phone (portrait). Watch: camera distance and lead in portrait, touch
   sticks and auto-aim, cannon drag, match pace (bot-only matches end in 3–5 min against the GDD's 6–8: bots fight
   from the first seconds; tune `botSightRange`, bot skills and the loot odds in the settings asset), the see-through
   hole, name tags, HUD layout on a notched phone.
2. **Phone performance:** measure fps on a mid-range phone (`?fps=1`); the city is 51 renderers in one material
   (session 4), 16 skinned fighters with shadows, one shadow cascade; if needed lower `shadowDistance` or turn
   fighter shadows off on the low tier.
3. **Missing from M1: done in sessions 13 and 14** (roof ladders both ways, bots on ladders, the kill cam with
   slow motion, landing dots, flinches, get-ups after blasts, emotes and the victory dance, own shots ahead of the
   authority; play them, see the session 13 and 14 follow-ups). Left for later: a real replay (the slow motion
   only slows what is drawn: it cannot rewind to before the knockout) and emote picks (a wheel, more dances,
   cosmetics in M4). Bots come down ladders since session 17.
4. **Map and art:** the layout pass (session 15) and art for its new pieces (session 17, Blender models through
   `MapDresser`) are done; the UI kit is built (session 17). Left: the trucks are `PropKind.Car` 8.5 × 3 m, so the
   dresser stretches its big vehicles to 3 m wide (a Blender truck if that looks wrong); tune the city look in the
   settings (`neon`, sky, haze). GDD items the pass left out: open shopfronts 2–3 m deep (a building is one box in
   the collision), a police checkpoint with sandbags, and the breakables (M3).
5. Replace Jet Rush's music and effect recipes in `RushSynth` when the game has its own sounds.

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
- **Never stop a batch build part way** (session 17): it left `PLATFORM_CRAZYGAMES` saved and a half-written WebGL
  build cache (`Library/Bee/artifacts/WebGL`), so the next Poki build shipped CrazyGames code (`[PlatformManager]
  Platform: CrazyGames`, CrazySDK's site lock) while reporting success. If one was stopped, delete
  `Library/Bee/artifacts/WebGL` before the next build, and check the platform line in the browser.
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

### Session 4 (2026-11-30, M1 chat) — the owner's first playtest: controls, camera, arcs, aim, look, frame rate

The owner played the session 3 build and asked for: better controls with Invector's mechanics (walk on walls a
little, hang), a closer camera (close whenever the fighter is controlled, far only in the cannon), a better cannon
view with the player facing forward, a chase camera in flight and on landing, arcs that never pass through
buildings, a crosshair and a highlighted target, a futuristic or cartoon city made with shaders and better light,
and an end to the lag and frame drops. Decisions are in the second decisions table; code in "Code layout".

What caused the lag, and what changed:
- **Rendering:** the city was 615 renderers (one per colour per 120 m chunk), each drawn again into two shadow
  cascades out to 95 m, with 4x MSAA. Now `CityMesh` + one `CityToon` material: 51 renderers, one shadow cascade
  (`shadowDistance` 55 m desktop, 70% on phones), desktop MSAA 2x in HDR, no camera depth texture.
- **Own fighter judder:** the predicted fighter moved only on the 30 Hz tick; it is now drawn between the last two
  predicted ticks every frame, and every fighter turns smoothly in the view.
- **Lost key presses:** `GetKeyDown` was read inside the tick loop (lost on frames without a tick, doubled on frames
  with two: the crouch toggle could flip twice). Presses are now latched every frame (`PlayerControls.Poll`).

**Verified:**
- `compile_check.py` (editor): pass.
- Headless `M1Probe.RunAll` (kit rebuilt: every clip found, parkour states included) and `RunQuick` several times:
  two 16-bot matches finish (placements 1–16 each once, 4.6 min each, 0.04 ms per tick); lagged net session 0.019 m
  mean prediction correction (max 1.9 m) with the new prediction state; **parkour**: a run and jump at a 2.6 m
  container goes wall climb → hang → pull-up → standing on top in 1.47 s; a jump alongside a building at sprint wall
  runs 6.3 m, up to 3.6 m off the street; **cannon arcs**: 3,200 arcs (every third seat to a 23 m grid over the map)
  checked every 1/400 of the flight against the roofs: **0 pass through a roof**, highest apex 104 m (before the
  last fixes: 2,720, then 125, then 64; the culprits were the invisible 30 m edge walls and pier rails, the
  neighbouring cannons, and a too-coarse check near the landing spot).
- Previews (`Builds/Previews/m1_view_landscape/portrait/cannon/flight`): the city with windows, shop fronts, neon
  trims, paving, the park and City Hall Plaza; vertex colours had to be converted to linear (they came out 2–3x too
  bright at first).
- Full `M1Probe.Run` on the final code: the same match and net results, 0.016 m mean prediction correction.
- Poki WebGL build (`BuildPoki`, 32.1 MB uncompressed; the first try failed in Emscripten's `wasm-opt` with
  0xC0000409 at about 3 GB free memory and passed on the retry) on 127.0.0.1:8775 in the browser pane: loads with
  no new console errors (only URP's CoreCopy/HDRDebugView lines and WebGL format-probe warnings from the HDR check);
  home over the new city; the deck with the close camera and the fighter centred (the first build's 4.5 m lead
  pushed the fighter off the bottom edge: fixed with a 1.6 m lead and a scope pull-back); the cannon view from
  behind the barrel with the dotted arc over the buildings; Space fires; the chase camera close behind in flight,
  rising steeply past a facade, gliding over the roofs, tipping down for the drop with the umbrella open.

**Not verified (session 4):** anything that needs held keys or the mouse (the pane ignores synthetic key events and runs the
page at about 3 fps): walking with the new facing, the crosshair, aim line and target outline with a gun in hand,
the wall run, hang and climb by hand (only in the probe), the landing-to-follow camera blend after the lead fix,
the frame rate (the owner should check with `?fps=1` in a normal browser and on a phone), touch controls, and the
CrazyGames/YouTube builds (not rebuilt). Nothing committed.

### Session 5 (2026-12-01, M1 chat) — towards a brawl: timed matches, respawns, flying bullets, feel, the city art

The owner's second playtest: the environment looked bad and low poly, walking while attacking looked bad, the
camera should focus on the character and be livelier (the Animation Rigging package if it helps), the match should
be timed with respawns and the total knockouts at the end, bullets should be realistic, and the game should feel
like a brawl (Super Mario battle royale, Super Smash Bros: camera shake, visible throwables and projectiles), not a
shooter; and the characters a little bigger. Decisions are in the third decisions table.

What changed (code):
- **Sim:** `MatchSim.Brawl` (the clock in `PhaseEndTick` of Play, `Respawn` back into the cannon with the respawn gun,
  `EndBrawl` placing everyone by score, no damage after the end), `Fighter.deaths/respawnAt/cannonUntil/pendingKnock`,
  flying bullets (`MatchSim.Bullet`, `SpawnBullet` with the automatic height of the old hitscan, `StepBullets`: the
  first body a tick's step crosses, head shots near the middle; `ApplyKnockback`), `SimEventKind.Respawned`; bots
  reset their plan on a respawn and lead targets by the bullet's travel time.
- **Net:** protocol 3, `SnapFighter.kills/deaths`; a flying bullet is a Shot event (flags 2, value its speed) and its
  fighter hit a later Hit event.
- **Game:** `MatchEffects` draws each bullet flying (ended at its wall, or at the fighter its Hit names), damage
  numbers, KA-POW and punch pops (Epic Toon FX through the city kit), camera kicks and shakes; `FollowCamera` springs,
  pulls back when running, breathes, shakes with roll and punches; `FighterView` keeps the legs to the run and aims
  the torso (`FighterIK`, base layer IK pass), recoil instead of a shot clip per bullet, ink outline, squash and
  hit-stop, `fighterScale`; the runner rebuilds a respawned fighter's view; `PlayerControls` leads moving targets
  for touch auto-aim. `MapDresser` dresses Map 1 with the city kit (buildings fitted to the layout's boxes with
  their fronts to the street, cars, trees, dumpsters, planters, barriers, pumps, hedges, crates, carts; street
  lights, benches, hydrants, bins, traffic lights, rooftop clutter, a ring of towers, clouds; static-batched);
  `CityKitBuilder` now ships only environment and effects (none of Ricochet Rush's player, guns or sounds) and makes
  the pieces' meshes readable for the static batching.
- **UI:** the brawl's clock, your rank and the best score at the top, the respawn countdown, the end card with your
  knockouts and the top five; the kill feed under the top pills; the home subtitle.

**Verified:**
- `compile_check.py` (editor): pass.
- Headless `M1Probe.RunAll` (city kit: 17 buildings, 5 towers, 10 cars, 5 big vehicles, 27 toon materials, 70 models
  made readable; fighter kit with the IK pass): two 16-bot brawls of 240 s finish with 65 and 67 knockouts, 62 and 66
  respawns, winners on 9 and 15 knockouts (in the first, knockouts during the 4 s end pose reset two placements:
  fixed afterwards, damage stops at the end; not re-run since); 0.1 ms per tick; lagged net session 0.013 m mean
  correction; parkour and the 3,200 arcs as in session 4; the map dressed with 915 kit pieces, 30 renderers of
  ground and lines. Preview `m1_view_flight`: a real city (houses, apartments, City Hall, water towers, park trees,
  cars, lights, towers, clouds).
- Poki build: 34.8 MB on disk, 13.5 MB download (gzip estimate; budget 20). In the browser pane: loads with no
  errors; the home subtitle; the brawl HUD (4:00 clock, KO, rank and best); the cannon view over the dressed city;
  flight; on foot with the kill feed filling as bots knock each other out; a knockout of the idle player put them
  back in the cannon ("BACK IN THE CANNON"); the bigger, outlined fighter on the deck in a phone-shaped pane.

**Not verified:** playing by hand (moving and shooting with the new bullets, knockback, the torso aim while running,
the camera's feel, damage numbers, the end card), the frame rate with the dressed city (the owner should check
`?fps=1` on desktop and a phone), touch. **The GDD (Claude Doc and PDF) still describes the battle royale and
hitscan guns: update it for the brawl.** Nothing committed.

### Session 6 (2026-12-01, M1 chat) — fair sight, camera modes, crosshair, off-screen arrows, lively cannons, jitter

The owner asked why a bot could shoot them from off screen, and for livelier cannons, no jitter while moving, a
better crosshair and camera modes to test. Decisions are in the session 6 table.

- **Why bots shot from off screen:** the close camera shows about 6 m ahead, 4.5 m behind and 7 m to each side (at
  chest height, landscape), while bots looked for targets up to `botSightRange` 36 m and liked to fight from
  0.6 × the gun's range (18 m with a revolver); bullets flew 2.5 × range. **Fix (fair sight):** `FollowCamera.ScreenOutline`
  (the screen's corners, inset by `viewMargin`, at chest height, from the camera's resting pose) goes to the host as
  `NetMsg.View` (protocol 4, reliable, when it moves > 0.5 m, at most 4 a second) and onto `Fighter.view`;
  `Fighter.OnScreen` tests a point against it (`defaultPlayerView` 8 × 6 m until a view arrives). In `BotBrain`
  targets are still picked by sight ray within `botSightRange`, but a bot fires, crouches or throws only when
  `InView` (a player: the bot is on their screen; a bot: within `botView` 15 × 11 m); off screen it walks in, and once
  on screen it waits 0.7 × its reaction before the first shot. Its preferred fighting distance is capped to 0.7 × how
  far the target's screen reaches towards it (`ViewReach`). `bulletReach` 1.6 (aim line too).
- **Camera modes:** `ViewMode` + `CameraRig` (pitch, yaw, distance/FOV landscape and portrait, lead, `screenHeight`:
  a lens shift that puts the fighter above the middle so as much street shows behind as in front). CLOSE 47°/11 m
  (the old one), BRAWL 55°/18 m (default), TOP DOWN 70°/26 m, ISOMETRIC 35°/40 m with a 22° lens on the 45°
  diagonal (the controls turn with `Yaw`; the touch throw drag too). V (desktop) or the CAM button under the minimap
  (touch) cycles; a notice names the mode; PlayerPrefs `CannonCity_View` keeps it; `?cam=close|brawl|top|iso`.
  Shadows reach at least the camera distance + 25 m (`RushPerformance.SetShadowReach`). Footprints at chest height,
  landscape (portrait): CLOSE ±6.7 wide, 6.3 ahead, 4.5 behind (±2.8, 12.8, 6.3); BRAWL ±10.3, 7.0, 7.1 (±5.4, 18,
  12.6); TOP DOWN ±14.3, 8.8, 8.3 (±7.4, 19, 16); ISOMETRIC about ±12 each way (±5.6, 26, 19).
- **Jitter:** (1) on the Local loopback a frame that ran two ticks sent the second input after the host's tick had
  already used up its queue, so the host ran the previous input twice and the prediction was corrected by a tick's
  movement (~0.18 m at a run) every time: the runner now pumps the session between the client's input and the host's
  tick (`Session.Pump(0f)`), so with no simulated lag each input runs exactly once on the authority. (2) The match
  loop, clock and camera step by `RushPerformance.SmoothDeltaTime` (browser frame times wobble). (3) The client's
  clock nudge towards each snapshot's tick is spread over the next frames (`_clockDrift`) instead of jumping.
  With `?lag=` the host can still run short of inputs and repeat one (an adaptive input buffer is M2 work).
- **Crosshair** (`UI/RushHud.Crosshair.cs`): four ticks that ease open with the spread and kick on each shot, a dot,
  a magazine ring (gold when low, red and "[R] RELOAD" when empty, cyan filling during a reload), a hit marker
  (white, orange on a head shot, a bigger red burst on a knockout), red over an enemy and orange past the gun's
  range; `crosshairScale`. **Off-screen arrows:** red pulsing arrows at the screen edge towards whoever hit you from
  off screen, small orange ones at fighters shooting within `offscreenWarnRange` (`offscreenArrows`); the runner
  keeps `ShotAt`/`HitMeAt` per fighter and the own `MyShotAt`/`MyHitAt`/`MyKnockoutAt`.
- **Cannons** (`MapView`): painted barrels per seat with a white band, gold hubs and trim, a waving pennant; empty
  cannons nod and sway in a ripple down the row and puff smoke now and then; a fighter climbing in makes it hop; a
  loaded one rumbles harder as its shot nears and its fuse fizzes with sparks; a shot kicks the barrel back, squashes
  the carriage and throws a flash, smoke and confetti (`AimCannon`, `LoadCannon`, `FireCannon`, `AnimateCannons`).

**Verified:** `compile_check.py` (editor) and `compile_check.py webgl`: pass. A Poki build was started at the end
(see below). **Not verified:** everything by hand (the owner is testing the build); the probe was not re-run (bot
matches will be slower to start fights: bots now walk into view before they shoot); the camera modes were not
rendered; touch. Nothing committed.

### Session 7 (2026-12-01/02, M1 chat) — crosshair, minimap, hands on the gun, shot markers, bots by ear, Blender art

The owner asked (with a reference picture of a warm cartoon New York street) for: the crosshair visible while
running; high environment quality, loaded in pieces; guns properly in the hands; a parachute and effects made with
the Blender MCP; the map hidden or faded when an enemy is behind it (the **minimap**, clarified mid-session; buildings
were faded first by mistake in the plan, never in code); bigger guns on the ground; a better cannon start, a proper
cannon from Blender; the environment improved with Blender; a marker on whoever fires, by closeness, and nearby bots
coming to gunfire, each choosing whom to follow. Then: crisp lighting, baked where? (answer and choice in the session
7 table: AO baked into the props' vertex colours, light live in Unity). Decisions are in the session 7 table.

What changed (code):
- **UI:** the crosshair shows the whole time on foot (`ready` dims it and opens it wider when the gun is not up);
  `PlayerControls.AimPoint` now moves on while not aiming. `FadeMinimap`: a CanvasGroup on the minimap and the camera
  switch fades to 0.1 while any fighter's screen box or the crosshair overlaps them. `UpdateThreats` rewritten as shot
  markers (on screen: a ring that pings with each shot, "!"/"!!" and the distance over the head; off screen: arrows
  sized and coloured by the same bands with the distance inside); `offscreenWarnRange` gave way to `shotMarkers`,
  `shotMarkerRange`, `shotMarkerBands`.
- **Sim:** `BotDirector` keeps where and when each fighter last fired or set off a blast (`heardAt`, `heardTime`);
  `BotBrain.Hear` scores every one it hears (distance, shots within 14 m of it, the fight's size, personality, health,
  gun, the leader's knockouts, its current hunt, a little noise) against a keenness per personality, walks to the
  heard spot, keeps the hunt in `Plan` while it still hears it, and counts the hunted fighter as nearer when picking a
  target in sight. Deterministic (its own `MatchRandom`).
- **Game:** `FighterView.HoldGun` (both hands by IK; see "Code layout"); `MatchViews` pickups at `pickupScale`, guns on
  their side, centred, a bigger glow and a pool of light; `PropKit`, `CartoonFx`, the Blender parachute, the flight's
  puff trail and speed lines, the Blender cannon on the old moving parts (muzzle and fuse from its empties),
  `CannonBlast` on every shot, `Landing` rings, a bigger shake and zoom kick on your own launch; `MapDresser` props and
  power lines; `CannonGame` sun from `sunColor`/`sunAngles`; ToonLit `_VertexAO`; the asset's sun 1.35, sky light a
  little cooler, ground bounce warmer.
- **Blender** (a subagent through the Blender MCP, ~40 min): the 11 models in `Resources/Props` (see the asset table),
  AO baked, scripts in `Tools/Blender`. It found the FBX exporter bug (two-level nodes) and worked round it.

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass.
- Headless `M1Probe.Run`: two 16-bot brawls finish with 69 and 71 knockouts (first at 18.6 s and 21 s; winners on 9
  and 8), 0.1 ms per tick; lagged net session 0.010 m mean correction (max 1.7 m), 4.9 KB/s; parkour and the 3,200
  arcs as before (0 through a roof). Blender props: all 11 import with the right axes (cannon muzzle at +Z 2.95,
  barrel pivot 1.0 m up, fuse on top; parachute canopy 2.4 m up; awning and fire escape out from the wall to +Z; pole
  wires at 7.05 m), readable, triangle counts as exported. Renders: `m1_cannon_model` (the row of painted cannons with
  spoked wheels and cannonballs), `m1_parachute` (striped canopy over the street, water towers, fire escapes and
  awnings behind), `m1_district` (power lines along the plaza, a water tower, warm light). The map dressing places
  1,402 pieces.
- Found by the renders and fixed: the gun dropped to the fighter's feet when no IK pass had posed it (the editor
  renders run no IK; now it rides in the palm until one does); the parachute lines met above the head (now at the
  chest bone).

**Not verified:** the two-handed hold itself (the editor renders run no IK: it needs the game), and everything by
hand. No WebGL build: one was started and stopped at the owner's word, after it had rewritten part of
`Builds/WebGL_Poki` (`.data` newer than the `.wasm`), so **that folder is a broken mix until the next `BuildPoki`**.
The renders `m1_gun_*` and `m1_street_props` were reframed after the run and not rendered again. The GDD was not
updated (no access, see the top). Nothing committed.

### Session 8 (2026-12-02, M1 chat) — isometric only, walk to a cannon, hold-aim-release, a readable path, easier bots early, 150 health

The owner listed eight issues: the isometric camera should be the default with the others hidden; the cannon fired
on any tap (wanted: hold, aim, release); the landing path did not read or give a sense of aim; the fighter should
walk to a cannon and enter that cannon; movement on the deck jittered; bots too strong at the start (being knocked
out right after landing); bot damage lower, rising a little over time; health up by half. Decisions are in the
session 8 table; code in "Session 8 additions" under "Code layout".

- **Why the deck jittered:** the own fighter was predicted only in `Ground` mode; on the deck it was drawn from
  snapshots 100 ms in the past (15 a second, interpolated), and the input took a round trip to show. The deck runs
  the same `FighterMotor` call on the authority, so `MatchClient` now predicts it too.
- **Why a tap fired:** the cannon fired on any mouse or finger release (a tap is a press and a release); Space and
  Enter fired at once. Now a release fires only after `cannonMinHold` or a drag past `cannonTapPixels`, a press
  that started before the fighter was in the cannon is ignored until let go, and nothing fires on the deck.
- **The path:** the old view sat low behind the barrel and drew 26 glow dots up to 100 m into the sky, so the arc
  left the screen and the far ring was a few pixels. `MatchViews.Aim` draws the flight the rules fly (same
  `FlightPath`), and the framed camera fits all of it (`FollowCamera.FramePose`, also used by the probe). Clouds
  are hidden while aiming (they float at 95–145 m, under the camera). A drag changes the distance in proportion to
  it (fine near, quick far).

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass.
- Headless `M1Probe.Run` twice (0 compile errors in Unity): two 16-bot brawls finish as before (the bots climb into
  their cannons by themselves; first landing 15.8 and 16.1 s; 38 and 58 knockouts; placements 1–16 once each;
  0.1 ms per tick). Lagged net session (120 ms, ±20 ms, 5% loss): **on the deck 79 prediction corrections, mean
  0.010 m, max 0.19 m**; the scripted player walked to its cannon and climbed in at 5.8 s; on foot 0.007 m mean;
  5.2 KB/s. Arcs: 0 of 3,200 through a roof. **Player against 15 bots** (new `PlayerMatches`: a scripted player that
  walks to its cannon, climbs in, fires at the plaza, picks up a gun and shoots the nearest bot in sight, with the
  isometric screen for fair sight), old rules against new on the same four seeds: first knockout after landing
  14.2 s / never / 36.1 s / 183.5 s before, 46.9 s / never / 92.6 s / 172.4 s now; damage taken in the first 30 s
  132 / 0 / 0 / 0 (of 100) before, 47 / 0 / 16 / 42 (of 150) now; first hit after landing 6.6–27 s now (the 5 s
  grace holds). Times knocked out over the whole match are about the same (7 and 7): the ease-in is for the start.
  One seed's player never found a fight either way (it walks in straight lines and can get stuck).
- Renders: `m1_view_cannon` (City Hall Plaza, 269 m, in frame with its name), `m1_view_cannon_far` (440 m),
  `m1_view_cannon_portrait`, `m1_view_deck` (isometric, "[E] ENTER" and the ring round the cannon in reach).

**Not verified:** anything by hand (hold, drag and release with a mouse and a finger, the tap hint, walking into a
cannon, the camera blends deck → cannon → flight, the feel of the isometric camera in a fight), a WebGL build
(none made; `Builds/WebGL_Poki` is still the broken mix from session 7), touch. In the battle royale the zone's
times shift with the deck's length (the deck now ends when the player climbs in); the brawl has no zone. The GDD
was not updated (no access). Nothing committed.

### Session 9 (2026-12-02, M1 chat) — bots come to the players, 24 fighters, landscape phones, one view for all

The owner asked: bots should go for a nearby player after 30 s (the city felt empty), maybe more players; phones
landscape for now; every player and bot to have the same view; thoughts on Fun-Factory's Kadeo as the fighter with
outfits and colours per player; what is left from the GDD and how much of it is done. Decisions are in the session 9
table; code in "Session 9 additions".

- **Kadeo** (`D:\Fun-Factory\Assets\Character\Kadeo`, read only): the owner's own character (Fun-Factory's
  `AGENTS.md`: built by script in Blender from the Sniper hero; the name is a working name until a trademark check).
  Humanoid avatar from the file with Mixamo bone names (52 + `Goggles` + `Wrench` bones), T-pose, 1.74 m, no clips.
  8 skinned meshes (Body, Head, Hair 5.4k, Goggles, Eyes, Brows, Mouth, Wrench), 11.8k triangles, FBX 0.8 MB. URP
  Lit; Body, Head, Goggles and Wrench share one outfit material on one 1024² atlas, so the outfits (Main, Night,
  Summer) are texture swaps; face expressions move the UVs of the Eyes, Brows and Mouth meshes on a 2048² face sheet
  (`CharacterFace.cs`, transparent materials). No WebGL texture overrides. To use him: copy the FBX and textures,
  merge the meshes into one or two renderers (24 fighters × 8 skinned meshes is too many draw calls for phones), paint
  him with our toon shader and outline, recolour per fighter (palette regions of the atlas, or vertex colours like
  `Outfits`), cap the textures for WebGL (face 512–1024, outfit 512), check the scale against `fighterScale` and the
  0.5 m hit radius. Not started; the owner decides.
- **GDD coverage** (claude's estimate, weighted by section): about 50% of the launch scope is in code. Done or
  nearly: the match loop (now a brawl), camera and controls, cannon launch, zone, bots, the net session over the
  Local backend. Missing: cars (0%), 8 of 12 guns, 5 of 6 throwables, crates, supply drops, breakable things,
  ladders, the kill cam and slow-motion finish, hit and emote clips, online play (M2), private rooms, XP, coins,
  cosmetics, missions, rewarded videos, the game's own sounds and music.

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass.
- Headless `M1Probe.Run` (0 compile errors in Unity): two 24-bot brawls finish with 105 and 97 knockouts (first at
  22.9 and 21.6 s, winners on 12 and 10), 0.25 and 0.23 ms per tick (0.1 at 16 fighters); lagged net session with 24
  fighters: deck corrections mean 0.010 m (max 0.19), on foot 0.010 m (max 1.4), **7.8 KB/s** down (5.2 at 16; GDD
  budget 20); arcs 0 of 3,200 through a roof. **Player against bots**, session 8's rules (16, no seekers) against the
  new ones on the same four seeds: share of time on foot after 30 s with someone on the player's screen 26 → 32%,
  20 → 51%, 14 → 25%, 71 → 34%; fighters within 25 m on average 0.49 → 0.80, 0.41 → 1.00, 0.29 → 0.70, 1.01 → 0.66
  (the fourth seed's scripted player had found a crowd before and walks elsewhere now); first hit after landing
  28.7 → 17.1 s, never → never, 26.9 → 12.8 s, 6.6 → 6.6 s; damage in the first 30 s after landing 31 → 132,
  0 → 0, 5 → 38, 42 → 42 (of 150; the early hits come before the seekers start, from the crowd of 24); first
  knockout 53 → 31 s, never, 102 → 46 s, 225 → 76 s after landing.

**Not verified:** anything by hand (the seekers' feel, the turn card, landscape touch on a phone, the camera fit on
a 4:3 or 16:10 window), a WebGL build (none made; `Builds/WebGL_Poki` is still the broken mix from session 7), the
frame rate with 24 fighters. The GDD was not updated (no access). Nothing committed.

Afterwards the owner moved M2 after M3 and M4 (decisions table) and asked for the Kadeo test and a fix for the far
view looking pixelated on the web, both handed to a separate session (session 10) to keep this chat short.

### Session 10 (2026-12-02, started from the session 9 chat) — a crisp far view on the web, Kadeo as the fighter

The owner asked why the far view looked "too much pixelated in web" and whether to limit the view or add fog, and
said "yes try kadeo" (with outfits and colours per fighter); midway, "build a build with whats done". Decisions are
in the session 10 table; code in "Session 10 additions".

- **Why it looked pixelated** (measured with `M1Probe.RunLook -lookStates legacy`, renders in
  `Builds/Previews/look/before_*`): (1) the frame-rate ladder ran every frame, stepped down after any 2 s under
  48 fps and never stepped up; its last rungs turned FXAA off and the render scale down to 0.65, then shadows off, so
  a laptop that dipped (or a tab in the background) ended blurry, blocky and jagged; (2) WebGL builds use the
  "Mobile" Quality level, whose pipeline asset has no soft shadows, so the 2048 shadow map's texels showed as stair
  steps (about 8-10 px teeth at 1080p in the isometric view); (3) the Mini City atlas had no mipmaps; (4) the city
  shader's windows, tiles, grout and grain, the box bevel and the ink outline had no fade once under a pixel (the
  cannon view is about 0.4 m a pixel); (5) the haze reached only the city mesh, so from the cannon view the ground was
  washed out and the buildings were not. The devicePixelRatio caps in the templates (2 desktop, 1.5 phones) were not
  a cause and stay.
- **Answer to the owner's question:** fog or a smaller view would only hide the far city; the fixes above make it
  crisp. Fog is kept as a light aerial haze past the landing spot.
- **Kadeo:** see the asset table and the builder's summary. Eight skinned meshes became one (7,058 vertices, 11,342
  outfit + 456 face triangles, 54 bones, outfit/face/hull submeshes); the hair's colour ramp is painted into a free
  corner of the outfit atlas; the face parts are cut from the 2048 sheet at the resting expression into a 512×256
  texture (alpha clip, no shadows); the region map comes from the UV islands (5 sweater, 4 trouser, 14 skin) and the
  texels' colour families. In the editor preview he first stood in a T-pose: the animator's
  `CullUpdateTransforms` skips a body no camera has seen yet; the probe now checks that once a camera has seen him
  his hand moves (0.61 m; the fat guy 0.75 m), and poses its lineup with `AlwaysAnimate`.

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass.
- `M1Probe.RunLook` before/after (GTX 1650, D3D11 in the editor, 1080p desktop and 1266×585 phone): the iso and
  cannon views at the top rung and the floor, crops `Builds/Previews/look/compare_cannon_floor.png` (the old floor
  against the new one), `compare_cannon_top.png`, `compare_iso_shadows.png` (sent to the owner). Cost: the timings
  (a frame rendered and read back at a time, best of four batches) stay within the run-to-run noise of about 1.5 ms:
  top rung iso 5.7 ms (MSAA 2: 6.7, 2048 shadows: 5.7, hard shadows: 5.3), session 9's top 8.1-8.6 ms; this GPU is
  too fast to separate the costs, and nothing was measured in a browser.
- Headless `M1Probe.Run` (0 compile errors in Unity): the two 24-bot brawls, the player-against-bots runs, the lagged
  net session (deck and foot mean 0.010 m, 7.8 KB/s) and the 3,200 arcs (0 through a roof) give session 9's numbers;
  the Kadeo step builds him and passes the animator check. Renders `m1_kadeo_lineup`, `_close`, `_iso`, `_face`
  (sent to the owner).
- Poki build of the far-view fixes (before Kadeo): `BuildPoki` succeeded, 37.0 MB on disk, 13.9 MB gzip estimate
  (session 5: 13.5); zipped as `Builds/CannonCity_Poki_20261202-1516.zip`; it loads on 127.0.0.1:8775 (served by
  servers left from earlier sessions) to the home screen with the dev line showing `q0/7 desktop`.
- Poki build with Kadeo (after the full probe): `BuildPoki` succeeded, 37.5 MB on disk, 14.3 MB gzip estimate:
  Kadeo adds 0.45 MB to the data file and about 0.36 MB to the download (both bodies ship, so `?body=fat` works).
  It loads on 127.0.0.1:8775 to the home screen with no console errors and `q0/7 desktop` on the dev line. Zipped as
  the newest `Builds/CannonCity_Poki_*.zip`.

**Not verified:** a match in the browser (this session was not open in a window, so the pane ran the page in the
background: the home screen drew once, a match did not run), so neither the far view nor Kadeo were seen in a WebGL
build in play; the frame rate and the cost of MSAA 4 and the 4096 shadow map in a browser or on a phone; the ladder
stepping down and back up in a real browser; Kadeo by hand (moving, shooting, the two-handed hold on his body, the
ragdoll, the parachute); phones. The GDD was not updated (no access). Nothing committed.

### Session 11 (2026-12-02/03, started from the session 10 chat, finished in a second chat) — the flying pennants, the cutaway, fair sight past buildings, weaker bots, Blender pickups, roofs, coins, third person, tutorial, parachute

The owner reported "something is continusly flying around the environment" in session 10's build, sent a screen
recording, then added: enemies still too strong; the med kit and other props "not made properly"; enemies shooting
while hidden behind buildings; and no large buildings between the camera and the player. Decisions are in the
session 11 table; code in "Session 11 additions". The first chat found and fixed the flying things, started the rest
and stopped at the usage limit (with `CameraCut` written and the Blender items modelled in a dry run); a second chat
picked it up from that chat's transcript and finished it.

- **What flew:** the frames of the recording showed thin coloured plates about a metre up, swinging round the city,
  in the cannon pennants' paint. `GreyboxKit.Box` set a part's world position and rotation to the offsets it was
  given, and every caller passes offsets from the parent; so each cannon's pennant (a waving flag) sat near the
  middle of the city and swung as its flag moved. The other callers built their parts while the parent stood at
  the origin (the health bar) or only without the fighter kit (the toy figure, the umbrella), so they did not show it.
- **Cutaway:** the rule lives in the sim (`CameraCut`) so the view and fair sight agree. The view (`MapView.Cutaway`)
  tests each large building against the real camera every frame and fades it in both city shaders (the see-through
  materials, so fighters, pickups and street props never fade); the full building still casts its shadow. At most 8
  buildings fade at once (the shaders' arrays). It was first built as sinking the building to a 2.5 m stub with a
  lid; the owner asked for invisible or 80% transparent instead, so it became a dithered fade (real transparency
  would need every building in a transparent queue, out of the static batches). The owner then saw the skyline
  towers outside the map block the view near the west edge (the isometric camera stands about 33 m south-west of
  the fighter, behind them); they are see-through now and fade too, view only.
- **Bots:** `ShareTurns` runs before the bots think, from what each wanted to do the tick before, so a bot that is
  newly in view gets one tick free (it cannot fire in it: the reaction delay comes first).
- **Roofs (owner, later the same day: "when we cross the roof player does not fall for first 1-2 seconds"):** the
  probe's new `RoofEdges` walked and sprinted off every standable roof in 8 directions (2,216 runs): the fall starts
  0.09 s after the body clears the edge (worst 0.13 s), no ledge grabs, so the rules were right. `KitRoofs` showed
  the cause: a kit building was stretched to its box by its bounds, highest point included, so a penthouse, a
  steeple, a pitched roof's ridge or a skyscraper's upper tower met the box top and the rest of the roof was drawn
  metres below the surface fighters walk on (Apartments_02's top 2 m cover 5 × 5 m of its 10 × 11 m, House_11's
  16 × 5 of 22 × 21, Skyscraper5's 10 × 10 of 19 × 18). Walking off the high part, a fighter walked on air to the
  box edge. Measured main roofs (flat share, raised share): kept Apartments_01 (0.81, 0.04), _04, Block_01 (0.68,
  0.15), Block_02 (0.70, 0.13), the four offices, the three shops, Skyscraper1 (0.91, 0) and 2 (1.00, 0); left out
  Apartments_02 (0.68, 0.25) and _03 (0.61, 0.22), House_11 (0.37, 0.19), Skyscraper3 (0.61, 0.39), 4 (0.56, 0),
  5 (0.26, 0.26) and **the City Hall model (0.58, 0)**: City Hall Plaza's building is now an ordinary flat-roofed
  block (`kitRoofFlat` 0.55 would bring the model back, with fighters floating over its lower parts).
- **Found on the way:** session 10's `MapDresser.CullDetail` set `Camera.layerCullSpherical` every frame, which URP
  does not support, so the web build logged a warning every frame (seen in the browser console: one a frame);
  logging every frame costs frame rate on the web. Fixed (the detail cull still works, measured along the view).

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass.
- Blender, headless (`blender -b`; the Blender MCP did not connect): `make_items.py` built, baked and exported the
  five pickups into `Resources/Props` (MedKit 696 triangles, 0.48 × 0.24 × 0.43 m; Bandage 680, 0.16 × 0.34 × 0.24;
  Grenade 784, 0.18 × 0.16 × 0.23; Vest 820, 0.52 × 0.24 × 0.61; AmmoBox 840, 0.41 × 0.29 × 0.38) and
  `check_items.py` re-imported them: one root each, every mesh a direct child with a known role and AO colours,
  bounding boxes centred, no node transforms. The contact sheet (the first chat's dry run of the same scripts) reads
  well from above.
- Headless `M1Probe.Run`, twice (0 compile errors in Unity, no exceptions): two 24-bot brawls finish as before (105
  and 97 knockouts, placements 1–24 once each, 0.15–0.2 ms per tick); lagged net session as in session 10 (deck and
  foot mean 0.010 / 0.008 m, 8.1 KB/s); 0 of 3,200 arcs through a roof. **Player against bots**, now session 10's
  bots against session 11's on eight seeds: times knocked out 17 → 11 in all, damage taken in the first minute after
  landing 860 → 498 (309 → 195, 0, 160 → 86, 42 → 50, 0, 18 → 0, 331 → 167, 0), damage a minute on foot 864 → 661
  summed (one seed rose, 142 → 176; the scripted player is noisy). **Cutaway** for the standard view: 397 of 900
  street spots have a large building in the way (44%), 0.56 on average, at most 3; `m1_view_cutaway_off` shows a
  glass tower filling the isometric view at the worst spot, `m1_view_cutaway` (then the sinking version) the street
  and the fighter clear. (The first run had waiting bots hang back 3–8 m past their fighting distance; it was
  tightened to 0–4 m before the second.)
- Headless `M1Probe.RunAll` after the roof fix (city kit rebuilt with the roof measures, fighter kit, then `Run`):
  the same match, net, parkour and arc results; roof edges as above; renders `m1_district` and `m1_view_flight`
  show the city dressed with flat roofs and the roof props standing on them. `RunQuick` before the fix gave the
  `KitRoofs` table (walls fill the bounds on every piece: no plinth margin) and listed the five pickups (696–840
  triangles, centred).
- Poki builds: the first (before the console and roof fixes) 37.54 MB on disk, 14.33 MB download estimate, loaded
  in the browser pane with the Poki SDK up and no errors besides URP's usual HDRDebugView line, which is how the
  per-frame `layerCullSpherical` warning was found. The last ones, on 2026-12-03 with everything above plus the
  coins, the phone layout, the third-person camera, the tutorial and the parachute, after a final headless
  `M1Probe.Run` (no exceptions; brawls finish with placements 1–24 once each, 0.11–0.12 ms per tick; landings now
  14.5 s after the launch, was 8.5; net session 0.007 m mean on foot, 7.9 KB/s; roof edges and arcs as before;
  `m1_view_third` rendered): `BuildPoki` (isometric) 37.61 MB on disk, 14.35 MB download estimate,
  `Builds/CannonCity_Poki_20261203-1206.zip`; `BuildPokiThirdPerson` 37.61 MB, 14.35 MB,
  `Builds/CannonCity_Poki_ThirdPerson_20261203-1206.zip` (its data file differs from the isometric build's; the
  settings asset was put back). Neither was loaded in a browser (the session was not open in a window).
  `Builds/WebGL_Poki_Isometric` is an older folder from 2026-12-02 18:04, not made here.

**Not verified:** a match in a browser (the fade going and coming back, how the dither reads at 1080p and on a
phone screen, the pickup models from the
game's camera, the thrown grenade, nothing left flying), the shaders' extra loop on a phone, how waiting bots look,
and the fighter in the cutaway render stands in a T-pose (the probe does not animate it). The GDD was not updated
(no access). Nothing committed.

### Session 12 (2026-12-03) — interstitials after the training and after every match

The owner asked whether an interstitial runs after the tutorial (it did not: PLAY FOR REAL skipped the break on
purpose), then asked for one there and "after every level too". Decision in the session 12 table.

- **Why no break came even after the first real match:** `WebPortalBridge.CommercialBreak` (from Ricochet Rush)
  dropped the first request of every session to keep ads away from the first match, but the game never asks before
  the first match (home PLAY asks for nothing), so it dropped the break after the first real match instead; the
  earliest ad was before the third match. Now it refuses breaks only until `NotifyGameplayStart` has run once.
- Code: `CannonSettings.tutorialBreak`; `RushHud.PlayAgain` skips the break after the training only when that is
  off; `WebPortalBridge._playedOnce` replaces `_firstBreakSkipped`.

- `.claude/launch.json` got `cannon-poki-third` (serves `Builds/WebGL_Poki_ThirdPerson` on 127.0.0.1:8778).
- Then the owner: "when UI popups appear, on desktop mouse should be unlocked again". The lock was released at the
  match's end, but the crosshair stayed up on the end card (the fighter is still on foot), hiding the pointer, and
  the third-person camera kept turning with the mouse. Now `RushHud.UpdateCrosshair` hides it once `runner.Over`
  and `MatchRunner` sets `PlayerControls.LookOff` from `Over`. In the browser pane pointer lock is refused
  ("The root document of this element is not valid for pointer lock", one error a click): the pane's limit, not the
  game's; check the lock in a normal browser.

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass.
- `BuildPoki` (4.2 min, the Emscripten link reused from the last build) and `BuildPokiThirdPerson` (12 s: the
  `.wasm` is byte for byte the isometric one's, only the data file differs), both 37.61 MB on disk, 14.35 MB
  download estimate, 0 errors, free memory about 1.9 GB during the run; zipped as
  `Builds/CannonCity_Poki_20261203-1222.zip` and `Builds/CannonCity_Poki_ThirdPerson_20261203-1222.zip` (14.4 MB
  each). The settings asset was put back (no `view`, no `tutorialBreak`: code defaults). Four "disk I/O error"
  lines were printed to the console by the Unity runs, not in their logs; both builds succeeded.
- The isometric build on 127.0.0.1:8775 in the browser pane (`?tutorial=1`), played by the owner: the training's
  steps, `tutorial_done`, then on PLAY FOR REAL `GameplayStop`, "Commercial break requested (Poki)", Poki's
  local SDK in house-ad mode, "Ad started: Game paused & muted", "Commercial break finished", and match 1 started
  (24 fighters, the deck). No new console errors (URP's CoreCopy/HDRDebugView lines as always).

- The third-person build on 127.0.0.1:8778 loaded in the pane (camera behind the shoulder, crosshair in the
  middle); the owner played the training there and closed the tab.
- After the mouse fix: compile checks pass; `BuildPoki` (3.9 min) and `BuildPokiThirdPerson` (12 s) again, 0
  errors, 37.61 MB on disk, 14.35 MB download estimate, the `.wasm` changed and is the same in both; zipped as
  `Builds/CannonCity_Poki_20261203-1235.zip` and `Builds/CannonCity_Poki_ThirdPerson_20261203-1235.zip` (the 12:22
  zips are the builds before the fix).

**Not verified:** the break on PLAY AGAIN after a real match (same code path, not reached in the pane), the mouse
fix in a browser (the end card's pointer, the camera holding still, the lock coming back on the next landing; the
pane cannot lock the pointer at all), Poki's pacing of real ads. Nothing committed.

### Session 13 (2026-12-04) — third-person locomotion like Fortnite; M1's missing list: ladders, kill cam, landing dots, flinches

The owner asked for "proper locomotion movement" in the third-person build and to start the next remaining section.
Asked which, they chose the Fortnite-style shooter locomotion (an answer first recorded as free running was
corrected by the owner mid-turn: "i chose the one like in fortnite") and "Missing from M1". Decisions are in the
session 13 table; code in "Session 13 additions".

- **What was improper in third person:** the fighter always faced the camera (right for a shooter), but a sprint
  sideways or backwards played Invector's forward sprint while the body faced the camera (a slide), backwards ran
  as fast as forwards on a walk-back clip played 1.6×, and a standing fighter spun on the spot with the mouse, feet
  sliding. Now: the sprint is drawn along the run (every build: it also fixes the slide during the aim hold after a
  shot), no sprint backwards in third person, a backpedal at 0.75 of the speed (third-person builds only, a rule
  shared by the authority and the prediction), and the feet stay planted until the aim is 50° away, then step round
  on Invector's `Turn_90_L/R` clips (root motion off, so the view turns the body at the clip's pace).
- **Fair sight is unchanged:** the fighter's yaw still follows the camera (only the drawn body turns for a sprint),
  so the standard view and the rest eye that fair sight uses still sit where the player's camera is. Free running
  would have needed the camera's heading in every input.
- **Ladders:** placed by their own seeded pass after the city is built, so loot spots, props and the nav grid are
  unchanged; they live in `MapCollision` so the motor (and the predicting client) climbs them with the state it
  already sends (`wall` is the ladder's wall, `ledge` the roof). The pull-up at the top is the ledge's, and its
  animator state is already Invector's ladder top exit.

**Verified:**
- `compile_check.py` (editor): pass, after each part.
- Headless `M1Probe.RunFighter` (the fighter kit rebuilt: every clip found, the turn and ladder states; the ladder
  climb clip rises 0.55 m/s): two 24-bot brawls finish (94 and 100 knockouts, placements 1–24 once each, 0.13–0.14
  ms per tick); lagged net session on protocol 7 (deck 0.010 m mean correction, on foot 0.007 m, 14.2 snapshots/s,
  8.2 KB/s, was 7.9–8.1); 0 of 3,200 arcs through a roof; roof edges as before. **Ladders:** 40 placed, all 40
  climbed from 2 m out onto their roofs by the motor (slowest 5.9 s at 2.6 m/s); ladder 0 (6.6 m) down from halfway
  to the street in 1.3 s, jump lets go. **Third person:** 5.50 m/s forwards and sideways, 4.13 backwards.
- Headless `M1Probe.RunQuick` after slowing the climb to 2 m/s: 40 of 40 climbed (slowest 7.4 s), down in 1.7 s.
  Renders `m1_view_ladder` (a fighter in the climb pose on a kit house's ladder) and `m1_view_ladder_top` (the
  ladder past the house's sloped green eave to its flat roof; another ladder in the background).

### Session 14 (2026-12-05) — the rest of "Missing from M1": ladders from the roof, bots on ladders, emotes and the victory dance, slow motion, get-ups, own shots

The owner: "Move forward with remaining tasks of the mds". Done: everything left on item 3 of the Next list except a
real replay. Decisions are in the session 14 table; code in "Session 14 additions".

- **Slow motion without a replay:** the client keeps about 4 s of snapshots (64) and draws the others from a clock
  of its own (`RenderTick`), which a slow motion holds back and then runs fast to catch up; the bullets, the
  fighters' animators and the ragdolls follow its pace (`ViewRate`). Lag compensation uses the live clock
  (`LiveRenderTick`), so nothing the rules see changes. A real replay (rewinding to before the knockout) would need
  the views to be rebuilt from older snapshots; not done.
- **Unity's physics is now stepped by hand** (`SimulationMode.Script`, `MatchRunner.StepRagdolls`): only the ragdolls
  use it, and stepping it lets them slow down. Anything added later that needs Unity physics must remember this.
- **Ladders from the roof** use the existing `ledge`/`wall` state and the ladder's new `roof` spot; going over the
  edge is the pull-up backwards in the rules and in the view (Invector's top exit, driven by a time parameter).
  Walking off a roof at a ladder's top now climbs down instead of dropping (the roof-edge probe saw `LadderTop`).
- **Bots get onto ladders with Use** (they have no parkour, so the walk-into-the-wall rule never fires for them); a
  bot heading for something up on a roof with a ladder goes by it.
- **Probe:** the first full run died at the preview renders, out of memory (error 1455, "not enough memory
  resources"; the kung fu project's editor and two import workers held about 3.5 GB, 1.7 GB was free) and lost the
  report, which was written only at the end. Every step now saves the report; `RunSim` skips the city renders.

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass.
- Headless `M1Probe.RunFighter` (died at the previews, see above, after rebuilding the fighter kit: every clip found,
  the new states saved), then `M1Probe.Run` once the other editor had closed (6.6 GB free), exit 0, 0 compile errors:
  two 24-bot brawls finish (102 and 99 knockouts, placements 1–24 once each, 0.10–0.12 ms per tick); bots got onto
  ladders (5 and 2 bots, 7 and 2 climbs over a top onto a roof); 17 and 16 dances; the second match's winner danced
  the victory dance, the first's did not (in flight at the whistle: fixed after, the winner now starts it on
  landing; `M1Probe.RunMoves` re-ran that match: its winner danced, 18 dances, the same ladder climbs). Player
  against bots: as noisy as before (the bots' random numbers shifted with the deck dances). Lagged
  net session (protocol 8): 14.2 snapshots/s, 7.6 KB/s, on foot 0.007 m mean correction; on the deck 0.023 m mean,
  max 0.87 m (session 13: 0.010 / 0.19), most likely a bot's shove landing on the scripted player this time (nothing
  in the deck's movement changed; not checked). **Slow motion** (1.2 s at 0.3): the drawn world ran at 0.30, fell
  0.71 s behind and had caught up 1.70 s after it began. **Ladders:** 40 of 40 climbed from the street (slowest
  7.4 s), 40 of 40 down from their roofs by walking over the edge (slowest 7.3 s), 40 of 40 up with Use and no
  parkour (as bots); 0 of 3,200 arcs through a roof; roof edges as before. **Moves** (`m1_moves_lineup`, Kadeo frozen
  part way through each state): the three dances stand (hips about 1 m) and face within 18° of the fighter's facing
  (the victory dance drops low later on, hips 0.38 m: it has a spin and a drop); the get-ups start lying flat (hips
  0.14 m from the back, 0.19 m from the front) and face within 15°; the climb-down is the pull-up's mid pose.
  `RunMoves` rendered the lineup again facing the camera (the first render caught the bodies before their turn had
  settled and showed their backs).

**Not verified:** anything by hand: no WebGL build was made (the kung fu editor was open again with about 2 GB free,
too little for the IL2CPP link), so none of this was seen in a browser: the slow motion's look and its catch-up, the
ragdoll in it, the victory camera, the dances in the city and the DANCE button on a phone, the climb-down at a real
roof edge, the tip in the air and the get-up after a grenade, and the own shots ahead of the authority (no probe
covers `PredictShot`: it needs the fighters' views; try `?lag=150` and watch for a doubled flash or a missing one).
Nothing committed.

### Session 15 (2026-12-05, started from the session 14 chat, beside session 16) — Map 1's layout pass: three lanes, cover every 8–10 m, sightline breakers, landmarks, climbables

Item 4 of the Next list ("Map and art"), done as a layout pass in `MapLayout` (the owner's session 4 rule: shooter
level design for inspiration, nothing copied). Decisions are in the session 15 table; code in "Session 15 additions".
Session 16 (loading in pieces) worked in the same folder at the same time; the two split the files (session 15 kept
out of `MapDresser`, `PropKit`, `CityKit`, `CannonBatchBuild`, the packages and Addressables) and took turns with Unity.

- **How it was judged:** `LayoutMeasure` puts numbers on the five rules for any layout. Lanes: the separate openings
  on a block's building line that lead through to the far side without the sidewalks along the way, counted at both
  ends; a wall is anything 2 m tall or more (lower cover is not). Cover: the distance from every open street-level
  spot (2 m grid) to the nearest piece of hard or soft cover 0.8–4.5 m tall, and the gaps between pieces along every
  street. Sightlines: eight rays at eye height (1.5 m) from every 4 m, and along the streets. Climbing: props 0.9–2.7 m
  tall to stand on, and the roofs a chain of them leads up to (each top within `hangReach` of the last). Landmarks:
  the places' landmarks and the statues and fountains.
- **Iterated offline:** a harness in the scratchpad (not in the repo) compiled `MapLayout`, `MapCollision`, `NavGrid`,
  `MatchRandom` and `LayoutMeasure` with small stand-ins for Unity's vector maths and ran them under Unity's bundled
  dotnet, so each change to the layout was measured in seconds. The first version had three lanes only where a side
  lot was split (an open yard merged with both alleys: hence the garden walls) and 58% of the sightlines along the
  streets over 60 m; the thin gaps between the junction statue, the trucks and the parked cars, the kerb strip and the
  sidewalks were the open bands, closed by a wider statue, wider trucks a little further out, hot dog carts at the
  kerb and the corner newsstands.
- **The numbers, session 14's city against session 15's** (the offline harness, the same code the probe runs):

  | | before | after |
  | --- | --- | --- |
  | ordinary blocks with three lanes both ways | 0 of 17 (mean 1.1 N-S, 2.3 E-W) | 17 of 17 (3.0, 3.0) |
  | buildings (12 m or taller) / props | 139 (116) / 288 | 196 (92) / 1,448 |
  | open ground within 5 m of cover (streets, blocks) | 14% (8%, 23%) | 57% (60%, 54%) |
  | distance to cover, mean / 90% | 13.7 / 20.0 m | 5.1 / 9.1 m |
  | gaps between cover along the streets, mean / 90% / longest | 37 / 70 / 90 m | 5 / 10 / 23 m |
  | sightlines, mean / median / 90%; over 60 m | 72 / 29 / 227 m; 31% | 32 / 20 / 77 m; 16% |
  | along the streets, mean / 90%; over 60 m | 219 / 400 m; 86% | 56 / 110 m; 34% |
  | low props to climb; open ground within 15 m of one | 192; 42% | 987; 95% |
  | roofs reached by climbing props (no ladder) | 3 | 27 |
  | landmarks / monuments; open ground within 30 m of one | 0 / 5; 4% | 8 / 49; 63% |
  | loot spots (street-level ones inside a prop) | 213 (4) | 239 (0) |
  | nav grid open; street loot reachable from the plaza | 74%; 203 of 203 | 73%; 229 of 229 |

  The long sightlines left along the streets run down the parked-car strip by the kerbs (cars are 1.5 m, at eye
  height), beyond the bots' 36 m `botSightRange`. 40 roof ladders place on both maps; the training finds the same
  street, clear, on both ((−45, −209) heading north).

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass, after session 16's import
  brought in the Addressables assemblies. (Before that import, the check ran on a scratch copy with stand-ins for
  session 16's `ArtStream.cs` and `StreamSetup.cs`, outside the repo; their files were never touched.)
- Headless `LayoutProbe.Run` (after session 16's run had freed the lock, 4.5 GB free), exit 0, 0 compile errors.
  Its Layout step gives the same numbers as the harness (the table above; session 16's `M1Probe.RunQuick` printed
  them too). On the new map: 196 buildings, 1,448 props, 1,678 solids, 239 loot spots; nav 73% open; a path corner to
  corner (17 waypoints, 7 ms); 229 of 229 street-level loot spots reachable from the plaza; the training's 20 m run
  clear at (−45, −209); parkour (the container climb in 1.43 s, a 6.3 m wall run); 40 of 40 ladders climbed from the
  street, 40 of 40 down from their roofs, 40 of 40 up with Use as bots do; 3,126 runs off roofs all dropping within
  0.13 s; **0 of 3,200 cannon arcs through a roof** (highest apex 45 m). A 24-bot brawl (seed c0ffee12) finishes:
  placements 1–24 once each, **84 knockouts (session 14: 102 on the same seed)**, first at 29.7 s, 2 bots up ladders,
  17 dances, the winner's victory dance, 0.127 ms per tick (session 14: 0.10–0.12). The dressing: 2,278 kit pieces
  (was 1,402), 2,926 boxes in 55 renderers (was 2,118 in 41). Session 16's RunQuick on the new map: the cutaway fades
  a large building at 341 of 900 street spots (38%, session 11: 44%), at most 2 at once.
- Renders in `Builds/Previews` (each also `_before`): `m1_map_top` (now without the clouds), `m1_district`,
  `m1_layout_block` (block (1, 1) from the south-west), `m1_layout_iso` (its courtyard in the isometric view),
  `m1_layout_street` (a street beside City Hall Plaza in the isometric view: a garbage truck in the lane, a hot dog
  cart at the kerb, the market's gate arch, the cutaway). The statues were re-drawn as a figure with a raised arm
  after the first renders (they were a block on a plinth) and rendered again.

**Not verified:** anything by hand: no WebGL build, nothing seen in a browser; the phone frame rate with five times
the props; how the busier streets and the box-art pieces read in a fight; bots against a player in the new city (only
the bot match ran; it had fewer knockouts, so watch the pace: cover and shorter sightlines mean fewer fights).
Nothing committed.

### Session 16 (2026-12-05, started from the session 14 chat, beside session 15) — loading in pieces: the dressed city streams after the first download

Item 0b of the Next list: the heavy art streams in through Unity Addressables after the game starts, with the
catalog and bundles next to the web build, so the first download stays small, with a lighter tier for phones. The
owner chose the recommended answer to all four questions asked (which props stream, when a city that lands
mid-match swaps in, the phone tier, the home screen's pop-in); decisions in the session 16 table, code in "Session 16
additions". Session 15 (the layout pass) worked in the same folder at the same time; the two kept to their own
files and took turns with Unity batch runs (this session's import and probe first, then session 15's probe, then
this session's build).

- **What the first download held:** the session 14 Poki build was 14.39 MB to download (gzip estimate): the wasm
  8.29 MB, the data file 5.97 MB, the scripts 0.10 MB. Of the data file's assets, the city kit (Mini City and the
  towers) was about 44% and the art pack's effects about 28% (by the build report's uncompressed sizes); there were
  no sound files (all synthesised).
- **How the swap works:** `MapView` builds its base (ground, lines, ladders, harbour, edge walls, colliders,
  cannons) once, and the buildings and props as stand-ins in a mesh of their own; when the kit is here
  (`CityKit.Arrive`, from `ArtStream`), `Dress()` runs the same `MapDresser` calls in the same order as before (the
  dressing is the same, piece for piece), rebuilds the stand-ins for what the dresser has no art for and drops the
  blockout. The runner calls it at a quiet moment.
- **The phone kit:** a copy of the city kit without the skyscraper pack and the art pack's effects; Mini City's
  pieces share one toon material, so it carries 1 of the full kit's 27.

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass, after the import below
  brought in the Addressables assemblies (before it, everything but the Addressables code passed; session 15 also
  checked both sessions' code together).
- Headless `StreamSetup.Rebuild` (4.5 GB free, after the kung fu project's Android build and its 4.7 GB Gradle
  daemon were gone), exit 0: Addressables 2.9.1 resolved and imported, both kits built (the full kit: 17 buildings,
  5 towers, 5 Blender props, effects ok; the lite kit: no towers, 1 of 27 toon materials, no effects), the groups
  set up, the bundles built in 20 s. Bundles (Poki, uncompressed): `city` 19.28 MB on disk, 2.28 MB gzip estimate;
  `citylite` 11.43 MB, 1.35 MB; the built-in assets bundle 0.05 MB; the catalog a few KB.
- Headless `M1Probe.RunQuick`, exit 0, no exceptions. Streaming step (on session 15's map): dressed at once, 2,278
  kit pieces, 2,926 boxes in 55 renderers, 405 ms; built before the kit lands, the blockout (7,135 boxes in 71
  renderers) in 122 ms; then `Dress()` in **291 ms**, 2,278 pieces, the same as dressed at once, the blockout gone, a
  second `Dress` refused; the lite kit dresses 2,278 pieces with no skyscraper-pack piece and no effects; the 11
  gameplay props load from the first download and the 5 city props from the kit. The renders (`m1_district`,
  `m1_view_flight` and the rest) show the dressed city as before, water towers and power lines included.
- `BuildPoki` (DiskSize, 4.5 min, 0 errors; the content built with the player): the catalog and bundles in
  `Builds/WebGL_Poki/StreamingAssets/aa` (30.77 MB on disk, the build 67.6 MB on disk with both cities).
  `build_sizes.py`: **first download 13.07 MB (was 14.39)**: the data file 4.26 MB (was 5.97; its assets 9.3 MB
  uncompressed in the build report, were 31.1), the wasm 8.68 MB (was 8.29: Addressables, the ResourceManager and the
  AssetBundle modules add about 0.4 MB), the scripts 0.11 MB; then a desktop streams **2.32 MB** and a phone
  **1.39 MB**.
- That build on 127.0.0.1:8775 in the browser pane (an old `cannon-poki` server still serving the folder; the pane
  was hidden, so no screenshot, and its frames stopped until they were driven from a timer for the test): the page
  fetched `settings.json`, the catalog and the **desktop** city bundle only, then `[ArtStream] CityKit (Full) landed`,
  `art_streamed`, and `[MatchRunner] City dressed: 2278 pieces in 301 ms` on the home screen. With `?art=lite`: the
  **citylite** bundle only, `CityKitLite (Lite) landed: 17 buildings, 0 towers, 5 Blender props`, dressed in 221 ms,
  the shared bundles served from the browser cache. With `?tutorial=1&artdelay=8`: the training started at 2.0 s,
  the kit landed at 8.3 s and the city was **not** dressed in the 12 s that followed while the player stood on foot.
  No console errors but URP's usual CoreCopy/HDRDebugView lines.

**Not verified:** the dressed city seen in a browser (the pane was hidden: only the console and network were read);
the end of a match dressing a waiting city (the training could not be finished in the pane); a real connection's
download times (the local server and a throttled pane: the 15.9 s and 36.2 s it reported are the pane's frames, not
the network); phones (the light tier picks the lite kit there; only forced with `?art=lite` on a desktop); Poki's
upload and CDN serving the `StreamingAssets` folder; the CrazyGames, YouTube, web and third-person builds (not
rebuilt: `Builds/WebGL_Poki_ThirdPerson` is still session 13's). Not committed by this session (the owner's `c740d50`
took this session's files as they were at 02:24; everything after is uncommitted).

### Session 17 (2026-12-07) — art for session 15's pieces, bots down ladders, the UI kit, the third-person build only

The owner asked what was left, then: "start with point 1 and point 2, except build only after these 2 including art
is finalized"; mid-build: "no need to build for all platforms ... for now just build for poki 3rd person".
Decisions are in the session 17 table; code in "Session 17 additions".

- **Point 1** (the M1 gate) is a playtest only the owner can do; this session checked what a probe and the browser
  pane can (below). **Point 2:** the art, the UI kit, the deck correction, bots down ladders and the TMP warnings
  are done; the first download was measured and left alone; the GDD is still refused (docs `read`: "not shared with
  you").
- **The models** were made by a helper agent in headless Blender (about 15 minutes): 13 pieces, 90–2,800 triangles
  (the crane 2,552), every one the size of its box to 0.000 m, AO baked over a ground plane. Contact sheets
  `Builds/Previews/m1_street_art.png` and `_landmarks.png`.
- **Memory:** the kung fu editor and other apps left 0.8–1.1 GB free; the Unity steps waited until the owner freed
  memory (1.8–3.7 GB free during them).

**Verified:**
- `compile_check.py` (editor): pass, after each part.
- Headless `UiKitBuilder.Build` (font ok, pills ok), `StreamSetup.Rebuild` (full kit 18 Blender props; lite kit as
  before; bundles in 19 s).
- Headless `M1Probe.Run`, exit 0, no exceptions. The 13 props import at their boxes' sizes with their roles (the
  crane's `Jib` empty at x +22 in Unity: Blender's -x is Unity's +x, which `DressLandmark` handles). Streaming: dressed
  at once 2,614 pieces, 2,036 boxes in 55 renderers (session 16: 2,278 pieces, 2,926 boxes), 492 ms; dressed after
  the kit lands in 548 ms (was 291). Two 24-bot brawls: 91 and 90 knockouts (session 14: 102 and 99 on the same
  seeds; the session 15 city), placements 1–24 once each, 0.13 ms per tick; bots up ladders 5 and 1 times, **down 4
  and 1**; 23 and 20 dances. Net session: on the deck 72 corrections, mean 0.023 m, max 0.868 m, **the bots shoved
  the scripted player twice and the largest correction came within 1 s of a shove**; on foot 0.008 m mean; 8.0 KB/s;
  slow motion as before. 40 of 40 ladders both ways; 0 of 3,200 arcs through a roof. Renders: `m1_view_flight` (the
  clock tower on City Hall, the crane over the site, the junction islands and statues, the gate arches, the
  billboard), `m1_district` (a shelter, a gate arch, a statue).
- Headless `LayoutProbe.Run`, exit 0: `m1_layout_iso` (a courtyard statue on its island, a low wall),
  `m1_layout_street`.
- `BuildPokiThirdPerson` (after clearing the WebGL build cache, see the conventions): 5.1 min, 0 errors. First
  download **13.66 MB** (was 13.07: the UI kit's sprites and font), then a desktop streams 2.48 MB, a phone 1.54 MB
  (were 2.32 and 1.39: the new pieces). Zipped as `Builds/CannonCity_Poki_ThirdPerson_20261207-1200.zip` (17.8 MB).
- That build on 127.0.0.1:8778 in the browser pane (hidden, so frames were driven from a timer:
  `window.requestAnimationFrame` and `unityInstance.Module.requestAnimationFrame` replaced by a 16 ms timeout, then
  `pauseMainLoop()`/`resumeMainLoop()`): `session_start` portal Poki, `art_streamed` tier Full, the home screen over
  the dressed city with the UI kit's pills; a match (PLAY through `SendMessage('Match','Play')`): the deck behind
  Kadeo in third person, then on a roof across from City Hall with the clock tower on it, the kill feed, the HUD's
  slots. No exceptions in 20 s of play (the page's console hooked; the pane's console capture showed nothing).
- The first two third-person builds of this session shipped CrazyGames code (a stopped CrazyGames build's cache),
  found in the browser and rebuilt clean; the isometric Poki, CrazyGames and YouTube builds were not made (owner).

**Not verified:** anything by hand (the pane cannot hold keys or the mouse): the new pieces in a fight, the UI kit's
popups and results card, bots climbing down near a player, phones. Nothing committed.

### Session 18 (2026-12-07) — M3 starts: seven guns, smoke and sticky throwables

The owner closed M1 (gate unplayed) and asked to continue last session's M3 plan. Phases A and B are in code;
destruction and cars stay a backlog for their own sessions (the plan file has their research). Decisions in the
session 18 table, code in "Session 18 additions".

**Verified:**
- `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass.
- Headless Blender: `make_items.py -- Smoke Sticky` built, baked AO and exported both into `Resources/Props`;
  `check_items.py`: CHECK OK (one root each, meshes direct children with known roles and AO colours, centred, no
  node transforms); contact sheet `Builds/Previews/items_blender_m3.png` (a grey-blue canister with a yellow band,
  vent cap, lever and ring; a red dome on a metal rim over lime goo with a light on top).

**Not verified:** nothing in Unity ran: about 1 GB of memory was free (session 14's probe died at 1.7 GB), so the
fighter kit was **not rebuilt** (the seven gun models are not in `FighterKit.asset` yet: until it is, those guns draw
no model in the hands) and `M1Probe` did not run. Next: with 3+ GB free and no editor on this project, run
`Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod CannonCity.EditorTools.M1Probe.RunFighter
-logFile Logs/m1_probe.log` (the kit, then the probe; its Content step must say every gun and throwable complete),
then the Poki third-person build. Loot rows were added, so the probe's seeded numbers will differ from session 17's.
No WebGL build, nothing played. Nothing committed.

**Narrow gaps (later the same day):** measured offline (a .NET harness in the scratchpad compiling `MapLayout`,
`MapCollision`, `NavGrid` and `MatchRandom` against Unity's CoreModule with a stub settings class, run under Unity's
dotnet): every pair of street-level blocking solids with a gap 0.12–1.05 m wide, not filled by a third solid, where
`Blocked` says a fighter cannot stand in the middle: 42 before, **0 after** `CloseNarrowGaps` (89 props slid, 0
opened, 0 left; the map still builds in under 0.5 s). `MapCollision.Replace`; `MapLayout.NarrowGaps` in
`M1Probe.MapStats`. Compile check passes. Not checked: places where a model is narrower than its collision box (a
bus shelter's open side is a solid box: you cannot step under its roof; a courtyard statue's box is a little wider
than the figure); those need the dressed city in Unity. The layout moved, so the probe's seeded numbers shift again.

**Unity run (later the same day, after the owner freed memory):** headless `M1Probe.RunFighter`, exit 0, 0 compile
errors. The fighter kit rebuilt: **11 guns**, every clip found. Content: **every gun and throwable complete** (stats,
item round trip, model or Blender art, all in the loot of seeds 1-4). Map: 89 narrow gaps closed, 0 left. Two
24-bot brawls finish (83 and 98 knockouts, placements 1-24 once each, 0.16-0.17 ms per tick; one 14 ms worst tick in
the first); the new guns knock out (Minigun 17, Double Barrel 8 and 17, M16 8 and 15, Tec-9, Desert Eagle,
Dragunov; no M79 knockout in either); throwable pickups Grenade 32/31, Smoke 9/15, Sticky 4/1, smoke clouds 6 and 5.
Net session: on foot 0.007 m mean correction, 8.4 KB/s; deck as session 17. 0 of 3,200 arcs through a roof.

**Popups and texts:** `RushHud.Popups.cs` (see the decisions table); `MatchRunner.MyVictim`/`MyKnockoutGun`/
`MyKnockoutCount`; `RushHud.Match` builds and updates it, its end banners trimmed. Compile checks (editor, webgl)
pass.

**Cannons (owner's next requests):** `CannonSettings` `respawnOnDeck`, `respawnDeckSeconds`, `cannonFixedDirections`,
`cannonLaneAngle`, `cannonFanWidth`; `Fighter.deckUntil`; `MatchSim.CannonHeading`/`CannonLane`, `Respawn` onto the
deck, `Seat` starting the respawn's fire clock, the deck's time-out seat, the lane at the launch and in the cannon's
yaw; `BotBrain` (`_landing`, `LaneCannon`, quick boarding mid-match, the plan reset on a deck respawn);
`PlayerControls.CannonControls` aims along the lane; `MatchViews.FreeCannons`; `MatchRunner` (`DeckUntil`,
`TakenCannons`, `CannonGoesTo`, `CannonFiresAt` from the own Boarded event mid-match); HUD deck and knocked-out lines;
`M1Probe.BotMatch` counts boards mid-match and the time on the deck. Compile checks pass.

**Verified (cannons):** headless `M1Probe.RunSim`, exit 0, 0 compile errors: content complete; two 24-bot brawls finish
(86 and 79 knockouts, was 83 and 98: about 7 s a life now goes on the walk back; placements 1-24 once each); **83 and 77
climbs into a cannon mid-match, 6.8 and 7.0 s on the deck on average** (nobody stuck); the scripted player walks back
and climbs in too. Net session: on foot 0.008 m mean correction, 8.0 KB/s; on the deck the mean reads 1.6 m and the max
165.6 m because the scripted player's respawn (the city to the deck) counts as one correction: the client snaps past
3 m, as on any teleport. Ladders 40 of 40 both ways. `BuildPokiThirdPerson`: success, first download 13.90 MB, then
2.48 MB desktop / 1.54 MB phone; zipped as `Builds/CannonCity_Poki_ThirdPerson_20261207-1355.zip` (18.0 MB), with
the side-placed HUD text and the cannon changes. **Not verified:** any of it seen in a browser (the pane gets no
frames while hidden) or played: the markers, the lanes in the cannon view, the deck prompt naming the place, the
popups and the side column.

### Session 19 (2026-12-07) — breakable cars and a skateboard instead of driving

The owner: "instead of making cars driveables, lets just make them destroyable and add a skateboard or cycle type
vehicle that user can equip or dequip using a button and for traveling". Decisions in the session 19 table, code in
"Session 19 additions". Claude's calls: a skateboard rather than a cycle (no riding clips for a cycle), every fighter
carries one, the wreck keeps the car's collision, firing gets a rider off.

- **Cars** live in the rules (`MatchSim.Cars.cs`): the bullet's stopping solid (`Bullet.wallSolid`, hitscan's
  `endSolid`) and blasts (`BlastCars`) find the car; a burning car's own timer, or 0 health, blows it up through
  `Explode` with the car as its middle (`ownSolid`), which sets off the next cars. The view swaps the dressed model for a
  scorched copy (static-batched pieces can be switched off one by one) and draws smoke and fire with `CartoonFx`.
- **The board** is in `FighterMotor` (a motion bit, like the parkour), so prediction needs nothing new; the snapshot
  flags were full (16 bits), so they became a varint (protocol 10). The rider is drawn on Invector's idle with the legs
  still, side-on, the torso and head turned to the travel by `FighterIK`.
- **The model:** a helper agent built `Skateboard` with the item pipeline (headless Blender 4.5, `make_items.py`), CHECK
  OK, 1,508 triangles, 0.25 × 0.81 × 0.15 m, wheels 0.0765 m under its middle (`FighterView.BoardWheels`).

**Verified:** `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass. The Blender
skateboard's check and contact sheet (`Builds/Previews/items_blender_skateboard.png`: both tails up, four wheels on the
ground, a flame under the deck).

**Not verified:** nothing ran in Unity: about 1.1 GB was free with the kung fu editor open (session 14's probe died at
1.7 GB), so `Skateboard.fbx` has no .meta yet, the probe's new steps never ran and no build was made. The riding pose,
the wrecks and the fire are unseen; the bots' riding (overshooting corners at 10 m/s on the A* paths) and car avoidance
are unmeasured. Nothing committed.

### Session 20 (2026-12-07/08, owner away) — M3 finished, M4 (levels, missions, locker), committed and pushed

The owner asked to finish M3, go on with M4, commit and push everything, and not wait for answers. Decisions in the
session 20 table.

- **M3's handoff (0i):** `NetProtocol.Version` 11 with its line; `M1Probe` knows Bazooka, Impulse, FireBomb and Flash
  (props and the Content step, prop name by kind) and counts breaks, fires and flashes in the bot matches;
  `MapDresser` dresses trucks and police cars with the Blender models and their wrecks the same (`CarArt.prop`,
  `PlaceProp`/`FitProp` take a parent); `PropKind.Sandbags`, `MapLayout.PoliceColour`, the checkpoint in
  `ShooterSegment`, its box art in `MapView.PropView`, `LayoutMeasure` counts sandbags as cover; the SWAP FOR prompt.
- **M4:** `Game/Match/Profile.cs` (`MatchStats`, `MatchReward`, `Profile`: XP, `LevelOf`, `XpToNext`, `Missions`,
  `Finish`, `Owns`/`Wear`/`Buy`/`CannotBuy`/`WornLook`), `Coins.Spend`, settings `MissionKind`, `MissionStats`,
  `OutfitStats`, "Progression" fields, `missions`, `outfits`; `MatchRunner` (`Stats`, `Reward`, `CountStats`,
  `SkateMetres`, `Profile.Finish` in `EndForMe`, event `progress`, the worn outfit on the own view);
  `FighterView.Create(..., ownColours)`/`OwnColours`; `UI/RushHud.Meta.cs` (badge, panels, `ProgressLine`).
- **Committed and pushed:** `6eff116` (sessions 17-19 and M3's finish) to `origin/claude/m1-stream-layout` (23 LFS
  objects), then M4. `main` was not touched.

**Verified:** `compile_check.py` (editor) and `compile_check.py webgl` (every portal define): pass, after M3's finish
and after M4.

**Not verified:** nothing in Unity when this was written: the kung fu project's editor was running a player build
(2.8 GB) with about 0.5 GB free (1.7 GB of commit), less than session 14's probe died at. A background job waiting for
memory was stopped by the owner before it started anything ("dont build for now"). **Still to run, when the owner
says:** `StreamSetup.Rebuild` (the truck, police car and sandbags into the city kits), `M1Probe.RunFighter` (the
fighter kit with the bazooka, then the probe) and `BuildPokiThirdPerson` with its zip. The new FBX files (`Bazooka`, `Impulse`, `FireBomb`, `Flash`, `Skateboard`,
`Truck`, `PoliceCar`, `Sandbags`) get their .meta files on that import. Nothing of M3's second half or M4 has been
seen on screen or played.

