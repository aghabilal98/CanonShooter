# Blender props (session 7)

Scripts that build the props in `Assets/CannonCity/Resources/Props` inside Blender 4.5 (run through the Blender MCP's
`execute_blender_code`, or Blender's own Python console). The working file is `Downloads/CanonCity.blend`.

Order: `ccprops.py` (shared helpers, imported by the others) → `build_cannon.py`, `build_parachute.py`, `build_fx.py`,
`build_props.py` (the models, each in its own collection, front = -Y, Z up, one colour role per mesh name such as
`Barrel__Paint`) → `bake_ao.py` (Cycles ambient occlusion into the `AO` byte colour attribute, remapped 0.45 + 0.55 ×
ao; not on the Fx meshes) → export with `ccprops.export_fbx` → check with `fbxcheck.py`.

**Cannon and Parachute must be exported through `export_fix.run_with_fix`**: Blender 4.5's FBX exporter with
`bake_space_transform=True` puts a stray 90° turn on nodes two levels below the root (see the comment at the top of
`export_fix.py`). The single-level props and the Fx meshes export correctly without it.

Unity side: `Editor/PropImportSetup.cs` (import settings), `Scripts/Game/World/PropKit.cs` (loads and paints them),
`M1Probe` "Blender props" (re-import and report).

## Pickups (session 11)

`build_items.py` models the ground pickups (MedKit, Bandage, Grenade, Vest, AmmoBox, Smoke, Sticky; 540–840 triangles each, real
sizes, each recentred on its bounding box, meshes one level under the root so the plain `ccprops.export_fbx` works).
Run headless, one Blender at a time:

    blender -b --factory-startup --python Tools/Blender/make_items.py [-- MedKit Grenade Skateboard ...] [-- dry=<folder>]
    blender -b --factory-startup --python Tools/Blender/check_items.py [-- dir=<folder>]
    blender -b <folder>/items_dry.blend --python Tools/Blender/render_items.py -- out=<png>

`make_items.py` builds, bakes AO (self-occlusion only, they float) and exports into `Resources/Props`, saving
`Downloads/CanonCity_items.blend` (`dry=` writes everything to another folder instead). `check_items.py` re-imports
each FBX (root, roles, AO, triangles, centred bounding box, no node transforms). `render_items.py` draws a contact
sheet. In game `MatchViews.ItemModel` paints them per item (Paint: the red cross, olive grenade, blue vest by tier,
ammo colour by kind; PanelB: the vest's pouches).

Session 18 added Smoke and Sticky, and the **Skateboard** the fighters ride (not a pickup; same script, same
conventions, 1,508 triangles): a 0.82 x 0.24 deck (`Deck__Paint`, the rider's colour) with both kicktails tipped up
0.05, grip tape (`Grip__Dark`) and bolt heads (`Bolts__Metal`) on top, a flame on the underside
(`DeckStripe__PanelB`, the rider's second colour), `Trucks__Metal` and `Wheels__White`. Bounding box 0.254 x 0.814 x
0.153 m; recentred like the pickups, so the wheels' bottoms are 0.0765 m below the root (stored on the root as
`wheel_bottom`) and the deck's top in the middle 0.0335 m above it. `render_items.py` takes `items=Skateboard`,
`fit=1.3` (drawn bigger) and `low=1` (a row from the side at 4 degrees): `Builds/Previews/items_blender_skateboard.png`.

Later in session 18: **Bazooka** (a held gun, 1,468 triangles), **Impulse** (bounce grenade, 1,276), **FireBomb**
(fire pot, 1,092) and **Flash** (flash grenade, 1,164), same script and conventions; mesh names carry the item's
name (`BazookaTube__Paint`) because `make_obj` refuses a name already in the .blend. The Bazooka's muzzle (bell and
warhead) is at -Y in Blender, +Z in Unity; bounding box 0.234 x 1.278 x 0.419 m (Blender x, y, z); its root stores
`grip` (the pistol grip's middle, Blender (0, 0.217, -0.119) from the root, Unity (0, -0.119, -0.217)) and `muzzle`
(Blender (0, -0.471, 0.051), Unity (0, 0.051, 0.471)). Glow on the Impulse is its ring round the cap. Contact sheet:
`render_items.py -- items=Bazooka,Impulse,FireBomb,Flash low=1` → `Builds/Previews/items_blender_m3b.png`.

## Street pieces (session 17)

`build_street.py` models the pieces session 15's layout drew as boxes: BusShelter, Kiosk, WallLow, WallGarden,
Statue, StatueBase, Island, ClockTower, Crane, SignPylon, GateArch, Obelisk, Billboard (`STREET`; their boxes in
`BOX`, the crane's bounds in `CRANE_BOUNDS`). Unlike the pickups, **each root's origin is the bottom centre of the
footprint** (ground level) and each piece fills its stated box exactly (front -Y; the crane's jib, counterweight,
cable and hook reach outside its 2.4 m mast, and its `Jib` empty marks the jib's -X tip). Mesh names carry the
piece's name (`Kiosk_white__White`) so they stay unique in one .blend. The walls are **one piece per wall, stretched
along X** by the game (3-30 m), so they have only horizontal detail (raised courses, plinth, coping) and stay under
120 triangles. New colour roles: `Glass`, `Grass`, `Stone` (also in `PropKit.RoleMaterial`). All thirteen are in
`ccprops.STREAMED`, so they export to `Assets/CannonCity/Streamed/Props` and stream with the city kit.

    blender -b --factory-startup --python Tools/Blender/make_street.py [-- Kiosk Crane ...] [-- dry=<folder>]
    blender -b --factory-startup --python Tools/Blender/check_street.py [-- dir=<folder>]
    blender -b Downloads/CanonCity_street.blend --python Tools/Blender/render_street.py [-- out=<folder>]

`make_street.py` builds, bakes AO with a ground plane under each piece (reach per piece in `AO`, 96 samples),
exports and saves `Downloads/CanonCity_street.blend` (a list of names rebuilds only those in the saved file).
`check_street.py` re-imports each FBX (one root, direct mesh children, known roles, AO, triangles against the
budget, bounds against the box, no node transforms but the crane's `Jib`). `render_street.py` writes
`Builds/Previews/m1_street_art.png` (all of them on a ground plane with 1.8 m figures, the walls stretched, the
junction monument assembled: Island, StatueBase, a Statue at 1.4x) and `m1_street_art_landmarks.png`.

Session 18 (M3) added three more, same script, same conventions (each fills its box exactly, the game stretches
it with `MapDresser.FitProp`; `finish(..., names=)` gives the meshes part names instead of the lower-case role):

- **Truck** 3.0 x 8.5 x 2.9 (long along Y, front -Y), 2,264 triangles: a cab-over cab with a sloped windscreen and
  the front wheel's arch (`Truck_Cab__Paint`, the parked car colour, also a band along the box), a cargo box whose
  peak reaches over the cab roof (`Truck_Cargo__PanelB`), `Truck_Windows__Glass`, six wheels (`Truck_Tyres__Dark`;
  hubs, grille, bumpers, mirrors (they set the width), chassis, fuel tank, side guards and rear door bars in
  `Truck_Trim__Metal`), headlights and tail lights `Truck_Lights__White`.
- **PoliceCar** 2.1 x 4.4 x 1.5, 1,736 triangles: a body lofted along Y and split by position into
  `PoliceCar_BodyWhite__White` (doors, roof, door pillars, headlights) and `PoliceCar_BodyDark__Dark` (bonnet, boot,
  wings, mirrors), `PoliceCar_Windows__Glass`, `PoliceCar_Tyres__Iron`, `PoliceCar_Trim__Metal` (push bar, hubs,
  grille, the light bar's base), `PoliceCar_LightA__PanelA` (the -X half of the light bar and the tail lights; red
  in game) and `PoliceCar_LightB__PanelB` (the +X half; blue). No text or badges.
- **Sandbags** 3.0 x 0.8 x 1.1 (long along X, stretched along walls of 2-4 m), 2,096 triangles: 27 pillowy bags in
  three staggered rows (two lines of five, two lines of four with half bags at the ends, one line of five fat
  ones), turned and slumped by a seeded random, then fitted to the box (`fit_box`): `Sandbags_Bags__Paint`
  (khaki in game) and the tied-off tufts in the joints `Sandbags_Ties__PanelB`.

`render_street.py -- set=m3` draws them alone (each vehicle front-on and turned round, the sandbags at 2, 3 and
4 m): `Builds/Previews/m1_street_art_m3.png` and `m1_street_art_m3_top.png` (from nearly straight above).
