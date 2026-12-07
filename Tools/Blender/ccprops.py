# Helpers for building Cannon City props in Blender (bpy/bmesh). Z up, front = -Y.
import bpy, bmesh, math
from mathutils import Vector, Matrix

EXPORT_DIR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Assets\CannonCity\Resources\Props"
# The city's own props stream with the city kit (session 16: Addressables), so they live outside Resources
STREAMED_DIR = r"C:\Users\farman.TERAFORTLHR\Downloads\CannonCity\Assets\CannonCity\Streamed\Props"
STREAMED = {'WaterTower', 'UtilityPole', 'Awning', 'FireEscape', 'SolarPanel',
            # session 17: the street pieces of the session 15 layout (build_street.py)
            'BusShelter', 'Kiosk', 'WallLow', 'WallGarden', 'Statue', 'StatueBase', 'Island', 'ClockTower',
            'Crane', 'SignPylon', 'GateArch', 'Obelisk', 'Billboard',
            # session 18 (M3): build_street.py's lane truck, patrol car and checkpoint sandbags
            'Truck', 'PoliceCar', 'Sandbags'}

ROLE_COLORS = {
    'Paint': (0.80, 0.06, 0.05), 'Wood': (0.42, 0.20, 0.07), 'Iron': (0.06, 0.065, 0.08),
    'Gold': (1.0, 0.62, 0.08), 'White': (0.92, 0.92, 0.88), 'Dark': (0.01, 0.01, 0.012),
    'PanelA': (0.95, 0.12, 0.10), 'PanelB': (1.0, 0.85, 0.15), 'Lines': (0.85, 0.85, 0.8),
    'Smoke': (0.85, 0.85, 0.9), 'Glow': (1.0, 0.65, 0.15), 'Roof': (0.10, 0.30, 0.45),
    'Metal': (0.50, 0.53, 0.58), 'StripeA': (0.04, 0.40, 0.18), 'StripeB': (0.95, 0.93, 0.86),
    'Solar': (0.03, 0.08, 0.30),
    # session 17
    'Glass': (0.45, 0.74, 0.95), 'Grass': (0.13, 0.50, 0.10), 'Stone': (0.84, 0.82, 0.78),
}

MPOS = {}   # model-space position of each empty (root at origin while building)

AX = {
    'X': (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))),
    'Y': (Vector((0, 1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))),
    'Z': (Vector((0, 0, 1)), Vector((1, 0, 0)), Vector((0, 1, 0))),
}


def get_mat(role):
    m = bpy.data.materials.get(role)
    if m is None:
        m = bpy.data.materials.new(role)
        m.use_nodes = True
        bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        c = ROLE_COLORS[role]
        bsdf.inputs['Base Color'].default_value = (c[0], c[1], c[2], 1.0)
        bsdf.inputs['Roughness'].default_value = 0.55
        if role in ('Gold', 'Metal', 'Iron'):
            bsdf.inputs['Metallic'].default_value = 0.6 if role != 'Iron' else 0.3
        if role == 'Glow':
            try:
                bsdf.inputs['Emission Color'].default_value = (c[0], c[1], c[2], 1.0)
                bsdf.inputs['Emission Strength'].default_value = 2.0
            except KeyError:
                pass
        m.diffuse_color = (c[0], c[1], c[2], 1.0)
    return m


def get_coll(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
    return c


def clear_coll(name):
    c = bpy.data.collections.get(name)
    if c:
        for o in list(c.all_objects):
            data = o.data
            bpy.data.objects.remove(o, do_unlink=True)
            if isinstance(data, bpy.types.Mesh) and data.users == 0:
                bpy.data.meshes.remove(data)
    return get_coll(name)


def empty(name, pos, parent=None, coll=None, size=0.25, kind='PLAIN_AXES'):
    o = bpy.data.objects.new(name, None)
    assert o.name == name, o.name
    o.empty_display_type = kind
    o.empty_display_size = size
    coll.objects.link(o)
    pos = Vector(pos)
    MPOS[name] = pos
    if parent is not None:
        o.parent = parent
        o.matrix_parent_inverse = Matrix.Identity(4)
        o.location = pos - MPOS[parent.name]
    else:
        o.location = pos
    return o


def make_obj(name, bm, role, parent, coll, smooth=True, angle=35.0, recalc=False, matidx=False):
    if recalc:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    off = MPOS[parent.name] if parent is not None else Vector()
    me.transform(Matrix.Translation(-off))
    o = bpy.data.objects.new(name, me)
    assert o.name == name, o.name
    coll.objects.link(o)
    if parent is not None:
        o.parent = parent
        o.matrix_parent_inverse = Matrix.Identity(4)
        o.location = (0, 0, 0)
    me.materials.append(get_mat(role))
    n = len(me.polygons)
    me.polygons.foreach_set('material_index', [0] * n)
    me.polygons.foreach_set('use_smooth', [bool(smooth)] * n)
    if smooth and angle is not None:
        me.set_sharp_from_angle(angle=math.radians(angle))
    me.update()
    return o


def merge(dst, src, free=True):
    vmap = {}
    for v in src.verts:
        vmap[v] = dst.verts.new(v.co)
    for f in src.faces:
        dst.faces.new([vmap[v] for v in f.verts])
    if free:
        src.free()
    return dst


def lathe(bm, prof, axis='Z', center=(0, 0, 0), segs=24, phase=0.0, closed=False, rmod=None, recalc=False):
    """Surface of revolution. prof = [(h, r), ...]. Outward normals when the profile runs
    'clockwise' in (h right, r up): up from a pole at low h, along +h on the outside, down to a pole."""
    a, u, v = AX[axis]
    c = Vector(center)
    rings = []
    for (h, r) in prof:
        if r < 1e-7:
            rings.append([bm.verts.new(c + a * h)])
        else:
            ring = []
            for j in range(segs):
                t = 2 * math.pi * j / segs + phase
                rr = r * (rmod(j, t) if rmod else 1.0)
                ring.append(bm.verts.new(c + a * h + (u * math.cos(t) + v * math.sin(t)) * rr))
            rings.append(ring)
    faces = []
    n = len(rings)
    pairs = [(i, i + 1) for i in range(n - 1)]
    if closed:
        pairs.append((n - 1, 0))
    for i0, i1 in pairs:
        A, B = rings[i0], rings[i1]
        if len(A) == 1 and len(B) == 1:
            continue
        for j in range(segs):
            jn = (j + 1) % segs
            if len(A) == 1:
                f = bm.faces.new((A[0], B[jn], B[j]))
            elif len(B) == 1:
                f = bm.faces.new((A[j], A[jn], B[0]))
            else:
                f = bm.faces.new((A[j], A[jn], B[jn], B[j]))
            faces.append(f)
    if recalc:
        bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def _hexa(bm, c):
    """8 corners in order: (-,-,-),(+,-,-),(+,+,-),(-,+,-),(-,-,+),(+,-,+),(+,+,+),(-,+,+) of a local frame."""
    v = [bm.verts.new(p) for p in c]
    idx = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    faces = [bm.faces.new([v[i] for i in q]) for q in idx]
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    return v, faces


def box(bm, mn, mx, bevel=0.0, segs=1):
    mn, mx = Vector(mn), Vector(mx)
    c = []
    for z in (mn.z, mx.z):
        for (x, y) in ((mn.x, mn.y), (mx.x, mn.y), (mx.x, mx.y), (mn.x, mx.y)):
            c.append(Vector((x, y, z)))
    v, faces = _hexa(bm, c)
    if bevel > 0:
        edges = list({e for f in faces for e in f.edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=segs, profile=0.5,
                        affect='EDGES', clamp_overlap=True)
    return v


def frame_from(d, up=(0, 0, 1)):
    d = Vector(d).normalized()
    up = Vector(up)
    side = d.cross(up)
    if side.length < 1e-6:
        side = d.cross(Vector((1, 0, 0)))
        if side.length < 1e-6:
            side = d.cross(Vector((0, 1, 0)))
    side.normalize()
    upv = side.cross(d).normalized()
    return d, side, upv


def bar(bm, p0, p1, w, h, up=(0, 0, 1), bevel=0.0):
    """Box from p0 to p1, w across (side), h along up."""
    p0, p1 = Vector(p0), Vector(p1)
    d, side, upv = frame_from(p1 - p0, up)
    c = []
    for p in (p0, p1):
        pass
    corners = []
    for p in (p0, p1):
        corners.append([p - side * w / 2 - upv * h / 2, p + side * w / 2 - upv * h / 2,
                        p + side * w / 2 + upv * h / 2, p - side * w / 2 + upv * h / 2])
    # local frame: x=side, y=d, z=up -> order (-,-,-),(+,-,-),(+,+,-),(-,+,-),(-,-,+)...
    A, B = corners
    c = [A[0], A[1], B[1], B[0], A[3], A[2], B[2], B[3]]
    v, faces = _hexa(bm, c)
    if bevel > 0:
        edges = list({e for f in faces for e in f.edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, profile=0.5,
                        affect='EDGES', clamp_overlap=True)
    return v


def tube(bm, p0, p1, r0, r1=None, sides=6, caps=True, phase=0.0, up=(0, 0, 1)):
    p0, p1 = Vector(p0), Vector(p1)
    if r1 is None:
        r1 = r0
    d, s, u = frame_from(p1 - p0, up)
    rings = []
    for p, r in ((p0, r0), (p1, r1)):
        ring = []
        for j in range(sides):
            t = 2 * math.pi * j / sides + phase
            ring.append(bm.verts.new(p + (s * math.cos(t) + u * math.sin(t)) * r))
        rings.append(ring)
    faces = []
    A, B = rings
    for j in range(sides):
        jn = (j + 1) % sides
        faces.append(bm.faces.new((A[j], B[j], B[jn], A[jn])))   # outward winding
    if caps:
        faces.append(bm.faces.new(A))
        faces.append(bm.faces.new(B))
        bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def tube_path(bm, pts, radii, sides=6, caps=True, phase=0.0, up=(0, 0, 1)):
    """Tube through several points (rings at each point; extra rings give vertex AO resolution)."""
    pts = [Vector(p) for p in pts]
    d, s, u = frame_from(pts[-1] - pts[0], up)
    rings = []
    for p, r in zip(pts, radii):
        rings.append([bm.verts.new(p + (s * math.cos(2 * math.pi * j / sides + phase) +
                                        u * math.sin(2 * math.pi * j / sides + phase)) * r) for j in range(sides)])
    faces = []
    for A, B in zip(rings, rings[1:]):
        for j in range(sides):
            jn = (j + 1) % sides
            faces.append(bm.faces.new((A[j], B[j], B[jn], A[jn])))
    if caps:
        faces.append(bm.faces.new(rings[0]))
        faces.append(bm.faces.new(rings[-1]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def cut(bm, coords, normal):
    """Bisect everything in bm with planes through each point along normal (adds AO resolution)."""
    for co in coords:
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=Vector(co), plane_no=Vector(normal), dist=1e-5)


def mirror_prof(p):
    """Profile for the mirrored side of an axis (h -> -h), keeping outward winding."""
    return [(-h, r) for (h, r) in reversed(p)]


def prism(bm, outline, axis, lo, hi, bevel=0.0, segs=1):
    """Extrude a 2D outline along an axis. For axis 'X' the outline is (y, z); 'Y': (x, z); 'Z': (x, y)."""
    def P(a, b, w):
        if axis == 'X':
            return Vector((w, a, b))
        if axis == 'Y':
            return Vector((a, w, b))
        return Vector((a, b, w))
    A = [bm.verts.new(P(a, b, lo)) for (a, b) in outline]
    B = [bm.verts.new(P(a, b, hi)) for (a, b) in outline]
    n = len(outline)
    faces = [bm.faces.new(A), bm.faces.new(B)]
    for j in range(n):
        jn = (j + 1) % n
        faces.append(bm.faces.new((A[j], A[jn], B[jn], B[j])))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    if bevel > 0:
        capedges = list({e for f in faces[:2] for e in f.edges})
        bmesh.ops.bevel(bm, geom=capedges, offset=bevel, segments=segs, profile=0.5,
                        affect='EDGES', clamp_overlap=True)
    return A + B


def sphere(bm, c, r, useg=12, vseg=8, scale=(1, 1, 1)):
    m = Matrix.Translation(Vector(c)) @ Matrix.Diagonal(Vector((scale[0], scale[1], scale[2], 1.0)))
    res = bmesh.ops.create_uvsphere(bm, u_segments=useg, v_segments=vseg, radius=r, matrix=m)
    return res['verts']


def triangulate_ngons(bm):
    ng = [f for f in bm.faces if len(f.verts) > 4]
    if ng:
        bmesh.ops.triangulate(bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY')


def apply_mods(o):
    dg = bpy.context.evaluated_depsgraph_get()
    oe = o.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(oe)
    old = o.data
    o.modifiers.clear()
    o.data = me
    if old.users == 0:
        bpy.data.meshes.remove(old)
    me.name = o.name
    return o


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def check(o):
    bm = bmesh.new()
    bm.from_mesh(o.data)
    nonman = sum(1 for e in bm.edges if not e.is_manifold)
    boundary = sum(1 for e in bm.edges if e.is_boundary)
    loose_v = sum(1 for v in bm.verts if not v.link_faces)
    loose_e = sum(1 for e in bm.edges if not e.link_faces)
    # signed volume per connected part (only meaningful for closed parts)
    seen = set()
    neg = 0
    parts = 0
    for f in bm.faces:
        if f.index in seen:
            continue
        stack = [f]
        comp = []
        seen.add(f.index)
        while stack:
            g = stack.pop()
            comp.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        parts += 1
        closed = all(e.is_manifold for g in comp for e in g.edges)
        if closed:
            vol = 0.0
            for g in comp:
                vs = [v.co for v in g.verts]
                for i in range(1, len(vs) - 1):
                    vol += vs[0].dot(vs[i].cross(vs[i + 1])) / 6.0
            if vol < 0:
                neg += 1
    ngons = sum(1 for f in bm.faces if len(f.verts) > 4)
    bm.free()
    return dict(name=o.name, tris=tris(o), parts=parts, inverted_closed_parts=neg, nonmanifold=nonman,
                boundary=boundary, loose_v=loose_v, loose_e=loose_e, ngons=ngons)


def descendants(root):
    return [root] + list(root.children_recursive)


def export_fbx(root, filename):
    import os
    folder = STREAMED_DIR if os.path.splitext(filename)[0] in STREAMED else EXPORT_DIR
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, filename)
    vl = bpy.context.view_layer
    for o in vl.objects:
        o.select_set(False)
    old = root.location.copy()
    root.location = (0, 0, 0)
    vl.update()
    objs = descendants(root)
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    vl.objects.active = root
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
                             bake_anim=False, path_mode='STRIP', colors_type='SRGB',
                             prioritize_active_color=True)
    root.location = old
    for o in objs:
        o.select_set(False)
    vl.update()
    return path, os.path.getsize(path)


def report(root):
    out = []
    for o in descendants(root):
        if o.type == 'MESH':
            out.append(check(o))
    return out
