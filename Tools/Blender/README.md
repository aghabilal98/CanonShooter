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

`build_items.py` models the ground pickups (MedKit, Bandage, Grenade, Vest, AmmoBox; 680–840 triangles each, real
sizes, each recentred on its bounding box, meshes one level under the root so the plain `ccprops.export_fbx` works).
Run headless, one Blender at a time:

    blender -b --factory-startup --python Tools/Blender/make_items.py [-- MedKit Grenade ...] [-- dry=<folder>]
    blender -b --factory-startup --python Tools/Blender/check_items.py [-- dir=<folder>]
    blender -b <folder>/items_dry.blend --python Tools/Blender/render_items.py -- out=<png>

`make_items.py` builds, bakes AO (self-occlusion only, they float) and exports into `Resources/Props`, saving
`Downloads/CanonCity_items.blend` (`dry=` writes everything to another folder instead). `check_items.py` re-imports
each FBX (root, roles, AO, triangles, centred bounding box, no node transforms). `render_items.py` draws a contact
sheet. In game `MatchViews.ItemModel` paints them per item (Paint: the red cross, olive grenade, blue vest by tier,
ammo colour by kind; PanelB: the vest's pouches).
