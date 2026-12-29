"""Fernmark units: Wachturm (watchtower) and Sammler (gatherer). Same conventions as fernmark.py.
Wachturm: a tiered steampunk tower (after the clock-tower reference): octagonal plinth, arched base storey,
balcony rings on bone brackets, a gear shaft, a riveted drum with the searchlight lens (Lamp_On / Lamp_Off),
a copper onion dome with the laser barrel, and a spire with a turning radar lattice.
Sammler: a stubby armoured hauler built round one big riveted brass cargo drum (fewer, bigger loads)."""
import os, math, random
src = open('fernmark.py').read()
exec(src[:src.index('builders = [')])
random.seed(53)
P['lampOn'] = mat('Fern_LampOn', '#FFCE00', emit='#FFCE00', estr=6.0, rough=0.3)
P['lampOff'] = mat('Fern_LampOff', '#4A4A50', metal=0.2, rough=0.6)
P['copper'] = mat('Fern_Copper', '#B5653A', metal=0.9, rough=0.32)

def arc(name, centre, R, a0, a1, r, material, coll, steps=10, plane='XZ', facing_y=0.0):
    """A bent bar along an arc (arched window frames, ribs)."""
    pts = []
    for k in range(steps + 1):
        a = a0 + (a1 - a0) * k / steps
        if plane == 'XZ':
            pts.append((centre[0] + math.cos(a) * R, centre[1] + facing_y, centre[2] + math.sin(a) * R))
        else:  # 'XZ' around Y axis for drum ribs: pts on a circle in X/Z
            pts.append((centre[0] + math.cos(a) * R, centre[1], centre[2] + math.sin(a) * R))
    return limb(name, pts, [r] * len(pts), material, coll, joints=False, verts=8)

def balcony(parts, blinks, coll, z, R, posts=16, brackets=8, shaft_r=1.8, light_every=4):
    parts.append(cyl('balconyFloor', (0, 0), R, 0.22, P['dark'], coll, z0=z, segs=40))
    parts.append(ring_at('balconyEdge', (0, 0, z + 0.11), (0, 0, 1), R, 0.07, P['brass'], coll, 48, 5))
    parts.append(ring_at('rail', (0, 0, z + 0.75), (0, 0, 1), R - 0.12, 0.05, P['brass'], coll, 48, 5))
    parts.append(ring_at('railTrim', (0, 0, z + 0.45), (0, 0, 1), R - 0.12, 0.035, P['tube'], coll, 48, 4))
    for k in range(posts):
        a = 2 * math.pi * k / posts
        p = (math.cos(a) * (R - 0.12), math.sin(a) * (R - 0.12))
        parts.append(segment('post', (p[0], p[1], z + 0.22), (p[0], p[1], z + 0.78), 0.035, 0.035, P['brass'], coll, 6))
        if k % light_every == 0:
            blinks.append((math.cos(a) * (R + 0.05), math.sin(a) * (R + 0.05), z + 0.14))
    # bone brackets under the balcony, curving from the shaft out to the rim
    for k in range(brackets):
        a = 2 * math.pi * (k + 0.5) / brackets
        c, s = math.cos(a), math.sin(a)
        pts = [(c * shaft_r, s * shaft_r, z - 1.1), (c * (shaft_r + (R - shaft_r) * 0.45), s * (shaft_r + (R - shaft_r) * 0.45), z - 0.55),
               (c * (R - 0.35), s * (R - 0.35), z - 0.04)]
        parts += limb('bracket', pts, [0.16, 0.12, 0.08], P['bone'], coll, joints=False, verts=8)

# ---------------------------------------------------------------- Wachturm: watchtower
def build_wachturm(coll):
    root = empty('Fern_Wachturm', (0, 0, 0), coll, size=1.2, kind='PLAIN_AXES')
    parts, blinks = [], []
    octo_plinth(parts, coll, 4.6)
    bz = 0.8
    # base storey: a riveted gunmetal drum with arched brass-framed windows
    parts.append(cyl('baseDrum', (0, 0), 2.7, 2.6, P['gun'], coll, z0=bz, segs=40))
    for z in (0.15, 2.45):
        parts.append(ring_at('baseBand', (0, 0, bz + z), (0, 0, 1), 2.72, 0.08, P['brass'], coll, 48, 5))
    parts.append(ring_at('teamBand', (0, 0, bz + 1.05), (0, 0, 1), 2.74, 0.1, P['team'], coll, 48, 5))
    for k in range(6):
        a = 2 * math.pi * k / 6 + math.pi / 6
        c, s = math.cos(a), math.sin(a)
        rot_window = []
        # dark glass panel, slightly proud of the drum, with an arched brass frame
        w = box('window', (0, 0, 0), (0.9, 0.08, 1.2), P['canopy'], coll)
        w.data.transform(Matrix.Rotation(a + math.pi / 2, 4, 'Z')); w.data.transform(Matrix.Translation((c * 2.72, s * 2.72, bz + 1.55)))
        parts.append(w)
        frame = []
        for side in (-1, 1):
            frame.append(segment('jamb', (0.47 * side, 0, 0.95), (0.47 * side, 0, 2.05), 0.06, 0.06, P['brass'], coll, 6))
        pts = [(math.cos(t) * 0.47, 0, 2.05 + math.sin(t) * 0.42) for t in [math.pi * i / 8 for i in range(9)]]
        frame += limb('archTop', pts, [0.06] * len(pts), P['brass'], coll, joints=False, verts=6)
        f = join(frame, 'frame')
        f.data.transform(Matrix.Rotation(a + math.pi / 2, 4, 'Z')); f.data.transform(Matrix.Translation((c * 2.76, s * 2.76, bz)))
        parts.append(f)
    balcony(parts, blinks, coll, bz + 2.65, 3.5, posts=20, brackets=8, shaft_r=2.6)
    # the gear shaft: a dark core caged by brass ribs, with two big gears turning inside
    s0, s1 = bz + 2.9, bz + 7.4
    parts.append(cyl('shaftCore', (0, 0), 1.35, s1 - s0, P['dark'], coll, z0=s0, segs=24))
    for k in range(10):
        a = 2 * math.pi * k / 10
        parts.append(segment('shaftRib', (math.cos(a) * 1.75, math.sin(a) * 1.75, s0), (math.cos(a) * 1.6, math.sin(a) * 1.6, s1), 0.09, 0.07, P['brass'], coll, 6))
    for z in (s0 + 0.1, s0 + 2.3, s1 - 0.1):
        parts.append(ring_at('shaftHoop', (0, 0, z), (0, 0, 1), 1.72, 0.08, P['brass'], coll, 36, 5))
    for i, z in enumerate((s0 + 1.2, s0 + 3.4)):
        g = gear(f'Spin_Z_Gear{i}', (0, 0, z), 'Z', 1.62, 0.22, 18, P['brass'], coll); g.parent = root
    # bone vertebra spine up the back of the shaft
    for k in range(9):
        z = s0 + 0.3 + k * 0.5
        parts.append(ellipsoid('vertebra', (0, 1.85, z), (0.32, 0.2, 0.14), P['bone'], coll, 12, 8))
    parts += limb('spine', [(0, 1.8, s0 - 0.3), (0, 1.9, (s0 + s1) / 2), (0, 1.8, s1 + 0.2)], [0.12, 0.13, 0.12], P['bone'], coll, joints=False, verts=8)
    balcony(parts, blinks, coll, s1, 2.7, posts=16, brackets=8, shaft_r=1.7, light_every=4)
    # the drum: riveted brass with the searchlight lens on the front (Lamp_On / Lamp_Off)
    d0, d1 = s1 + 0.2, s1 + 1.9
    parts.append(cyl('drum', (0, 0), 2.05, d1 - d0, P['brass'], coll, z0=d0, segs=40))
    for z in (d0 + 0.1, d1 - 0.1):
        parts.append(ring_at('drumBand', (0, 0, z), (0, 0, 1), 2.08, 0.07, P['dark'], coll, 48, 5))
    lens = (0, -2.08, (d0 + d1) / 2)
    parts.append(ring_at('lensFrame', lens, (0, 1, 0), 0.72, 0.1, P['dark'], coll, 32, 6))
    parts.append(ring_at('lensRim', lens, (0, 1, 0), 0.6, 0.05, P['gold'], coll, 32, 5))
    for k in range(12):  # clock-face ticks round the lens
        a = 2 * math.pi * k / 12
        parts.append(box('tick', (math.cos(a) * 0.86, -2.07, lens[2] + math.sin(a) * 0.86), (0.07, 0.05, 0.07), P['gold'], coll))
    on = ellipsoid('Lamp_On', (0, -2.05, lens[2]), (0.56, 0.12, 0.56), P['lampOn'], coll, 20, 10); on.parent = root
    off = ellipsoid('Lamp_Off', (0, -2.05, lens[2]), (0.55, 0.11, 0.55), P['lampOff'], coll, 20, 10); off.parent = root
    # copper onion dome with rib lines, and the laser barrel through a slit at the front
    o0 = d1
    parts.append(ellipsoid('dome', (0, 0, o0 + 0.9), (2.2, 2.2, 1.9), P['copper'], coll, 40, 18))
    for k in range(8):
        a = 2 * math.pi * k / 8
        pts = [(math.cos(a) * 2.2 * math.cos(t), math.sin(a) * 2.2 * math.cos(t), o0 + 0.9 + 1.9 * math.sin(t))
               for t in [math.pi * i / 16 for i in range(0, 8)]]
        parts += limb('domeRib', pts, [0.05] * len(pts), P['dark'], coll, joints=False, verts=5)
    parts.append(ring_at('domeSkirt', (0, 0, o0 + 0.15), (0, 0, 1), 2.12, 0.1, P['gold'], coll, 48, 5))
    parts.append(segment('domeTop', (0, 0, o0 + 2.6), (0, 0, o0 + 3.6), 0.55, 0.12, P['copper'], coll, 20))
    bz_bar = o0 + 1.35
    parts.append(box('slit', (0, -1.95, bz_bar), (0.7, 0.5, 0.5), P['dark'], coll))
    parts.append(segment('barrel', (0, -1.6, bz_bar), (0, -3.6, bz_bar), 0.2, 0.15, P['gun'], coll, 14))
    for y in (-2.4, -3.0):
        parts.append(ring_at('barrelRing', (0, y, bz_bar), (0, 1, 0), 0.22, 0.05, P['tube'], coll, 16, 5))
    parts.append(ring_at('muzzle', (0, -3.6, bz_bar), (0, 1, 0), 0.18, 0.06, P['gold'], coll, 16, 5))
    blinks.append((0, -3.72, bz_bar + 0.2))
    # red ribbed cables from the upper balcony down to the plinth
    for sx in (1, -1):
        ribbed(parts, 'cable', [(sx * 2.4, 0.9, s1 - 0.1), (sx * 2.95, 1.2, bz + 3.4), (sx * 3.3, 1.4, bz + 1.4), (sx * 3.6, 1.6, bz + 0.05)], 0.08, coll, spacing=0.3)
    # spire with a turning radar lattice and a red light at the tip
    sp = o0 + 3.6
    parts.append(segment('spire', (0, 0, sp), (0, 0, sp + 1.7), 0.12, 0.03, P['brass'], coll, 8))
    parts.append(ellipsoid('spireKnob', (0, 0, sp + 0.25), (0.22, 0.22, 0.22), P['gold'], coll, 12, 8))
    radar = []
    for k in range(2):
        a = math.pi / 2 * k
        radar.append(segment('radarBar', (math.cos(a) * -0.9, math.sin(a) * -0.9, 0), (math.cos(a) * 0.9, math.sin(a) * 0.9, 0), 0.04, 0.04, P['brass'], coll, 6))
    radar.append(torus('radarRing', (0, 0, 0), 0.75, 0.03, P['brass'], coll, 28, 4))
    for k in range(4):
        a = math.pi / 2 * k + math.pi / 4
        radar.append(box('radarFin', (math.cos(a) * 0.6, math.sin(a) * 0.6, 0.1), (0.05, 0.3, 0.25), P['dark'], coll))
    r = join(radar, 'Spin_Z_Radar'); r.location = (0, 0, sp + 0.9); r.parent = root
    blinks.append((0, 0, sp + 1.78))
    body = join(parts, 'Body'); body.parent = root
    lights(blinks, coll, root, r=0.1)
    fp = empty('FiringPoints', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    empty('FiringPoint', (0, -3.75, bz_bar), coll, fp, size=0.3, kind='SINGLE_ARROW')
    print('WACHTURM height', round(sp + 1.8, 2), 'muzzle', round(bz_bar, 2))
    return root

# ---------------------------------------------------------------- Sammler: gatherer
# After the steampunk "harvester" reference: a riveted airship hull with porthole eyes, twin smokestacks on a
# railed deck, a big turning propeller at the back, canvas cargo sacks bulging under the belly and intake
# hoppers at the front. The sacks are the point: fewer, bigger loads.
def build_sammler(coll):
    root = empty('Fern_Sammler', (0, 0, 0), coll, size=0.8, kind='PLAIN_AXES')
    parts, blinks = [], []
    hz = 1.9
    parts.append(ellipsoid('hull', (0, 0.2, hz), (1.35, 3.3, 1.2), P['copper'], coll, 40, 18))
    def hull_ring(name, y, r, material, grow=0.01):
        w = math.sqrt(max(0.02, 1 - ((y - 0.2) / 3.3) ** 2))
        o = ring_at(name, (0, 0, 0), (0, 1, 0), 1.35 * w + grow, r, material, coll, 40, 5)
        o.data.transform(Matrix.Diagonal((1.0, 1.0, 1.2 / 1.35, 1.0)))  # the hull is a little flatter than wide
        o.data.transform(Matrix.Translation((0, y, hz)))
        return o
    for y in (-2.2, -1.2, 0.0, 1.2, 2.3):
        parts.append(hull_ring('hullBand', y, 0.06, P['brass']))
    parts.append(hull_ring('teamBand', 0.6, 0.1, P['team'], 0.03))
    # nose cone and spike
    parts.append(segment('nose', (0, -2.9, hz), (0, -3.9, hz), 0.55, 0.2, P['brass'], coll, 20))
    parts.append(segment('spike', (0, -3.9, hz), (0, -4.6, hz), 0.12, 0.02, P['gun'], coll, 10))
    blinks.append((0, -4.65, hz))
    # porthole eyes
    for sx in (1, -1):
        e = (sx * 0.55, -2.55, hz + 0.25)
        parts.append(ring_at('eyeRim', e, (0.35 * sx, -1, 0.1), 0.34, 0.07, P['brass'], coll, 24, 6))
        parts.append(ellipsoid('eye', e, (0.27, 0.12, 0.27), P['glow'], coll, 16, 8))
    # railed deck with twin smokestacks
    parts.append(box('deck', (0, 0.6, hz + 1.12), (1.3, 2.6, 0.12), P['dark'], coll))
    for sx in (1, -1):
        parts.append(segment('deckRail', (sx * 0.65, -0.6, hz + 1.45), (sx * 0.65, 1.8, hz + 1.45), 0.03, 0.03, P['brass'], coll, 6))
        for y in (-0.6, 0.2, 1.0, 1.8):
            parts.append(segment('railPost', (sx * 0.65, y, hz + 1.18), (sx * 0.65, y, hz + 1.47), 0.025, 0.025, P['brass'], coll, 5))
    for k, y in enumerate((0.3, 1.2)):
        parts.append(cyl('stack', (0, y), 0.24 - k * 0.02, 1.6 - k * 0.3, P['gun'], coll, z0=hz + 1.15, segs=16))
        top = hz + 1.15 + 1.6 - k * 0.3
        parts.append(ring_at('stackBand', (0, y, top - 0.5), (0, 0, 1), 0.26, 0.04, P['brass'], coll, 20, 4))
        parts.append(cyl('stackCap', (0, y), 0.32, 0.12, P['dark'], coll, z0=top, segs=16))
        blinks.append((0, y, top + 0.2))
    # side gears turning on the flanks
    for sx in (1, -1):
        g = gear('Spin_X_Gear' + ('L' if sx > 0 else 'R'), (sx * 1.25, 0.9, hz - 0.2), 'X', 0.55, 0.14, 12, P['brass'], coll); g.parent = root
    # red ribbed pipes from the stacks down the sides
    for sx in (1, -1):
        ribbed(parts, 'pipe', [(sx * 0.25, 0.3, hz + 2.2), (sx * 0.85, 0.0, hz + 1.25), (sx * 1.22, -0.5, hz + 0.45)], 0.07, coll, spacing=0.2)
    # canvas cargo sacks under the belly
    for k, y in enumerate((-1.0, 0.0, 1.0, 2.0)):
        s = 1.0 - abs(k - 1.5) * 0.12
        parts.append(ellipsoid('sack', (0, y, 0.75), (0.95 * s, 0.52, 0.62 * s), P['bone'], coll, 20, 10))
        parts.append(ring_at('sackStrap', (0, y + 0.48, 0.78), (0, 1, 0), 0.82 * s, 0.04, P['dark'], coll, 24, 4))
    parts.append(box('sackFrame', (0, 0.5, 1.15), (1.4, 3.6, 0.12), P['gun'], coll))
    # intake hoppers at the front of the belly
    for sx in (1, -1):
        parts.append(segment('hopper', (sx * 0.5, -1.9, 1.0), (sx * 0.5, -1.9, 0.25), 0.42, 0.14, P['brass'], coll, 16))
        parts.append(ring_at('hopperRim', (sx * 0.5, -1.9, 1.0), (0, 0, 1), 0.42, 0.05, P['dark'], coll, 20, 4))
    # tail fins
    for a in (0, 90, 180, 270):
        f = box('fin', (0, 0, 0), (0.08, 0.9, 0.75), P['gun'], coll)
        f.data.transform(Matrix.Translation((0, 0, 0.75)))
        f.data.transform(Matrix.Rotation(math.radians(a), 4, 'Y'))
        f.data.transform(Matrix.Translation((0, 3.1, hz)))
        parts.append(f)
    blinks += [(0, 3.1, hz + 1.55), (1.5, 3.1, hz), (-1.5, 3.1, hz)]
    # the propeller, turning about the long axis
    prop = [ellipsoid('hub', (0, 0, 0), (0.28, 0.3, 0.28), P['brass'], coll, 14, 8)]
    for k in range(4):
        a = math.pi / 2 * k + math.pi / 4
        b = box('blade', (0, 0, 0), (0.32, 0.06, 1.15), P['brass'], coll)
        b.data.transform(Matrix.Rotation(math.radians(18), 4, 'Z'))
        b.data.transform(Matrix.Translation((0, 0, 0.7)))
        b.data.transform(Matrix.Rotation(a, 4, 'Y'))
        prop.append(b)
    pr = join(prop, 'Spin_Y_Propeller'); pr.location = (0, 3.65, hz); pr.parent = root
    body = join(parts, 'Body'); body.parent = root
    lights(blinks, coll, root, r=0.08)
    engines(root, coll, [('Engine_L', (0.5, 3.7, hz - 0.5)), ('Engine_R', (-0.5, 3.7, hz - 0.5))])
    thr = empty('Thrusters', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    for nm, p in (('Thruster_FL', (1.35, -1.8, hz)), ('Thruster_FR', (-1.35, -1.8, hz)), ('Thruster_BL', (1.35, 2.0, hz)), ('Thruster_BR', (-1.35, 2.0, hz))):
        e = empty(nm, p, coll, thr, size=0.25, kind='SINGLE_ARROW')
        e.rotation_euler = (0, 0, math.radians(-90 if p[0] > 0 else 90))
    dp = empty('DockPoints', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    empty('DockPoint', (0, 0.5, 0.2), coll, dp, size=0.3, kind='SINGLE_ARROW')
    return root

for name, fn in (('Wachturm', build_wachturm), ('Sammler', build_sammler)):
    cl = new_coll(name); rt = fn(cl)
    print('TRIS', name, tri_count(rt))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Fernmark_Units.blend'))
print('DONE')
