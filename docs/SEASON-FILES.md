# The files of a season

All of them on the server, in `BepInEx/config/GuildyMcWarface/`. A script can write them with nobody in the game, before the first start or while the server
runs (a change is read within 5 seconds). Plain JSON, UTF-8, no comments. Two-sides mode must be on (`4 - Two Sides / Enabled`).

## points.json: what is fought over

```json
{
  "format": 1,
  "points": [
    { "name": "North Pass",  "kind": "pass",    "x": 60,    "z": 1390,  "yaw": 90 },
    { "name": "Middle Pass", "kind": "pass",    "x": 40,    "z": 60,    "yaw": 0 },
    { "name": "South Pass",  "kind": "pass",    "x": -60,   "z": -1390, "yaw": 90 },
    { "name": "West Mill",   "kind": "outpost", "x": -1200, "z": -500,  "yaw": 45 },
    { "name": "East Mill",   "kind": "outpost", "x": 1200,  "z": 500,   "yaw": 225 }
  ]
}
```

| Field | What |
|:--|:--|
| `name` | 1 to 32 letters, digits, spaces, `-`, `_`, `'`. Each only once. The players see it on the map and in every message |
| `kind` | `pass`: needs enough players of both sides to be taken, and goes back to nobody every few hours. `outpost`: an ordinary one |
| `x`, `z` | The middle of the camp and of the capture circle (12 m). The height is the ground's own |
| `yaw` | Turns the whole camp, in degrees, clockwise seen from above. May be left out (0) |

- At most 100 points. Needs TerroritySmellatory 0.7.4 or newer and this mod's war camp on the server and every player.
- **The place:** dry, no lava, and fairly level: the camp is 28 m to every side of the middle, and the server levels the ground up to 60 m out, at most 7.5 m up or
  down. A place where the land rises more than about 12 m across the camp, or that is close to the water, is used all the same, and the log says so:
  `the ground of '...' is steeper or wetter than a camp likes`. Keep points at least 130 m apart (so that no two levelled places touch) and away from other territories, portals and homes.
- **When it goes up:** the outpost is there, on the map and nobody's, from the moment the file is read. Its camp is built when a player first comes within 250 m
  (and nobody within 65 m), because the ground there does not exist before that.
- **A point is known by its name.** Another place or another turn under the same name: the old one is taken away and it is placed anew, nobody's. A name that is no
  longer in the file: taken away. Another kind: only the kind changes.
- **Slips:** an entry that cannot be read is left out and said in the log, and while there is one, nothing is taken away or moved. A file that is no JSON changes nothing.
- The server's own list is `worlds/<world>.points.json` (which outpost each point is, and when a pass goes back to nobody). Do not write it.

## two-sides.json: the two guilds, their portals and homes

```json
{
  "format": 1,
  "red":  { "guild":  { "name": "Red",  "color": "#FF4A3D", "icon": 1, "id": 1, "description": "" },
            "portal": { "x": 6,   "z": 10,  "yaw": 180 },
            "home":   { "x": 700, "z": 200, "yaw": 270 } },
  "blue": { "guild":  { "name": "Blue", "color": "#6AA0FF", "icon": 1, "id": 2, "description": "" },
            "portal": { "x": -6,   "z": 10,   "yaw": 180 },
            "home":   { "x": -700, "z": -200, "yaw": 90 } }
}
```

`y` may be given for a portal or a home; without it the ground's height is used. A portal looks towards its `yaw` (0 = north, +z); its sign stands 4 m beside the
middle, on the left of whoever comes from the front. A side without a home keeps its portal shut.

## war-quests.json and season-reset

`war-quests.json` holds the words of the war quests; an empty form is written beside it when `5 - War Quests / Enabled` is on. An empty file called `season-reset`
ends the season: everything is copied to `archive/`, then nobody has a side, every point is nobody's and every clock starts anew. A new world with the old name is a
new season by itself; better give it a new name, because TerroritySmellatory keeps its territories by the world's name.
