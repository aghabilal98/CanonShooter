import sys, importlib, math, bmesh, bpy
from mathutils import Vector, Matrix
SCR = r"C:SERSARMAN.TERAFORTLHRDOWNLOADSCANNONCITYTOOLSBLENDER"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import ccprops as C
importlib.reload(C)

out = []

# ---------------------------------------------------------------- FxPuff
coll = C.clear_coll('FxPuff')
blobs = [((0.0, 0.0, 0.05), 0.36), ((0.29, 0.05, -0.02), 0.26), ((-0.28, -0.03, 0.0), 0.28),
         ((0.05, 0.26, 0.04), 0.25), ((-0.04, -0.27, 0.03), 0.24), ((0.07, 0.03, 0.30), 0.23)]
bm = bmesh.new()
for c, r in blobs:
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r, matrix=Matrix.Translation(Vector(c)))
puff = C.make_obj('Puff__Smoke', bm, 'Smoke', None, coll, angle=None)
rm = puff.modifiers.new('Remesh', 'REMESH')
rm.mode = 'VOXEL'
rm.voxel_size = 0.03
sm = puff.modifiers.new('Smooth', 'SMOOTH')
sm.factor = 0.6
sm.iterations = 3
C.apply_mods(puff)
me = puff.data
zs = [v.co.z for v in me.vertices]
zmin = min(zs)
zf = zmin + 0.13
for v in me.vertices:
    if v.co.z < zf:
        v.co.z = zf + (v.co.z - zf) * 0.3
me.update()
target = 390
cur = C.tris(puff)
dec = puff.modifiers.new('Decimate', 'DECIMATE')
dec.decimate_type = 'COLLAPSE'
dec.ratio = target / cur
C.apply_mods(puff)
k = 0
while C.tris(puff) > 400 and k < 5:
    dec = puff.modifiers.new('Decimate', 'DECIMATE')
    dec.ratio = 395.0 / C.tris(puff)
    C.apply_mods(puff)
    k += 1
me = puff.data
lo = Vector((min(v.co.x for v in me.vertices), min(v.co.y for v in me.vertices), min(v.co.z for v in me.vertices)))
hi = Vector((max(v.co.x for v in me.vertices), max(v.co.y for v in me.vertices), max(v.co.z for v in me.vertices)))
me.transform(Matrix.Translation(-(lo + hi) / 2))
me.materials.clear()
me.materials.append(C.get_mat('Smoke'))
me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
me.update()
out.append(('puff size', tuple(round(x, 3) for x in (hi - lo))))

# ---------------------------------------------------------------- FxRing
coll = C.clear_coll('FxRing')
bm = bmesh.new()
C.lathe(bm, [(0.0, 1.0), (0.06, 0.86), (0.0, 0.72)], 'Z', (0, 0, 0), 48)
C.make_obj('Ring__Glow', bm, 'Glow', None, coll, angle=None)

# ---------------------------------------------------------------- FxBurst
coll = C.clear_coll('FxBurst')
bm = bmesh.new()
lean = math.radians(25)
for k in range(16):
    a = math.radians(22.5 * k)
    L, w, th = (1.0, 0.19, 0.06) if k % 2 == 0 else (0.6, 0.15, 0.05)
    d = Vector((math.cos(a), 0, math.sin(a))) * math.cos(lean) + Vector((0, -1, 0)) * math.sin(lean)
    t = Vector((-math.sin(a), 0, math.cos(a)))
    n = d.cross(t).normalized()
    t = n.cross(d).normalized()
    b = d * 0.05
    m = d * (0.33 * L)
    base = [bm.verts.new(b + t * 0.035), bm.verts.new(b + n * 0.015), bm.verts.new(b - t * 0.035), bm.verts.new(b - n * 0.015)]
    mid = [bm.verts.new(m + t * w / 2), bm.verts.new(m + n * th / 2), bm.verts.new(m - t * w / 2), bm.verts.new(m - n * th / 2)]
    tip = bm.verts.new(d * L)
    faces = [bm.faces.new(base)]
    for j in range(4):
        jn = (j + 1) % 4
        faces.append(bm.faces.new((base[j], base[jn], mid[jn], mid[j])))
        faces.append(bm.faces.new((mid[j], mid[jn], tip)))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
part = bmesh.new()
C.sphere(part, (0, 0, 0), 0.17, 8, 4, scale=(1, 1, 0.55))
# rotate the hub's poles onto Y so the flat side faces the blast
bmesh.ops.rotate(part, verts=part.verts[:], cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, 'X'))
C.merge(bm, part)
C.make_obj('Burst__Glow', bm, 'Glow', None, coll, angle=35.0)

# ---------------------------------------------------------------- FxStreak
coll = C.clear_coll('FxStreak')
bm = bmesh.new()
C.lathe(bm, [(-0.5, 0.0), (-0.25, 0.028), (0.0, 0.04), (0.25, 0.028), (0.5, 0.0)], 'Y', (0, 0, 0), 6)
C.make_obj('Streak__Glow', bm, 'Glow', None, coll, angle=None)

for n in ('Puff__Smoke', 'Ring__Glow', 'Burst__Glow', 'Streak__Glow'):
    o = bpy.data.objects[n]
    r = C.check(o)
    d = o.dimensions
    out.append((r, tuple(round(x, 3) for x in d)))
for x in out:
    print(x)
