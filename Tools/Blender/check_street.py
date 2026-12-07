# Checks the exported street pieces (session 17) in a fresh Blender: re-imports each FBX and reports the root,
# its direct mesh children, their roles, AO colours, triangles and the bounds against the box the piece must fill
# (build_street.expected: the footprint's bottom centre at the origin), and reads the raw FBX for node transforms
# (only the crane's "Jib" empty may have one).
#   blender -b --factory-startup --python Tools/Blender/check_street.py [-- dir=<folder>] [-- Kiosk ...]
import sys, os, math, bpy
import numpy as np
SCR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Tools\Blender"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import fbxcheck as F
import build_street as B

DIR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Assets\CannonCity\Streamed\Props"
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
for a in argv:
    if a.startswith('dir='):
        DIR = a[4:]
NAMES = [a for a in argv if a in B.STREET] or list(B.STREET)
ROLES = {'Paint', 'PanelA', 'StripeA', 'PanelB', 'StripeB', 'White', 'Dark', 'Metal', 'Iron', 'Gold', 'Wood',
         'Glow', 'Roof', 'Solar', 'Glass', 'Grass', 'Stone'}
BUDGET = {'BusShelter': 900, 'Kiosk': 1200, 'WallLow': 120, 'WallGarden': 120, 'Statue': 2000, 'StatueBase': 600,
          'Island': 500, 'ClockTower': 3000, 'Crane': 5000, 'SignPylon': 800, 'GateArch': 1500, 'Obelisk': 300,
          'Billboard': 1200, 'Truck': 2400, 'PoliceCar': 2000, 'Sandbags': 2200}
EMPTIES = {'Crane': {'Jib'}}
TOL = 0.01

bad = 0
lines = []
for name in NAMES:
    path = os.path.join(DIR, name + '.fbx')
    if not os.path.exists(path):
        print('MISSING', path)
        bad += 1
        continue
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=path)
    objs = list(bpy.context.scene.objects)
    roots = [o for o in objs if o.parent is None]
    print('==', name, os.path.getsize(path), 'bytes', 'roots', [r.name for r in roots])
    if len(roots) != 1 or roots[0].name != name or roots[0].type != 'EMPTY':
        print('  BAD ROOT')
        bad += 1
    root = roots[0]
    tot = 0
    roles = []
    lo, hi = np.full(3, 1e9), np.full(3, -1e9)
    for o in objs:
        if o is root:
            continue
        if o.type == 'EMPTY':
            ok = o.parent == root and o.name in EMPTIES.get(name, ())
            p = o.matrix_world.translation
            print('  empty %-10s at (%.3f, %.3f, %.3f)%s' % (o.name, p.x, p.y, p.z, '' if ok else '  <-- BAD'))
            bad += 0 if ok else 1
            continue
        role = o.name.split('__')[-1].split('.')[0]
        roles.append(role)
        me = o.data
        n = sum(len(p.vertices) - 2 for p in me.polygons)
        tot += n
        ca = me.color_attributes.get('AO')
        if ca is not None:
            buf = np.empty(len(ca.data) * 4, dtype=np.float32)
            ca.data.foreach_get('color_srgb', buf)
            ao = 'min %.2f avg %.2f' % (buf[0::4].min(), buf[0::4].mean())
        else:
            ao = 'NO AO (%s)' % [c.name for c in me.color_attributes]
            bad += 1
        M = np.array(o.matrix_world)
        co = np.empty(len(me.vertices) * 3, dtype=np.float32)
        me.vertices.foreach_get('co', co)
        co = co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
        lo, hi = np.minimum(lo, co.min(0)), np.maximum(hi, co.max(0))
        ok = (o.parent == root) and role in ROLES
        bad += 0 if ok else 1
        print('  %-24s role %-7s tris %5d  AO %s%s' % (o.name, role, n, ao, '' if ok else '  <-- BAD'))
    emn, emx = B.expected(name)
    off = max(np.abs(lo - np.array(emn)).max(), np.abs(hi - np.array(emx)).max())
    over = tot > BUDGET[name]
    print('  total tris %d (budget %d)%s; bounds (%.3f, %.3f, %.3f) .. (%.3f, %.3f, %.3f); expected %s .. %s; '
          'worst miss %.3f m%s' % (tot, BUDGET[name], '  <-- OVER' if over else '', *lo, *hi, emn, emx, off,
                                   '' if off <= TOL else '  <-- BAD BOUNDS'))
    bad += (1 if over else 0) + (0 if off <= TOL else 1)
    for nn, (w, rot, par) in F.nodes(path).items():
        if nn in EMPTIES.get(name, ()):
            continue
        t = w.to_translation()
        r = w.to_euler()
        if t.length > 1e-4 or max(abs(a) for a in r) > 1e-4:
            print('  node %s has a transform: t %s rot %s' % (nn, tuple(round(x, 4) for x in t),
                                                            tuple(round(math.degrees(a), 2) for a in r)))
            bad += 1
    lines.append('%-11s tris %5d  roles %s  bounds (%.2f, %.2f, %.2f)..(%.2f, %.2f, %.2f)' %
                 (name, tot, ','.join(sorted(set(roles))), *lo, *hi))
print('SUMMARY')
for l in lines:
    print(' ', l)
print('CHECK', 'OK' if bad == 0 else '%d PROBLEMS' % bad)
