#!/usr/bin/env python3
"""Writes what a season script would write, for the smoke: two-sides.json, war-quests.json and the settings that switch both parts on.
  python3 -I make_files.py <BepInEx/config folder>"""
import json
import pathlib
import sys

cfg = pathlib.Path(sys.argv[1])
own = cfg / "GuildyMcWarface"
own.mkdir(parents=True, exist_ok=True)
sides = {"format": 1,
         "red": {"guild": {"name": "Red", "color": "#FF4A3D", "icon": 1, "id": 1}, "portal": {"x": -6, "z": 10, "yaw": 90}, "home": {"x": -700, "z": 200, "yaw": 45}},
         "blue": {"guild": {"name": "Blue", "color": "#6AA0FF", "icon": 2, "id": 2}, "portal": {"x": 6, "y": 38.5, "z": 10, "yaw": 270}, "home": {"x": 700, "y": 44, "z": -200}}}
(own / "two-sides.json").write_text(json.dumps(sides, indent=2), encoding="utf-8")
kinds = ["cap_any", "cap_held", "cap_week", "found", "hunt_find", "hunt_take", "hunt_biome", "conquest_camp", "conquest_biome", "zone"]
one = ("hunt_biome", "conquest_biome", "zone")
quests = {k: {p: f"{k} {p}" + (" $1" if k in one else "") for p in ("title", "offer", "progress", "complete", "label")} for k in kinds}
biomes = {b: b.capitalize() for b in ("meadows", "blackforest", "swamp", "mountains", "plains", "mistlands")}
(own / "war-quests.json").write_text(json.dumps({"format": 1, "owner": "Smoke Realm", "prefix": "smoke.", "set": "smoke", "giver_nothing": "Nothing now.", "biomes": biomes, "quests": quests}, indent=2), encoding="utf-8")
points = [("North Pass", "pass", 60, 1390, 90), ("Middle Pass", "pass", 40, 60, 0), ("South Pass", "pass", -60, -1390, 90), ("West Mill", "outpost", -1200, -500, 45), ("East Mill", "outpost", 1200, 500, 225)]
(own / "points.json").write_text(json.dumps({"format": 1, "points": [dict(zip(("name", "kind", "x", "z", "yaw"), p)) for p in points]}, indent=2), encoding="utf-8")
(cfg / "wubarrk.guildymcwarface.cfg").write_text("[4 - Two Sides]\nEnabled = true\n\n[5 - War Quests]\nEnabled = true\n", encoding="utf-8")
