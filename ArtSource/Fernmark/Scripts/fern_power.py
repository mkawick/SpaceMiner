"""Fernmark power: Kraftwerk (power plant) and Strommast (power pylon / relay).
Same conventions as fernmark.py. The Strommast's lamp is two parts in the same place:
Lamp_On (glows when the pylon is connected to a generator) and Lamp_Off (grey); the game shows one of them."""
import os, math, random
src = open('fernmark.py').read()
exec(src[:src.index('builders = [')])
random.seed(31)
P['lampOn'] = mat('Fern_LampOn', '#FFCE00', emit='#FFCE00', estr=6.0, rough=0.3)
P['lampOff'] = mat('Fern_LampOff', '#4A4A50', metal=0.2, rough=0.6)

def lamp(root, coll, centre, r):
    on = ellipsoid('Lamp_On', centre, (r, r, r), P['lampOn'], coll, 16, 10); on.parent = root
    off = ellipsoid('Lamp_Off', centre, (r * 0.98, r * 0.98, r * 0.98), P['lampOff'], coll, 16, 10); off.parent = root
    return on, off

# ---------------------------------------------------------------- Kraftwerk: power plant
def build_kraftwerk(coll):
    root = empty('Fern_Kraftwerk', (0, 0, 0), coll, size=1.5, kind='PLAIN_AXES')
    parts, blinks = [], []
    corners = octo_plinth(parts, coll, 9.4)
    bz = 0.8
    # the reactor: a tall riveted brass boiler with a dark crown and a ring of furnace vents
    rc = Vector((-2.2, -0.8, 0))
    parts.append(cyl('reactor', (rc.x, rc.y), 2.7, 6.0, P['brass'], coll, z0=bz, segs=36))
    for z in (0.6, 2.0, 3.4, 4.8):
        parts.append(ring_at('rivetBand', (rc.x, rc.y, bz + z), (0, 0, 1), 2.73, 0.08, P['dark'], coll, 40, 5))
    parts.append(ring_at('reactorTeam', (rc.x, rc.y, bz + 2.7), (0, 0, 1), 2.75, 0.12, P['team'], coll, 40, 5))
    parts.append(ellipsoid('crown', (rc.x, rc.y, bz + 6.0), (2.7, 2.7, 1.3), P['dark'], coll, 36, 14))
    for k in range(10):
        a = 2 * math.pi * k / 10
        parts.append(box('vent', (rc.x + math.cos(a) * 2.2, rc.y + math.sin(a) * 2.2, bz + 6.55), (0.5, 0.5, 0.12), P['glow'], coll))
    # a power coil on top: stacked brass rings on a bone spine, gold cap
    parts.append(segment('coilSpine', (rc.x, rc.y, bz + 7.0), (rc.x, rc.y, bz + 10.5), 0.22, 0.12, P['bone'], coll, 12))
    for k in range(7):
        z = bz + 7.4 + k * 0.42
        parts.append(ring_at('coil', (rc.x, rc.y, z), (0, 0, 1), 0.9 - k * 0.07, 0.09, P['brass'], coll, 24, 5))
    parts.append(ellipsoid('coilCap', (rc.x, rc.y, bz + 10.7), (0.55, 0.55, 0.4), P['gold'], coll, 16, 10))
    blinks.append((rc.x, rc.y, bz + 11.25))
    # the turbine hall: gunmetal, ribbed with bone arches, with two flywheels turning on its side
    hc = Vector((3.4, 1.8, 0)); W, L, H = 4.4, 7.6, 3.4
    parts.append(box('hall', (hc.x, hc.y, bz + H / 2), (W, L, H), P['gun'], coll))
    parts.append(box('hallRoof', (hc.x, hc.y, bz + H + 0.12), (W + 0.4, L + 0.4, 0.24), P['dark'], coll))
    for k in range(6):
        y = hc.y - L / 2 + 0.7 + k * 1.25
        parts.append(torus('rib', (hc.x, y, bz + H * 0.62), W / 2 + 0.15, 0.13, P['bone'], coll, 28, 5, rot=(90, 0, 0)))
    parts.append(box('hallStripeRed', (hc.x, hc.y - L / 2 - 0.01, bz + 2.0), (W - 0.8, 0.05, 0.3), P['tube'], coll))
    parts.append(box('hallStripeGold', (hc.x, hc.y - L / 2 - 0.01, bz + 1.6), (W - 0.8, 0.05, 0.3), P['gold'], coll))
    for k, y in enumerate((hc.y - 1.6, hc.y + 1.8)):
        g = gear(f'Spin_X_Flywheel{k}', (hc.x + W / 2 + 0.35, y, bz + 1.9), 'X', 1.5, 0.3, 14, P['brass'], coll); g.parent = root
        parts.append(segment('axle', (hc.x + W / 2 - 0.1, y, bz + 1.9), (hc.x + W / 2 + 0.7, y, bz + 1.9), 0.18, 0.18, P['dark'], coll, 10))
    # red ribbed mains from the reactor into the hall
    for k, z in enumerate((2.2, 3.6)):
        ribbed(parts, 'mains', [(rc.x + 2.6, rc.y + 0.6 + k * 0.8, bz + z), (rc.x + 4.0, rc.y + 1.0 + k * 0.8, bz + z + 0.9),
                                (hc.x - W / 2, hc.y - 1.0 + k * 1.2, bz + z - 0.4)], 0.24, coll, spacing=0.5)
    # pistons at the front of the hall
    for k, x in enumerate((hc.x - 1.2, hc.x + 1.2)):
        y = hc.y - L / 2 - 0.6
        parts.append(cyl('sleeve', (x, y), 0.28, 1.8, P['brass'], coll, z0=bz, segs=14))
        rod = join([cyl('rod', (0, 0), 0.12, 1.6, P['gun'], coll, z0=0, segs=10),
                    cyl('rodCap', (0, 0), 0.3, 0.26, P['dark'], coll, z0=1.6, segs=14)], f'Piston_Hall{k}')
        rod.location = (x, y, bz + 1.0); rod.parent = root
    # chimney at the back of the hall
    parts.append(cyl('chimney', (hc.x + 0.8, hc.y + L / 2 + 0.9), 0.55, 9.0, P['brass'], coll, z0=bz, segs=20))
    for z in (2.0, 4.5, 7.0):
        parts.append(ring_at('chimRing', (hc.x + 0.8, hc.y + L / 2 + 0.9, bz + z), (0, 0, 1), 0.58, 0.06, P['dark'], coll, 20, 5))
    parts.append(cyl('chimTop', (hc.x + 0.8, hc.y + L / 2 + 0.9), 0.66, 0.3, P['dark'], coll, z0=bz + 9.0, segs=20))
    blinks.append((hc.x + 0.8 + 0.65, hc.y + L / 2 + 0.9, bz + 9.2))
    blinks += [(c.x, c.y, c.z) for c in corners[::2]]
    body = join(parts, 'Body'); body.parent = root
    lights(blinks, coll, root, r=0.16)
    empty('LinkPoint', (rc.x, rc.y, bz + 10.7), coll, root, size=0.5, kind='SPHERE')
    vents = empty('Vents', (0, 0, 0), coll, root, size=0.3, kind='PLAIN_AXES')
    empty('Vent_0', (hc.x + 0.8, hc.y + L / 2 + 0.9, bz + 9.5), coll, vents, size=0.3, kind='SINGLE_ARROW')
    return root

# ---------------------------------------------------------------- Strommast: power pylon (relay)
def build_strommast(coll):
    root = empty('Fern_Strommast', (0, 0, 0), coll, size=1.0, kind='PLAIN_AXES')
    parts, blinks = [], []
    corners = octo_plinth(parts, coll, 2.6, h=0.5)
    bz = 0.5
    top = 8.6
    # four gunmetal legs leaning in to a narrow head, braced with crosses
    feet = [Vector((sx * 1.4, sy * 1.4, bz)) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    heads = [Vector((f.x * 0.25, f.y * 0.25, bz + top)) for f in feet]
    for f, h in zip(feet, heads):
        parts.append(segment('leg', tuple(f), tuple(h), 0.12, 0.07, P['gun'], coll, 8))
        parts.append(cyl('foot', (f.x, f.y), 0.25, 0.2, P['brass'], coll, z0=bz, segs=10))
    for lvl in range(4):
        t0, t1 = lvl / 4, (lvl + 1) / 4
        for k in range(4):
            a0 = feet[k].lerp(heads[k], t0); b1 = feet[(k + 1) % 4].lerp(heads[(k + 1) % 4], t1)
            a1 = feet[k].lerp(heads[k], t1); b0 = feet[(k + 1) % 4].lerp(heads[(k + 1) % 4], t0)
            parts.append(segment('brace', tuple(a0), tuple(b1), 0.04, 0.04, P['dark'], coll, 6))
            parts.append(segment('brace', tuple(b0), tuple(a1), 0.04, 0.04, P['dark'], coll, 6))
    # a bone spine up the middle with vertebra rings
    parts.append(segment('spine', (0, 0, bz), (0, 0, bz + top), 0.16, 0.1, P['bone'], coll, 10))
    for k in range(6):
        z = bz + 1.0 + k * 1.2
        parts.append(ring_at('vertebra', (0, 0, z), (0, 0, 1), 0.24, 0.07, P['bone'], coll, 14, 4))
    parts.append(ring_at('team', (0, 0, bz + 2.0), (0, 0, 1), 0.3, 0.08, P['team'], coll, 16, 5))
    # crossarm with brass insulator stacks and red cable drops at each end
    arm_z = bz + top - 0.6
    parts.append(box('crossarm', (0, 0, arm_z), (4.6, 0.35, 0.3), P['gun'], coll))
    parts.append(box('armRed', (0, -0.18, arm_z), (3.0, 0.03, 0.12), P['tube'], coll))
    parts.append(box('armGold', (0, -0.18, arm_z - 0.13), (3.0, 0.03, 0.1), P['gold'], coll))
    for sx in (1, -1):
        x = sx * 2.1
        for k in range(4):
            parts.append(cyl('insulator', (x, 0), 0.22 - k * 0.02, 0.1, P['brass'], coll, z0=arm_z - 0.35 - k * 0.2, segs=14))
        ribbed(parts, 'drop', [(x, 0, arm_z - 1.15), (x * 0.9, 0, arm_z - 2.0), (x * 0.5, 0, arm_z - 2.4)], 0.07, coll, spacing=0.2)
        blinks.append((sx * 2.35, 0, arm_z + 0.2))
    # a second pair of red arms half way down, on the two sides without arms (no flag strip)
    arm2_z = bz + top * 0.5
    w2 = heads[0].lerp(feet[0], 0.5).x  # half-width of the tower at that height
    parts.append(box('crossarm2', (0, 0, arm2_z), (0.35, 2 * w2 + 3.2, 0.3), P['gun'], coll))
    for sy in (1, -1):
        y = sy * (w2 + 1.4)
        for k in range(4):
            parts.append(cyl('insulator', (0, y), 0.22 - k * 0.02, 0.1, P['brass'], coll, z0=arm2_z - 0.35 - k * 0.2, segs=14))
        ribbed(parts, 'drop', [(0, y, arm2_z - 1.15), (0, y * 0.9, arm2_z - 2.0), (0, y * 0.6, arm2_z - 2.4)], 0.07, coll, spacing=0.2)
        blinks.append((0, sy * (w2 + 1.65), arm2_z + 0.2))
    # aviation light at the very top, above the status lamp
    parts.append(segment('tipMast', (0, 0, bz + top + 0.8), (0, 0, bz + top + 1.5), 0.04, 0.03, P['brass'], coll, 6))
    blinks.append((0, 0, bz + top + 1.55))
    parts.append(ring_at('lampCage', (0, 0, bz + top + 0.35), (0, 0, 1), 0.52, 0.05, P['brass'], coll, 20, 4))
    body = join(parts, 'Body'); body.parent = root
    lamp(root, coll, (0, 0, bz + top + 0.35), 0.42)
    lights(blinks, coll, root, r=0.1)
    empty('LinkPoint', (0, 0, bz + top + 0.35), coll, root, size=0.4, kind='SPHERE')
    return root

for name, fn in (('Kraftwerk', build_kraftwerk), ('Strommast', build_strommast)):
    c = new_coll(name); r = fn(c)
    print('TRIS', name, tri_count(r))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Fernmark_Power.blend'))
print('DONE')
