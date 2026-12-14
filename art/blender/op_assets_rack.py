"""ASSET-010 Weapon Rack, v2 shape pass (GuildyMcWarface 0.3.0): the rack becomes real storage.

The modelled-in weapons of v1 (op_assets_c.weapon_rack, kept untouched for comparison) come off. Each take is an empty
rack plus a list of SLOTS: where the game will hang a stored item. A slot is
    (name, kind, pos, axis, out)
  kind  'weapon' or 'shield'
  pos   the slot point, Blender metres (the item's attach point goes here)
  axis  the item's long direction (weapons) / unused for shields
  out   the direction the item's face looks (towards the player)
Front is -y. Blender x/y/z = Unity x/z/y (op_common).

`ghosts(slots)` draws placeholder items (preview colours ZZ_Slot / ZZ_SlotShield) in a SEPARATE kit, so they never count
towards the rack's triangles and are never exported.
"""
import math

from mathutils import Vector

from op_common import V, place, rot_to


def _lean_slot(name, x, y_butt, y_top, z_top, z_mark=0.95):
    """A weapon leaning against a rail: butt on the ground at y_butt, touching the rail at (y_top, z_top)."""
    butt, top = V((x, y_butt, 0.06)), V((x, y_top, z_top))
    axis = (top - butt).normalized()
    pos = butt + axis * ((z_mark - butt.z) / axis.z)
    out = V((0, -1 if y_butt < y_top else 1, 0))
    out = (out - axis * out.dot(axis)).normalized()
    return (name, 'weapon', pos, axis, out)


def _frame_end(k, x, h=1.62, foot=0.32, lash_z=1.44):
    """One A-shaped end: two legs meeting under the top rail, a cross-tie, lashings."""
    k.log((x + 0.04, -foot, 0), (x + 0.04, -0.03, h), 0.042, 0.034, seg=6, sections=2, end0='dark')
    k.log((x - 0.04, foot, 0), (x - 0.04, 0.03, h), 0.042, 0.034, seg=6, sections=2, end0='dark')
    k.wrap((x, 0, lash_z), (1, 0, 0), 0.085, 0.10, 'OP_Hide', thick=0.02)
    k.log((x, -foot * 0.62, 0.42), (x, foot * 0.62, 0.42), 0.028, 0.026, seg=6, sections=1, end0='flat', end1='flat')
    for sy in (-1, 1):
        k.wrap((x + sy * 0.04, sy * foot * 0.62, 0.42), (0, 0.3 * sy, 1), 0.046, 0.06, 'OP_Hide', thick=0.016)


def _peg(k, p, d, length=0.13, r=0.016):
    p, d = V(p), V(d).normalized()
    k.log(p, p + d * length, r, r * 0.85, seg=5, sections=1, end0='none', end1='flat')


def _shield_peg_end(k, x, sx, z=0.98):
    """A stout peg on the outside of an end frame; a shield hangs from it facing outwards (+-x)."""
    p = V((x + sx * 0.03, 0.0, z + 0.22))
    _peg(k, p, (sx, 0, 0.25), 0.14, 0.02)
    k.wrap(p + V((sx * 0.01, 0, 0)), (1, 0, 0), 0.026, 0.05, 'OP_Hide', thick=0.012)
    return V((x + sx * 0.095, 0.0, z)), V((sx, 0, 0))


def _trough(k, y, x0, x1, z=0.10):
    """A low butt rail: a split log on two stakes, so leaning shafts cannot slide out."""
    k.log((x0, y, z), (x1, y, z + 0.006), 0.034, 0.03, seg=6, sections=2)
    for x in (x0 + 0.12, x1 - 0.12):
        k.log((x, y, 0), (x, y, z + 0.02), 0.024, 0.022, seg=5, sections=1, end0='dark', end1='point', tip=1.6)
        k.wrap((x, y, z), (0, 0, 1), 0.03, 0.05, 'OP_Hide', thick=0.012)


def rack_a(k):
    """Take A, "lean rack": the v1 A-frames kept; four weapons lean on the top rail between lashed notch pegs, butts in a
    low rail; one shield hangs outside each end. 6 slots (4 weapons, 2 shields)."""
    for sx in (-1, 1):
        _frame_end(k, sx * 0.85)
    k.log((-1.0, 0, 1.56), (1.0, 0, 1.565), 0.042, 0.038, seg=6, sections=2)
    k.log((-0.92, 0.25, 0.30), (0.92, 0.25, 0.30), 0.03, 0.028, seg=6, sections=2)          # back stretcher
    _trough(k, -0.44, -0.80, 0.80)
    slots = []
    xs = (-0.51, -0.17, 0.17, 0.51)
    for i, x in enumerate(xs):
        for dx in (-0.085, 0.085):                                                             # a notch: two pegs out of the rail
            _peg(k, (x + dx, -0.03, 1.57), (0, -1, 0.35), 0.11, 0.014)
        k.wrap((x, 0, 1.56), (1, 0, 0), 0.046, 0.05, 'OP_Hide', thick=0.012)
        slots.append(_lean_slot(f"slot:{i}", x, -0.44, -0.07, 1.57))
    for j, sx in enumerate((-1, 1)):
        pos, out = _shield_peg_end(k, sx * 0.85, sx)
        slots.append((f"slot:{4 + j}", 'shield', pos, V((0, 0, 1)), out))
    return slots


def rack_b(k):
    """Take B, "peg wall": two posts on splayed feet, a top beam, two battens of paired pegs; four weapons lie flat across
    the pegs one above the other; a shield hangs on the outside of each post. 6 slots (4 weapons, 2 shields)."""
    for sx in (-1, 1):
        x = sx * 0.85
        k.log((x, 0, 0), (x, 0.0, 1.98), 0.05, 0.042, seg=8, sections=2, end0='dark', end1='flat')
        k.log((x, -0.36, 0.0), (x, 0.36, 0.0), 0.04, 0.038, seg=6, sections=1, end0='flat', end1='flat')     # foot
        for sy in (-1, 1):
            k.log((x, sy * 0.30, 0.03), (x, sy * 0.03, 0.55), 0.026, 0.024, seg=6, sections=1, end0='dark', end1='dark')
        k.wrap((x, 0, 0.55), (0, 0, 1), 0.056, 0.08, 'OP_Hide', thick=0.016)
    k.log((-1.02, 0, 1.94), (1.02, 0, 1.945), 0.044, 0.04, seg=6, sections=2)
    k.log((-0.92, 0, 0.28), (0.92, 0, 0.28), 0.032, 0.03, seg=6, sections=2)
    for sx in (-1, 1):
        k.wrap((sx * 0.85, 0, 1.94), (1, 0, 0), 0.05, 0.10, 'OP_Hide', thick=0.018)
    battens = (-0.42, 0.42)
    for bx in battens:
        k.box((bx, 0.0, 1.11), (0.09, 0.035, 1.70), 'OP_Timber', bevel=0.008)
    slots = []
    for i, z in enumerate((0.55, 0.92, 1.29, 1.66)):
        for bx in battens:
            p = V((bx, -0.02, z - 0.03))
            _peg(k, p, (0, -1, 0.18), 0.13, 0.015)
            k.box(p + V((0, -0.125, 0.035)), (0.026, 0.024, 0.06), 'OP_Timber', bevel=0.004)       # upturned tip
        slots.append((f"slot:{i}", 'weapon', V((0.0, -0.10, z)), V((1, 0, 0)), V((0, -1, 0))))
    for j, sx in enumerate((-1, 1)):
        pos, out = _shield_peg_end(k, sx * 0.85, sx, z=1.05)
        slots.append((f"slot:{4 + j}", 'shield', pos, V((0, 0, 1)), out))
    return slots


def rack_c(k):
    """Take C, "double-sided": a ridge rail on three A-frames; four weapons lean on each side (two per bay), butts in a low
    rail on each side; a shield on the outside of each end. 10 slots (8 weapons, 2 shields)."""
    for x in (-0.85, 0.0, 0.85):
        _frame_end(k, x, h=1.60, foot=0.40)
    k.log((-1.0, 0, 1.55), (1.0, 0, 1.555), 0.044, 0.04, seg=6, sections=2)
    for sy in (-1, 1):
        _trough(k, sy * 0.52, -0.80, 0.80)
    slots = []
    n = 0
    for sy in (-1, 1):
        for xx in (-0.60, -0.27, 0.27, 0.60):
            for dx in (-0.08, 0.08):
                _peg(k, (xx + dx, sy * 0.03, 1.56), (0, sy, 0.35), 0.10, 0.013)
            slots.append(_lean_slot(f"slot:{n}", xx, sy * 0.52, sy * 0.07, 1.56))
            n += 1
    for sx in (-1, 1):
        pos, out = _shield_peg_end(k, sx * 0.85, sx)
        slots.append((f"slot:{n}", 'shield', pos, V((0, 0, 1)), out))
        n += 1
    return slots


TAKES = [
    ("A", "lean rack", rack_a, 11),
    ("B", "peg wall", rack_b, 23),
    ("C", "double-sided", rack_c, 37),
]


def ghosts(k, slots):
    """Placeholder items: a 1.6 m shaft with a head for a weapon slot, a 0.8 m round shield for a shield slot."""
    for name, kind, pos, axis, out in slots:
        if kind == 'weapon':
            a = V(axis)
            k.log(pos - a * 0.85, pos + a * 0.75, 0.02, 0.02, seg=6, sections=1, end0='dark', end1='dark', slot='ZZ_Slot',
                  endslot='ZZ_Slot', vary=False)
            k.blob('ZZ_Slot', place(pos + a * 0.80, scale=(0.07, 0.07, 0.07)) , subdiv=1)
        else:
            k.lathe([(0, 0.0), (0.38, 0.0), (0.38, 0.03), (0.19, 0.045), (0, 0.05)], 'ZZ_SlotShield', seg=16,
                    xf=place(pos) @ rot_to(out))
        k.blob('ZZ_SlotShield' if kind == 'shield' else 'ZZ_Slot', place(pos, scale=(0.035, 0.035, 0.035)), subdiv=1)


def unity(v):
    """Blender (x, y, z) -> Unity (x, y, z) = (x, z, y)."""
    return (round(v.x, 3), round(v.z, 3), round(v.y, 3))
