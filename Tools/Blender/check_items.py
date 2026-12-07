# Checks the exported pickups in a fresh Blender: re-imports each FBX (node names, parents, roles, AO colours,
# triangles, bounding box) and reads the raw FBX (node transforms through fbxcheck.py, the vertex bounding box in
# FBX space: Y up, the item's front towards +Z, which Unity imports as its forward).
#   blender -b --factory-startup --python Tools/Blender/check_items.py [-- dir=<folder>]
import sys, os, math, bpy
import numpy as np
SCR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Tools\Blender"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import fbxcheck as F
from io_scene_fbx import parse_fbx

DIR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Assets\CannonCity\Resources\Props"
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
for a in argv:
    if a.startswith('dir='):
        DIR = a[4:]
ITEMS = ('MedKit', 'Bandage', 'Grenade', 'Vest', 'AmmoBox', 'Smoke', 'Sticky', 'Skateboard', 'Bazooka', 'Impulse',
         'FireBomb', 'Flash')
ROLES = {'Paint', 'PanelA', 'StripeA', 'PanelB', 'StripeB', 'White', 'Dark', 'Metal', 'Iron', 'Gold', 'Wood',
         'Glow', 'Lines', 'Smoke', 'Roof', 'Solar'}


def raw(path):
    root, _ = parse_fbx.parse(path)
    objs = F._find(root, b'Objects')[0]
    unit = None
    for gs in F._find(root, b'GlobalSettings'):
        unit = F._props70(gs).get(b'UnitScaleFactor')
    lo, hi = np.full(3, 1e9), np.full(3, -1e9)
    for g in F._find(objs, b'Geometry'):
        for v in F._find(g, b'Vertices'):
            a = np.array(v.props[0], dtype=np.float64).reshape(-1, 3)
            lo, hi = np.minimum(lo, a.min(0)), np.maximum(hi, a.max(0))
    return unit, lo, hi


bad = 0
for name in ITEMS:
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
    lo, hi = np.full(3, 1e9), np.full(3, -1e9)
    for o in objs:
        if o.type != 'MESH':
            continue
        role = o.name.split('__')[-1].split('.')[0]
        me = o.data
        n = sum(len(p.vertices) - 2 for p in me.polygons)
        tot += n
        ca = me.color_attributes.get('AO')
        if ca is not None:
            buf = np.empty(len(ca.data) * 4, dtype=np.float32)
            ca.data.foreach_get('color_srgb', buf)
            ao = '%s %s min %.2f avg %.2f' % (ca.domain, ca.data_type, buf[0::4].min(), buf[0::4].mean())
        else:
            ao = 'NO AO (%s)' % [c.name for c in me.color_attributes]
            bad += 1
        M = np.array(o.matrix_world)
        co = np.empty(len(me.vertices) * 3, dtype=np.float32)
        me.vertices.foreach_get('co', co)
        co = co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
        lo, hi = np.minimum(lo, co.min(0)), np.maximum(hi, co.max(0))
        ok = (o.parent == root) and role in ROLES
        if not ok:
            bad += 1
        print('  %-22s role %-7s parent %-8s tris %4d  AO %s%s' % (o.name, role, o.parent.name if o.parent else None,
                                                                n, ao, '' if ok else '  <-- BAD'))
    c = (lo + hi) / 2
    print('  total tris %d; bbox (Blender, Z up) %.3f x %.3f x %.3f, centre (%.4f, %.4f, %.4f)' %
          (tot, *(hi - lo), *c))
    if np.abs(c).max() > 0.002:
        bad += 1
        print('  BBOX NOT CENTRED')
    nodes = F.nodes(path)
    for nn, (w, rot, par) in nodes.items():
        t = w.to_translation()
        r = w.to_euler()
        if t.length > 1e-4 or max(abs(a) for a in r) > 1e-4:
            print('  node %s has a transform: t %s rot %s' % (nn, tuple(round(x, 4) for x in t),
                                                            tuple(round(math.degrees(a), 2) for a in r)))
            bad += 1
    unit, flo, fhi = raw(path)
    print('  FBX: nodes %s; UnitScaleFactor %s; vertex bbox x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f' %
          (sorted(nodes), unit, flo[0], fhi[0], flo[1], fhi[1], flo[2], fhi[2]))
print('CHECK', 'OK' if bad == 0 else '%d PROBLEMS' % bad)
