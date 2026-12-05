"""Fernmark (the Fairway Dominion, German) concept models: steampunk brass and boilers fused with
biomechanical (Giger-like) ribbing and vertebrae. Schürfer (miner), Roboterstube (bot factory),
Lager (storage), Raffinerie (refinery). Front faces -Y, up is +Z.

Moving parts are separate objects with their origin at the pivot, named for the game's animator:
  Spin_*    rotates about its local axis (named in the object: _X, _Y or _Z)
  Piston_*  slides up and down along local Z
  Blink_Lights  tiny red aviation lights (blink in the shader, phase from world position)
  Chase_Lights  orange lights along the refinery line (chase in the shader along X)
"""
import os, math, random
exec(open('helpers.py').read())
from mathutils import Vector, Matrix, Euler
random.seed(11)
src = open('postibule.py').read()
for fn in ('def torus', 'def cyl', 'def box'):
    i = src.index(fn); j = src.index('\ndef ', i + 5)
    exec(src[i:j])

P = {
    'gun': mat('Fern_Gunmetal', '#2E3036', metal=0.8, rough=0.35),
    'dark': mat('Fern_Dark', '#16161A', metal=0.6, rough=0.5),
    'brass': mat('Fern_Brass', '#B08A3E', metal=0.9, rough=0.3),
    'bone': mat('Fern_Bone', '#D8CCB2', rough=0.45, coat=0.3),
    'tube': mat('Fern_Tube', '#DD0000', rough=0.32, coat=0.7),
    'gold': mat('Fern_Gold', '#FFCE00', metal=0.6, rough=0.3),
    'canopy': mat('Fern_Canopy', '#C8D0DA', metal=0.3, rough=0.08, coat=1.0),
    'glow': mat('Fern_FurnaceGlow', '#E17633', emit='#E17633', estr=4.0, rough=0.3),
    'blink': mat('Fern_BlinkRed', '#FF2A1A', emit='#FF2A1A', estr=10.0, rough=0.3),
    'chase': mat('Fern_ChaseLight', '#E17633', emit='#FFB070', estr=6.0, rough=0.3),
    'team': M['team'],
}

def pivot(o, loc):
    """Move an object's origin to loc without moving its mesh (for animated parts)."""
    loc = Vector(loc)
    o.data.transform(Matrix.Translation(-loc)); o.location = loc
    return o

def ring_at(name, centre, direction, R, r, material, coll, segs=20, rsegs=6):
    """A torus whose axis points along direction."""
    o = torus(name, (0, 0, 0), R, r, material, coll, segs, rsegs)
    q = Vector(direction).normalized().to_track_quat('Z', 'Y')
    o.data.transform(q.to_matrix().to_4x4()); o.data.transform(Matrix.Translation(Vector(centre)))
    return o

def ribbed(parts, name, pts, r, coll, mat_tube=None, mat_rib=None, spacing=0.35):
    """Biomechanical tube: a smooth limb with vertebra rings along it."""
    mat_tube = mat_tube or P['tube']; mat_rib = mat_rib or P['bone']
    parts += limb(name, pts, [r] * len(pts), mat_tube, coll, verts=12)
    for a, b in zip(pts[:-1], pts[1:]):
        a, b = Vector(a), Vector(b); d = b - a; n = max(1, int(d.length / spacing))
        for k in range(1, n):
            parts.append(ring_at(name + 'Rib', a + d * (k / n), d, r * 1.12, r * 0.22, mat_rib, coll, 12, 4))

def lights(points, coll, root, name='Blink_Lights', material=None, r=0.14, ordered=False):
    objs = []
    for k, p in enumerate(points):
        o = ellipsoid('blink', p, (r, r, r), material or P['blink'], coll, 10, 6)
        phase = k / max(1, len(points) - 1) if ordered else random.random()
        ca = o.data.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER')
        for d in ca.data: d.color = (phase, 0.0, 0.0, 1.0)
        objs.append(o)
    o = join(objs, name); o.parent = root
    return o

def octo_plinth(parts, coll, R, h=0.8, sy=1.0):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=R, radius2=R * 0.96, depth=h)
    bmesh.ops.rotate(bm, verts=bm.verts, matrix=Matrix.Rotation(math.pi / 8, 3, 'Z'))
    bmesh.ops.scale(bm, vec=(1, sy, 1), verts=bm.verts)
    bmesh.ops.translate(bm, vec=(0, 0, h / 2), verts=bm.verts)
    parts.append(from_bm(bm, 'plinth', P['gun'], coll, False))
    corners = []
    for k in range(8):
        a = math.pi / 8 + k * math.pi / 4
        corners.append(Vector((math.cos(a) * R * 0.97, math.sin(a) * R * 0.97 * sy, h)))
    for k in range(8):
        a, b = corners[k], corners[(k + 1) % 8]
        parts.append(segment('plinthTrim', tuple(a), tuple(b), 0.09, 0.09, P['brass'], coll, 6))
        f = 1.004 / 0.97
        parts.append(segment('plinthTeam', (a.x * f, a.y * f, h * 0.5), (b.x * f, b.y * f, h * 0.5), 0.08, 0.08, P['team'], coll, 6))
    return [c + Vector((0, 0, 0.18)) for c in corners]

def gear(name, centre, axis, R, thick, teeth, material, coll):
    """A toothed wheel with spokes, centred on the origin, then pivoted at centre, turning about axis (X/Y/Z)."""
    objs = []
    objs.append(torus(name + 'Rim', (0, 0, 0), R * 0.86, R * 0.1, material, coll, 40, 8, scale_z=thick / (R * 0.2)))
    for k in range(teeth):
        a = 2 * math.pi * k / teeth
        t = box(name + 'Tooth', (math.cos(a) * R, math.sin(a) * R, 0), (R * 0.16, R * 0.16, thick), material, coll)
        t.data.transform(Matrix.Translation(-Vector((math.cos(a) * R, math.sin(a) * R, 0))))
        t.data.transform(Matrix.Rotation(a, 4, 'Z'))
        t.data.transform(Matrix.Translation(Vector((math.cos(a) * R, math.sin(a) * R, 0))))
        objs.append(t)
    for k in range(6):
        a = 2 * math.pi * k / 6
        objs.append(segment(name + 'Spoke', (0, 0, 0), (math.cos(a) * R * 0.8, math.sin(a) * R * 0.8, 0), R * 0.06, R * 0.05, P['dark'], coll, 6))
    objs.append(cyl(name + 'Hub', (0, 0), R * 0.18, thick * 1.6, P['dark'], coll, z0=-thick * 0.8, segs=16))
    o = join(objs, name)
    rot = {'X': Euler((0, math.radians(90), 0)), 'Y': Euler((math.radians(90), 0, 0)), 'Z': Euler((0, 0, 0))}[axis]
    o.data.transform(rot.to_matrix().to_4x4())
    o.location = Vector(centre)
    return o

# ---------------------------------------------------------------- Schürfer: mining bot
def build_schurfer(coll):
    root = empty('Fern_Schurfer', (0, 0, 0), coll, size=0.6, kind='PLAIN_AXES')
    parts, blinks = [], []
    parts.append(ellipsoid('hull', (0, 0.2, 0.6), (0.85, 1.9, 0.55), P['gun'], coll, 28, 14))
    parts.append(ellipsoid('belly', (0, 0.3, 0.38), (0.7, 1.6, 0.32), P['dark'], coll, 24, 10))
    band = ring_at('teamBand', (0, 0, 0), (0, 1, 0), 0.8, 0.06, P['team'], coll, 32, 6)
    band.data.transform(Matrix.Diagonal((1.0, 1.0, 0.62, 1.0))); band.data.transform(Matrix.Translation((0, -0.6, 0.6)))
    parts.append(band)
    # bone vertebrae along the spine
    for k in range(8):
        y = -1.1 + k * 0.33
        s = 1.0 - abs(k - 3.5) * 0.08
        parts.append(ellipsoid('vertebra', (0, y, 1.08 - abs(k - 3.5) * 0.03), (0.42 * s, 0.11, 0.16 * s), P['bone'], coll, 14, 8))
    # brass boiler on the back, riveted bands, furnace glow at the rear
    parts.append(segment('boiler', (0, 0.6, 1.25), (0, 1.9, 1.25), 0.36, 0.36, P['brass'], coll, 20))
    for y in (0.75, 1.25, 1.75):
        parts.append(ring_at('boilerBand', (0, y, 1.25), (0, 1, 0), 0.37, 0.04, P['dark'], coll, 24, 5))
    parts.append(disc('furnace', (0, 1.91, 1.25), 0.24, 0.24, P['glow'], coll, (90, 0, 0), 16, 0.02))
    # ribbed feed tubes from the boiler down into the hull sides
    for sx in (1, -1):
        ribbed(parts, 'feed', [(sx * 0.3, 1.0, 1.2), (sx * 0.8, 0.8, 0.95), (sx * 0.8, 0.2, 0.75)], 0.09, coll, spacing=0.18)
    # head and two drill arms
    parts.append(ellipsoid('head', (0, -1.75, 0.6), (0.55, 0.55, 0.42), P['dark'], coll, 20, 12))
    parts.append(ellipsoid('eye', (0, -2.22, 0.66), (0.2, 0.06, 0.1), P['glow'], coll, 12, 6))
    drills = []
    for sx in (1, -1):
        parts += limb('arm', [(sx * 0.5, -1.4, 0.5), (sx * 0.75, -2.0, 0.42), (sx * 0.62, -2.55, 0.38)], [0.13, 0.11, 0.1], P['gun'], coll)
        parts.append(ring_at('armCollar', (sx * 0.62, -2.55, 0.38), (0, 1, 0), 0.14, 0.04, P['brass'], coll, 16, 5))
        # drill bit: brass cone with spiral flutes, its own object turning about Y
        objs = [segment('bit', (0, 0, 0), (0, -0.8, 0), 0.16, 0.02, P['brass'], coll, 14)]
        for k in range(10):
            t = k / 10
            a = t * 4 * math.pi
            rr = 0.16 * (1 - t) + 0.02
            objs.append(ellipsoid('flute', (math.cos(a) * rr, -0.8 * t, math.sin(a) * rr), (0.035, 0.07, 0.035), P['dark'], coll, 6, 4))
        d = join(objs, 'Spin_Y_Drill' + ('L' if sx > 0 else 'R'))
        d.location = (sx * 0.62, -2.6, 0.38); d.parent = root
        drills.append(d)
        blinks.append((sx * 0.86, 0.2, 0.62))
    # exhaust nozzles at the back
    for sx in (1, -1):
        parts.append(segment('nozzle', (sx * 0.38, 1.8, 0.55), (sx * 0.38, 2.25, 0.55), 0.16, 0.2, P['dark'], coll, 14))
        parts.append(disc('nozzleGlow', (sx * 0.38, 2.26, 0.55), 0.15, 0.15, P['glow'], coll, (90, 0, 0), 14, 0.01))
    # antenna mast with a red light at the tip
    parts.append(segment('mast', (0, 1.5, 1.6), (0, 1.6, 2.3), 0.03, 0.02, P['brass'], coll, 6))
    blinks.append((0, 1.6, 2.34))
    body = join(parts, 'Body'); body.parent = root
    lights(blinks, coll, root, r=0.07)
    engines(root, coll, [('Engine_L', (0.38, 2.3, 0.55)), ('Engine_R', (-0.38, 2.3, 0.55))])
    thr = empty('Thrusters', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    for nm, p in (('Thruster_FL', (0.8, -1.2, 0.5)), ('Thruster_FR', (-0.8, -1.2, 0.5)), ('Thruster_BL', (0.8, 1.2, 0.5)), ('Thruster_BR', (-0.8, 1.2, 0.5))):
        e = empty(nm, p, coll, thr, size=0.25, kind='SINGLE_ARROW')
        e.rotation_euler = (0, 0, math.radians(-90 if p[0] > 0 else 90))
    fp = empty('FiringPoints', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    for nm, x in (('FiringPoint_L', 0.62), ('FiringPoint_R', -0.62)):
        empty(nm, (x, -3.45, 0.38), coll, fp, size=0.2, kind='SINGLE_ARROW')
    return root

# ---------------------------------------------------------------- Roboterstube: bot factory
def build_roboterstube(coll):
    root = empty('Fern_Roboterstube', (0, 0, 0), coll, size=1.5, kind='PLAIN_AXES')
    parts = []
    corners = octo_plinth(parts, coll, 9.4)
    bz = 0.8
    # domed hall in bone, ribbed over the top with gunmetal arches (vertebrae)
    parts.append(ellipsoid('hall', (0, 0.6, bz), (4.6, 5.2, 4.2), P['bone'], coll, 40, 20))
    for k in range(9):
        y = 0.6 - 4.4 + k * 1.1
        f = math.sqrt(max(0.0, 1 - ((y - 0.6) / 5.2) ** 2))
        if f < 0.2:
            continue
        parts.append(torus('arch', (0, y, bz), 4.6 * f + 0.05, 0.16, P['gun'], coll, 40, 6, rot=(90, 0, 0)))
    parts.append(ring_at('hallTeam', (0, 0.6, bz + 0.5), (0, 0, 1), 4.55, 0.12, P['team'], coll, 48, 6))
    # front bay: brass-framed arch with furnace glow inside, flanked by two pistons
    fy = 0.6 - 5.0
    parts.append(box('bay', (0, fy - 0.3, bz + 1.4), (3.2, 1.2, 2.8), P['dark'], coll))
    parts.append(box('bayGlow', (0, fy - 0.92, bz + 1.3), (2.6, 0.05, 2.3), P['glow'], coll))
    parts.append(torus('bayArch', (0, fy - 0.95, bz + 1.4), 1.75, 0.14, P['brass'], coll, 32, 6, rot=(90, 0, 0)))
    pistons = []
    for sx in (1, -1):
        x = sx * 2.4
        parts.append(cyl('pistonSleeve', (x, fy - 0.6), 0.3, 2.2, P['brass'], coll, z0=bz, segs=16))
        parts.append(ring_at('sleeveBand', (x, fy - 0.6, bz + 2.2), (0, 0, 1), 0.32, 0.05, P['dark'], coll, 16, 5))
        rod = join([cyl('rod', (0, 0), 0.14, 2.0, P['gun'], coll, z0=0, segs=12),
                    cyl('rodCap', (0, 0), 0.34, 0.3, P['dark'], coll, z0=2.0, segs=16)], 'Piston_Bay' + ('L' if sx > 0 else 'R'))
        rod.location = (x, fy - 0.6, bz + 1.2); rod.parent = root
    # big gear wheels on both flanks, turning about X
    for sx in (1, -1):
        g = gear('Spin_X_Gear' + ('L' if sx > 0 else 'R'), (sx * 4.9, 0.4, bz + 2.6), 'X', 2.1, 0.35, 16, P['brass'], coll)
        g.parent = root
        parts.append(segment('axle', (sx * 4.3, 0.4, bz + 2.6), (sx * 5.3, 0.4, bz + 2.6), 0.22, 0.22, P['dark'], coll, 12))
    # two brass smokestacks at the back, piped into the dome with ribbed tubes
    blinks = []
    for sx in (1, -1):
        sxp, syp = sx * 2.6, 6.3
        h = 7.5 if sx > 0 else 6.6
        parts.append(cyl('stack', (sxp, syp), 0.55, h, P['brass'], coll, z0=bz, segs=20))
        for z in (1.5, 3.2, 4.9):
            parts.append(ring_at('stackRing', (sxp, syp, bz + z), (0, 0, 1), 0.58, 0.06, P['dark'], coll, 20, 5))
        parts.append(cyl('stackTop', (sxp, syp), 0.68, 0.3, P['dark'], coll, z0=bz + h, segs=20))
        parts.append(ring_at('stackGlow', (sxp, syp, bz + h + 0.31), (0, 0, 1), 0.5, 0.07, P['glow'], coll, 20, 5))
        blinks.append((sxp + 0.62, syp, bz + h + 0.2))
        ribbed(parts, 'feed', [(sxp, syp - 0.5, bz + 2.0), (sxp * 0.8, syp - 1.4, bz + 3.2), (sxp * 0.55, 4.0, bz + 3.0)], 0.22, coll)
    # crane mast over the dome with a light
    parts.append(segment('mast', (0, 1.5, bz + 4.0), (0, 1.5, bz + 6.8), 0.12, 0.06, P['gun'], coll, 8))
    blinks.append((0, 1.5, bz + 6.9))
    blinks += [(c.x, c.y, c.z) for c in corners[::2]]
    body = join([p for p in parts if p], 'Body'); body.parent = root
    lights(blinks, coll, root, r=0.16)
    sp = empty('SpawnPoint', (0, fy - 2.0, bz + 0.5), coll, root, size=0.6, kind='SPHERE')
    vents = empty('Vents', (0, 0, 0), coll, root, size=0.3, kind='PLAIN_AXES')
    for i, sx in enumerate((1, -1)):
        empty(f'Vent_{i}', (sx * 2.6, 6.3, bz + (7.5 if sx > 0 else 6.6) + 0.4), coll, vents, size=0.3, kind='SINGLE_ARROW')
    return root

# ---------------------------------------------------------------- Lager: storage depot
def build_lager(coll):
    root = empty('Fern_Lager', (0, 0, 0), coll, size=1.5, kind='PLAIN_AXES')
    parts, blinks = [], []
    corners = octo_plinth(parts, coll, 8.6)
    bz = 0.8
    tanks = [(-3.2, 1.6), (3.2, 1.6), (0, -3.0)]
    for i, (tx, ty) in enumerate(tanks):
        lift = 1.4
        parts.append(cyl('tank', (tx, ty), 1.8, 4.2, P['brass'], coll, z0=bz + lift, segs=28))
        parts.append(ellipsoid('tankTop', (tx, ty, bz + lift + 4.2), (1.8, 1.8, 0.9), P['dark'], coll, 28, 12))
        parts.append(ellipsoid('tankBottom', (tx, ty, bz + lift), (1.8, 1.8, 0.7), P['brass'], coll, 28, 12))
        for z in (0.4, 2.1, 3.8):
            parts.append(ring_at('rivetBand', (tx, ty, bz + lift + z), (0, 0, 1), 1.82, 0.07, P['dark'], coll, 32, 5))
        parts.append(ring_at('tankTeam', (tx, ty, bz + lift + 3.0), (0, 0, 1), 1.83, 0.1, P['team'], coll, 32, 5))
        # curved bone legs, like ribs
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            top = (tx + math.cos(a) * 1.3, ty + math.sin(a) * 1.3, bz + lift + 0.2)
            knee = (tx + math.cos(a) * 2.3, ty + math.sin(a) * 2.3, bz + 0.9)
            foot = (tx + math.cos(a) * 2.1, ty + math.sin(a) * 2.1, bz)
            parts += limb('leg', [top, knee, foot], [0.18, 0.16, 0.2], P['bone'], coll)
        blinks.append((tx, ty, bz + lift + 5.2))
        parts.append(segment('tankMast', (tx, ty, bz + lift + 4.9), (tx, ty, bz + lift + 5.15), 0.05, 0.04, P['brass'], coll, 6))
    # central pump housing with a flywheel on top, tubes to every tank
    parts.append(box('pump', (0, 0.2, bz + 1.1), (2.0, 2.0, 2.2), P['gun'], coll))
    parts.append(box('pumpGlow', (0, -0.81, bz + 1.0), (1.2, 0.04, 0.7), P['glow'], coll))
    fw = gear('Spin_Z_Flywheel', (0, 0.2, bz + 2.6), 'Z', 1.1, 0.25, 12, P['brass'], coll); fw.parent = root
    for tx, ty in tanks:
        d = Vector((tx, ty, 0)) - Vector((0, 0.2, 0)); dn = d.normalized()
        a = Vector((0, 0.2, bz + 1.6)) + dn * 1.0
        b = Vector((tx, ty, bz + 3.2)) - dn * 1.85
        ribbed(parts, 'pipe', [tuple(a), tuple((a + b) / 2 + Vector((0, 0, 0.8))), tuple(b)], 0.2, coll)
    blinks += [(c.x, c.y, c.z) for c in corners[1::2]]
    body = join(parts, 'Body'); body.parent = root
    lights(blinks, coll, root, r=0.16)
    dp = empty('DockPoints', (0, 0, 0), coll, root, size=0.5, kind='PLAIN_AXES')
    for i, x in enumerate((-1.2, 0.0, 1.2)):
        empty(f'DockPoint_{i}', (x, -6.2, bz + 0.6), coll, dp, size=0.6, kind='SPHERE')
    return root

# ---------------------------------------------------------------- Raffinerie: refinery
def build_raffinerie(coll):
    root = empty('Fern_Raffinerie', (0, 0, 0), coll, size=1.5, kind='PLAIN_AXES')
    parts, blinks, chase = [], [], []
    corners = octo_plinth(parts, coll, 9.4, sy=0.78)
    bz = 0.8
    # the processing line: a long brass main pipe on gunmetal saddles, with chase lights along its top
    x0, x1, py, pz = -7.2, 6.0, -1.2, bz + 1.5
    parts.append(segment('mainPipe', (x0, py, pz), (x1, py, pz), 0.42, 0.42, P['brass'], coll, 20))
    for x in [x0 + 0.6 + k * 1.6 for k in range(9)]:
        parts.append(box('saddle', (x, py, bz + 0.55), (0.4, 1.0, 1.1), P['gun'], coll))
        parts.append(ring_at('pipeBand', (x, py, pz), (1, 0, 0), 0.44, 0.05, P['dark'], coll, 20, 5))
    n = 26
    for k in range(n):
        x = x0 + 0.3 + (x1 - x0 - 0.6) * k / (n - 1)
        chase.append((x, py, pz + 0.45))
    # four distillation columns: gunmetal with bone vertebra rings, each with a side piston
    cols = [(-5.4, 1.6, 7.0), (-2.4, 1.9, 8.2), (0.6, 1.6, 6.6), (3.4, 1.9, 7.6)]
    for i, (cx, cy, h) in enumerate(cols):
        parts.append(cyl('column', (cx, cy), 0.85, h, P['gun'], coll, z0=bz, segs=24))
        for z in [0.7 + 0.75 * k for k in range(int((h - 1.2) / 0.75))]:
            parts.append(ring_at('colRib', (cx, cy, bz + z), (0, 0, 1), 0.9, 0.1, P['bone'], coll, 18, 4))
        parts.append(ellipsoid('colTop', (cx, cy, bz + h), (0.85, 0.85, 0.5), P['brass'], coll, 20, 10))
        parts.append(ring_at('colTeam', (cx, cy, bz + 1.0), (0, 0, 1), 0.92, 0.1, P['team'], coll, 24, 5))
        blinks.append((cx, cy, bz + h + 0.75))
        parts.append(segment('colMast', (cx, cy, bz + h + 0.4), (cx, cy, bz + h + 0.7), 0.05, 0.04, P['brass'], coll, 6))
        # ribbed feed from the column top down into the main pipe
        ribbed(parts, 'feed', [(cx + 0.6, cy - 0.4, bz + h - 0.6), (cx + 1.1, cy - 1.0, bz + h - 1.6), (cx + 0.9, py + 0.1, pz + 0.45)], 0.18, coll, spacing=0.6)
        # piston on the column's side
        px_, py_ = cx - 1.05, cy
        parts.append(cyl('sleeve', (px_, py_), 0.24, 1.8, P['brass'], coll, z0=bz, segs=14))
        rod = join([cyl('rod', (0, 0), 0.1, 1.6, P['gun'], coll, z0=0, segs=10),
                    cyl('rodCap', (0, 0), 0.26, 0.24, P['dark'], coll, z0=1.6, segs=14)], f'Piston_Column{i}')
        rod.location = (px_, py_, bz + 1.0); rod.parent = root
    # flywheel at the east end, turning about Y, driving the line
    parts.append(box('flyHousing', (6.4, py, bz + 1.0), (1.4, 1.6, 2.0), P['gun'], coll))
    fw = gear('Spin_Y_Flywheel', (6.4, py - 1.0, bz + 2.4), 'Y', 2.0, 0.35, 18, P['brass'], coll); fw.parent = root
    blinks.append((6.4, py - 1.0, bz + 4.6))
    # furnace and chimney at the west end
    parts.append(box('furnace', (-7.0, 2.2, bz + 1.4), (2.6, 2.6, 2.8), P['dark'], coll))
    for k in range(3):
        parts.append(box('grill', (-7.0, 2.2 - 1.31, bz + 0.6 + k * 0.7), (2.0, 0.04, 0.25), P['glow'], coll))
    parts.append(cyl('chimney', (-7.0, 3.0), 0.6, 10.5, P['brass'], coll, z0=bz, segs=20))
    for z in (2.0, 4.5, 7.0, 9.5):
        parts.append(ring_at('chimRing', (-7.0, 3.0, bz + z), (0, 0, 1), 0.63, 0.06, P['dark'], coll, 20, 5))
    parts.append(cyl('chimTop', (-7.0, 3.0), 0.72, 0.3, P['dark'], coll, z0=bz + 10.5, segs=20))
    blinks.append((-7.0 + 0.7, 3.0, bz + 10.7))
    blinks += [(c.x, c.y, c.z) for c in corners[::2]]
    body = join(parts, 'Body'); body.parent = root
    lights(blinks, coll, root, r=0.16)
    lights(chase, coll, root, name='Chase_Lights', material=P['chase'], r=0.12, ordered=True)
    dp = empty('DockPoints', (0, 0, 0), coll, root, size=0.5, kind='PLAIN_AXES')
    for i, x in enumerate((-1.2, 0.0, 1.2)):
        empty(f'DockPoint_{i}', (x, -6.4, bz + 0.6), coll, dp, size=0.6, kind='SPHERE')
    vents = empty('Vents', (0, 0, 0), coll, root, size=0.3, kind='PLAIN_AXES')
    empty('Vent_0', (-7.0, 3.0, bz + 11.0), coll, vents, size=0.3, kind='SINGLE_ARROW')
    return root

builders = [('Schurfer', build_schurfer), ('Roboterstube', build_roboterstube), ('Lager', build_lager), ('Raffinerie', build_raffinerie)]
for name, fn in builders:
    c = new_coll(name); r = fn(c)
    print('TRIS', name, tri_count(r))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Fernmark_Concepts.blend'))
print('DONE')
