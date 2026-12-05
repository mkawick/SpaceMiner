"""Fernmark player ship: Sperber (sparrowhawk). Riveted brass boiler fuselage, bone spine and wing ribs,
gunmetal wings, plum ribbed hoses, furnace-glow exhausts, red aviation lights on the wingtips and tail,
and a turbine between the engines that spins (Spin_Y_Turbine). Front faces -Y, up is +Z. About 5 units long."""
import os, math, random
src = open('fernmark.py').read()
exec(src[:src.index('builders = [')])
sv = open('svala.py').read()
i = sv.index('def plate'); j = sv.index('\ndef ', i + 5)
exec(sv[i:j])
random.seed(21)

def build_sperber(coll):
    root = empty('Fern_Sperber', (0, 0, 0), coll, size=0.6, kind='PLAIN_AXES')
    parts, blinks = [], []
    # brass boiler fuselage with riveted bands, gunmetal nose
    parts.append(segment('boiler', (0, -1.3, 0.2), (0, 1.9, 0.2), 0.42, 0.46, P['brass'], coll, 24))
    for y in (-0.9, -0.2, 0.5, 1.2, 1.8):
        parts.append(ring_at('band', (0, y, 0.2), (0, 1, 0), 0.47 + 0.01 * (y + 1.3), 0.045, P['dark'], coll, 24, 5))
    parts.append(segment('nose', (0, -2.55, 0.18), (0, -1.3, 0.2), 0.06, 0.42, P['gun'], coll, 24))
    parts.append(ring_at('noseRing', (0, -1.3, 0.2), (0, 1, 0), 0.44, 0.06, P['brass'], coll, 24, 5))
    # player-colour band round the fuselage
    parts.append(ring_at('teamBand', (0, 0.15, 0.2), (0, 1, 0), 0.47, 0.08, P['team'], coll, 28, 6))
    parts.append(ring_at('flagRed', (0, 1.45, 0.2), (0, 1, 0), 0.475, 0.06, P['tube'], coll, 28, 6))
    parts.append(ring_at('flagGold', (0, 1.6, 0.2), (0, 1, 0), 0.48, 0.06, P['gold'], coll, 28, 6))
    # canopy: dark dome with a furnace-glow slit
    parts.append(ellipsoid('canopy', (0, -0.9, 0.58), (0.26, 0.55, 0.2), P['canopy'], coll, 18, 10))
    parts.append(ring_at('canopyRim', (0, -0.9, 0.5), (0, 0, 1), 0.27, 0.03, P['gold'], coll, 20, 4))
    parts.append(ellipsoid('slit', (0, -1.25, 0.62), (0.18, 0.12, 0.04), P['glow'], coll, 12, 6))
    # bone vertebrae along the spine behind the canopy
    for k in range(7):
        y = -0.3 + k * 0.32
        parts.append(ellipsoid('vertebra', (0, y, 0.66 - k * 0.01), (0.3 - k * 0.012, 0.1, 0.12), P['bone'], coll, 12, 8))
    # swept gunmetal wings, slight anhedral, bone ribs like a bat's wing, player-colour stripe
    wing = [(0.35, -0.6), (2.2, 0.7), (2.25, 1.1), (0.35, 1.3)]
    for sx in (1, -1):
        parts.append(plate('wing', wing, 0.12, 0.07, P['gun'], coll, dihedral=-5, side=sx))
        for k, (y0, y1) in enumerate(((-0.45, 0.75), (0.1, 0.95), (0.6, 1.15))):
            tip_x = 2.15 - k * 0.35
            parts.append(segment('wingRib', (sx * 0.4, y0, 0.24), (sx * tip_x, y1, 0.24 - tip_x * 0.087), 0.05, 0.03, P['bone'], coll, 8))
        parts.append(plate('wingTeam', [(1.2, 0.18), (1.45, 0.38), (1.45, 1.17), (1.2, 1.2)], 0.125, 0.075, P['team'], coll, dihedral=-5, side=sx))
        parts.append(plate('wingRed', [(1.55, 0.47), (1.7, 0.6), (1.7, 1.15), (1.55, 1.16)], 0.125, 0.075, P['tube'], coll, dihedral=-5, side=sx))
        parts.append(plate('wingGold', [(1.75, 0.65), (1.9, 0.78), (1.9, 1.13), (1.75, 1.14)], 0.125, 0.075, P['gold'], coll, dihedral=-5, side=sx))
        # wingtip pod: brass cylinder with a red light
        tip = Vector((sx * 2.25, 0.85, 0.12 - 2.25 * 0.087))
        parts.append(segment('tipPod', tuple(tip + Vector((0, -0.45, 0))), tuple(tip + Vector((0, 0.45, 0))), 0.11, 0.11, P['brass'], coll, 12))
        blinks.append(tuple(tip + Vector((0, 0.5, 0))))
        # gun under the wing root: gunmetal barrel, brass muzzle and breech
        g0 = Vector((sx * 0.95, 0.2, -0.05)); g1 = Vector((sx * 0.95, -2.05, -0.05))
        parts.append(segment('breech', tuple(g0), tuple(g0 + Vector((0, -0.5, 0))), 0.13, 0.12, P['brass'], coll, 12))
        parts.append(segment('barrel', tuple(g0 + Vector((0, -0.5, 0))), tuple(g1), 0.06, 0.06, P['gun'], coll, 10))
        parts.append(ring_at('muzzle', tuple(g1), (0, 1, 0), 0.08, 0.03, P['brass'], coll, 12, 4))
    # twin engines at the back with furnace glow, fed by ribbed hoses
    for sx in (1, -1):
        e0 = Vector((sx * 0.62, 1.4, 0.15)); e1 = Vector((sx * 0.62, 2.45, 0.15))
        parts.append(segment('nacelle', tuple(e0), tuple(e1), 0.2, 0.24, P['gun'], coll, 16))
        parts.append(ring_at('nacelleBand', tuple(e1 - Vector((0, 0.1, 0))), (0, 1, 0), 0.25, 0.04, P['brass'], coll, 16, 4))
        parts.append(disc('exhaust', tuple(e1 + Vector((0, 0.01, 0))), 0.19, 0.19, P['glow'], coll, (90, 0, 0), 16, 0.01))
        ribbed(parts, 'hose', [(sx * 0.3, 1.0, 0.5), (sx * 0.6, 1.2, 0.55), (sx * 0.62, 1.55, 0.36)], 0.07, coll, spacing=0.14)
    # tail fin of bone with a red light on top
    parts.append(segment('finSpine', (0, 1.2, 0.62), (0, 2.1, 1.25), 0.07, 0.04, P['bone'], coll, 8))
    parts.append(ring_at('finGold', (0, 2.0, 1.18), (0, 0.8, 0.6), 0.075, 0.025, P['gold'], coll, 12, 4))
    for k in range(3):
        y = 1.35 + k * 0.25
        parts.append(segment('finRib', (0, y, 0.62), (0, y + 0.25, 0.75 + k * 0.17), 0.04, 0.03, P['bone'], coll, 6))
    blinks.append((0, 2.12, 1.32))
    body = join([p for p in parts if p], 'Body'); body.parent = root
    # turbine between the engines: brass fan that spins about Y
    t = gear('Spin_Y_Turbine', (0, 2.2, 0.2), 'Y', 0.32, 0.08, 10, P['brass'], coll); t.parent = root
    lights(blinks, coll, root, r=0.06)
    engines(root, coll, [('Engine_L', (0.62, 2.5, 0.15)), ('Engine_R', (-0.62, 2.5, 0.15))])
    thr = empty('Thrusters', (0, 0, 0), coll, root, size=0.1, kind='PLAIN_AXES')
    for nm, p in (('Thruster_FL', (0.5, -1.4, 0.2)), ('Thruster_FR', (-0.5, -1.4, 0.2)), ('Thruster_BL', (0.7, 1.3, 0.2)), ('Thruster_BR', (-0.7, 1.3, 0.2))):
        e = empty(nm, p, coll, thr, size=0.25, kind='SINGLE_ARROW')
        e.rotation_euler = (0, 0, math.radians(-90 if p[0] > 0 else 90))
    for nm, x in (('FiringPoint_L', 0.95), ('FiringPoint_R', -0.95)):
        empty(nm, (x, -2.12, -0.05), coll, root, size=0.2, kind='SINGLE_ARROW')
    return root

c = new_coll('Sperber'); r = build_sperber(c)
print('TRIS', tri_count(r))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Fernmark_Sperber.blend'))
print('DONE')
