#!/usr/bin/env python3
"""Check Translations/<Language>/guildymcwarface.json against the English compiled into src/GmwLocalization.cs (9L schema;
adapted from AwayFromHome's tools/check_translations.py, token prefix gmw_).

Every check ends PASS or FAIL with a denominator. A missing key is not an error (English shows), only reported.
  python -X utf8 -I tools/check_translations.py
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LANGS = ["English", "German", "French", "Spanish", "Portuguese_Brazilian", "Russian", "Polish", "Chinese", "Korean", "Japanese"]
FORBIDDEN = set(" (){}[]+-!?/\\&%,.:-=<>\n")      # where Valheim's Localization ends a $word
src = (ROOT / "src" / "GmwLocalization.cs").read_text(encoding="utf-8")
block = src[src.index("Dictionary<string, string> English"):]
block = block[:block.index("};")]
english = {k: json.loads('"' + v + '"') for k, v in re.findall(r'\{\s*"(gmw_\w+)",\s*"((?:[^"\\]|\\.)*)"\s*\}', block)}

checks, fails, notes = 0, [], []


def need(ok, msg):
    global checks
    checks += 1
    if not ok:
        fails.append(msg)


need(len(english) > 0, "no English dictionary found in src/GmwLocalization.cs")
for key in english:
    need(not (set(key) & FORBIDDEN), f"token {key} holds a character that ends a Valheim $word")

code = "".join(p.read_text(encoding="utf-8") for p in (ROOT / "src").rglob("*.cs") if p.name != "GmwLocalization.cs")
# every $gmw_ token the code writes whole
used = set(re.findall(r'\$(gmw_[a-z_]+[a-z])', code))
# every key the code looks up through the mod's own GmwText.L (the painter's IMGUI window): a whole "gmw_..." literal.
# A literal ending in '_' is a built prefix, not a token (9L trap 10).
used |= set(re.findall(r'"(gmw_[a-z_]+[a-z])"', code))
# 0.4.0: the admin's console commands (src/Sides/SidesCommands.cs, Add("gmw_...")) are typed, never translated
used -= set(re.findall(r'\bAdd\("(gmw_[a-z_]+)"', code))
# built tokens: the painter's pattern and emblem names, "gmw_pattern_" + id and "gmw_emblem_" + id over the id lists in
# src/ClothRaster.cs (ClothPatterns.Ids, ClothEmblems.Ids)
raster = (ROOT / "src" / "ClothRaster.cs").read_text(encoding="utf-8")
for cls, prefix in (("ClothPatterns", "gmw_pattern_"), ("ClothEmblems", "gmw_emblem_")):
    m = re.search(r'class\s+' + cls + r'\b.*?\bIds\s*=\s*\{([^}]*)\}', raster, re.S)
    ids = re.findall(r'"([a-z]+)"', m.group(1)) if m else []
    need(len(ids) > 0, f"no {cls}.Ids list found in src/ClothRaster.cs")
    used |= {prefix + i for i in ids}
# built tokens: each piece's name and description, from its Key in Kit.Defs ($gmw_{def.Key}_name / _desc)
keys = set(re.findall(r'\bKey\s*=\s*"(\w+)"', (ROOT / "src" / "Kit.cs").read_text(encoding="utf-8")))
need(len(keys) == 13, f"expected 13 piece keys in src/Kit.cs (12 to 0.2.0, then the camp spit in 0.3.0; the armor rack left 0.3.0 on the owner's word, 2026-12-13), found {len(keys)}")
used |= {f"gmw_{k}_{part}" for k in keys for part in ("name", "desc")}
for key in sorted(used):
    need(key in english, f"code uses ${key} but it has no English text")
unused = sorted(set(english) - used)
need(not unused, f"English has tokens nothing uses: {', '.join(unused)}")

for lang in LANGS:
    path = ROOT / "Translations" / lang / "guildymcwarface.json"
    need(path.is_file(), f"{lang}: {path.relative_to(ROOT)} missing")
    if not path.is_file():
        continue
    raw = path.read_bytes()
    need(not raw.startswith(b"\xef\xbb\xbf"), f"{lang}: file has a UTF-8 BOM")
    try:
        data = json.loads(raw.decode("utf-8"))
    except Exception as e:      # noqa: BLE001
        need(False, f"{lang}: not valid UTF-8 JSON ({e})")
        continue
    for key, text in data.items():
        need(key in english, f"{lang}: unknown key {key}")
        need(isinstance(text, str), f"{lang}: {key} is not a string")
        if key not in english or not isinstance(text, str):
            continue
        want = sorted(set(re.findall(r"\$\d", english[key])))
        need(sorted(set(re.findall(r"\$\d", text))) == want, f"{lang}: {key} must keep the placeholders {want}")
        need(re.search(r"\$(?!\d)", text) is None, f"{lang}: {key} holds a '$' that is not $1/$2/$3 (Valheim would read it as a token)")
        need(re.search(r"\[[A-Za-z0-9_]+\]", text) is None, f"{lang}: {key} holds [word], which reads as a missing token")
    if lang == "English":
        need(data == english, "English JSON differs from the English compiled into src/GmwLocalization.cs")
    missing = [k for k in english if not data.get(k)]
    notes.append(f"{lang}: {len(english) - len(missing)} of {len(english)} keys" + (f" (English shows for: {', '.join(missing)})" if missing else ""))

print(f"  code uses {len(used)} tokens ({len(keys)} pieces' names and descriptions built from their keys; the painter's patterns and emblems built from their ids)")
for n in notes:
    print("  " + n)
print(f"check_translations: {len(fails)} failed of {checks} checks -> {'PASS' if not fails else 'FAIL'}")
for f in fails:
    print("  FAIL", f)
sys.exit(1 if fails else 0)
