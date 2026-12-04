# Ground pickups for Cannon City (MedKit, Bandage, Grenade, Vest, AmmoBox), built with ccprops.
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

ITEMS = ('MedKit', 'Bandage', 'Grenade', 'Vest', 'AmmoBox')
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


BUILDERS = {'MedKit': medkit, 'Bandage': bandage, 'Grenade': grenade, 'Vest': vest, 'AmmoBox': ammo_box}


def build(which=None):
    roots = []
    for name in (which or WHICH):
        roots.append(BUILDERS[name]())
    return roots


if __name__ == '__main__':
    build()
