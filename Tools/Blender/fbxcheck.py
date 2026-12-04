# Parse an exported FBX and report every node's world transform in FBX (Y-up) space.
import os, math
from mathutils import Matrix, Euler, Vector
from io_scene_fbx import parse_fbx


def _find(e, name):
    return [c for c in e.elems if c.id == name]


def _props70(e):
    out = {}
    for p in _find(e, b'Properties70'):
        for pp in p.elems:
            out[pp.props[0]] = pp.props[4:]
    return out


def nodes(path):
    root, ver = parse_fbx.parse(path)
    objs = _find(root, b'Objects')[0]
    models = {}
    for m in _find(objs, b'Model'):
        uid = m.props[0]
        name = m.props[1].split(b'\x00')[0].decode()
        pr = _props70(m)
        t = Vector(pr.get(b'Lcl Translation', [0, 0, 0]))
        r = pr.get(b'Lcl Rotation', [0, 0, 0])
        s = Vector(pr.get(b'Lcl Scaling', [1, 1, 1]))
        mat = Matrix.Translation(t) @ Euler([math.radians(a) for a in r], 'XYZ').to_matrix().to_4x4() @ \
            Matrix.Diagonal((s.x, s.y, s.z, 1))
        models[uid] = dict(name=name, local=mat, rot=list(r), parent=None)
    for c in _find(root, b'Connections')[0].elems:
        if c.props[0] == b'OO' and c.props[1] in models and c.props[2] in models:
            models[c.props[1]]['parent'] = c.props[2]
    out = {}
    for uid, m in models.items():
        w = m['local']
        p = m['parent']
        while p is not None:
            w = models[p]['local'] @ w
            p = models[p]['parent']
        out[m['name']] = (w, m['rot'], models[m['parent']]['name'] if m['parent'] else None)
    return out
