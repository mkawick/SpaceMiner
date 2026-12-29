"""Postibule units: Vakttorn (watchtower) and Barare (gatherer). Same conventions as postibule.py.
Vakttorn: clinker skirt on a round plinth, a slim mast with blue rings, a turning aurora radar halo
(Spin_Z_Halo), a hull-white head with a gold-rimmed laser and an aurora orb on top (Lamp_On / Lamp_Off).
Barare: a clinker cargo barge with a lightly curled prow and three glowing cargo pods (big loads)."""
import os, math, random
src = open('post_power.py').read()
exec(src[:src.index('# ---------------------------------------------------------------- Kraftverk')])
random.seed(61)

def lamp(root, coll, centre, r):
    on = ellipsoid('Lamp_On', centre, (r, r, r), P['aurora'], coll, 16, 10); on.parent = root
    off = ellipsoid('Lamp_Off', centre, (r * 0.98,) * 3, P['lampOff'], coll, 16, 10); off.parent = root

# ---------------------------------------------------------------- Vakttorn: watchtower
def build_vakttorn(coll):
    root = empty('Post_Vakttorn', (0, 0, 0), coll, size=1.2, kind='PLAIN_AXES')
    parts = []
    round_plinth(parts, coll, 4.2)
    bz = 0.8
    parts += clinker_dome('skirt', (0, 0, bz), 2.0, 2.4, 5, [P['hull'], P['hull2']], coll)
    parts.append(torus('teamBand', (0, 0, bz + 0.35), 1.98, 0.1, P['team'], coll, 48, 6))
    parts.append(cyl('mast', (0, 0), 0.55, 8.6, P['hull'], coll, z0=bz + 1.6, segs=24))
    for z in (4.0, 5.6, 7.2):
        parts.append(torus('mastRing', (0, 0, z), 0.62, 0.09, P['blue'], coll, 28, 6))
    parts.append(torus('mastGold', (0, 0, 8.6), 0.64, 0.07, P['gold'], coll, 28, 6))
    # the radar halo turns round the mast
    halo = [torus('haloRing', (0, 0, 0), 2.6, 0.13, P['aurora'], coll, 56, 8)]
    for k in range(3):
        a = 2 * math.pi * k / 3
        v = box('haloVane', (math.cos(a) * 2.6, math.sin(a) * 2.6, 0), (0.5, 0.5, 0.28), P['gold'], coll)
        halo.append(v)
        halo.append(segment('haloSpoke', (0, 0, 0), (math.cos(a) * 2.5, math.sin(a) * 2.5, 0), 0.05, 0.04, P['gold'], coll, 6))
    h = join(halo, 'Spin_Z_Halo'); h.location = (0, 0, 9.3); h.parent = root
    # head with the laser and the lamp orb
    hz = 10.7
    parts.append(ellipsoid('head', (0, 0, hz), (1.15, 1.15, 0.9), P['hull'], coll, 28, 14))
    parts.append(torus('headRim', (0, 0, hz - 0.15), 1.12, 0.08, P['gold'], coll, 40, 6))
    parts.append(torus('headBlue', (0, 0, hz + 0.25), 1.02, 0.06, P['blue'], coll, 40, 6))
    parts.append(segment('barrel', (0, -0.8, hz), (0, -2.4, hz), 0.2, 0.14, P['hull2'], coll, 16))
    parts.append(segment('barrelRing', (0, -1.9, hz), (0, -2.05, hz), 0.2, 0.2, P['gold'], coll, 16))
    parts.append(ellipsoid('lens', (0, -2.45, hz), (0.15, 0.08, 0.15), P['aurora'], coll, 12, 6))
    parts.append(segment('orbStem', (0, 0, hz + 0.85), (0, 0, hz + 1.25), 0.12, 0.08, P['gold'], coll, 10))
    parts.append(torus('orbCage', (0, 0, hz + 1.55), 0.42, 0.04, P['gold'], coll, 24, 4))
    lamp(root, coll, (0, 0, hz + 1.55), 0.36)
    body = join(parts, 'Body'); body.parent = root
    fp = empty('FiringPoints', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    empty('FiringPoint', (0, -2.55, hz), coll, fp, size=0.3, kind='SINGLE_ARROW')
    print('VAKTTORN height', round(hz + 1.95, 2), 'muzzle', hz)
    return root

# ---------------------------------------------------------------- Barare: gatherer
P['cargoFull'] = mat('Post_CargoFull', '#CCE8CC', emit='#4CFF7A', estr=4.0, rough=0.3)

def build_barare(coll):
    root = empty('Post_Barare', (0, 0, 0), coll, size=0.8, kind='PLAIN_AXES')
    parts = []
    # clinker hull: white top, grey middle, blue keel
    parts.append(ellipsoid('hullTop', (0, 0.2, 0.55), (1.5, 3.2, 0.5), P['hull'], coll, 36, 14))
    parts.append(ellipsoid('hullMid', (0, 0.25, 0.32), (1.62, 3.3, 0.36), P['hull2'], coll, 36, 12))
    parts.append(ellipsoid('hullLow', (0, 0.3, 0.1), (1.3, 3.0, 0.3), P['blue'], coll, 36, 10))
    # storage units: a row of fan-cooled cargo cells along each side of the hull rim, like server racks.
    # Each pair (left + right) has an indicator light, CargoLight_NN_On (green = full) / _Off (grey = empty),
    # numbered front to back so the game can light them in order as the hold fills.
    a, b, c = 1.62, 3.3, 0.25
    lights_on = {}; lights_off = {}
    ys = [-1.5 + 0.74 * k for k in range(6)]
    for sx in (1, -1):
        tops = []
        for n, y in enumerate(ys):
            xe = a * math.sqrt(max(0.0, 1 - ((y - c) / b) ** 2))
            nrm = Vector((sx * xe / a ** 2, (y - c) / b ** 2, 0)).normalized()
            ang = math.atan2(nrm.y, nrm.x)
            M4 = Matrix.Translation(Vector((sx * xe, y, 0.32)) + nrm * 0.08) @ Matrix.Rotation(ang, 4, 'Z')
            unit = []
            unit.append(box('cell', (0, 0, 0), (0.36, 0.6, 0.44), P['hull2'], coll))
            unit.append(box('cellCap', (0.0, 0, 0.235), (0.4, 0.64, 0.05), P['hull'], coll))
            unit.append(disc('fanWell', (0.185, 0, -0.01), 0.17, 0.17, P['dark'], coll, (0, 90, 0), 20, 0.01))
            unit.append(torus('fanRim', (0.19, 0, -0.01), 0.18, 0.022, P['gold'], coll, 20, 5, rot=(0, 90, 0)))
            for q in range(5):
                bl = box('blade', (0.19, 0.075, 0), (0.012, 0.15, 0.045), P['hull'], coll)
                bl.data.transform(Matrix.Translation((0, 0, -0.01)) @ Matrix.Rotation(math.radians(72 * q + 15), 4, 'X') @ Matrix.Translation((0, 0, 0)))
                unit.append(bl)
            unit.append(ellipsoid('hubcap', (0.195, 0, -0.01), (0.02, 0.04, 0.04), P['gold'], coll, 8, 5))
            for o in unit:
                o.data.transform(M4)
            parts.extend(unit)
            lp = M4 @ Vector((0.19, 0.22, 0.17))
            lights_on.setdefault(n, []).append(ellipsoid('cargoOn', tuple(lp), (0.045, 0.045, 0.045), P['cargoFull'], coll, 10, 6))
            lights_off.setdefault(n, []).append(ellipsoid('cargoOff', tuple(lp), (0.044, 0.044, 0.044), P['lampOff'], coll, 10, 6))
            tops.append(tuple(M4 @ Vector((-0.02, 0, 0.27))))
        # gold feed line linking the cells, like the cabling on a rack
        parts += limb('feed', tops, [0.03] * len(tops), P['gold'], coll, joints=False, verts=6)
    cargo_lights = (lights_on, lights_off)
    # curled prow: a gold-trimmed neck rising at the front and curling back
    pts = [(0, -2.7, 0.6), (0, -3.4, 1.1), (0, -3.6, 1.9), (0, -3.3, 2.4), (0, -2.95, 2.35)]
    parts += limb('prow', pts, [0.28, 0.24, 0.2, 0.15, 0.1], P['hull'], coll, verts=10)
    parts += limb('prowTrim', [(0, -2.72, 0.85), (0, -3.42, 1.35), (0, -3.6, 1.95)], [0.07, 0.06, 0.05], P['gold'], coll, verts=6)
    parts.append(ellipsoid('prowGem', (0, -2.95, 2.35), (0.14, 0.14, 0.14), P['aurora'], coll, 10, 6))
    # small canopy at the front
    parts.append(ellipsoid('canopy', (0, -1.9, 1.0), (0.55, 0.7, 0.32), P['glass'], coll, 20, 10))
    parts.append(ellipsoid('canopyRim', (0, -1.9, 0.92), (0.6, 0.76, 0.07), P['gold'], coll, 20, 6))
    # three glowing cargo pods in gold hoops
    for k, y in enumerate((-0.6, 0.7, 2.0)):
        s = 1.0 if k != 1 else 1.08
        parts.append(ellipsoid('pod', (0, y, 1.35), (0.95 * s, 0.6 * s, 0.62 * s), P['glass'], coll, 24, 12))
        parts.append(ellipsoid('podCore', (0, y, 1.35), (0.62 * s, 0.38 * s, 0.4 * s), P['aurora'], coll, 18, 10))
        for dy in (-0.35, 0.35):
            o = torus('hoop', (0, 0, 0), 0.97 * s, 0.05, P['gold'], coll, 32, 5)
            o.data.transform(Matrix.Rotation(math.radians(90), 4, 'X'))
            o.data.transform(Matrix.Diagonal((1.0, 1.0, 0.65, 1.0)))
            o.data.transform(Matrix.Translation((0, y + dy * s, 1.35)))
            parts.append(o)
    parts.append(ellipsoid('spine', (0, 0.7, 0.98), (0.14, 2.3, 0.06), P['team'], coll, 16, 8))
    # rear engines with aurora rings, swept gold fins
    for sx in (1, -1):
        a0 = Vector((0.65 * sx, 3.1, 0.35)); a1 = Vector((0.65 * sx, 3.6, 0.32))
        parts.append(segment('nacelle', tuple(a0 + Vector((0, -0.6, 0))), tuple(a0), 0.3, 0.3, P['hull2'], coll, 16))
        parts.append(segment('nozzle', tuple(a0), tuple(a1), 0.26, 0.32, P['blue'], coll, 16))
        parts.append(ellipsoid('nozzleGlow', tuple(a1), (0.27, 0.04, 0.27), P['aurora'], coll, 14, 4))
        parts.append(disc('fin', (1.2 * sx, 2.6, 0.55), 0.8, 0.22, P['gold'], coll, (0, 0, 90 - 30 * sx), verts=16, thick=0.04))
    body = join(parts, 'Body'); body.parent = root
    for n in sorted(lights_on):
        for tag, d in (('On', lights_on), ('Off', lights_off)):
            o = join(d[n], f'CargoLight_{n:02d}_{tag}'); o.parent = root
    eng = empty('Engines', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    for nm, p in (('Engine_L', (0.65, 3.65, 0.32)), ('Engine_R', (-0.65, 3.65, 0.32))):
        empty(nm, p, coll, eng, size=0.3, kind='SINGLE_ARROW')
    thr = empty('Thrusters', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    for nm, p in (('Thruster_FL', (1.6, -1.6, 0.3)), ('Thruster_FR', (-1.6, -1.6, 0.3)), ('Thruster_BL', (1.6, 2.0, 0.3)), ('Thruster_BR', (-1.6, 2.0, 0.3))):
        e = empty(nm, p, coll, thr, size=0.25, kind='SINGLE_ARROW')
        e.rotation_euler = (0, 0, math.radians(-90 if p[0] > 0 else 90))
    return root

for name, fn in (('Vakttorn', build_vakttorn), ('Barare', build_barare)):
    cl = new_coll(name); rt = fn(cl)
    print('TRIS', name, tri_count(rt))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Postibule_Units.blend'))
print('DONE')
