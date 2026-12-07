# Driver for the pickups: build (build_items.py), bake AO (bake_ao.py, self-occlusion only: they float),
# export each to Assets/CannonCity/Resources/Props/<Name>.fbx and save Downloads/CanonCity_items.blend.
#   blender -b --factory-startup --python Tools/Blender/make_items.py [-- MedKit Grenade ...]
# Then check_items.py (re-import check) and render_items.py (contact sheet).
import sys, time, importlib, bpy
SCR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Tools\Blender"
BLEND = r"C:\Users\farman.TERAFORTLHR\Downloads\CanonCity_items.blend"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import ccprops as C
import bake_ao as A
import build_items as B
for m in (C, A, B):
    importlib.reload(m)

# AO reach per item (metres; about a quarter of the item's size) and Cycles samples
AO = {'MedKit': 0.10, 'Bandage': 0.07, 'Grenade': 0.05, 'Vest': 0.10, 'AmmoBox': 0.08, 'Smoke': 0.05, 'Sticky': 0.04,
      'Skateboard': 0.05, 'Bazooka': 0.06, 'Impulse': 0.04, 'FireBomb': 0.05, 'Flash': 0.04}
SAMPLES = 128

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
which = [a for a in argv if a in B.ITEMS] or list(B.ITEMS)
# "dry=<folder>": write the FBX files and the .blend there instead (for trying changes without touching Assets)
for a in argv:
    if a.startswith('dry='):
        import os
        C.EXPORT_DIR = a[4:]
        BLEND = os.path.join(a[4:], 'items_dry.blend')
t0 = time.time()

if which == list(B.ITEMS):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
else:
    bpy.ops.wm.open_mainfile(filepath=BLEND)

roots = B.build(which)
print('built in %.1f s' % (time.time() - t0))
for root in roots:
    root.location = (B.ITEMS.index(root.name) * 0.8, 0, 0)
bpy.context.view_layer.update()

for root in roots:
    t = time.time()
    r = A.bake_model(root, occluder=None, distance=AO[root.name], samples=SAMPLES)
    print('AO', r, '%.1f s' % (time.time() - t))

for root in roots:
    path, size = C.export_fbx(root, root.name + '.fbx')
    print('EXPORT', root.name, path, size, 'bytes')

bpy.context.scene.render.engine = 'BLENDER_EEVEE_NEXT'
bpy.ops.wm.save_as_mainfile(filepath=BLEND)
print('saved', BLEND, 'total %.1f s' % (time.time() - t0))
