import sys, importlib, math, bmesh, bpy
from mathutils import Vector, Matrix
SCR = r"C:SERSARMAN.TERAFORTLHRDOWNLOADSCANNONCITYTOOLSBLENDER"
if SCR not in sys.path:
    sys.path.insert(0, SCR)
import ccprops as C
importlib.reload(C)

WHICH = globals().get('WHICH', ('WaterTower', 'UtilityPole', 'Awning', 'FireEscape', 'SolarPanel'))


def summary(root):
    tot = 0
    for r in C.report(root):
        tot += r['tris']
        print('  ', r)
    print(root.name, 'TOTAL', tot)


# ======================================================================= WaterTower
def water_tower():
    coll = C.clear_coll('WaterTower')
    root = C.empty('WaterTower', (0, 0, 0), None, coll, 0.8, 'ARROWS')
    wood = bmesh.new()
    iron = bmesh.new()
    roof = bmesh.new()
    gold = bmesh.new()
    # deck
    C.lathe(wood, [(1.58, 0.0), (1.58, 1.31), (1.75, 1.31), (1.75, 0.0)], 'Z', (0, 0, 0), 24)
    # tank with plank grooves; rings stand just beside each hoop (never under one) so the vertex AO shows
    # the hoops' contact shade without smearing it over the whole stave
    def rt(z):
        pts = [(1.79, 1.20), (2.90, 1.23), (4.00, 1.20)]
        for (h0, r0), (h1, r1) in zip(pts, pts[1:]):
            if h0 <= z <= h1:
                return r0 + (r1 - r0) * (z - h0) / (h1 - h0)
        return 1.2
    HOOPS = (2.05, 2.95, 3.80)
    TANK = [(1.75, 0.0), (1.75, 1.16), (1.79, 1.20)]
    for zc in HOOPS:
        TANK += [(zc - 0.055, rt(zc - 0.055)), (zc + 0.055, rt(zc + 0.055))]
    TANK += [(4.00, 1.20), (4.05, 1.16), (4.05, 0.0)]
    C.lathe(wood, TANK, 'Z', (0, 0, 0), 40, rmod=lambda j, t: 0.974 if j % 4 == 0 else 1.0)
    for zc in HOOPS:
        z0, z1 = zc - 0.045, zc + 0.045
        r = max(rt(z0), rt(z1))
        C.lathe(iron, [(z0, r - 0.045), (z0, r + 0.025), (z1, r + 0.025), (z1, r - 0.045)], 'Z', (0, 0, 0), 32)
    # legs
    feet = []
    tops = []
    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
        f = Vector((sx * 0.84, sy * 0.84, 0.0))
        t = Vector((sx * 0.66, sy * 0.66, 1.58))
        feet.append(f)
        tops.append(t)
        C.tube(iron, f, t, 0.075, sides=4, phase=math.pi / 4)
    # X bracing on each side, plus a frame under the deck
    for i in range(4):
        a, b = i, (i + 1) % 4
        fa = feet[a] + (tops[a] - feet[a]) * 0.08
        fb = feet[b] + (tops[b] - feet[b]) * 0.08
        ta = feet[a] + (tops[a] - feet[a]) * 0.92
        tb = feet[b] + (tops[b] - feet[b]) * 0.92
        C.tube(iron, fa, tb, 0.022, sides=4)
        C.tube(iron, fb, ta, 0.022, sides=4)
        C.bar(iron, tops[a] + Vector((0, 0, -0.04)), tops[b] + Vector((0, 0, -0.04)), 0.09, 0.08)
    C.bar(iron, (-1.25, 0, 1.53), (1.25, 0, 1.53), 0.10, 0.10)
    C.bar(iron, (0, -1.25, 1.53), (0, 1.25, 1.53), 0.10, 0.10)
    # ladder on the front (-Y) side
    LY = -1.40
    lad = bmesh.new()
    for sx in (-0.22, 0.22):
        C.bar(lad, (sx, LY, 0.0), (sx, LY, 3.95), 0.045, 0.05)
        for z in (1.665, 2.5, 3.55):
            C.bar(lad, (sx, LY + 0.02, z), (sx, -1.18 if z > 1.7 else -1.28, z), 0.03, 0.03)
    for k in range(13):
        z = 0.30 + 0.30 * k
        C.bar(lad, (-0.22, LY, z), (0.22, LY, z), 0.03, 0.03)
    C.cut(lad, [(0, 0, 1.05), (0, 0, 2.05), (0, 0, 2.95)], (0, 0, 1))
    C.merge(iron, lad)
    # roof and finial
    C.lathe(roof, [(4.04, 0.0), (4.04, 1.34), (4.07, 1.40), (4.12, 1.40), (4.16, 1.34), (4.85, 0.16), (4.90, 0.0)],
            'Z', (0, 0, 0), 32)
    C.tube(gold, (0, 0, 4.84), (0, 0, 4.93), 0.04, sides=8)
    C.sphere(gold, (0, 0, 5.0), 0.1, 12, 6)
    C.make_obj('Tank__Wood', wood, 'Wood', root, coll)
    C.make_obj('Frame__Iron', iron, 'Iron', root, coll)
    C.make_obj('Roof__Roof', roof, 'Roof', root, coll)
    C.make_obj('Finial__Gold', gold, 'Gold', root, coll)
    summary(root)
    return root


# ======================================================================= UtilityPole
def utility_pole():
    coll = C.clear_coll('UtilityPole')
    root = C.empty('UtilityPole', (0, 0, 0), None, coll, 0.8, 'ARROWS')
    AY = -0.155
    wires = [(-0.85, AY, 7.05), (0.0, AY, 7.05), (0.85, AY, 7.05)]
    for i, p in enumerate(wires):
        C.empty('Wire%d' % i, p, root, coll, 0.12, 'SPHERE')
    wood = bmesh.new()
    white = bmesh.new()
    metal = bmesh.new()
    iron = bmesh.new()
    pr = lambda z: 0.14 - 0.04 * z / 7.42
    C.lathe(wood, [(0.0, 0.0), (0.0, 0.14), (0.8, pr(0.8)), (3.6, pr(3.6)), (6.35, pr(6.35)), (7.42, 0.10),
                   (7.50, 0.07), (7.50, 0.0)], 'Z', (0, 0, 0), 10)
    C.box(wood, (-1.0, AY - 0.06, 6.74), (1.0, AY + 0.06, 6.86), bevel=0.015)
    for sx in (-1, 1):
        C.bar(iron, (sx * 0.55, AY, 6.745), (sx * 0.04, -0.10, 6.30), 0.035, 0.012, up=(0, -1, 0))
    INS = [(6.86, 0.0), (6.86, 0.03), (6.90, 0.03), (6.90, 0.07), (6.935, 0.06), (6.95, 0.04), (6.975, 0.06),
           (7.0, 0.05), (7.03, 0.035), (7.05, 0.0)]
    for (x, y, z) in wires:
        C.lathe(white, INS, 'Z', (x, y, 0), 8)
    # transformer drum on the street side
    TY = -0.375
    C.lathe(metal, [(5.42, 0.0), (5.42, 0.21), (5.45, 0.24), (5.95, 0.24), (5.95, 0.26), (5.99, 0.22), (6.04, 0.0)],
            'Z', (0, TY, 0), 12)
    for sx in (-0.09, 0.09):
        C.tube(white, (sx, TY, 5.99), (sx, TY, 6.12), 0.03, 0.022, sides=6)
    for z in (5.53, 5.85):
        C.box(iron, (-0.07, TY + 0.2, z - 0.03), (0.07, -0.09, z + 0.03))
    # climbing pegs
    for k in range(8):
        z = 2.2 + 0.45 * k
        a = math.radians(5 if k % 2 == 0 else 185)
        d = Vector((math.cos(a), math.sin(a), 0))
        C.tube(iron, Vector((0, 0, z)) + d * 0.07, Vector((0, 0, z + 0.02)) + d * 0.30, 0.018, sides=6)
    C.make_obj('Pole__Wood', wood, 'Wood', root, coll)
    C.make_obj('Insulators__White', white, 'White', root, coll)
    C.make_obj('Transformer__Metal', metal, 'Metal', root, coll)
    C.make_obj('Hardware__Iron', iron, 'Iron', root, coll)
    summary(root)
    return root


# ======================================================================= Awning
def awning():
    coll = C.clear_coll('Awning')
    root = C.empty('Awning', (0, 0, 0), None, coll, 0.5, 'ARROWS')
    NS, CPS = 11, 3
    sw = 3.0 / NS
    ncol = NS * CPS + 1
    xs = [-1.5 + i * sw / CPS for i in range(ncol)]
    rows = []
    for k in range(4):
        s = k / 3
        rows.append((-1.3 * s, -0.45 * s + 0.07 * math.sin(math.pi * s)))
    bm = bmesh.new()
    G = [[bm.verts.new((x, y, z)) for x in xs] for (y, z) in rows]
    drops = [0.21, 0.30, 0.30]
    bot = []
    for i, x in enumerate(xs):
        d = drops[i % CPS] if i % CPS != 0 else 0.21
        bot.append(bm.verts.new((x, -1.32, -0.45 - d)))
    G.append(bot)
    for r in range(4):
        for i in range(ncol - 1):
            f = bm.faces.new((G[r][i], G[r + 1][i], G[r + 1][i + 1], G[r][i + 1]))
            f.material_index = (i // CPS) % 2
    for side, col in ((-1, 0), (1, ncol - 1)):
        W = bm.verts.new((xs[col], 0.0, -0.45))
        for r in range(3):
            if side < 0:
                f = bm.faces.new((W, G[r + 1][col], G[r][col]))
            else:
                f = bm.faces.new((W, G[r][col], G[r + 1][col]))
            f.material_index = 0
    me = bpy.data.meshes.new('Awning_tmp')
    bm.to_mesh(me)
    bm.free()
    tmp = bpy.data.objects.new('Awning_tmp', me)
    coll.objects.link(tmp)
    me.materials.append(C.get_mat('StripeA'))
    me.materials.append(C.get_mat('StripeB'))
    so = tmp.modifiers.new('Solidify', 'SOLIDIFY')
    so.thickness = 0.015
    so.offset = -1.0
    so.use_even_offset = True
    so.use_rim = True
    C.apply_mods(tmp)
    src = bmesh.new()
    src.from_mesh(tmp.data)
    for idx, role in ((0, 'StripeA'), (1, 'StripeB')):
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
        C.make_obj('Awning__' + role, dst, role, root, coll)
    src.free()
    tm = tmp.data
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.meshes.remove(tm)
    iron = bmesh.new()
    for sx in (-1, 1):
        C.tube(iron, (sx * 1.43, -0.01, -0.80), (sx * 1.43, -1.27, -0.475), 0.018, sides=6)
        C.box(iron, (sx * 1.43 - 0.04, -0.02, -0.86), (sx * 1.43 + 0.04, 0.0, -0.74))
    C.make_obj('Arms__Iron', iron, 'Iron', root, coll)
    summary(root)
    return root


# ======================================================================= FireEscape
def fire_escape():
    coll = C.clear_coll('FireEscape')
    root = C.empty('FireEscape', (0, 0, 0), None, coll, 0.5, 'ARROWS')
    bm = bmesh.new()
    # platform frame
    C.box(bm, (-1.5, -0.05, -0.07), (1.5, 0.0, 0.0))
    C.box(bm, (-1.5, -1.1, -0.07), (1.5, -1.05, 0.0))
    C.box(bm, (-1.5, -1.05, -0.07), (-1.45, -0.05, 0.0))
    C.box(bm, (1.45, -1.05, -0.07), (1.5, -0.05, 0.0))
    # slats, with an opening over the stair
    for k in range(7):
        yc = -0.12 - 0.145 * k
        y0, y1 = yc - 0.045, yc + 0.045
        if -1.0 <= yc <= -0.40:
            C.box(bm, (-1.45, y0, -0.035), (-1.22, y1, -0.005))
            C.box(bm, (-0.20, y0, -0.035), (1.45, y1, -0.005))
        else:
            C.box(bm, (-1.45, y0, -0.035), (1.45, y1, -0.005))
    # railing: corner posts, top and bottom rails, balusters
    for x in (-1.48, 1.48):
        for y in (-1.08, -0.02):
            C.box(bm, (x - 0.02, y - 0.02, 0.0), (x + 0.02, y + 0.02, 1.0))
    for z, h in ((0.98, 0.04), (0.13, 0.03)):
        C.bar(bm, (-1.5, -1.08, z), (1.5, -1.08, z), 0.05, h)
        for x in (-1.48, 1.48):
            C.bar(bm, (x, -1.1, z), (x, 0.0, z), 0.05, h)
    for k in range(11):
        x = -1.25 + 0.25 * k
        C.box(bm, (x - 0.011, -1.091, 0.0), (x + 0.011, -1.069, 0.97))
    for x in (-1.48, 1.48):
        for y in (-0.27, -0.54, -0.81):
            C.box(bm, (x - 0.011, y - 0.011, 0.0), (x + 0.011, y + 0.011, 0.97))
    # stair from the left end (x -1.2, z 0) down to the right end of the platform below (x 1.2, z -3)
    top = Vector((-1.2, 0, 0.0))
    botm = Vector((1.2, 0, -3.0))
    d = (botm - top).normalized()
    for y in (-0.43, -0.97):
        C.bar(bm, top + Vector((0, y, 0.05)) - d * 0.12, botm + Vector((0, y, 0.05)) + d * 0.02, 0.03, 0.16)
    for k in range(1, 12):
        x = -1.2 + 0.2 * k
        z = -0.25 * k
        C.box(bm, (x - 0.12, -0.955, z - 0.025), (x + 0.08, -0.445, z))
    rail0 = top + Vector((0, -0.97, 0.9)) + d * 0.25
    rail1 = botm + Vector((0, -0.97, 0.9)) - d * 0.35
    C.bar(bm, rail0, rail1, 0.035, 0.035)
    for t in (0.08, 0.92):
        p = rail0 + (rail1 - rail0) * t
        C.box(bm, (p.x - 0.015, -0.985, p.z - 0.85), (p.x + 0.015, -0.955, p.z))
    # brackets back to the wall
    for x in (-1.25, 1.25):
        C.bar(bm, (x, -0.02, -0.85), (x, -1.05, -0.08), 0.04, 0.05, up=(0, 1, 1))
        C.box(bm, (x - 0.06, -0.02, -0.95), (x + 0.06, 0.0, -0.75))
    # cuts along the long bars (slats, rails, stringers) and through the balusters so the vertex AO can
    # be light in the middle of a bar and dark only where it meets another
    C.cut(bm, [(-0.75, 0, 0), (0.0, 0, 0), (0.75, 0, 0)], (1, 0, 0))
    C.cut(bm, [(0, 0, 0.5)], (0, 0, 1))
    C.make_obj('FireEscape__Iron', bm, 'Iron', root, coll)
    summary(root)
    return root


# ======================================================================= SolarPanel
def solar_panel():
    coll = C.clear_coll('SolarPanel')
    root = C.empty('SolarPanel', (0, 0, 0), None, coll, 0.5, 'ARROWS')
    solar = bmesh.new()
    white = bmesh.new()
    metal = bmesh.new()
    tilt = Matrix.Rotation(math.radians(25), 4, 'X')
    ZC = 0.56

    def M(cx):
        return Matrix.Translation((cx, 0, ZC)) @ tilt

    for cx in (-0.53, 0.53):
        m = M(cx)
        # solar cells: 3 x 5 grid with shallow insets
        part = bmesh.new()
        nx, ns = 3, 5
        X0, X1, S0, S1 = -0.47, 0.47, -0.77, 0.77
        grid = [[part.verts.new((X0 + (X1 - X0) * i / nx, S0 + (S1 - S0) * j / ns, 0.0)) for i in range(nx + 1)]
                for j in range(ns + 1)]
        faces = []
        for j in range(ns):
            for i in range(nx):
                faces.append(part.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i])))
        part.normal_update()
        bmesh.ops.inset_individual(part, faces=faces, thickness=0.02, depth=-0.006)
        part.transform(m)
        C.merge(solar, part)
        # white edge frame (closed ring)
        part = bmesh.new()
        lvls = []
        for (hx, hs, n) in ((0.5, 0.8, -0.05), (0.5, 0.8, 0.012), (0.47, 0.77, 0.012), (0.47, 0.77, -0.05)):
            lvls.append([part.verts.new((-hx, -hs, n)), part.verts.new((hx, -hs, n)),
                         part.verts.new((hx, hs, n)), part.verts.new((-hx, hs, n))])
        fl = []
        for a in range(4):
            A_, B_ = lvls[a], lvls[(a + 1) % 4]
            for k in range(4):
                kn = (k + 1) % 4
                fl.append(part.faces.new((A_[k], A_[kn], B_[kn], B_[k])))
        bmesh.ops.recalc_face_normals(part, faces=fl)
        part.transform(m)
        C.merge(white, part)
        # back plate
        part = bmesh.new()
        C.box(part, (-0.47, -0.77, -0.05), (0.47, 0.77, -0.035))
        part.transform(m)
        C.merge(metal, part)
    # rails under both panels, legs, feet, braces
    m0 = M(0.0)
    legs = []
    for s in (-0.5, 0.5):
        p = m0 @ Vector((0, s, -0.08))
        C.bar(metal, (-1.06, p.y, p.z), (1.06, p.y, p.z), 0.05, 0.05, up=(0, -math.sin(math.radians(25)), math.cos(math.radians(25))))
        legs.append(p)
    for x in (-0.95, 0.0, 0.95):
        for p in legs:
            C.box(metal, (x - 0.025, p.y - 0.025, 0.0), (x + 0.025, p.y + 0.025, p.z - 0.01))
    for x in (-0.95, 0.95):
        C.box(metal, (x - 0.03, legs[0].y - 0.08, 0.0), (x + 0.03, legs[1].y + 0.08, 0.04))
        C.bar(metal, (x, legs[0].y + 0.03, 0.04), (x, legs[1].y - 0.02, legs[1].z - 0.06), 0.03, 0.02, up=(1, 0, 0))
    C.make_obj('Panels__Solar', solar, 'Solar', root, coll, smooth=False)
    C.make_obj('Panels__White', white, 'White', root, coll)
    C.make_obj('Stand__Metal', metal, 'Metal', root, coll)
    summary(root)
    return root


BUILDERS = {'WaterTower': water_tower, 'UtilityPole': utility_pole, 'Awning': awning,
            'FireEscape': fire_escape, 'SolarPanel': solar_panel}
for name in WHICH:
    BUILDERS[name]()
