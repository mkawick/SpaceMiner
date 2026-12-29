"""Grix unit: Strazarnica (watchtower). Same conventions as buildings.py (front -Y, up +Z).
A chitin spire like a shell or termite mound: hex base slab, stacked tapering hex tiers with Croatian
red / white / blue bands, carapace ribs, lumpy growths, a big glowing sensor eye at the top flanked by
two mandible emitters, and a ring of antennae that turns slowly (Spin_Z_Antennae). No power lamp:
Grix carry their own generators, so the eye always glows."""
import os, math, random
exec(open('helpers.py').read())
from mathutils import Vector, Matrix
random.seed(71)

def build_strazarnica(coll):
    root = empty('Grix_Strazarnica', (0, 0, 0), coll, size=1.2, kind='PLAIN_AXES')
    parts = []
    parts.append(hexprism('slab', (0, 0), 4.0, 0.6, M['chitin2'], coll, z0=0.0, rot=math.radians(30)))
    parts.append(hexprism('slabRim', (0, 0), 3.7, 0.12, M['team'], coll, z0=0.6, rot=math.radians(30)))
    # stacked tiers, tapering, with Croatian bands
    z = 0.72
    tiers = [(2.4, 1.6, 'chitin'), (2.2, 0.3, 'red'), (2.1, 0.3, 'white'), (2.0, 0.3, 'blue'),
             (1.8, 2.2, 'chitin'), (1.6, 1.8, 'chitin2'), (1.35, 1.6, 'chitin'), (1.2, 0.25, 'team')]
    for rr, hh, mk in tiers:
        parts.append(hexprism('tier', (0, 0), rr, hh, M[mk], coll, z0=z)); z += hh
    top = z
    # lumpy growths on the tiers (termite-mound texture)
    for k in range(18):
        a = random.uniform(0, 2 * math.pi)
        zz = random.uniform(1.0, top - 0.8)
        rr = 2.4 - (zz / top) * 1.2
        parts.append(ellipsoid('lump', (math.cos(a) * rr, math.sin(a) * rr, zz), (0.45, 0.45, 0.6), M['chitin'], coll, 10, 8))
    # carapace ribs from the slab up the sides
    for i in range(6):
        a = math.radians(60 * i)
        c, s = math.cos(a), math.sin(a)
        pts = [(c * 3.6, s * 3.6, 0.6), (c * 3.0, s * 3.0, 2.6), (c * 2.0, s * 2.0, 5.0), (c * 1.3, s * 1.3, top - 0.4)]
        parts += limb('rib', pts, [0.32, 0.26, 0.2, 0.14], M['chitin'], coll, verts=8)
        parts.append(ellipsoid('ribNode', pts[1], (0.26, 0.26, 0.26), M['glow'], coll, 10, 6))
    # the head: a crown with the big sensor eye facing front
    hz = top + 1.1
    parts.append(ellipsoid('crown', (0, 0, hz), (1.5, 1.5, 1.2), M['chitin2'], coll, 24, 12))
    parts.append(ellipsoid('eye', (0, -1.15, hz + 0.1), (0.85, 0.55, 0.75), M['eye'], coll, 20, 12))
    o = disc('eyeRim', (0, -1.2, hz + 0.1), 0.95, 0.85, M['white'], coll, (90, 0, 0), 28, 0.05)
    parts.append(o)
    # mandible emitters flanking the eye, pointing forward
    for sx in (1, -1):
        pts = [(sx * 1.2, -0.7, hz - 0.6), (sx * 1.75, -1.7, hz - 0.5), (sx * 1.55, -2.6, hz - 0.3), (sx * 0.85, -3.0, hz - 0.2)]
        parts += limb('mandible', pts, [0.28, 0.22, 0.15, 0.08], M['chitin'], coll, verts=8)
        parts.append(ellipsoid('emitter', pts[-1], (0.16, 0.16, 0.16), M['glow'], coll, 10, 6))
    # antennae ring that turns slowly
    ant = []
    for k in range(6):
        a = 2 * math.pi * k / 6
        c, s = math.cos(a), math.sin(a)
        W = 1.18  # ring widened 18%
        ant += limb('antenna', [(c * 0.6, s * 0.6, 0), (c * 1.1 * W, s * 1.1 * W, 0.9), (c * 1.4 * W, s * 1.4 * W, 1.6)], [0.07, 0.05, 0.03], M['chitin'], coll, joints=False, verts=6)
        ant.append(ellipsoid('antennaTip', (c * 1.4 * W, s * 1.4 * W, 1.62), (0.09, 0.09, 0.09), M['red'] if k % 2 else M['white'], coll, 8, 5))
    ant.append(hexprism('antennaHub', (0, 0), 0.7, 0.25, M['blue'], coll, z0=-0.1))
    an = join(ant, 'Spin_Z_Antennae'); an.location = (0, 0, hz + 1.05); an.parent = root
    # flag on the back of the head, facing backwards (built at the origin, turned upright, then moved into place)
    flag = quad('Flag', (0, 0, 0), 0.7, M['flag'], coll)
    flag.data.transform(Matrix.Translation((0, 1.57, hz + 0.15)) @ Matrix.Rotation(math.radians(180), 4, 'Z') @ Matrix.Rotation(math.radians(90), 4, 'X'))
    flag.parent = root
    body = join(parts, 'Body'); body.parent = root
    fp = empty('FiringPoints', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    empty('FiringPoint', (0, -3.1, hz - 0.2), coll, fp, size=0.3, kind='SINGLE_ARROW')
    print('STRAZARNICA height', round(hz + 2.7, 2), 'muzzle', round(hz + 0.1, 2))
    return root

cl = new_coll('Strazarnica'); rt = build_strazarnica(cl)
print('TRIS Strazarnica', tri_count(rt))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Grix_Units.blend'))
print('DONE')
