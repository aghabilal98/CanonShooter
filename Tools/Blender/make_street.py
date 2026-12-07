# Driver for the street pieces (session 17): build (build_street.py), bake AO (bake_ao.py, with a ground plane
# under each piece: they all stand on the street or a roof), export each to
# Assets/CannonCity/Streamed/Props/<Name>.fbx (ccprops.STREAMED) and save Downloads/CanonCity_street.blend.
#   blender -b --factory-startup --python Tools/Blender/make_street.py [-- Kiosk Crane ...] [-- dry=<folder>]
# Then check_street.py (re-import check) and render_street.py (contact sheets).
import sys, os, time, importlib, bpy
SCR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Tools\Blender"
BLEND = r"C:\Users\farman.TERAFORTLHR\Downloads\CanonCity_street.blend"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import ccprops as C
import bake_ao as A
import build_street as B
for m in (C, A, B):
    importlib.reload(m)

# AO reach per piece (metres) and Cycles samples (kept modest: this machine has little free memory)
AO = {'BusShelter': 0.6, 'Kiosk': 0.6, 'WallLow': 0.3, 'WallGarden': 0.35, 'Statue': 0.35, 'StatueBase': 0.6,
      'Island': 0.6, 'ClockTower': 1.2, 'Crane': 1.2, 'SignPylon': 0.8, 'GateArch': 0.9, 'Obelisk': 0.8,
      'Billboard': 0.6, 'Truck': 0.7, 'PoliceCar': 0.45, 'Sandbags': 0.3}
SAMPLES = 96
SPACING = 30.0

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
which = [a for a in argv if a in B.STREET] or list(B.STREET)
for a in argv:
    if a.startswith('dry='):
        C.EXPORT_DIR = C.STREAMED_DIR = a[4:]
        BLEND = os.path.join(a[4:], 'street_dry.blend')
t0 = time.time()

if which == list(B.STREET) or not os.path.exists(BLEND):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
else:
    bpy.ops.wm.open_mainfile(filepath=BLEND)

roots = B.build(which)
print('built in %.1f s' % (time.time() - t0))
for root in roots:
    root.location = (B.STREET.index(root.name) * SPACING, 0, 0)
bpy.context.view_layer.update()

for root in roots:
    t = time.time()
    r = A.bake_model(root, occluder='floor', distance=AO[root.name], samples=SAMPLES)
    print('AO', r, '%.1f s' % (time.time() - t))

for root in roots:
    path, size = C.export_fbx(root, root.name + '.fbx')
    print('EXPORT', root.name, path, size, 'bytes', root.get('tris'), 'tris')

bpy.context.scene.render.engine = 'BLENDER_EEVEE_NEXT'
bpy.ops.wm.save_as_mainfile(filepath=BLEND)
print('saved', BLEND, 'total %.1f s' % (time.time() - t0))
