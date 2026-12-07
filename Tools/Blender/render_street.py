# Contact sheets of the street pieces (session 17) in Unity's toon colours (PropKit.RoleMaterial; Paint and the
# stripes as the game might paint them) with the baked AO multiplied in, on a ground plane with 1.8 m figures for
# scale, seen three-quarter from above like the game's camera. The walls are shown stretched along X the way the
# game uses them (one piece per wall), and the junction monument is shown assembled (Island, StatueBase, a scaled
# Statue). Writes m1_street_art.png (everything) and m1_street_art_landmarks.png (the landmarks closer). Does not
# save the .blend. set=m3 draws session 18's pieces instead (Truck, PoliceCar, Sandbags; each front and back, the
# sandbags at 2, 3 and 4 m): m1_street_art_m3.png and m1_street_art_m3_top.png (from nearly straight above).
#   blender -b Downloads/CanonCity_street.blend --python Tools/Blender/render_street.py [-- out=<folder>] [-- small=<png>]
#   blender -b Downloads/CanonCity_street.blend --python Tools/Blender/render_street.py -- set=m3 [out=<folder>]
import sys, os, math, bpy
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Builds\Previews"
SMALL = None
ENGINE = 'BLENDER_EEVEE_NEXT'
SET = 'm1'
for a in argv:
    if a.startswith('set='):
        SET = a[4:]
    if a.startswith('out='):
        OUT = a[4:]
    if a.startswith('small='):
        SMALL = a[6:]
    if a.startswith('engine='):
        ENGINE = a[7:]

ROLE = {'White': (0.97, 0.96, 0.92), 'Dark': (0.06, 0.06, 0.09), 'Metal': (0.66, 0.70, 0.74),
        'Gold': (1.0, 0.78, 0.24), 'Iron': (0.22, 0.24, 0.31), 'Wood': (0.72, 0.45, 0.25), 'Roof': (0.45, 0.3, 0.25),
        'Glass': (0.70, 0.88, 0.98), 'Grass': (0.40, 0.74, 0.36), 'Stone': (0.84, 0.82, 0.78)}
# (main, second) colour per piece, as the game might paint them
PAINT = {'BusShelter': ((0.20, 0.62, 1.0), (1.0, 0.8, 0.2)), 'Kiosk': ((0.90, 0.22, 0.18), (0.20, 0.50, 0.95)),
         'WallLow': ((0.74, 0.36, 0.26), None), 'WallGarden': ((0.86, 0.70, 0.50), None),
         'Statue': ((0.80, 0.55, 0.25), None), 'StatueTeal': ((0.30, 0.66, 0.60), None),
         'StatueBase': ((1, 1, 1), None), 'Island': ((1.0, 0.45, 0.62), None), 'ClockTower': ((1.0, 0.86, 0.55), None),
         'Crane': ((1.0, 0.78, 0.10), (0.90, 0.15, 0.12)), 'SignPylon': ((0.25, 0.65, 1.0), None),
         'GateArch': ((0.86, 0.16, 0.12), None), 'Obelisk': ((1, 1, 1), None),
         'Billboard': ((0.15, 0.55, 0.95), (1.0, 0.80, 0.15)),
         # session 18: a parked car's colour and a pale box; the light bar red and blue; khaki bags, brown twine
         'Truck': ((0.90, 0.22, 0.16), (0.96, 0.93, 0.84)), 'TruckBlue': ((0.20, 0.55, 0.95), (1.0, 0.80, 0.22)),
         'PoliceCar': ((0.95, 0.12, 0.10), (0.12, 0.35, 1.0)), 'Sandbags': ((0.76, 0.66, 0.44), (0.42, 0.32, 0.20))}
GLOW = {'GateArch': (1.0, 0.72, 0.25), 'Billboard': (1.0, 0.35, 0.65), 'Kiosk': (1.0, 0.75, 0.3),
        'BusShelter': (0.95, 0.95, 1.0)}


def lin(c):
    return tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c)


def role_of(name):
    return name.split('__')[-1].split('.')[0]


_mats = {}


def preview_mat(key, role):
    main, second = PAINT.get(key, ((0.8, 0.2, 0.2), None))
    if role in ('Paint', 'PanelA', 'StripeA'):
        c = main
    elif role in ('PanelB', 'StripeB'):
        c = second or (0.3, 0.3, 0.35)
    elif role == 'Glow':
        c = GLOW.get(key, main)
    else:
        c = ROLE.get(role, (1, 0, 1))
    k = (key, role)
    if k in _mats:
        return _mats[k]
    m = bpy.data.materials.new('Prev_%s_%s' % k)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 0.8
    try:
        bsdf.inputs['Specular IOR Level'].default_value = 0.15
    except KeyError:
        pass
    cl = lin(c)
    attr = nt.nodes.new('ShaderNodeVertexColor')
    attr.layer_name = 'AO'
    gam = nt.nodes.new('ShaderNodeGamma')
    gam.inputs['Gamma'].default_value = 1 / 2.2
    nt.links.new(attr.outputs['Color'], gam.inputs['Color'])
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.blend_type = 'MULTIPLY'
    mix.inputs['Factor'].default_value = 1.0
    mix.inputs[6].default_value = (cl[0], cl[1], cl[2], 1.0)
    nt.links.new(gam.outputs['Color'], mix.inputs[7])
    nt.links.new(mix.outputs[2], bsdf.inputs['Base Color'])
    if role == 'Glow':
        bsdf.inputs['Emission Color'].default_value = (cl[0], cl[1], cl[2], 1.0)
        bsdf.inputs['Emission Strength'].default_value = 0.7
    _mats[k] = m
    return m


def plain_mat(name, c, emit=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    cl = lin(c)
    bsdf.inputs['Base Color'].default_value = (cl[0], cl[1], cl[2], 1.0)
    bsdf.inputs['Roughness'].default_value = 0.9
    if emit:
        bsdf.inputs['Emission Color'].default_value = (cl[0], cl[1], cl[2], 1.0)
        bsdf.inputs['Emission Strength'].default_value = emit
    return m


sc = bpy.context.scene
NAMES = ('BusShelter', 'Kiosk', 'WallLow', 'WallGarden', 'Statue', 'StatueBase', 'Island', 'ClockTower', 'Crane',
         'SignPylon', 'GateArch', 'Obelisk', 'Billboard')
if SET == 'm3':
    NAMES = ('Truck', 'PoliceCar', 'Sandbags')
roots = {n: bpy.data.objects[n] for n in NAMES if n in bpy.data.objects}
for o in sc.objects:
    o.hide_render = True


def paint(root, key):
    for o in root.children:
        if o.type == 'MESH':
            o.data.materials.clear()
            o.data.materials.append(preview_mat(key, role_of(o.name)))
            o.hide_render = False
    root.hide_render = False


def dup(root, key):
    """A copy of a piece (its own mesh data, so it can take other colours)."""
    r2 = root.copy()
    sc.collection.objects.link(r2)
    for o in root.children:
        o2 = o.copy()
        if o.type == 'MESH':
            o2.data = o.data.copy()
        sc.collection.objects.link(o2)
        o2.parent = r2
        o2.matrix_parent_inverse = Matrix.Identity(4)
    paint(r2, key)
    return r2


def place(root, x, y, z=0.0, yaw=0.0, scale=(1, 1, 1)):
    root.location = (x, y, z)
    root.rotation_euler = (0, 0, math.radians(yaw))
    root.scale = scale


for n, r in roots.items():
    paint(r, n)

if SET == 'm3':
    # ---- session 18: each vehicle front-on and turned to show its back; the sandbags stretched like the game
    place(roots['Truck'], 0.0, 0.0)
    tr2 = dup(roots['Truck'], 'TruckBlue')
    place(tr2, 5.6, 1.5, yaw=155)
    place(roots['PoliceCar'], 11.0, -0.5)
    pc2 = dup(roots['PoliceCar'], 'PoliceCar')
    place(pc2, 14.6, 0.8, yaw=160)
    place(roots['Sandbags'], 20.5, -1.6)
    sb4 = dup(roots['Sandbags'], 'Sandbags')
    place(sb4, 20.5, 1.4, scale=(4.0 / 3.0, 1, 1))
    sb2 = dup(roots['Sandbags'], 'Sandbags')
    place(sb2, 25.6, -0.6, yaw=90, scale=(2.0 / 3.0, 1, 1))
    extra = [tr2, pc2, sb4, sb2]
    FIGS = ((-2.4, -2.6), (8.6, -1.6), (18.0, -2.8), (23.8, 1.0), (27.6, 1.2))
    LABELS = (('Truck', 0.0, -5.6), ('Truck (back)', 5.6, -3.9), ('PoliceCar', 11.0, -3.6),
              ('PoliceCar (back)', 14.6, -2.6), ('Sandbags 3 m', 20.5, -2.9), ('Sandbags 4 m', 20.5, 3.4),
              ('Sandbags 2 m', 25.6, -2.6))
else:
  # ---- layout: small pieces in front (y = 0), landmarks behind
  place(roots['BusShelter'], 0.0, 0.0)
  place(roots['Kiosk'], 6.0, 0.0)
  place(roots['WallLow'], 15.5, 0.0, scale=(4.0, 1, 1))                 # one piece stretched to 8 m
  place(roots['WallGarden'], 15.5, 3.2, scale=(3.0, 1, 1))              # one piece stretched to 6 m
  lw2 = dup(roots['WallLow'], 'WallLow')
  place(lw2, 23.0, -1.0, yaw=90, scale=(1.0, 1, 1))                      # and at its own 2 m length
  place(roots['Statue'], 27.0, 0.0)
  # the junction monument as the game assembles it
  place(roots['Island'], 37.0, 2.0)
  place(roots['StatueBase'], 37.0, 2.0, 0.35)
  st2 = dup(roots['Statue'], 'StatueTeal')
  place(st2, 37.0, 2.0, 0.35 + 1.4, scale=(1.4, 1.4, 1.4))
  # landmarks
  place(roots['ClockTower'], 1.0, 16.0)
  place(roots['SignPylon'], 10.0, 14.0)
  place(roots['Obelisk'], 16.0, 16.0)
  place(roots['Billboard'], 25.0, 15.0)
  place(roots['GateArch'], 14.0, 27.0)
  place(roots['Crane'], 44.0, 32.0)
  extra = [lw2, st2]
  FIGS = ((-2.6, -0.6), (3.0, -1.2), (8.2, -1.3), (12.0, -1.2), (24.8, 0.2), (31.0, -1.5), (4.6, 15.0),
          (12.6, 13.0), (14.0, 25.8), (40.6, 30.0), (28.0, 13.3))

# ---- ground, figures, labels
me = bpy.data.meshes.new('SheetGround')
s = 200.0
me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
ground = bpy.data.objects.new('SheetGround', me)
sc.collection.objects.link(ground)
ground.data.materials.append(plain_mat('SheetGroundMat', (0.56, 0.58, 0.60)))
fig_mat = plain_mat('FigureMat', (1.0, 0.45, 0.15))
import bmesh
figs = []
for (x, y) in FIGS:
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.26, radius2=0.22, depth=1.42,
                          matrix=Matrix.Translation((0, 0, 0.71)))
    bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=0.2, matrix=Matrix.Translation((0, 0, 1.6)))
    fm = bpy.data.meshes.new('Figure')
    bm.to_mesh(fm)
    bm.free()
    f = bpy.data.objects.new('Figure', fm)
    sc.collection.objects.link(f)
    f.location = (x, y, 0)
    f.data.materials.append(fig_mat)
    figs.append(f)

CAM_YAW = 28.0
CAM_ELEV = 38.0
lbl_mat = plain_mat('LabelMat', (0.12, 0.12, 0.14))
labels = []


def label(text, x, y, size=0.7):
    cu = bpy.data.curves.new('Lbl_' + text, 'FONT')
    cu.body = text
    cu.size = size
    cu.align_x = 'CENTER'
    t = bpy.data.objects.new('Lbl_' + text, cu)
    sc.collection.objects.link(t)
    t.location = (x, y, 0.01)
    t.rotation_euler = (0, 0, math.radians(CAM_YAW))
    t.data.materials.append(lbl_mat)
    labels.append(t)


if SET == 'm3':
    for (t, x, y) in LABELS:
        label(t, x, y, 0.6)
else:
    label('BusShelter', 0.0, -2.2)
    label('Kiosk', 6.0, -2.4)
    label('WallLow x4', 15.5, -1.4)
    label('WallGarden x3', 15.5, 4.6)
    label('WallLow', 23.0, -2.8)
    label('Statue', 27.0, -2.0)
    label('Island + StatueBase + Statue x1.4', 37.0, -2.6)
    label('ClockTower', 1.0, 12.2)
    label('SignPylon', 10.0, 12.6)
    label('Obelisk', 16.0, 13.9)
    label('Billboard', 25.0, 13.5)
    label('GateArch', 14.0, 25.2)
    label('Crane', 44.0, 29.0, 1.0)

# ---- camera, light, world
cam_data = bpy.data.cameras.new('SheetCam')
cam_data.type = 'ORTHO'
cam = bpy.data.objects.new('SheetCam', cam_data)
sc.collection.objects.link(cam)
sc.camera = cam
cam.rotation_euler = (math.radians(90 - CAM_ELEV), 0, math.radians(CAM_YAW))
sun_data = bpy.data.lights.new('SheetSun', 'SUN')
sun_data.energy = 3.4
sun_data.angle = math.radians(2)
sun = bpy.data.objects.new('SheetSun', sun_data)
sc.collection.objects.link(sun)
sun.rotation_euler = (math.radians(42), 0, math.radians(-35))
w = sc.world or bpy.data.worlds.new('SheetWorld')
sc.world = w
w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs['Color'].default_value = (0.55, 0.62, 0.72, 1.0)
bg.inputs['Strength'].default_value = 0.9

try:
    sc.render.engine = ENGINE
except TypeError:
    sc.render.engine = 'CYCLES'
if sc.render.engine == 'CYCLES':
    sc.cycles.samples = 24
    sc.cycles.device = 'CPU'
sc.view_settings.view_transform = 'Standard'
sc.view_settings.look = 'None'
sc.render.film_transparent = False
sc.render.image_settings.file_format = 'PNG'
sc.render.resolution_percentage = 100
try:
    sc.eevee.shadow_ray_count = 2
    sc.eevee.use_shadows = True
except AttributeError:
    pass


def fit(objs, rx, ry, margin=1.06):
    """Points the ortho camera so every vertex of objs is in frame at rx x ry pixels."""
    dg = bpy.context.evaluated_depsgraph_get()
    bpy.context.view_layer.update()
    R = cam.rotation_euler.to_matrix()
    right, up, fwd = R.col[0], R.col[1], -R.col[2]
    lo = [1e9, 1e9]
    hi = [-1e9, -1e9]
    for o in objs:
        oe = o.evaluated_get(dg)
        M = oe.matrix_world
        for v in oe.data.vertices:
            p = M @ v.co
            a, b = p.dot(right), p.dot(up)
            lo = [min(lo[0], a), min(lo[1], b)]
            hi = [max(hi[0], a), max(hi[1], b)]
    cx, cy = (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2
    w, h = hi[0] - lo[0], hi[1] - lo[1]
    # Blender's ortho scale spans the image's longer side
    cam_data.ortho_scale = (max(w, h * rx / ry) if rx >= ry else max(h, w * ry / rx)) * margin
    cam.location = right * cx + up * cy - fwd * 300.0
    cam_data.clip_end = 1000.0
    sc.render.resolution_x, sc.render.resolution_y = rx, ry


def meshes_of(rs):
    out = []
    for r in rs:
        out += [o for o in r.children if o.type == 'MESH']
    return out


def shoot(path, objs, rx, ry, margin=1.06):
    fit(objs, rx, ry, margin)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print('RENDER', path, rx, 'x', ry, 'ortho %.1f m' % cam_data.ortho_scale)


everything = meshes_of(list(roots.values()) + extra) + figs
if SET == 'm3':
    shoot(os.path.join(OUT, 'm1_street_art_m3.png'), everything, 2400, 1300, 1.04)
    # from nearly straight above, as the lanes are read from the cannon and the isometric camera
    cam.rotation_euler = (math.radians(8), 0, 0)
    for t in labels:
        t.rotation_euler = (0, 0, 0)
    shoot(os.path.join(OUT, 'm1_street_art_m3_top.png'), everything, 2400, 1100, 1.04)
else:
    shoot(os.path.join(OUT, 'm1_street_art.png'), everything, 2400, 1500, 1.03)
    land = meshes_of([roots[n] for n in ('ClockTower', 'SignPylon', 'Obelisk', 'Billboard', 'GateArch', 'Island',
                                         'StatueBase')] + [st2])
    for t in labels:
        t.hide_render = True
    shoot(os.path.join(OUT, 'm1_street_art_landmarks.png'), land, 2200, 1400, 1.02)
if SMALL and SET != 'm3':
    small = meshes_of([roots[n] for n in ('BusShelter', 'Kiosk', 'WallLow', 'WallGarden', 'Statue')] + [lw2])
    shoot(SMALL, small, 2200, 900, 1.04)
    shoot(SMALL.replace('.png', '_statue.png'), meshes_of([roots['Statue']]), 900, 1100, 1.1)
    shoot(SMALL.replace('.png', '_crane.png'), meshes_of([roots['Crane']]), 1600, 1400, 1.04)
