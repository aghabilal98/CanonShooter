# Ground pickups for Cannon City (MedKit, Bandage, Grenade, Vest, AmmoBox; session 18: Smoke, Sticky, and the
# Skateboard the fighters ride; later Bazooka, Impulse, FireBomb, Flash), built with ccprops.
# Same conventions as build_props.py: Z up, front = -Y, sizes in real metres (the game draws pickups at
# pickupScale 1.8), one root empty per item with its meshes as DIRECT children (one level, so the plain
# ccprops.export_fbx is enough), one colour role per mesh after "__". Each item is recentred so the root's
# origin is the middle of its bounding box (the game spins and bobs pickups about that point).
# Run through make_items.py (build, AO bake, export, .blend, contact sheet), or alone:
#   blender -b --factory-startup --python build_items.py          (builds every item in WHICH)
import sys, importlib, math, bmesh, bpy
from mathutils import Vector, Matrix
SCR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Tools\Blender"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import ccprops as C
importlib.reload(C)

ITEMS = ('MedKit', 'Bandage', 'Grenade', 'Vest', 'AmmoBox', 'Smoke', 'Sticky', 'Skateboard', 'Bazooka', 'Impulse',
         'FireBomb', 'Flash')
WHICH = globals().get('WHICH', ITEMS)


# ======================================================================= helpers
def P3(axis, a, b, w):
    if axis == 'X':
        return Vector((w, a, b))
    if axis == 'Y':
        return Vector((a, w, b))
    return Vector((a, b, w))


def plate(bm, outline, axis, lo, hi, bevel=0.0, segs=1, cap='hi'):
    """Extruded 2D outline (like ccprops.prism) whose bevel rounds only the outer cap ('lo', 'hi' or 'both')."""
    A = [bm.verts.new(P3(axis, a, b, lo)) for (a, b) in outline]
    B = [bm.verts.new(P3(axis, a, b, hi)) for (a, b) in outline]
    n = len(outline)
    fa, fb = bm.faces.new(A), bm.faces.new(B)
    faces = [fa, fb]
    for j in range(n):
        jn = (j + 1) % n
        faces.append(bm.faces.new((A[j], A[jn], B[jn], B[j])))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    if bevel > 0:
        caps = {'lo': [fa], 'hi': [fb], 'both': [fa, fb]}[cap]
        edges = list({e for f in caps for e in f.edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=segs, profile=0.5,
                        affect='EDGES', clamp_overlap=True)


def plus(w, s):
    """A plus sign: arms 2w wide, 2s across."""
    return [(w, -s), (w, -w), (s, -w), (s, w), (w, w), (w, s), (-w, s), (-w, w), (-s, w), (-s, -w), (-w, -w),
            (-w, -s)]


def sym(right):
    """Full outline from its right half, listed from the bottom middle (x=0) up to the top middle (x=0)."""
    return list(right) + [(-x, z) for (x, z) in reversed(right[1:-1])]


def rrect(cx, cy, w, h, r, seg=3):
    pts = []
    for sx, sy, a0 in ((1, -1, -90), (1, 1, 0), (-1, 1, 90), (-1, -1, 180)):
        ccx, ccy = cx + sx * (w / 2 - r), cy + sy * (h / 2 - r)
        for k in range(seg + 1):
            a = math.radians(a0 + 90 * k / seg)
            pts.append((ccx + r * math.cos(a), ccy + r * math.sin(a)))
    return pts


def ellipse(n, a, b, phase=0.0):
    return [(a * math.cos(2 * math.pi * j / n + phase), b * math.sin(2 * math.pi * j / n + phase)) for j in range(n)]


def frame_loop(bm, outer, inner, axis, lo, hi):
    """A closed band of rectangular section that follows a loop: outer/inner outlines (same count), lo..hi."""
    rings = [[bm.verts.new(P3(axis, a, b, w)) for (a, b) in pts]
             for (pts, w) in ((outer, lo), (outer, hi), (inner, hi), (inner, lo))]
    n = len(outer)
    faces = []
    for k in range(4):
        R0, R1 = rings[k], rings[(k + 1) % 4]
        for j in range(n):
            jn = (j + 1) % n
            faces.append(bm.faces.new((R0[j], R0[jn], R1[jn], R1[j])))
    bmesh.ops.recalc_face_normals(bm, faces=faces)


def sweep(bm, pts, side, section, scales=None, caps=True):
    """A section swept along a path that lies in the plane normal to `side`. section = [(u, v)]: u along
    side, v along the path's in-plane normal (mitred at bends so the thickness holds). scales = (su, sv) per
    point, or None."""
    pts = [Vector(p) for p in pts]
    side = Vector(side).normalized()
    n = len(pts)
    rings = []
    for i, p in enumerate(pts):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
            k = 1.0
        elif i == n - 1:
            t = (pts[-1] - pts[-2]).normalized()
            k = 1.0
        else:
            t0 = (pts[i] - pts[i - 1]).normalized()
            t1 = (pts[i + 1] - pts[i]).normalized()
            t = (t0 + t1).normalized()
            k = 1.0 / max(0.55, side.cross(t).normalized().dot(side.cross(t0).normalized()))
        nrm = side.cross(t).normalized()
        su, sv = scales[i] if scales else (1.0, 1.0)
        rings.append([bm.verts.new(p + side * u * su + nrm * v * sv * k) for (u, v) in section])
    faces = []
    m = len(section)
    for A, B in zip(rings, rings[1:]):
        for j in range(m):
            jn = (j + 1) % m
            faces.append(bm.faces.new((A[j], B[j], B[jn], A[jn])))
    if caps:
        faces.append(bm.faces.new(rings[0]))
        faces.append(bm.faces.new(list(reversed(rings[-1]))))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    return rings


def split_faces(src, targets):
    """Copies each face of src into the first (bm, predicate) target whose predicate accepts it; frees src."""
    maps = [dict() for _ in targets]
    for f in src.faces:
        for k, (dst, pred) in enumerate(targets):
            if pred(f):
                vm = maps[k]
                vs = []
                for v in f.verts:
                    if v not in vm:
                        vm[v] = dst.verts.new(v.co)
                    vs.append(vm[v])
                dst.faces.new(vs)
                break
    src.free()


def xform(bm, M):
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts[:])
    return bm


def frame_z_to(n, x=(1, 0, 0)):
    """Rotation that takes Z to n and X to x (x must be perpendicular to n)."""
    n = Vector(n).normalized()
    x = Vector(x).normalized()
    y = n.cross(x)
    M = Matrix((x, y, n)).transposed().to_4x4()
    return M


def finish(root, coll, parts):
    """parts = [(name, bm, role, kwargs)]; triangulates n-gons, makes the meshes, recentres on the bbox."""
    for name, bm, role, kw in parts:
        C.triangulate_ngons(bm)
        C.make_obj(name, bm, role, root, coll, **kw)
    meshes = [o for o in root.children if o.type == 'MESH']
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for o in meshes:
        for v in o.data.vertices:
            lo = Vector((min(lo.x, v.co.x), min(lo.y, v.co.y), min(lo.z, v.co.z)))
            hi = Vector((max(hi.x, v.co.x), max(hi.y, v.co.y), max(hi.z, v.co.z)))
    c = (lo + hi) / 2
    for o in meshes:
        o.data.transform(Matrix.Translation(-c))
        o.data.update()
    root['bbox_size'] = list(hi - lo)
    root['recentred_by'] = list(-c)
    return root


def summary(root):
    tot = 0
    for r in C.report(root):
        tot += r['tris']
        print('  ', r)
    s = root.get('bbox_size')
    print(root.name, 'TOTAL', tot, 'tris; bbox %.3f x %.3f x %.3f m' % tuple(s))


# ======================================================================= MedKit
def medkit():
    """First-aid case standing up, 0.46 wide (X) x 0.20 deep (Y) x 0.34 tall (Z): a clamshell whose seam band
    runs round the top, ends and bottom; big raised crosses on the front and back (whichever big face is up when
    it lies flat), the carry handle and two latches on top."""
    coll = C.clear_coll('MedKit')
    root = C.empty('MedKit', (0, 0, 0), None, coll, 0.3, 'ARROWS')
    W, D, H = 0.46, 0.20, 0.34
    hx, hy, hz = W / 2, D / 2, H / 2
    white, paint, dark, metal = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    C.box(white, (-hx, -hy, -hz), (hx, hy, hz), bevel=0.045, segs=2)
    # seam band round the middle (in the XZ plane), 1 cm proud of the case
    frame_loop(paint, rrect(0, 0, W + 0.02, H + 0.02, 0.055, 2), rrect(0, 0, W - 0.03, H - 0.03, 0.03, 2),
               'Y', -0.021, 0.021)
    # raised crosses, front and back
    cr = plus(0.037, 0.112)
    plate(paint, cr, 'Y', -hy - 0.022, -hy + 0.006, bevel=0.008, cap='lo')
    plate(paint, cr, 'Y', hy - 0.006, hy + 0.022, bevel=0.008, cap='hi')
    # carry handle on two mounts, over the seam
    for sx in (-1, 1):
        C.box(dark, (sx * 0.092 - 0.022, -0.03, hz - 0.006), (sx * 0.092 + 0.022, 0.03, hz + 0.026), bevel=0.007)
    grip = [(-0.092, 0, hz + 0.016), (-0.088, 0, hz + 0.05), (-0.066, 0, hz + 0.07), (0.066, 0, hz + 0.07),
            (0.088, 0, hz + 0.05), (0.092, 0, hz + 0.016)]
    sweep(dark, grip, (0, 1, 0), ellipse(8, 0.017, 0.012, math.pi / 8))
    # two latches across the seam, either side of the handle
    for sx in (-1, 1):
        C.box(metal, (sx * 0.168 - 0.026, -0.042, hz - 0.006), (sx * 0.168 + 0.026, 0.042, hz + 0.019), bevel=0.006)
        C.box(metal, (sx * 0.168 - 0.03, -0.012, hz + 0.01), (sx * 0.168 + 0.03, 0.012, hz + 0.027), bevel=0.005)
    finish(root, coll, [('Case__White', white, 'White', {}), ('Cross__Paint', paint, 'Paint', {}),
                        ('Handle__Dark', dark, 'Dark', {}), ('Latches__Metal', metal, 'Metal', {})])
    summary(root)
    return root


# ======================================================================= Bandage
def bandage():
    """A fat roll lying like a wheel (axis X), 0.22 across and 0.14 wide, a tape band round its middle, raised
    red crosses on both flat ends and a loose tail that peels off the front and curls forward, with a small
    cross tag on it."""
    coll = C.clear_coll('Bandage')
    root = C.empty('Bandage', (0, 0, 0), None, coll, 0.2, 'ARROWS')
    white, paint = bmesh.new(), bmesh.new()
    R, HW = 0.11, 0.07
    prof = [(-HW, 0.0), (-HW, R - 0.018), (-HW + 0.006, R - 0.005), (-HW + 0.018, R),
            (HW - 0.018, R), (HW - 0.006, R - 0.005), (HW, R - 0.018), (HW, 0.0)]
    C.lathe(white, prof, 'X', (0, 0, 0), 20, recalc=True)
    # tape band round the middle
    C.lathe(paint, [(-0.025, R - 0.008), (-0.025, R + 0.007), (0.025, R + 0.007), (0.025, R - 0.008)], 'X',
            (0, 0, 0), 20, closed=True, recalc=True)
    # red crosses on the flat ends
    cr = plus(0.021, 0.062)
    plate(paint, cr, 'X', -HW - 0.012, -HW + 0.004, bevel=0.005, cap='lo')
    plate(paint, cr, 'X', HW - 0.004, HW + 0.012, bevel=0.005, cap='hi')
    # loose tail: hugs the roll over the front, leaves it heading down and curls forward
    rc = 0.114
    pts = [(0, -rc * math.cos(math.radians(a)), rc * math.sin(math.radians(a))) for a in (38, 17, -3)]
    pts += [(0, -0.119, -0.042), (0, -0.128, -0.076), (0, -0.146, -0.102), (0, -0.174, -0.116),
            (0, -0.199, -0.110), (0, -0.214, -0.091), (0, -0.216, -0.068)]
    sc = [(1.0, 0.35), (1.0, 0.8)] + [(1.0, 1.0)] * (len(pts) - 2)
    sweep(white, pts, (1, 0, 0), [(-0.059, -0.008), (0.059, -0.008), (0.059, 0.008), (-0.059, 0.008)], scales=sc)
    # small red cross lying on the tail's flattest stretch
    p0, p1 = Vector(pts[6]), Vector(pts[7])
    mid = (p0 + p1) / 2
    t = (p1 - p0).normalized()
    up = Vector((1, 0, 0)).cross(t).normalized()
    if up.z < 0:
        up = -up
    tag = bmesh.new()
    plate(tag, plus(0.012, 0.034), 'Z', -0.004, 0.006, bevel=0.003, cap='hi')
    xform(tag, Matrix.Translation(mid + up * 0.008) @ frame_z_to(up, (1, 0, 0)))
    C.merge(paint, tag)
    finish(root, coll, [('Roll__White', white, 'White', {}), ('Tape__Paint', paint, 'Paint', {})])
    summary(root)
    return root


# ======================================================================= Grenade
def grenade():
    """Cartoon pineapple frag: 8 columns x 5 rows of lumps, a fuse on top, the spoon lever down the +X side
    and the pull ring on the -X side, facing front."""
    coll = C.clear_coll('Grenade')
    root = C.empty('Grenade', (0, 0, 0), None, coll, 0.15, 'ARROWS')
    shell, metal, gold = bmesh.new(), bmesh.new(), bmesh.new()
    prof = [(-0.088, 0.0), (-0.086, 0.026), (-0.076, 0.049), (-0.062, 0.064), (-0.0465, 0.054),
            (-0.031, 0.076), (-0.0155, 0.065), (0.0, 0.079), (0.0155, 0.065), (0.031, 0.076), (0.0465, 0.052),
            (0.062, 0.062), (0.074, 0.047), (0.080, 0.03), (0.082, 0.0)]
    C.lathe(shell, prof, 'Z', (0, 0, 0), 16, phase=math.pi / 16,
            rmod=lambda j, t: 0.85 if j % 2 else 1.0, recalc=True)
    # fuse: neck, collar, head
    C.lathe(metal, [(0.055, 0.0), (0.055, 0.018), (0.09, 0.018), (0.093, 0.028), (0.126, 0.028),
                    (0.133, 0.021), (0.136, 0.0)], 'Z', (0, 0, 0), 12, recalc=True)
    # spoon lever down the +X side
    lev = [(0.004, 0, 0.138), (0.034, 0, 0.142), (0.052, 0, 0.132), (0.063, 0, 0.11), (0.073, 0, 0.083),
           (0.081, 0, 0.053), (0.086, 0, 0.022), (0.086, 0, -0.006)]
    sweep(metal, lev, (0, 1, 0), [(-0.013, -0.0035), (0.013, -0.0035), (0.013, 0.0035), (-0.013, 0.0035)],
          scales=[(0.8, 1.0)] + [(1.0, 1.0)] * 6 + [(0.85, 1.0)])
    # pull ring (in the XZ plane, so it faces front) on its pin
    RC = Vector((-0.061, 0.0, 0.11))
    ring = [(0.0056 * math.cos(2 * math.pi * k / 6), 0.0275 + 0.0056 * math.sin(2 * math.pi * k / 6))
            for k in range(6)]
    C.lathe(gold, ring, 'Y', RC, 14, closed=True, recalc=True)
    C.tube(gold, (-0.037, 0, 0.11), (0.031, 0, 0.11), 0.0045, sides=6)
    finish(root, coll, [('Shell__Paint', shell, 'Paint', {'angle': 75.0}), ('Fuse__Metal', metal, 'Metal', {}),
                        ('PullRing__Gold', gold, 'Gold', {'angle': 60.0})])
    summary(root)
    return root


# ======================================================================= Vest
def vest():
    """Plate carrier standing up, 0.52 wide x 0.60 tall: front and back plates (vest outline with armholes and a
    neck), shoulder straps over the top, two side straps each side with buckles, three pouches on the front and
    a shield badge on the chest."""
    coll = C.clear_coll('Vest')
    root = C.empty('Vest', (0, 0, 0), None, coll, 0.3, 'ARROWS')
    paint, panel, dark, gold = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    front = sym([(0, -0.30), (0.198, -0.30), (0.225, -0.273), (0.225, 0.02), (0.205, 0.105), (0.16, 0.165),
                 (0.142, 0.27), (0.072, 0.27), (0.058, 0.222), (0.03, 0.183), (0, 0.175)])
    back = sym([(0, -0.30), (0.198, -0.30), (0.225, -0.273), (0.225, 0.02), (0.205, 0.105), (0.16, 0.165),
                (0.142, 0.27), (0.072, 0.27), (0.06, 0.24), (0.03, 0.225), (0, 0.222)])
    plate(paint, front, 'Y', -0.087, -0.047, bevel=0.012, cap='lo')
    plate(paint, back, 'Y', 0.047, 0.087, bevel=0.012, cap='hi')
    C.cut(paint, [(0, 0, -0.12), (0, 0, 0.07)], (0, 0, 1))
    C.cut(paint, [(-0.1, 0, 0), (0.1, 0, 0)], (1, 0, 0))
    # shoulder straps over the top
    for sx in (-1, 1):
        sweep(paint, [(sx * 0.106, -0.067, 0.25), (sx * 0.106, -0.052, 0.289), (sx * 0.106, 0.0, 0.302),
                      (sx * 0.106, 0.052, 0.289), (sx * 0.106, 0.067, 0.25)], (1, 0, 0),
              [(-0.03, -0.011), (0.03, -0.011), (0.03, 0.011), (-0.03, 0.011)])
    # side straps, bowed out round the waist, with buckles
    for sx in (-1, 1):
        for z in (-0.055, -0.19):
            sweep(panel, [(sx * 0.212, -0.067, z), (sx * 0.252, 0.0, z), (sx * 0.212, 0.067, z)], (0, 0, 1),
                  [(-0.022, -0.007), (0.022, -0.007), (0.022, 0.007), (-0.022, 0.007)])
            C.box(dark, (sx * 0.252 - 0.009, -0.024, z - 0.029), (sx * 0.252 + 0.009, 0.024, z + 0.029))
    # three pouches with flaps on the front
    for cx in (-0.137, 0.0, 0.137):
        C.box(panel, (cx - 0.058, -0.136, -0.272), (cx + 0.058, -0.08, -0.106), bevel=0.012)
        C.box(panel, (cx - 0.063, -0.143, -0.158), (cx + 0.063, -0.083, -0.098))
        C.box(dark, (cx - 0.012, -0.149, -0.152), (cx + 0.012, -0.139, -0.126))
    # shield badge on the chest
    shield = [(-0.052, 0.062), (-0.017, 0.055), (0.0, 0.066), (0.017, 0.055), (0.052, 0.062), (0.05, 0.0),
              (0.036, -0.034), (0.0, -0.064), (-0.036, -0.034), (-0.05, 0.0)]
    shield = [(x, z + 0.06) for (x, z) in shield]
    plate(gold, shield, 'Y', -0.104, -0.083, bevel=0.006, cap='lo')
    finish(root, coll, [('Plates__Paint', paint, 'Paint', {}), ('Pouches__PanelB', panel, 'PanelB', {}),
                        ('Buckles__Dark', dark, 'Dark', {}), ('Badge__Gold', gold, 'Gold', {})])
    summary(root)
    return root


# ======================================================================= AmmoBox
def ammo_box():
    """Military ammo can 0.40 x 0.20, body 0.20 tall, lid hinged on the back edge and standing open (its folding
    handle on the outside), a dark liner inside the open top with three fat brass rounds fanned out of it, the
    latch hanging on the front."""
    coll = C.clear_coll('AmmoBox')
    root = C.empty('AmmoBox', (0, 0, 0), None, coll, 0.3, 'ARROWS')
    paint, dark, metal, gold = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    X, Y, Z0, Z1 = 0.20, 0.09, -0.125, 0.07
    # body, open at the top with a shallow tray inside
    body = bmesh.new()
    C.box(body, (-X, -Y, Z0), (X, Y, Z1), bevel=0.012)
    top = max(body.faces, key=lambda f: f.calc_center_median().z)
    bmesh.ops.inset_region(body, faces=[top], thickness=0.014, depth=0.0)
    ext = bmesh.ops.extrude_face_region(body, geom=[top])
    newv = [e for e in ext['geom'] if isinstance(e, bmesh.types.BMVert)]
    bmesh.ops.translate(body, vec=(0, 0, -0.045), verts=newv)
    if top.is_valid:
        bmesh.ops.delete(body, geom=[top], context='FACES_ONLY')
    # the tray's walls and floor are a dark liner, so the brass reads against it from above
    inner = lambda f: all(v.co.z < Z1 - 5e-4 and abs(v.co.x) < X - 0.02 and abs(v.co.y) < Y - 0.02
                          for v in f.verts)
    split_faces(body, [(dark, inner), (paint, lambda f: True)])
    # lip round the top, ribs on the long sides
    frame_loop(paint, rrect(0, 0, 2 * X + 0.012, 2 * Y + 0.012, 0.016, 1), rrect(0, 0, 2 * X - 0.02, 2 * Y - 0.02, 0.008, 1),
               'Z', 0.03, 0.058)
    for sy in (-1, 1):
        for cx in (-0.115, 0.115):
            C.box(paint, (cx - 0.014, sy * Y - 0.004, -0.108), (cx + 0.014, sy * (Y + 0.009), 0.022))
    # lid (built closed, then swung open about the back top edge)
    lid, hnd = bmesh.new(), bmesh.new()
    C.box(lid, (-X - 0.006, -Y - 0.006, Z1), (X + 0.006, Y + 0.006, Z1 + 0.026), bevel=0.008)
    C.box(lid, (-0.16, -0.058, Z1 + 0.02), (0.16, 0.058, Z1 + 0.033))
    for sx in (-1, 1):
        C.box(hnd, (sx * 0.112 - 0.014, -0.012, Z1 + 0.026), (sx * 0.112 + 0.014, 0.014, Z1 + 0.045))
    zh = Z1 + 0.043
    sweep(hnd, [(-0.112, 0.0, zh), (-0.108, -0.034, zh), (-0.085, -0.045, zh), (0.085, -0.045, zh),
                (0.108, -0.034, zh), (0.112, 0.0, zh)], (0, 0, 1), ellipse(6, 0.0075, 0.0075))
    hinge = Matrix.Translation((0, Y + 0.006, Z1)) @ Matrix.Rotation(math.radians(-106), 4, 'X') @ \
        Matrix.Translation((0, -(Y + 0.006), -Z1))
    C.merge(paint, xform(lid, hinge))
    C.merge(dark, xform(hnd, hinge))
    # hinge rod along the back edge, and the latch hanging open on the front
    C.tube(metal, (-0.17, Y + 0.006, Z1), (0.17, Y + 0.006, Z1), 0.008, sides=8)
    C.box(metal, (-0.032, -Y - 0.012, -0.005), (0.032, -Y + 0.002, 0.052), bevel=0.005)
    C.tube(metal, (-0.026, -Y - 0.012, 0.05), (0.026, -Y - 0.012, 0.05), 0.007, sides=8)
    # three fat rounds fanned out of the tray
    prof = [(0.0, 0.0), (0.0, 0.0215), (0.009, 0.0215), (0.072, 0.0205), (0.083, 0.015), (0.091, 0.015),
            (0.11, 0.013), (0.126, 0.0065), (0.132, 0.0)]
    for cx, tilt, yy in ((-0.072, 15.0, 0.008), (0.0, -3.0, -0.008), (0.072, -16.0, 0.01)):
        rnd = bmesh.new()
        C.lathe(rnd, prof, 'Z', (0, 0, 0), 10, recalc=True)
        xform(rnd, Matrix.Translation((cx, yy, Z1 - 0.043)) @ Matrix.Rotation(math.radians(tilt), 4, 'Y') @
              Matrix.Rotation(math.radians(-8), 4, 'X'))
        C.merge(gold, rnd)
    finish(root, coll, [('Can__Paint', paint, 'Paint', {}), ('HandleLiner__Dark', dark, 'Dark', {}),
                        ('Latch__Metal', metal, 'Metal', {}), ('Rounds__Gold', gold, 'Gold', {})])
    summary(root)
    return root


# ======================================================================= Smoke (session 18)
def smoke():
    """Smoke canister: a painted can with a band (the second colour), a metal cap with vent holes, the spoon lever
    down the +X side and the pull ring on the -X side, like the frag's."""
    coll = C.clear_coll('Smoke')
    root = C.empty('Smoke', (0, 0, 0), None, coll, 0.15, 'ARROWS')
    can, band, metal, dark, gold = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    C.lathe(can, [(-0.11, 0.0), (-0.11, 0.05), (-0.104, 0.056), (0.094, 0.056), (0.1, 0.05), (0.1, 0.0)],
            'Z', (0, 0, 0), 16, recalc=True)
    C.lathe(band, [(-0.025, 0.0), (-0.025, 0.0585), (0.03, 0.0585), (0.03, 0.0)], 'Z', (0, 0, 0), 16, recalc=True)
    # cap: a low drum on top
    C.lathe(metal, [(0.096, 0.0), (0.096, 0.046), (0.114, 0.046), (0.12, 0.04), (0.12, 0.0)], 'Z', (0, 0, 0), 16,
            recalc=True)
    # vent holes round the cap's top
    for k in range(6):
        a = 2 * math.pi * k / 6
        x, y = 0.026 * math.cos(a), 0.026 * math.sin(a)
        C.tube(dark, (x, y, 0.117), (x, y, 0.124), 0.0065, sides=6)
    # spoon lever down the +X side
    lev = [(0.004, 0, 0.126), (0.034, 0, 0.128), (0.05, 0, 0.118), (0.058, 0, 0.095), (0.062, 0, 0.06),
           (0.064, 0, 0.02), (0.064, 0, -0.02)]
    sweep(metal, lev, (0, 1, 0), [(-0.013, -0.0035), (0.013, -0.0035), (0.013, 0.0035), (-0.013, 0.0035)],
          scales=[(0.8, 1.0)] + [(1.0, 1.0)] * 5 + [(0.85, 1.0)])
    # pull ring on its pin, -X side
    RC = Vector((-0.06, 0.0, 0.108))
    ring = [(0.0056 * math.cos(2 * math.pi * k / 6), 0.0275 + 0.0056 * math.sin(2 * math.pi * k / 6))
            for k in range(6)]
    C.lathe(gold, ring, 'Y', RC, 14, closed=True, recalc=True)
    C.tube(gold, (-0.034, 0, 0.108), (0.03, 0, 0.108), 0.0045, sides=6)
    finish(root, coll, [('SmokeCan__Paint', can, 'Paint', {'angle': 50.0}), ('SmokeBand__PanelB', band, 'PanelB', {'angle': 50.0}),
                        ('SmokeCap__Metal', metal, 'Metal', {}), ('SmokeVents__Dark', dark, 'Dark', {}),
                        ('SmokeRing__Gold', gold, 'Gold', {'angle': 60.0})])
    summary(root)
    return root


# ======================================================================= Sticky (session 18)
def sticky():
    """Sticky bomb: a painted dome on a metal rim, a blob of goo underneath (the second colour) and a glowing
    light in a metal housing on top."""
    coll = C.clear_coll('Sticky')
    root = C.empty('Sticky', (0, 0, 0), None, coll, 0.15, 'ARROWS')
    dome, metal, goo, glow = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    C.lathe(dome, [(-0.03, 0.0), (-0.03, 0.086), (-0.02, 0.095), (0.0, 0.095), (0.02, 0.086), (0.038, 0.064),
                   (0.048, 0.034), (0.05, 0.0)], 'Z', (0, 0, 0), 18, recalc=True)
    C.lathe(metal, [(-0.013, 0.0), (-0.013, 0.099), (0.006, 0.099), (0.006, 0.0)], 'Z', (0, 0, 0), 18, recalc=True)
    C.lathe(metal, [(0.04, 0.0), (0.04, 0.03), (0.056, 0.027), (0.056, 0.0)], 'Z', (0, 0, 0), 12, recalc=True)
    # goo: a lumpy pad squashed out under the dome
    C.lathe(goo, [(-0.05, 0.0), (-0.05, 0.068), (-0.042, 0.084), (-0.03, 0.08), (-0.03, 0.0)], 'Z', (0, 0, 0), 18,
            rmod=lambda j, t: 1.0 + 0.12 * math.sin(3 * t) + 0.06 * math.sin(7 * t + 1.0), recalc=True)
    C.sphere(glow, (0, 0, 0.058), 0.017, useg=10, vseg=6)
    finish(root, coll, [('StickyDome__Paint', dome, 'Paint', {'angle': 50.0}), ('StickyRim__Metal', metal, 'Metal', {}),
                        ('StickyGoo__PanelB', goo, 'PanelB', {'angle': 70.0}), ('StickyLight__Glow', glow, 'Glow', {'angle': 80.0})])
    summary(root)
    return root


# ======================================================================= Skateboard
def skateboard():
    """Chunky toy skateboard (ridden, not a pickup; the game scales it with the fighter): a 0.82 x 0.24 deck,
    0.018 thick, nose at -Y, round ends with both kicktails tipped up 0.05 over their last 0.12; dark grip tape on
    top (inset, a hair above the deck) with four bolt heads over each truck; a flame of the second colour on the
    underside; two trucks (baseplate, kingpin and bushing, hanger, axle with nuts) and four rounded wheels of
    radius 0.03. Built with the wheels' bottoms at z = 0 (deck top 0.11 in the middle) before `finish` recentres."""
    coll = C.clear_coll('Skateboard')
    root = C.empty('Skateboard', (0, 0, 0), None, coll, 0.3, 'ARROWS')
    L, W, T = 0.82, 0.24, 0.018          # deck length (Y), width (X), thickness
    Z0 = 0.092                           # deck bottom in the middle (wheel bottoms at 0)
    FLAT, KICK, RISE = 0.29, 0.12, 0.05  # flat half-length, kicktail length, tail rise
    YT = 0.205                           # trucks' centres along Y
    WR, WW = 0.03, 0.036                 # wheel radius, width
    WX = 0.101                           # wheels' centres along X

    def rise(ay):
        """Height of the deck's bottom line and its slope at |y| = ay."""
        if ay <= FLAT:
            return 0.0, 0.0
        t = (ay - FLAT) / KICK
        return RISE * t * t, 2 * RISE * t / KICK

    def bend(bm):
        """Bends a flat piece (built with z measured up from the deck's bottom) over the kicktails, keeping its
        thickness along the curve's normal, and lifts it onto the trucks."""
        for v in bm.verts:
            x, y, z = v.co
            h, s = rise(abs(y))
            s = s if y >= 0 else -s
            k = 1.0 / math.sqrt(1 + s * s)
            v.co = Vector((x, y - s * k * z, Z0 + h + k * z))

    # rows across the deck: the kicktails' bend, and over the trucks (vertex AO under the deck)
    ycuts = [(0, y, 0) for y in (-0.37, -0.33, -FLAT, -YT, YT, FLAT, 0.33, 0.37)]
    deck, grip, stripe, metal, wheels, bolts = (bmesh.new() for _ in range(6))
    # deck: round-ended plate, both caps rounded
    plate(deck, rrect(0, 0, W, L, 0.105, 4), 'Z', 0.0, T, bevel=0.006, segs=2, cap='both')
    C.cut(deck, ycuts, (0, 1, 0))
    bend(deck)
    # grip tape: 12 mm in from the edge, 1.5 mm above the deck's top
    plate(grip, rrect(0, 0, W - 0.024, L - 0.024, 0.093, 4), 'Z', T + 0.0003, T + 0.0018)
    C.cut(grip, ycuts, (0, 1, 0))
    bend(grip)
    # flame on the underside between the trucks: its base towards the nose, three tongues trailing to the tail
    flame = sym([(0.0, -0.165), (0.05, -0.155), (0.078, -0.125), (0.088, -0.075), (0.084, -0.015), (0.076, 0.05),
                 (0.068, 0.125), (0.05, 0.065), (0.04, 0.03), (0.036, 0.085), (0.026, 0.14), (0.013, 0.18),
                 (0.0, 0.205)])
    plate(stripe, flame, 'Z', -0.0016, 0.0004)
    bend(stripe)
    # bolt heads on the grip, four round each truck's baseplate
    for yt in (-YT, YT):
        for sx in (-1, 1):
            for sy in (-1, 1):
                x, y = sx * 0.022, yt + sy * 0.017
                C.tube(bolts, (x, y, T + 0.0005), (x, y, T + 0.0042), 0.0055, sides=5)
    bend(bolts)
    # trucks
    hanger = sym([(0.0, 0.021), (0.074, 0.021), (0.082, 0.027), (0.082, 0.037), (0.032, 0.062), (0.0, 0.064)])
    for yt in (-YT, YT):
        C.box(metal, (-0.034, yt - 0.03, Z0 - 0.009), (0.034, yt + 0.03, Z0 + 0.0005), bevel=0.003)
        C.tube(metal, (0, yt, 0.058), (0, yt, Z0 - 0.008), 0.016, 0.019, sides=8)       # bushing / pivot
        plate(metal, hanger, 'Y', yt - 0.014, yt + 0.014)
        C.tube(metal, (-0.126, yt, WR), (0.126, yt, WR), 0.0055, sides=6)                # axle
        for sx in (-1, 1):
            C.tube(metal, (sx * 0.119, yt, WR), (sx * 0.127, yt, WR), 0.0085, sides=6)    # nut
            # wheel: a rounded tyre, slightly crowned
            cx = sx * WX
            C.lathe(wheels, [(-WW / 2, 0.0), (-WW / 2, 0.021), (-WW / 2 + 0.006, WR), (WW / 2 - 0.006, WR),
                             (WW / 2, 0.021), (WW / 2, 0.0)],
                    'X', (cx, yt, WR), 12, recalc=True)
    finish(root, coll, [('Deck__Paint', deck, 'Paint', {'angle': 50.0}),
                        ('DeckStripe__PanelB', stripe, 'PanelB', {}),
                        ('Grip__Dark', grip, 'Dark', {'angle': 50.0}),
                        ('Trucks__Metal', metal, 'Metal', {}),
                        ('Wheels__White', wheels, 'White', {'angle': 60.0}),
                        ('Bolts__Metal', bolts, 'Metal', {})])
    root['wheel_bottom'] = root['recentred_by'][2]   # z of the wheels' bottoms below the root, after recentring
    summary(root)
    return root


# ======================================================================= Bazooka (session 18)
def bazooka():
    """Cartoon rocket launcher held at the shoulder: a fat tube 1.1 m long (0.14 across), the muzzle at -Y with a
    flared bell mouth (0.236 across), a smaller open back end in a collar (0.088 hole, dark inside), two bands; a
    pistol grip with its trigger guard under the tube 40% of the way from the back, a front grip further forward,
    a shoulder pad behind the grip, a boxy sight on top; a rocket warhead poking 0.17 out of the bell. Mesh names
    carry the item's name so they stay unique in the items .blend. The root stores `grip` (the pistol grip's middle,
    where the right hand holds it) and `muzzle` (the bell's mouth on the axis), both after recentring."""
    coll = C.clear_coll('Bazooka')
    root = C.empty('Bazooka', (0, 0, 0), None, coll, 0.4, 'ARROWS')
    tube, bands, grips, metal, war = (bmesh.new() for _ in range(5))
    S = 14
    R, RI = 0.07, 0.056                  # tube outer and inner radius
    Y0, Y1 = -0.56, 0.55                 # muzzle mouth and back end along Y
    # main tube, open both ends; rings along the outside give the vertex AO room to work under the grips and sight
    outer = [(h, R) for h in (-0.41, -0.22, -0.03, 0.16, 0.32, 0.45)]
    C.lathe(tube, outer + [(0.45, RI), (-0.41, RI)], 'Y', (0, 0, 0), S, closed=True, recalc=True)
    # bell at the muzzle: a sleeve over the tube flaring to a rolled lip
    C.lathe(bands, [(-0.36, 0.069), (-0.36, 0.079), (-0.46, 0.085), (-0.53, 0.108), (-0.552, 0.12),
                    (Y0, 0.118), (Y0, 0.106), (-0.50, 0.078), (-0.41, 0.056)],
            'Y', (0, 0, 0), S, closed=True, recalc=True)
    # back collar, narrowing to the small open back end
    C.lathe(bands, [(0.40, 0.069), (0.40, 0.08), (0.48, 0.08), (Y1, 0.066), (Y1, 0.044), (0.48, 0.05)],
            'Y', (0, 0, 0), S, closed=True, recalc=True)
    # two bands round the tube (open inside: their inner faces would be hidden in the tube's wall)
    for h0, h1 in ((-0.27, -0.235), (0.27, 0.305)):
        f = C.lathe(bands, [(h0, 0.068), (h0, 0.077), (h1, 0.077), (h1, 0.068)], 'Y', (0, 0, 0), S)
        bmesh.ops.recalc_face_normals(bands, faces=f)
    # dark disc deep in the back so the hole reads as a hole
    C.tube(grips, (0, 0.40, 0), (0, 0.41, 0), RI + 0.001, sides=S, caps=True)
    # pistol grip 40% of the way from the back (y 0.11), raked back, on a mount block under the tube
    YG = Y1 - 0.4 * (Y1 - Y0)
    C.box(grips, (-0.024, YG - 0.075, -0.088), (0.024, YG + 0.05, -0.058), bevel=0.006)
    gp = [(0, YG + 0.005, -0.08), (0, YG + 0.02, -0.16), (0, YG + 0.04, -0.255)]
    sweep(grips, gp, (1, 0, 0), ellipse(8, 0.019, 0.028, math.pi / 8), scales=[(1.0, 1.0), (1.05, 1.0), (1.15, 1.05)])
    # trigger guard in front of the grip, and the trigger inside it
    guard = [(0, YG - 0.085, -0.084), (0, YG - 0.088, -0.13), (0, YG - 0.07, -0.152), (0, YG - 0.035, -0.158),
             (0, YG - 0.005, -0.15)]
    sweep(grips, guard, (1, 0, 0), ellipse(6, 0.008, 0.0065))
    sweep(metal, [(0, YG - 0.045, -0.086), (0, YG - 0.05, -0.11), (0, YG - 0.044, -0.13)], (1, 0, 0),
          ellipse(6, 0.006, 0.005), scales=[(1.0, 1.0), (1.0, 1.0), (0.8, 0.8)])
    # front grip on a clamp, further forward
    YF = -0.20
    C.box(grips, (-0.026, YF - 0.035, -0.09), (0.026, YF + 0.035, -0.058), bevel=0.006)
    C.tube(grips, (0, YF, -0.085), (0, YF - 0.012, -0.21), 0.021, 0.025, sides=8, phase=math.pi / 8)
    # shoulder pad under the back of the tube
    C.box(grips, (-0.032, 0.25, -0.095), (0.032, 0.39, -0.055), bevel=0.012)
    # boxy sight on top, a little forward of the grip, with a dark lens at each end
    C.box(metal, (-0.016, -0.12, 0.06), (0.016, -0.03, 0.09))
    C.box(metal, (-0.032, -0.155, 0.085), (0.032, 0.005, 0.15), bevel=0.01)
    C.box(metal, (-0.04, -0.175, 0.078), (0.04, -0.15, 0.158), bevel=0.006)                    # front hood
    C.tube(grips, (0, -0.177, 0.118), (0, -0.17, 0.118), 0.025, sides=10)                     # front lens
    C.tube(grips, (0, 0.0055, 0.118), (0, 0.0005, 0.118), 0.018, sides=10)                    # eyepiece
    # rocket warhead: a bulb poking out of the bell, tapering to a point
    C.lathe(war, [(-0.42, 0.0), (-0.42, 0.052), (-0.555, 0.064), (-0.615, 0.066), (-0.665, 0.054),
                  (-0.70, 0.032), (-0.728, 0.0)], 'Y', (0, 0, 0), S, recalc=True)
    finish(root, coll, [('BazookaTube__Paint', tube, 'Paint', {'angle': 50.0}),
                        ('BazookaBands__PanelB', bands, 'PanelB', {'angle': 50.0}),
                        ('BazookaGrips__Dark', grips, 'Dark', {'angle': 50.0}),
                        ('BazookaSight__Metal', metal, 'Metal', {}),
                        ('BazookaWarhead__Gold', war, 'Gold', {'angle': 60.0})])
    c = -Vector(root['recentred_by'])
    root['grip'] = list(Vector((0, YG + 0.022, -0.17)) - c)
    root['muzzle'] = list(Vector((0, Y0, 0)) - c)
    print('Bazooka grip (Blender, after recentring)', tuple(round(x, 4) for x in root['grip']),
          'muzzle', tuple(round(x, 4) for x in root['muzzle']))
    summary(root)
    return root


# ======================================================================= Impulse (session 18)
def impulse():
    """Bounce grenade: a ball 0.15 across in the first colour, a fat rubber band round its equator and springy
    nubs above and below it (the second colour), a small metal cap on top in a glowing ring."""
    coll = C.clear_coll('Impulse')
    root = C.empty('Impulse', (0, 0, 0), None, coll, 0.15, 'ARROWS')
    shell, band, glow, metal = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    R = 0.075
    C.sphere(shell, (0, 0, 0), R, useg=16, vseg=10)
    # fat rubber band: a rounded section 0.046 tall, 0.012 proud
    C.lathe(band, [(-0.023, 0.07), (-0.023, 0.078), (-0.019, 0.084), (-0.009, 0.087), (0.009, 0.087), (0.019, 0.084),
                   (0.023, 0.078), (0.023, 0.07)], 'Z', (0, 0, 0), 16, closed=True, recalc=True)
    # springy nubs: six above the band, six below it (staggered) and one under the bottom
    dirs = []
    for lat, ph in ((34.0, 0.0), (-34.0, 30.0)):
        for k in range(6):
            a, e = math.radians(60 * k + ph), math.radians(lat)
            dirs.append(Vector((math.cos(e) * math.cos(a), math.cos(e) * math.sin(a), math.sin(e))))
    dirs.append(Vector((0, 0, -1)))
    for n in dirs:
        nub = bmesh.new()
        C.sphere(nub, (0, 0, 0), 0.017, useg=6, vseg=4, scale=(1, 1, 0.62))
        x = Vector((0, 0, 1)).cross(n)
        x = x.normalized() if x.length > 1e-6 else Vector((1, 0, 0))
        xform(nub, Matrix.Translation(n * (R - 0.002)) @ frame_z_to(n, x))
        C.merge(band, nub)
    # metal cap on the top pole, and the glowing ring round its foot
    C.lathe(metal, [(0.06, 0.0), (0.06, 0.022), (0.082, 0.022), (0.088, 0.017), (0.09, 0.0)], 'Z', (0, 0, 0), 12,
            recalc=True)
    ring = [(0.066 + 0.0068 * math.sin(2 * math.pi * k / 6), 0.037 + 0.0068 * math.cos(2 * math.pi * k / 6))
            for k in range(6)]
    C.lathe(glow, ring, 'Z', (0, 0, 0), 16, closed=True, recalc=True)
    finish(root, coll, [('ImpulseShell__Paint', shell, 'Paint', {'angle': 70.0}),
                        ('ImpulseBand__PanelB', band, 'PanelB', {'angle': 70.0}),
                        ('ImpulseRing__Glow', glow, 'Glow', {'angle': 80.0}),
                        ('ImpulseCap__Metal', metal, 'Metal', {})])
    summary(root)
    return root


# ======================================================================= FireBomb (session 18)
def firebomb():
    """Cartoon fire pot: a round-bellied jug 0.185 tall in the first colour with a loop handle on the +X side, a
    label band round the belly (the second colour), a cork in the neck, a rag tied round the neck and a rag fuse
    stuffed in by the cork, sticking up and flopping over."""
    coll = C.clear_coll('FireBomb')
    root = C.empty('FireBomb', (0, 0, 0), None, coll, 0.15, 'ARROWS')
    jug, label, cork, rag = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    body = [(0.0, 0.0), (0.0, 0.048), (0.006, 0.056), (0.025, 0.074), (0.05, 0.084), (0.075, 0.085), (0.10, 0.074),
            (0.122, 0.054), (0.14, 0.034), (0.154, 0.025), (0.166, 0.024)]
    C.lathe(jug, body + [(0.17, 0.031), (0.18, 0.032), (0.185, 0.027), (0.185, 0.019), (0.165, 0.019), (0.165, 0.0)],
            'Z', (0, 0, 0), 16, recalc=True)

    def r_at(h):
        for (h0, r0), (h1, r1) in zip(body, body[1:]):
            if h0 <= h <= h1:
                return r0 + (r1 - r0) * (h - h0) / (h1 - h0)
        return body[-1][1]
    # label band round the belly, 3.6 cm tall, 3.5 mm proud
    hs = (0.052, 0.064, 0.076, 0.088)
    C.lathe(label, [(h, r_at(h) + 0.0035) for h in hs] + [(h, r_at(h) - 0.004) for h in reversed(hs)], 'Z',
            (0, 0, 0), 16, closed=True, recalc=True)
    # loop handle on the +X side
    sweep(jug, [(0.066, 0, 0.122), (0.096, 0, 0.13), (0.114, 0, 0.11), (0.116, 0, 0.08), (0.1, 0, 0.055),
                (0.078, 0, 0.048)], (0, 1, 0), ellipse(6, 0.011, 0.008))
    # cork, tapering out of the neck
    C.tube(cork, (0, 0, 0.168), (0, 0, 0.204), 0.0195, 0.024, sides=10)
    # rag tied round the neck, bunched
    C.lathe(rag, [(0.146, 0.024), (0.146, 0.031), (0.151, 0.036), (0.159, 0.034), (0.164, 0.028), (0.164, 0.022)],
            'Z', (0, 0, 0), 12, closed=True, recalc=True, rmod=lambda j, t: 1.0 + 0.09 * math.sin(3 * t + 0.5))
    flat = [(-0.016, -0.003), (0.016, -0.003), (0.016, 0.003), (-0.016, 0.003)]
    # the fuse: stuffed in beside the cork, up and flopping over towards -X
    sweep(rag, [(-0.006, 0, 0.19), (-0.01, 0, 0.215), (-0.018, 0, 0.236), (-0.034, 0, 0.247), (-0.052, 0, 0.243),
                (-0.064, 0, 0.228), (-0.068, 0, 0.208)], (0, 1, 0), flat,
          scales=[(0.8, 1.0), (1.0, 1.0), (1.05, 1.0), (1.1, 1.0), (1.05, 1.0), (0.95, 1.0), (0.75, 1.0)])
    # the knot's two short tails hanging off the neck, front left
    for ang, ln in ((-120.0, 0.045), (-95.0, 0.034)):
        a = math.radians(ang)
        d = Vector((math.cos(a), math.sin(a), 0))
        p = [d * 0.033 + Vector((0, 0, 0.155)), d * 0.045 + Vector((0, 0, 0.145)),
             d * 0.054 + Vector((0, 0, 0.155 - ln * 0.6)), d * 0.058 + Vector((0, 0, 0.155 - ln))]
        sweep(rag, p, Vector((0, 0, 1)).cross(d), [(-0.009, -0.0025), (0.009, -0.0025), (0.009, 0.0025),
                                                   (-0.009, 0.0025)], scales=[(1, 1), (1.1, 1), (1.0, 1), (0.7, 1)])
    finish(root, coll, [('FireBombJug__Paint', jug, 'Paint', {'angle': 50.0}),
                        ('FireBombLabel__PanelB', label, 'PanelB', {'angle': 50.0}),
                        ('FireBombCork__Wood', cork, 'Wood', {}),
                        ('FireBombRag__White', rag, 'White', {'angle': 60.0})])
    summary(root)
    return root


# ======================================================================= Flash (session 18)
def flash():
    """Flash grenade: a short fat can (0.108 across) in the first colour with two raised rims and two staggered
    rows of dark holes round its side, a metal cap and fuse, the spoon lever down the +X side and the pull ring on
    the -X side, like the smoke's."""
    coll = C.clear_coll('Flash')
    root = C.empty('Flash', (0, 0, 0), None, coll, 0.15, 'ARROWS')
    body, holes, metal, gold = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    RB = 0.054
    C.lathe(body, [(0.0, 0.0), (0.0, RB - 0.006), (0.006, RB), (0.112, RB), (0.118, RB - 0.006), (0.118, 0.0)], 'Z',
            (0, 0, 0), 18, recalc=True)
    for h0, h1 in ((0.012, 0.024), (0.094, 0.106)):
        C.lathe(body, [(h0, RB - 0.003), (h0, RB + 0.004), (h1, RB + 0.004), (h1, RB - 0.003)], 'Z', (0, 0, 0), 18,
                closed=True, recalc=True)
    # holes: two staggered rows of six round the side
    for z, ph in ((0.044, 0.0), (0.074, 30.0)):
        for k in range(6):
            a = math.radians(60 * k + ph + 15)
            d = Vector((math.cos(a), math.sin(a), 0))
            C.tube(holes, d * (RB - 0.004) + Vector((0, 0, z)), d * (RB + 0.0015) + Vector((0, 0, z)), 0.0095, sides=8)
    # cap and fuse
    C.lathe(metal, [(0.112, 0.0), (0.112, 0.042), (0.13, 0.042), (0.136, 0.036), (0.136, 0.0)], 'Z', (0, 0, 0), 16,
            recalc=True)
    C.lathe(metal, [(0.13, 0.0), (0.13, 0.016), (0.15, 0.016), (0.154, 0.011), (0.154, 0.0)], 'Z', (0, 0, 0), 10,
            recalc=True)
    # spoon lever down the +X side
    lev = [(0.004, 0, 0.156), (0.034, 0, 0.158), (0.05, 0, 0.148), (0.058, 0, 0.126), (0.062, 0, 0.095),
           (0.063, 0, 0.06), (0.063, 0, 0.03)]
    sweep(metal, lev, (0, 1, 0), [(-0.013, -0.0035), (0.013, -0.0035), (0.013, 0.0035), (-0.013, 0.0035)],
          scales=[(0.8, 1.0)] + [(1.0, 1.0)] * 5 + [(0.85, 1.0)])
    # pull ring on its pin, -X side
    RC = Vector((-0.058, 0.0, 0.144))
    ring = [(0.0056 * math.cos(2 * math.pi * k / 6), 0.0275 + 0.0056 * math.sin(2 * math.pi * k / 6))
            for k in range(6)]
    C.lathe(gold, ring, 'Y', RC, 14, closed=True, recalc=True)
    C.tube(gold, (-0.032, 0, 0.144), (0.03, 0, 0.144), 0.0045, sides=6)
    finish(root, coll, [('FlashBody__Paint', body, 'Paint', {'angle': 50.0}),
                        ('FlashHoles__Dark', holes, 'Dark', {}),
                        ('FlashCap__Metal', metal, 'Metal', {}),
                        ('FlashRing__Gold', gold, 'Gold', {'angle': 60.0})])
    summary(root)
    return root


BUILDERS = {'MedKit': medkit, 'Bandage': bandage, 'Grenade': grenade, 'Vest': vest, 'AmmoBox': ammo_box,
            'Smoke': smoke, 'Sticky': sticky, 'Skateboard': skateboard, 'Bazooka': bazooka, 'Impulse': impulse,
            'FireBomb': firebomb, 'Flash': flash}


def build(which=None):
    roots = []
    for name in (which or WHICH):
        roots.append(BUILDERS[name]())
    return roots


if __name__ == '__main__':
    build()
