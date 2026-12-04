# export_fix.py - temporary fix for Blender 4.5's FBX exporter with bake_space_transform=True.
#
# THE BUG
#   With "Apply Transform" (bake_space_transform=True), io_scene_fbx bakes the axis conversion G (Blender Z-up
#   -> FBX Y-up) into meshes AND empties (ObjectWrapper.use_bake_space_transform includes 'EMPTY' in 4.5).
#   For a child whose parent is baked, fbx_object_matrix() computes
#       inverse(parent's FBX local matrix) @ parent's Blender local matrix @ child's local matrix @ inverse(G).
#   That equals the correct G @ L @ inverse(G) only when the parent is the root: there the parent's FBX local
#   matrix is (its Blender local matrix) @ inverse(G). One level deeper, the parent's FBX local matrix is
#   already G @ Lp @ inverse(G), so the result is wrong. Nodes two or more levels below the root get a stray
#   90 degree X rotation and a wrong translation. Seen in Cannon.fbx before the fix: Barrel__Paint got
#   Lcl Rotation 90 X and Lcl Translation (0,-1,1); Muzzle and FuseTip were also wrong. In Unity the barrel
#   and carriage would point into the ground. Files whose nodes are all direct children of the root (the
#   city props, the Fx meshes) are not affected: their output is byte-identical with or without the fix.
#
# THE FIX
#   For an object node whose parent is an object node and both are baked, return G @ L @ inverse(G)
#   (its Blender local matrix conjugated into FBX space). The geometry is already multiplied by G by the
#   exporter, so the FBX world matrix of every node becomes G @ (Blender world matrix) @ inverse(G) with no
#   rotation on any node. Every other case falls through to the original function. The patch lives only in
#   memory while the export callable runs and is always restored afterwards; nothing on disk is changed.
#
# USE (inside Blender, after the scripts in ccprops.py's header have built and baked the models)
#   import sys; sys.path.insert(0, SCRATCHPAD)
#   import ccprops as C, export_fix as X
#   X.run_with_fix(lambda: C.export_fbx(bpy.data.objects['Cannon'], 'Cannon.fbx'))
#   X.run_with_fix(lambda: C.export_fbx(bpy.data.objects['Parachute'], 'Parachute.fbx'))
#   Then check the result with fbxcheck.py (see verify() below).
import io_scene_fbx.fbx_utils as fu

_ORIGINAL = fu.ObjectWrapper.fbx_object_matrix


def _patched(self, scene_data, rest=False, local_space=False, global_space=False):
    parent = self.parent
    if (not local_space and not global_space and parent is not None
            and self._tag == 'OB' and parent._tag == 'OB'
            and not self.parented_to_armature and self.has_valid_parent(scene_data.objects)
            and self.use_bake_space_transform(scene_data) and parent.use_bake_space_transform(scene_data)):
        L = self.matrix_rest_local if rest else self.matrix_local
        return scene_data.settings.global_matrix @ L @ scene_data.settings.global_matrix_inv
    return _ORIGINAL(self, scene_data, rest, local_space, global_space)


def run_with_fix(export_callable):
    """Patch ObjectWrapper.fbx_object_matrix, run export_callable(), restore the original. Returns its result."""
    fu.ObjectWrapper.fbx_object_matrix = _patched
    try:
        return export_callable()
    finally:
        fu.ObjectWrapper.fbx_object_matrix = _ORIGINAL


def verify(root, path):
    """Compare every exported node's FBX world matrix with G @ (Blender model-space matrix) @ inverse(G).
    Returns a list of (name, translation error, rotation error, Lcl Rotation) for nodes that are off."""
    import bpy
    from bpy_extras.io_utils import axis_conversion
    import fbxcheck as FC
    G = axis_conversion(to_forward='-Z', to_up='Y').to_4x4()
    got = FC.nodes(path)
    bpy.context.view_layer.update()
    rinv = root.matrix_world.inverted()
    bad = []
    for o in [root] + list(root.children_recursive):
        exp = G @ (rinv @ o.matrix_world) @ G.inverted()
        w, rot, _par = got[o.name]
        dt = (w.translation - exp.translation).length
        dr = max(abs(a - b) for ra, rb in zip(w.to_3x3(), exp.to_3x3()) for a, b in zip(ra, rb))
        if dt > 1e-4 or dr > 1e-4 or any(abs(x) > 1e-4 for x in rot):
            bad.append((o.name, round(dt, 4), round(dr, 4), rot))
    return bad
