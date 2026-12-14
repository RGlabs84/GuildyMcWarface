# Builds GuildyMcWarface's 0.3.0 feature-shot review page (Dynamic Review Standard v1.1, feature shots: approve / retake / change).
# Lifted from GraphicsOverdrive's README shot page (itself from Njord's); one plate may hold several pictures side by side.
# Usage: python make_feature_page.py <out dir> <run id> [page url]  (the mod DLL's hash: the GuildyMcWarface line of the run's dll.sha256)   (Pillow from the user site: run it without -I)
# Round 2 onward: the plates of the owner's redo list, with his round-1 verdicts and notes quoted on each card.
import json, os, sys
from PIL import Image

OUT = sys.argv[1]
RUN = sys.argv[2]
URL = sys.argv[3] if len(sys.argv) > 3 and sys.argv[3] else ""
NOTE = sys.argv[4] if len(sys.argv) > 4 else ""   # a sentence on the run's verdict, said on the page
RUNS = os.path.join(os.environ.get("USERPROFILE", os.path.expanduser("~")), "valheim-testbed", "autotest-guildymcwarface", "runs")
R9 = os.path.join(RUNS, "20261213-171946", "img")
R8 = os.path.join(RUNS, "20261213-170446", "img")
ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "art", "preview", "rack-final-v2", "final_010_t23.png")

os.makedirs(os.path.join(OUT, "img"), exist_ok=True)

def jpg(src, name, width=1600):
    im = Image.open(src).convert("RGB")
    if im.width > width:
        im = im.resize((width, round(im.height * width / im.width)), Image.LANCZOS)
    dst = os.path.join(OUT, "img", name)
    im.save(dst, "JPEG", quality=86, optimize=True)          # a fresh image: no metadata carried over
    return name

R9 = os.path.join(RUNS, RUN, "img")
RES = open(os.path.join(RUNS, RUN, "results.txt"), encoding="utf-8").read()
VERD = next((l for l in RES.splitlines() if l.startswith("VERDICT")), "VERDICT: ?")
_md = os.path.join(RUNS, RUN, "dll.sha256")                         # every plugin DLL the run loaded, one line each
DLL = next((l.split()[0][:8].lower() for l in open(_md, encoding="utf-8-sig") if "GuildyMcWarface.dll" in l), "?") if os.path.exists(_md) else "?"
RF = f"Run {RUN} (the client autotest, {VERD}); DLL {DLL} (0.3.0), art bundle bae9d80f (approved); 1920 x 1080, scaled for the page; Meadows, clear, noon; the player's model hidden."
FIRE = ""
SHOTS = [
 ("01-rack-part-filled", [(os.path.join(R9, "R_rack_part_filled.png"), "01-rack-part-filled.jpg", "")],
  "Round 1: Retake. Your note: \"see above notes\" (plate 1: \"fix...short weapons need to hang from top down\")",
  "Part filled: an iron sword and a bronze axe hang head down from the top rail, a round wood shield on its end peg.",
  RF, "Your answer q01: one-handed weapons and tools hang from the pegs, head down."),
 ("02-rack-full-sun", [(os.path.join(R9, "R_rack_full.png"), "02-rack-full-sun.jpg", "")],
  "Round 1: Change. Your notes: \"see other\" and \"fix...short weapons need to hang from top down\"",
  "Full, in sun: the iron sword, bronze axe, bronze mace and bronze sword hang head down from the top rail; the bronze and flint spears, the atgeir and the bow stand in the bays; the round and banded shields face out at the ends.",
  RF, "Checked from each item's own type and shape: 10 of 10 slots hang or stand by your rule (R16), and one of each of 15 kinds (R17). The pickaxe hangs too, as your answer listed it."),
 ("03-rack-night", [(os.path.join(R9, "R_rack_full_night.png"), "03-rack-night.jpg", "")],
  "Round 1: Retake. Your note: \"they all need the same fix\"",
  "The full rack at night, lit by the game's own standing torch beside it.",
  RF.replace("noon", "night"), "The torch is the game's (piece_groundtorch_wood), placed for this picture; it is not part of the mod."),
 ("04-rack-in-camp", [(os.path.join(R9, "R_rack_in_camp.png"), "04-rack-in-camp.jpg", "")],
  "Round 1: Retake. Your note: \"clear the ground to dirt for grass isnt in the way\"",
  "The filled rack in a war camp on cleared dirt, beside a war tent and the supply cache.",
  RF, "The ground is the hoe's dirt path, laid under the whole camp and the camera's line before anything was built."),
 ("05-spit-command-tent", [(os.path.join(R9, "S_OP_CommandTent_spit.png"), "05-spit-command-tent.jpg", "")],
  "Round 1: Change. Your note: \"uhh fire need flame to cook, maybe some thing very low burning no smoke\"",
  "The camp spit inside the command tent, cooking on its own small fire: flames, no smoke.",
  RF, "Your answer q02: it warms you and counts as a fire for resting, like a campfire; it burns you if you step into it, never the tent. Checked in this run: fire lit, campfire warmth, resting under the roof, 0 smoke, tent health unchanged (S3). The white puffs are the game's cooking steam." + FIRE),
 ("06-spit-war-tent", [(os.path.join(R9, "S_OP_WarTent_spit.png"), "06-spit-war-tent.jpg", "")],
  "Round 1: no verdict. Your note: \"looks terrible\"",
  "The camp spit inside the war tent, from inside, cooking on its own small fire.",
  RF, "Shot from inside the tent now (the outside view had a pole across it); the same fire checks passed in this tent." + FIRE),
 ("07-control-spear", [(os.path.join(R9, "X_control_spear.png"), "07-control-spear.jpg", "")],
  "Round 1: Retake (no note). Control, not for the store page",
  "The bronze spear on the rack and on the game's own wall item stand (right), in the same sun.",
  RF, "Its tip reads orange on both: that is the game's bronze in sunlight, not the rack (quality glow 0 on both)."),
]
data = []
for key, pics, kind, claim, facts, note in SHOTS:
    files = [[jpg(src, f, 1600 if len(pics) == 1 else 1200), label] for src, f, label in pics]
    data.append([key, files, kind, claim, facts, note])

tpl = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "feature_page_template.html"), encoding="utf-8").read()
LEDE = "7 plates from the game for round 3. <b>What changed since round 2</b> (the page you may still have open): the camp spit's fire is smaller, about a third of a campfire, for your \"very low burning\"; the bronze pickaxe now hangs from the rail with the other one-handed items, as your answer listed it; and an item wider than the room between two slots hangs turned, its width pointing out from the rail, so it never meets its neighbour. Your round-1 verdict and note are quoted on each card. The empty rack you approved in round 1 stands. For each plate choose <b>Approve</b>, <b>Retake</b> or <b>Change</b>, and add a note if you want."
FOOT = f"Round 3, 2026-12-13. Taken by the client autotest in run {RUN} on DLL {DLL} with the approved art bundle bae9d80f ({VERD}). Captured at 1920 x 1080, scaled, metadata stripped. Whether each picture looks right is yours to judge. Click a picture to see it larger."
if NOTE: FOOT = FOOT.replace("Captured at", NOTE + " Captured at")
page = tpl.replace("__SHOTS__", json.dumps(data, ensure_ascii=False)).replace("__URL__", URL or "#").replace("__LEDE__", LEDE).replace("__FOOT__", FOOT)
open(os.path.join(OUT, "index.html"), "w", encoding="utf-8", newline="\n").write(page)
print("wrote", os.path.join(OUT, "index.html"), len(data), "plates")
