"""Postibule power: Kraftverk (power plant) and Relä (relay pylon, rebuilt with a status lamp).
Same conventions as postibule.py. The Relä's lamp is Lamp_On (aurora glow, with the light ribbons)
and Lamp_Off (grey); the game shows one of them. The Kraftverk's cooling rings turn (Spin_Z_*)."""
import os, math, random
src = open('postibule.py').read()
exec(src[:src.index('# ---------------------------------------------------------------- Grävare')])
i = src.index('def box'); j = src.index('\ndef ', i + 5)
exec(src[i:j])
from mathutils import Matrix
fs = open('fernmark.py').read(); k = fs.index('def ring_at'); exec(fs[k:fs.index('\ndef ', k + 5)])
random.seed(41)
P['lampOff'] = mat('Post_LampOff', '#4A4F58', metal=0.2, rough=0.6)

def ring_obj(name, centre, R, r, material, coll, segs=56, rsegs=8):
    """A torus with its origin at its centre (for parts that turn)."""
    o = torus(name, (0, 0, 0), R, r, material, coll, segs, rsegs)
    o.location = Vector(centre)
    return o


def tube(name, pts, radii, material, coll, verts=10):
    """One continuous tapered tube along a polyline (no seams between segments)."""
    pts = [Vector(p) for p in pts]
    bm = bmesh.new(); rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        q = t.to_track_quat('Z', 'Y')
        rings.append([bm.verts.new(p + q @ Vector((math.cos(2 * math.pi * k / verts), math.sin(2 * math.pi * k / verts), 0)) * radii[i]) for k in range(verts)])
    for a, b in zip(rings, rings[1:]):
        for k in range(verts):
            bm.faces.new((a[k], a[(k + 1) % verts], b[(k + 1) % verts], b[k]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return from_bm(bm, name, material, coll, True)

# ---------------------------------------------------------------- Kraftverk: power plant
def build_kraftverk(coll):
    root = empty('Post_Kraftverk', (0, 0, 0), coll, size=1.5, kind='PLAIN_AXES')
    parts = []
    round_plinth(parts, coll, 9.4)
    bz = 0.8
    dc = Vector((0, 0.6, bz))
    # reactor: a clinker-built dome with glowing seams and a gold crown
    parts += clinker_dome('reactor', tuple(dc), 4.6, 5.4, 6, [P['hull'], P['hull2']], coll)
    for z, r in ((1.9, 4.3), (3.4, 3.3)):
        parts.append(torus('seam', (dc.x, dc.y, bz + z), r, 0.07, P['aurora'], coll, 64, 6))
    parts.append(torus('domeTeam', (dc.x, dc.y, bz + 0.5), 4.62, 0.14, P['team'], coll, 64, 6))
    parts.append(torus('crown', (dc.x, dc.y, bz + 5.6), 1.0, 0.14, P['gold'], coll, 32, 8))
    parts.append(ellipsoid('core', (dc.x, dc.y, bz + 5.9), (0.6, 0.6, 0.6), P['aurora'], coll, 16, 10))
    # two cooling towers behind, white with blue and gold bands and an aurora glow on top
    for sx in (1, -1):
        t = Vector((sx * 5.4, 4.6, bz))
        parts.append(segment('towerLow', tuple(t), tuple(t + Vector((0, 0, 3.0))), 1.6, 1.05, P['hull'], coll, 28))
        parts.append(segment('towerHigh', tuple(t + Vector((0, 0, 3.0))), tuple(t + Vector((0, 0, 6.2))), 1.05, 1.35, P['hull'], coll, 28))
        parts.append(torus('towerBand', tuple(t + Vector((0, 0, 1.4))), 1.36, 0.1, P['blue'], coll, 40, 6))
        parts.append(torus('towerGold', tuple(t + Vector((0, 0, 6.2))), 1.36, 0.1, P['gold'], coll, 40, 6))
        parts.append(torus('towerGlow', tuple(t + Vector((0, 0, 6.3))), 1.1, 0.12, P['aurora'], coll, 40, 6))
        # blue conduit from tower to dome
        a = t + Vector((-sx * 1.2, -1.0, 1.0)); b = dc + Vector((sx * 3.6, 1.6, 1.0))
        parts += limb('conduit', [tuple(a), tuple((a + b) / 2 + Vector((0, 0, 1.0))), tuple(b)], [0.25, 0.25, 0.25], P['blue'], coll, verts=10)
    # front entrance: a low gold-framed doorway with an aurora membrane
    parts.append(box('door', (0, dc.y - 4.4, bz + 1.1), (2.4, 0.6, 2.2), P['hull2'], coll))
    parts.append(disc('doorGlow', (0, dc.y - 4.72, bz + 1.1), 0.9, 0.9, P['glass'], coll, (90, 0, 0), 24, 0.02))
    parts.append(torus('doorRing', (0, dc.y - 4.75, bz + 1.1), 1.0, 0.09, P['gold'], coll, 32, 6, rot=(90, 0, 0)))
    body = join(parts, 'Body'); body.parent = root
    # three aurora cooling rings floating round the dome, turning slowly
    for k, (z, R) in enumerate(((1.2, 5.4), (2.8, 4.9), (4.3, 3.8))):
        ring = ring_obj(f'Spin_Z_CoolingRing{k}', (dc.x, dc.y, bz + z), R, 0.11, P['aurora'], coll)
        ring.parent = root
    flag = quad('Flag', (dc.x, dc.y - 2.0, bz + 4.9), 1.2, P['flag'], coll); flag.parent = root
    empty('LinkPoint', (dc.x, dc.y, bz + 5.9), coll, root, size=0.5, kind='SPHERE')
    return root

# ---------------------------------------------------------------- Relä: tetrahedral relay with a status lamp
def build_rela(coll):
    """Four branches from a central hub along the tetrahedral directions (one up, three down as legs).
    Each branch has blue rings and ends in a three-way fork. Lamp_On / Lamp_Off: the hub plus a sphere
    at the end of every branch (aurora when connected, grey when not)."""
    root = empty('Post_Rela', (0, 0, 0), coll, size=1.0, kind='PLAIN_AXES')
    L, arc = 3.8, 2.6
    phi = arc / L                                # angle each talon sweeps across the sphere
    down = math.asin(1 / 3)                      # tetrahedral legs point 19.47 degrees below horizontal
    dirs = [Vector((0, 0, 1))]
    for k in range(3):
        a = math.radians(90 + 120 * k)           # one leg points backwards-ish, two forwards
        dirs.append(Vector((math.cos(a) * math.cos(down), math.sin(a) * math.cos(down), -math.sin(down))))
    H = L * math.sin(down + phi) + 0.05          # the downward talon of each leg ends on the ground
    hub = Vector((0, 0, H))
    parts, lamp_pts = [], [hub]
    for n, d in enumerate(dirs):
        tip = hub + d * L
        parts.append(segment('branch', tuple(hub + d * 0.5), tuple(tip), 0.3, 0.13, P['hull'], coll, 14))
        for t in (0.35, 0.55, 0.75):
            parts.append(ring_at('ring', tuple(hub + d * (L * t)), tuple(d), 0.33 - t * 0.18, 0.06, P['blue'], coll, 20, 6))
        parts.append(ring_at('collar', tuple(tip - d * 0.15), tuple(d), 0.2, 0.06, P['gold'], coll, 18, 6))
        lamp_pts.append(tip + d * 0.12)
        # three-way fork: talons curve along an invisible sphere (radius L) centred on the hub;
        # on each leg one talon runs straight down that sphere to the ground
        ref = Vector((0, 0, -1)) if n else Vector((1, 0, 0))
        side = (ref - d * ref.dot(d)).normalized()
        other = d.cross(side)
        for k in range(3):
            a = math.radians(120 * k)
            out = side * math.cos(a) + other * math.sin(a)
            pts = [hub + (d * math.cos(phi * u) + out * math.sin(phi * u)) * L for u in [i / 8 for i in range(9)]]  # 9 points along the arc
            pts[0] = tip + d * 0.1
            parts.append(tube('talon', pts, [0.1 - 0.0065 * i for i in range(9)], P['hull'], coll))
            parts.append(ellipsoid('talonTip', tuple(pts[-1]), (0.08, 0.08, 0.08), P['gold'], coll, 8, 6))
    # hub housing: a gold cage and a team-colour band round the lamp
    parts.append(torus('hubCage', tuple(hub), 0.78, 0.07, P['gold'], coll, 40, 8))
    parts.append(torus('hubCage2', tuple(hub), 0.78, 0.07, P['gold'], coll, 40, 8, rot=(90, 0, 0)))
    parts.append(torus('hubTeam', tuple(hub), 0.72, 0.06, P['team'], coll, 40, 8, rot=(0, 90, 0)))
    body = join(parts, 'Body'); body.parent = root
    sizes = [0.55] + [0.24] * 4
    on = [ellipsoid('lampOn', tuple(c), (s, s, s), P['aurora'], coll, 16, 10) for c, s in zip(lamp_pts, sizes)]
    lamp_on = join(on, 'Lamp_On'); lamp_on.parent = root
    off = [ellipsoid('lampOff', tuple(c), (s * 0.98,) * 3, P['lampOff'], coll, 16, 10) for c, s in zip(lamp_pts, sizes)]
    lamp_off = join(off, 'Lamp_Off'); lamp_off.parent = root
    empty('LinkPoint', tuple(hub + dirs[0] * L), coll, root, size=0.4, kind='SPHERE')
    print('RELA hub height', round(H, 2), 'top', round(H + L, 2))
    return root

for name, fn in (('Kraftverk', build_kraftverk), ('Rela', build_rela)):
    c = new_coll(name); r = fn(c)
    print('TRIS', name, tri_count(r))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Postibule_Power.blend'))
print('DONE')
