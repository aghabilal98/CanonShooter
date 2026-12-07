# Street pieces for Cannon City's Map 1 (session 17): the pieces session 15's layout drew as boxes. Built with
# ccprops and build_items' helpers. Conventions: Z up, front = -Y (Unity +Z), real metres, one root empty per
# model with its meshes as DIRECT children (one level, so the plain ccprops.export_fbx works), one colour role
# per mesh after "__" (mesh names carry the model's name so they stay unique in one .blend). Unlike the pickups,
# the root's origin is the bottom centre of the footprint (ground level), and each model fills its stated box:
# X -W/2..W/2, Y -D/2..D/2, Z 0..H (the crane's jib, counterweight, cable and hook reach outside its mast).
# Run through make_street.py (build, AO bake, export, .blend), or alone:
#   blender -b --factory-startup --python build_street.py
import sys, importlib, math, bmesh, bpy
from mathutils import Vector, Matrix
SCR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Tools\Blender"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import ccprops as C
import build_items as BI
importlib.reload(C)
importlib.reload(BI)
from build_items import plate, rrect, frame_loop, sweep, xform, split_faces

STREET = ('BusShelter', 'Kiosk', 'WallLow', 'WallGarden', 'Statue', 'StatueBase', 'Island', 'ClockTower',
          'Crane', 'SignPylon', 'GateArch', 'Obelisk', 'Billboard',
          # session 18 (M3): the lane blockers and the police checkpoint
          'Truck', 'PoliceCar', 'Sandbags')
# The box each model fills: (W along X, H up Z, D along Y); the crane's bounds are given whole
BOX = {'BusShelter': (3.6, 2.6, 1.3), 'Kiosk': (2.4, 2.6, 2.4), 'WallLow': (2.0, 1.05, 0.45),
       'WallGarden': (2.0, 2.1, 0.4), 'Statue': (1.6, 3.6, 1.6), 'StatueBase': (4.6, 1.4, 4.6),
       'Island': (7.5, 0.35, 7.5), 'ClockTower': (6.0, 12.0, 6.0), 'SignPylon': (3.2, 11.0, 0.8),
       'GateArch': (23.0, 7.0, 1.0), 'Obelisk': (2.2, 14.0, 2.2), 'Billboard': (9.0, 4.5, 0.6),
       'Truck': (3.0, 2.9, 8.5), 'PoliceCar': (2.1, 1.5, 4.4), 'Sandbags': (3.0, 1.1, 0.8)}
CRANE_BOUNDS = ((-22.0, -1.2, 0.0), (7.0, 1.2, 32.0))
WHICH = globals().get('WHICH', STREET)


def expected(name):
    if name == 'Crane':
        return CRANE_BOUNDS
    w, h, d = BOX[name]
    return (-w / 2, -d / 2, 0.0), (w / 2, d / 2, h)


# ======================================================================= helpers
class Parts(dict):
    """role -> bmesh, made on first use."""
    def __getitem__(self, role):
        if role not in self:
            dict.__setitem__(self, role, bmesh.new())
        return dict.__getitem__(self, role)


def loft(bm, rings, cap_lo=True, cap_hi=True):
    """Skin through rings of equal size (lists of 3D points, counter-clockwise seen from +Z); a ring of one point
    is an apex. Closed with n-gon caps. The winding alone gives outward normals for counter-clockwise rings (a
    ring stepping inwards at the same height faces up, outwards faces down), so open lofts are safe too."""
    vs = [[bm.verts.new(Vector(p)) for p in r] for r in rings]
    faces = []
    for A, B in zip(vs, vs[1:]):
        n = max(len(A), len(B))
        for j in range(n):
            jn = (j + 1) % n
            if len(A) == 1:
                faces.append(bm.faces.new((A[0], B[j], B[jn])))
            elif len(B) == 1:
                faces.append(bm.faces.new((A[j], A[jn], B[0])))
            else:
                faces.append(bm.faces.new((A[j], A[jn], B[jn], B[j])))
    if cap_lo and len(vs[0]) > 2:
        faces.append(bm.faces.new(list(reversed(vs[0]))))
    if cap_hi and len(vs[-1]) > 2:
        faces.append(bm.faces.new(vs[-1]))
    return faces


def ring(outline, z):
    return [(x, y, z) for (x, y) in outline]


def cham(hw, hd=None, c=0.0):
    """Rectangle +-hw x +-hd with its corners chamfered by c (8 points, counter-clockwise)."""
    hd = hw if hd is None else hd
    if c <= 0:
        return [(-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd)]
    return [(-hw + c, -hd), (hw - c, -hd), (hw, -hd + c), (hw, hd - c), (hw - c, hd), (-hw + c, hd),
            (-hw, hd - c), (-hw, -hd + c)]


def circle(n, r, cx=0.0, cy=0.0, phase=0.0):
    return [(cx + r * math.cos(2 * math.pi * k / n + phase), cy + r * math.sin(2 * math.pi * k / n + phase))
            for k in range(n)]


def star(n, R, r, cx=0.0, cy=0.0, up=True):
    """n-pointed star, a point straight up (+second axis) when up."""
    a0 = math.pi / 2 if up else 0.0
    pts = []
    for k in range(2 * n):
        rr = R if k % 2 == 0 else r
        a = a0 + math.pi * k / n
        pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    return pts


def faces_box(bm, mn, mx, skip=()):
    """Box with only some faces ('-x', '+x', '-y', '+y', '-z', '+z' are left out when listed in skip)."""
    (x0, y0, z0), (x1, y1, z1) = mn, mx
    v = {}
    for i, x in enumerate((x0, x1)):
        for j, y in enumerate((y0, y1)):
            for k, z in enumerate((z0, z1)):
                v[i, j, k] = bm.verts.new((x, y, z))
    quads = {'-x': [(0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)], '+x': [(1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)],
             '-y': [(0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)], '+y': [(0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0)],
             '-z': [(0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0)], '+z': [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)]}
    for key, q in quads.items():
        if key not in skip:
            bm.faces.new([v[c] for c in q])
    for vv in list(v.values()):
        if not vv.link_faces:
            bm.verts.remove(vv)


def strut(bm, p0, p1, r):
    """Square lattice bar without end caps (8 triangles)."""
    C.tube(bm, p0, p1, r, sides=4, caps=False, phase=math.pi / 4)


def four(build_face, parts):
    """Runs build_face(parts) for the -Y face and copies it round the Z axis to the other three faces."""
    for k in range(4):
        tmp = Parts()
        build_face(tmp)
        R = Matrix.Rotation(math.pi / 2 * k, 4, 'Z')
        for role, bm in tmp.items():
            xform(bm, R)
            C.merge(parts[role], bm)


def finish(name, root, coll, parts, order=None, kw=None, names=None):
    """Makes one mesh per role under the root (no recentring: the root is the footprint's bottom centre). names
    maps a role to the part's label in the mesh name ('Cab' -> Truck_Cab__Paint; default Truck_paint__Paint)."""
    kw = kw or {}
    names = names or {}
    roles = order or list(parts.keys())
    for role in roles:
        bm = parts[role]
        if not bm.faces:
            continue
        C.triangulate_ngons(bm)
        C.make_obj('%s_%s__%s' % (name, names.get(role, role.lower()), role), bm, role, root, coll,
                   **kw.get(role, {}))
    meshes = [o for o in root.children if o.type == 'MESH']
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for o in meshes:
        for v in o.data.vertices:
            lo = Vector((min(lo.x, v.co.x), min(lo.y, v.co.y), min(lo.z, v.co.z)))
            hi = Vector((max(hi.x, v.co.x), max(hi.y, v.co.y), max(hi.z, v.co.z)))
    root['bbox_min'] = list(lo)
    root['bbox_max'] = list(hi)
    root['bbox_size'] = list(hi - lo)
    return root


def summary(root):
    tot = 0
    for r in C.report(root):
        tot += r['tris']
        print('  ', r)
    lo, hi = root['bbox_min'], root['bbox_max']
    print('%s TOTAL %d tris; bounds (%.3f, %.3f, %.3f) .. (%.3f, %.3f, %.3f)' % (root.name, tot, *lo, *hi))
    root['tris'] = tot


def start(name):
    coll = C.clear_coll(name)
    root = C.empty(name, (0, 0, 0), None, coll, 0.5, 'ARROWS')
    return coll, root, Parts()


# ======================================================================= BusShelter
def bus_shelter():
    """3.6 x 1.3 x 2.6, open to the road (-Y): a cantilevered roof on three slim posts at the back, a glass back
    and a glass end (-X), a lit ad box at the other end (+X), a wooden bench with a backrest."""
    coll, root, P = start('BusShelter')
    C.box(P['Metal'], (-1.8, -0.65, 2.40), (1.8, 0.65, 2.50), bevel=0.03)
    C.box(P['Roof'], (-1.74, -0.59, 2.50), (1.74, 0.59, 2.60), bevel=0.035)
    for x in (-1.62, 0.0, 1.62):
        C.box(P['Iron'], (x - 0.06, 0.42, 0.0), (x + 0.06, 0.54, 2.40))
    C.box(P['Iron'], (-1.68, -0.48, 0.0), (-1.56, -0.36, 2.40))           # the glass end's front post
    for z in (0.25, 2.25):                                                # rails round the glass
        C.box(P['Iron'], (-1.62, 0.44, z), (1.56, 0.52, z + 0.07))
        C.box(P['Iron'], (-1.66, -0.40, z), (-1.60, 0.44, z + 0.07))
    C.box(P['Glass'], (-1.56, 0.455, 0.32), (1.56, 0.505, 2.25))
    C.box(P['Glass'], (-1.655, -0.36, 0.32), (-1.605, 0.42, 2.25))
    # the ad box at +X: lit on both faces, on two feet
    C.box(P['Metal'], (1.56, -0.46, 0.18), (1.76, 0.38, 2.32), bevel=0.03)
    C.box(P['Glow'], (1.54, -0.40, 0.30), (1.56, 0.32, 2.20))
    C.box(P['Glow'], (1.76, -0.40, 0.30), (1.78, 0.32, 2.20))
    for y in (-0.40, 0.22):
        C.box(P['Iron'], (1.60, y, 0.0), (1.72, y + 0.10, 0.18))
    # bench
    for y0 in (0.02, 0.21):
        C.box(P['Wood'], (-1.2, y0, 0.44), (1.2, y0 + 0.16, 0.50), bevel=0.015)
    C.box(P['Wood'], (-1.2, 0.37, 0.62), (1.2, 0.43, 0.86), bevel=0.015)
    for x in (-0.95, 0.95):
        C.box(P['Iron'], (x - 0.04, 0.06, 0.0), (x + 0.04, 0.36, 0.44))
        C.box(P['Iron'], (x - 0.03, 0.36, 0.44), (x + 0.03, 0.42, 0.80))
    finish('BusShelter', root, coll, P)
    summary(root)
    return root


# ======================================================================= Kiosk
def kiosk():
    """2.4 x 2.4 x 2.6 newsstand: white walls, the counter opening on the front (-Y) with shelves of magazines
    inside, a tiered magazine rack under the counter, a striped awning, a colour band, a glowing trim under the
    roof's edge, posters on the sides; the roof is flat at exactly 2.6 m (fighters climb onto it)."""
    coll, root, P = start('Kiosk')
    C.box(P['Dark'], (-1.1, -0.9, 0.0), (1.1, 1.1, 0.12), bevel=0.02)
    W = P['White']
    C.box(W, (-1.05, -0.45, 0.12), (1.05, 1.05, 1.95))
    for s in (-1, 1):
        C.box(W, (min(s * 1.05, s * 0.82), -0.85, 0.12), (max(s * 1.05, s * 0.82), -0.45, 1.95))
    C.box(W, (-0.82, -0.85, 0.12), (0.82, -0.45, 0.95))
    # inside the opening: a dark back, two shelves of magazines
    C.box(P['Dark'], (-0.82, -0.47, 0.95), (0.82, -0.45, 1.95))
    for k, z in enumerate((1.28, 1.60)):
        C.box(P['Wood'], (-0.80, -0.62, z), (0.80, -0.47, z + 0.03))
        for i in range(6):
            x = -0.66 + 0.264 * i
            role = 'StripeA' if (i + k) % 2 == 0 else 'StripeB'
            C.box(P[role], (x - 0.1, -0.56, z + 0.03), (x + 0.1, -0.52, z + 0.25))
    C.box(P['Wood'], (-0.9, -0.98, 0.95), (0.9, -0.45, 1.0), bevel=0.015)
    # magazine rack on the counter's front: three tiers of leaning magazines on rails
    for t, z0 in enumerate((0.22, 0.44, 0.66)):
        C.box(P['Iron'], (-0.80, -0.985, z0 + 0.0), (0.80, -0.955, z0 + 0.05))
        for i in range(5):
            xc = -0.62 + 0.31 * i
            m = bmesh.new()
            C.box(m, (-0.135, -0.015, 0.0), (0.135, 0.015, 0.20))
            xform(m, Matrix.Translation((xc, -0.93, z0 + 0.02)) @ Matrix.Rotation(-0.26, 4, 'X'))
            C.merge(P['StripeA' if (i + t) % 2 == 0 else 'StripeB'], m)
    # colour band, cornice with its glowing trim, roof (flat top at 2.6)
    C.box(P['PanelA'], (-1.08, -0.88, 1.95), (1.08, 1.08, 2.18))
    C.box(W, (-1.10, -0.90, 2.18), (1.10, 1.10, 2.42))
    C.box(P['Glow'], (-1.12, -0.92, 2.27), (1.12, 1.12, 2.35))
    C.box(P['Roof'], (-1.2, -1.02, 2.42), (1.2, 1.2, 2.60), bevel=0.03)
    # striped awning over the counter, with a short valance
    n = 6
    for i in range(n):
        x0 = -0.96 + 1.92 * i / n
        x1 = -0.96 + 1.92 * (i + 1) / n
        role = 'PanelA' if i % 2 == 0 else 'White'
        C.bar(P[role], ((x0 + x1) / 2, -0.88, 1.93), ((x0 + x1) / 2, -1.185, 1.72), x1 - x0, 0.03)
        C.box(P[role], (x0, -1.20, 1.60), (x1, -1.17, 1.73))
    # posters on the sides
    for s in (-1, 1):
        C.box(P['StripeA'], (min(s * 1.05, s * 1.07), -0.2, 0.6), (max(s * 1.05, s * 1.07), 0.7, 1.7))
    finish('Kiosk', root, coll, P)
    summary(root)
    return root


# ======================================================================= WallLow / WallGarden
def band(bm, y0, y1, z0, z1):
    """A raised horizontal course along the whole module: its face, top, bottom and the two end slivers."""
    faces_box(bm, (-1.0, min(y0, y1), z0), (1.0, max(y0, y1), z1),
              skip=('+y',) if y1 < 0 else ('-y',))


def coping(bm, hy, z0, z1, ch=0.03):
    """Stone cap along X with chamfered long top edges (flat top, square ends so the piece can stretch)."""
    prof = [(-hy, z0), (hy, z0), (hy, z1 - ch), (hy - ch, z1), (-hy + ch, z1), (-hy, z1 - ch)]
    C.prism(bm, prof, 'X', -1.0, 1.0)


def wall_low():
    """2.0 x 1.05 x 0.45 low wall, stretched along X by the game to a whole wall's length (3-30 m): so only
    horizontal detail: three raised courses each side over a recessed core, a stone coping that overhangs 3 cm."""
    coll, root, P = start('WallLow')
    faces_box(P['Paint'], (-1.0, -0.18, 0.0), (1.0, 0.18, 0.95), skip=('-z',))
    for s in (-1, 1):
        for z0, z1 in ((0.0, 0.30), (0.34, 0.60), (0.64, 0.92)):
            band(P['Paint'], s * 0.17, s * 0.195, z0, z1)
    coping(P['Stone'], 0.225, 0.95, 1.05)
    finish('WallLow', root, coll, P)
    summary(root)
    return root


def wall_garden():
    """2.0 x 2.1 x 0.4 garden wall (stretched along X like WallLow): a stone plinth course, four raised courses
    each side, a stone coping with a flat top at 2.1 (climbable)."""
    coll, root, P = start('WallGarden')
    faces_box(P['Paint'], (-1.0, -0.165, 0.22), (1.0, 0.165, 2.0), skip=('-z',))
    faces_box(P['Stone'], (-1.0, -0.19, 0.0), (1.0, 0.19, 0.24), skip=('-z',))
    for s in (-1, 1):
        for z0, z1 in ((0.27, 0.66), (0.70, 1.09), (1.13, 1.52), (1.56, 1.95)):
            band(P['Paint'], s * 0.155, s * 0.18, z0, z1)
    coping(P['Stone'], 0.2, 2.0, 2.1)
    finish('WallGarden', root, coll, P)
    summary(root)
    return root


# ======================================================================= Statue
def statue():
    """1.6 x 1.6 x 3.6: a stone plinth 1.3 m high with a gold plaque on the front, and on it a stout cartoon
    cannoneer in a long coat and a tricorn hat, holding a cannonball up over his head in his right hand, the
    left fist on his hip, facing front (-Y). The figure is one Paint mesh (the game paints it gold, bronze,
    teal or marble)."""
    coll, root, P = start('Statue')
    S = P['Stone']
    loft(S, [ring(cham(0.8, c=0.08), 0.0), ring(cham(0.8, c=0.08), 0.18), ring(cham(0.76, c=0.06), 0.22),
             ring(cham(0.66, c=0.04), 0.22), ring(cham(0.66, c=0.04), 1.10), ring(cham(0.76, c=0.06), 1.10),
             ring(cham(0.78, c=0.07), 1.14), ring(cham(0.78, c=0.07), 1.27), ring(cham(0.74, c=0.05), 1.30)])
    plate(P['Gold'], rrect(0.0, 0.66, 0.84, 0.36, 0.06, 2), 'Y', -0.69, -0.655, bevel=0.012, cap='lo')
    F = P['Paint']
    # the figure's own round base
    C.lathe(F, [(1.30, 0.0), (1.30, 0.52), (1.36, 0.52), (1.40, 0.47), (1.40, 0.0)], 'Z', (0, 0, 0), 16, recalc=True)
    # boots and short legs
    for s in (-1, 1):
        C.box(F, (min(s * 0.04, s * 0.27), -0.24, 1.40), (max(s * 0.04, s * 0.27), 0.12, 1.58), bevel=0.05)
        C.tube(F, (s * 0.15, -0.03, 1.55), (s * 0.15, 0.0, 1.86), 0.11, sides=8)
    # coat (skirt flaring to the hem) and barrel chest, squashed front to back
    body = bmesh.new()
    C.lathe(body, [(1.70, 0.0), (1.70, 0.35), (1.84, 0.32), (2.0, 0.30), (2.16, 0.345), (2.32, 0.365),
                   (2.46, 0.335), (2.56, 0.22), (2.62, 0.11), (2.64, 0.0)], 'Z', (0, 0, 0), 14, recalc=True)
    C.lathe(body, [(1.97, 0.0), (1.97, 0.318), (2.06, 0.318), (2.06, 0.0)], 'Z', (0, 0, 0), 14, recalc=True)
    xform(body, Matrix.Diagonal((1.0, 0.8, 1.0, 1.0)))
    C.merge(F, body)
    C.box(F, (-0.07, -0.275, 1.985), (0.07, -0.235, 2.045))                     # buckle
    for z in (2.18, 2.31, 2.43):
        C.sphere(F, (0.0, -0.285 + (z - 2.18) * 0.04, z), 0.035, 6, 4)          # buttons
    # head: round, a big nose and a moustache
    C.sphere(F, (0.0, -0.02, 2.80), 0.21, 12, 8)
    C.sphere(F, (0.0, -0.22, 2.80), 0.065, 8, 5)
    for s in (-1, 1):
        C.sphere(F, (s * 0.085, -0.195, 2.725), 0.07, 8, 5, scale=(1.5, 0.6, 0.6))
    # tricorn: a crown and a rounded-triangle brim turned up all round, a point to the front
    C.lathe(F, [(2.88, 0.0), (2.88, 0.20), (3.05, 0.175), (3.10, 0.0)], 'Z', (0, -0.02, 0), 10, recalc=True)
    brim = bmesh.new()
    outl = []
    for k in range(24):
        t = 2 * math.pi * k / 24
        r = 0.31 * (1 + 0.18 * math.cos(3 * (t + math.pi / 2)))
        outl.append((r * math.cos(t), r * math.sin(t) - 0.02))
    plate(brim, outl, 'Z', 2.86, 2.92)
    for v in brim.verts:
        rad = math.hypot(v.co.x, v.co.y + 0.02)
        if rad > 0.17:
            v.co.z += 0.55 * (rad - 0.17)
    C.merge(F, brim)
    # right arm raised with the cannonball on the fist; left fist on the hip
    for s in (-1, 1):
        C.sphere(F, (s * 0.31, 0.0, 2.45), 0.13, 10, 6)
    C.tube_path(F, [(0.31, 0.0, 2.45), (0.43, -0.02, 2.78), (0.40, -0.02, 3.08)], [0.10, 0.085, 0.075], sides=8)
    C.sphere(F, (0.39, -0.02, 3.16), 0.095, 8, 6)
    C.sphere(F, (0.37, -0.02, 3.41), 0.19, 12, 8)
    C.tube_path(F, [(-0.31, 0.0, 2.45), (-0.52, 0.03, 2.22), (-0.34, -0.05, 2.06)], [0.10, 0.085, 0.075], sides=8)
    C.sphere(F, (-0.32, -0.06, 2.05), 0.09, 8, 6)
    finish('Statue', root, coll, P, kw={'Paint': {'angle': 50.0}})
    summary(root)
    return root


# ======================================================================= StatueBase
def statue_base():
    """4.6 x 4.6 x 1.4 junction monument plinth: two broad steps and a die with a capping slab, chamfered
    corners, a gold plaque on every side. The game stands a scaled Statue on its flat top at 1.4 m."""
    coll, root, P = start('StatueBase')
    rings = []
    for z, hw, c in ((0.0, 2.30, 0.34), (0.30, 2.30, 0.34), (0.35, 2.25, 0.32), (0.35, 1.95, 0.28),
                     (0.65, 1.95, 0.28), (0.70, 1.90, 0.26), (0.70, 1.52, 0.20), (1.20, 1.52, 0.20),
                     (1.20, 1.66, 0.22), (1.35, 1.66, 0.22), (1.40, 1.61, 0.20)):
        rings.append(ring(cham(hw, c=c), z))
    loft(P['Stone'], rings)

    def face(T):
        plate(T['Gold'], rrect(0.0, 0.95, 1.6, 0.34, 0.06, 1), 'Y', -1.555, -1.52, bevel=0.012, cap='lo')
        C.box(T['Gold'], (-1.3, -1.70, 1.255), (1.3, -1.66, 1.295))           # a gold line round the cap
    four(face, P)
    finish('StatueBase', root, coll, P)
    summary(root)
    return root


# ======================================================================= Island
def island():
    """7.5 x 7.5 traffic island 0.35 high: a rounded-square stone kerb with a chamfered edge, a grass top that
    sits 6 cm under the kerb at the rim and rises to 0.35 under the monument (walkable at 0.35), eight low flower
    clumps near the rim that stay under 0.35."""
    coll, root, P = start('Island')
    R = 1.6
    def rr(hw, r):
        return rrect(0, 0, 2 * hw, 2 * hw, r, 3)
    loft(P['Stone'], [ring(rr(3.75, R), 0.0), ring(rr(3.75, R), 0.29), ring(rr(3.69, R - 0.06), 0.35),
                      ring(rr(3.45, R - 0.30), 0.35), ring(rr(3.45, R - 0.30), 0.25)])
    g = P['Grass']
    loft(g, [ring(rr(3.45, R - 0.30), 0.29), ring(rr(2.6, 0.8), 0.35), [(0, 0, 0.35)]], cap_lo=False)
    for k in range(8):
        a = math.pi / 4 * k
        rad = 2.95 if k % 2 == 0 else 3.78
        cx, cy = rad * math.cos(a), rad * math.sin(a)
        C.lathe(P['PanelA'], [(0.27, 0.0), (0.27, 0.34), (0.325, 0.27), (0.35, 0.0)], 'Z', (cx, cy, 0), 6,
                phase=a, recalc=True)
    finish('Island', root, coll, P, kw={'Grass': {'smooth': False}})
    summary(root)
    return root


# ======================================================================= ClockTower
def clock_tower():
    """6 x 6 x 12 clock tower for City Hall's roof: a stone footing, a white shaft with corner pilasters and tall
    dark windows, a clock stage with a lit clock face in a gold ring on all four sides (dark hands and hour
    marks), a cornice, and a gold ogee cap with a bulb spire ending at exactly 12 m."""
    coll, root, P = start('ClockTower')
    W = P['White']
    C.box(P['Stone'], (-3.0, -3.0, 0.0), (3.0, 3.0, 0.5), bevel=0.06)
    # the shaft and the clock stage are open boxes (their tops and bottoms are hidden) cut into a grid, so the
    # vertex AO has points away from the pilasters (with only the corners, hidden in the pilasters, it greys out
    # whole walls)
    for (h, z0, z1, xs, zs) in ((2.5, 0.5, 7.0, (-2.18, 0.0, 2.18), (1.3, 3.5, 6.1)),
                                (2.6, 7.15, 9.55, (-2.33, 0.0, 2.33), (8.35,))):
        sh = bmesh.new()
        faces_box(sh, (-h, -h, z0), (h, h, z1), skip=('-z', '+z'))
        C.cut(sh, [(x, 0, 0) for x in xs], (1, 0, 0))
        C.cut(sh, [(0, y, 0) for y in xs], (0, 1, 0))
        C.cut(sh, [(0, 0, z) for z in zs], (0, 0, 1))
        C.merge(W, sh)
    C.box(W, (-2.8, -2.8, 6.9), (2.8, 2.8, 7.15), bevel=0.04)
    C.box(W, (-2.95, -2.95, 9.55), (2.95, 2.95, 9.9), bevel=0.06)
    for sx in (-1, 1):
        for sy in (-1, 1):
            C.box(W, (min(sx * 2.2, sx * 2.75), min(sy * 2.2, sy * 2.75), 0.5),
                  (max(sx * 2.2, sx * 2.75), max(sy * 2.2, sy * 2.75), 6.9), bevel=0.04)
            C.box(W, (min(sx * 2.35, sx * 2.82), min(sy * 2.35, sy * 2.82), 7.15),
                  (max(sx * 2.35, sx * 2.82), max(sy * 2.35, sy * 2.82), 9.55), bevel=0.04)

    def face(T):
        for x in (-0.6, 0.6):                                             # two tall round-ended windows
            plate(T['Dark'], rrect(x, 4.1, 0.62, 2.7, 0.3, 2), 'Y', -2.53, -2.5)
        C.box(T['Stone'], (-1.08, -2.62, 2.62), (1.08, -2.48, 2.75))         # sill
        cz = 8.35
        frame_loop(T['Gold'], circle(16, 1.12, 0.0, cz), circle(16, 0.98, 0.0, cz), 'Y', -2.74, -2.58)
        plate(T['Glow'], circle(16, 1.0, 0.0, cz), 'Y', -2.66, -2.58)
        for h in range(12):
            a = math.pi / 2 - 2 * math.pi * h / 12
            big = h % 3 == 0
            r0, r1 = (0.66, 0.9) if big else (0.76, 0.9)
            w = 0.11 if big else 0.06
            p0 = Vector((r0 * math.cos(a), -2.685, cz + r0 * math.sin(a)))
            p1 = Vector((r1 * math.cos(a), -2.685, cz + r1 * math.sin(a)))
            C.bar(T['Dark'], p0, p1, w, 0.05, up=(0, -1, 0))
        for ang, ln, w in ((math.radians(60), 0.5, 0.11), (math.radians(150), 0.78, 0.07)):   # 10:10
            p1 = Vector((ln * math.cos(ang), -2.70, cz + ln * math.sin(ang)))
            C.bar(T['Dark'], (0.0, -2.70, cz), p1, w, 0.04, up=(0, -1, 0))
        C.tube(T['Dark'], (0.0, -2.66, cz), (0.0, -2.75, cz), 0.07, sides=8)
    four(face, P)
    # gold ogee cap and the spire
    rings = []
    for z, hw in ((9.9, 2.55), (10.2, 2.72), (10.5, 2.55), (10.8, 2.0), (11.05, 1.25), (11.25, 0.62), (11.4, 0.26)):
        rings.append(ring(cham(hw, c=hw * 0.28), z))
    loft(P['Gold'], rings)
    C.lathe(P['Gold'], [(11.36, 0.0), (11.36, 0.18), (11.47, 0.25), (11.6, 0.21), (11.68, 0.09), (12.0, 0.0)],
            'Z', (0, 0, 0), 10, recalc=True)
    finish('ClockTower', root, coll, P, kw={'Gold': {'angle': 40.0}})
    summary(root)
    return root


# ======================================================================= Crane
def crane():
    """Flat-top tower crane: a square yellow lattice mast 2.4 x 2.4 on a concrete footing up to 28 m, the slewing
    unit and the white operator's cab (dark windows) from 28 to 30.8 m under the jib, a triangular lattice jib at
    30.8-32 m from x = -22 to +7 (long arm towards -X), a concrete counterweight under the +X end, a trolley at
    x = -15 with two cables down to a red hook block at about 19 m. An empty "Jib" marks the jib's -X tip."""
    coll, root, P = start('Crane')
    Y = P['Paint']
    C.box(P['Stone'], (-1.2, -1.2, 0.0), (1.2, 1.2, 0.4), bevel=0.05)
    a = 1.05
    z0, z1, nb = 0.4, 28.0, 12
    zs = [z0 + (z1 - z0) * i / nb for i in range(nb + 1)]
    corners = [(-a, -a), (a, -a), (a, a), (-a, a)]
    for (x, y) in corners:
        C.tube_path(Y, [(x, y, z) for z in zs], [0.14] * len(zs), sides=4, phase=math.pi / 4)
    for i, z in enumerate(zs):
        for k in range(4):
            (xa, ya), (xb, yb) = corners[k], corners[(k + 1) % 4]
            strut(Y, (xa, ya, z), (xb, yb, z), 0.06)
            if i < nb:
                if (i + k) % 2 == 0:
                    strut(Y, (xa, ya, z), (xb, yb, zs[i + 1]), 0.06)
                else:
                    strut(Y, (xb, yb, z), (xa, ya, zs[i + 1]), 0.06)
    # slewing ring, platform, cab and machinery housing, the jib's seat
    C.box(P['Dark'], (-1.12, -1.12, 28.0), (1.12, 1.12, 28.3), bevel=0.04)
    C.box(Y, (-1.2, -1.2, 28.3), (1.2, 1.2, 28.55), bevel=0.04)
    C.box(P['White'], (-1.18, -1.18, 28.55), (-0.05, 0.1, 30.5), bevel=0.06)
    C.box(P['Dark'], (-1.20, -1.02, 29.25), (-1.17, -0.08, 30.3))
    C.box(P['Dark'], (-1.02, -1.20, 29.25), (-0.2, -1.17, 30.3))
    C.box(P['Dark'], (-1.20, -1.02, 28.7), (-1.17, -0.08, 29.1))
    C.box(Y, (0.05, -1.1, 28.55), (1.15, 1.1, 30.3), bevel=0.05)
    C.box(Y, (-1.2, -0.9, 30.5), (1.2, 0.9, 30.8))
    # the jib: two bottom chords and a top chord, Warren bracing
    h = 0.085
    xa, xb, nj = -22.0, 7.0, 15
    xs = [xa + (xb - xa) * i / nj for i in range(nj + 1)]
    zb, zt = 30.8 + h, 32.0 - h
    yb = 0.6
    for y, z in ((-yb, zb), (yb, zb), (0.0, zt)):
        C.tube_path(Y, [(x, y, z) for x in xs], [0.12] * len(xs), sides=4, phase=math.pi / 4)
    X = lambda x: min(max(x, xa + 0.05), xb - 0.05)     # keeps the bracing's ends inside the jib's length
    for i, x0 in enumerate(xs):
        x = X(x0)
        strut(Y, (x, -yb, zb), (x, yb, zb), 0.05)
        if i < nj:
            xn = X(xs[i + 1])
            for y in (-yb, yb):
                if i % 2 == 0:
                    strut(Y, (x, y, zb), (xn, 0.0, zt), 0.05)
                else:
                    strut(Y, (x, 0.0, zt), (xn, y, zb), 0.05)
    # counter-jib: walkway, winch house, concrete counterweights hanging under the +X end
    C.box(P['Dark'], (1.2, -0.52, 30.86), (6.9, 0.52, 30.92))
    C.box(Y, (2.0, -0.5, 30.92), (3.6, 0.5, 31.55), bevel=0.04)
    for k in range(3):
        x0 = 4.95 + 0.67 * k
        C.box(P['Stone'], (x0, -1.0, 28.9), (x0 + 0.62, 1.0, 30.78), bevel=0.04)
    # trolley, cables and the hook block
    C.box(P['Dark'], (-15.5, -0.7, 30.45), (-14.5, 0.7, 30.8), bevel=0.03)
    for x in (-15.2, -14.8):
        C.tube(P['Dark'], (x, 0.0, 30.45), (x, 0.0, 19.55), 0.03, sides=4)
    C.box(P['PanelB'], (-15.4, -0.28, 18.9), (-14.6, 0.28, 19.6), bevel=0.05)
    sweep(P['Iron'], [(-15.0, 0.0, 18.92), (-15.0, 0.0, 18.5), (-15.05, 0.0, 18.32), (-15.2, 0.0, 18.24),
                      (-15.34, 0.0, 18.3), (-15.38, 0.0, 18.45)], (0, 1, 0),
          [(-0.05, -0.05), (0.05, -0.05), (0.05, 0.05), (-0.05, 0.05)])
    finish('Crane', root, coll, P, kw={'Paint': {'smooth': False}})
    C.empty('Jib', (-22.0, 0.0, 31.4), root, coll, 1.0, 'SINGLE_ARROW')
    summary(root)
    return root


# ======================================================================= SignPylon
def sign_pylon():
    """3.2 x 0.8 x 11 roadside pylon: a concrete footing, two metal poles with cross ties, a 3.4 m sign box at the
    top (white frame, both faces lit, a white star and a white band on each face, no text) and a small gold star
    on top reaching 11 m."""
    coll, root, P = start('SignPylon')
    C.box(P['Stone'], (-1.3, -0.4, 0.0), (1.3, 0.4, 0.35), bevel=0.05)
    for x in (-0.75, 0.75):
        C.box(P['Metal'], (x - 0.25, -0.25, 0.35), (x + 0.25, 0.25, 0.45), bevel=0.02)
        C.tube(P['Metal'], (x, 0.0, 0.45), (x, 0.0, 7.05), 0.16, sides=10)
    for z in (3.0, 5.2):
        C.bar(P['Metal'], (-0.75, 0.0, z), (0.75, 0.0, z), 0.12, 0.16)
    cz = 8.7
    frame_loop(P['White'], rrect(0, cz, 3.2, 3.4, 0.25, 3), rrect(0, cz, 2.92, 3.12, 0.12, 3), 'Y', -0.3, 0.3)
    plate(P['Glow'], rrect(0, cz, 2.94, 3.14, 0.12, 3), 'Y', -0.22, 0.22)
    for s in (-1, 1):
        lo, hi = (-0.25, -0.22) if s < 0 else (0.22, 0.25)
        plate(P['White'], star(5, 0.95, 0.42, 0.0, 8.95), 'Y', lo, hi)
        plate(P['White'], rrect(0, 7.7, 2.3, 0.36, 0.1, 2), 'Y', lo, hi)
    C.box(P['Metal'], (-0.05, -0.05, 10.35), (0.05, 0.05, 10.5))
    plate(P['Gold'], star(5, 0.33, 0.15, 0.0, 11.0 - 0.33), 'Y', -0.07, 0.07, bevel=0.015, cap='both')
    finish('SignPylon', root, coll, P)
    summary(root)
    return root


# ======================================================================= GateArch
def gate_arch():
    """23 x 1 x 7 market gate across a street: two red posts on stone plinths with gold bands and lanterns, a
    beam at 5.4 m (open below it between the posts), a 9 m lit sign in the middle, gold brackets, roofs on
    each side with gold ridges and gold finials topping out at 7 m."""
    coll, root, P = start('GateArch')
    for s in (-1, 1):
        x0, x1 = sorted((s * 10.5, s * 11.5))
        C.box(P['Stone'], (x0, -0.5, 0.0), (x1, 0.5, 0.4), bevel=0.05)
        C.box(P['Paint'], (x0 + 0.05, -0.35, 0.4), (x1 - 0.05, 0.35, 6.2), bevel=0.05)
        for z in (1.1, 4.75):
            C.box(P['Gold'], (x0 + 0.02, -0.37, z), (x1 - 0.02, 0.37, z + 0.16))
        xc = s * 11.0
        for sy in (-1, 1):                                                # a lantern on each face of the post
            y0, y1 = sorted((sy * 0.35, sy * 0.5))
            C.box(P['Iron'], (xc - 0.03, y0, 4.05), (xc + 0.03, y1, 4.1))     # the bracket
            C.box(P['Gold'], (xc - 0.14, y0, 3.88), (xc + 0.14, y1, 3.96))
            C.box(P['Glow'], (xc - 0.11, y0 + 0.02, 3.55), (xc + 0.11, y1 - 0.01, 3.88))
            C.box(P['Gold'], (xc - 0.08, y0 + 0.04, 3.5), (xc + 0.08, y1 - 0.03, 3.55))
        # upper beam and roof on this side, with a gold ridge and finial
        xi, xo = sorted((s * 4.5, s * 11.5))
        C.box(P['Paint'], (xi, -0.35, 6.2), (xo, 0.35, 6.5), bevel=0.04)
        prof = [(-0.5, 6.5), (0.5, 6.5), (0.5, 6.58), (0.18, 6.82), (-0.18, 6.82), (-0.5, 6.58)]
        C.prism(P['Roof'], prof, 'X', *sorted((s * 4.55, s * 11.5)))
        r0, r1 = sorted((s * 4.55, s * 11.2))
        C.box(P['Gold'], (r0, -0.2, 6.8), (r1, 0.2, 6.86))
        C.lathe(P['Gold'], [(6.8, 0.0), (6.8, 0.07), (6.86, 0.1), (6.94, 0.09), (7.0, 0.0)], 'Z',
                (s * 11.2, 0, 0), 8, recalc=True)
        for xb in (5.6, 7.1, 8.6, 10.0):                                  # brackets between the beams
            C.box(P['Gold'], (s * xb - 0.12, -0.27, 5.72), (s * xb + 0.12, 0.27, 6.2))
    C.box(P['Paint'], (-10.55, -0.3, 5.4), (10.55, 0.3, 5.72), bevel=0.04)
    # the sign: white frame, lit on both faces, white stars at its ends, a gold crest strip on top
    C.box(P['White'], (-4.5, -0.24, 5.72), (4.5, 0.24, 6.88), bevel=0.04)
    for lo, hi in ((-0.27, -0.24), (0.24, 0.27)):
        plate(P['Glow'], rrect(0, 6.3, 8.7, 0.98, 0.1, 2), 'Y', lo, hi)
        for sx in (-1, 1):
            plate(P['White'], star(5, 0.34, 0.15, sx * 3.75, 6.28), 'Y', *((lo - 0.02, lo) if lo < 0 else (hi, hi + 0.02)))
    C.box(P['Gold'], (-4.55, -0.27, 6.88), (4.55, 0.27, 6.96))
    finish('GateArch', root, coll, P)
    summary(root)
    return root


# ======================================================================= Obelisk
def obelisk():
    """2.2 x 2.2 x 14 obelisk: three stone steps to 1.2 m with a gold plaque on the front, a tapering white shaft,
    a gold pyramid tip at exactly 14 m."""
    coll, root, P = start('Obelisk')
    rings = []
    for z, hw in ((0.0, 1.10), (0.36, 1.10), (0.40, 1.06), (0.40, 0.90), (0.76, 0.90), (0.80, 0.86),
                  (0.80, 0.72), (1.16, 0.72), (1.20, 0.68)):
        rings.append(ring(cham(hw, c=0.05), z))
    loft(P['Stone'], rings)
    loft(P['White'], [ring(cham(0.55), 1.2), ring(cham(0.545), 1.7), ring(cham(0.38), 12.9)])
    loft(P['Gold'], [ring(cham(0.41), 12.86), ring(cham(0.41), 12.94), [(0.0, 0.0, 14.0)]])
    C.box(P['Gold'], (-0.42, -0.74, 0.88), (0.42, -0.715, 1.1))
    finish('Obelisk', root, coll, P, kw={'White': {'smooth': False}, 'Gold': {'smooth': False}})
    summary(root)
    return root


# ======================================================================= Billboard
def billboard():
    """9 x 0.6 x 4.5 roof billboard: three iron legs with back braces and a catwalk, a board from 1.4 to 4.5 m in
    a glowing frame, and on both faces a flat cartoon picture (no text): a cannon firing a ball into a burst."""
    coll, root, P = start('Billboard')
    I = P['Iron']
    for x in (-3.2, 0.0, 3.2):
        C.box(I, (x - 0.18, -0.25, 0.0), (x + 0.18, 0.3, 0.04))
        C.box(I, (x - 0.1, -0.05, 0.04), (x + 0.1, 0.12, 1.5))
        C.bar(I, (x, 0.24, 0.04), (x, 0.08, 1.2), 0.08, 0.07)
    C.box(I, (-4.4, -0.3, 1.2), (4.4, -0.02, 1.27))
    C.box(I, (-4.3, -0.05, 1.27), (4.3, 0.12, 1.42))
    cz = 2.95
    frame_loop(P['Glow'], rrect(0, cz, 9.0, 3.1, 0.1, 1), rrect(0, cz, 8.7, 2.8, 0.05, 1), 'Y', -0.16, 0.16)
    plate(P['StripeA'], rrect(0, cz, 8.72, 2.82, 0.05, 1), 'Y', -0.12, 0.12)

    def art(s):
        """One face: s = -1 the front (-Y), +1 the back (mirrored in X so it reads the same from behind)."""
        def L(k):
            a, b = 0.12 + 0.015 * k, 0.12 + 0.015 * (k + 1)
            return (-b, -a) if s < 0 else (a, b)
        m = (lambda pts: pts) if s < 0 else (lambda pts: [(-x, z) for (x, z) in reversed(pts)])
        plate(P['StripeB'], m(star(12, 1.3, 0.86, 1.7, cz)), 'Y', *L(0))
        # the cannon's barrel, its muzzle ring, speed lines
        A, B = Vector((-3.6, 2.25)), Vector((-0.95, 3.12))
        d = (B - A).normalized()
        n = Vector((-d.y, d.x))
        barrel = [A - n * 0.30, B - n * 0.21, B + n * 0.21, A + n * 0.30]
        plate(P['White'], m([(p.x, p.y) for p in barrel]), 'Y', *L(0))
        Bm = B + d * 0.02
        ringq = [Bm - n * 0.29 - d * 0.22, Bm - n * 0.29, Bm + n * 0.29, Bm + n * 0.29 - d * 0.22]
        plate(P['White'], m([(p.x, p.y) for p in ringq]), 'Y', *L(1))
        for zc, x0 in ((3.32, -0.55), (3.0, -0.35), (2.68, -0.55)):
            plate(P['White'], m(rrect((x0 + 0.3) / 2, zc, 0.3 - x0, 0.09, 0.04, 1)), 'Y', *L(0))
        plate(P['White'], m(circle(16, 0.46, 1.7, cz)), 'Y', *L(1))
        plate(P['StripeB'], m(circle(14, 0.56, -3.0, 2.17)), 'Y', *L(1))
        plate(P['White'], m(circle(8, 0.16, -3.0, 2.17)), 'Y', *L(2))
    art(-1)
    art(1)
    finish('Billboard', root, coll, P, kw={'StripeA': {'smooth': False}, 'StripeB': {'smooth': False},
                                           'White': {'smooth': False}})
    summary(root)
    return root


# ======================================================================= vehicles (session 18)
def wheel(tyre, hub, x_in, x_out, yc, r, segs=12):
    """A chunky tyre standing on z = 0 between x_in and x_out (x_out its outer face): a closed ring with a
    rounded tread (a vertex straight down, so it touches the ground exactly), and a hub filling its hole with a
    cap nut, recessed a little from the outer face."""
    s = 1.0 if x_out > x_in else -1.0
    xc, hw = (x_in + x_out) / 2, abs(x_out - x_in) / 2
    ri, c = r * 0.56, min(hw * 0.45, r * 0.2)
    C.lathe(tyre, [(-hw, ri), (-hw, r - c), (-hw + c, r), (hw - c, r), (hw, r - c), (hw, ri)], 'X',
            (xc, yc, r), segs, closed=True, recalc=True)
    C.tube(hub, (xc, yc, r), (x_out - s * 0.035, yc, r), ri * 1.02, sides=10)
    C.tube(hub, (x_out - s * 0.035, yc, r), (x_out - s * 0.005, yc, r), ri * 0.38, ri * 0.3, sides=6)


def fit_box(parts, mn, mx):
    """Maps every vertex of every part so their joint bounds are exactly mn..mx (for the lumpy pieces)."""
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for bm in parts.values():
        for v in bm.verts:
            lo = Vector((min(lo.x, v.co.x), min(lo.y, v.co.y), min(lo.z, v.co.z)))
            hi = Vector((max(hi.x, v.co.x), max(hi.y, v.co.y), max(hi.z, v.co.z)))
    mn, mx = Vector(mn), Vector(mx)
    for bm in parts.values():
        for v in bm.verts:
            v.co = Vector([mn[i] + (v.co[i] - lo[i]) * (mx[i] - mn[i]) / (hi[i] - lo[i]) for i in range(3)])
    return lo, hi


def truck():
    """3.0 x 8.5 x 2.9 cartoon box truck, front -Y: a rounded cab-over cab (the parked car's colour, with a band
    of it along the cargo box) with a big sloped windscreen and side windows, a tall cargo box (second colour)
    whose peak reaches forward over the cab roof, six chunky wheels (one axle front, two back), a grille,
    round headlights, bumpers, mirrors on arms (they set the width), a fuel tank, side guards, rear door bars and
    tail lights. From above: the cab's bonnet and windscreen in front of a long pale box."""
    coll, root, P = start('Truck')
    # cab: a side profile (y, z) with the front wheel's arch, extruded across X, its sides rounded by the bevel
    fy, ar = -3.05, 0.62
    prof = [(-1.86, 0.52), (-2.43, 0.52)]
    for k in range(1, 6):
        a = math.pi * k / 6
        prof.append((fy + ar * math.cos(a), 0.52 + ar * math.sin(a)))
    prof += [(-3.67, 0.52), (-4.08, 0.52), (-4.12, 1.30), (-4.05, 1.45), (-3.92, 1.52), (-3.56, 2.34),
             (-3.45, 2.47), (-3.27, 2.54), (-1.86, 2.54)]
    C.prism(P['Paint'], prof, 'X', -1.32, 1.32, bevel=0.1, segs=2)
    # windscreen on the sloped face, side windows
    B, T = Vector((-3.92, 1.52)), Vector((-3.56, 2.34))
    d = (T - B).normalized()
    n = Vector((-d.y, d.x))                         # forward and up, out of the face
    b1, t1 = B + d * 0.07, T - d * 0.07
    C.prism(P['Glass'], [tuple(b1 - n * 0.01), tuple(t1 - n * 0.01), tuple(t1 + n * 0.025),
                         tuple(b1 + n * 0.025)], 'X', -1.1, 1.1)
    for s in (-1, 1):
        lo, hi = sorted((s * 1.31, s * 1.335))
        plate(P['Glass'], [(-3.73, 1.58), (-2.22, 1.58), (-2.22, 2.36), (-3.39, 2.36)], 'X', lo, hi)
    # grille, headlights, front bumper
    C.box(P['Metal'], (-0.72, -4.16, 0.70), (0.72, -4.07, 1.14), bevel=0.03)
    for z in (0.81, 0.92, 1.03):
        C.box(P['Metal'], (-0.66, -4.19, z - 0.025), (0.66, -4.15, z + 0.025))
    for x in (-0.98, 0.98):
        C.tube(P['White'], (x, -4.06, 0.94), (x, -4.18, 0.94), 0.15, sides=12)
        C.tube(P['Metal'], (x, -4.07, 0.94), (x, -4.15, 0.94), 0.19, sides=12)
    C.box(P['Metal'], (-1.30, -4.25, 0.30), (1.30, -3.98, 0.62), bevel=0.06)
    # mirrors on arms: the widest point (x +-1.5)
    for s in (-1, 1):
        C.bar(P['Metal'], (s * 1.26, -3.70, 1.78), (s * 1.44, -3.84, 1.86), 0.05, 0.05)
        C.box(P['Metal'], (min(s * 1.40, s * 1.50), -3.92, 1.52), (max(s * 1.40, s * 1.50), -3.80, 2.06), bevel=0.02)
    # cargo box: a prism with the peak over the cab, top at exactly 2.9
    cargo = [(-1.76, 1.06), (4.12, 1.06), (4.12, 2.90), (-2.62, 2.90), (-2.80, 2.80), (-2.80, 2.66),
             (-2.68, 2.58), (-1.76, 2.58)]
    C.prism(P['PanelB'], cargo, 'X', -1.42, 1.42, bevel=0.08, segs=2)
    for s in (-1, 1):                                       # the cab's colour in a band along the box
        lo, hi = sorted((s * 1.41, s * 1.445))
        plate(P['Paint'], [(-1.55, 1.30), (3.92, 1.30), (3.92, 1.52), (-1.55, 1.52)], 'X', lo, hi)
    # chassis, fuel tank, side guards
    C.box(P['Metal'], (-0.85, -1.95, 0.50), (0.85, 3.95, 1.06))
    C.tube(P['Metal'], (-1.08, -1.55, 0.78), (-1.08, -0.55, 0.78), 0.24, sides=10)
    for s in (-1, 1):
        for z in (0.56, 0.80):
            C.box(P['Metal'], (min(s * 1.22, s * 1.30), -2.36, z), (max(s * 1.22, s * 1.30), 1.32, z + 0.09))
    # rear: bumper, door seam and lock bars, tail lights on the bumper
    C.box(P['Metal'], (-1.30, 4.02, 0.38), (1.30, 4.25, 0.66), bevel=0.05)
    for x, w in ((0.0, 0.03), (-0.66, 0.025), (0.66, 0.025), (-1.24, 0.025), (1.24, 0.025)):
        C.box(P['Metal'], (x - w, 4.10, 1.16), (x + w, 4.17, 2.80))
    for z in (1.12, 2.80):
        C.box(P['Metal'], (-1.30, 4.10, z), (1.30, 4.16, z + 0.05))
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.92, s * 1.22))
        C.box(P['White'], (x0, 4.06, 0.66), (x1, 4.20, 0.80), bevel=0.02)
    # wheels: one axle under the cab, a tandem under the box
    for yc in (fy, 1.95, 3.12):
        for s in (-1, 1):
            wheel(P['Dark'], P['Metal'], s * 0.98, s * 1.40, yc, 0.52)
    finish('Truck', root, coll, P, order=['Paint', 'PanelB', 'Glass', 'Dark', 'Metal', 'White'],
           names={'Paint': 'Cab', 'PanelB': 'Cargo', 'Glass': 'Windows', 'Dark': 'Tyres', 'Metal': 'Trim',
                  'White': 'Lights'},
           kw={'Paint': {'angle': 40.0}, 'PanelB': {'angle': 40.0}, 'Dark': {'angle': 50.0}})
    summary(root)
    return root


def police_car():
    """2.1 x 4.4 x 1.5 cartoon black-and-white patrol car, front -Y: a rounded body lofted along Y (the bonnet and
    front wings and the boot and rear wings dark, the doors white), a glass cabin with a white roof and white
    door pillars, round wheels standing proud of the body, dark mirrors (they set the width), a push bar in
    front, white headlights, red tail lights and a red and blue light bar on the roof (top at 1.5). No text."""
    coll, root, P = start('PoliceCar')
    # body: one closed loft of rounded cross-sections (x, z) along Y, then split by where each face lies
    def section(y, hw, zb, zt):
        r = min(0.16, (zt - zb) / 2 - 0.01)
        return [(a, y, b) for (a, b) in reversed(rrect(0.0, (zb + zt) / 2, 2 * hw, zt - zb, r, 2))]
    stations = [(-2.08, 0.84, 0.38, 0.62), (-2.00, 0.91, 0.30, 0.72), (-1.78, 0.93, 0.28, 0.80),
                (-0.95, 0.93, 0.28, 0.86), (0.0, 0.94, 0.28, 0.88), (1.00, 0.93, 0.28, 0.87),
                (1.85, 0.93, 0.28, 0.84), (2.12, 0.90, 0.30, 0.76), (2.20, 0.82, 0.38, 0.64)]
    body = bmesh.new()
    faces = loft(body, [section(*st) for st in stations])
    bmesh.ops.recalc_face_normals(body, faces=body.faces[:])
    door = lambda f: -0.95 < f.calc_center_median().y < 1.0
    split_faces(body, [(P['White'], door), (P['Dark'], lambda f: True)])
    # cabin: glass walls sloping in, a white roof, white door pillars
    def deck(z, hw, hd, cy, c):
        return [(x, y + cy, z) for (x, y) in cham(hw, hd, c)]
    g = bmesh.new()
    loft(g, [deck(0.84, 0.86, 1.02, 0.06, 0.26), deck(1.20, 0.74, 0.62, 0.12, 0.18)])
    bmesh.ops.recalc_face_normals(g, faces=g.faces[:])
    C.merge(P['Glass'], g)
    rf = bmesh.new()
    loft(rf, [deck(1.19, 0.77, 0.65, 0.12, 0.19), deck(1.27, 0.77, 0.65, 0.12, 0.19),
              deck(1.30, 0.72, 0.60, 0.12, 0.16)])
    bmesh.ops.recalc_face_normals(rf, faces=rf.faces[:])
    C.merge(P['White'], rf)
    for s in (-1, 1):
        C.bar(P['White'], (s * 0.875, 0.16, 0.86), (s * 0.755, 0.16, 1.20), 0.14, 0.05)
    # light bar: a metal base, the red half (-X) and the blue half (+X), a divider; top at exactly 1.5
    C.box(P['Metal'], (-0.62, -0.03, 1.29), (0.62, 0.27, 1.35), bevel=0.015)
    C.box(P['PanelA'], (-0.60, -0.02, 1.33), (-0.04, 0.26, 1.50), bevel=0.04)
    C.box(P['PanelB'], (0.04, -0.02, 1.33), (0.60, 0.26, 1.50), bevel=0.04)
    C.box(P['Metal'], (-0.045, 0.02, 1.33), (0.045, 0.22, 1.45))
    # mirrors: the widest point (x +-1.05)
    for s in (-1, 1):
        C.bar(P['Dark'], (s * 0.86, -0.80, 0.90), (s * 0.98, -0.84, 0.94), 0.05, 0.04)
        C.box(P['Dark'], (min(s * 0.95, s * 1.05), -0.92, 0.86), (max(s * 0.95, s * 1.05), -0.80, 1.00),
              bevel=0.015)
    # push bar (the front at y -2.2), grille, headlights, tail lights
    for x in (-0.44, 0.44):
        C.box(P['Metal'], (x - 0.04, -2.20, 0.26), (x + 0.04, -2.12, 0.80), bevel=0.012)
        C.box(P['Metal'], (x - 0.03, -2.14, 0.42), (x + 0.03, -1.98, 0.48))
    for z in (0.40, 0.64):
        C.box(P['Metal'], (-0.56, -2.20, z), (0.56, -2.13, z + 0.08), bevel=0.012)
    C.box(P['Metal'], (-0.30, -2.07, 0.44), (0.30, -2.02, 0.58))
    for x in (-0.62, 0.62):
        C.tube(P['White'], (x, -1.95, 0.58), (x, -2.06, 0.58), 0.09, sides=10)
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.50, s * 0.80))
        C.box(P['PanelA'], (x0, 2.10, 0.52), (x1, 2.18, 0.64), bevel=0.012)
    # wheels proud of the body
    for yc in (-1.36, 1.40):
        for s in (-1, 1):
            wheel(P['Iron'], P['Metal'], s * 0.76, s * 1.00, yc, 0.33)
    finish('PoliceCar', root, coll, P, order=['White', 'Dark', 'Glass', 'Iron', 'Metal', 'PanelA', 'PanelB'],
           names={'White': 'BodyWhite', 'Dark': 'BodyDark', 'Glass': 'Windows', 'Iron': 'Tyres', 'Metal': 'Trim',
                  'PanelA': 'LightA', 'PanelB': 'LightB'},
           kw={'White': {'angle': 40.0}, 'Dark': {'angle': 40.0}, 'Glass': {'angle': 40.0}})
    summary(root)
    return root


# ======================================================================= Sandbags (session 18)
def bag(bm, centre, size, rng, tilt=0.06):
    """One fat cartoon sandbag: a low-poly sphere pushed towards a box (pillowy), its bottom flattened and its
    top a little slumped, turned and tipped a few degrees by rng."""
    lx, ly, lz = size
    tmp = bmesh.new()
    bmesh.ops.create_uvsphere(tmp, u_segments=8, v_segments=5, radius=1.0)
    for v in tmp.verts:
        p = v.co
        q = [math.copysign(abs(c) ** 0.55, c) for c in p]
        z = q[2] * (0.78 if q[2] < 0 else 1.0)
        z -= 0.10 * (1 - min(1.0, abs(q[0])))  if q[2] > 0 else 0.0   # the middle of the top sags
        v.co = Vector((q[0] * lx / 2, q[1] * ly / 2, z * lz / 2))
    R = (Matrix.Rotation(rng.uniform(-0.07, 0.07), 4, 'Z') @ Matrix.Rotation(rng.uniform(-tilt, tilt), 4, 'X') @
         Matrix.Rotation(rng.uniform(-tilt, tilt), 4, 'Y'))
    xform(tmp, Matrix.Translation(Vector(centre)) @ R)
    C.merge(bm, tmp)


def sandbags():
    """3.0 x 0.8 x 1.1 checkpoint wall of fat sandbags, long along X (the game stretches it along walls of 2-4 m):
    two lines of five in the bottom row, two lines staggered by half a bag in the middle (half bags at the ends),
    one line of five fat bags on top, each a little turned and slumped (seeded), a tied-off tuft in the joints
    (second colour). Fitted to its box at the end."""
    import random
    rng = random.Random(1804)
    coll, root, P = start('Sandbags')
    rows = [  # (z centre, height, [(y, depth)], [(x centre, length)])
        (0.21, 0.44, [(-0.20, 0.46), (0.20, 0.46)], [(-1.2 + 0.6 * i, 0.66) for i in range(5)]),
        (0.55, 0.40, [(-0.17, 0.42), (0.17, 0.42)],
         [(-1.34, 0.36)] + [(-0.9 + 0.6 * i, 0.66) for i in range(4)] + [(1.34, 0.36)]),
        (0.88, 0.42, [(0.0, 0.62)], [(-1.2 + 0.6 * i, 0.64) for i in range(5)]),
    ]
    for r, (zc, h, lines, bags) in enumerate(rows):
        for li, (y, dep) in enumerate(lines):
            for bi, (x, ln) in enumerate(bags):
                j = lambda a: rng.uniform(-a, a)
                size = (ln * (1 + j(0.04)), dep * (1 + j(0.04)), h * (1 + j(0.05)))
                c = (x + j(0.02), y + j(0.015), zc + j(0.015) - 0.01 * r)
                bag(P['Paint'], c, size, rng)
                # the tied-off end, in the joint on one side (alternating), pointing along the bag
                if ln > 0.5 or abs(x) < 1.2:
                    s = 1 if (bi + r + li) % 2 == 0 else -1
                    if abs(x) > 1.0:                        # the wall's end bags tie off inwards
                        s = -1 if x > 0 else 1
                    e = Vector((c[0] + s * size[0] * 0.46, c[1] + j(0.05), c[2] + size[2] * 0.08))
                    C.tube(P['PanelB'], e - Vector((s * 0.05, 0, 0)), e + Vector((s * 0.05, 0, 0.02)),
                           0.055, 0.03, sides=5, phase=rng.uniform(0, 1))
    fit_box(P, (-1.5, -0.4, 0.0), (1.5, 0.4, 1.1))
    finish('Sandbags', root, coll, P, order=['Paint', 'PanelB'], names={'Paint': 'Bags', 'PanelB': 'Ties'},
           kw={'Paint': {'angle': 60.0}})
    summary(root)
    return root


BUILDERS = {'BusShelter': bus_shelter, 'Kiosk': kiosk, 'WallLow': wall_low, 'WallGarden': wall_garden,
            'Statue': statue, 'StatueBase': statue_base, 'Island': island, 'ClockTower': clock_tower,
            'Crane': crane, 'SignPylon': sign_pylon, 'GateArch': gate_arch, 'Obelisk': obelisk,
            'Billboard': billboard, 'Truck': truck, 'PoliceCar': police_car, 'Sandbags': sandbags}


def build(which=None):
    roots = []
    for name in (which or WHICH):
        roots.append(BUILDERS[name]())
    return roots


if __name__ == '__main__':
    build()
