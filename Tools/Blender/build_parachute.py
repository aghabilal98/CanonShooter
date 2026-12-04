import sys, importlib, math, bmesh, bpy
from mathutils import Vector, Matrix
SCR = r"C:SERSARMAN.TERAFORTLHRDOWNLOADSCANNONCITYTOOLSBLENDER"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import ccprops as C
importlib.reload(C)

coll = C.clear_coll('Parachute')
for n in ('Canopy_tmp',):
    o = bpy.data.objects.get(n)
    if o:
        bpy.data.objects.remove(o, do_unlink=True)
root = C.empty('Parachute', (0, 0, 0), None, coll, 0.5, 'ARROWS')
can = C.empty('Canopy', (0, 0, 2.4), root, coll, 0.4, 'CIRCLE')

G, U, V = 10, 4, 7
NC = G * U
PHS = math.radians(-12.0)
A = 1.9 / math.cos(PHS)
B = 1.1 / (1.0 - math.sin(PHS))
ZC = 3.5 - B
PHV = math.acos(0.18 / A)
DPH = math.radians(9.6)
BULGE = 0.10
THICK = 0.03


def point(c, r):
    u = (c % U) / U
    v = r / V
    th = 2 * math.pi * c / NC
    ph0 = PHS + DPH * math.sin(math.pi * u)
    ph = ph0 + (PHV - ph0) * v
    r0 = A * math.cos(ph)
    z0 = ZC + B * math.sin(ph)
    n = Vector((B * math.cos(ph), A * math.sin(ph))).normalized()
    w = (0.6 + 0.4 * math.sin(math.pi * v)) * (1 - v ** 3)
    b = BULGE * math.sin(math.pi * u) * w
    rr = r0 + b * n.x
    return Vector((rr * math.cos(th), rr * math.sin(th), z0 + b * n.y))


P = [[point(c, r) for c in range(NC)] for r in range(V + 1)]

bm = bmesh.new()
VV = [[bm.verts.new(P[r][c]) for c in range(NC)] for r in range(V + 1)]
for r in range(V):
    for c in range(NC):
        cn = (c + 1) % NC
        f = bm.faces.new((VV[r][c], VV[r][cn], VV[r + 1][cn], VV[r + 1][c]))
        g = c // U
        f.material_index = 0 if g % 2 == 1 else 1    # gore 7 (front, -Y) is PanelA
bm.normal_update()
# vertex normals for the band (outer surface)
NRM = [[VV[r][c].normal.copy() for c in range(NC)] for r in range(V + 1)]
me = bpy.data.meshes.new('Canopy_tmp')
bm.to_mesh(me)
bm.free()
tmp = bpy.data.objects.new('Canopy_tmp', me)
coll.objects.link(tmp)
me.materials.append(C.get_mat('PanelA'))
me.materials.append(C.get_mat('PanelB'))
sol = tmp.modifiers.new('Solidify', 'SOLIDIFY')
sol.thickness = THICK
sol.offset = -1.0
sol.use_even_offset = True
sol.use_rim = True
C.apply_mods(tmp)

src = bmesh.new()
src.from_mesh(tmp.data)
for idx, role in ((0, 'PanelA'), (1, 'PanelB')):
    dst = bmesh.new()
    vmap = {}
    for f in src.faces:
        if f.material_index != idx:
            continue
        vs = []
        for v in f.verts:
            if v not in vmap:
                vmap[v] = dst.verts.new(v.co)
            vs.append(vmap[v])
        dst.faces.new(vs)
    C.make_obj('Canopy__' + role, dst, role, can, coll)
src.free()
tmesh = tmp.data
bpy.data.objects.remove(tmp, do_unlink=True)
bpy.data.meshes.remove(tmesh)

# white rim band wrapped round the scalloped skirt
bm = bmesh.new()
rings = []
for c in range(NC):
    p = P[0][c]
    n = NRM[0][c]
    t = (P[1][c] - P[0][c]).normalized()
    t = (t - n * t.dot(n)).normalized()
    o = 0.008
    rings.append([bm.verts.new(p + t * 0.085 + n * o), bm.verts.new(p - t * 0.015 + n * o),
                  bm.verts.new(p - t * 0.015 - n * (THICK + o)), bm.verts.new(p + t * 0.085 - n * (THICK + o))])
faces = []
for c in range(NC):
    A_, B_ = rings[c], rings[(c + 1) % NC]
    for j in range(4):
        jn = (j + 1) % 4
        faces.append(bm.faces.new((A_[j], A_[jn], B_[jn], B_[j])))
bmesh.ops.recalc_face_normals(bm, faces=faces)
C.make_obj('Canopy__White', bm, 'White', can, coll)

# suspension lines and risers
bm = bmesh.new()
for g in range(G):
    p = P[0][g * U]
    t = (P[1][g * U] - p).normalized()
    top = p - t * 0.02 - NRM[0][g * U] * 0.015     # just under the rim band, not buried in it
    rp = Vector((0.22 if p.x > 0 else -0.22, 0, 0.35))
    # two middle rings so the vertex AO is not only the dark ends
    C.tube_path(bm, [top, top.lerp(rp, 0.3), top.lerp(rp, 0.7), rp], [0.015] * 4, sides=4, phase=math.pi / 4)
for sx in (0.22, -0.22):
    C.tube(bm, (sx, 0, 0.35), (0, 0, 0), 0.02, sides=4, phase=math.pi / 4)
C.make_obj('Lines__Lines', bm, 'Lines', root, coll, angle=None)

tot = 0
for r in C.report(root):
    tot += r['tris']
    print(r)
print('TOTAL', tot)
print('top z', max(v[2] for v in (pp for row in P for pp in row)), 'vent r', P[V][0].length, 'skirt', P[0][0])
