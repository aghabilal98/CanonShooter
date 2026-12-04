import sys, importlib, math, bmesh
from mathutils import Vector
SCR = r"C:SERSARMAN.TERAFORTLHRDOWNLOADSCANNONCITYTOOLSBLENDER"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import ccprops as C
importlib.reload(C)

coll = C.clear_coll('Cannon')
root = C.empty('Cannon', (0, 0, 0), None, coll, 0.8, 'ARROWS')
carr = C.empty('Carriage', (0, 0, 0), root, coll, 0.5, 'CUBE')
BZ = 1.0
VENT_Y = 0.26
brl = C.empty('Barrel', (0, 0, BZ), root, coll, 0.5, 'ARROWS')
C.empty('Muzzle', (0, -2.95, BZ), brl, coll, 0.25, 'SPHERE')
C.empty('FuseTip', (0, VENT_Y, 1.64), brl, coll, 0.08, 'SPHERE')

SEG = 28
# ------------------------------------------------------------------ barrel
CHASE = [(-2.52, 0.43), (-0.60, 0.50), (0.30, 0.54), (0.47, 0.55)]


def R(y):
    for (h0, r0), (h1, r1) in zip(CHASE, CHASE[1:]):
        if h0 <= y <= h1:
            return r0 + (r1 - r0) * (y - h0) / (h1 - h0)
    raise ValueError(y)


# Extra rings on the chase give the vertex AO resolution where the cheeks shade the barrel. No ring vertex may
# sit under a ring, the band or the vent cup (a buried vertex bakes black and smears its darkness along the
# whole span), so the rings stand just beside them: -2.78 behind the muzzle ring, -2.9/0.43 inside its lip,
# -2.0 and -1.2 either side of the white band, 0.345 between the vent cup and the breech ring.
BODY = [(-2.90, 0.30), (-2.90, 0.43), (-2.90, 0.53), (-2.78, 0.53), (-2.64, 0.53), (-2.60, 0.49),
        (-2.52, 0.43), (-2.00, R(-2.00)), (-1.20, R(-1.20)), (-0.60, 0.50), (-0.20, R(-0.20)), (0.10, R(0.10)),
        (0.345, R(0.345)), (0.47, 0.55), (0.53, 0.535), (0.56, 0.47), (0.58, 0.30), (0.59, 0.0)]


bm = bmesh.new()
C.lathe(bm, BODY, 'Y', (0, 0, BZ), SEG)
C.make_obj('Barrel__Paint', bm, 'Paint', brl, coll)

bm = bmesh.new()
C.lathe(bm, [(-2.30, 0.0), (-2.30, 0.30), (-2.90, 0.30)], 'Y', (0, 0, BZ), SEG)
C.make_obj('Barrel__Dark', bm, 'Dark', brl, coll)


def ring(bm, yc, w, ht, segs=24):
    h0, h1 = yc - w / 2, yc + w / 2
    r0, r1, rc = R(h0), R(h1), R(yc)
    prof = [(h0, r0 - 0.015), (h0, r0 + ht * 0.7), (yc, rc + ht), (h1, r1 + ht * 0.7), (h1, r1 - 0.015)]
    C.lathe(bm, prof, 'Y', (0, 0, BZ), segs)


bm = bmesh.new()
ring(bm, 0.42, 0.09, 0.035)
ring(bm, -0.90, 0.09, 0.035)
C.lathe(bm, [(-2.89, 0.44), (-2.93, 0.44), (-2.93, 0.53), (-2.90, 0.565), (-2.79, 0.565), (-2.79, 0.52)],
        'Y', (0, 0, BZ), 24)
C.lathe(bm, [(0.555, 0.0), (0.555, 0.15), (0.60, 0.13), (0.65, 0.068), (0.69, 0.082), (0.735, 0.10),
             (0.79, 0.093), (0.83, 0.06), (0.85, 0.0)], 'Y', (0, 0, BZ), 12)
C.make_obj('Barrel__Gold', bm, 'Gold', brl, coll)

bm = bmesh.new()
h0, h1 = -1.72, -1.48
C.lathe(bm, [(h0, R(h0) - 0.01), (h0, R(h0) + 0.014), (h1, R(h1) + 0.014), (h1, R(h1) - 0.01)],
        'Y', (0, 0, BZ), 24)
C.make_obj('Barrel__White', bm, 'White', brl, coll)

bm = bmesh.new()
TR = [(0.40, 0.0), (0.40, 0.11), (0.545, 0.11), (0.60, 0.11), (0.62, 0.09), (0.62, 0.0)]
C.lathe(bm, TR, 'X', (0, 0, BZ), 12)
C.lathe(bm, C.mirror_prof(TR), 'X', (0, 0, BZ), 12)
C.lathe(bm, [(1.48, 0.0), (1.48, 0.075), (1.585, 0.075), (1.61, 0.10), (1.64, 0.10), (1.64, 0.065),
             (1.60, 0.05), (1.60, 0.0)], 'Z', (0, VENT_Y, 0), 12)
C.make_obj('Barrel__Iron', bm, 'Iron', brl, coll)

# ------------------------------------------------------------------ carriage
CHEEK = [(-0.40, 0.30), (-0.49, 0.42), (-0.50, 0.70), (-0.44, 0.86), (-0.30, 0.96), (-0.14, 1.00),
         (-0.099, 0.901), (0.0, 0.86), (0.099, 0.901), (0.14, 1.00), (0.32, 0.97), (0.62, 0.83),
         (1.05, 0.58), (1.50, 0.32), (1.70, 0.21), (1.78, 0.12), (1.74, 0.02), (1.66, 0.0),
         (1.40, 0.0), (0.90, 0.14), (0.40, 0.30)]
XI, XO = 0.57, 0.75


def shear_v(v):
    y = v.co.y
    if y > 0.8:
        k = 0.19 * (y - 0.8) / 0.98
        v.co.x -= k if v.co.x > 0 else -k


def span(y):
    zs = []
    n = len(CHEEK)
    for i in range(n):
        (y0, z0), (y1, z1) = CHEEK[i], CHEEK[(i + 1) % n]
        if y0 != y1 and (y0 - y) * (y1 - y) <= 0:
            zs.append(z0 + (z1 - z0) * (y - y0) / (y1 - y0))
    return min(zs), max(zs)


wood = bmesh.new()
iron = bmesh.new()
gold = bmesh.new()
paint = bmesh.new()


def strip(bm, pts, s, w=0.09, t0=-0.006, t1=0.02):
    n = len(pts)
    P = [Vector(p) for p in pts]
    rings = []
    xc = s * (XI + XO) / 2
    xa, xb = xc - w / 2, xc + w / 2
    for k in range(n):
        if k == 0:
            d = P[1] - P[0]
        elif k == n - 1:
            d = P[-1] - P[-2]
        else:
            d = P[k + 1] - P[k - 1]
        d.normalize()
        nrm = Vector((-d.y, d.x))
        b = P[k] + nrm * t0
        t = P[k] + nrm * t1
        rings.append([bm.verts.new((xa, b.x, b.y)), bm.verts.new((xb, b.x, b.y)),
                      bm.verts.new((xb, t.x, t.y)), bm.verts.new((xa, t.x, t.y))])
    faces = []
    for k in range(n - 1):
        A, B = rings[k], rings[k + 1]
        for j in range(4):
            jn = (j + 1) % 4
            faces.append(bm.faces.new((A[j], A[jn], B[jn], B[j])))
    faces.append(bm.faces.new(rings[0]))
    faces.append(bm.faces.new(rings[-1]))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    for r in rings:
        for v in r:
            shear_v(v)


def strap(bm, yc, s, w=0.07, pad=0.014, padtop=0.03):
    y0, y1 = yc - w / 2, yc + w / 2
    b0, t0 = span(y0)
    b1, t1 = span(y1)
    xi, xo = XI - pad, XO + pad
    if s < 0:
        xi, xo = -xo, -xi
    c = [(xi, y0, b0 - pad), (xo, y0, b0 - pad), (xo, y1, b1 - pad), (xi, y1, b1 - pad),
         (xi, y0, t0 + padtop), (xo, y0, t0 + padtop), (xo, y1, t1 + padtop), (xi, y1, t1 + padtop)]
    v, f = C._hexa(bm, [Vector(p) for p in c])
    for vv in v:
        shear_v(vv)


for s in (1, -1):
    # cheek
    part = bmesh.new()
    lo, hi = (XI, XO) if s > 0 else (-XO, -XI)
    C.prism(part, CHEEK, 'X', lo, hi, bevel=0.03, segs=2)
    C.triangulate_ngons(part)
    for v in part.verts:
        shear_v(v)
    C.merge(wood, part)
    # trim strips on top of the cheek
    strip(paint, [(-0.44, 0.86), (-0.30, 0.96), (-0.20, 0.987)], s)
    strip(paint, [(0.20, 0.99), (0.32, 0.97), (0.62, 0.83), (1.05, 0.58), (1.50, 0.32), (1.68, 0.22)], s)
    # iron straps round the cheek
    for yc in (-0.30, 0.45, 1.30):
        strap(iron, yc, s)
    # cap-square bracket over the trunnion
    xa, xb = (0.585, 0.735) if s > 0 else (-0.735, -0.585)
    C.box(iron, (xa, -0.19, 0.97), (xb, -0.15, 1.17))
    C.box(iron, (xa, -0.19, 1.13), (xb, 0.19, 1.17))
    C.box(iron, (xa, 0.15, 0.97), (xb, 0.19, 1.17))
    # bolts on the outer face behind the wheel
    for (by, bz) in ((0.88, 0.42), (1.20, 0.25)):
        part = bmesh.new()
        C.tube(part, (s * (XO - 0.01), by, bz), (s * (XO + 0.028), by, bz), 0.032, 0.026, sides=6)
        for v in part.verts:
            shear_v(v)
        C.merge(iron, part)
    # wheel
    wc = Vector((s * 0.92, 0, 0.7))
    TY = [(-0.08, 0.56), (-0.08, 0.675), (-0.055, 0.70), (0.055, 0.70), (0.08, 0.675), (0.08, 0.56)]
    C.lathe(iron, TY, 'X', wc, 24, closed=True)
    NAVE = [(-0.14, 0.0), (-0.14, 0.12), (-0.11, 0.16), (0.0, 0.175), (0.10, 0.155), (0.115, 0.12), (0.115, 0.0)]
    CAP = [(0.112, 0.0), (0.112, 0.115), (0.13, 0.10), (0.15, 0.065), (0.16, 0.0)]
    if s < 0:
        NAVE = C.mirror_prof(NAVE)
        CAP = C.mirror_prof(CAP)
    C.lathe(wood, NAVE, 'X', wc, 12)
    C.lathe(gold, CAP, 'X', wc, 12)
    for k in range(8):
        a = math.radians(45 * k)
        d = Vector((0, math.cos(a), math.sin(a)))
        C.tube_path(wood, [wc + d * 0.12, wc + d * 0.36, wc + d * 0.585], [0.05, 0.043, 0.036], sides=4,
                    caps=False, phase=math.pi / 4, up=(1, 0, 0))
    # stub axle between cheek and hub
    C.tube(iron, (s * 0.72, 0, 0.7), (s * 0.80, 0, 0.7), 0.07, sides=6)

# transoms, trail foot, shoe
C.box(wood, (-0.58, -0.40, 0.30), (0.58, -0.16, 0.44), bevel=0.02)
part = bmesh.new()
C.box(part, (-0.545, 0.95, 0.10), (0.545, 1.15, 0.30), bevel=0.02)
C.cut(part, [(-0.25, 0, 0), (0.25, 0, 0)], (1, 0, 0))
C.merge(wood, part)
part = bmesh.new()
C.box(part, (-0.46, 1.42, 0.02), (0.46, 1.80, 0.22), bevel=0.06, segs=2)
C.cut(part, [(-0.2, 0, 0), (0.2, 0, 0)], (1, 0, 0))
C.merge(wood, part)
C.box(iron, (-0.42, 1.45, 0.0), (0.42, 1.78, 0.035))
# cannon balls on the trail
for p in ((0.115, 1.05, 0.41), (-0.115, 1.05, 0.41), (0.0, 1.05, 0.60)):
    C.sphere(iron, p, 0.11, 10, 6)

C.make_obj('Carriage__Wood', wood, 'Wood', carr, coll)
C.make_obj('Carriage__Iron', iron, 'Iron', carr, coll)
C.make_obj('Carriage__Gold', gold, 'Gold', carr, coll)
C.make_obj('Carriage__Paint', paint, 'Paint', carr, coll)

tot = 0
for r in C.report(root):
    tot += r['tris']
    print(r)
print('TOTAL', tot)
