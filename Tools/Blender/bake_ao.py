import bpy, bmesh, math
from mathutils import Vector, Matrix

AO_NAME = 'AO'
FLOOR = 0.45


def ensure_world(distance):
    sc = bpy.context.scene
    if sc.world is None:
        w = bpy.data.worlds.get('BakeWorld') or bpy.data.worlds.new('BakeWorld')
        sc.world = w
    sc.world.light_settings.distance = distance


def set_cycles(samples):
    sc = bpy.context.scene
    prev = sc.render.engine
    try:
        sc.render.engine = 'CYCLES'
    except TypeError as e:
        print('engine error', e)
        raise
    sc.cycles.samples = samples
    try:
        sc.cycles.device = 'CPU'
    except Exception:
        pass
    return prev


def make_occluder(kind, root):
    """Temporary ground (z=0) or wall (y=0) under a model, in the model's local frame."""
    me = bpy.data.meshes.new('AO_occluder')
    bm = bmesh.new()
    if kind == 'floor':
        s = 8.0
        vs = [bm.verts.new((x, y, -0.002)) for (x, y) in ((-s, -s), (s, -s), (s, s), (-s, s))]
    else:
        s = 6.0
        vs = [bm.verts.new((x, 0.004, z)) for (x, z) in ((-s, -s), (s, -s), (s, s), (-s, s))]
    bm.faces.new(vs)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new('AO_occluder', me)
    bpy.context.scene.collection.objects.link(o)
    o.matrix_world = Matrix.Translation(root.matrix_world.translation)
    return o


def add_attr(o):
    me = o.data
    a = me.color_attributes.get(AO_NAME)
    if a is not None:
        me.color_attributes.remove(a)
    a = me.color_attributes.new(name=AO_NAME, type='BYTE_COLOR', domain='CORNER')
    me.color_attributes.active_color = a
    idx = list(me.color_attributes).index(a)
    try:
        me.color_attributes.render_color_index = idx
    except Exception:
        pass
    try:
        me.color_attributes.active_color_name = AO_NAME
        me.color_attributes.default_color_name = AO_NAME
    except Exception:
        pass
    return a


def remap(o):
    me = o.data
    a = me.color_attributes[AO_NAME]
    n = len(a.data)
    buf = [0.0] * (4 * n)
    a.data.foreach_get('color', buf)
    out = []
    vals = []
    for i in range(n):
        ao = max(0.0, min(1.0, buf[4 * i]))
        v = FLOOR + (1.0 - FLOOR) * ao
        vals.append(v)
        out += [v, v, v, 1.0]
    a.data.foreach_set('color_srgb', out)
    me.update()
    return vals


def bake_model(root, occluder=None, distance=1.0, samples=64):
    sc = bpy.context.scene
    vl = bpy.context.view_layer
    vl.update()
    objs = [root] + list(root.children_recursive)
    meshes = [o for o in objs if o.type == 'MESH']
    keep = set(objs)
    hidden = []
    for o in sc.objects:
        if o not in keep and not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    occ = make_occluder(occluder, root) if occluder else None
    ensure_world(distance)
    prev = set_cycles(samples)
    for o in vl.objects:
        o.select_set(False)
    for o in meshes:
        add_attr(o)
        o.select_set(True)
    vl.objects.active = meshes[0]
    try:
        bpy.ops.object.bake(type='AO', target='VERTEX_COLORS', use_clear=True, use_selected_to_active=False)
    finally:
        for o in hidden:
            o.hide_render = False
        if occ:
            m = occ.data
            bpy.data.objects.remove(occ, do_unlink=True)
            bpy.data.meshes.remove(m)
        for o in meshes:
            o.select_set(False)
    allv = []
    per = {}
    for o in meshes:
        v = remap(o)
        per[o.name] = (round(min(v), 3), round(sum(v) / len(v), 3))
        allv += v
    return dict(model=root.name, min=round(min(allv), 3), avg=round(sum(allv) / len(allv), 3), per=per)
