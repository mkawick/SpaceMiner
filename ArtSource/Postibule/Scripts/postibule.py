"""Postibule Sanctuary concept models: Northern Lights Sanctuary with a light Nordic touch.
Grävare (miner), Robotkammare (bot factory), Förråd (storage), Relä (relay pylon), Raffinaderi (refinery).
Front faces -Y, up is +Z.
"""
import os, math, random
exec(open('helpers.py').read())
from mathutils import Vector, Matrix
random.seed(5)

# Postibule palette: off-white hulls, sanctuary blue, gold trim, aurora-mint glow
P = {
    'hull': mat('Post_Hull', '#F6EFEE', metal=0.1, rough=0.25, coat=0.6),
    'hull2': mat('Post_HullGrey', '#C9CDD6', metal=0.3, rough=0.3, coat=0.4),
    'blue': mat('Post_Blue', '#2454A0', metal=0.3, rough=0.3, coat=0.5),
    'gold': mat('Post_Gold', '#E8B931', metal=0.85, rough=0.22),
    'aurora': mat('Post_Aurora', '#CCE8CC', emit='#9FF0C8', estr=3.0, rough=0.2),
    'glass': mat('Post_Glass', '#9FD8E8', rough=0.05, alpha=0.35, emit='#6FD0E0', estr=0.6),
    'dark': mat('Post_Dark', '#1A2030', metal=0.4, rough=0.5),
    'team': M['team'],
    'flag': mat('Post_Flag', '#ffffff', rough=0.6, tex=os.path.join(TEX, 'Postibule_Flag.png')),
}

def torus(name, centre, R, r, material, coll, segs=48, rsegs=12, rot=(0, 0, 0), scale_z=1.0):
    bm = bmesh.new()
    rings = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        c = Vector((math.cos(a) * R, math.sin(a) * R, 0))
        out = Vector((math.cos(a), math.sin(a), 0))
        rings.append([bm.verts.new(c + r * (math.cos(2 * math.pi * k / rsegs) * out + scale_z * math.sin(2 * math.pi * k / rsegs) * Vector((0, 0, 1))))
                      for k in range(rsegs)])
    for i in range(segs):
        a, b = rings[i], rings[(i + 1) % segs]
        for k in range(rsegs):
            bm.faces.new((a[k], b[k], b[(k + 1) % rsegs], a[(k + 1) % rsegs]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.rotate(bm, verts=bm.verts, matrix=Euler([math.radians(x) for x in rot]).to_matrix())
    bmesh.ops.translate(bm, vec=centre, verts=bm.verts)
    return from_bm(bm, name, material, coll, True)

def cyl(name, centre, r, h, material, coll, z0=0.0, segs=32, smooth=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=h)
    bmesh.ops.translate(bm, vec=(centre[0], centre[1], z0 + h / 2), verts=bm.verts)
    o = from_bm(bm, name, material, coll, smooth)
    return o

def clinker_dome(name, centre, R, height, bands, mats, coll, segs=40):
    """A dome of overlapping horizontal bands (clinker-built boat planks)."""
    parts = []
    for i in range(bands):
        t0, t1 = i / bands, (i + 1) / bands
        a0, a1 = t0 * math.pi / 2, t1 * math.pi / 2
        r0, r1 = R * math.cos(a0) * 1.02, R * math.cos(a1)
        z0, z1 = height * math.sin(a0), height * math.sin(a1) + 0.04 * height
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=False, segments=segs, radius1=r0, radius2=max(0.01, r1), depth=z1 - z0)
        bmesh.ops.translate(bm, vec=(centre[0], centre[1], centre[2] + (z0 + z1) / 2), verts=bm.verts)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        parts.append(from_bm(bm, name, mats[i % len(mats)], coll, True))
    parts.append(ellipsoid(name + 'Cap', (centre[0], centre[1], centre[2] + height * 1.02), (R * 0.16, R * 0.16, R * 0.06), mats[0], coll, 16, 8))
    return parts

def round_plinth(parts, coll, R, h=0.8):
    parts.append(cyl('plinth', (0, 0), R, h, P['hull2'], coll, z0=0, segs=48))
    parts.append(torus('plinthBand', (0, 0, h * 0.62), R + 0.02, 0.12, P['blue'], coll, 64, 8))
    parts.append(torus('plinthGold', (0, 0, h * 0.95), R - 0.25, 0.07, P['gold'], coll, 64, 8))
    parts.append(torus('plinthGlow', (0, 0, h + 0.02), R - 0.8, 0.06, P['aurora'], coll, 64, 6))

# ---------------------------------------------------------------- Grävare: miner (oblong hull, twin lasers)
def build_gravare(coll):
    root = empty('Post_Gravare', (0, 0, 0), coll, size=0.5, kind='PLAIN_AXES')
    parts = []
    # oblong hull from overlapping clinker plates: white top, grey middle, blue keel
    parts.append(ellipsoid('hullTop', (0, 0.05, 0.14), (0.78, 1.65, 0.34), P['hull'], coll, 28, 14))
    parts.append(ellipsoid('hullMid', (0, 0.1, 0.0), (0.86, 1.72, 0.22), P['hull2'], coll, 28, 10))
    parts.append(ellipsoid('hullLow', (0, 0.15, -0.14), (0.7, 1.5, 0.2), P['blue'], coll, 28, 10))
    # player colour: a stripe along the spine and on both side strakes
    parts.append(ellipsoid('spine', (0, 0.35, 0.44), (0.12, 1.05, 0.06), P['team'], coll, 16, 8))
    for sx in (1, -1):
        parts.append(ellipsoid('strake', (0.8 * sx, 0.2, 0.02), (0.05, 1.2, 0.06), P['team'], coll, 12, 6))
    # cockpit canopy, moved forward
    parts.append(ellipsoid('canopy', (0, -0.85, 0.36), (0.36, 0.5, 0.2), P['glass'], coll, 20, 10))
    parts.append(ellipsoid('canopyRim', (0, -0.85, 0.3), (0.4, 0.55, 0.06), P['gold'], coll, 20, 6))
    # aurora core underneath (the lantern glow)
    parts.append(ellipsoid('core', (0, 0.2, -0.3), (0.36, 0.7, 0.12), P['aurora'], coll, 20, 8))
    # twin forward mining lasers on the front top (where the prow was)
    for sx in (1, -1):
        base = Vector((0.34 * sx, -1.0, 0.3))
        tip = Vector((0.34 * sx, -1.95, 0.24))
        parts.append(ellipsoid('laserMount', tuple(base), (0.14, 0.22, 0.12), P['hull2'], coll, 12, 8))
        parts.append(segment('laser', tuple(base), tuple(tip), 0.085, 0.06, P['gold'], coll, 12))
        parts.append(segment('laserRing', tuple(tip + Vector((0, 0.18, 0.01))), tuple(tip + Vector((0, 0.06, 0.0))), 0.08, 0.08, P['blue'], coll, 12))
        parts.append(ellipsoid('laserTip', tuple(tip), (0.055, 0.055, 0.055), P['aurora'], coll, 10, 6))
    # rear engines: two nozzles with aurora glow rings
    for sx in (1, -1):
        a0 = Vector((0.3 * sx, 1.45, 0.02)); a1 = Vector((0.3 * sx, 1.85, 0.0))
        parts.append(segment('nacelle', tuple(a0 + Vector((0, -0.35, 0))), tuple(a0), 0.2, 0.2, P['hull2'], coll, 14))
        parts.append(segment('nozzle', tuple(a0), tuple(a1), 0.17, 0.22, P['blue'], coll, 14))
        parts.append(ellipsoid('nozzleGlow', tuple(a1), (0.18, 0.03, 0.18), P['aurora'], coll, 14, 4))
    # small swept tail fins, like a longship's strakes
    for sx in (1, -1):
        parts.append(disc('fin', (0.62 * sx, 1.25, 0.12), 0.4, 0.13, P['gold'], coll, (0, 0, 90 - 30 * sx), verts=16, thick=0.03))
    body = join(parts, 'Body'); body.parent = root
    # sockets: Engines exhaust backwards (+Y here), thrusters front/rear on both sides, two firing points
    eng = empty('Engines', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    for nm, p in (('Engine_L', (0.3, 1.9, 0.0)), ('Engine_R', (-0.3, 1.9, 0.0))):
        empty(nm, p, coll, eng, size=0.3, kind='SINGLE_ARROW')
    thr = empty('Thrusters', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    for nm, p in (('Thruster_FL', (0.82, -0.9, 0.0)), ('Thruster_FR', (-0.82, -0.9, 0.0)),
                  ('Thruster_BL', (0.82, 1.0, 0.0)), ('Thruster_BR', (-0.82, 1.0, 0.0))):
        e = empty(nm, p, coll, thr, size=0.25, kind='SINGLE_ARROW')
        e.rotation_euler = (0, 0, math.radians(-90 if p[0] > 0 else 90))   # +Y points outward
    for nm, x in (('FiringPoint_L', 0.34), ('FiringPoint_R', -0.34)):
        empty(nm, (x, -2.0, 0.24), coll, root, size=0.2, kind='SINGLE_ARROW')
    return root

# ---------------------------------------------------------------- Robotkammare: bot factory (domed hall)
def build_robotkammare(coll):
    root = empty('Post_Robotkammare', (0, 0, 0), coll, size=1.5, kind='PLAIN_AXES')
    parts = []
    round_plinth(parts, coll, 9.4)
    parts += clinker_dome('dome', (0, 1.0, 0.8), 6.0, 6.2, 6, [P['hull'], P['hull2']], coll)
    parts.append(torus('domeHalo', (0, 1.0, 5.4), 3.0, 0.16, P['team'], coll, 56, 10))
    for a in (0, 60, 120):                                # three gold ring arches over the dome
        parts.append(torus('arch', (0, 1.0, 0.8), 6.5, 0.14, P['gold'], coll, 64, 8, rot=(90, 0, a)))
    # glowing seams between dome bands
    for z, r in ((2.2, 5.6), (3.9, 4.4)):
        parts.append(torus('seam', (0, 1.0, z), r, 0.07, P['aurora'], coll, 64, 6))
    # launch gate at the front: a ring portal with an aurora membrane
    gate = Vector((0, -6.0, 3.0))
    parts.append(torus('gate', tuple(gate), 2.5, 0.35, P['blue'], coll, 48, 10, rot=(90, 0, 0)))
    parts.append(torus('gateGold', tuple(gate + Vector((0, -0.3, 0))), 2.5, 0.12, P['gold'], coll, 48, 8, rot=(90, 0, 0)))
    parts.append(disc('gateField', tuple(gate), 2.2, 2.2, P['glass'], coll, (90, 0, 0), verts=32, thick=0.02))
    parts.append(segment('gateTunnel', (0, -3.6, 3.0), tuple(gate), 2.2, 2.5, P['hull2'], coll, 32))
    # two slender spires
    for sx in (1, -1):
        parts.append(segment('spire', (5.6 * sx, -3.4, 0.8), (5.6 * sx, -3.4, 8.5), 0.45, 0.08, P['hull'], coll, 16))
        for z in (3.0, 5.0, 7.0):
            parts.append(torus('spireRing', (5.6 * sx, -3.4, z), 0.55 - z * 0.04, 0.06, P['gold'], coll, 24, 6))
        parts.append(ellipsoid('spireLight', (5.6 * sx, -3.4, 8.6), (0.18, 0.18, 0.18), P['aurora'], coll, 10, 6))
    body = join(parts, 'Body'); body.parent = root
    flag = quad('Flag', (0, 1.0, 7.1), 1.4, P['flag'], coll); flag.parent = root
    empty('SpawnPoint', (0, -8.0, 3.0), coll, root, size=0.6, kind='SINGLE_ARROW')
    return root

# ---------------------------------------------------------------- Förråd: storage (ringed silos)
def build_forrad(coll):
    root = empty('Post_Forrad', (0, 0, 0), coll, size=1.5, kind='PLAIN_AXES')
    parts = []
    round_plinth(parts, coll, 7.6)
    for i in range(6):                                    # six silos around a central spire
        a = 2 * math.pi * i / 6 + math.radians(30)
        c = (math.cos(a) * 4.2, math.sin(a) * 4.2)
        h = 4.2 + (i % 2) * 1.2
        parts.append(cyl('silo', c, 1.35, h, P['hull'], coll, z0=0.8))
        parts.append(ellipsoid('siloCap', (c[0], c[1], 0.8 + h), (1.35, 1.35, 0.6), P['hull2'], coll, 24, 10))
        for z in (1.8, 3.2):
            parts.append(torus('siloBand', (c[0], c[1], z), 1.38, 0.07, P['blue'], coll, 32, 6))
        parts.append(torus('siloGlow', (c[0], c[1], 0.8 + h - 0.5), 1.38, 0.05, P['aurora'], coll, 32, 6))
    parts.append(cyl('core', (0, 0), 1.6, 6.5, P['hull2'], coll, z0=0.8))
    parts.append(segment('spire', (0, 0, 7.3), (0, 0, 10.5), 0.6, 0.05, P['hull'], coll, 16))
    parts.append(torus('halo', (0, 0, 8.4), 1.8, 0.12, P['team'], coll, 48, 8))
    parts.append(torus('haloGold', (0, 0, 9.3), 1.1, 0.06, P['gold'], coll, 32, 6))
    body = join(parts, 'Body'); body.parent = root
    flag = quad('Flag', (0, -1.62, 4.5), 1.2, P['flag'], coll)
    flag.rotation_euler = (math.radians(90), 0, 0); flag.parent = root
    dp = empty('DockPoints', (0, 0, 0), coll, root, size=0.5, kind='PLAIN_AXES')
    for i in range(6):
        a = 2 * math.pi * i / 6
        empty(f'DockPoint_{i}', (math.cos(a) * 8.6, math.sin(a) * 8.6, 1.0), coll, dp, size=0.6, kind='SPHERE')
    return root

# ---------------------------------------------------------------- Relä: energy relay pylon (light ribbons)
def build_rela(coll):
    root = empty('Post_Rela', (0, 0, 0), coll, size=1.0, kind='PLAIN_AXES')
    parts = []
    round_plinth(parts, coll, 2.6, 0.5)
    parts.append(segment('mast', (0, 0, 0.5), (0, 0, 8.0), 0.5, 0.14, P['hull'], coll, 16))
    for z in (2.0, 3.6, 5.0):
        parts.append(torus('ring', (0, 0, z), 0.62 - z * 0.05, 0.07, P['blue'], coll, 24, 6))
    parts.append(torus('crown', (0, 0, 8.4), 1.2, 0.1, P['gold'], coll, 40, 8))
    parts.append(torus('crownHalo', (0, 0, 8.4), 0.8, 0.08, P['team'], coll, 32, 8))
    parts.append(ellipsoid('beacon', (0, 0, 8.4), (0.45, 0.45, 0.45), P['aurora'], coll, 16, 10))
    # light ribbons reaching out toward neighbouring relays (shown as glowing arcs)
    for a in (20, 150, 270):
        d = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
        pts = [Vector((0, 0, 8.4)) + d * 0.5, Vector((0, 0, 8.9)) + d * 2.5, Vector((0, 0, 8.3)) + d * 5.0]
        parts += limb('ribbon', [tuple(p) for p in pts], [0.06, 0.05, 0.02], P['aurora'], coll, joints=False, verts=6)
    body = join(parts, 'Body'); body.parent = root
    empty('LinkPoint', (0, 0, 8.4), coll, root, size=0.4, kind='SPHERE')
    return root

# ---------------------------------------------------------------- Raffinaderi: refinery (factory yard)
def box(name, centre, size, material, coll):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    bmesh.ops.translate(bm, vec=centre, verts=bm.verts)
    return from_bm(bm, name, material, coll, False)

def build_raffinaderi(coll):
    root = empty('Post_Raffinaderi', (0, 0, 0), coll, size=1.5, kind='PLAIN_AXES')
    parts = []
    round_plinth(parts, coll, 9.4)
    base_z = 0.8
    # the main hall: flat roof with a blue edge band, a player-colour stripe and a few roof vents
    W, L, H = 6.0, 8.0, 3.2
    hc = Vector((0, 0.6, 0))
    parts.append(box('hall', (hc.x, hc.y, base_z + H / 2), (W, L, H), P['hull2'], coll))
    parts.append(box('roof', (hc.x, hc.y, base_z + H + 0.15), (W + 0.6, L + 0.6, 0.3), P['hull'], coll))
    parts.append(box('roofBand', (hc.x, hc.y, base_z + H + 0.02), (W + 0.64, L + 0.64, 0.14), P['blue'], coll))
    parts.append(box('roofStripe', (hc.x, hc.y + 0.6, base_z + H + 0.31), (0.7, L - 1.6, 0.04), P['team'], coll))
    for vx, vy in ((-1.8, 2.8), (1.8, 2.8), (-1.8, -0.6), (1.8, -0.6)):
        parts.append(box('vent', (vx, hc.y + vy, base_z + H + 0.55), (0.9, 0.9, 0.5), P['hull2'], coll))
        parts.append(box('ventGlow', (vx, hc.y + vy, base_z + H + 0.81), (0.7, 0.7, 0.03), P['aurora'], coll))
    # small windows, high on the walls
    for sx in (1, -1):
        for j in range(4):
            y = hc.y - L / 2 + 1.3 + j * 1.8
            parts.append(ellipsoid('window', (sx * W / 2, y, base_z + H - 0.55), (0.05, 0.32, 0.22), P['aurora'], coll, 10, 6))
    # docking bay at the front: a framed opening, a landing pad and a small loading crane
    fy = hc.y - L / 2
    parts.append(box('bayDoor', (0, fy - 0.01, base_z + 1.35), (3.4, 0.06, 2.5), P['dark'], coll))
    for x0, z0, x1, z1 in ((-1.8, base_z, -1.8, base_z + 2.7), (1.8, base_z, 1.8, base_z + 2.7), (-1.8, base_z + 2.7, 1.8, base_z + 2.7)):
        parts.append(segment('bayFrame', (x0, fy - 0.05, z0), (x1, fy - 0.05, z1), 0.12, 0.12, P['gold'], coll, 8))
    pad = Vector((0, fy - 3.0, base_z))
    parts.append(cyl('pad', (pad.x, pad.y), 2.1, 0.14, P['hull'], coll, z0=base_z))
    parts.append(torus('padRing', (pad.x, pad.y, base_z + 0.16), 1.7, 0.05, P['aurora'], coll, 48, 6))
    parts.append(torus('padRing2', (pad.x, pad.y, base_z + 0.16), 0.8, 0.05, P['blue'], coll, 32, 6))
    crane = Vector((2.6, fy - 1.3, base_z))
    parts.append(segment('craneMast', tuple(crane), tuple(crane + Vector((0, 0, 4.2))), 0.18, 0.14, P['blue'], coll, 10))
    parts.append(segment('craneArm', tuple(crane + Vector((0, 0, 4.0))), tuple(pad + Vector((0, 0, 4.0))), 0.12, 0.08, P['gold'], coll, 8))
    parts.append(segment('craneCable', tuple(pad + Vector((0, 0, 4.0))), tuple(pad + Vector((0, 0, 1.6))), 0.03, 0.03, P['dark'], coll, 6))
    parts.append(box('craneHook', tuple(pad + Vector((0, 0, 1.45))), (0.4, 0.4, 0.25), P['gold'], coll))
    # six smokestacks round the back and right side, each piped back to the hall
    stacks = [(5.6, -2.8), (6.6, 0.4), (6.2, 3.6), (3.8, 6.2), (0.6, 7.2), (-2.6, 6.6)]
    for i, (sx_, sy_) in enumerate(stacks):
        h = 6.5 + (i % 3) * 1.2
        parts.append(cyl('stack', (sx_, sy_), 0.6, h, P['hull'], coll, z0=base_z, segs=24))
        parts.append(cyl('stackTop', (sx_, sy_), 0.7, 0.35, P['dark'], coll, z0=base_z + h, segs=24))
        parts.append(torus('stackGlow', (sx_, sy_, base_z + h + 0.36), 0.55, 0.08, P['aurora'], coll, 24, 6))
        for z in (1.6, 3.4, 5.2):
            if z < h:
                parts.append(torus('stackRing', (sx_, sy_, base_z + z), 0.64, 0.06, P['gold'] if z == 3.4 else P['blue'], coll, 24, 6))
        # conduit: from the stack's foot, up over the gap, into the nearest hall wall
        sp = Vector((sx_, sy_, base_z + 1.0))
        wall = Vector((max(-W / 2, min(W / 2, sx_)), max(hc.y - L / 2, min(hc.y + L / 2, sy_)), base_z + 1.6))
        d = (wall - sp); d.z = 0; dn = d.normalized()
        a_ = sp + dn * 0.6
        b_ = a_.lerp(wall, 0.5) + Vector((0, 0, 1.0))
        parts += limb('conduit', [tuple(a_), tuple(b_), tuple(wall)], [0.22, 0.22, 0.22], P['blue'] if i % 2 else P['hull2'], coll, verts=10)
        parts.append(ellipsoid('flange', tuple(wall), (0.32, 0.32, 0.32), P['gold'], coll, 10, 6))
    # spherical storage tank on six legs, front-left, piped into the hall
    tc = Vector((-5.6, -3.6, base_z + 4.2)); tr = 1.9
    parts.append(ellipsoid('tank', tuple(tc), (tr, tr, tr), P['hull'], coll, 32, 18))
    parts.append(torus('tankBand', tuple(tc), tr * 1.01, 0.12, P['blue'], coll, 48, 8))
    parts.append(torus('tankBandTeam', tuple(tc + Vector((0, 0, tr * 0.55))), tr * 0.84, 0.08, P['team'], coll, 40, 6))
    parts.append(torus('tankGlow', tuple(tc + Vector((0, 0, -tr * 0.55))), tr * 0.84, 0.06, P['aurora'], coll, 40, 6))
    for k in range(6):
        a = 2 * math.pi * k / 6
        top = tc + Vector((math.cos(a) * tr * 0.92, math.sin(a) * tr * 0.92, -0.2))
        foot = Vector((tc.x + math.cos(a) * (tr + 0.7), tc.y + math.sin(a) * (tr + 0.7), base_z))
        parts.append(segment('tankLeg', tuple(top), tuple(foot), 0.12, 0.12, P['hull2'], coll, 8))
        parts.append(cyl('tankFoot', (foot.x, foot.y), 0.25, 0.15, P['gold'], coll, z0=base_z, segs=12))
    tp0 = tc + Vector((0, 0, -tr)); tp1 = Vector((-W / 2, hc.y - 1.5, base_z + 1.4))
    parts += limb('tankPipe', [tuple(tp0), tuple(Vector((tp0.x, tp0.y, base_z + 1.2))), tuple(tp1)], [0.2, 0.2, 0.2], P['gold'], coll, verts=10)
    body = join(parts, 'Body'); body.parent = root
    flag = quad('Flag', (hc.x, hc.y - 2.6, base_z + H + 0.34), 1.4, P['flag'], coll); flag.parent = root
    dp = empty('DockPoints', (0, 0, 0), coll, root, size=0.5, kind='PLAIN_AXES')
    for i, x in enumerate((-1.0, 0.0, 1.0)):
        empty(f'DockPoint_{i}', (pad.x + x, pad.y, base_z + 0.6), coll, dp, size=0.6, kind='SPHERE')
    vents = empty('Vents', (0, 0, 0), coll, root, size=0.3, kind='PLAIN_AXES')
    for i, (sx_, sy_) in enumerate(stacks):
        empty(f'Vent_{i}', (sx_, sy_, base_z + 6.5 + (i % 3) * 1.2 + 0.4), coll, vents, size=0.3, kind='SINGLE_ARROW')
    return root

builders = [('Gravare', build_gravare), ('Robotkammare', build_robotkammare), ('Forrad', build_forrad),
            ('Rela', build_rela), ('Raffinaderi', build_raffinaderi)]
for name, fn in builders:
    c = new_coll(name); r = fn(c)
    print('TRIS', r.name, tri_count(r))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Postibule_Concepts.blend'))
print('DONE')
