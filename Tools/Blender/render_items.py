# Contact sheet of the pickups in their role colours with the baked AO (vertex colour 'AO') multiplied in, the
# way ToonLit's _VertexAO reads it in Unity (the stored sRGB value used as a plain factor). Rows: 45 deg from
# the front-right, 45 deg from the back-left, 60 deg from the side, 35 deg from the front, and lying on the
# back (front up) at 50 deg. Does not save the .blend.
#   blender -b Downloads/CanonCity_items.blend --python Tools/Blender/render_items.py -- out=<png> [items=A,B] [low=1]
# items= draws only those (the sheet narrows to fit; fit=<m> draws them bigger); low=1 adds a row from the side at 4 deg (wheels on the ground).
import sys, os, math, bpy
import numpy as np
from mathutils import Vector

ITEMS = ('MedKit', 'Bandage', 'Grenade', 'Vest', 'AmmoBox', 'Smoke', 'Sticky', 'Skateboard', 'Bazooka', 'Impulse',
         'FireBomb', 'Flash')
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Builds\Previews\items_blender.png"
ENGINE = 'BLENDER_EEVEE_NEXT'
for a in argv:
    if a.startswith('out='):
        OUT = a[4:]
    if a.startswith('engine='):
        ENGINE = a[7:]
    if a.startswith('items='):
        ITEMS = tuple(n for n in a[6:].split(',') if n)
LOW = 'low=1' in argv

# Unity's toon colours (sRGB) per role; Paint/PanelB per item as the game paints them
ROLE = {'White': (0.97, 0.96, 0.92), 'Dark': (0.06, 0.06, 0.09), 'Metal': (0.66, 0.70, 0.74),
        'Gold': (1.0, 0.78, 0.24), 'Iron': (0.22, 0.24, 0.31), 'Wood': (0.72, 0.45, 0.25)}
PAINT = {'MedKit': (0.88, 0.14, 0.14), 'Bandage': (0.88, 0.14, 0.14), 'Grenade': (0.35, 0.50, 0.25),
         'Vest': (0.20, 0.40, 0.95), 'AmmoBox': (1.0, 0.85, 0.30), 'Smoke': (0.55, 0.62, 0.72),
         'Sticky': (0.85, 0.20, 0.18), 'Skateboard': (0.20, 0.55, 0.95), 'Bazooka': (0.42, 0.50, 0.24),
         'Impulse': (0.62, 0.28, 0.95), 'FireBomb': (0.95, 0.38, 0.14), 'Flash': (0.86, 0.88, 0.90)}
SECOND = {'Vest': (0.30, 0.33, 0.40), 'Smoke': (0.95, 0.85, 0.30), 'Sticky': (0.62, 0.90, 0.22),
          'Skateboard': (1.0, 0.55, 0.10), 'Bazooka': (0.78, 0.66, 0.40), 'Impulse': (0.25, 0.85, 0.95),
          'FireBomb': (0.96, 0.86, 0.55)}
SPACING = 0.8


def lin(c):
    return tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c)


def role_of(name):
    r = name.split('__')[-1]
    return r.split('.')[0]


def preview_mat(item, role):
    if role in ('Paint', 'PanelA', 'StripeA'):
        c = PAINT[item]
    elif role == 'Glow':
        c = PAINT[item]
    elif role in ('PanelB', 'StripeB'):
        c = SECOND.get(item, (0.3, 0.3, 0.35))
    else:
        c = ROLE.get(role, (1, 0, 1))
    m = bpy.data.materials.new('Prev_%s_%s' % (item, role))
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 0.75
    try:
        bsdf.inputs['Specular IOR Level'].default_value = 0.2
    except KeyError:
        pass
    attr = nt.nodes.new('ShaderNodeVertexColor')
    attr.layer_name = 'AO'
    gam = nt.nodes.new('ShaderNodeGamma')
    gam.inputs['Gamma'].default_value = 1 / 2.2
    nt.links.new(attr.outputs['Color'], gam.inputs['Color'])
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.blend_type = 'MULTIPLY'
    mix.inputs['Factor'].default_value = 1.0
    cl = lin(c)
    mix.inputs[6].default_value = (cl[0], cl[1], cl[2], 1.0)
    nt.links.new(gam.outputs['Color'], mix.inputs[7])
    nt.links.new(mix.outputs[2], bsdf.inputs['Base Color'])
    return m


sc = bpy.context.scene
WIDTH = max(SPACING * (len(ITEMS) - 1) + 0.85, 1.6)   # metres across the sheet (keeps it wider than tall)
roots = [bpy.data.objects[n] for n in ITEMS if n in bpy.data.objects]
FIT = 0.5          # each item drawn with its largest side this long (true sizes in the labels)
for a in argv:
    if a.startswith('fit='):
        FIT = float(a[4:])   # e.g. fit=1.2 with items=<one> for a close look
for i, r in enumerate(roots):
    r.location = (ITEMS.index(r.name) * SPACING, 0, 0)
    size = list(r.get('bbox_size', (FIT, FIT, FIT)))
    r['sheet_label'] = '%s  %.2f x %.2f x %.2f m' % (r.name, size[0], size[1], size[2])
    r.scale = (FIT / max(size),) * 3
    for o in r.children:
        if o.type == 'MESH':
            o.data.materials.clear()
            o.data.materials.append(preview_mat(r.name, role_of(o.name)))
            o.hide_render = False
for o in sc.objects:
    if o.type == 'MESH' and (o.parent is None or o.parent.name not in ITEMS):
        o.hide_render = True

# camera, light, world
cam_data = bpy.data.cameras.new('SheetCam')
cam_data.type = 'ORTHO'
cam_data.ortho_scale = WIDTH
cam = bpy.data.objects.new('SheetCam', cam_data)
sc.collection.objects.link(cam)
sc.camera = cam
sun_data = bpy.data.lights.new('SheetSun', 'SUN')
sun_data.energy = 3.2
sun_data.angle = math.radians(3)
sun = bpy.data.objects.new('SheetSun', sun_data)
sc.collection.objects.link(sun)
w = sc.world or bpy.data.worlds.new('SheetWorld')
sc.world = w
w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs['Color'].default_value = (0.42, 0.47, 0.55, 1.0)
bg.inputs['Strength'].default_value = 1.0

try:
    sc.render.engine = ENGINE
except TypeError:
    sc.render.engine = 'CYCLES'
if sc.render.engine == 'CYCLES':
    sc.cycles.samples = 32
    sc.cycles.device = 'CPU'
sc.view_settings.view_transform = 'Standard'
sc.view_settings.look = 'None'
sc.render.film_transparent = False
sc.render.resolution_x = int(1900 * WIDTH / (SPACING * 6 + 0.85))
sc.render.resolution_y = 460
sc.render.resolution_percentage = 100
sc.render.image_settings.file_format = 'PNG'

# labels under the items (first row only)
labels = []
for r in roots:
    cu = bpy.data.curves.new('Lbl_' + r.name, 'FONT')
    cu.body = r['sheet_label']
    cu.size = 0.045
    cu.align_x = 'CENTER'
    t = bpy.data.objects.new('Lbl_' + r.name, cu)
    sc.collection.objects.link(t)
    t.data.materials.append(preview_mat('MedKit', 'White'))
    labels.append((t, r))

VIEWS = [(45, 30, 0, True), (45, 210, 0, False), (60, 90, 0, False), (35, -20, 0, False), (50, 20, -90, False)]
if LOW:
    VIEWS.append((4, 90, 0, False))
rows = []
mid = Vector((SPACING * (len(ITEMS) - 1) / 2, 0, 0))
for k, (elev, yaw, tipx, lab) in enumerate(VIEWS):
    e = math.radians(elev)
    d = Vector((0, math.cos(e), -math.sin(e)))
    cam.location = mid - d * 10
    cam.rotation_euler = (math.radians(90 - elev), 0, 0)
    sun.rotation_euler = (math.radians(40), 0, math.radians(-40))
    for r in roots:
        r.rotation_euler = (math.radians(tipx), 0, math.radians(yaw))
    for t, r in labels:
        t.hide_render = not lab
        t.location = r.location + Vector((0, -0.3, -0.38))
        t.rotation_euler = (math.radians(90 - elev), 0, 0)
    path = os.path.join(os.path.dirname(OUT), '_items_row%d.png' % k)
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    px = np.empty(len(img.pixels), dtype=np.float32)
    img.pixels.foreach_get(px)
    rows.append(px.reshape(img.size[1], img.size[0], 4))
    bpy.data.images.remove(img)
    os.remove(path)
    print('row', k, 'elev', elev, 'yaw', yaw, 'tip', tipx)

gap = np.ones((6, rows[0].shape[1], 4), dtype=np.float32)
stack = []
for r in reversed(rows):            # Blender images are stored bottom row first
    stack += [r, gap]
sheet = np.concatenate(stack[:-1], axis=0)
out = bpy.data.images.new('ItemsSheet', sheet.shape[1], sheet.shape[0], alpha=True)
out.pixels.foreach_set(sheet.ravel())
out.filepath_raw = OUT
out.file_format = 'PNG'
out.save()
print('SHEET', OUT, sheet.shape[1], 'x', sheet.shape[0], 'engine', sc.render.engine)
