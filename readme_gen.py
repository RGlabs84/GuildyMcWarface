"""Generated blocks for README.src.md (called by libs-Tools/readme-forge/forge_readme.py).

The pieces, their costs, the Ledger and the settings table are read from src/Kit.cs and src/Configuration*.cs, so the store
page always shows what the DLL ships with. Anything this file cannot read, or does not know a name for, stops the forge.

NOT read from the code: each vanilla donor's own health (DONOR_HEALTH). The mod reads it from the game when it starts and
logs it per piece; the numbers below are that log from a 1.0.32 server on 2026-12-06 (evidence/server-smoke-*.txt). Check
them against a new smoke log after a game update.
"""
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "src")

# What each rune seals on this page (the rune legend's last column).
RUNE_SEALS = {
    "ᛏ": "the name: Tyr's rune, for a war between guilds",
    "ᛞ": "what is new",
    "ᚾ": "what you need to know first",
    "ᛇ": "the thirteen pieces",
    "ᚹ": "your guild's colour",
    "ᛊ": "the outpost standard",
    "ᚦ": "capturable outposts",
    "ᚲ": "the cloth painter",
    "ᛉ": "the server's authority",
    "ᛃ": "the ledger of numbers",
    "ᚠ": "the toolbox",
    "ᚷ": "multiplayer",
    "ᛗ": "other mods",
    "ᛚ": "the settings",
    "ᛟ": "the credits",
}

# health of each vanilla donor, as the mod logged it at start (see the note at the top)
DONOR_HEALTH = {
    "stake_wall": 1000, "wood_gate": 400, "wood_floor": 400, "wood_roof": 400, "bed": 100,
    "piece_chest": 1000, "sign_notext": 100, "piece_brazierfloor01": 100, "piece_banner01": 50,
    "ArmorStand": 600, "piece_cookingstation": 20,     # 0.3.0: tools/probe/gmw-probe.txt (2026-12-13)
}
DONOR_NAMES = {
    "stake_wall": "stake wall", "wood_gate": "wood gate", "wood_floor": "wood floor", "wood_roof": "thatch roof",
    "bed": "bed", "piece_chest": "reinforced chest", "sign_notext": "sign", "piece_brazierfloor01": "standing brazier",
    "piece_banner01": "banner", "ArmorStand": "armour stand", "piece_cookingstation": "cooking station",
}
ITEM_NAMES = {
    "Wood": "wood", "RoundLog": "core wood", "DeerHide": "deer hide", "LeatherScraps": "leather scraps", "Resin": "resin",
    "IronNails": "iron nails", "Iron": "iron", "TrophyDraugrElite": "Draugr elite trophy",
    "Stone": "stone",
}
# what each piece DOES, in the page's words (the code decides this in Kit.cs's Wire methods; change both together)
PIECE_DOES = {
    "OP_Standard": "🚩 marks an outpost: cloth within its radius flies its colour; with the capture rule it says who holds it",
    "OP_PalisadeWall": "🪵 a 2 m wall of tarred logs; snaps like a stake wall",
    "OP_PalisadeGate": "🚪 a double gate, as wide as two walls; opens like a door",
    "OP_WatchPlatform": "🗼 a lookout 4 m up; run at the ladder and it lifts you onto the deck",
    "OP_SpikeBarricade": "⚔️ blocks the way; arrows pass over it",
    "OP_WarTent": "⛺ shelter for two bedrolls and a chest",
    "OP_CommandTent": "🏕️ the leader's pavilion, with a map table",
    "OP_Bedroll": "🛏️ a bed for one",
    "OP_SupplyCache": "📦 a chest, 6 x 4 slots",
    "OP_WeaponRack": "🛡️ holds weapons and shields; take them down again with Use",
    "OP_SignalBrazier": "🔥 a fire in an iron basket; burns coal",
    "OP_PennantLine": "🎏 seven pennants on a rope; hang it between two things",
    "OP_CampSpit": "🍖 cooks on its own wood, no fire under it: works inside a tent",
}


def _read(name):
    with open(os.path.join(SRC, name), encoding="utf-8-sig") as fh:
        return fh.read()


def _name(table, key, what):
    if key not in table:
        raise SystemExit(f"readme_gen: no page name for the {what} {key!r} (Kit.cs changed?)")
    return table[key]


def _defs():
    """The thirteen pieces from Kit.Defs (twelve to 0.2.0, then the camp spit in 0.3.0): prefab, display name, donor, health multiplier, default cost, is the standard."""
    src = _read("Kit.cs")
    default = re.search(r"public float HealthMultiplier = ([\d.]+)f;", src)
    block = re.search(r"public static readonly PieceDef\[\] Defs =\s*\{(.*?)\n        \};", src, re.S)
    if not (default and block):
        raise SystemExit("readme_gen: Kit.cs no longer has the shape this reads")
    out = []
    for body in re.findall(r"new PieceDef \{(.*?)\},\n", block.group(1) + "\n", re.S):
        def field(name):
            m = re.search(name + r' = "([^"]*)"', body)
            if not m:
                raise SystemExit(f"readme_gen: a piece in Kit.cs has no {name}")
            return m.group(1)
        mult = re.search(r"HealthMultiplier = ([\d.]+)f", body)
        out.append(dict(prefab=field("Prefab"), name=field("DisplayName"), donor=field("Donor"), cost=field("DefaultCost"),
                        mult=float(mult.group(1) if mult else default.group(1)), standard="IsStandard = true" in body))
    if len(out) != 13:
        raise SystemExit(f"readme_gen: read {len(out)} pieces from Kit.cs, expected 13")
    return out


def _cost(text):
    parts = []
    for pair in text.split(","):
        item, amount = pair.split(":")
        parts.append(f"{int(amount)} {_name(ITEM_NAMES, item.strip(), 'item')}")
    return ", ".join(parts)


def _consts():
    src = _read("Configuration.cs") + _read("Configuration.Outpost.cs") + _read("Configuration.Painter.cs")
    consts = dict(re.findall(r'public const (?:string|float) (\w+) = "?([^";]+?)f?"?;', src))
    return src, consts


class _Match:
    def __init__(self, kind, arg):
        self._g = (kind, arg)

    def group(self, i):
        return self._g[i - 1]


def _key(forge, name):
    return forge.token(_Match("key", name))


def _num(value):
    return f"{value:,.0f}" if abs(value - round(value)) < 1e-6 else f"{value:,.2f}".rstrip("0").rstrip(".")


def pieces(forge):
    out = ["| Piece | What it is | Built from |", "|---|---|---|"]
    for d in _defs():
        out.append(f"| **{d['name']}** | {_name(PIECE_DOES, d['prefab'], 'piece')} | {_cost(d['cost'])} |")
    return "\n".join(out)


def ledger(forge):
    """Health of every piece: the vanilla piece it is measured against, times the default multiplier."""
    _, consts = _consts()
    out = ["| Piece | Health | Against vanilla |", "|---|---|---|"]
    for d in _defs():
        donor = _name(DONOR_NAMES, d["donor"], "donor")
        if d["standard"]:
            health = float(consts["DefaultStandardHealth"])
            out.append(f"| **{d['name']}** | **{_num(health)}** | its own setting ({_key(forge, 'Health')}); a stake wall has {_num(DONOR_HEALTH['stake_wall'])} |")
            continue
        base = _name(DONOR_HEALTH, d["donor"], "donor health")
        delta = (d["mult"] - 1.0) * 100
        mark = forge.token(_Match("gauge", str(round(delta)))) if abs(delta) <= 50 else "🟩🟩🟩🟩🟩🟩🟩🟩🟩🟩 ➕"
        times = f"{d['mult']:.3f}".rstrip("0").rstrip(".")
        out.append(f"| **{d['name']}** | **{_num(base * d['mult'])}** | {mark} **×{times}** a {donor} ({_num(base)}) |")
    return "\n".join(out)


def standard(forge):
    """The standard's own numbers, for its chapter."""
    _, consts = _consts()
    d = [x for x in _defs() if x["standard"]][0]
    return "\n".join([
        "| | |", "|---|---|",
        f"| 🪓 **Built from** | {_cost(d['cost'])} |",
        f"| ❤️ **Health** | **{_num(float(consts['DefaultStandardHealth']))}** ({_key(forge, 'Health')}) |",
        f"| 📏 **Its ground** | **{_num(float(consts['DefaultOutpostRadius']))} m** all round ({_key(forge, 'OutpostRadius')}, up to {_num(float(consts['MaxOutpostRadius']))} m, 0 turns it off) |",
    ])


def _literal(text, consts):
    text = text.strip()
    if text in ("true", "false"):
        return "on" if text == "true" else "off"
    if text in consts:
        return consts[text]
    if re.fullmatch(r"[\d.]+f", text):
        return text[:-1]
    if re.fullmatch(r"\d+", text):                   # an int setting (0.3.0's camp spit: MaxWood 10, SecondsPerWood 2000)
        return text
    raise SystemExit(f"readme_gen: do not know how to show the default {text!r}")


def settings_synced(forge):
    src, consts = _consts()
    binds = len(re.findall(r"config\.Bind\(", src))
    rows = []
    pattern = r'config\.Bind\("([^"]+)",\s*"([^"]+)",\s*([\w.]+),\s*(?:new ConfigDescription\()?"((?:[^"\\]|\\.)*)"'
    for section, key, default, what in re.findall(pattern, src):
        rows.append((section, key, _literal(default, consts), what))
    if len(rows) + 2 != binds:      # the two left over are the per-piece HealthMultiplier and Cost, bound in a loop
        raise SystemExit(f"readme_gen: read {len(rows)} settings of {binds} binds (expected all but the two per-piece ones)")
    defs = _defs()
    others = [d for d in defs if not d["standard"]]
    out = ["| Section | Setting | Default | What it does |", "|---|---|---|---|"]
    for section, key, default, what in sorted(rows, key=lambda r: r[0]):
        out.append(f"| {section} | {_key(forge, key)} | {default} | {what.replace('|', chr(92) + '|')} |")
    out.append(f"| 2 - Outpost Standard | {_key(forge, 'Cost')} | see chapter III | What the standard costs to build, as ItemPrefab:amount pairs separated by commas (at most 4). |")
    out.append(f"| 3 - *each of the other {len(others)} pieces* | {_key(forge, 'HealthMultiplier')} | see the Ledger | The piece's health as a multiple of the vanilla piece it is measured against (0.1 to 50). |")
    out.append(f"| 3 - *each of the other {len(others)} pieces* | {_key(forge, 'Cost')} | see chapter I | What it costs to build, as ItemPrefab:amount pairs (at most 4). A value with nothing usable in it falls back to the default, never to a free piece. |")
    total = len(rows) + 1 + 2 * len(others)
    out.append("")
    out.append(f"**{total} settings in all, every one of them the server's.**")
    return "\n".join(out)
