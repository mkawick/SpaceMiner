"""Postibule player ship: Svala (swallow). Small, sleek starter ship, Northern Lights Sanctuary + Nordic Modern.
Front faces -Y, up is +Z. Roughly the size of the Grix Vilin Konjic (~5 units long)."""
import os, math
src = open('postibule.py').read()
exec(src[:src.index('# ---------------------------------------------------------------- Grävare')])
from mathutils import Vector

def plate(name, outline, z, thick, material, coll, dihedral=0.0, side=1):
    """Flat plate from an XY outline (x >= 0 side), extruded by thick, tilted up by dihedral about the Y axis."""
    bm = bmesh.new()
    vs = [bm.verts.new((x * side, y, 0)) for x, y in outline]
    f = bm.faces.new(vs if side > 0 else list(reversed(vs)))
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, vec=(0, 0, thick), verts=[v for v in ext['geom'] if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.rotate(bm, verts=bm.verts, matrix=Matrix.Rotation(math.radians(dihedral) * side, 3, 'Y').inverted())
    bmesh.ops.translate(bm, vec=(0, 0, z), verts=bm.verts)
    return from_bm(bm, name, material, coll, False)

def build_svala(coll):
    root = empty('Post_Svala', (0, 0, 0), coll, size=0.6, kind='PLAIN_AXES')
    parts = []
    # fuselage: slim teardrop in three clinker layers (white over grey over blue keel)
    parts.append(ellipsoid('hullTop', (0, -0.1, 0.12), (0.42, 2.35, 0.28), P['hull'], coll, 32, 14))
    parts.append(ellipsoid('hullMid', (0, 0.0, 0.0), (0.47, 2.3, 0.19), P['hull2'], coll, 32, 10))
    parts.append(ellipsoid('hullLow', (0, 0.1, -0.12), (0.36, 2.0, 0.17), P['blue'], coll, 28, 10))
    # player colour: spine stripe and thin side strakes
    parts.append(ellipsoid('spine', (0, 0.6, 0.37), (0.05, 1.1, 0.035), P['team'], coll, 16, 8))
    for sx in (1, -1):
        parts.append(ellipsoid('strake', (0.45 * sx, -0.2, 0.03), (0.04, 1.6, 0.05), P['team'], coll, 12, 6))
    for y, rx, rz, zc in ((-0.35, 0.43, 0.3, 0.05), (0.75, 0.4, 0.27, 0.05)):
        parts.append(torus('band', (0, y, zc), 1.0, 0.025, P['gold'], coll, 32, 6, rot=(90, 0, 0)))
        parts[-1].scale = (rx, 1, rz)
    # canopy forward, gold rim
    parts.append(ellipsoid('canopy', (0, -1.0, 0.33), (0.27, 0.62, 0.18), P['glass'], coll, 20, 10))
    parts.append(ellipsoid('canopyRim', (0, -1.0, 0.27), (0.31, 0.68, 0.05), P['gold'], coll, 20, 6))
    # aurora lantern under the belly
    parts.append(ellipsoid('core', (0, 0.1, -0.27), (0.24, 0.9, 0.08), P['aurora'], coll, 20, 8))
    # swept wings, short (starter ship): white plate, gold leading edge, blue tip, team-colour band
    wing = [(0.3, -0.7), (1.55, 0.35), (1.6, 0.75), (0.3, 0.55)]
    for sx in (1, -1):
        parts.append(plate('wing', wing, 0.0, 0.06, P['hull'], coll, dihedral=6, side=sx))
        parts.append(segment('lead', (0.32 * sx, -0.72, 0.03), (1.56 * sx, 0.33, 0.19), 0.04, 0.03, P['gold'], coll, 8))
        parts.append(plate('band', [(0.95, -0.12), (1.2, 0.09), (1.2, 0.68), (0.95, 0.64)], 0.012, 0.06, P['team'], coll, dihedral=6, side=sx))
        parts.append(plate('tip', [(1.42, 0.2), (1.62, 0.37), (1.65, 0.76), (1.42, 0.73)], 0.012, 0.06, P['blue'], coll, dihedral=6, side=sx))
        parts.append(ellipsoid('tipGlow', (1.66 * sx, 0.6, 0.2), (0.04, 0.12, 0.04), P['aurora'], coll, 8, 6))
        # wing-root guns: slim gold barrels with aurora muzzles
        base = Vector((0.55 * sx, -0.5, 0.0)); tip = Vector((0.55 * sx, -1.75, 0.0))
        parts.append(ellipsoid('gunPod', tuple(base), (0.1, 0.35, 0.09), P['hull2'], coll, 12, 8))
        parts.append(segment('gun', tuple(base), tuple(tip), 0.05, 0.04, P['gold'], coll, 10))
        parts.append(ellipsoid('muzzle', tuple(tip), (0.045, 0.045, 0.045), P['aurora'], coll, 8, 6))
    # forked swallow tail: two long swept fins, angled up and out, gold edges, team-colour tips
    tail = [(0.12, 1.2), (0.95, 2.6), (0.8, 2.75), (0.08, 2.0)]
    for sx in (1, -1):
        parts.append(plate('tail', tail, 0.1, 0.05, P['hull'], coll, dihedral=28, side=sx))
        parts.append(plate('tailTip', [(0.72, 2.25), (0.95, 2.6), (0.8, 2.75), (0.6, 2.4)], 0.115, 0.05, P['team'], coll, dihedral=28, side=sx))
    # small dorsal fin, gold
    parts.append(disc('dorsal', (0, 1.35, 0.34), 0.4, 0.11, P['gold'], coll, (0, 90, 90), verts=16, thick=0.03))
    # twin engines at the tail with aurora glow
    for sx in (1, -1):
        a0 = Vector((0.24 * sx, 1.7, 0.0)); a1 = Vector((0.24 * sx, 2.25, -0.02))
        parts.append(segment('nacelle', tuple(a0 + Vector((0, -0.5, 0))), tuple(a0), 0.16, 0.17, P['hull2'], coll, 14))
        parts.append(segment('nozzle', tuple(a0), tuple(a1), 0.14, 0.18, P['blue'], coll, 14))
        parts.append(torus('nozzleRing', tuple(a1 + Vector((0, -0.08, 0))), 0.17, 0.02, P['gold'], coll, 20, 6, rot=(90, 0, 0)))
        parts.append(ellipsoid('nozzleGlow', tuple(a1), (0.15, 0.025, 0.15), P['aurora'], coll, 14, 4))
    body = join([p for p in parts if p], 'Body'); body.parent = root
    # small faction flag decal on the dorsal side, behind the canopy
    flag = quad('Flag', (0, -0.15, 0.43), 0.32, P['flag'], coll); flag.parent = root
    # sockets
    engines(root, coll, [('Engine_L', (0.24, 2.3, -0.02)), ('Engine_R', (-0.24, 2.3, -0.02))])
    thr = empty('Thrusters', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    for nm, p in (('Thruster_FL', (0.55, -1.2, 0.0)), ('Thruster_FR', (-0.55, -1.2, 0.0)),
                  ('Thruster_BL', (0.45, 1.4, 0.0)), ('Thruster_BR', (-0.45, 1.4, 0.0))):
        e = empty(nm, p, coll, thr, size=0.25, kind='SINGLE_ARROW')
        e.rotation_euler = (0, 0, math.radians(-90 if p[0] > 0 else 90))
    for nm, x in (('FiringPoint_L', 0.55), ('FiringPoint_R', -0.55)):
        empty(nm, (x, -1.82, 0.0), coll, root, size=0.2, kind='SINGLE_ARROW')
    return root

c = new_coll('Svala'); r = build_svala(c)
print('TRIS', r.name, tri_count(r))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Postibule_Svala.blend'))
print('DONE')
